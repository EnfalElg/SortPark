using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// One attempt at a level: owns the move pipeline (planner, executor, history), the initial snapshot used by
    /// restart, and the session state (<see cref="GameSessionState"/>). Plain C#, no Unity types.
    ///
    /// The state changes synchronously when a move is committed, so input is blocked the moment a move wins the
    /// level or leaves no legal transfer. Presenting that result is deferred: the presentation layer registers each
    /// running animation with <see cref="BeginPresentation"/> / <see cref="EndPresentation"/>, and
    /// <see cref="ResultReady"/> fires once per attempt when the state is terminal and nothing is animating.
    ///
    /// Undo is free and unlimited: it restores the snapshot recorded before the latest committed move (everything the
    /// snapshot holds, including future blocker state) and removes that entry. It is only allowed while playing:
    /// not from No Available Moves (the way out there is the Extra Bottle booster or restart) and never once won.
    ///
    /// Mystery Balls are revealed as part of the move that exposes them (<see cref="MoveResult.RevealedBalls"/>);
    /// the reveal animation is registered like any other, so results wait for it. Snapshots carry the hidden state,
    /// so undo and restart hide balls again.
    ///
    /// Locked Cabinets and Key Balls: a key exposed by a move is consumed and opens its cabinet as part of that move
    /// (<see cref="MoveResult.KeyActivations"/>). Undo never relocks a cabinet nor brings a key back (they live outside
    /// the snapshots, see <see cref="Board"/>); restart resets both.
    ///
    /// Curtain Bottles: a move that completes a bottle opens the curtains of its color as part of that move
    /// (<see cref="MoveResult.OpenedCurtains"/>); curtains the level's start already satisfies open at once. Undo never
    /// closes a curtain; restart closes them and opens those the start satisfies again.
    ///
    /// Shuffle Booster: <see cref="Shuffle"/> reorders the balls inside the one bottle the player picked (never between
    /// bottles) so that it looks different. A booster action, not a move: it records nothing, and because the snapshots
    /// taken before it hold the old orders, it clears the history, so Undo never steps back across a shuffle (just as
    /// Undo never takes back a booster). Restart restores the level's start.
    ///
    /// Extra Bottle: <see cref="AddBottle"/> adds an empty bottle for the rest of the attempt. It is a booster action,
    /// not a move, so it is not recorded in the history; undoing earlier moves keeps the bottle (older snapshots
    /// simply see it as empty). Restart removes every added bottle.
    /// </summary>
    public sealed class GameSession
    {
        private readonly MovePlanner planner;
        private readonly MoveExecutor executor;
        private readonly BoardSnapshot initialSnapshot;
        private readonly List<Bottle> addedBottles = new List<Bottle>();

        private int presentationsInFlight;
        private bool resultRaised;

        public Board Board { get; }
        public MoveHistory History { get; }
        public GameSessionState State { get; private set; }

        /// <summary>Gameplay input (selecting, moving) is only meaningful while playing.</summary>
        public bool AcceptsInput => State == GameSessionState.Playing;

        public bool IsPresentationIdle => presentationsInFlight == 0;

        /// <summary>There is a committed move to take back and the session is playing.</summary>
        public bool CanUndo => History.Count > 0 && State == GameSessionState.Playing;

        /// <summary>Bottles added by the Extra Bottle booster in this attempt, in order.</summary>
        public IReadOnlyList<Bottle> AddedBottles => addedBottles;

        /// <summary>An extra bottle can be added while playing or from No Available Moves, never once won.</summary>
        public bool CanAddBottle => State != GameSessionState.Won;

        /// <summary>
        /// Extra Bottle booster: adds an empty bottle for the rest of this attempt and re-evaluates the state (a dead
        /// end becomes playable again). Not a move: history is untouched. Register the insertion animation
        /// (<see cref="BeginPresentation"/>) first, as with a move.
        /// </summary>
        public void AddBottle(Bottle bottle)
        {
            if (!CanAddBottle) throw new InvalidOperationException($"No bottle can be added in state {State}.");

            Board.AddBottle(bottle);
            addedBottles.Add(bottle);
            State = Evaluate();
            resultRaised = false;
            TryRaiseResult();
        }

        /// <summary>A shuffle can be used now (never once won): some bottle could be picked and would change.</summary>
        public bool CanShuffle => State != GameSessionState.Won && HasShuffleCandidates();

        /// <summary>
        /// Whether the Shuffle Booster may reorder <paramref name="bottle"/>: a bottle the player could pick from right now
        /// (the rules already exclude empty, completed, Color Reader, covered, locked and button-blocked bottles, and a
        /// hidden ball on top), that isn't a mechanism of its own (Magazine Bottle, Pressure Button or the bottle a button
        /// controls), holds no hidden Mystery Ball and no Key Ball (a new order would reveal or consume them), and holds
        /// at least two balls of two colors, so its look can actually change.
        /// </summary>
        public bool IsShuffleCandidate(Bottle bottle)
        {
            if (bottle == null || bottle.IsMagazine || bottle.IsPressureButton || Board.TryGetButtonControlling(bottle, out _)) return false;
            if (!planner.CanSelect(bottle)) return false;
            // Same answer as BottleShuffler.CanChange over the bottle's colors, without allocating: this runs every frame
            // through the HUD's Shuffle button state.
            bool twoColors = false;
            for (int i = 0; i < bottle.Count; i++)
            {
                Ball ball = bottle.GetBall(i);
                if (ball.IsHidden || ball.IsKey) return false;
                if (ball.ColorId != bottle.GetBall(0).ColorId) twoColors = true;
            }
            return twoColors;
        }

        /// <summary>The bottles a shuffle would change now, in board order.</summary>
        public List<Bottle> ShuffleCandidates()
        {
            var candidates = new List<Bottle>();
            foreach (Bottle bottle in Board.Bottles)
                if (IsShuffleCandidate(bottle)) candidates.Add(bottle);
            return candidates;
        }

        private bool HasShuffleCandidates()
        {
            foreach (Bottle bottle in Board.Bottles)
                if (IsShuffleCandidate(bottle)) return true;
            return false;
        }

        /// <summary>
        /// Shuffle Booster: gives <paramref name="target"/>, if it is a candidate (<see cref="IsShuffleCandidate"/>), a new
        /// order of its own balls with a different color sequence (<see cref="BottleShuffler"/>); every other bottle is left
        /// as it is. Clears the history (see the class summary) and re-evaluates the state. Nothing changes, and nothing
        /// should be consumed, when the result is not <see cref="ShuffleResult.Succeeded"/>. Register the animation
        /// (<see cref="BeginPresentation"/>) first, as with a move.
        /// </summary>
        public ShuffleResult Shuffle(Bottle target, Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (State == GameSessionState.Won || !IsShuffleCandidate(target) ||
                !Board.TryGetBottle(target.Id, out Bottle onBoard) || onBoard != target) return ShuffleResult.None;

            var before = new Ball[target.Count];
            var colors = new string[target.Count];
            for (int i = 0; i < before.Length; i++)
            {
                before[i] = target.GetBall(i);
                colors[i] = before[i].ColorId;
            }
            int[] order = BottleShuffler.CreateOrder(colors, random);
            var after = new Ball[before.Length];
            for (int i = 0; i < after.Length; i++) after[i] = before[order[i]];
            target.ReplaceContents(after);

            History.Clear();
            State = Evaluate();
            resultRaised = false;
            TryRaiseResult();
            return new ShuffleResult(new[] { new BottleShuffle(target, before, after) });
        }

        /// <summary>
        /// The terminal state, raised once per attempt after every registered animation has finished
        /// (e.g. the final bottle's lid has settled).
        /// </summary>
        public event Action<GameSessionState> ResultReady;

        /// <param name="board">Must be in its initial (level start) state; it is captured for restart.</param>
        public GameSession(Board board, ITransferRule rule)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            planner = new MovePlanner(rule ?? throw new ArgumentNullException(nameof(rule)));
            History = new MoveHistory();
            executor = new MoveExecutor(board, planner, History);
            // Validated levels never start with a hidden ball on top; if one does, it is simply shown revealed.
            board.RevealAccessibleTops();
            board.OpenSatisfiedCurtains(); // a completed bottle at the start opens its color's curtains at once
            initialSnapshot = board.CreateSnapshot();
            State = Evaluate();
        }

        public bool CanSelect(Bottle source) => executor.CanSelect(source);

        /// <summary>
        /// What moving from <paramref name="source"/> to <paramref name="destination"/> would do under the level's rules,
        /// without changing anything (the same validation <see cref="Execute"/> applies). Used by tutorial hints.
        /// </summary>
        public MovePlan Preview(Bottle source, Bottle destination) => executor.Preview(source, destination);

        /// <summary>
        /// Commits a move and re-evaluates the state. Only valid while <see cref="AcceptsInput"/>. Register the
        /// animation that shows the move (<see cref="BeginPresentation"/>) before calling this, so a terminal result
        /// waits for it.
        /// </summary>
        public MoveResult Execute(Bottle source, Bottle destination)
        {
            if (!AcceptsInput) throw new InvalidOperationException($"No moves can be made in state {State}.");

            MoveResult result = executor.Execute(source, destination);
            if (result.Succeeded)
            {
                State = Evaluate();
                TryRaiseResult();
            }
            return result;
        }

        /// <summary>
        /// Takes back the most recent committed move: restores the board to the snapshot taken before it, removes that
        /// history entry (undo itself is never recorded) and re-evaluates the state. <paramref name="relocations"/>
        /// lists the balls that changed place, top-first per bottle pair, for the presentation to animate. As with a
        /// move, register the undo animation (<see cref="BeginPresentation"/>) before calling this.
        /// </summary>
        public bool TryUndo(out List<BallRelocation> relocations)
        {
            relocations = null;
            if (!CanUndo || !History.TryPeek(out BoardSnapshot previous)) return false;

            BoardSnapshot current = Board.CreateSnapshot();
            Board.Restore(previous); // validates first; on failure nothing changes and the entry stays
            History.TryPop(out _);

            State = Evaluate();
            resultRaised = false;
            // Against what was actually restored: consumed keys stay out, so balls above them land a slot lower.
            relocations = BoardSnapshot.FindRelocations(current, Board.CreateSnapshot());
            TryRaiseResult();
            return true;
        }

        /// <summary>
        /// Back to the exact level start: ball distribution, completion states, history, and no booster bottles. The presentation layer
        /// must cancel its animations and resync its views (which ends with <see cref="ResetPresentation"/>).
        /// </summary>
        public void Restart()
        {
            Board.ResetLocksAndKeys(); // before restoring, so the initial snapshot puts every key back
            Restore(initialSnapshot);  // empties the added bottles first
            for (int i = addedBottles.Count - 1; i >= 0; i--)
                Board.RemoveBottle(addedBottles[i]);
            addedBottles.Clear();
            Board.OpenSatisfiedCurtains(); // as at the level's start
            State = Evaluate();
            History.Clear();
        }

        /// <summary>
        /// Restores any snapshot of this board (debug tools, future undo) and re-evaluates the state.
        /// History is left unchanged. Like <see cref="Restart"/>, the caller must resync the views.
        /// </summary>
        public void Restore(BoardSnapshot snapshot)
        {
            Board.Restore(snapshot);
            State = Evaluate();
            presentationsInFlight = 0;
            resultRaised = false;
        }

        public void BeginPresentation() => presentationsInFlight++;

        public void EndPresentation()
        {
            // Tolerates stray ends (e.g. a callback arriving after ResetPresentation) instead of going negative.
            if (presentationsInFlight > 0) presentationsInFlight--;
            TryRaiseResult();
        }

        /// <summary>
        /// Forgets all registered animations because they were cancelled (resync, restart) or none were started yet,
        /// then publishes a pending terminal result.
        /// </summary>
        public void ResetPresentation()
        {
            presentationsInFlight = 0;
            TryRaiseResult();
        }

        private GameSessionState Evaluate()
        {
            if (Board.IsSolved) return GameSessionState.Won;
            return MoveAvailability.HasAnyLegalMove(Board, planner) ? GameSessionState.Playing : GameSessionState.NoAvailableMoves;
        }

        private void TryRaiseResult()
        {
            if (State == GameSessionState.Playing || presentationsInFlight > 0 || resultRaised) return;
            resultRaised = true;
            ResultReady?.Invoke(State);
        }
    }
}
