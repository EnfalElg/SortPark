using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// The gameplay HUD's visible edges, for <see cref="BoardLayoutSettings.GetGameplayArea"/>: the board fits between the
    /// lowest point of the top HUD (level badge, Settings button) and the highest point of the bottom HUD (booster buttons
    /// with their badges), measured from their actual RectTransforms (parents, anchors and canvas scaling included) and
    /// converted to the screen pixels of the world camera. Lives on the gameplay canvas; the active instance registers
    /// itself, so the shared layout asset finds it without a scene reference.
    ///
    /// Each referenced element counts with its own rect (even while hidden, e.g. the level badge before its level is known,
    /// so the board doesn't depend on a transient state) plus its visible graphic children (badges). Measured once per
    /// screen size, safe area and canvas scale, never per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameplayAreaBounds : MonoBehaviour
    {
        [Tooltip("Top HUD elements: the board stays below the lowest of them (level badge, Settings button).")]
        [SerializeField] private RectTransform[] topElements = new RectTransform[0];
        [Tooltip("Bottom HUD elements: the board stays above the highest of them (Undo, Shuffle, Extra Bottle; their badges are children).")]
        [SerializeField] private RectTransform[] bottomElements = new RectTransform[0];
        [Tooltip("Clear space kept between the board and the HUD, in canvas reference units (scaled with the canvas).")]
        [Min(0f)] [SerializeField] private float gap = 24f;

        private static GameplayAreaBounds active;

        private bool measured;
        private Vector2Int measuredSize;
        private Rect measuredSafeArea;
        private float measuredScale;
        private float? topEdge;
        private float? bottomEdge;

        internal RectTransform[] TopElements => topElements;
        internal RectTransform[] BottomElements => bottomElements;
        internal float Gap => gap;

        /// <summary>The gameplay HUD of the current scene (null outside gameplay: the layout falls back to its margins).</summary>
        public static GameplayAreaBounds Active => active != null && active.isActiveAndEnabled ? active : null;

        private void OnEnable()
        {
            active = this;
            measured = false;
        }

        private void OnDisable()
        {
            if (active == this) active = null;
        }

        /// <summary>
        /// The free vertical band between the HUDs, in pixels of <paramref name="camera"/>'s target (y up), gap included:
        /// <paramref name="bottom"/> = top of the bottom HUD, <paramref name="top"/> = bottom of the top HUD; null when that
        /// side has no element.
        /// </summary>
        public void GetEdges(Camera camera, Rect safeArea, out float? bottom, out float? top)
        {
            Canvas canvas = RootCanvas();
            var size = new Vector2Int(camera.pixelWidth, camera.pixelHeight);
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            if (!measured || size != measuredSize || safeArea != measuredSafeArea || !Mathf.Approximately(scale, measuredScale))
            {
                Measure(canvas, camera);
                measured = true;
                measuredSize = size;
                measuredSafeArea = safeArea;
                measuredScale = canvas != null ? canvas.scaleFactor : 1f;
            }
            bottom = bottomEdge;
            top = topEdge;
        }

        /// <summary>Forgets the measurement (the HUD layout was changed at runtime).</summary>
        public void Invalidate() => measured = false;

        private Canvas RootCanvas()
        {
            Canvas canvas = GetComponentInParent<Canvas>(true);
            return canvas != null ? canvas.rootCanvas : null;
        }

        private void Measure(Canvas canvas, Camera worldCamera)
        {
            topEdge = bottomEdge = null;
            if (canvas == null) return;
            Canvas.ForceUpdateCanvases(); // anchors and the canvas scale are applied before reading corners
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float gapPixels = gap * canvas.scaleFactor;

            foreach (RectTransform element in topElements)
            {
                if (!TryScreenRect(element, uiCamera, worldCamera, out Rect rect)) continue;
                float edge = rect.yMin - gapPixels;
                topEdge = topEdge.HasValue ? Mathf.Min(topEdge.Value, edge) : edge;
            }
            foreach (RectTransform element in bottomElements)
            {
                if (!TryScreenRect(element, uiCamera, worldCamera, out Rect rect)) continue;
                float edge = rect.yMax + gapPixels;
                bottomEdge = bottomEdge.HasValue ? Mathf.Max(bottomEdge.Value, edge) : edge;
            }
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        // The element's rect and its visible graphic children, as a rectangle in the world camera's pixels.
        private static bool TryScreenRect(RectTransform element, Camera uiCamera, Camera worldCamera, out Rect rect)
        {
            rect = default;
            if (element == null) return false;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            void Add(RectTransform r)
            {
                r.GetWorldCorners(Corners);
                foreach (Vector3 corner in Corners)
                {
                    Vector2 p = RectTransformUtility.WorldToScreenPoint(uiCamera, corner);
                    xMin = Mathf.Min(xMin, p.x);
                    xMax = Mathf.Max(xMax, p.x);
                    yMin = Mathf.Min(yMin, p.y);
                    yMax = Mathf.Max(yMax, p.y);
                }
            }
            Add(element);
            foreach (Graphic graphic in element.GetComponentsInChildren<Graphic>(false))
                if (graphic.enabled && graphic.rectTransform != element) Add(graphic.rectTransform);

            // An overlay canvas works in screen pixels; a camera-space canvas in its camera's pixels. Bring both to the
            // world camera's pixel rect (the same thing on a device, where both fill the screen).
            if (uiCamera == null && worldCamera != null)
            {
                Rect pixels = worldCamera.pixelRect;
                xMin -= pixels.x; xMax -= pixels.x;
                yMin -= pixels.y; yMax -= pixels.y;
            }
            rect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return true;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetElements(RectTransform[] top, RectTransform[] bottom)
        {
            topElements = top ?? new RectTransform[0];
            bottomElements = bottom ?? new RectTransform[0];
        }
#endif
    }
}
