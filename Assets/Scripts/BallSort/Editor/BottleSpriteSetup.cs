using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Sets up the dedicated bottle artwork per capacity (Tools ▸ Ball Sort ▸ Set Up Bottle Sprites) from
    /// Assets/Sprites/Bottles: 1BallBottle (1), 2BallBottle (2), 4BallBottle (4) and the two slices of TallBottles (the
    /// shorter is 8, the taller 10). Each sprite's visible bottle (alpha outline, transparent padding excluded) is
    /// measured on the source pixels and stored with it in <see cref="BottleSpriteSet"/> (Assets/Data/BottleSprites.asset),
    /// which is then assigned to the board layout settings (body heights) and the Bottle prefab (the sprite per bottle).
    /// The artwork itself is never changed.
    /// </summary>
    public static class BottleSpriteSetup
    {
        public const string ArtFolder = "Assets/Sprites/Bottles";
        public const string SetPath = "Assets/Data/BottleSprites.asset";
        private const string LayoutPath = "Assets/Data/Level_Prototype.asset"; // the BoardLayoutSettings used by SampleScene
        private const string BottlePrefabPath = "Assets/Prefabs/Bottle.prefab";
        private const byte OutlineAlpha = 128;

        [MenuItem("Tools/Ball Sort/Set Up Bottle Sprites")]
        public static void SetUp()
        {
            var entries = new List<BottleSpriteSet.Entry>();
            Add(entries, 1, $"{ArtFolder}/1BallBottle.png", 0);
            Add(entries, 2, $"{ArtFolder}/2BallBottle.png", 0);
            Add(entries, 4, $"{ArtFolder}/4BallBottle.png", 0);
            Add(entries, 8, $"{ArtFolder}/TallBottles.png", 0);  // the shorter slice
            Add(entries, 10, $"{ArtFolder}/TallBottles.png", 1); // the taller slice
            if (entries.Count != 5)
            {
                Debug.LogError($"[Bottle Sprites] Expected artwork for capacities 1, 2, 4, 8 and 10 in {ArtFolder}; found {entries.Count}. Nothing assigned.");
                return;
            }

            var set = AssetDatabase.LoadAssetAtPath<BottleSpriteSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<BottleSpriteSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.SetEntries(entries);
            EditorUtility.SetDirty(set);

            var layout = AssetDatabase.LoadAssetAtPath<BoardLayoutSettings>(LayoutPath);
            if (layout != null) Assign(layout, "bottleSprites", set);
            else Debug.LogError($"[Bottle Sprites] Missing {LayoutPath}; assign {SetPath} to the board layout settings manually.");

            GameObject bottle = PrefabUtility.LoadPrefabContents(BottlePrefabPath);
            try
            {
                var view = bottle.GetComponent<BottleView>();
                if (view != null && Assign(view, "sprites", set)) PrefabUtility.SaveAsPrefabAsset(bottle, BottlePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(bottle);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Bottle Sprites] " + string.Join(", ", entries.Select(e =>
                $"{e.capacity} -> {e.sprite.name} (visible {e.visibleRect.width * e.sprite.rect.width:0} x {e.visibleRect.height * e.sprite.rect.height:0} px)")));
        }

        // The sprite at 'heightRank' (0 = shortest) in the file, with its visible bottle measured on the source pixels.
        private static void Add(List<BottleSpriteSet.Entry> entries, int capacity, string path, int heightRank)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.height).ToArray();
            if (sprites.Length <= heightRank)
            {
                Debug.LogError($"[Bottle Sprites] {path} has no sprite #{heightRank + 1} (capacity {capacity}).");
                return;
            }
            Sprite sprite = sprites[heightRank];
            entries.Add(new BottleSpriteSet.Entry { capacity = capacity, sprite = sprite, visibleRect = MeasureVisible(path, sprite) });
        }

        // Normalized (0..1, origin bottom-left) rect of the alpha outline inside the sprite's rect.
        private static Rect MeasureVisible(string path, Sprite sprite)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path))) return new Rect(0f, 0f, 1f, 1f);
                // Sprite rects are in imported pixels (large textures are downscaled on import); back to source pixels.
                float toSource = (float)texture.width / sprite.texture.width;
                Rect r = sprite.rect;
                int x0 = Mathf.FloorToInt(r.xMin * toSource), y0 = Mathf.FloorToInt(r.yMin * toSource);
                int x1 = Mathf.Min(texture.width, Mathf.CeilToInt(r.xMax * toSource)), y1 = Mathf.Min(texture.height, Mathf.CeilToInt(r.yMax * toSource));
                Color32[] pixels = texture.GetPixels32();
                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                for (int y = y0; y < y1; y++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        if (pixels[y * texture.width + x].a < OutlineAlpha) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
                if (maxX < 0) return new Rect(0f, 0f, 1f, 1f);
                float w = x1 - x0, h = y1 - y0;
                return new Rect((minX - x0) / w, (minY - y0) / h, (maxX + 1 - minX) / w, (maxY + 1 - minY) / h);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static bool Assign(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || property.objectReferenceValue == value) return false;
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
            return true;
        }
    }
}
