using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The board's Pressure Buttons on screen (<see cref="PressureButton"/>). Each pair is drawn by one fixed assembly, the
    /// button bottle's view (<see cref="PressureButtonView"/>); this makes the assembly's SlidingLid the controlled
    /// bottle's own lid (<see cref="PressureLidController"/>) and plays each button as one mechanism. Two things are kept
    /// apart:
    ///   - the platform and the light show where the button's ball is right now: lifting it (selecting) lets the
    ///     platform spring up and turns the light grey; a ball landing on the button (move, Undo, or put back after a
    ///     cancel or rejected move) starts pressing the platform the moment it first touches it, while its own bounce
    ///     continues on the sinking platform (<see cref="ILandingSurface"/>), and the light turns white; input waits
    ///     until the press has settled (<see cref="IMoveFollowUp.TryPlayAfterLanding"/>);
    ///   - the lid follows the committed model only: it opens when a ball has been pressed onto an empty button, and
    ///     closes only once a committed move or Undo that emptied the button has landed (and no ball passes through the
    ///     controlled bottle any more). Selecting, cancelling or a rejected move never touch the lid.
    /// The model is never changed by any of this: selection stays a view matter, and the controlled bottle is playable
    /// exactly while the committed button holds a ball (<see cref="PressureButtonRule"/>), whatever the platform shows.
    ///
    /// A resync (restart, snapshot restore) shows each pair as the model has it at once; the press runs on the ball's own
    /// motion and the rise on the button's tween, so neither outlives a resync, and the controller drops their callbacks
    /// by generation; delayed lid steps are dropped by this view's generation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PressureButtonsView : MonoBehaviour, IMoveFollowUp
    {
        [SerializeField] private PressureButtonSettings settings;

        private readonly List<Pair> pairs = new List<Pair>();
        private BoardView boardView;
        private TransferController transfers;
        private int generation; // a resync drops every delayed light / lid step still pending
        private readonly HashSet<Pair> closing = new HashSet<Pair>(); // emptied by a committed move / Undo: lid closes once it lands
        private readonly Dictionary<Pair, Pressing> pressing = new Dictionary<Pair, Pressing>(); // presses started at contact

        // A press under way: finished once the platform rests and the lid is open (or stays shut on a completed bottle).
        private sealed class Pressing
        {
            private int pending = 2;
            private Action finished;

            public bool IsFinished => pending <= 0;

            public void Signal()
            {
                if (--pending > 0) return;
                Action callback = finished;
                finished = null;
                callback?.Invoke();
            }

            /// <summary>Runs <paramref name="callback"/> once finished (at once if it already is).</summary>
            public void Then(Action callback)
            {
                if (IsFinished) callback();
                else finished += callback;
            }
        }

        public PressureButtonSettings Settings => settings;
        public IReadOnlyList<Pair> Pairs => pairs;

        /// <summary>Whether the lid of <paramref name="pair"/> waits for the move that emptied its button to land before closing.</summary>
        public bool IsLidClosePending(Pair pair) => closing.Contains(pair);

        /// <summary>One button, its controlled bottle, and the assembly's lid and light.</summary>
        public sealed class Pair
        {
            public PressureButton Model { get; internal set; }
            public PressureButtonView Button { get; internal set; }
            public BottleView ButtonView { get; internal set; }
            public BottleView ControlledView { get; internal set; }
            public PressureLidController Controlled { get; internal set; }
            public PressureConnectionView Connection { get; internal set; }
        }

        /// <summary>
        /// Attaches every pair of <paramref name="board"/> to the views <paramref name="boardView"/> built, follows
        /// <paramref name="transfers"/> and shows the model. Call once, after the controller exists.
        /// </summary>
        public void Build(Board board, BoardView boardView, TransferController transfers)
        {
            this.boardView = boardView ? boardView : throw new ArgumentNullException(nameof(boardView));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));

            Color light = settings != null ? settings.LightColor : Color.white;
            foreach (PressureButton model in board.PressureButtons)
            {
                BottleView buttonHost = boardView.GetBottleView(model.Button.Id);
                BottleView controlledHost = boardView.GetBottleView(model.Controlled.Id);
                PressureButtonView button = buttonHost != null ? buttonHost.GetComponent<PressureButtonView>() : null;
                if (button == null || controlledHost == null || button.ControlledLid == null || button.Connection == null)
                {
                    Debug.LogError($"{name}: no assembly for pressure button '{model.Id}'. Are the Pressure Button prefabs assigned to the BoardView? " +
                                   "Run Tools ▸ Ball Sort ▸ Rebuild Pressure Button.", this);
                    continue;
                }

                button.name = $"Pressure Button '{model.Id}'";
                PressureLidController controlled = button.ControlledLid;
                controlled.Bind(controlledHost, transfers, light);
                var pair = new Pair { Model = model, Button = button, ButtonView = buttonHost, ControlledView = controlledHost, Controlled = controlled, Connection = button.Connection };
                button.BallContact += ball => HandleContact(pair, ball);
                pairs.Add(pair);
            }

            transfers.Resynced += SnapToModel;
            transfers.SelectionChanged += HandleSelectionChanged;
            SnapToModel();
        }

        private void OnDestroy()
        {
            if (transfers == null) return;
            transfers.Resynced -= SnapToModel;
            transfers.SelectionChanged -= HandleSelectionChanged;
        }

        /// <summary>Each pair exactly as the model has it, without animation; the button's ball back on its platform.</summary>
        public void SnapToModel()
        {
            generation++;
            closing.Clear();
            pressing.Clear();
            foreach (Pair pair in pairs)
            {
                bool pressed = pair.Model.IsPressed;
                pair.Button.SnapTo(pressed);
                pair.Connection.SnapLit(pressed);
                pair.Controlled.SnapActive(pressed);
                // The board placed the ball before the platform moved: put it on the platform as it is now.
                Bottle button = pair.Model.Button;
                if (!button.IsEmpty) boardView.GetBallView(button.Top).SnapTo(pair.ButtonView.GetSlotPosition(0));
            }
        }

        // A button's ball was picked up: the platform springs up under it and the light turns grey; the lid and the
        // model are untouched. The end of a selection needs nothing here: a put-back ball presses the button again when
        // it lands (TryPlayAfterLanding), a committed move is handled by OnModelChanged.
        private void HandleSelectionChanged(Bottle selected)
        {
            if (selected == null || !selected.IsPressureButton) return;
            foreach (Pair pair in pairs)
            {
                if (pair.Model.Button == selected && pair.Button.ShowsPressed) Rise(pair);
            }
        }

        public void OnModelChanged(MoveFootprint involved)
        {
            foreach (Pair pair in pairs)
            {
                if (!Involves(involved, pair)) continue; // another move's pair: it follows its own move
                if (pair.Model.IsPressed)
                {
                    closing.Remove(pair);
                    pair.Controlled.Refresh(); // e.g. an Undo took a completion back
                    continue;
                }
                if (pair.Button.ShowsPressed) Rise(pair); // an Undo takes the ball off: up as it departs
                if (pair.Controlled.IsActive) closing.Add(pair); // the lid stays open until the balls have landed
            }
        }

        public bool TryPlayAfterLanding(MoveFootprint involved, Action done)
        {
            foreach (Pair pair in pairs)
            {
                if (Involves(involved, pair) && closing.Remove(pair) && !pair.Model.IsPressed) CloseLid(pair);
            }

            // Wait for every press: those already sinking since their ball's first contact, and (should a ball have arrived
            // without touching, e.g. snapped) one started now.
            var waiting = new List<Pressing>();
            foreach (Pair pair in pairs)
            {
                if (!pair.Model.IsPressed || !Involves(involved, pair)) continue;
                if (!pressing.TryGetValue(pair, out Pressing press))
                {
                    if (pair.Button.ShowsPressed) continue;
                    press = new Pressing();
                    Press(pair, boardView.GetBallView(pair.Model.Button.Top), press.Signal, onContact: false);
                }
                pressing.Remove(pair);
                if (!press.IsFinished) waiting.Add(press);
            }
            if (waiting.Count == 0) return false;

            int pending = waiting.Count;
            foreach (Pressing press in waiting)
            {
                press.Then(() =>
                {
                    if (--pending == 0) done?.Invoke();
                });
            }
            return true;
        }

        // A pair belongs to a move when its button or its controlled bottle does (null: every move, e.g. an Undo).
        private static bool Involves(MoveFootprint involved, Pair pair) =>
            involved == null || involved.Contains(pair.Model.Button) || involved.Contains(pair.Model.Controlled);

        // The committed button holds this ball and it has just touched the raised platform: the press starts now, under
        // its bounce.
        private void HandleContact(Pair pair, BallView ball)
        {
            Bottle button = pair.Model.Button;
            if (!pair.Model.IsPressed || pair.Button.ShowsPressed || boardView.GetBallView(button.Top) != ball) return;
            var press = new Pressing();
            pressing[pair] = press;
            Press(pair, ball, press.Signal, onContact: true);
        }

        // Platform (with the ball resting on it, or under its bounce on contact), then the light, then the lid; 'signal'
        // fires twice: once the platform rests, once the lid is open.
        private void Press(Pair pair, BallView ball, Action signal, bool onContact)
        {
            int playing = generation;
            bool lidRequested = false;
            void LightOn()
            {
                if (lidRequested) return;
                lidRequested = true;
                pair.Connection.SetLit(true);
                float delay = settings != null ? settings.LidOpenDelay : 0f;
                if (delay <= 0f) pair.Controlled.SetActive(true, signal);
                else DOVirtual.DelayedCall(delay, () =>
                {
                    if (playing == generation) pair.Controlled.SetActive(true, signal);
                }).SetLink(pair.Controlled.gameObject);
            }
            void Pressed()
            {
                LightOn(); // never skipped, even if the press ended early
                signal();
            }
            if (onContact) pair.Button.PlayPressOnContact(ball, LightOn, Pressed);
            else pair.Button.PlayPress(ball, LightOn, Pressed);
        }

        // The platform springs up and the light turns grey (the ball is lifted or leaving); the lid is not touched.
        private void Rise(Pair pair) => pair.Button.PlayRelease(() => pair.Connection.SetLit(false));

        // The committed move or Undo that emptied the button has landed: the lid closes (after any ball still passing
        // through the controlled bottle, which its controller holds it open for).
        private void CloseLid(Pair pair)
        {
            int playing = generation;
            float delay = settings != null ? settings.LidCloseDelay : 0f;
            if (delay <= 0f) pair.Controlled.SetActive(false);
            else DOVirtual.DelayedCall(delay, () =>
            {
                if (playing == generation && !pair.Model.IsPressed) pair.Controlled.SetActive(false);
            }).SetLink(pair.Controlled.gameObject);
        }
    }
}
