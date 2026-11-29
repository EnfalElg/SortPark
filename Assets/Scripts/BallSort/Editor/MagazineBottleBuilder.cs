using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Generates the <c>MagazineBottle</c> prefab (Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle) from the artwork in
    /// Assets/Sprites/SarjorluTup and assigns it to the game scene's <see cref="BoardView"/>, which uses it for every
    /// bottle a level declares as <c>"type": "magazineBottle"</c>.
    ///
    /// The three PNGs share one 2480 x 4355 canvas, so their placement is the artist's:
    ///   IMG_5777 - the gold cup's back wall and floor (behind the ball),
    ///   IMG_5778 - the standard long glass tube,
    ///   IMG_5779 - the reservoir, collar and the cup's front rim with the counter window (in front of the ball).
    /// The long tube is shortened without scaling a single pixel: its rim and upper glass are kept as drawn and moved
    /// down, its foot stays seated in the cup where it is drawn, and the glass rows in between are removed; the two kept
    /// parts cross-fade over a few rows so the cut is invisible (MagazineTube.png). The ball rests on the cup floor, and
    /// the mouth sits the configured clearance above it. A mask (MagazineEmergenceMask.png) covers the inside of the
    /// magazine below the cup, with the cup's oval opening cut out: the magazine's balls are drawn only outside it, so
    /// the next ball rises out of the opening instead of showing through the collar.
    ///
    /// Once exhausted, the tube is capped with the standard completion effect: the Bottle prefab's own completion parts
    /// (<see cref="BottleCompletionView"/> with its Lid and CompletionLight) are copied onto a Completion child, which the
    /// view keeps on the tube's axis (Tools ▸ Ball Sort ▸ Add Magazine Completion Cap adds them to an existing prefab
    /// without rebuilding it).
    ///
    /// Art layout and sorting come from <see cref="MagazineBottleSettings"/> (created with defaults if missing; existing
    /// values are kept). Missing artwork is reported, never replaced.
    /// </summary>
    public static class MagazineBottleBuilder
    {
        public const string PrefabPath = "Assets/Prefabs/MagazineBottle.prefab";
        public const string SettingsPath = "Assets/Data/MagazineBottleSettings.asset";
        public const string ArtFolder = "Assets/Sprites/SarjorluTup";
        public const string SupportPath = ArtFolder + "/IMG_5777.PNG";
        public const string TubeSourcePath = ArtFolder + "/IMG_5778.PNG";
        public const string BodyPath = ArtFolder + "/IMG_5779.PNG";
        public const string BodySpriteName = "IMG_5779_0"; // IMG_5779_1 is a stray speck next to the reservoir
        public const string TubePath = ArtFolder + "/MagazineTube.png";
        public const string MaskPath = ArtFolder + "/MagazineEmergenceMask.png";

        private const string BottlePrefabPath = "Assets/Prefabs/Bottle.prefab";
        private const string LayoutPath = "Assets/Data/Level_Prototype.asset"; // the BoardLayoutSettings used by SampleScene
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";

        // Alpha that counts as visible artwork (the tube's soft glow is fainter and ignored by the footprint).
        private const byte FootprintAlpha = 32;
        private const byte OutlineAlpha = 128;
        // The mask reaches this far past the tube's sides and below the deepest waiting ball.
        private const int MaskSideMargin = 24;
        private const int MaskDepthMargin = 40;

        [MenuItem("Tools/Ball Sort/Rebuild Magazine Bottle")]
        public static void Build()
        {
            Canvas support = Canvas.Load(SupportPath, null);
            Canvas tubeSource = Canvas.Load(TubeSourcePath, null);
            Canvas body = Canvas.Load(BodyPath, BodySpriteName);
            if (support == null || tubeSource == null || body == null)
            {
                Debug.LogError($"[Magazine Bottle] Missing artwork in {ArtFolder} (IMG_5777, IMG_5778, IMG_5779 with slice {BodySpriteName}); prefab not built.");
                return;
            }
            if (support.Width != tubeSource.Width || support.Height != tubeSource.Height || body.Width != tubeSource.Width || body.Height != tubeSource.Height)
            {
                Debug.LogError("[Magazine Bottle] The three PNGs must share one canvas size to stay aligned; prefab not built.");
                return;
            }
            if (!Mathf.Approximately(support.PixelsPerUnit, body.PixelsPerUnit))
            {
                Debug.LogError("[Magazine Bottle] IMG_5777 and IMG_5779 must share one Pixels Per Unit; prefab not built.");
                return;
            }

            EnsureFolder("Assets/Data");
            MagazineBottleSettings settings = GetOrCreate<MagazineBottleSettings>(SettingsPath);
            var layout = AssetDatabase.LoadAssetAtPath<BoardLayoutSettings>(LayoutPath);
            BoardMetrics unit = layout != null ? layout.BaseMetrics : new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f);
            float ppu = body.PixelsPerUnit;
            int canvasHeight = body.Height;

            // ---- geometry on the canvas (source pixels, origin top-left) ----
            float ballPixels = settings.TubeVisibleWidth * unit.BallDiameter / unit.BottleWidth;
            float restBottom = settings.BallRestBottom;
            int mouth = Mathf.RoundToInt(restBottom - ballPixels - settings.TubeTopClearance * ballPixels);

            RectInt tubeBounds = tubeSource.AlphaBounds(1);
            int outlineTop = tubeSource.FirstRow(OutlineAlpha, tubeBounds);
            int shift = mouth - outlineTop;
            int topCut = settings.TubeTopCut;
            int blend = settings.TubeSeamBlend;
            int seam = topCut + shift; // where the foot part starts, in its drawn place
            if (shift <= blend || topCut - blend / 2 <= outlineTop || seam + blend / 2 >= tubeBounds.yMax)
            {
                Debug.LogError($"[Magazine Bottle] Tube cut doesn't fit: the mouth moves down {shift}px, the cut is at row {topCut} " +
                               $"(rim at {outlineTop}, foot ends at {tubeBounds.yMax}). Adjust Tube Top Cut / Tube Top Clearance in {SettingsPath}.");
                return;
            }

            var tubeRect = new RectInt(tubeBounds.xMin, tubeBounds.yMin + shift, tubeBounds.width, tubeBounds.yMax - tubeBounds.yMin - shift);
            Sprite tubeSprite = WriteSprite(TubePath, tubeRect, ppu, false,
                (x, y) => ShortTubePixel(tubeSource, x, y, shift, seam, blend));
            if (tubeSprite == null) return;

            // The footprint: everything visible, the stray speck of IMG_5779 excluded (only its body slice counts).
            RectInt bounds = Union(Union(support.AlphaBounds(FootprintAlpha), body.AlphaBounds(FootprintAlpha)),
                                   new RectInt(tubeRect.xMin, mouth, tubeRect.width, tubeRect.yMax - mouth));
            var origin = new Vector2(bounds.center.x, bounds.yMax); // bottom-center of the artwork

            float tubeCenter = settings.TubeCenterX;
            float halfTube = settings.TubeVisibleWidth * 0.5f;
            Vector2 hole = settings.HoleCenter, radii = settings.HoleRadii;
            // Below the cup floor, minus the opening: from the opening's line down past a waiting ball's bottom.
            float waitingBottom = restBottom + settings.StartDepth * ballPixels;
            var maskRect = new RectInt(Mathf.FloorToInt(tubeCenter - halfTube) - MaskSideMargin, Mathf.FloorToInt(hole.y - radii.y) - 2,
                                       Mathf.CeilToInt(settings.TubeVisibleWidth) + MaskSideMargin * 2, 0);
            maskRect.height = Mathf.CeilToInt(waitingBottom) + MaskDepthMargin - maskRect.yMin;
            Sprite maskSprite = WriteSprite(MaskPath, maskRect, ppu, true, (x, y) =>
            {
                float dx = (x - hole.x) / radii.x, dy = (y - hole.y) / radii.y;
                bool covered = y > hole.y && dx * dx + dy * dy > 1f;
                return new Color32(255, 255, 255, covered ? (byte)255 : (byte)0);
            });
            if (maskSprite == null) return;

            Vector3 Local(float x, float y) => new Vector3((x - origin.x) / ppu, (origin.y - y) / ppu, 0f);

            // ---- prefab ----
            Material spriteMaterial = FindBottleSpriteMaterial();
            Font font = ProfileUiSetup.UiFont();

            var root = new GameObject("MagazineBottle");
            try
            {
                root.AddComponent<BottleView>(); // adds the BoxCollider2D touch area
                var view = root.AddComponent<MagazineBottleView>();

                Transform art = CreateChild("Art", root.transform);
                Transform mechanism = CreateChild("Mechanism", art);

                SpriteRenderer back = CreateRenderer("BackSupport", mechanism, support.Sprite, settings.SupportOrder, spriteMaterial);
                back.transform.localPosition = support.LocalPosition(origin, canvasHeight);
                SpriteRenderer tube = CreateRenderer("Tube", mechanism, tubeSprite, settings.TubeOrder, spriteMaterial);
                tube.transform.localPosition = Local(tubeRect.xMin, tubeRect.yMax);
                SpriteRenderer magazineBody = CreateRenderer("MagazineBody", mechanism, body.Sprite, settings.BodyOrder, spriteMaterial);
                magazineBody.transform.localPosition = body.LocalPosition(origin, canvasHeight);

                Transform maskObject = CreateChild("EmergenceMask", mechanism);
                maskObject.localPosition = Local(maskRect.xMin, maskRect.yMax);
                var mask = maskObject.gameObject.AddComponent<SpriteMask>();
                mask.sprite = maskSprite;
                mask.alphaCutoff = 0.5f;
                mask.isCustomRangeActive = true; // balls only (order 0), and only this magazine's (VisibleOutsideMask)
                mask.backSortingLayerID = back.sortingLayerID;
                mask.backSortingOrder = -1;
                mask.frontSortingLayerID = back.sortingLayerID;
                mask.frontSortingOrder = 0;

                Rect window = settings.CounterWindow;
                Transform counterObject = CreateChild("Counter", mechanism);
                counterObject.localPosition = Local(window.center.x, window.center.y);
                var counter = counterObject.gameObject.AddComponent<TextMesh>();
                counter.font = font;
                counter.fontSize = 128;
                counter.characterSize = 0.1f;
                counter.fontStyle = FontStyle.Normal; // Lilita One has one (heavy) weight
                counter.anchor = TextAnchor.MiddleCenter;
                counter.alignment = TextAlignment.Center;
                counter.color = settings.CounterColor;
                counter.text = "0";
                var counterRenderer = counterObject.GetComponent<MeshRenderer>();
                counterRenderer.sharedMaterial = font.material;
                counterRenderer.sortingLayerID = back.sortingLayerID;
                counterRenderer.sortingOrder = settings.CounterOrder;

                var so = new SerializedObject(view);
                so.FindProperty("settings").objectReferenceValue = settings;
                so.FindProperty("art").objectReferenceValue = art;
                so.FindProperty("mechanism").objectReferenceValue = mechanism;
                so.FindProperty("support").objectReferenceValue = back;
                so.FindProperty("tube").objectReferenceValue = tube;
                so.FindProperty("body").objectReferenceValue = magazineBody;
                so.FindProperty("emergenceMask").objectReferenceValue = mask;
                so.FindProperty("counter").objectReferenceValue = counter;
                so.FindProperty("tubeWidth").floatValue = settings.TubeVisibleWidth / ppu;
                so.FindProperty("mouthY").floatValue = (origin.y - mouth) / ppu;
                so.FindProperty("restBottomY").floatValue = (origin.y - restBottom) / ppu;
                so.FindProperty("tubeCenterX").floatValue = (tubeCenter - origin.x) / ppu;
                so.FindProperty("size").vector2Value = new Vector2(bounds.width / ppu, (origin.y - Mathf.Min(bounds.yMin, mouth)) / ppu);
                so.FindProperty("counterWindowHeight").floatValue = window.height / ppu;
                so.ApplyModifiedPropertiesWithoutUndo();
                if (!AddCompletion(root)) return;

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success)
                {
                    Debug.LogError($"[Magazine Bottle] Could not save {PrefabPath}.");
                    return;
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssignToGameScene();
            Debug.Log($"[Magazine Bottle] Built {PrefabPath}: tube shortened by {shift}px (cut at row {topCut}, {blend}-row seam), " +
                      $"artwork {bounds.width}x{bounds.yMax - Mathf.Min(bounds.yMin, mouth)}px, settings {SettingsPath}.");
        }

        /// <summary>
        /// Adds the completion cap to the existing Magazine Bottle prefab (kept as it is otherwise); nothing happens if it
        /// already has one.
        /// </summary>
        [MenuItem("Tools/Ball Sort/Add Magazine Completion Cap")]
        public static void AddCompletionToPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                Debug.LogError($"[Magazine Bottle] Missing {PrefabPath} (Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle).");
                return;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                if (root.GetComponentInChildren<BottleCompletionView>(true) != null) return;
                if (!AddCompletion(root)) return;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[Magazine Bottle] Added the completion cap to {PrefabPath}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // The Bottle prefab's completion parts, as they are (same settings, cap sprite, VFX and sorting), on a Completion
        // child that the view places on the tube's axis; assigned as the bottle's completion view.
        private static bool AddCompletion(GameObject root)
        {
            var view = root.GetComponent<MagazineBottleView>();
            var bottlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BottlePrefabPath);
            BottleCompletionView source = bottlePrefab != null ? bottlePrefab.GetComponentInChildren<BottleCompletionView>(true) : null;
            if (view == null || source == null)
            {
                Debug.LogError($"[Magazine Bottle] Needs a MagazineBottleView and {BottlePrefabPath} with a BottleCompletionView; no cap added.");
                return false;
            }

            var bottle = (GameObject)PrefabUtility.InstantiatePrefab(bottlePrefab);
            try
            {
                PrefabUtility.UnpackPrefabInstance(bottle, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var bottleCompletion = bottle.GetComponentInChildren<BottleCompletionView>(true);
                var copied = new SerializedObject(bottleCompletion);
                var lid = (Transform)copied.FindProperty("lid").objectReferenceValue;
                var light = (SpriteRenderer)copied.FindProperty("lightRenderer").objectReferenceValue;

                var anchor = new GameObject("Completion").transform;
                anchor.SetParent(root.transform, false);
                var completion = anchor.gameObject.AddComponent<BottleCompletionView>();
                EditorUtility.CopySerialized(bottleCompletion, completion); // references the Lid / CompletionLight moved below
                if (lid != null) lid.SetParent(anchor, false);
                if (light != null) light.transform.SetParent(anchor, false);

                var so = new SerializedObject(view);
                so.FindProperty("completionAnchor").objectReferenceValue = anchor;
                so.ApplyModifiedPropertiesWithoutUndo();
                so = new SerializedObject(root.GetComponent<BottleView>());
                so.FindProperty("completion").objectReferenceValue = completion;
                so.ApplyModifiedPropertiesWithoutUndo();
                return true;
            }
            finally
            {
                Object.DestroyImmediate(bottle);
            }
        }

        // The short tube at canvas (x, y): the rim part moved down by 'shift' above the seam, the foot part in its drawn
        // place below it, cross-faded (premultiplied) over 'blend' rows around the seam.
        private static Color32 ShortTubePixel(Canvas tube, int x, int y, int shift, int seam, int blend)
        {
            int blendStart = seam - blend / 2;
            if (y < blendStart) return tube.Get(x, y - shift);
            if (y >= blendStart + blend) return tube.Get(x, y);

            float t = (y - blendStart + 0.5f) / blend;
            Color32 upper = tube.Get(x, y - shift), lower = tube.Get(x, y);
            float a1 = upper.a / 255f * (1f - t), a2 = lower.a / 255f * t, a = a1 + a2;
            if (a <= 0f) return new Color32(0, 0, 0, 0);
            byte Channel(byte c1, byte c2) => (byte)Mathf.Clamp(Mathf.RoundToInt((c1 * a1 + c2 * a2) / a), 0, 255);
            return new Color32(Channel(upper.r, lower.r), Channel(upper.g, lower.g), Channel(upper.b, lower.b),
                               (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
        }

        // Writes rect (canvas pixels, origin top-left) through 'pixel' to a PNG and imports it as a bottom-left-pivot
        // sprite with the artwork's Pixels Per Unit, so it lines up with the source parts.
        private static Sprite WriteSprite(string path, RectInt rect, float ppu, bool isMask, System.Func<int, int, Color32> pixel)
        {
            int width = rect.width, height = rect.height;
            var pixels = new Color32[width * height];
            for (int row = 0; row < height; row++)
            {
                int y = rect.yMax - 1 - row; // texture rows go up
                for (int x = 0; x < width; x++)
                    pixels[row * width + x] = pixel(rect.xMin + x, y);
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
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            if (isMask) importer.textureCompression = TextureImporterCompression.Uncompressed; // keeps the edge exact
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogError($"[Magazine Bottle] Could not import {path} as a sprite.");
            return sprite;
        }

        private static Transform CreateChild(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static SpriteRenderer CreateRenderer(string name, Transform parent, Sprite sprite, int order, Material material)
        {
            Transform t = CreateChild(name, parent);
            var renderer = t.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (material != null) renderer.sharedMaterial = material;
            return renderer;
        }

        // Same sprite material as the bottles, so the magazine reacts to 2D lighting like the rest of the board.
        private static Material FindBottleSpriteMaterial()
        {
            var bottle = AssetDatabase.LoadAssetAtPath<GameObject>(BottlePrefabPath);
            SpriteRenderer renderer = bottle != null ? bottle.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.name == "Sprite") : null;
            return renderer != null ? renderer.sharedMaterial : null;
        }

        // Works on the open scene if it is the game scene (left dirty for the user to save), otherwise opens it
        // additively, saves and closes it, so the user's current scene is never replaced.
        internal static void AssignToGameScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BottleView>(PrefabPath);
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);

            BoardView boardView = scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<BoardView>(true)).FirstOrDefault();
            if (boardView == null)
            {
                Debug.LogError($"[Magazine Bottle] No BoardView in {GameScenePath}; assign {PrefabPath} to its Magazine Bottle Prefab manually.");
            }
            else
            {
                var serialized = new SerializedObject(boardView);
                SerializedProperty property = serialized.FindProperty("magazineBottlePrefab");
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

        /// <summary>
        /// One artwork PNG at full source resolution (canvas pixels, origin top-left, as the settings use them) and the
        /// sprite drawn from it, restricted to that sprite's rect.
        /// </summary>
        private sealed class Canvas
        {
            private Color32[] pixels; // texture order: row 0 at the bottom
            private RectInt spriteRect; // source pixels, origin top-left
            private Vector2 pivot;      // source pixels, origin bottom-left

            public int Width { get; private set; }
            public int Height { get; private set; }
            public Sprite Sprite { get; private set; }
            public float PixelsPerUnit { get; private set; }

            public static Canvas Load(string path, string spriteName)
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
                Rect rect = sprite.rect;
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
                canvas.spriteRect = new RectInt(xMin, texture.height - yMaxBottom, xMax - xMin, yMaxBottom - yMinBottom);
                Object.DestroyImmediate(texture);
                return canvas;
            }

            public Color32 Get(int x, int y) =>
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

            /// <summary>First row (from the top) inside <paramref name="within"/> holding a pixel with at least the given alpha.</summary>
            public int FirstRow(byte minAlpha, RectInt within)
            {
                for (int y = within.yMin; y < within.yMax; y++)
                    for (int x = within.xMin; x < within.xMax; x++)
                        if (Get(x, y).a >= minAlpha) return y;
                return within.yMin;
            }

            /// <summary>Local position of the sprite's pivot relative to <paramref name="origin"/> (canvas, origin top-left).</summary>
            public Vector3 LocalPosition(Vector2 origin, int canvasHeight) =>
                new Vector3((pivot.x - origin.x) / PixelsPerUnit, (pivot.y - (canvasHeight - origin.y)) / PixelsPerUnit, 0f);
        }
    }
}
