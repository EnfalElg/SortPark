using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Extra Bottle booster (free for now): adds one empty bottle to the row with the fewest bottles that has room.
    ///
    /// The board scale never changes: the level's fitted scale is kept for the whole attempt, so the booster is
    /// available only while some existing row can take one more bottle at that scale (<see cref="HasRoom"/>).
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
        private readonly float levelScale;

        private List<LayoutSlot> slots;

        // HasRoom cache: re-planned only when the slots or the gameplay area change.
        private List<LayoutSlot> roomCheckedSlots;
        private Rect roomCheckedArea;
        private bool hasRoom;

        /// <param name="levelSlots">The level's JSON slots (kept as-is for restart).</param>
        /// <param name="levelScale">The level's initial fitted board scale, kept by every insertion.</param>
        public ExtraBottleBooster(GameSession session, TransferController transfers, BoardView boardView,
                                  BallTransferAnimator ballAnimator, BoardLayoutSettings layout, Camera camera,
                                  ExtraBottleSettings settings, IReadOnlyList<LayoutSlot> levelSlots, float levelScale)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
            this.boardView = boardView ? boardView : throw new ArgumentNullException(nameof(boardView));
            this.ballAnimator = ballAnimator ? ballAnimator : throw new ArgumentNullException(nameof(ballAnimator));
            this.layout = layout ? layout : throw new ArgumentNullException(nameof(layout));
            this.camera = camera ? camera : throw new ArgumentNullException(nameof(camera));
            this.settings = settings ? settings : throw new ArgumentNullException(nameof(settings));
            this.levelSlots = levelSlots ?? throw new ArgumentNullException(nameof(levelSlots));
            this.levelScale = levelScale;

            layoutAnimator = new BoardLayoutAnimator(boardView, settings);
            slots = new List<LayoutSlot>(levelSlots);
        }

        /// <summary>Runtime slots currently in use (level slots, edited, plus added bottles).</summary>
        public IReadOnlyList<LayoutSlot> Slots => slots;

        public bool IsAnimating => layoutAnimator.IsAnimating;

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
                if (roomCheckedSlots != slots || roomCheckedArea != area)
                {
                    hasRoom = TryPlan(NextBottleId(), out _);
                    roomCheckedSlots = slots;
                    roomCheckedArea = area;
                }
                return hasRoom;
            }
        }

        public bool TryActivate()
        {
            if (!CanActivate) return false;
            return transfers.TryRunExclusive(Insert);
        }

        /// <summary>Restart: stops any insertion (no callbacks) and returns to the level's JSON slots and scale.</summary>
        public void ResetToLevelLayout()
        {
            layoutAnimator.Kill();
            slots = new List<LayoutSlot>(levelSlots);
            ballAnimator.SetDistanceScale(levelScale);
        }

        /// <summary>The spawn effect instance, once the first bottle has been added (tests and debugging).</summary>
        internal ExtraBottleSpawnVFX SpawnVfx => layoutAnimator.SpawnVfx;

        /// <summary>Debug resync: finishes a running insertion at once so the views rest in the final layout.</summary>
        public void CompleteAnimationNow() => layoutAnimator.CompleteNow();

        private void Insert(Action done)
        {
            var bottle = new Bottle(NextBottleId(), settings.Capacity);
            if (!TryPlan(bottle.Id, out ExtraBottlePlan plan))
            {
                // CanActivate ran the same check; only reachable if the screen changed in between. Nothing is touched.
                Debug.LogWarning("Extra bottle: no row has room at the current board scale.");
                done();
                return;
            }

            // The scale is kept, so the waypoint is simply the current arrangement (the animator slides without rescaling).
            Dictionary<string, (float x, float y)> anchors = layout.AnchorsAtScale(camera, plan.Slots, levelScale);
            Dictionary<string, (float x, float y)> waypointAnchors = layout.AnchorsAtScale(camera, slots, levelScale);

            // Model first, so the state never depends on the animation.
            session.AddBottle(bottle);
            slots = plan.Slots;
            BoardMetrics metrics = layout.BaseMetrics.Scaled(levelScale);

            var targets = new Dictionary<BottleView, Vector3>();
            var waypoints = new Dictionary<BottleView, Vector3>();
            foreach (BottleView view in boardView.BottleViews)
            {
                if (anchors.TryGetValue(view.Bottle.Id, out (float x, float y) a)) targets[view] = new Vector3(a.x, a.y, 0f);
                if (waypointAnchors.TryGetValue(view.Bottle.Id, out (float x, float y) w)) waypoints[view] = new Vector3(w.x, w.y, 0f);
            }
            (float nx, float ny) = anchors[bottle.Id];
            BottleView added = boardView.AddBottleView(bottle, new Vector3(nx, ny, 0f), metrics);

            Debug.Log($"Extra bottle '{bottle.Id}' added to the row at y = {plan.RowY:0.###} " +
                      $"({plan.RowBottleIds.Count} bottles); board scale kept at {levelScale:0.###}.");
            layoutAnimator.PlayInsertion(targets, waypoints, added, metrics, done);
        }

        // The one placement rule shared by HasRoom and Insert: the preferred row whose result fits at the level scale.
        private bool TryPlan(string bottleId, out ExtraBottlePlan plan)
        {
            BoardMetrics unit = layout.BaseMetrics;
            return ExtraBottlePlacement.TryPlan(slots, bottleId, unit.BottleWidth,
                unit.BottleBodyHeight(settings.Capacity) + layout.BottleHeadroom, settings.DefaultRowSpacing, settings.RowTolerance,
                candidate => layout.FitsAtScale(camera, candidate, levelScale), out plan);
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
