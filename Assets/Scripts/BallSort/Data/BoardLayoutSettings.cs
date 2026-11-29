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

        [Header("Gameplay area (fractions of the screen safe area)")]
        [Tooltip("Reserved for the top HUD.")]
        [Range(0f, 0.4f)] [SerializeField] private float topMargin = 0.1f;
        [Tooltip("Reserved for the bottom booster panel.")]
        [Range(0f, 0.4f)] [SerializeField] private float bottomMargin = 0.06f;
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

        public float BottleHeadroom => bottleHeadroom;

        public BoardMetrics BaseMetrics =>
            new BoardMetrics(1f, ballDiameter, ballSpacing, bottleWidth, bottleBottomPadding, bottleTopPadding,
                             bottleSprites != null ? bottleSprites.BodyHeights : null);

        /// <summary>The bottle artwork per capacity (null when not set up: every capacity uses the formula height).</summary>
        public BottleSpriteSet BottleSprites => bottleSprites;

        /// <summary>World rectangle available to bottles: screen safe area minus HUD/panel margins.</summary>
        public Rect GetGameplayArea(Camera camera)
        {
            if (!camera.orthographic)
                Debug.LogWarning($"{name}: board fitting expects an orthographic camera.", camera);

            Rect safe = Screen.safeArea;
            float screenWidth = Mathf.Max(1, Screen.width);
            float screenHeight = Mathf.Max(1, Screen.height);

            float xMin = safe.xMin / screenWidth;
            float xMax = safe.xMax / screenWidth;
            float yMin = safe.yMin / screenHeight;
            float yMax = safe.yMax / screenHeight;

            float viewportWidth = xMax - xMin;
            float viewportHeight = yMax - yMin;
            xMin += viewportWidth * sideMargin;
            xMax -= viewportWidth * sideMargin;
            yMin += viewportHeight * bottomMargin;
            yMax -= viewportHeight * topMargin;

            Vector3 min = camera.ViewportToWorldPoint(new Vector3(xMin, yMin, 0f));
            Vector3 max = camera.ViewportToWorldPoint(new Vector3(xMax, yMax, 0f));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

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

        public BoardFit ComputeFit(Camera camera, IReadOnlyList<LayoutSlot> slots)
        {
            Rect area = GetGameplayArea(camera);
            return BoardFit.Compute(area.x, area.y, area.width, area.height, slots,
                                    minBottleSpacing, minScale, Mathf.Max(minScale, maxScale));
        }
    }
}
