using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Generates the <c>ColorReader</c> prefab (Tools ▸ Ball Sort ▸ Rebuild Color Reader) and assigns it to the
    /// game scene's <see cref="LevelBootstrapper"/>, which attaches one to every bottle a level declares as a
    /// Color Reader.
    ///
    /// The prefab composes existing pieces: the SlidingLid prefab as an unmodified nested instance (its mount
    /// tuning, animation and light stay owned by that prefab) and the indicator built from the artwork in
    /// Assets/Sprites/RenkOkuyucu. The indicator art is imported as two slices of the same PNG (pixels untouched):
    /// the strap band, and the buckle + frame, so each can be scaled uniformly to the reference proportions (see
    /// <see cref="ColorReaderIndicator"/>). The ball shown in the indicator is chosen at runtime from the ColorCatalog.
    /// Rebuilding keeps the indicator's Inspector tuning. Missing artwork is reported, never replaced.
    /// </summary>
    public static class ColorReaderBuilder
    {
        public const string PrefabPath = "Assets/Prefabs/ColorReader.prefab";
        public const string ArtPath = "Assets/Sprites/RenkOkuyucu/Top okuyucu.png";
        public const string RingSpriteName = "Top okuyucu_Ring";
        public const string FrameSpriteName = "Top okuyucu_Frame";
        private const string BallPrefabPath = "Assets/Prefabs/Ball.prefab";
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";

        // Slices of the 2480 x 3508 canvas (source pixels, origin bottom-left), from the artwork's alpha bounds. They
        // meet where the buckle's left edge begins (x = 1131): the band alone, then buckle + bar + frame.
        private static readonly Rect RingSlice = new Rect(434, 1592, 697, 231);
        private static readonly Rect FrameSlice = new Rect(1131, 1413, 1190, 656);

        // Board sorting: balls 0, bottle glass 1, lid group 2 (SlidingLidBuilder.LidSortingGroupOrder). The indicator
        // is in front of all of them: the strap wraps the outside of the glass, the frame covers the band's end.
        public const int RingOrder = 3;
        public const int FrameOrder = 4;
        public const int GlowOrder = 5;
        public const int BallOrder = 6;

        // Marks tuning saved by the two-slice indicator; older single-slice values mean something else.
        private const string CurrentLayoutField = "frameJoint";

        [MenuItem("Tools/Ball Sort/Rebuild Color Reader")]
        public static void Build()
        {
            var lidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlidingLidBuilder.PrefabPath);
            if (lidPrefab == null)
            {
                Debug.LogError($"[Color Reader] Missing {SlidingLidBuilder.PrefabPath} (Tools ▸ Ball Sort ▸ Rebuild Sliding Lid); prefab not built.");
                return;
            }
            if (!EnsureSlices(out Sprite ringSprite, out Sprite frameSprite)) return;

            // Board sprites use the ball's (lit) material so the indicator is lit like the balls next to it.
            var ballPrefab = AssetDatabase.LoadAssetAtPath<BallView>(BallPrefabPath);
            SpriteRenderer ballSprite = ballPrefab != null
                ? ballPrefab.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.name == "Sprite")
                : null;
            Material litMaterial = ballSprite != null ? ballSprite.sharedMaterial : null;
            Material unlitMaterial = AssetDatabase.LoadAssetAtPath<Material>(SlidingLidBuilder.UnlitSpriteMaterialPath);

            // Only tuning saved by the current layout is kept: a loaded old prefab already shows the current fields
            // (with defaults), so the saved file itself must contain them.
            string previousTuning = null;
            var previous = AssetDatabase.LoadAssetAtPath<ColorReaderController>(PrefabPath);
            if (previous != null && previous.Indicator != null &&
                System.IO.File.ReadAllText(PrefabPath).Contains(CurrentLayoutField + ":"))
            {
                previousTuning = EditorJsonUtility.ToJson(previous.Indicator);
            }
            string previousController = previous != null ? EditorJsonUtility.ToJson(previous) : null;

            var root = new GameObject("ColorReader");
            try
            {
                var lid = (GameObject)PrefabUtility.InstantiatePrefab(lidPrefab, root.transform);
                lid.name = lidPrefab.name;

                var indicatorObject = new GameObject("Indicator");
                indicatorObject.transform.SetParent(root.transform, false);
                var indicator = indicatorObject.AddComponent<ColorReaderIndicator>();
                if (previousTuning != null) EditorJsonUtility.FromJsonOverwrite(previousTuning, indicator);

                SpriteRenderer ring = CreateRenderer("Ring", indicatorObject.transform, ringSprite, RingOrder, litMaterial);
                SpriteRenderer frame = CreateRenderer("Frame", indicatorObject.transform, frameSprite, FrameOrder, litMaterial);
                SpriteRenderer glow = CreateRenderer("Glow", indicatorObject.transform, null, GlowOrder, unlitMaterial);
                glow.enabled = false;
                SpriteRenderer ball = CreateRenderer("Ball", indicatorObject.transform, null, BallOrder, litMaterial);

                var indicatorSo = new SerializedObject(indicator);
                indicatorSo.FindProperty("ring").objectReferenceValue = ring;
                indicatorSo.FindProperty("frame").objectReferenceValue = frame;
                indicatorSo.FindProperty("glow").objectReferenceValue = glow;
                indicatorSo.FindProperty("ball").objectReferenceValue = ball;
                indicatorSo.ApplyModifiedPropertiesWithoutUndo();

                var controller = root.AddComponent<ColorReaderController>();
                if (previousController != null) EditorJsonUtility.FromJsonOverwrite(previousController, controller);
                var controllerSo = new SerializedObject(controller);
                controllerSo.FindProperty("lid").objectReferenceValue = lid.GetComponent<SlidingLidAnimator>();
                controllerSo.FindProperty("indicator").objectReferenceValue = indicator;
                controllerSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success)
                {
                    Debug.LogError($"[Color Reader] Could not save {PrefabPath}.");
                    return;
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssignToGameScene();
            Debug.Log($"[Color Reader] Built {PrefabPath}.");
        }

        // Imports the indicator PNG as the Ring and Frame slices (only the slicing changes; the pixels never do).
        private static bool EnsureSlices(out Sprite ringSprite, out Sprite frameSprite)
        {
            ringSprite = frameSprite = null;
            if (!(AssetImporter.GetAtPath(ArtPath) is TextureImporter importer))
            {
                Debug.LogError($"[Color Reader] Missing artwork {ArtPath}; prefab not built.");
                return false;
            }

            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(ArtPath).OfType<Sprite>().ToArray();
            ringSprite = sprites.FirstOrDefault(s => s.name == RingSpriteName);
            frameSprite = sprites.FirstOrDefault(s => s.name == FrameSpriteName);
            if (ringSprite != null && frameSprite != null) return true;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            provider.SetSpriteRects(new[] { Slice(RingSpriteName, RingSlice), Slice(FrameSpriteName, FrameSlice) });
            provider.Apply();
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.SaveAndReimport();

            sprites = AssetDatabase.LoadAllAssetsAtPath(ArtPath).OfType<Sprite>().ToArray();
            ringSprite = sprites.FirstOrDefault(s => s.name == RingSpriteName);
            frameSprite = sprites.FirstOrDefault(s => s.name == FrameSpriteName);
            if (ringSprite != null && frameSprite != null) return true;

            Debug.LogError($"[Color Reader] Could not slice {ArtPath} into {RingSpriteName} and {FrameSpriteName}.");
            return false;
        }

        private static SpriteRect Slice(string name, Rect rect) => new SpriteRect
        {
            name = name,
            rect = rect,
            alignment = SpriteAlignment.Center,
            pivot = new Vector2(0.5f, 0.5f),
            spriteID = GUID.Generate()
        };

        private static SpriteRenderer CreateRenderer(string name, Transform parent, Sprite sprite, int order, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (material != null) renderer.sharedMaterial = material;
            return renderer;
        }

        // Works on the open scene if it is the game scene (left dirty for the user to save), otherwise opens it
        // additively, saves and closes it, so the user's current scene is never replaced.
        private static void AssignToGameScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<ColorReaderController>(PrefabPath);
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);

            LevelBootstrapper bootstrapper = scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<LevelBootstrapper>(true)).FirstOrDefault();
            if (bootstrapper == null)
            {
                Debug.LogError($"[Color Reader] No LevelBootstrapper in {GameScenePath}; assign {PrefabPath} to its Color Reader Prefab manually.");
            }
            else
            {
                var serialized = new SerializedObject(bootstrapper);
                SerializedProperty property = serialized.FindProperty("colorReaderPrefab");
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
    }
}
