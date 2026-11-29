using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Generates the Pressure Button prefabs (Tools ▸ Ball Sort ▸ Rebuild Pressure Button) from the artwork in
    /// Assets/Sprites/DugmeliBlocker and assigns them to the game scene (BoardView's Pressure Button and controlled-bottle
    /// prefabs, the LevelBootstrapper's Pressure Buttons prefab).
    ///
    /// The six PNGs share one 2480 x 3508 canvas: laid over each other they are the finished mechanism, so every part is
    /// placed at its own canvas coordinates relative to one pivot (the bottom-center of the base) and never moved,
    /// stretched or scaled on its own:
    ///   -1 / -3  back of the controlled / button gold cup with its floor (behind the balls),
    ///   -2       the long tube (the controlled bottle's glass, drawn for four balls),
    ///   -4       the short button tube,
    ///   -5       platform disc and spring (sliced into Platform and Spring, so the spring can follow the platform),
    ///   -6       the whole base: both cups' front rims and the bridge between them (in front of the balls, hiding both
    ///            tubes' rounded bottoms exactly as in the artwork).
    /// Only the slicing of -5 and -6 changes; the pixels never do. Geometry is measured on the full canvas, so a rebuild
    /// never depends on previous slices. Two soft light textures (glow, indicator) are generated.
    ///
    /// Prefabs: PressureButtonAssembly (the whole mechanism and the button bottle's view: BottleView +
    /// <see cref="PressureButtonView"/>, with the SlidingLid prefab as an unmodified nested instance under
    /// <see cref="PressureLidController"/> and the light, <see cref="PressureConnectionView"/>), PressureControlledBottle
    /// (the Bottle prefab without its glass + <see cref="PressureControlledBottleView"/>) and PressureButtons
    /// (<see cref="PressureButtonsView"/>). Sorting and timing come from <see cref="PressureButtonSettings"/> (created
    /// with defaults if missing; existing values are kept).
    /// </summary>
    public static class PressureButtonBuilder
    {
        public const string ArtFolder = "Assets/Sprites/DugmeliBlocker";
        public const string ControlledBackPath = ArtFolder + "/Untitled_Artwork-1.png";
        public const string ButtonBackPath = ArtFolder + "/Untitled_Artwork-3.png";
        public const string LongTubePath = ArtFolder + "/Untitled_Artwork-2.png";
        public const string ShortTubePath = ArtFolder + "/Untitled_Artwork-4.png";
        public const string SpringPath = ArtFolder + "/Untitled_Artwork-5.png";
        public const string BasePath = ArtFolder + "/Untitled_Artwork-6.png";
        public const string GlowPath = ArtFolder + "/PressureGlow.png";
        public const string IndicatorPath = ArtFolder + "/PressureIndicator.png";

        public const string AssemblyPrefabPath = "Assets/Prefabs/PressureButtonAssembly.prefab";
        public const string ControlledPrefabPath = "Assets/Prefabs/PressureControlledBottle.prefab";
        public const string ViewPrefabPath = "Assets/Prefabs/PressureButtons.prefab";
        public const string SettingsPath = "Assets/Data/PressureButtonSettings.asset";
        // Earlier, separately positioned prefabs: the button's is renamed to the assembly (keeping its GUID), the stretched
        // connection is removed.
        private const string FormerButtonPrefabPath = "Assets/Prefabs/PressureButtonBottle.prefab";
        private const string FormerConnectionPrefabPath = "Assets/Prefabs/PressureConnection.prefab";

        public const string PlatformSprite = "PressureButton_Platform";
        public const string SpringSprite = "PressureButton_Spring";
        public const string BaseSprite = "PressureButton_Base";

        private const string BottlePrefabPath = "Assets/Prefabs/Bottle.prefab";
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";
        private const byte OutlineAlpha = 128;
        private const byte FootprintAlpha = 32;

        // The bridge's front face between the two cup fronts (source columns / rows: face rows 2640-2770), lit by the glow;
        // the indicator sits on the soft spot drawn in the face's middle.
        private const int BridgeStartColumn = 995;
        private const int BridgeEndColumn = 1390;
        private const float GlowRow = 2702f;
        private const int GlowHeight = 170;
        private const float IndicatorRow = 2700f;
        private const int IndicatorSize = 200;

        [MenuItem("Tools/Ball Sort/Rebuild Pressure Button")]
        public static void Build()
        {
            EnsureFolder("Assets/Data");
            PressureButtonSettings settings = GetOrCreate<PressureButtonSettings>(SettingsPath);
            MigrateFormerPrefabs();

            // ---- geometry on the full canvases (source pixels, origin top-left), independent of any slicing ----
            Canvas springCanvas = Canvas.Load(SpringPath, null, whole: true);
            Canvas baseCanvas = Canvas.Load(BasePath, null, whole: true);
            Canvas longCanvas = Canvas.Load(LongTubePath, null, whole: true);
            Canvas shortCanvas = Canvas.Load(ShortTubePath, null, whole: true);
            if (springCanvas == null || baseCanvas == null || longCanvas == null || shortCanvas == null)
            {
                Debug.LogError($"[Pressure Button] Missing artwork in {ArtFolder}; prefabs not built.");
                return;
            }
            int h = baseCanvas.Height;
            RectInt springBounds = springCanvas.AlphaBounds(1);
            RectInt baseBounds = baseCanvas.AlphaBounds(1);
            RectInt longOutline = longCanvas.AlphaBounds(OutlineAlpha);
            RectInt shortOutline = shortCanvas.AlphaBounds(OutlineAlpha);

            // ---- slices (source pixels, origin top-left; the importer keeps them) ----
            if (!Slice(SpringPath,
                    Rect(PlatformSprite, springBounds.xMin, springBounds.yMin, springBounds.xMax, settings.PlatformBottomRow, h, new Vector2(0.5f, 0.5f)),
                    Rect(SpringSprite, springBounds.xMin, settings.SpringTopRow, springBounds.xMax, springBounds.yMax, h, new Vector2(0.5f, 0f))) ||
                !Slice(BasePath, Rect(BaseSprite, baseBounds.xMin, baseBounds.yMin, baseBounds.xMax, baseBounds.yMax, h, new Vector2(0.5f, 0.5f))))
                return;

            Canvas platform = Canvas.Load(SpringPath, PlatformSprite);
            Canvas spring = Canvas.Load(SpringPath, SpringSprite);
            Canvas frontBase = Canvas.Load(BasePath, BaseSprite);
            Canvas buttonBack = Canvas.Load(ButtonBackPath, null);
            Canvas controlledBack = Canvas.Load(ControlledBackPath, null);
            Canvas shortTube = Canvas.Load(ShortTubePath, null);
            Canvas longTube = Canvas.Load(LongTubePath, null);
            if (new[] { platform, spring, frontBase, buttonBack, controlledBack, shortTube, longTube }.Any(c => c == null))
            {
                Debug.LogError($"[Pressure Button] Could not load every part of {ArtFolder} after slicing; prefabs not built.");
                return;
            }
            float ppu = baseCanvas.PixelsPerUnit;

            // The pivot: bottom-center of the base as seen. Everything is local to it, in canvas pixels / ppu.
            RectInt baseVisible = baseCanvas.AlphaBounds(FootprintAlpha);
            var pivot = new Vector2(baseVisible.center.x, baseVisible.yMax);
            Vector3 Local(float x, float y) => new Vector3((x - pivot.x) / ppu, (pivot.y - y) / ppu, 0f);
            float buttonTubeX = shortOutline.center.x, controlledTubeX = longOutline.center.x;

            Material lit = FindBottleSpriteMaterial();
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(SlidingLidBuilder.UnlitSpriteMaterialPath);
            Sprite glowSprite = WriteGlow(GlowPath, BridgeEndColumn - BridgeStartColumn, GlowHeight, ppu, capsule: true);
            Sprite indicatorSprite = WriteGlow(IndicatorPath, IndicatorSize, IndicatorSize, ppu, capsule: false);
            var lidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlidingLidBuilder.PrefabPath);
            if (glowSprite == null || indicatorSprite == null) return;
            if (lidPrefab == null)
            {
                Debug.LogError($"[Pressure Button] Missing {SlidingLidBuilder.PrefabPath} (Tools ▸ Ball Sort ▸ Rebuild Sliding Lid).");
                return;
            }

            // ---- the assembly: the button bottle's view drawing the whole mechanism ----
            var root = new GameObject("PressureButtonAssembly");
            try
            {
                root.AddComponent<BottleView>(); // with its BoxCollider2D touch area
                var view = root.AddComponent<PressureButtonView>();
                Transform visual = Child("VisualRoot", root.transform);
                Transform back = Child("BackAssembly", visual);
                Renderer("ButtonCupBack", back, buttonBack, pivot, settings.BackOrder, lit);
                Renderer("ControlledCupBack", back, controlledBack, pivot, settings.BackOrder, lit);
                SpriteRenderer springRenderer = Renderer("ButtonSpring", visual, spring, pivot, settings.SpringOrder, lit);
                SpriteRenderer platformRenderer = Renderer("ButtonPlatform", visual, platform, pivot, settings.PlatformOrder, lit);
                SpriteRenderer buttonTube = Renderer("ButtonTube", visual, shortTube, pivot, settings.TubeOrder, lit);
                SpriteRenderer controlledTube = Renderer("ControlledTube", visual, longTube, pivot, settings.TubeOrder, lit);

                // The SlidingLid as is, on the long tube's mouth (its rim's top center), as wide as the rim.
                Transform lidMount = Child("ControlledLid", visual);
                lidMount.localPosition = Local(controlledTubeX, longOutline.yMin);
                var lidController = lidMount.gameObject.AddComponent<PressureLidController>();
                var lid = (GameObject)PrefabUtility.InstantiatePrefab(lidPrefab, lidMount);
                lid.name = lidPrefab.name;
                lid.GetComponent<SlidingLidMount>().Fit(Vector3.zero, longOutline.width / ppu);

                SpriteRenderer front = Renderer("FrontAssembly", visual, frontBase, pivot, settings.BaseOrder, lit);

                // The light along the bridge's front face, as drawn (never stretched).
                Transform lightRoot = Child("ConnectionLight", visual);
                float bridgeMiddle = (BridgeStartColumn + BridgeEndColumn) * 0.5f;
                lightRoot.localPosition = Local(bridgeMiddle, GlowRow);
                var connection = lightRoot.gameObject.AddComponent<PressureConnectionView>();
                SpriteRenderer glow = Plain("Glow", lightRoot, glowSprite, settings.GlowOrder, unlit, Vector3.zero);
                SpriteRenderer indicator = Plain("Indicator", lightRoot, indicatorSprite, settings.GlowOrder + 1, unlit,
                                                 new Vector3(0f, (GlowRow - IndicatorRow) / ppu, 0f));
                glow.enabled = indicator.enabled = false;

                // Whole assembly (the lid's rims included, not its light beam), symmetric about the pivot for the layout.
                Bounds bounds = front.bounds;
                foreach (SpriteRenderer r in visual.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (r == glow || r == indicator || r.sprite == null || r.name.Contains("Beam") || r.name.Contains("Glow")) continue;
                    bounds.Encapsulate(r.bounds);
                }
                float halfWidth = Mathf.Max(-bounds.min.x, bounds.max.x);

                var so = new SerializedObject(lidController);
                so.FindProperty("lid").objectReferenceValue = lid.GetComponent<SlidingLidAnimator>();
                so.ApplyModifiedPropertiesWithoutUndo();
                so = new SerializedObject(connection);
                so.FindProperty("settings").objectReferenceValue = settings;
                so.FindProperty("glow").objectReferenceValue = glow;
                so.FindProperty("indicator").objectReferenceValue = indicator;
                so.ApplyModifiedPropertiesWithoutUndo();

                so = new SerializedObject(view);
                so.FindProperty("settings").objectReferenceValue = settings;
                so.FindProperty("visualRoot").objectReferenceValue = visual;
                so.FindProperty("platform").objectReferenceValue = platformRenderer.transform;
                so.FindProperty("spring").objectReferenceValue = springRenderer.transform;
                so.FindProperty("buttonTube").objectReferenceValue = buttonTube;
                so.FindProperty("controlledTube").objectReferenceValue = controlledTube;
                so.FindProperty("frontAssembly").objectReferenceValue = front;
                so.FindProperty("controlledLid").objectReferenceValue = lidController;
                so.FindProperty("connection").objectReferenceValue = connection;
                so.FindProperty("referenceWidth").floatValue = longOutline.width / ppu;
                so.FindProperty("buttonTubeX").floatValue = Local(buttonTubeX, 0f).x;
                so.FindProperty("buttonMouthY").floatValue = Local(0f, shortOutline.yMin).y;
                so.FindProperty("platformSurfaceY").floatValue = Local(0f, settings.PlatformSurfaceRow).y;
                so.FindProperty("springHeight").floatValue = (springBounds.yMax - settings.SpringTopRow) / ppu;
                so.FindProperty("controlledTubeX").floatValue = Local(controlledTubeX, 0f).x;
                so.FindProperty("controlledMouthY").floatValue = Local(0f, longOutline.yMin).y;
                so.FindProperty("size").vector2Value = new Vector2(halfWidth * 2f, bounds.max.y);
                so.ApplyModifiedPropertiesWithoutUndo();
                if (!Save(root, AssemblyPrefabPath)) return;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            // ---- controlled bottle: the Bottle prefab without its glass (the assembly draws it) ----
            if (!BuildControlledBottle()) return;

            // ---- coordinator ----
            root = new GameObject("PressureButtons");
            try
            {
                var buttons = root.AddComponent<PressureButtonsView>();
                var so = new SerializedObject(buttons);
                so.FindProperty("settings").objectReferenceValue = settings;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (!Save(root, ViewPrefabPath)) return;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssignToGameScene();
            Debug.Log($"[Pressure Button] Built {AssemblyPrefabPath}, {ControlledPrefabPath}, {ViewPrefabPath} (settings {SettingsPath}).");
        }

        // The standard bottle (touch area, slots, completion light) minus its glass sprite, plus the glassless shape.
        private static bool BuildControlledBottle()
        {
            var bottlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BottlePrefabPath);
            if (bottlePrefab == null)
            {
                Debug.LogError($"[Pressure Button] Missing {BottlePrefabPath}; prefabs not built.");
                return false;
            }
            var root = (GameObject)PrefabUtility.InstantiatePrefab(bottlePrefab);
            try
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                root.name = "PressureControlledBottle";
                var bottle = root.GetComponent<BottleView>();
                var so = new SerializedObject(bottle);
                SerializedProperty glass = so.FindProperty("spriteRenderer");
                var glassRenderer = glass.objectReferenceValue as SpriteRenderer;
                glass.objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (glassRenderer != null) Object.DestroyImmediate(glassRenderer.gameObject);
                root.AddComponent<PressureControlledBottleView>();
                return Save(root, ControlledPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // The button prefab of the earlier, separately positioned version becomes the assembly (same GUID, so existing
        // references keep working); its stretched connection prefab is no longer used.
        private static void MigrateFormerPrefabs()
        {
            if (AssetDatabase.LoadMainAssetAtPath(FormerButtonPrefabPath) != null && AssetDatabase.LoadMainAssetAtPath(AssemblyPrefabPath) == null)
            {
                string error = AssetDatabase.MoveAsset(FormerButtonPrefabPath, AssemblyPrefabPath);
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning($"[Pressure Button] Could not rename {FormerButtonPrefabPath}: {error}");
            }
            if (AssetDatabase.LoadMainAssetAtPath(FormerConnectionPrefabPath) != null) AssetDatabase.DeleteAsset(FormerConnectionPrefabPath);
        }

        // A sprite rect from canvas rows/columns (origin top-left) to the importer's space (origin bottom-left).
        private static SpriteRect Rect(string name, int xMin, int yMinTop, int xMax, int yMaxTop, int canvasHeight, Vector2 pivot) => new SpriteRect
        {
            name = name,
            rect = new UnityEngine.Rect(xMin, canvasHeight - yMaxTop, xMax - xMin, yMaxTop - yMinTop),
            alignment = SpriteAlignment.Custom,
            pivot = pivot,
            spriteID = GUID.Generate()
        };

        // Replaces the PNG's slices with the given ones (pixels untouched); keeps existing ones with the same rects.
        private static bool Slice(string path, params SpriteRect[] slices)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogError($"[Pressure Button] Missing artwork {path}.");
                return false;
            }
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = provider.GetSpriteRects();
            bool same = existing.Length == slices.Length && slices.All(s => existing.Any(e => e.name == s.name && e.rect == s.rect && e.pivot == s.pivot));
            if (same) return true;

            foreach (SpriteRect slice in slices)
            {
                SpriteRect old = existing.FirstOrDefault(e => e.name == slice.name);
                if (old != null) slice.spriteID = old.spriteID; // keep references to it
            }
            provider.SetSpriteRects(slices);
            provider.Apply();
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.SaveAndReimport();
            return true;
        }

        // A soft white light (alpha falloff) imported as a centred sprite: a capsule along the bridge, or a round dot.
        private static Sprite WriteGlow(string path, int width, int height, float ppu, bool capsule)
        {
            var pixels = new Color32[width * height];
            float rx = width * 0.5f, ry = height * 0.5f;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x + 0.5f - rx) / rx, dy = (y + 0.5f - ry) / ry;
                    float d;
                    if (capsule)
                    {
                        // Rounded ends over the last half-height, soft top and bottom.
                        float end = Mathf.Max(0f, Mathf.Abs(x + 0.5f - rx) - (rx - ry)) / ry;
                        d = Mathf.Sqrt(end * end + dy * dy);
                    }
                    else
                    {
                        d = Mathf.Sqrt(dx * dx + dy * dy);
                    }
                    float a = Mathf.Clamp01(1f - d);
                    a = Mathf.Pow(a * a * (3f - 2f * a), 0.6f); // smooth, broad falloff
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogError($"[Pressure Button] Could not import {path} as a sprite.");
            return sprite;
        }

        private static Transform Child(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // A part at its place on the canvas, relative to origin (canvas pixels, origin top-left).
        private static SpriteRenderer Renderer(string name, Transform parent, Canvas part, Vector2 origin, int order, Material material)
        {
            SpriteRenderer renderer = Plain(name, parent, part.Sprite, order, material, part.LocalPosition(origin));
            return renderer;
        }

        private static SpriteRenderer Plain(string name, Transform parent, Sprite sprite, int order, Material material, Vector3 position)
        {
            Transform t = Child(name, parent);
            t.localPosition = position;
            var renderer = t.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (material != null) renderer.sharedMaterial = material;
            return renderer;
        }

        private static bool Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            if (!success) Debug.LogError($"[Pressure Button] Could not save {path}.");
            return success;
        }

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
            var buttonPrefab = AssetDatabase.LoadAssetAtPath<BottleView>(AssemblyPrefabPath);
            var controlledPrefab = AssetDatabase.LoadAssetAtPath<BottleView>(ControlledPrefabPath);
            var viewPrefab = AssetDatabase.LoadAssetAtPath<PressureButtonsView>(ViewPrefabPath);
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);

            bool changed = false;
            GameObject[] roots = scene.GetRootGameObjects();
            BoardView boardView = roots.SelectMany(go => go.GetComponentsInChildren<BoardView>(true)).FirstOrDefault();
            LevelBootstrapper bootstrapper = roots.SelectMany(go => go.GetComponentsInChildren<LevelBootstrapper>(true)).FirstOrDefault();
            if (boardView == null || bootstrapper == null)
                Debug.LogError($"[Pressure Button] {GameScenePath} needs a BoardView and a LevelBootstrapper; assign the prefabs manually.");
            if (boardView != null) changed |= Assign(boardView, "pressureButtonPrefab", buttonPrefab);
            if (boardView != null) changed |= Assign(boardView, "pressureControlledPrefab", controlledPrefab);
            if (bootstrapper != null) changed |= Assign(bootstrapper, "pressureButtonsPrefab", viewPrefab);
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!wasOpen) EditorSceneManager.SaveScene(scene);
            }
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        private static bool Assign(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property.objectReferenceValue == value) return false;
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return true;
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

        /// <summary>
        /// One artwork PNG at full source resolution (canvas pixels, origin top-left) and one sprite drawn from it,
        /// restricted to that sprite's rect.
        /// </summary>
        private sealed class Canvas
        {
            private Color32[] pixels; // texture order: row 0 at the bottom
            private RectInt spriteRect; // origin top-left
            private Vector2 pivot;      // source pixels, origin bottom-left

            public int Width { get; private set; }
            public int Height { get; private set; }
            public Sprite Sprite { get; private set; }
            public float PixelsPerUnit { get; private set; }

            /// <summary>
            /// The PNG at <paramref name="path"/> with its sprite named <paramref name="spriteName"/> (or its first one).
            /// <paramref name="whole"/>: measure the whole canvas instead of that sprite's rect.
            /// </summary>
            public static Canvas Load(string path, string spriteName, bool whole = false)
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .FirstOrDefault(s => spriteName == null || s.name == spriteName);
                if (importer == null || sprite == null || !File.Exists(path)) return null;

                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(File.ReadAllBytes(path)))
                {
                    Object.DestroyImmediate(texture);
                    return null;
                }

                // Sprite rects are in imported pixels (textures above the max size are downscaled); scale them back.
                var toSource = new Vector2((float)texture.width / sprite.texture.width, (float)texture.height / sprite.texture.height);
                UnityEngine.Rect rect = sprite.rect;
                var canvas = new Canvas
                {
                    pixels = texture.GetPixels32(),
                    Width = texture.width,
                    Height = texture.height,
                    Sprite = sprite,
                    PixelsPerUnit = importer.spritePixelsPerUnit,
                    pivot = Vector2.Scale(rect.position, toSource) + Vector2.Scale(sprite.pivot, toSource)
                };
                int xMin = Mathf.FloorToInt(rect.xMin * toSource.x), xMax = Mathf.CeilToInt(rect.xMax * toSource.x);
                int yMinBottom = Mathf.FloorToInt(rect.yMin * toSource.y), yMaxBottom = Mathf.CeilToInt(rect.yMax * toSource.y);
                canvas.spriteRect = whole ? new RectInt(0, 0, texture.width, texture.height)
                                          : new RectInt(xMin, texture.height - yMaxBottom, xMax - xMin, yMaxBottom - yMinBottom);
                Object.DestroyImmediate(texture);
                return canvas;
            }

            private Color32 Get(int x, int y) =>
                x < 0 || y < 0 || x >= Width || y >= Height ? new Color32(0, 0, 0, 0) : pixels[(Height - 1 - y) * Width + x];

            /// <summary>Bounds (origin top-left) of the sprite's pixels with at least the given alpha.</summary>
            public RectInt AlphaBounds(byte minAlpha)
            {
                int xMin = int.MaxValue, yMin = int.MaxValue, xMax = int.MinValue, yMax = int.MinValue;
                for (int y = spriteRect.yMin; y < spriteRect.yMax; y++)
                {
                    for (int x = spriteRect.xMin; x < spriteRect.xMax; x++)
                    {
                        if (Get(x, y).a < minAlpha) continue;
                        if (x < xMin) xMin = x;
                        if (x > xMax) xMax = x;
                        if (y < yMin) yMin = y;
                        if (y > yMax) yMax = y;
                    }
                }
                return xMax < xMin ? new RectInt() : new RectInt(xMin, yMin, xMax - xMin + 1, yMax - yMin + 1);
            }

            /// <summary>Local position of the sprite's pivot relative to <paramref name="origin"/> (canvas, origin top-left).</summary>
            public Vector3 LocalPosition(Vector2 origin) =>
                new Vector3((pivot.x - origin.x) / PixelsPerUnit, (pivot.y - (Height - origin.y)) / PixelsPerUnit, 0f);
        }
    }
}
