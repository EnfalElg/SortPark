using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Measures the visible part of a sprite (transparent padding excluded) from its source image file, read only: the
    /// asset and its import settings are never changed, and the texture doesn't need Read/Write. Stray specks (a few
    /// opaque pixels far from the art) are ignored: a row / column counts only when enough of it is opaque.
    /// </summary>
    public static class SpriteAlpha
    {
        private const byte AlphaThreshold = 32;
        // A row counts when this fraction of the slice width is opaque; a column, this fraction of the visible height.
        private const float RowCoverage = 0.01f;
        private const float ColumnCoverage = 0.05f;

        private static readonly Dictionary<string, Rect> Cache = new Dictionary<string, Rect>();
        private static readonly Rect Whole = new Rect(0f, 0f, 1f, 1f);

        /// <summary>Visible rect of <paramref name="sprite"/>, normalized to its own rect (0..1, origin bottom-left).</summary>
        public static Rect VisibleRect(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return Whole;
            string path = AssetDatabase.GetAssetPath(sprite.texture);
            string key = path + "|" + sprite.rect;
            if (Cache.TryGetValue(key, out Rect cached)) return cached;

            Rect result = Whole;
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (source.LoadImage(File.ReadAllBytes(path))) result = Measure(source, sprite);
                }
                finally
                {
                    Object.DestroyImmediate(source);
                }
            }
            Cache[key] = result;
            return result;
        }

        private static Rect Measure(Texture2D source, Sprite sprite)
        {
            // sprite.rect is in the imported texture's pixels (possibly downscaled by Max Size); map it to the source.
            float sx = source.width / (float)sprite.texture.width, sy = source.height / (float)sprite.texture.height;
            Rect r = sprite.rect;
            int x0 = Mathf.Clamp(Mathf.RoundToInt(r.x * sx), 0, source.width - 1);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(r.y * sy), 0, source.height - 1);
            int w = Mathf.Clamp(Mathf.RoundToInt(r.width * sx), 1, source.width - x0);
            int h = Mathf.Clamp(Mathf.RoundToInt(r.height * sy), 1, source.height - y0);
            Color32[] pixels = source.GetPixels32(); // origin bottom-left, like sprite rects

            int rowMin = Mathf.Max(2, Mathf.RoundToInt(w * RowCoverage));
            int top = -1, bottom = -1;
            for (int y = 0; y < h; y++)
            {
                int count = 0;
                int line = (y0 + y) * source.width + x0;
                for (int x = 0; x < w; x++)
                    if (pixels[line + x].a >= AlphaThreshold) count++;
                if (count < rowMin) continue;
                if (bottom < 0) bottom = y;
                top = y;
            }
            if (bottom < 0) return Whole;

            int columnMin = Mathf.Max(2, Mathf.RoundToInt((top - bottom + 1) * ColumnCoverage));
            int left = -1, right = -1;
            for (int x = 0; x < w; x++)
            {
                int count = 0;
                for (int y = bottom; y <= top; y++)
                    if (pixels[(y0 + y) * source.width + x0 + x].a >= AlphaThreshold) count++;
                if (count < columnMin) continue;
                if (left < 0) left = x;
                right = x;
            }
            if (left < 0) return Whole;

            return new Rect(left / (float)w, bottom / (float)h, (right - left + 1) / (float)w, (top - bottom + 1) / (float)h);
        }
    }
}
