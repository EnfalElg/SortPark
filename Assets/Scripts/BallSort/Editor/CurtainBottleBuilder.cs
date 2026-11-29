using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Sets up Curtain Bottles (Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle) from the frame sequences in
    /// Assets/Sprites/PERDELER (one folder per curtain color, frames Untitled_Artwork-1 ... -N in play order) and assigns
    /// the Curtains prefab to the game scene's LevelBootstrapper.
    ///
    /// Every frame of every color is drawn on one shared 2480 x 3508 canvas, so the frames line up as drawn: each is
    /// imported as one full-canvas sprite whose pivot is the hidden bottle's bottom-center on that canvas
    /// (<see cref="BottleCenterColumn"/>, <see cref="BottleBottomRow"/>), and the curtain only ever swaps sprites. The
    /// bottle is <see cref="BottleWidthPixels"/> wide there: measured so the closed curtain (frame 1) covers a capacity-4
    /// bottle completely, with a margin. Pixels are never changed.
    ///
    /// Settings (<see cref="CurtainSettings"/>, created with defaults if missing) get the six sequences and the measured
    /// layout; their timing values are kept. Prefabs: CurtainBottle (<see cref="CurtainBottleView"/>) and Curtains
    /// (<see cref="CurtainsView"/>).
    /// </summary>
    public static class CurtainBottleBuilder
    {
        public const string ArtFolder = "Assets/Sprites/PERDELER";
        public const string SettingsPath = "Assets/Data/CurtainSettings.asset";
        public const string CurtainPrefabPath = "Assets/Prefabs/CurtainBottle.prefab";
        public const string ViewPrefabPath = "Assets/Prefabs/Curtains.prefab";

        // Curtain folders and the ball color each opens on (and is drawn in). The blue artwork serves both "darkblue" (the
        // id the levels use since the blue curtain was renamed) and "blue" (older content and test levels).
        public static readonly (string folder, string colorId)[] Colors =
        {
            ("Kırmızı perde", "red"), ("Mavi perde", "darkblue"), ("Mavi perde", "blue"), ("Yeşil perde", "green"),
            ("Sarı perde", "yellow"), ("Turuncu perde", "orange"), ("Mor perde", "purple")
        };

        // Where the hidden bottle stands on the canvas (source pixels, origin top-left) and how wide it is there: frame 1
        // is fully opaque around a capacity-4 bottle this size (rim on top, rounded bottom) with a 14 px margin.
        public const float BottleCenterColumn = 1301f;
        public const float BottleBottomRow = 3100f;
        public const float BottleWidthPixels = 700f;

        private const string BottlePrefabPath = "Assets/Prefabs/Bottle.prefab";
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";
        private const byte VisibleAlpha = 128;
        private static readonly Regex FrameNumber = new Regex(@"-(\d+)$");

        [MenuItem("Tools/Ball Sort/Rebuild Curtain Bottle")]
        public static void Build()
        {
            EnsureFolder("Assets/Data");
            CurtainSettings settings = GetOrCreate<CurtainSettings>(SettingsPath);

            var sequences = new List<CurtainSettings.ColorSequence>();
            Vector2 closedSize = Vector2.zero;
            float ppu = 100f;
            foreach ((string folder, string colorId) in Colors)
            {
                string path = FindFolder(folder) ?? $"{ArtFolder}/{folder}";
                List<string> frames = FramePaths(path);
                if (frames.Count == 0)
                {
                    Debug.LogError($"[Curtain Bottle] No frames in {path}; the {colorId} curtain is not available.");
                    continue;
                }
                var sprites = new List<Sprite>();
                foreach (string frame in frames)
                {
                    Sprite sprite = ImportFrame(frame, out ppu, out Vector2Int canvas);
                    if (sprite == null) break;
                    sprites.Add(sprite);
                    if (closedSize == Vector2.zero) closedSize = MeasureClosed(frame, canvas);
                }
                if (sprites.Count != frames.Count) continue;
                sequences.Add(new CurtainSettings.ColorSequence { colorId = colorId, frames = sprites.ToArray() });
            }
            if (sequences.Count == 0)
            {
                Debug.LogError($"[Curtain Bottle] No curtain artwork found in {ArtFolder}; nothing built.");
                return;
            }
            settings.SetArtwork(sequences, BottleWidthPixels, closedSize, ppu);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            // ---- curtain: one sprite renderer showing the frames ----
            var root = new GameObject("CurtainBottle");
            try
            {
                var view = root.AddComponent<CurtainBottleView>();
                var curtainObject = new GameObject("Curtain");
                curtainObject.transform.SetParent(root.transform, false);
                var renderer = curtainObject.AddComponent<SpriteRenderer>();
                renderer.sprite = sequences[0].frames[0];
                renderer.sortingOrder = settings.SortingOrder;
                Material material = FindBottleSpriteMaterial();
                if (material != null) renderer.sharedMaterial = material;

                var so = new SerializedObject(view);
                so.FindProperty("settings").objectReferenceValue = settings;
                so.FindProperty("curtain").objectReferenceValue = renderer;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (!Save(root, CurtainPrefabPath)) return;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            // ---- coordinator ----
            root = new GameObject("Curtains");
            try
            {
                var curtains = root.AddComponent<CurtainsView>();
                var so = new SerializedObject(curtains);
                so.FindProperty("settings").objectReferenceValue = settings;
                so.FindProperty("curtainPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CurtainBottleView>(CurtainPrefabPath);
                so.ApplyModifiedPropertiesWithoutUndo();
                if (!Save(root, ViewPrefabPath)) return;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssignToGameScene();
            Debug.Log($"[Curtain Bottle] Built {CurtainPrefabPath} and {ViewPrefabPath}: {sequences.Count} colors " +
                      $"({string.Join(", ", sequences.Select(s => $"{s.colorId} x{s.frames.Length}"))}), settings {SettingsPath}.");
        }

        // The color's folder as the asset database spells it: names like "Yeşil" may be stored decomposed (NFD) on disk.
        private static string FindFolder(string name)
        {
            string wanted = name.Normalize(System.Text.NormalizationForm.FormC);
            return AssetDatabase.GetSubFolders(ArtFolder)
                .FirstOrDefault(f => Path.GetFileName(f).Normalize(System.Text.NormalizationForm.FormC) == wanted);
        }

        // The folder's frames in play order: by the number after the last '-' (so 10 follows 9), never by name.
        public static List<string> FramePaths(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return new List<string>();
            return AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetDirectoryName(p)?.Replace('\\', '/') == folder && FrameNumber.IsMatch(Path.GetFileNameWithoutExtension(p)))
                .OrderBy(p => int.Parse(FrameNumber.Match(Path.GetFileNameWithoutExtension(p)).Groups[1].Value))
                .ToList();
        }

        // One full-canvas sprite, pivot on the bottle's bottom-center, so every frame of every color lines up.
        private static Sprite ImportFrame(string path, out float ppu, out Vector2Int canvas)
        {
            ppu = 100f;
            canvas = Vector2Int.zero;
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogError($"[Curtain Bottle] Missing frame {path}.");
                return null;
            }
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            canvas = new Vector2Int(width, height);
            var pivot = new Vector2(BottleCenterColumn / width, 1f - BottleBottomRow / height);

            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            bool changed = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                           textureSettings.spriteAlignment != (int)SpriteAlignment.Custom || textureSettings.spritePivot != pivot ||
                           textureSettings.spriteMeshType != SpriteMeshType.Tight || !importer.alphaIsTransparency;
            if (changed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.ReadTextureSettings(textureSettings);
                textureSettings.spriteAlignment = (int)SpriteAlignment.Custom;
                textureSettings.spritePivot = pivot;
                textureSettings.spriteMeshType = SpriteMeshType.Tight;
                importer.SetTextureSettings(textureSettings);
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            ppu = importer.spritePixelsPerUnit;
            var sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (sprite == null) Debug.LogError($"[Curtain Bottle] Could not import {path} as a sprite.");
            return sprite;
        }

        // The closed curtain's visible width and its height above the bottle's bottom (canvas pixels), for the layout.
        private static Vector2 MeasureClosed(string path, Vector2Int canvas)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path))) return new Vector2(BottleWidthPixels * 1.5f, BottleWidthPixels * 3.2f);
                Color32[] pixels = texture.GetPixels32();
                int w = texture.width, h = texture.height;
                int xMin = w, xMax = -1, top = h;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        if (pixels[y * w + x].a < VisibleAlpha) continue;
                        int row = h - 1 - y;
                        if (x < xMin) xMin = x;
                        if (x > xMax) xMax = x;
                        if (row < top) top = row;
                    }
                }
                float halfWidth = Mathf.Max(BottleCenterColumn - xMin, xMax + 1 - BottleCenterColumn);
                return new Vector2(halfWidth * 2f, BottleBottomRow - top);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static bool Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            if (!success) Debug.LogError($"[Curtain Bottle] Could not save {path}.");
            return success;
        }

        // Same sprite material as the bottles, so the curtain reacts to 2D lighting like the rest of the board.
        private static Material FindBottleSpriteMaterial()
        {
            var bottle = AssetDatabase.LoadAssetAtPath<GameObject>(BottlePrefabPath);
            SpriteRenderer renderer = bottle != null ? bottle.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.name == "Sprite") : null;
            return renderer != null ? renderer.sharedMaterial : null;
        }

        // Works on the open scene if it is the game scene (left dirty for the user to save), otherwise opens it
        // additively, saves and closes it, so the user's current scene is never replaced.
        private static void AssignToGameScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<CurtainsView>(ViewPrefabPath);
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);

            LevelBootstrapper bootstrapper = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<LevelBootstrapper>(true)).FirstOrDefault();
            if (bootstrapper == null)
            {
                Debug.LogError($"[Curtain Bottle] {GameScenePath} has no LevelBootstrapper; assign {ViewPrefabPath} manually.");
            }
            else
            {
                var serialized = new SerializedObject(bootstrapper);
                SerializedProperty property = serialized.FindProperty("curtainsPrefab");
                if (property.objectReferenceValue != prefab)
                {
                    property.objectReferenceValue = prefab;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!wasOpen) EditorSceneManager.SaveScene(scene);
                }
            }
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
