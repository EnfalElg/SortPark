using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Shared layout settings for all levels: element sizes at scale 1, the gameplay area inside the screen,
    /// and the limits used by <see cref="BoardFit"/> to pick one global board scale.
    /// Level-specific data (bottles, balls, normalized positions) comes from JSON.
    /// </summary>
    [CreateAssetMenu(fileName = "BoardLayout", menuName = "Ball Sort/Board Layout Settings")]
    public sealed class BoardLayoutSettings : ScriptableObject
    {
        // Defaults match 'Orj bottle_0' (883 x 2541 px slice): 0.8 ball = 549.5 px, so a capacity-4 bottle keeps
        // the sprite's native proportions and the top ball rests just below the neck line.
        [Header("Element sizes (world units at scale 1)")]
        [Min(0.01f)] [SerializeField] private float ballDiameter = 0.8f;
        [Min(0f)] [SerializeField] private float ballSpacing = 0.02f;
        [Min(0.01f)] [SerializeField] private float bottleWidth = 1.166f;
        [Tooltip("Distance from the bottle's visible bottom to the bottom of the first ball (glass thickness).")]
        [Min(0f)] [SerializeField] private float bottleBottomPadding = 0.026f;
        [Tooltip("Empty space between the top ball of a full bottle and the bottle mouth (capacities without artwork only; " +
                 "a bottle with its own artwork is as tall as that artwork).")]
        [Min(0f)] [SerializeField] private float bottleTopPadding = 0.264f;
        [Tooltip("The bottle artwork per capacity; its proportions give each capacity's body height. Assigned by Tools ▸ Ball Sort ▸ Set Up Bottle Sprites.")]
        [SerializeField] private BottleSpriteSet bottleSprites;

        [Header("Gameplay area")]
        [Tooltip("Fallback only, when the scene has no GameplayAreaBounds: share of the safe area reserved for the top HUD. " +
                 "In gameplay the board fits between the measured HUD edges instead.")]
        [Range(0f, 0.4f)] [SerializeField] private float topMargin = 0.1f;
        [Tooltip("Fallback only, when the scene has no GameplayAreaBounds: share of the safe area reserved for the bottom boosters.")]
        [Range(0f, 0.4f)] [SerializeField] private float bottomMargin = 0.06f;
        [Tooltip("Share of the safe area width kept free at each side.")]
        [Range(0f, 0.2f)] [SerializeField] private float sideMargin = 0.04f;

        [Header("Fitting (world units at scale 1)")]
        [Tooltip("Free space kept above every bottle mouth for the lifted ball (about ball diameter + hover clearance).")]
        [Min(0f)] [SerializeField] private float bottleHeadroom = 1.1f;
        [Tooltip("Minimum visible gap between neighbouring bottle footprints.")]
        [Min(0f)] [SerializeField] private float minBottleSpacing = 0.15f;
        [Tooltip("Readability threshold. Layouts that need a smaller scale still fit without overlap, but log a warning.")]
        [Min(0.05f)] [SerializeField] private float minScale = 0.3f;
        [Tooltip("Upper limit so sparse levels don't show oversized elements.")]
        [Min(0.05f)] [SerializeField] private float maxScale = 1.25f;

        [Header("Fill the screen")]
        [Tooltip("Magnify the whole solved layout as one piece (one zoom for every position and size, arrangement kept " +
                 "exactly) until it fills the gameplay area, keeping room for one Extra Bottle. Off = the solved layout as is.")]
        [SerializeField] private bool fillScreen = true;

        public float BottleHeadroom => bottleHeadroom;

        public BoardMetrics BaseMetrics =>
            new BoardMetrics(1f, ballDiameter, ballSpacing, bottleWidth, bottleBottomPadding, bottleTopPadding,
                             bottleSprites != null ? bottleSprites.BodyHeights : null);

        /// <summary>The bottle artwork per capacity (null when not set up: every capacity uses the formula height).</summary>
        public BottleSpriteSet BottleSprites => bottleSprites;

        /// <summary>Tests: the safe area (in the camera's pixels) to use instead of the device's.</summary>
        internal static Rect? SafeAreaOverrideForTests;

        // The safe area in the camera's pixels: the device's on screen; the whole target when rendering off screen.
        private static Rect SafeArea(Camera camera)
        {
            if (SafeAreaOverrideForTests.HasValue) return SafeAreaOverrideForTests.Value;
            if (camera.targetTexture != null) return new Rect(0f, 0f, camera.pixelWidth, camera.pixelHeight);
            Rect safe = Screen.safeArea;
            Rect pixels = camera.pixelRect;
            return new Rect(safe.x - pixels.x, safe.y - pixels.y, safe.width, safe.height);
        }

        /// <summary>
        /// World rectangle available to the board. Vertically: between the highest point of the bottom HUD and the lowest
        /// point of the top HUD (<see cref="GameplayAreaBounds"/>, measured from their RectTransforms in screen pixels),
        /// never outside the screen's safe area; without a gameplay HUD in the scene, the safe area minus the fallback
        /// margins. Horizontally: the safe area minus the side margins. Pixels → viewport → world through the camera.
        /// </summary>
        public Rect GetGameplayArea(Camera camera)
        {
            if (!camera.orthographic)
                Debug.LogWarning($"{name}: board fitting expects an orthographic camera.", camera);

            Rect safe = SafeArea(camera);
            float width = Mathf.Max(1, camera.pixelWidth);
            float height = Mathf.Max(1, camera.pixelHeight);

            float xMin = safe.xMin + safe.width * sideMargin;
            float xMax = safe.xMax - safe.width * sideMargin;
            float yMin = safe.yMin + safe.height * bottomMargin;
            float yMax = safe.yMax - safe.height * topMargin;

            GameplayAreaBounds hud = GameplayAreaBounds.Active;
            if (hud != null)
            {
                hud.GetEdges(camera, safe, out float? bottomHud, out float? topHud);
                float hudMin = bottomHud.HasValue ? Mathf.Max(safe.yMin, bottomHud.Value) : yMin;
                float hudMax = topHud.HasValue ? Mathf.Min(safe.yMax, topHud.Value) : yMax;
                if (hudMax - hudMin >= height * 0.2f)
                {
                    yMin = hudMin;
                    yMax = hudMax;
                }
                else if (!warnedNarrowBand)
                {
                    warnedNarrowBand = true; // a broken HUD setup must not squash the board to nothing
                    Debug.LogWarning($"{name}: the space between the gameplay HUDs is only {hudMax - hudMin:0} px of {height:0}; using the fallback margins.", hud);
                }
            }

            Vector3 min = camera.ViewportToWorldPoint(new Vector3(xMin / width, yMin / height, 0f));
            Vector3 max = camera.ViewportToWorldPoint(new Vector3(xMax / width, yMax / height, 0f));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        [System.NonSerialized] private bool warnedNarrowBand;

        /// <summary>World anchors of the slots at a given board scale (see <see cref="BoardFit.AnchorsAtScale"/>).</summary>
        public Dictionary<string, (float x, float y)> AnchorsAtScale(Camera camera, IReadOnlyList<LayoutSlot> slots, float scale)
        {
            Rect area = GetGameplayArea(camera);
            return BoardFit.AnchorsAtScale(area.x, area.y, area.width, area.height, slots, scale);
        }

        /// <summary>Whether the slots fit the gameplay area at a given board scale (see <see cref="BoardFit.FitsAtScale"/>).</summary>
        public bool FitsAtScale(Camera camera, IReadOnlyList<LayoutSlot> slots, float scale)
        {
            Rect area = GetGameplayArea(camera);
            return BoardFit.FitsAtScale(area.width, area.height, slots, minBottleSpacing, scale);
        }

        public bool FillScreen => fillScreen;
        public float MinScale => minScale;

        /// <summary>The gameplay area as layout bounds.</summary>
        public LayoutBounds GetGameplayBounds(Camera camera)
        {
            Rect area = GetGameplayArea(camera);
            return new LayoutBounds(area.xMin, area.yMin, area.xMax, area.yMax);
        }

        /// <summary>Footprint bounds of <paramref name="slots"/> solved at <paramref name="baseScale"/>, before any framing.</summary>
        public LayoutBounds BaseBounds(Camera camera, IReadOnlyList<LayoutSlot> slots, float baseScale) =>
            LayoutBounds.Of(slots, AnchorsAtScale(camera, slots, baseScale), baseScale);

        /// <summary>
        /// The level fit magnified to fill the gameplay area: the largest uniform zoom at which both the level's layout
        /// and <paramref name="reserved"/> (the same level after one Extra Bottle insertion; null = no reservation) fit,
        /// never above <see cref="maxScale"/> and never smaller than the solved layout. Centred in the gameplay area (the
        /// whole board moves as one piece, so its arrangement is kept). Returns <paramref name="fit"/> unchanged when
        /// filling is off.
        /// </summary>
        public BoardFit FillFit(Camera camera, BoardFit fit, IReadOnlyList<LayoutSlot> slots, IReadOnlyList<LayoutSlot> reserved)
        {
            if (!fillScreen || fit == null) return fit;
            LayoutBounds area = GetGameplayBounds(camera);
            LayoutBounds level = BaseBounds(camera, slots, fit.BaseScale);
            LayoutBounds content = reserved != null ? level.Union(BaseBounds(camera, reserved, fit.BaseScale)) : level;
            float maxZoom = Mathf.Max(1f, Mathf.Max(minScale, maxScale) / fit.BaseScale);
            BoardFrame frame = BoardFrame.Fill(content, area, maxZoom, 0.5f);
            if (frame.Zoom < 1f) frame = BoardFrame.Identity; // the solved layout already fits: never shrink it here
            return fit.WithFrame(frame);
        }

        /// <summary>World anchors of <paramref name="slots"/> solved at <paramref name="baseScale"/> and magnified by <paramref name="frame"/>.</summary>
        public Dictionary<string, (float x, float y)> AnchorsInFrame(Camera camera, IReadOnlyList<LayoutSlot> slots, float baseScale, BoardFrame frame) =>
            frame.Apply(AnchorsAtScale(camera, slots, baseScale));

        /// <summary>
        /// Whether <paramref name="slots"/> fit at the current board scale and placement (<paramref name="frame"/>):
        /// minimum spacing kept and every footprint inside the gameplay area. Used by the Extra Bottle booster, which
        /// never changes the board scale.
        /// </summary>
        public bool FitsInFrame(Camera camera, IReadOnlyList<LayoutSlot> slots, float baseScale, BoardFrame frame)
        {
            Rect area = GetGameplayArea(camera);
            if (!BoardFit.SpacingHoldsAtScale(area.width, area.height, slots, minBottleSpacing, baseScale)) return false;
            return frame.Apply(BaseBounds(camera, slots, baseScale)).IsInside(GetGameplayBounds(camera));
        }

        /// <summary>Whether <paramref name="slots"/> keep the minimum spacing at <paramref name="baseScale"/> (any framing).</summary>
        public bool SpacingHolds(Camera camera, IReadOnlyList<LayoutSlot> slots, float baseScale)
        {
            Rect area = GetGameplayArea(camera);
            return BoardFit.SpacingHoldsAtScale(area.width, area.height, slots, minBottleSpacing, baseScale);
        }

        /// <summary>
        /// Continue after a loss: the frame that fits <paramref name="slots"/> (the board with its new bottle) with the
        /// least zoom reduction from <paramref name="current"/> (never a larger zoom), centred horizontally, keeping the
        /// board's current vertical placement. False when the result would fall below the readability threshold (or, for a
        /// level already below it, more than a quarter smaller).
        /// </summary>
        public bool TryShrinkFrame(Camera camera, IReadOnlyList<LayoutSlot> slots, float baseScale, BoardFrame current,
                                   LayoutBounds currentBoard, out BoardFrame frame)
        {
            LayoutBounds area = GetGameplayBounds(camera);
            LayoutBounds content = BaseBounds(camera, slots, baseScale);
            frame = BoardFrame.Fill(content, area, current.Zoom, BoardFrame.FreeBelow(currentBoard, area));
            // Readability floor; a level already denser than the threshold may still shrink by up to a quarter.
            float floor = Mathf.Min(minScale, baseScale * current.Zoom * 0.75f);
            return baseScale * frame.Zoom >= floor * (1f - 1e-4f) && frame.Apply(content).IsInside(area);
        }

        public BoardFit ComputeFit(Camera camera, IReadOnlyList<LayoutSlot> slots)
        {
            Rect area = GetGameplayArea(camera);
            return BoardFit.Compute(area.x, area.y, area.width, area.height, slots,
                                    minBottleSpacing, minScale, Mathf.Max(minScale, maxScale));
        }
    }
}
