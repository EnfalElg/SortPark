using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Extra Bottle booster (free for now): adds one empty bottle to the row with the fewest bottles that has room.
    ///
    /// The board scale never changes during normal play: the level's fitted scale and placement (its
    /// <see cref="BoardFrame"/>) are kept for the whole attempt, so the booster is available only while some existing row
    /// can take one more bottle there (<see cref="HasRoom"/>). The level fit keeps room for exactly one such insertion
    /// (<see cref="PlanReservation"/>), so the first use always fits; further uses only when room remains.
    ///
    /// The one exception is <see cref="TryContinueAfterLoss"/> (Continue after No Available Moves): it uses the room
    /// when there is some, and otherwise shrinks the whole board uniformly, by the least amount that makes room, while
    /// the bottle is added (the layout animator's rescaling move); the game state is untouched.
    ///
    /// Flow: <see cref="ExtraBottlePlacement"/> edits a copy of the runtime layout slots, accepting only a row whose
    /// result <see cref="BoardFit.FitsAtScale"/> at the level scale, the anchors come from
    /// <see cref="BoardFit.AnchorsAtScale"/> at that scale, the <see cref="GameSession"/> gets the new
    /// bottle (a booster action, not a move), and <see cref="BoardLayoutAnimator"/> animates the change while the
    /// <see cref="TransferController"/> holds the input lock. Everything is runtime only: the level JSON and its
    /// slots are never modified, and <see cref="ResetToLevelLayout"/> forgets every change (restart).
    /// </summary>
    public sealed class ExtraBottleBooster
    {
        private const string IdPrefix = "extra_";

        private readonly GameSession session;
        private readonly TransferController transfers;
        private readonly BoardView boardView;
        private readonly BallTransferAnimator ballAnimator;
        private readonly BoardLayoutSettings layout;
        private readonly Camera camera;
        private readonly ExtraBottleSettings settings;
        private readonly BoardLayoutAnimator layoutAnimator;
        private readonly IReadOnlyList<LayoutSlot> levelSlots;
        private readonly float baseScale;     // the solved (unframed) scale of the level layout
        private readonly BoardFrame levelFrame; // the level's magnification, restored by a restart
        private BoardFrame frame;               // the current magnification (changed only by a Continue)

        private List<LayoutSlot> slots;

        // HasRoom cache: re-planned only when the slots or the gameplay area change.
        private List<LayoutSlot> roomCheckedSlots;
        private Rect roomCheckedArea;
        private BoardFrame roomCheckedFrame;
        private bool hasRoom;

        /// <param name="levelSlots">The level's JSON slots (kept as-is for restart).</param>
        /// <param name="levelFit">The level's fit (solved scale and frame), kept by every normal insertion.</param>
        public ExtraBottleBooster(GameSession session, TransferController transfers, BoardView boardView,
                                  BallTransferAnimator ballAnimator, BoardLayoutSettings layout, Camera camera,
                                  ExtraBottleSettings settings, IReadOnlyList<LayoutSlot> levelSlots, BoardFit levelFit)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
            this.boardView = boardView ? boardView : throw new ArgumentNullException(nameof(boardView));
            this.ballAnimator = ballAnimator ? ballAnimator : throw new ArgumentNullException(nameof(ballAnimator));
            this.layout = layout ? layout : throw new ArgumentNullException(nameof(layout));
            this.camera = camera ? camera : throw new ArgumentNullException(nameof(camera));
            this.settings = settings ? settings : throw new ArgumentNullException(nameof(settings));
            this.levelSlots = levelSlots ?? throw new ArgumentNullException(nameof(levelSlots));
            if (levelFit == null) throw new ArgumentNullException(nameof(levelFit));
            baseScale = levelFit.BaseScale;
            levelFrame = levelFit.Frame;
            frame = levelFrame;

            layoutAnimator = new BoardLayoutAnimator(boardView, settings);
            slots = new List<LayoutSlot>(levelSlots);
        }

        /// <summary>Runtime slots currently in use (level slots, edited, plus added bottles).</summary>
        public IReadOnlyList<LayoutSlot> Slots => slots;

        public bool IsAnimating => layoutAnimator.IsAnimating;

        /// <summary>The current board scale (the level's, or smaller after a Continue that needed room).</summary>
        public float CurrentScale => baseScale * frame.Zoom;

        /// <summary>The current magnification of the solved layout.</summary>
        public BoardFrame Frame => frame;

        /// <summary>
        /// Continue after a loss is possible right now: the board is at No Available Moves, nothing is animating, and one
        /// more bottle fits, at the current scale or after shrinking the board.
        /// </summary>
        public bool CanContinueAfterLoss =>
            session.State == GameSessionState.NoAvailableMoves && session.CanAddBottle && session.IsPresentationIdle &&
            transfers.IsReadyForExclusive && !layoutAnimator.IsAnimating && PlanContinue(NextBottleId(), out _, out _);

        /// <summary>
        /// Playing or No Available Moves, nothing else animating (transfers, undo, closing lids, an earlier insertion),
        /// and an existing row has room for another bottle at the current scale.
        /// </summary>
        public bool CanActivate => session.CanAddBottle && session.IsPresentationIdle && transfers.IsReadyForExclusive
                                   && !layoutAnimator.IsAnimating && HasRoom;

        /// <summary>
        /// Some existing row can take another bottle at the level scale without breaking the gameplay area or the
        /// minimum spacing. Uses the same plan as the insertion itself.
        /// </summary>
        public bool HasRoom
        {
            get
            {
                Rect area = layout.GetGameplayArea(camera);
                if (roomCheckedSlots != slots || roomCheckedArea != area || !roomCheckedFrame.Equals(frame))
                {
                    hasRoom = TryPlan(NextBottleId(), out _);
                    roomCheckedSlots = slots;
                    roomCheckedArea = area;
                    roomCheckedFrame = frame;
                }
                return hasRoom;
            }
        }

        public bool TryActivate()
        {
            if (!CanActivate) return false;
            return transfers.TryRunExclusive(done =>
            {
                if (!TryPlan(NextBottleId(), out ExtraBottlePlan plan))
                {
                    // CanActivate ran the same check; only reachable if the screen changed in between. Nothing is touched.
                    Debug.LogWarning("Extra bottle: no row has room at the current board scale.");
                    done();
                    return;
                }
                Insert(plan, frame, done);
            });
        }

        /// <summary>
        /// Continue after a loss (the only time the board may shrink): adds one empty bottle to the same attempt. When
        /// a row has room at the current scale it is used exactly like the booster; otherwise the whole board shrinks
        /// uniformly by the least amount that makes room, while the bottle is added. Input stays locked until the
        /// bottle has settled. False, with nothing changed, when not at No Available Moves, while something animates,
        /// or when no valid placement exists even after shrinking (down to the readability floor).
        /// </summary>
        public bool TryContinueAfterLoss()
        {
            if (!CanContinueAfterLoss) return false;
            string id = NextBottleId();
            if (!PlanContinue(id, out ExtraBottlePlan plan, out BoardFrame target)) return false;
            return transfers.TryRunExclusive(done => Insert(plan, target, done));
        }

        /// <summary>Restart: stops any insertion (no callbacks) and returns to the level's JSON slots, scale and placement.</summary>
        public void ResetToLevelLayout()
        {
            layoutAnimator.Kill();
            slots = new List<LayoutSlot>(levelSlots);
            frame = levelFrame;
            ballAnimator.SetDistanceScale(CurrentScale);
        }

        /// <summary>
        /// The level after one Extra Bottle insertion, as the booster would plan it on the solved layout (the preferred
        /// row that fits at <paramref name="baseScale"/>, the actual bottle size), or null when no row can take one.
        /// The level fit reserves exactly this much room (<see cref="BoardLayoutSettings.FillFit"/>).
        /// </summary>
        public static IReadOnlyList<LayoutSlot> PlanReservation(IReadOnlyList<LayoutSlot> levelSlots, BoardLayoutSettings layout,
                                                                ExtraBottleSettings settings, Camera camera, float baseScale)
        {
            if (levelSlots == null || levelSlots.Count == 0 || layout == null || settings == null || camera == null) return null;
            return Plan(levelSlots, layout, settings, IdPrefix + "reserved",
                        candidate => layout.FitsAtScale(camera, candidate, baseScale), out ExtraBottlePlan plan)
                ? plan.Slots : null;
        }

        /// <summary>The spawn effect instance, once the first bottle has been added (tests and debugging).</summary>
        internal ExtraBottleSpawnVFX SpawnVfx => layoutAnimator.SpawnVfx;

        /// <summary>Debug resync: finishes a running insertion at once so the views rest in the final layout.</summary>
        public void CompleteAnimationNow() => layoutAnimator.CompleteNow();

        // Adds the planned bottle and animates every bottle into the layout of <paramref name="target"/> (the current
        // frame for the booster; a smaller one when a Continue needs room).
        private void Insert(ExtraBottlePlan plan, BoardFrame target, Action done)
        {
            string id = plan.Slots[plan.Slots.Count - 1].BottleId;
            var bottle = new Bottle(id, settings.Capacity);

            // Final layout, and the waypoint: the current arrangement at the new scale (just the current arrangement
            // when the scale is kept, so the animator slides without rescaling).
            Dictionary<string, (float x, float y)> anchors = layout.AnchorsInFrame(camera, plan.Slots, baseScale, target);
            Dictionary<string, (float x, float y)> waypointAnchors = layout.AnchorsInFrame(camera, slots, baseScale, target);

            // Model first, so the state never depends on the animation.
            session.AddBottle(bottle);
            slots = plan.Slots;
            bool rescaled = !Mathf.Approximately(target.Zoom, frame.Zoom);
            frame = target;
            BoardMetrics metrics = layout.BaseMetrics.Scaled(CurrentScale);
            ballAnimator.SetDistanceScale(CurrentScale);

            var targets = new Dictionary<BottleView, Vector3>();
            var waypoints = new Dictionary<BottleView, Vector3>();
            foreach (BottleView view in boardView.BottleViews)
            {
                if (anchors.TryGetValue(view.Bottle.Id, out (float x, float y) a)) targets[view] = new Vector3(a.x, a.y, 0f);
                if (waypointAnchors.TryGetValue(view.Bottle.Id, out (float x, float y) w)) waypoints[view] = new Vector3(w.x, w.y, 0f);
            }
            (float nx, float ny) = anchors[bottle.Id];
            BottleView added = boardView.AddBottleView(bottle, new Vector3(nx, ny, 0f), metrics);

            Debug.Log($"Extra bottle '{bottle.Id}' added to the row at y = {plan.RowY:0.###} ({plan.RowBottleIds.Count} bottles); " +
                      (rescaled ? $"board scale reduced to {CurrentScale:0.###} to make room." : $"board scale kept at {CurrentScale:0.###}."));
            layoutAnimator.PlayInsertion(targets, waypoints, added, metrics, done);
        }

        // Continue: the booster's own plan when it fits as is; otherwise the preferred row that keeps the spacing, with
        // the least shrink of the board that fits it on screen.
        private bool PlanContinue(string bottleId, out ExtraBottlePlan plan, out BoardFrame target)
        {
            target = frame;
            if (TryPlan(bottleId, out plan)) return true;
            LayoutBounds board = frame.Apply(layout.BaseBounds(camera, slots, baseScale));
            BoardFrame shrunk = frame;
            bool found = Plan(slots, layout, settings, bottleId,
                candidate => layout.SpacingHolds(camera, candidate, baseScale) &&
                             layout.TryShrinkFrame(camera, candidate, baseScale, frame, board, out shrunk), out plan,
                keepRowSpacing: true); // the row keeps its spacing and may pass the edge; the smaller board brings it back
            if (found) target = shrunk;
            return found;
        }

        // The one placement rule shared by HasRoom and the booster: the preferred row whose result fits at the current
        // scale and placement.
        private bool TryPlan(string bottleId, out ExtraBottlePlan plan) =>
            Plan(slots, layout, settings, bottleId, candidate => layout.FitsInFrame(camera, candidate, baseScale, frame), out plan);

        // ExtraBottlePlacement with the real size of the bottle the booster adds (shared by reservation, booster, Continue).
        private static bool Plan(IReadOnlyList<LayoutSlot> current, BoardLayoutSettings layout, ExtraBottleSettings settings,
                                 string bottleId, Func<IReadOnlyList<LayoutSlot>, bool> fits, out ExtraBottlePlan plan,
                                 bool keepRowSpacing = false)
        {
            BoardMetrics unit = layout.BaseMetrics;
            return ExtraBottlePlacement.TryPlan(current, bottleId, unit.BottleWidth,
                unit.BottleBodyHeight(settings.Capacity) + layout.BottleHeadroom, settings.DefaultRowSpacing, settings.RowTolerance,
                fits, out plan, keepRowSpacing);
        }

        private string NextBottleId()
        {
            for (int n = session.AddedBottles.Count + 1; ; n++)
            {
                string id = IdPrefix + n;
                if (!session.Board.TryGetBottle(id, out _)) return id;
            }
        }
    }
}
