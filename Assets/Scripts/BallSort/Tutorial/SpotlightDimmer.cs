using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Full-screen tutorial dim with soft rounded "spotlight" holes over real gameplay objects. The holes are drawn into a
    /// small CPU texture (no custom shader, identical on every platform), so the highlighted bottles, balls and blockers
    /// are the real ones, untouched, seen through the dim.
    ///
    /// Raycasts: when <see cref="BlocksOutsideHoles"/> is set, the dim swallows taps everywhere except inside the holes
    /// (taps there reach gameplay); when <see cref="BlocksEverything"/> is set it swallows every tap (introductions);
    /// otherwise it never blocks. Gameplay's <see cref="BottleInput"/> treats a tap over this UI as "over UI" and ignores it.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [DisallowMultipleComponent]
    public sealed class SpotlightDimmer : MonoBehaviour, ICanvasRaycastFilter
    {
        private readonly List<SpotlightHole> holes = new List<SpotlightHole>();
        private RawImage image;
        private Texture2D texture;
        private Color32[] pixels;
        private int downscale = 4;
        private float dimAlpha = 0.7f;
        private float featherPixels;
        private float glowPixels;
        private Color glowColor;

        public IReadOnlyList<SpotlightHole> Holes => holes;

        /// <summary>Taps outside the holes are swallowed; taps inside reach gameplay.</summary>
        public bool BlocksOutsideHoles { get; private set; }

        /// <summary>Every tap is swallowed (holes included).</summary>
        public bool BlocksEverything { get; private set; }

        public RawImage Image => image != null ? image : image = GetComponent<RawImage>();

        public void Configure(int textureDownscale) => downscale = Mathf.Max(1, textureDownscale);

        /// <summary>Sets how the dim reacts to taps. Both false = never blocks.</summary>
        public void SetBlocking(bool outsideHoles, bool everything)
        {
            BlocksOutsideHoles = outsideHoles;
            BlocksEverything = everything;
            Image.raycastTarget = outsideHoles || everything;
        }

        /// <summary>Redraws the dim with <paramref name="newHoles"/> (screen pixels).</summary>
        public void SetHoles(IReadOnlyList<SpotlightHole> newHoles, float alpha, float feather, Color glow, float glowWidth)
        {
            holes.Clear();
            if (newHoles != null) holes.AddRange(newHoles);
            dimAlpha = Mathf.Clamp01(alpha);
            featherPixels = Mathf.Max(0f, feather);
            glowColor = glow;
            glowPixels = glow.a > 0f ? Mathf.Max(0f, glowWidth) : 0f;
            Redraw();
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (BlocksEverything) return true;
            if (!BlocksOutsideHoles) return false;
            return !SpotlightShape.Contains(holes, screenPoint.x, screenPoint.y);
        }

        private void Redraw()
        {
            int screenW = Mathf.Max(1, Screen.width), screenH = Mathf.Max(1, Screen.height);
            int w = Mathf.Max(8, Mathf.CeilToInt(screenW / (float)downscale));
            int h = Mathf.Max(8, Mathf.CeilToInt(screenH / (float)downscale));
            EnsureTexture(w, h);

            float sx = screenW / (float)w, sy = screenH / (float)h;
            var baseColor = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(dimAlpha * 255f));
            for (int i = 0; i < pixels.Length; i++) pixels[i] = baseColor;

            float reach = featherPixels + glowPixels + 2f;
            foreach (SpotlightHole hole in holes)
            {
                int x0 = Mathf.Clamp(Mathf.FloorToInt((hole.MinX - reach) / sx), 0, w - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((hole.MaxX + reach) / sx), 0, w - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((hole.MinY - reach) / sy), 0, h - 1);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((hole.MaxY + reach) / sy), 0, h - 1);
                for (int y = y0; y <= y1; y++)
                {
                    float py = (y + 0.5f) * sy;
                    int row = y * w;
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = (x + 0.5f) * sx;
                        SpotlightShape.Shade(holes, px, py, featherPixels, glowPixels, out float dim, out float glow);
                        pixels[row + x] = Compose(dim, glow);
                    }
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false);
            Image.texture = texture;
        }

        private Color32 Compose(float dim, float glow)
        {
            float a = dimAlpha * dim;
            if (glow <= 0f) return new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
            float g = glow * glowColor.a;
            float alpha = Mathf.Max(a, g);
            // Glow tints toward its colour where it dominates the dim.
            float t = alpha > 0f ? g / alpha : 0f;
            return new Color32((byte)Mathf.RoundToInt(glowColor.r * t * 255f), (byte)Mathf.RoundToInt(glowColor.g * t * 255f),
                               (byte)Mathf.RoundToInt(glowColor.b * t * 255f), (byte)Mathf.RoundToInt(alpha * 255f));
        }

        private void EnsureTexture(int w, int h)
        {
            if (texture != null && texture.width == w && texture.height == h) return;
            if (texture != null) Destroy(texture);
            texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "TutorialDimmer",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            pixels = new Color32[w * h];
        }

        private void OnDestroy()
        {
            if (texture != null) Destroy(texture);
            texture = null;
        }
    }
}
