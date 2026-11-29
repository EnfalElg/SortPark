using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Generates the reusable <c>SlidingLid</c> prefab from the artist's parts in Assets/Sprites/AcilirKapanirKapak,
    /// plus its opening mask sprite, the settings asset and the light beam (<see cref="SlidingLidLight"/>) with its settings.
    ///
    /// The five PNGs share one 2480 x 3508 canvas: each part is drawn where it belongs in the assembled lid, and
    /// each sprite slice keeps that placement. So the parts are aligned by their canvas coordinates (slice rect +
    /// pivot), not by sprite bounds, which include transparent padding. Measurements (mask, travel, rim width) come
    /// from the PNGs' alpha at full source resolution.
    ///
    /// The mask is the union of the two closed lid halves (the opening at the height of the lid), slightly dilated
    /// so the halves' soft edges are never clipped when closed. It is filled, unlike the hollow rim sprites.
    ///
    /// Runs automatically once after scripts compile if the prefab doesn't exist yet, and on demand from
    /// Tools ▸ Ball Sort ▸ Rebuild Sliding Lid (rebuilding keeps the settings asset's values and the mount tuning).
    /// Missing artwork is reported, never replaced.
    /// </summary>
    [InitializeOnLoad]
    public static class SlidingLidBuilder
    {
        public const string PrefabPath = "Assets/Prefabs/SlidingLid.prefab";
        public const string SettingsPath = "Assets/Data/SlidingLidSettings.asset";
        public const string LightSettingsPath = "Assets/Data/SlidingLidLightSettings.asset";
        public const string ArtFolder = "Assets/Sprites/AcilirKapanirKapak";
        public const string BackRimPath = ArtFolder + "/IMG_5722.PNG";
        public const string RightLidPath = ArtFolder + "/IMG_5723.PNG";
        public const string LeftLidPath = ArtFolder + "/IMG_5724.PNG";
        public const string FrontRimPath = ArtFolder + "/IMG_5725.PNG";
        public const string ReferencePath = ArtFolder + "/IMG_5726.PNG"; // assembled lid, for checking only
        public const string MaskPath = ArtFolder + "/SlidingLidMask.png";

        public const string PreviewScenePath = "Assets/Scenes/SlidingLidPreview.unity";

        private const string BottlePrefabPath = "Assets/Prefabs/Bottle.prefab";
        // Unlit: the light glows the same whatever the 2D lighting.
        internal const string UnlitSpriteMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        private const string LayoutPath = "Assets/Data/Level_Prototype.asset"; // the BoardLayoutSettings used by SampleScene

        // Inside the lid's SortingGroup. The light sits between the back rim and the halves: the beam rises in front
        // of the back rim, shows only through the gap while the halves part, and its base stays behind the front rim.
        // The mask's custom range (back, front] = (BeamCoreOrder, RightLidOrder] covers only the two lids.
        public const int BackRimOrder = 0;
        public const int LightGlowOrder = 1;
        public const int BeamHazeOrder = 2;
        public const int BeamCoreOrder = 3;
        public const int LeftLidOrder = 4;
        public const int RightLidOrder = 5;
        public const int FrontRimOrder = 6;
        // The whole lid relative to the board: above the balls (0) and the bottle glass (1).
        public const int LidSortingGroupOrder = 2;

        // Mask growth around the lid silhouettes, in source pixels: covers the anti-aliased edges and the
        // filtering of the downscaled lid textures.
        private const int MaskDilation = 2;
        // Extra slide past the mask edge, in source pixels, for the same filtering.
        private const int TravelMargin = 4;
        // Default mount: rim as wide as the bottle mouth, front rim covering the mouth lip.
        private const float DefaultWidthRatio = 1f;
        private static readonly Vector2 DefaultMountOffset = new Vector2(0f, 0.09f);

        static SlidingLidBuilder()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        private static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoSetup;
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SlidingLidAnimator>(PrefabPath) == null) Build();
        }

        [MenuItem("Tools/Ball Sort/Rebuild Sliding Lid")]
        public static void Build()
        {
            var missing = new List<string>();
            Part backRim = Part.Load(BackRimPath, missing);
            Part leftLid = Part.Load(LeftLidPath, missing);
            Part rightLid = Part.Load(RightLidPath, missing);
            Part frontRim = Part.Load(FrontRimPath, missing);
            if (missing.Count > 0)
            {
                Debug.LogError($"[Sliding Lid] Missing artwork, prefab not built: {string.Join(", ", missing)}");
                return;
            }
            if (!Mathf.Approximately(leftLid.PixelsPerUnit, backRim.PixelsPerUnit) || !Mathf.Approximately(rightLid.PixelsPerUnit, backRim.PixelsPerUnit) ||
                !Mathf.Approximately(frontRim.PixelsPerUnit, backRim.PixelsPerUnit))
            {
                Debug.LogError("[Sliding Lid] The lid parts must share one Pixels Per Unit to stay aligned.");
                return;
            }
            float ppu = backRim.PixelsPerUnit;

            // Alpha measurements on the shared canvas (source pixels, origin bottom-left).
            RectInt left = leftLid.AlphaBounds(1);
            RectInt right = rightLid.AlphaBounds(1);
            RectInt opening = Union(left, right);
            RectInt mask = new RectInt(opening.xMin - MaskDilation, opening.yMin - MaskDilation,
                                       opening.width + MaskDilation * 2, opening.height + MaskDilation * 2);
            float rimWidthPixels = Mathf.Max(frontRim.AlphaBounds(128).width, backRim.AlphaBounds(128).width);

            // Lid origin: the center of the opening.
            Vector2 origin = opening.center;

            // Each half slides until its inner edge passes the far edge of the mask.
            float leftTravel = left.xMax - mask.xMin;
            float rightTravel = mask.xMax - right.xMin;
            float hiddenTravel = (Mathf.Max(leftTravel, rightTravel) + TravelMargin) / ppu;

            Sprite maskSprite = WriteMask(leftLid, rightLid, mask, ppu);
            if (maskSprite == null) return;

            Vector3 leftClosed = leftLid.LocalPosition(origin, ppu);
            Vector3 rightClosed = rightLid.LocalPosition(origin, ppu);

            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/Data");
            SlidingLidSettings settings = GetOrCreate<SlidingLidSettings>(SettingsPath);
            SlidingLidLightSettings lightSettings = GetOrCreate<SlidingLidLightSettings>(LightSettingsPath);
            Material spriteMaterial = FindBottleSpriteMaterial();

            // Rebuilding keeps the mount tuning of an existing prefab.
            float widthRatio = DefaultWidthRatio;
            Vector2 mountOffset = DefaultMountOffset;
            var existing = AssetDatabase.LoadAssetAtPath<SlidingLidMount>(PrefabPath);
            if (existing != null)
            {
                var previous = new SerializedObject(existing);
                widthRatio = previous.FindProperty("widthRatio").floatValue;
                mountOffset = previous.FindProperty("offset").vector2Value;
            }

            var root = new GameObject("SlidingLid");
            try
            {
                SortingGroup group = root.AddComponent<SortingGroup>();
                group.sortingOrder = LidSortingGroupOrder;

                SpriteRenderer back = CreateRenderer(root.transform, "BackRim", backRim, origin, ppu, BackRimOrder, SpriteMaskInteraction.None, spriteMaterial);
                SpriteRenderer leftRenderer = CreateRenderer(root.transform, "LeftLid", leftLid, origin, ppu, LeftLidOrder, SpriteMaskInteraction.VisibleInsideMask, spriteMaterial);
                SpriteRenderer rightRenderer = CreateRenderer(root.transform, "RightLid", rightLid, origin, ppu, RightLidOrder, SpriteMaskInteraction.VisibleInsideMask, spriteMaterial);
                CreateRenderer(root.transform, "FrontRim", frontRim, origin, ppu, FrontRimOrder, SpriteMaskInteraction.None, spriteMaterial);

                var maskObject = new GameObject("LidMask");
                maskObject.transform.SetParent(root.transform, false);
                maskObject.transform.localPosition = new Vector3((mask.xMin - origin.x) / ppu, (mask.yMin - origin.y) / ppu, 0f);
                var spriteMask = maskObject.AddComponent<SpriteMask>();
                spriteMask.sprite = maskSprite;
                spriteMask.alphaCutoff = 0.5f;
                spriteMask.isCustomRangeActive = true;
                spriteMask.frontSortingLayerID = back.sortingLayerID;
                spriteMask.frontSortingOrder = RightLidOrder;
                spriteMask.backSortingLayerID = back.sortingLayerID;
                spriteMask.backSortingOrder = BeamCoreOrder;

                var animator = root.AddComponent<SlidingLidAnimator>();
                var serializedAnimator = new SerializedObject(animator);
                serializedAnimator.FindProperty("settings").objectReferenceValue = settings;
                serializedAnimator.FindProperty("leftLid").objectReferenceValue = leftRenderer.transform;
                serializedAnimator.FindProperty("rightLid").objectReferenceValue = rightRenderer.transform;
                serializedAnimator.FindProperty("leftClosedPosition").vector3Value = leftClosed;
                serializedAnimator.FindProperty("rightClosedPosition").vector3Value = rightClosed;
                serializedAnimator.FindProperty("hiddenTravel").floatValue = hiddenTravel;
                serializedAnimator.ApplyModifiedPropertiesWithoutUndo();

                var mount = root.AddComponent<SlidingLidMount>();
                var serializedMount = new SerializedObject(mount);
                serializedMount.FindProperty("rimWidth").floatValue = rimWidthPixels / ppu;
                serializedMount.FindProperty("widthRatio").floatValue = widthRatio;
                serializedMount.FindProperty("offset").vector2Value = mountOffset;
                serializedMount.ApplyModifiedPropertiesWithoutUndo();

                CreateLight(root.transform, animator, lightSettings, mask.width / ppu);

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success || prefab == null)
                {
                    Debug.LogError($"[Sliding Lid] Could not save {PrefabPath}.");
                    return;
                }
                AssetDatabase.SaveAssets();
                Debug.Log($"[Sliding Lid] Generated {PrefabPath} (settings: {SettingsPath}, mask: {MaskPath}). " +
                          $"Opening {opening.width} x {opening.height} px, travel {hiddenTravel:0.###}, rim width {rimWidthPixels / ppu:0.###} units.", prefab);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Isolated scene to preview the lid on real bottles (<see cref="SlidingLidPreview"/>): Play it and use the
        /// on-screen buttons. Overwrites an existing preview scene.
        /// </summary>
        [MenuItem("Tools/Ball Sort/Create Sliding Lid Preview Scene")]
        public static void CreatePreviewScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SlidingLidAnimator>(PrefabPath) == null) Build();
            var lid = AssetDatabase.LoadAssetAtPath<SlidingLidAnimator>(PrefabPath);
            var bottle = AssetDatabase.LoadAssetAtPath<BottleView>(BottlePrefabPath);
            var layout = AssetDatabase.LoadAssetAtPath<BoardLayoutSettings>(LayoutPath);
            if (lid == null || bottle == null || layout == null)
            {
                Debug.LogError($"[Sliding Lid] Preview needs {PrefabPath}, {BottlePrefabPath} and {LayoutPath}.");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.192f, 0.302f, 0.475f, 1f); // SampleScene background

            // Same global 2D light as SampleScene (the sprites use the lit material). Looked up by name so the editor
            // assembly needs no URP reference.
            System.Type lightType = TypeCache.GetTypesDerivedFrom<Behaviour>()
                .FirstOrDefault(type => type.FullName == "UnityEngine.Rendering.Universal.Light2D");
            if (lightType != null)
            {
                var light = new GameObject("Global Light 2D").AddComponent(lightType);
                var serializedLight = new SerializedObject(light);
                serializedLight.FindProperty("m_LightType").intValue = 4; // Global
                serializedLight.ApplyModifiedPropertiesWithoutUndo();
            }

            var preview = new GameObject("SlidingLidPreview").AddComponent<SlidingLidPreview>();
            var serializedPreview = new SerializedObject(preview);
            serializedPreview.FindProperty("bottlePrefab").objectReferenceValue = bottle;
            serializedPreview.FindProperty("lidPrefab").objectReferenceValue = lid;
            serializedPreview.FindProperty("layout").objectReferenceValue = layout;
            serializedPreview.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, PreviewScenePath);
            Debug.Log($"[Sliding Lid] Created {PreviewScenePath}. Press Play to preview the lid.");
        }

        // LidLight at the opening center; its sprites are generated at runtime (shared by all lids), so the renderers
        // are saved without one and stay hidden until the lid opens.
        private static void CreateLight(Transform root, SlidingLidAnimator animator, SlidingLidLightSettings settings, float openingWidth)
        {
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMaterialPath);
            if (unlit == null) Debug.LogWarning($"[Sliding Lid] {UnlitSpriteMaterialPath} not found; the light uses the default sprite material.");

            var lightObject = new GameObject("LidLight");
            lightObject.transform.SetParent(root, false);
            SpriteRenderer CreateLayer(string layerName, int order)
            {
                var go = new GameObject(layerName);
                go.transform.SetParent(lightObject.transform, false);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sortingOrder = order;
                renderer.maskInteraction = SpriteMaskInteraction.None; // never clipped by the lid mask
                if (unlit != null) renderer.sharedMaterial = unlit;
                renderer.enabled = false;
                return renderer;
            }

            SpriteRenderer glow = CreateLayer("Glow", LightGlowOrder);
            SpriteRenderer haze = CreateLayer("BeamHaze", BeamHazeOrder);
            SpriteRenderer core = CreateLayer("BeamCore", BeamCoreOrder);

            var light = lightObject.AddComponent<SlidingLidLight>();
            var serialized = new SerializedObject(light);
            serialized.FindProperty("settings").objectReferenceValue = settings;
            serialized.FindProperty("lid").objectReferenceValue = animator;
            serialized.FindProperty("glow").objectReferenceValue = glow;
            serialized.FindProperty("beamHaze").objectReferenceValue = haze;
            serialized.FindProperty("beamCore").objectReferenceValue = core;
            serialized.FindProperty("openingWidth").floatValue = openingWidth;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SpriteRenderer CreateRenderer(Transform parent, string name, Part part, Vector2 origin, float ppu, int order,
                                                     SpriteMaskInteraction maskInteraction, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = part.LocalPosition(origin, ppu);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = part.Sprite;
            renderer.sortingOrder = order;
            renderer.maskInteraction = maskInteraction;
            if (material != null) renderer.sharedMaterial = material;
            return renderer;
        }

        // Same sprite material as the bottles, so the lid reacts to 2D lighting like the rest of the board.
        private static Material FindBottleSpriteMaterial()
        {
            var bottle = AssetDatabase.LoadAssetAtPath<GameObject>(BottlePrefabPath);
            SpriteRenderer renderer = bottle != null ? bottle.GetComponentInChildren<SpriteRenderer>(true) : null;
            return renderer != null ? renderer.sharedMaterial : null;
        }

        // Filled white silhouette of both closed halves (alpha only matters), imported as a sprite with the lids' PPU.
        private static Sprite WriteMask(Part leftLid, Part rightLid, RectInt mask, float ppu)
        {
            int width = mask.width, height = mask.height;
            var covered = new bool[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int canvasX = mask.xMin + x, canvasY = mask.yMin + y;
                    covered[y * width + x] = leftLid.Alpha(canvasX, canvasY) > 0 || rightLid.Alpha(canvasX, canvasY) > 0;
                }
            }

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool inside = false;
                    for (int dy = -MaskDilation; dy <= MaskDilation && !inside; dy++)
                    {
                        int sy = y + dy;
                        if (sy < 0 || sy >= height) continue;
                        for (int dx = -MaskDilation; dx <= MaskDilation; dx++)
                        {
                            int sx = x + dx;
                            if (sx < 0 || sx >= width || !covered[sy * width + sx]) continue;
                            inside = true;
                            break;
                        }
                    }
                    pixels[y * width + x] = new Color32(255, 255, 255, inside ? (byte)255 : (byte)0);
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(MaskPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(MaskPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(MaskPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed; // keeps the edge exact
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(MaskPath);
            if (sprite == null) Debug.LogError($"[Sliding Lid] Could not import {MaskPath} as a sprite.");
            return sprite;
        }

        private static RectInt Union(RectInt a, RectInt b)
        {
            int xMin = Mathf.Min(a.xMin, b.xMin), yMin = Mathf.Min(a.yMin, b.yMin);
            return new RectInt(xMin, yMin, Mathf.Max(a.xMax, b.xMax) - xMin, Mathf.Max(a.yMax, b.yMax) - yMin);
        }

        // Existing assets keep their values.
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

        /// <summary>One artwork part: its sprite and its full-resolution source pixels on the shared canvas.</summary>
        private sealed class Part
        {
            private Color32[] pixels;
            private int width;
            private int height;

            public Sprite Sprite { get; private set; }
            public float PixelsPerUnit { get; private set; }

            /// <summary>Sprite rect in source pixels (the texture may be imported downscaled).</summary>
            public Rect SourceRect { get; private set; }
            public Vector2 SourcePivot { get; private set; }

            public static Part Load(string path, List<string> missing)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (sprite == null || importer == null || !File.Exists(path))
                {
                    missing.Add(path);
                    return null;
                }

                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(File.ReadAllBytes(path)))
                {
                    missing.Add(path + " (unreadable)");
                    Object.DestroyImmediate(texture);
                    return null;
                }

                // Sprite rects are in imported pixels (textures above the max size are downscaled); scale them back
                // to the source canvas.
                var toSource = new Vector2((float)texture.width / sprite.texture.width, (float)texture.height / sprite.texture.height);
                Rect rect = sprite.rect;
                var part = new Part
                {
                    Sprite = sprite,
                    PixelsPerUnit = importer.spritePixelsPerUnit,
                    SourceRect = new Rect(Vector2.Scale(rect.position, toSource), Vector2.Scale(rect.size, toSource)),
                    SourcePivot = Vector2.Scale(sprite.pivot, toSource),
                    pixels = texture.GetPixels32(),
                    width = texture.width,
                    height = texture.height
                };
                Object.DestroyImmediate(texture);
                return part;
            }

            public byte Alpha(int x, int y) => x < 0 || y < 0 || x >= width || y >= height ? (byte)0 : pixels[y * width + x].a;

            /// <summary>Bounds of the pixels inside the sprite rect with at least the given alpha.</summary>
            public RectInt AlphaBounds(byte minAlpha)
            {
                int xMin = int.MaxValue, yMin = int.MaxValue, xMax = int.MinValue, yMax = int.MinValue;
                int x0 = Mathf.FloorToInt(SourceRect.xMin), x1 = Mathf.CeilToInt(SourceRect.xMax);
                int y0 = Mathf.FloorToInt(SourceRect.yMin), y1 = Mathf.CeilToInt(SourceRect.yMax);
                for (int y = y0; y < y1; y++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        if (Alpha(x, y) < minAlpha) continue;
                        if (x < xMin) xMin = x;
                        if (x > xMax) xMax = x;
                        if (y < yMin) yMin = y;
                        if (y > yMax) yMax = y;
                    }
                }
                return xMax < xMin ? new RectInt() : new RectInt(xMin, yMin, xMax - xMin + 1, yMax - yMin + 1);
            }

            /// <summary>Local position that puts this part's canvas placement relative to <paramref name="origin"/>.</summary>
            public Vector3 LocalPosition(Vector2 origin, float ppu)
            {
                Vector2 pivot = SourceRect.position + SourcePivot;
                return new Vector3((pivot.x - origin.x) / ppu, (pivot.y - origin.y) / ppu, 0f);
            }
        }
    }
}
