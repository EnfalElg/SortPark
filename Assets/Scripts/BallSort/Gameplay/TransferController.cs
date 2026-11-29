
using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Orchestrates player input, transfers, undo and exclusive animations.
    /// Mystery Reveal runs concurrently with the transfer that exposes it.
    /// Key Balls the move consumed are shown once the transfer has landed (burst, key flight, cabinet opening), by an
    /// optional <see cref="IKeyActivationPresenter"/>.
    /// A move out of a Magazine Bottle also plays the magazine's advance alongside the transfer: the next reserve ball
    /// rises into the tube (or the empty magazine settles), so the new ball can't be picked up until it rests.
    /// An optional <see cref="IMoveFollowUp"/> (Pressure Buttons) hears about every committed move and Undo, and plays
    /// what follows once the balls have landed; input stays locked until it finishes.
    /// Input remains locked until all of them finish (a cabinet counts as finished once its door has retracted).
    /// </summary>
    public sealed class TransferController : IDisposable
    {
        private enum State
        {
            Idle,
            Animating,
            SourceSelected
        }

        private readonly GameSession session;
        private readonly BoardView boardView;
        private readonly BallTransferAnimator animator;
        private readonly BottleInput input;

        private readonly Action liftCompletedHandler;
        private readonly Action dropCompletedHandler;
        private readonly Action transferCompletedHandler;
        private readonly Action undoCompletedHandler;
        private readonly Predicate<Bottle> canSelect;

        private readonly HashSet<BottleView> closingLids =
            new HashSet<BottleView>();

        private State state = State.Idle;

        private BottleView selected;

        private List<BallView> selectedGroup = new List<BallView>();

        private Bottle lastSource;
        private Bottle lastDestination;
        private BottleView completedDestination;

        // Transfer and Mystery Reveal can now run simultaneously.
        private bool transferAnimationRunning;
        private bool revealAnimationRunning;

        // Key Balls consumed by the running transfer, shown after it lands; the generation drops callbacks of a
        // presentation cancelled by a resync.
        private readonly IKeyActivationPresenter keyPresenter;
        private IReadOnlyList<KeyActivation> pendingKeys;
        private bool keyAnimationRunning;
        private int keyGeneration;

        // Magazine Bottle advance (next ball emerging / exhausting) of the running move; the generation drops its
        // callback once a resync cancelled it.
        private bool magazineAnimationRunning;
        private int magazineGeneration;

        // Follow-up after the balls of a move or Undo landed (Pressure Buttons); the generation drops a callback of a
        // follow-up cancelled by a resync.
        private readonly IMoveFollowUp followUp;
        private int followUpGeneration;
        private bool followUpRunning;

        private Action afterDrop;
        private readonly Action exclusiveCompletedHandler;

        // Undo out of bottles with their own lid (Color Readers): the lids held open until the undo lands, and a
        // generation that invalidates lid-ready callbacks of an undo cancelled by a resync.
        private readonly List<IBottleMouthGate> undoGates = new List<IBottleMouthGate>();
        private int undoGeneration;

        public event Action<Bottle, Bottle> TransferCompleted;

        /// <summary>
        /// The selected source changed: the bottle whose top group was just picked up, or null once the selection
        /// ends (move committed, cancelled, rejected, before an undo or exclusive action, resync).
        /// </summary>
        public event Action<Bottle> SelectionChanged;

        /// <summary>
        /// A move was committed and its balls start travelling (source, destination). Raised before the selection is
        /// cleared; <see cref="TransferCompleted"/> follows when they land, unless a resync cancels the animation.
        /// </summary>
        public event Action<Bottle, Bottle> TransferStarted;

        /// <summary>Every animation was cancelled and the views snapped to the model (restart, snapshot restore, debug).</summary>
        public event Action Resynced;

        /// <summary>
        /// Optional gate consulted before every gameplay tap (args: selected source or null, tapped bottle or null for empty
        /// space). Returning false ignores the tap entirely, as if it never happened. It can only filter taps; moves are
        /// still validated by the session's rules. Used by guided tutorials and blocker introductions; null = no gate.
        /// </summary>
        public Func<Bottle, Bottle, bool> TapFilter { get; set; }

        private bool suppressIdleAttention;

        /// <summary>
        /// While true the lifted balls never play their idle attention wiggle (tutorial overlays). Setting it stops a
        /// running wiggle; clearing it re-arms the timer if a selection is waiting.
        /// </summary>
        public bool SuppressIdleAttention
        {
            get => suppressIdleAttention;
            set
            {
                if (suppressIdleAttention == value) return;
                suppressIdleAttention = value;
                if (value) animator.StopIdleAttention();
                else ArmIdleAttention();
            }
        }

        public bool IsBusy => state == State.Animating;

        public bool CanUndo =>
            session.CanUndo && IsReadyForExclusive;

        public bool IsReadyForExclusive =>
            state == State.Idle || state == State.SourceSelected;

        public TransferController(
            GameSession session,
            BoardView boardView,
            BallTransferAnimator animator,
            BottleInput input,
            IKeyActivationPresenter keyPresenter = null,
            IMoveFollowUp followUp = null)
        {
            this.session = session ??
                throw new ArgumentNullException(nameof(session));

            this.boardView = boardView
                ? boardView
                : throw new ArgumentNullException(nameof(boardView));

            this.animator = animator
                ? animator
                : throw new ArgumentNullException(nameof(animator));

            this.input = input
                ? input
                : throw new ArgumentNullException(nameof(input));

            liftCompletedHandler = HandleLiftCompleted;
            dropCompletedHandler = HandleDropCompleted;
            transferCompletedHandler = HandleTransferCompleted;
            undoCompletedHandler = HandleUndoCompleted;
            exclusiveCompletedHandler = HandleExclusiveCompleted;

            canSelect = session.CanSelect;
            this.keyPresenter = keyPresenter;
            this.followUp = followUp;

            input.Tapped += HandleTap;
        }

        public void Dispose()
        {
            if (input != null)
                input.Tapped -= HandleTap;
        }

        public void Resync()
        {
            ClearSelection();

            completedDestination = null;

            transferAnimationRunning = false;
            revealAnimationRunning = false;
            keyAnimationRunning = false;
            pendingKeys = null;
            keyGeneration++;
            magazineAnimationRunning = false;
            magazineGeneration++;
            followUpGeneration++;
            followUpRunning = false;

            afterDrop = null;
            closingLids.Clear();

            // The gates reset themselves on Resynced; pending lid-ready callbacks become stale.
            undoGeneration++;
            undoGates.Clear();

            boardView.SnapAllToModel();

            state = State.Idle;

            Resynced?.Invoke();

            session.ResetPresentation();
        }

        public bool TryUndo()
        {
            if (!CanUndo)
                return false;

            RunAfterSelection(StartUndo);
            return true;
        }

        public bool TryRunExclusive(Action<Action> animation)
        {
            if (animation == null)
                throw new ArgumentNullException(nameof(animation));

            if (!IsReadyForExclusive)
                return false;

            RunAfterSelection(() =>
            {
                state = State.Animating;

                session.BeginPresentation();

                animation(exclusiveCompletedHandler);
            });

            return true;
        }

        private void RunAfterSelection(Action action)
        {
            if (state == State.SourceSelected)
            {
                afterDrop = action;
                DropBack();
            }
            else
            {
                action();
            }
        }

        private void HandleExclusiveCompleted()
        {
            if (state != State.Animating)
                return;

            state = State.Idle;
            session.EndPresentation();
        }

        private void StartUndo()
        {
            if (!session.CanUndo)
                return;

            session.BeginPresentation();

            if (!session.TryUndo(out List<BallRelocation> relocations))
            {
                session.EndPresentation();
                return;
            }

            // Restore hidden Mystery Ball appearances immediately.
            boardView.SyncBallAppearances();
            followUp?.OnModelChanged();

            foreach (BottleView changed
                     in boardView.SyncBottleStatesAfterUndo())
            {
                if (closingLids.Remove(changed))
                    session.EndPresentation();
            }

            state = State.Animating;

            if (!PlayUndoAnimation(relocations))
            {
                boardView.SnapAllToModel();
                HandleUndoCompleted();
            }
        }

        private bool PlayUndoAnimation(
            List<BallRelocation> relocations)
        {
            var groups = new List<List<BallRelocation>>();

            foreach (BallRelocation r in relocations)
            {
                List<BallRelocation> last =
                    groups.Count > 0
                        ? groups[groups.Count - 1]
                        : null;

                if (last != null &&
                    last[0].FromBottleId == r.FromBottleId &&
                    last[0].ToBottleId == r.ToBottleId)
                {
                    last.Add(r);
                }
                else
                {
                    groups.Add(
                        new List<BallRelocation> { r }
                    );
                }
            }

            if (groups.Count == 0)
                return false;

            foreach (List<BallRelocation> group in groups)
            {
                Bottle from = boardView
                    .GetBottleView(group[0].FromBottleId)
                    .Bottle;

                for (int k = 0; k < group.Count; k++)
                {
                    if (group[k].FromSlot !=
                        from.Count + group.Count - 1 - k)
                    {
                        return false;
                    }

                    if (group[k].ToSlot !=
                        group[0].ToSlot + k)
                    {
                        return false;
                    }
                }
            }

            var landed = new GroupCountdown(
                groups.Count,
                undoCompletedHandler
            );

            int generation = ++undoGeneration;

            foreach (List<BallRelocation> group in groups)
            {
                BottleView fromView = boardView.GetBottleView(
                    group[0].FromBottleId
                );

                BottleView toView = boardView.GetBottleView(
                    group[0].ToBottleId
                );

                var moving = new List<BallView>(group.Count);

                foreach (BallRelocation r in group)
                {
                    session.Board.TryGetBall(
                        r.BallId,
                        out Ball ball
                    );

                    moving.Add(boardView.GetBallView(ball));
                }

                int toSlot = group[0].ToSlot;

                void Play() => animator.PlayUndoTransfer(
                    moving,
                    fromView,
                    toView,
                    StackViews(toView.Bottle),
                    toSlot,
                    landed.Signal
                );

                // A bottle with its own lid (Color Reader): the balls leave only once it is open enough.
                IBottleMouthGate gate = fromView.MouthGate;
                if (gate == null)
                {
                    Play();
                    continue;
                }

                undoGates.Add(gate);
                gate.OpenForExit(() =>
                {
                    if (generation == undoGeneration)
                        Play();
                });
            }

            return true;
        }

        private void HandleUndoCompleted()
        {
            // Every ball has left and landed: the lids may close.
            foreach (IBottleMouthGate gate in undoGates)
                gate.EndExit();
            undoGates.Clear();

            if (TryPlayFollowUp(() => { state = State.Idle; }))
            {
                session.EndPresentation();
                return;
            }

            state = State.Idle;
            session.EndPresentation();
        }

        // Plays the follow-up of landed balls (registered as its own presentation); 'finished' runs when it is done,
        // unless a resync cancelled it. False if there is nothing to play.
        private bool TryPlayFollowUp(Action finished)
        {
            if (followUp == null) return false;

            int generation = ++followUpGeneration;
            session.BeginPresentation();
            bool playing = followUp.TryPlayAfterLanding(() =>
            {
                if (generation != followUpGeneration) return;
                session.EndPresentation();
                finished();
            });
            if (!playing) session.EndPresentation();
            return playing;
        }

        private void HandleTap(BottleView tapped, bool overUI)
        {
            // Any tap is an interaction: the waiting balls stop wiggling at once (and re-arm below if still selected).
            animator.StopIdleAttention();

            bool acceptingInput =
                session.AcceptsInput &&
                (state == State.Idle ||
                 state == State.SourceSelected);

            if (acceptingInput && !overUI && TapFilter != null &&
                !TapFilter(selected != null ? selected.Bottle : null, tapped != null ? tapped.Bottle : null))
            {
                ArmIdleAttention();
                return;
            }

            TapAction action = TapRules.Decide(
                acceptingInput,
                overUI,
                selected != null ? selected.Bottle : null,
                tapped != null ? tapped.Bottle : null,
                canSelect
            );

            // A bottle picked up, a destination chosen, or a selection put back: one light tick.
            if (action != TapAction.Ignore) Haptics.Tap();

            switch (action)
            {
                case TapAction.Select:
                    Select(tapped);
                    break;

                case TapAction.Move:
                    TryTransferTo(tapped);
                    break;

                case TapAction.Cancel:
                    DropBack();
                    break;
            }

            ArmIdleAttention();
        }

        // The selection rests at its hover points: wiggle after a while without interaction.
        private void ArmIdleAttention()
        {
            if (state == State.SourceSelected && !suppressIdleAttention && selectedGroup.Count > 0)
                animator.StartIdleAttention(selectedGroup);
        }

        private void Select(BottleView source)
        {
            Bottle bottle = source.Bottle;

            int groupSize = MovePlanner.CountTopGroup(bottle);

            selectedGroup = new List<BallView>(groupSize);

            for (int k = 0; k < groupSize; k++)
            {
                selectedGroup.Add(
                    boardView.GetBallView(
                        bottle.GetBall(bottle.Count - 1 - k)
                    )
                );
            }

            selected = source;
            state = State.Animating;

            SelectionChanged?.Invoke(bottle);

            animator.PlayGroupLift(
                selectedGroup,
                source,
                liftCompletedHandler
            );
        }

        // ---------------------------------------------------------
        // TRANSFER + MYSTERY REVEAL
        // ---------------------------------------------------------

        private void TryTransferTo(BottleView destination)
        {
            Bottle source = selected.Bottle;

            // Register transfer presentation before committing move.
            session.BeginPresentation();

            MoveResult result = session.Execute(
                source,
                destination.Bottle
            );

            if (!result.Succeeded)
            {
                session.EndPresentation();
                DropBack();
                return;
            }

            // Balls that will move to the destination.
            var moving = new List<BallView>(
                result.MovedBalls.Count
            );

            foreach (Ball ball in result.MovedBalls)
            {
                moving.Add(boardView.GetBallView(ball));
            }

            // Balls that remain in the source after a partial move.
            var remaining = new List<BallView>();

            for (int k = moving.Count;
                 k < selectedGroup.Count;
                 k++)
            {
                remaining.Add(selectedGroup[k]);
            }

            BottleView sourceView = selected;

            lastSource = source;
            lastDestination = destination.Bottle;

            completedDestination =
                result.CompletedDestination
                    ? destination
                    : null;

            // Mystery Balls exposed by the committed move.
            IReadOnlyList<Ball> reveals = result.RevealedBalls;

            TransferStarted?.Invoke(source, destination.Bottle);

            ClearSelection();

            state = State.Animating;

            // Track the two independent animations.
            transferAnimationRunning = true;

            revealAnimationRunning =
                reveals != null && reveals.Count > 0;

            // Key Balls the move consumed: shown once the transfer has landed.
            pendingKeys = result.KeyActivations;
            keyAnimationRunning = pendingKeys.Count > 0;

            // Released buttons react as the balls depart.
            followUp?.OnModelChanged();

            // Start the transfer animation.
            animator.PlayGroupTransfer(
                moving,
                remaining,
                sourceView,
                StackViews(source),
                destination,
                StackViews(destination.Bottle),
                result.FirstDestinationSlot,
                transferCompletedHandler
            );

            // NEW:
            // Start Mystery Reveal immediately, without waiting
            // for transfer landing or bounce animations.
            if (revealAnimationRunning)
            {
                PlayReveals(reveals);
            }

            // The magazine's next ball rises while the taken one flies.
            if (boardView.TryGetMagazine(source, out MagazineBottleView magazine))
            {
                PlayMagazineAdvance(magazine, moving.Count > 0 ? moving[0] : null);
            }
        }

        private void DropBack()
        {
            BottleView bottleView = selected;
            List<BallView> group = selectedGroup;

            ClearSelection();

            state = State.Animating;

            animator.PlayGroupReturn(
                group,
                StackViews(bottleView.Bottle),
                bottleView,
                dropCompletedHandler
            );
        }

        private void ClearSelection()
        {
            bool hadSelection = selected != null;
            animator.StopIdleAttention();

            selected = null;
            selectedGroup = new List<BallView>();

            if (hadSelection)
                SelectionChanged?.Invoke(null);
        }

        private List<BallView> StackViews(Bottle bottle)
        {
            var views = new List<BallView>(bottle.Count);

            for (int i = 0; i < bottle.Count; i++)
            {
                views.Add(
                    boardView.GetBallView(bottle.GetBall(i))
                );
            }

            return views;
        }

        private void HandleLiftCompleted()
        {
            state = State.SourceSelected;
            ArmIdleAttention();
        }

        private void HandleDropCompleted()
        {
            Action next = afterDrop;
            afterDrop = null;

            // A ball put back on a button presses it again; input (and a pending undo) waits for it.
            if (TryPlayFollowUp(() =>
            {
                state = State.Idle;
                next?.Invoke();
            }))
                return;

            state = State.Idle;
            next?.Invoke();
        }

        // ---------------------------------------------------------
        // TRANSFER COMPLETION
        // ---------------------------------------------------------

        private void HandleTransferCompleted()
        {
            // Transfer landed, but Mystery Reveal or a key activation may still run.
            transferAnimationRunning = false;

            // A ball that landed on a button presses it; input waits for it like for any animation of the move.
            followUpRunning = true; // before playing: the follow-up may finish at once
            if (!TryPlayFollowUp(() =>
            {
                followUpRunning = false;
                if (!transferAnimationRunning && !revealAnimationRunning && !keyAnimationRunning &&
                    !magazineAnimationRunning && state == State.Animating)
                    state = State.Idle;
            }))
            {
                followUpRunning = false;
            }

            if (keyAnimationRunning)
            {
                PlayKeyActivations();
            }
            else if (!revealAnimationRunning && !magazineAnimationRunning && !followUpRunning)
            {
                state = State.Idle;
            }

            TransferCompleted?.Invoke(
                lastSource,
                lastDestination
            );

            BottleView completed = completedDestination;
            completedDestination = null;

            // Keep original lid animation behavior.
            if (completed != null)
            {
                session.BeginPresentation();

                closingLids.Add(completed);

                // The bottle has just become completed (set only on that transition): with its light effect.
                AudioManager.Play(SoundEffect.BottleComplete);
                completed.PlayCompletion(() =>
                {
                    if (closingLids.Remove(completed))
                    {
                        session.EndPresentation();
                    }
                });
            }

            // Release the transfer presentation registration.
            session.EndPresentation();
        }

        // ---------------------------------------------------------
        // KEY BALLS
        // ---------------------------------------------------------

        private void PlayKeyActivations()
        {
            IReadOnlyList<KeyActivation> keys = pendingKeys;
            pendingKeys = null;
            int generation = keyGeneration;

            session.BeginPresentation();

            void Opened()
            {
                if (generation != keyGeneration)
                    return;

                keyAnimationRunning = false;
                session.EndPresentation();

                if (!transferAnimationRunning &&
                    !revealAnimationRunning &&
                    !magazineAnimationRunning &&
                    !followUpRunning &&
                    state == State.Animating)
                {
                    state = State.Idle;
                }
            }

            if (keyPresenter != null)
                keyPresenter.Play(keys, Opened);
            else
                Opened();
        }

        // ---------------------------------------------------------
        // MYSTERY REVEAL
        // ---------------------------------------------------------

        private void PlayReveals(
            IReadOnlyList<Ball> reveals)
        {
            var allDone = new GroupCountdown(
                reveals.Count,
                HandleRevealsCompleted
            );

            foreach (Ball ball in reveals)
            {
                // Register every reveal independently.
                session.BeginPresentation();

                boardView.PlayReveal(
                    ball,
                    () =>
                    {
                        allDone.Signal();
                        session.EndPresentation();
                    }
                );
            }
        }

        private void HandleRevealsCompleted()
        {
            revealAnimationRunning = false;

            // Unlock input only after every animation of the move finishes.
            if (!transferAnimationRunning &&
                !keyAnimationRunning &&
                !magazineAnimationRunning &&
                !followUpRunning &&
                state == State.Animating)
            {
                state = State.Idle;
            }
        }

        // ---------------------------------------------------------
        // MAGAZINE BOTTLE
        // ---------------------------------------------------------

        private void PlayMagazineAdvance(MagazineBottleView magazine, BallView departing)
        {
            magazineAnimationRunning = true;
            int generation = ++magazineGeneration;

            session.BeginPresentation();

            magazine.PlayAdvance(departing, () =>
            {
                if (generation != magazineGeneration)
                    return;

                magazineAnimationRunning = false;
                session.EndPresentation();

                if (!transferAnimationRunning &&
                    !revealAnimationRunning &&
                    !keyAnimationRunning &&
                    !followUpRunning &&
                    state == State.Animating)
                {
                    state = State.Idle;
                }
            });
        }

        // ---------------------------------------------------------
        // TEST SUPPORT
        // ---------------------------------------------------------

        internal void SimulateTap(BottleView tapped)
        {
            HandleTap(tapped, false);
        }

        internal BottleView SelectedBottle => selected;

        // ---------------------------------------------------------
        // GROUP COUNTDOWN
        // ---------------------------------------------------------

        private sealed class GroupCountdown
        {
            private readonly Action done;
            private int pending;

            public readonly Action Signal;

            public GroupCountdown(
                int count,
                Action done)
            {
                pending = count;
                this.done = done;

                Signal = HandleSignal;
            }

            private void HandleSignal()
            {
                if (--pending == 0)
                {
                    done?.Invoke();
                }
            }
        }
    }
}
