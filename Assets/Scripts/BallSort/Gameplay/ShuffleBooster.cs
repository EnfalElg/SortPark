using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Shuffle Booster, in two steps: activating it dims the board and keeps every bottle that could be shuffled bright
    /// (<see cref="ShuffleState.SelectingTarget"/>); tapping one of them reorders the balls inside that bottle only
    /// (<see cref="GameSession.Shuffle"/>), never between bottles, with the effect of <see cref="ShuffleBoosterView"/>
    /// (<see cref="ShuffleState.Shuffling"/>), then play resumes (<see cref="ShuffleState.Idle"/>).
    ///
    /// The whole interaction runs as one exclusive action of the <see cref="TransferController"/> (a lifted ball is put
    /// back first): normal selecting and pouring, Undo and the other boosters are unavailable from activation until the
    /// end. While selecting, taps reach this booster instead: a tap on a bottle that can't be shuffled (or on nothing)
    /// changes nothing and keeps the selection; pressing the booster again (<see cref="CancelSelection"/>) or a restart
    /// leaves it. Only the first valid tap counts.
    ///
    /// A level starts with <see cref="ShuffleBoosterSettings.UsesPerLevel"/> uses; exactly one is used by a successful
    /// shuffle, none by activating, cancelling or tapping an ineligible bottle. The shuffle clears the undo history (see
    /// <see cref="GameSession"/>). Restart restores the level but refunds nothing.
    /// </summary>
    public sealed class ShuffleBooster : IDisposable
    {
        private readonly GameSession session;
        private readonly TransferController transfers;
        private readonly BoardView boardView;
        private readonly BottleInput input;
        private readonly ShuffleBoosterView view;
        private readonly Random random;
        private Action finishExclusive; // ends the controller's exclusive action

        public ShuffleBooster(GameSession session, TransferController transfers, BoardView boardView, BottleInput input,
                              ShuffleBoosterView view, ShuffleBoosterSettings settings, Random random = null)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
            this.boardView = boardView ? boardView : throw new ArgumentNullException(nameof(boardView));
            this.input = input ? input : throw new ArgumentNullException(nameof(input));
            this.view = view ? view : throw new ArgumentNullException(nameof(view));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            this.random = random ?? new Random();
            Remaining = settings.UsesPerLevel;
            transfers.Resynced += Cancel;
        }

        /// <summary>A bottle was actually shuffled (the moment a use counts: inventory / coins are charged then).</summary>
        public event Action Used;

        /// <summary>Shuffles left in this level.</summary>
        public int Remaining { get; private set; }

        public ShuffleState State { get; private set; }

        public bool IsSelecting => State == ShuffleState.SelectingTarget;

        /// <summary>The picked bottle is being shuffled: nothing else may happen until it has settled.</summary>
        public bool IsShuffling => State == ShuffleState.Shuffling;

        /// <summary>The overlay is still up (selection, shuffle, or fading out).</summary>
        public bool IsAnimating => view.IsPlaying;

        public ShuffleBoosterView View => view;

        /// <summary>A use is left, the booster is idle, nothing is animating, input could be taken, and some bottle could change.</summary>
        public bool CanActivate => State == ShuffleState.Idle && Remaining > 0 && session.IsPresentationIdle && transfers.IsReadyForExclusive
                                   && !view.IsPlaying && session.CanShuffle;

        /// <summary>Enters target selection (nothing changes and nothing is used yet).</summary>
        public bool TryActivate()
        {
            if (!CanActivate) return false;
            return transfers.TryRunExclusive(BeginSelection);
        }

        /// <summary>The booster pressed again while selecting: back to play, nothing used.</summary>
        public bool CancelSelection()
        {
            if (State != ShuffleState.SelectingTarget) return false;
            input.Tapped -= HandleTap;
            State = ShuffleState.Idle;
            view.EndSelection();
            Finish();
            return true;
        }

        /// <summary>Restart / resync: leaves selection or the shuffle at once, every view at rest. Refunds nothing.</summary>
        public void Cancel()
        {
            input.Tapped -= HandleTap;
            State = ShuffleState.Idle;
            finishExclusive = null; // the controller resyncs itself
            view.Cancel();
        }

        /// <summary>Picks <paramref name="target"/> as if tapped (tests); false unless it was shuffled.</summary>
        internal bool SimulateTap(BottleView target) => TrySelect(target);

        public void Dispose()
        {
            if (input != null) input.Tapped -= HandleTap;
            if (transfers != null) transfers.Resynced -= Cancel;
        }

        private void BeginSelection(Action done)
        {
            var eligible = new List<BottleView>();
            foreach (Bottle bottle in session.ShuffleCandidates())
            {
                BottleView bottleView = boardView.GetBottleView(bottle.Id);
                if (bottleView != null) eligible.Add(bottleView);
            }
            if (eligible.Count == 0)
            {
                done();
                return;
            }

            finishExclusive = done;
            State = ShuffleState.SelectingTarget;
            view.BeginSelection(eligible);
            input.Tapped += HandleTap;
        }

        private void HandleTap(BottleView tapped, bool overUI)
        {
            if (!overUI) TrySelect(tapped);
        }

        // The first tap on an eligible bottle shuffles it; any other tap is ignored and the selection goes on.
        private bool TrySelect(BottleView tapped)
        {
            if (State != ShuffleState.SelectingTarget || tapped == null || !session.IsShuffleCandidate(tapped.Bottle)) return false;

            ShuffleResult result = session.Shuffle(tapped.Bottle, random);
            if (!result.Succeeded) return false;
            input.Tapped -= HandleTap;
            State = ShuffleState.Shuffling;
            Remaining--;
            Used?.Invoke();
            view.PlayShuffle(result.Bottles[0], () =>
            {
                State = ShuffleState.Idle;
                Finish();
            });
            return true;
        }

        private void Finish()
        {
            Action done = finishExclusive;
            finishExclusive = null;
            done?.Invoke();
        }
    }

    /// <summary>Where the Shuffle Booster's interaction is.</summary>
    public enum ShuffleState
    {
        /// <summary>Normal gameplay.</summary>
        Idle,

        /// <summary>The board is dimmed, eligible bottles are bright, waiting for the player to pick one.</summary>
        SelectingTarget,

        /// <summary>The picked bottle is shaking and its balls change places.</summary>
        Shuffling
    }
}
