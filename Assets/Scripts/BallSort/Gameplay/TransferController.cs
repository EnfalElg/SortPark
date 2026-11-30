
using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Orchestrates player input, transfers, undo and exclusive animations.
    ///
    /// Moves play out concurrently when they are independent: a committed move reserves the bottles it involves
    /// (<see cref="MoveFootprint"/> in <see cref="BottleReservations"/>) and is tracked as a <see cref="MovePresentation"/>
    /// until everything it set off has finished; meanwhile any other bottle can be selected and moved. A reserved bottle
    /// can't be picked up or poured into until its move is over (taps on it are ignored). The model is updated when a move
    /// is committed, in tap order, so rules, history and win/loss never depend on animation timing.
    ///
    /// What belongs to a move: Mystery Reveals and a Magazine Bottle's advance run alongside its pour; Key Balls it
    /// consumed are shown once it has landed (burst, key flight, cabinet opening) by an optional
    /// <see cref="IKeyActivationPresenter"/>; an optional <see cref="IMoveFollowUp"/> (Pressure Buttons, curtains) hears
    /// about the change and plays what follows the landing, for that move's bottles only.
    ///
    /// The selection (lift, put back), Undo and exclusive actions (boosters) still run one at a time: Undo and exclusive
    /// actions need a stable board, so they wait until no move is playing.
    /// </summary>
    public sealed class TransferController : IDisposable
    {
        // The selection and the one-at-a-time actions; committed moves are tracked separately (activeMoves).
        private enum State
        {
            Idle,
            Animating,      // a selection lifting or being put back, an Undo, or an exclusive action
            SourceSelected
        }

        private readonly GameSession session;
        private readonly BoardView boardView;
        private readonly BallTransferAnimator animator;
        private readonly BottleInput input;

        private readonly Action liftCompletedHandler;
        private readonly Action dropCompletedHandler;
        private readonly Action undoCompletedHandler;
        private readonly Predicate<Bottle> canSelect;

        private readonly HashSet<BottleView> closingLids =
            new HashSet<BottleView>();

        private State state = State.Idle;

        private BottleView selected;

        private List<BallView> selectedGroup = new List<BallView>();

        // Committed moves still playing out, and the bottles they hold.
        private readonly List<MovePresentation> activeMoves = new List<MovePresentation>();
        private readonly BottleReservations reservations = new BottleReservations();
        private readonly Action<MovePresentation> moveFinishedHandler;

        private readonly IKeyActivationPresenter keyPresenter;

        // Follow-up after the balls of an Undo or a put-back selection landed (Pressure Buttons); the generation drops a
        // callback of a follow-up cancelled by a resync. A move's follow-up is a part of its presentation.
        private readonly IMoveFollowUp followUp;
        private int followUpGeneration;

        // The bottle (and its linked one) of the selection being put back.
        private MoveFootprint dropFootprint;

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

        /// <summary>Something is animating: the selection, an Undo, an exclusive action, or a move playing out.</summary>
        public bool IsBusy => state == State.Animating || activeMoves.Count > 0;

        public bool CanUndo =>
            session.CanUndo && IsReadyForExclusive;

        /// <summary>Undo and exclusive actions may start: no move is playing out and the selection is at rest.</summary>
        public bool IsReadyForExclusive =>
            (state == State.Idle || state == State.SourceSelected) && activeMoves.Count == 0;

        /// <summary>Whether <paramref name="bottle"/> takes part in a move still playing out (it can't be used until that ends).</summary>
        public bool IsReserved(Bottle bottle) => reservations.IsReserved(bottle);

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
            undoCompletedHandler = HandleUndoCompleted;
            exclusiveCompletedHandler = HandleExclusiveCompleted;

            canSelect = bottle => !reservations.IsReserved(bottle) && session.CanSelect(bottle);
            moveFinishedHandler = HandleMoveFinished;
            this.keyPresenter = keyPresenter;
            this.followUp = followUp;

            input.Tapped += HandleTap;
        }

        public void Dispose()
        {
            if (input != null)
                input.Tapped -= HandleTap;
            CancelMoves(); // the level is gone: a tween finishing late must not touch it
        }

        // Every move stops listening and gives its bottles back.
        private void CancelMoves()
        {
            foreach (MovePresentation move in activeMoves) move.Cancel();
            activeMoves.Clear();
            reservations.Clear();
        }

        public void Resync()
        {
            ClearSelection();

            CancelMoves();
            followUpGeneration++;

            afterDrop = null;
            dropFootprint = null;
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
            followUp?.OnModelChanged(null);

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

            if (TryPlayFollowUp(null, () => { state = State.Idle; }))
            {
                session.EndPresentation();
                return;
            }

            state = State.Idle;
            session.EndPresentation();
        }

        // Plays the follow-up of an Undo's or a put-back selection's landed balls (registered as its own presentation);
        // 'finished' runs when it is done, unless a resync cancelled it. False if there is nothing to play.
        private bool TryPlayFollowUp(MoveFootprint involved, Action finished)
        {
            if (followUp == null) return false;

            int generation = ++followUpGeneration;
            session.BeginPresentation();
            bool playing = followUp.TryPlayAfterLanding(involved, () =>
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

            // A bottle still taking part in a move can't be picked up or poured into until that move is over: the tap is
            // ignored (the selection stays), which also makes repeated taps on a move's bottles harmless.
            if (tapped != null && reservations.IsReserved(tapped.Bottle))
            {
                ArmIdleAttention();
                return;
            }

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

            // The move holds its bottles (and linked ones) from now on; a linked bottle another move still holds makes the
            // tap wait like a tap on a reserved bottle.
            MoveFootprint footprint = MoveFootprint.Of(session.Board, source, destination.Bottle);
            if (!reservations.TryReserve(footprint))
                return;

            // The move's presentation, registered before the commit so a terminal result waits for all of it.
            session.BeginPresentation();

            MoveResult result = session.Execute(
                source,
                destination.Bottle
            );

            if (!result.Succeeded)
            {
                reservations.Release(footprint);
                session.EndPresentation();
                DropBack();
                return;
            }

            // The bottles the commit freed (opened cabinets, curtains) are shown opening as part of this move.
            footprint.AddFreedBy(session.Board, result);
            reservations.TryReserve(footprint); // they were locked or covered, so no other move can hold them

            var move = new MovePresentation(source, destination.Bottle, footprint, moveFinishedHandler);
            activeMoves.Add(move);
            move.BeginPart(); // the pour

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
            BottleView completedDestination = result.CompletedDestination ? destination : null;
            IReadOnlyList<KeyActivation> keys = result.KeyActivations;

            // Mystery Balls exposed by the committed move.
            IReadOnlyList<Ball> reveals = result.RevealedBalls;

            TransferStarted?.Invoke(source, destination.Bottle);

            ClearSelection();

            // The selection is free again: another independent move may start while this one plays out.
            state = State.Idle;

            // Released buttons react as the balls depart.
            followUp?.OnModelChanged(footprint);

            animator.PlayGroupTransfer(
                moving,
                remaining,
                sourceView,
                StackViews(source),
                destination,
                StackViews(destination.Bottle),
                result.FirstDestinationSlot,
                () => HandleTransferLanded(move, completedDestination, keys)
            );

            // Mystery Reveal starts at once, alongside the pour.
            if (reveals != null && reveals.Count > 0)
            {
                PlayReveals(move, reveals);
            }

            // The magazine's next ball rises while the taken one flies.
            if (boardView.TryGetMagazine(source, out MagazineBottleView magazine))
            {
                PlayMagazineAdvance(move, magazine, moving.Count > 0 ? moving[0] : null);
            }
        }

        private void DropBack()
        {
            BottleView bottleView = selected;
            List<BallView> group = selectedGroup;
            dropFootprint = MoveFootprint.Of(session.Board, bottleView.Bottle);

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
            MoveFootprint involved = dropFootprint;
            dropFootprint = null;

            // A ball put back on a button presses it again; input (and a pending undo) waits for it.
            if (TryPlayFollowUp(involved, () =>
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

        // The move's balls have landed: what follows the landing (button press, curtain opening, key activations) joins
        // the move, then the pour itself ends.
        private void HandleTransferLanded(MovePresentation move, BottleView completedDestination, IReadOnlyList<KeyActivation> keys)
        {
            if (move.IsCancelled)
                return;

            if (followUp != null)
            {
                move.BeginPart();
                if (!followUp.TryPlayAfterLanding(move.Footprint, move.EndPart))
                    move.EndPart();
            }

            if (keys != null && keys.Count > 0)
            {
                move.BeginPart();
                if (keyPresenter != null)
                    keyPresenter.Play(keys, move.EndPart);
                else
                    move.EndPart();
            }

            TransferCompleted?.Invoke(move.Source, move.Destination);

            // Keep original lid animation behavior: the completed bottle can't take part in a move anyway.
            if (completedDestination != null)
            {
                session.BeginPresentation();

                closingLids.Add(completedDestination);

                // The bottle has just become completed (set only on that transition): with its light effect.
                AudioManager.Play(SoundEffect.BottleComplete);
                completedDestination.PlayCompletion(() =>
                {
                    if (closingLids.Remove(completedDestination))
                    {
                        session.EndPresentation();
                    }
                });
            }

            move.EndPart(); // the pour
        }

        // Everything the move set off has finished: its bottles are free again, and a terminal result may now be shown.
        private void HandleMoveFinished(MovePresentation move)
        {
            activeMoves.Remove(move);
            reservations.Release(move.Footprint);
            session.EndPresentation();
        }

        // ---------------------------------------------------------
        // MYSTERY REVEAL
        // ---------------------------------------------------------

        private void PlayReveals(MovePresentation move, IReadOnlyList<Ball> reveals)
        {
            move.BeginPart();
            var allDone = new GroupCountdown(reveals.Count, move.EndPart);

            foreach (Ball ball in reveals)
            {
                boardView.PlayReveal(ball, allDone.Signal);
            }
        }

        // ---------------------------------------------------------
        // MAGAZINE BOTTLE
        // ---------------------------------------------------------

        private void PlayMagazineAdvance(MovePresentation move, MagazineBottleView magazine, BallView departing)
        {
            move.BeginPart();
            magazine.PlayAdvance(departing, move.EndPart);
        }

        // ---------------------------------------------------------
        // TEST SUPPORT
        // ---------------------------------------------------------

        internal void SimulateTap(BottleView tapped)
        {
            HandleTap(tapped, false);
        }

        internal BottleView SelectedBottle => selected;

        /// <summary>No selection is lifting or being put back, and no Undo or exclusive action runs: a tap is taken (tests).</summary>
        internal bool SelectionAtRest => state != State.Animating;

        /// <summary>Committed moves still playing out (tests).</summary>
        internal int ActiveMoveCount => activeMoves.Count;

        /// <summary>Bottles currently reserved by moves (tests).</summary>
        internal int ReservedBottleCount => reservations.Count;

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
