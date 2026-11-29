using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Tools ▸ Ball Sort ▸ Set Up Economy, Shop and Leaderboard. Idempotent. Creates the economy / shop / leaderboard
    /// settings (existing values kept, only art references refreshed), binds the game HUD's currency bar to the economy,
    /// adds the same coin and lives bar to the Main Menu, wires the Main Menu's existing bottom navigation, builds the
    /// Shop and Leaderboard scenes from copies of the Main Menu's camera, background, canvas and navigation (so they share
    /// its background and look), registers them in Build Settings, and gives every blocker introduction its centred
    /// illustration made from existing art.
    /// </summary>
    public static class EconomySetup
    {
        public const string EconomyPath = "Assets/Resources/" + EconomySettings.ResourceName + ".asset";
        public const string ShopSettingsPath = "Assets/Data/ShopSettings.asset";
        public const string LeaderboardSettingsPath = "Assets/Data/LeaderboardSettings.asset";
        public const string ShopScenePath = "Assets/Scenes/Shop.unity";
        public const string LeaderboardScenePath = "Assets/Scenes/Leaderboard.unity";
        public const string ShopPagePrefabPath = "Assets/Prefabs/UI/ShopPage.prefab";
        public const string LeaderboardPagePrefabPath = "Assets/Prefabs/UI/LeaderboardPage.prefab";

        private const string ShopArt = "Assets/Sprites/ShopAndLeaderBoard/";
        private const string CoinIconPath = "Assets/can para barı/Golden Star Coin Icon.png";
        private const string CreamPanelPath = "Assets/profil/Empty cream panel with satin purple rim.png";
        private const string GlowPath = "Assets/VFX/Textures/VFX_SoftGlow.png";
        private const string CurtainSettingsPath = "Assets/Data/CurtainSettings.asset";
        private const string CurtainFallbackPath = "Assets/Sprites/PERDELER/Kırmızı perde/Untitled_Artwork-1.png";
        private const string BottleSpritesPath = "Assets/Data/BottleSprites.asset";
        private const string ColorCatalogPath = "Assets/Data/ColorCatalog.asset";

        // Featured-object illustrations (Curtain, Color Reader): size of the visible art in the illustration box, the
        // color shown in the reader, the capacity of the bottle drawn under the reader, and the backdrop opacity.
        private const string IntroCurtainColor = "red";
        private const float IntroCurtainHeight = 1f;
        private const string IntroReaderColor = "blue";
        private const int IntroReaderCapacity = 4;
        private const float IntroReaderFill = 1f;
        private const float IntroBackdrop = 0.85f;

        [MenuItem("Tools/Ball Sort/Set Up Economy, Shop and Leaderboard")]
        public static void SetUp()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            CreateAssets();
            AssetDatabase.SaveAssets();

            WireGameScene();
            WireMainMenuAndBuildScreens();
            EnsureBuildSettings();
            BuildMenuPages();
            AssetDatabase.SaveAssets();
            Debug.Log("[Economy] Economy, Shop, Leaderboard and introduction visuals set up.");
        }

        /// <summary>Entry point for <c>-executeMethod BallSort.EditorTools.EconomySetup.SetUpBatch</c>.</summary>
        public static void SetUpBatch() => SetUp();

        // ------------------------------------------------------------ assets

        private static void CreateAssets()
        {
            // Booster art straight from the game HUD buttons. (Scene first: opening a scene can drop handles of edited assets.)
            Sprite undo = null, shuffle = null, extra = null;
            Scene game = EditorSceneManager.OpenScene(GameSessionSetup.GameScenePath, OpenSceneMode.Single);

            EconomySettings economy = GetOrCreate<EconomySettings>(EconomyPath);
            economy.SetArt(LargestSprite(CoinIconPath), AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                           LargestSprite(CreamPanelPath), LargestSprite(ShopArt + "fiyat butonu.PNG"));
            EditorUtility.SetDirty(economy);
            foreach (Button button in game.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
            {
                Sprite sprite = button.image != null ? button.image.sprite : null;
                if (button.name == "UndoButton") undo = sprite;
                else if (button.name == ShuffleBoosterSetup.ButtonName) shuffle = sprite;
                else if (button.name == "ExtraBottleButton") extra = sprite;
            }

            ShopSettings shop = GetOrCreate<ShopSettings>(ShopSettingsPath);
            shop.SetArt(LargestSprite(ShopArt + "Sıcak bej boş liderlik satırı.png"), LargestSprite(ShopArt + "fiyat butonu.PNG"),
                        LargestSprite(ShopArt + "Boş altın indirim rozeti.png"), LargestSprite(ShopArt + "0C810689-7308-4254-8966-AD7A698C7BCE.PNG"),
                        LargestSprite(ShopArt + "Turuncu altın ipli para kesesi.png"), undo, shuffle, extra);
            EditorUtility.SetDirty(shop);

            LeaderboardSettings leaderboard = GetOrCreate<LeaderboardSettings>(LeaderboardSettingsPath);
            Sprite[] avatars = Directory.GetFiles(ShopArt + "Avatarlar", "*.png").OrderBy(p => p).Select(p => LargestSprite(p.Replace('\\', '/')))
                .Where(s => s != null).ToArray();
            Sprite[] frames = new[] { "56DF8B6C-418B-49A1-A0B8-5D05C9F8B21B", "76823E5B-34BE-4A18-99AB-8AA0A9E56DE0", "C349D374-307C-4AB6-BF95-64B9B081E5AC",
                                      "D47585EA-98A5-4674-AF49-DAC6CB0C3276", "D9D7290F-17B9-4244-B9AD-09C4078CE520" }
                .Select(n => LargestSprite(ShopArt + n + ".PNG")).Where(s => s != null).ToArray();
            leaderboard.SetArt(avatars, frames, LargestSprite(ShopArt + "Sıcak bej boş liderlik satırı.png"), LargestSprite(ShopArt + "fiyat butonu.PNG"),
                               LargestSprite(ShopArt + "Boş altın indirim rozeti.png"), LargestSprite(ShopArt + "panel.png"));
            EditorUtility.SetDirty(leaderboard);

            TutorialSettings tutorials = AssetDatabase.LoadAssetAtPath<TutorialSettings>(OnboardingSetup.TutorialPath);
            if (tutorials != null)
            {
                tutorials.SetIntroVisuals(LargestSprite(GlowPath), IntroVisuals());
                ApplyFeaturedIntroVisuals(tutorials);
                EditorUtility.SetDirty(tutorials);
            }
        }

        // Centred introduction illustrations from existing art. Composite mechanisms are read from their prefabs (every
        // visible sprite at its laid-out place), so the picture matches the in-game object.
        private static Dictionary<string, List<TutorialSettings.VisualLayer>> IntroVisuals()
        {
            var visuals = new Dictionary<string, List<TutorialSettings.VisualLayer>>
            {
                ["mystery_ball"] = new List<TutorialSettings.VisualLayer>
                {
                    new TutorialSettings.VisualLayer(LargestSprite("Assets/Sprites/Mystery ball f.png"), new Vector2(0.5f, 0.5f), 0.8f)
                },
            };
            // Curtain and Color Reader: see ApplyFeaturedIntroVisuals (the curtain alone; the assembled reader bottle).
            visuals["locked_cabinet"] = FromPrefab(LockedCabinetBuilder.CabinetPrefabPath)
                ?? new List<TutorialSettings.VisualLayer>
                {
                    new TutorialSettings.VisualLayer(LargestSprite("Assets/Sprites/AnahtarVeKilitliKapi/Kapı parçaları/IMG_5765.PNG"), new Vector2(0.5f, 0.5f), 0.95f),
                    new TutorialSettings.VisualLayer(LargestSprite("Assets/Sprites/AnahtarVeKilitliKapi/Kapı parçaları/IMG_5764.PNG"), new Vector2(0.5f, 0.47f), 0.82f),
                    new TutorialSettings.VisualLayer(LargestSprite("Assets/Sprites/AnahtarVeKilitliKapi/Kilit ve kırık kilitler/IMG_5729.PNG"), new Vector2(0.5f, 0.5f), 0.2f)
                };
            visuals["magazine_bottle"] = FromPrefab("Assets/Prefabs/MagazineBottle.prefab")
                ?? new List<TutorialSettings.VisualLayer> { new TutorialSettings.VisualLayer(LargestSprite("Assets/Sprites/SarjorluTup/IMG_5779.PNG"), new Vector2(0.5f, 0.5f), 0.9f) };
            visuals["pressure_button"] = FromPrefab("Assets/Prefabs/PressureButtonAssembly.prefab")
                ?? new List<TutorialSettings.VisualLayer> { new TutorialSettings.VisualLayer(LargestSprite("Assets/Sprites/DugmeliBlocker/Untitled_Artwork-6.png"), new Vector2(0.5f, 0.2f), 0.2f) };
            return visuals;
        }

        // ------------------------------------------------------------ featured introduction visuals

        /// <summary>
        /// Tools ▸ Ball Sort ▸ Rebuild Introduction Visuals: refreshes only the Curtain and Color Reader introduction
        /// illustrations (and their backdrops) in the TutorialSettings asset. Nothing else is touched.
        /// </summary>
        [MenuItem("Tools/Ball Sort/Rebuild Introduction Visuals (Curtain, Color Reader)")]
        public static void RebuildFeaturedIntroVisuals()
        {
            TutorialSettings tutorials = AssetDatabase.LoadAssetAtPath<TutorialSettings>(OnboardingSetup.TutorialPath);
            if (tutorials == null)
            {
                Debug.LogError($"[Intro] No TutorialSettings at {OnboardingSetup.TutorialPath} (Tools ▸ Ball Sort ▸ Set Up Onboarding).");
                return;
            }
            ApplyFeaturedIntroVisuals(tutorials);
            EditorUtility.SetDirty(tutorials);
            AssetDatabase.SaveAssets();
            Debug.Log("[Intro] Curtain and Color Reader introduction visuals rebuilt.");
        }

        /// <summary>Entry point for <c>-executeMethod BallSort.EditorTools.EconomySetup.RebuildFeaturedIntroVisualsBatch</c>.</summary>
        public static void RebuildFeaturedIntroVisualsBatch() => RebuildFeaturedIntroVisuals();

        private static void ApplyFeaturedIntroVisuals(TutorialSettings tutorials)
        {
            List<TutorialSettings.VisualLayer> curtain = CurtainIntroVisual();
            if (curtain != null) tutorials.SetIntroVisual("curtain", curtain, IntroBackdrop);
            List<TutorialSettings.VisualLayer> reader = ColorReaderIntroVisual();
            if (reader != null) tutorials.SetIntroVisual("color_reader", reader, IntroBackdrop);
        }

        // Only the closed curtain (the first frame of its opening sequence), framed by its visible cloth: the frames are
        // drawn on a large padded canvas, so the visible part is measured and the whole cloth fills the illustration.
        internal static List<TutorialSettings.VisualLayer> CurtainIntroVisual()
        {
            Sprite closed = null;
            var curtains = AssetDatabase.LoadAssetAtPath<CurtainSettings>(CurtainSettingsPath);
            if (curtains != null)
            {
                if (curtains.TryGetFrames(IntroCurtainColor, out Sprite[] frames)) closed = frames[0];
                else closed = curtains.Sequences.Where(q => q != null && q.frames != null && q.frames.Length > 0 && q.frames[0] != null)
                    .Select(q => q.frames[0]).FirstOrDefault();
            }
            if (closed == null) closed = LargestSprite(CurtainFallbackPath);
            if (closed == null) return null;
            return new List<TutorialSettings.VisualLayer>
            {
                new TutorialSettings.VisualLayer(closed, new Vector2(0.5f, 0.5f), IntroCurtainHeight) { visibleRect = SpriteAlpha.VisibleRect(closed) }
            };
        }

        // The complete Color Reader bottle, assembled exactly as in-game on a staging copy: the capacity's bottle
        // artwork fitted like BottleView.FitSprite, the real ColorReader prefab (Sliding Lid + indicator) fitted with
        // the same SlidingLidMount.Fit / ColorReaderIndicator.Fit calls the controller makes, lid closed, a ball in the
        // window. Every visible sprite is then recorded at its place, back to front, and the visible group is centred.
        internal static List<TutorialSettings.VisualLayer> ColorReaderIntroVisual()
        {
            var readerPrefab = AssetDatabase.LoadAssetAtPath<ColorReaderController>(ColorReaderBuilder.PrefabPath);
            var bottles = AssetDatabase.LoadAssetAtPath<BottleSpriteSet>(BottleSpritesPath);
            if (readerPrefab == null || bottles == null || !bottles.TryGet(IntroReaderCapacity, out BottleSpriteSet.Entry entry) ||
                !bottles.BodyHeights.TryGetValue(IntroReaderCapacity, out float bodyRatio))
            {
                Debug.LogWarning($"[Intro] Color Reader illustration not built: needs {ColorReaderBuilder.PrefabPath} and " +
                                 $"{IntroReaderCapacity}-ball artwork in {BottleSpritesPath}.");
                return null;
            }

            var root = new GameObject("ColorReaderIntroStaging") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                const float width = 1f;
                var glass = new GameObject("Glass");
                glass.transform.SetParent(root.transform, false);
                var glassRenderer = glass.AddComponent<SpriteRenderer>();
                glassRenderer.sprite = entry.sprite;
                glassRenderer.sortingOrder = 1; // board glass (balls 0, glass 1, lid group 2, indicator 3+)
                Bounds art = entry.sprite.bounds;
                Rect visible = entry.visibleRect;
                float scale = width / (art.size.x * visible.width);
                float centerX = art.min.x + art.size.x * (visible.x + visible.width * 0.5f);
                float bottom = art.min.y + art.size.y * visible.y;
                glass.transform.localScale = new Vector3(scale, scale, 1f);
                glass.transform.localPosition = new Vector3(-centerX * scale, -bottom * scale, 0f);
                Vector3 mouth = new Vector3(0f, bodyRatio * width, 0f);

                GameObject readerObject = Object.Instantiate(readerPrefab.gameObject, root.transform);
                readerObject.transform.localPosition = Vector3.zero;
                var reader = readerObject.GetComponent<ColorReaderController>();
                SlidingLidAnimator lid = reader.Lid;
                if (lid == null || !lid.TryGetComponent(out SlidingLidMount mount) || reader.Indicator == null)
                {
                    Debug.LogWarning("[Intro] The ColorReader prefab has no SlidingLid / Indicator; illustration not built.");
                    return null;
                }
                mount.Fit(mouth, width);
                CloseLid(lid);
                // Ball first: Fit sizes it into the window (the controller's Bind does the same, Show then Fit).
                var catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>(ColorCatalogPath);
                if (catalog != null && catalog.TryGet(IntroReaderColor, out BallColorDefinition color))
                    reader.Indicator.Show(color.Sprite, color.Tint);
                reader.Indicator.Fit(mouth, width);

                List<SpriteRenderer> renderers = root.GetComponentsInChildren<SpriteRenderer>(false)
                    .Where(r => r.enabled && r.sprite != null && r.color.a > 0.05f && !r.flipX && !r.flipY)
                    .OrderBy(SortingLayerOf).ThenBy(OuterOrder).ThenBy(InnerOrder).ToList();
                return Compose(renderers, IntroReaderFill);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void CloseLid(SlidingLidAnimator lid)
        {
            var serialized = new SerializedObject(lid);
            if (serialized.FindProperty("leftLid").objectReferenceValue is Transform left)
                left.localPosition = serialized.FindProperty("leftClosedPosition").vector3Value;
            if (serialized.FindProperty("rightLid").objectReferenceValue is Transform right)
                right.localPosition = serialized.FindProperty("rightClosedPosition").vector3Value;
        }

        // Board draw order: a SortingGroup is drawn as one unit at its own order, its renderers by their order inside it.
        private static int SortingLayerOf(SpriteRenderer r)
        {
            SortingGroup group = r.GetComponentInParent<SortingGroup>();
            return SortingLayer.GetLayerValueFromID(group != null ? group.sortingLayerID : r.sortingLayerID);
        }

        private static int OuterOrder(SpriteRenderer r)
        {
            SortingGroup group = r.GetComponentInParent<SortingGroup>();
            return group != null ? group.sortingOrder : r.sortingOrder;
        }

        private static int InnerOrder(SpriteRenderer r) => r.GetComponentInParent<SortingGroup>() != null ? r.sortingOrder : int.MinValue;

        // Layers at their world places, normalized so the union of what is visible (padding excluded) is centred in the
        // illustration box and its larger side spans <paramref name="fill"/> of it.
        private static List<TutorialSettings.VisualLayer> Compose(List<SpriteRenderer> renderers, float fill)
        {
            if (renderers.Count == 0) return null;
            Bounds total = VisibleBounds(renderers[0]);
            foreach (SpriteRenderer r in renderers) total.Encapsulate(VisibleBounds(r));
            float span = Mathf.Max(total.size.x, total.size.y) / fill;
            if (span <= 0f) return null;
            return renderers.Select(r => new TutorialSettings.VisualLayer(r.sprite,
                    new Vector2(0.5f + (r.bounds.center.x - total.center.x) / span, 0.5f + (r.bounds.center.y - total.center.y) / span),
                    r.bounds.size.y / span)
                { tint = new Color(r.color.r, r.color.g, r.color.b, r.color.a) }).ToList();
        }

        private static Bounds VisibleBounds(SpriteRenderer r)
        {
            Bounds b = r.bounds;
            Rect v = SpriteAlpha.VisibleRect(r.sprite);
            var min = new Vector3(b.min.x + b.size.x * v.xMin, b.min.y + b.size.y * v.yMin, b.center.z);
            var max = new Vector3(b.min.x + b.size.x * v.xMax, b.min.y + b.size.y * v.yMax, b.center.z);
            var result = new Bounds();
            result.SetMinMax(min, max);
            return result;
        }

        // Every visible sprite of a prefab, at its place, normalized into the square illustration box (back to front).
        private static List<TutorialSettings.VisualLayer> FromPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            GameObject instance = Object.Instantiate(prefab);
            try
            {
                var renderers = instance.GetComponentsInChildren<SpriteRenderer>(false)
                    .Where(r => r.enabled && r.sprite != null && r.color.a > 0.05f && r.bounds.size.y > 0f)
                    .OrderBy(r => SortingLayer.GetLayerValueFromID(r.sortingLayerID)).ThenBy(r => r.sortingOrder).ToList();
                if (renderers.Count == 0) return null;
                Bounds total = renderers[0].bounds;
                foreach (SpriteRenderer r in renderers) total.Encapsulate(r.bounds);
                float span = Mathf.Max(total.size.x, total.size.y);
                if (span <= 0f) return null;
                Vector3 origin = total.center - new Vector3(span, span, 0f) * 0.5f;
                return renderers.Select(r => new TutorialSettings.VisualLayer(r.sprite,
                        new Vector2((r.bounds.center.x - origin.x) / span, (r.bounds.center.y - origin.y) / span), r.bounds.size.y / span * 0.95f)
                    { tint = r.color }).ToList();
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        // ------------------------------------------------------------ scenes

        private static void WireGameScene()
        {
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.GameScenePath, OpenSceneMode.Single);
            CurrencyBarView bar = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CurrencyBarView>(true)).FirstOrDefault();
            if (bar != null && bar.GetComponent<EconomyBarPresenter>() == null) bar.gameObject.AddComponent<EconomyBarPresenter>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void WireMainMenuAndBuildScreens()
        {
            Scene game = EditorSceneManager.OpenScene(GameSessionSetup.GameScenePath, OpenSceneMode.Single);
            CurrencyBarView gameBar = game.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CurrencyBarView>(true)).FirstOrDefault();
            Scene menu = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(menu);
            GameObject[] roots = menu.GetRootGameObjects();
            MainMenuController controller = roots.SelectMany(r => r.GetComponentsInChildren<MainMenuController>(true)).FirstOrDefault();
            if (controller == null)
            {
                Debug.LogError("[Economy] MainMenu has no MainMenuController.");
                return;
            }
            Canvas menuCanvas = controller.GetComponentInParent<Canvas>(true).rootCanvas;

            // Coin and lives bar: the game HUD's own bar (same art and proportions), top-left as in-game.
            if (menuCanvas.GetComponentInChildren<CurrencyBarView>(true) == null && gameBar != null)
                CopyInto(gameBar.gameObject, menuCanvas.transform, "CurrencyBar");
            CurrencyBarView menuBar = menuCanvas.GetComponentInChildren<CurrencyBarView>(true);
            if (menuBar != null)
            {
                // The game HUD keeps its bar hidden (as authored); the menu's copy is shown.
                menuBar.gameObject.SetActive(true);
                if (menuBar.GetComponent<EconomyBarPresenter>() == null) menuBar.gameObject.AddComponent<EconomyBarPresenter>();
            }

            Transform nav = menuCanvas.transform.Find("BottomNavigator");
            if (nav != null) EnsureNavigation(nav.gameObject, MenuNavigation.Section.Home);
            EditorSceneManager.MarkSceneDirty(menu);
            EditorSceneManager.SaveScene(menu);

            BuildScreenScene(menu, menuCanvas, menuBar, ShopScenePath, MenuNavigation.Section.Shop, withCurrencyBar: false, screen =>
            {
                var shop = screen.AddComponent<ShopScreen>();
                SetObject(shop, "settings", AssetDatabase.LoadAssetAtPath<ShopSettings>(ShopSettingsPath));
            });
            BuildScreenScene(menu, menuCanvas, menuBar, LeaderboardScenePath, MenuNavigation.Section.Leaderboard, withCurrencyBar: false, screen =>
            {
                var leaderboard = screen.AddComponent<LeaderboardScreen>();
                SetObject(leaderboard, "settings", AssetDatabase.LoadAssetAtPath<LeaderboardSettings>(LeaderboardSettingsPath));
            });
            EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Single);
        }

        // A full-screen scene sharing the Main Menu's camera, background, canvas settings and bottom navigation.
        private static void BuildScreenScene(Scene menu, Canvas menuCanvas, CurrencyBarView menuBar, string path, MenuNavigation.Section section,
                                             bool withCurrencyBar, System.Action<GameObject> addScreen)
        {
            if (File.Exists(path)) return; // kept as built (its UI is the source of the Main Menu's tab pages)
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            foreach (GameObject root in menu.GetRootGameObjects())
            {
                if (root.GetComponent<Camera>() != null || root.GetComponent<BackgroundScaler>() != null ||
                    root.GetComponent<UnityEngine.EventSystems.EventSystem>() != null)
                    CopyInto(root, null, root.name);
            }

            // Canvas: same render mode and scaler as the Main Menu's, holding the screen content and the navigation.
            var canvasGo = new GameObject(menuCanvas.name, typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(canvasGo, scene);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = menuCanvas.renderMode;
            canvas.sortingOrder = menuCanvas.sortingOrder;
            canvas.worldCamera = null;
            CanvasScaler menuScaler = menuCanvas.GetComponent<CanvasScaler>();
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            if (menuScaler != null) EditorUtility.CopySerialized(menuScaler, scaler);
            canvasGo.AddComponent<GraphicRaycaster>();

            var screen = new GameObject(Path.GetFileNameWithoutExtension(path) + "Screen", typeof(RectTransform));
            screen.transform.SetParent(canvasGo.transform, false);
            var screenRect = (RectTransform)screen.transform;
            screenRect.anchorMin = Vector2.zero;
            screenRect.anchorMax = Vector2.one;
            screenRect.offsetMin = screenRect.offsetMax = Vector2.zero;
            addScreen(screen);

            if (withCurrencyBar && menuBar != null) CopyInto(menuBar.gameObject, canvasGo.transform, "CurrencyBar").SetActive(true);
            Transform nav = menuCanvas.transform.Find("BottomNavigator");
            if (nav != null)
            {
                GameObject copy = CopyInto(nav.gameObject, canvasGo.transform, "BottomNavigator");
                // The bar's large rect must not swallow taps meant for the screen above it (its buttons still work).
                if (copy.TryGetComponent(out Image bar)) bar.raycastTarget = false;
                EnsureNavigation(copy, section);
            }

            EditorSceneManager.SaveScene(scene, path);
            EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(menu);
        }

        // ------------------------------------------------------------ Main Menu tab pages

        // Home / Shop / Leaderboard become tab pages of the Main Menu scene. The Shop and Leaderboard pages are prefabs made
        // from those scenes' existing UI objects (unchanged); Home is the Main Menu's own content, moved under a page root
        // without changing its layout. The shared background and bottom navigation stay outside the pages. Idempotent.
        private static void BuildMenuPages()
        {
            // The coins / lives bar is the Main Menu's shared top bar (ProfileUiSetup), not part of a page.
            GameObject shopPage = SavePagePrefab(ShopScenePath, ShopPagePrefabPath, "ShopPage", "ShopScreen");
            GameObject leaderboardPage = SavePagePrefab(LeaderboardScenePath, LeaderboardPagePrefabPath, "LeaderboardPage", "LeaderboardScreen");

            Scene menu = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Single);
            MainMenuController controller = menu.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MainMenuController>(true)).FirstOrDefault();
            if (controller == null) return;
            Transform canvas = controller.GetComponentInParent<Canvas>(true).rootCanvas.transform;
            Transform nav = canvas.Find("BottomNavigator");

            RectTransform home = canvas.Find("HomePage") as RectTransform;
            if (home == null)
            {
                home = NewPage("HomePage", canvas);
                var content = new List<Transform>();
                foreach (Transform child in canvas)
                    if (child != home && child != nav && child.name != "ShopPage" && child.name != "LeaderboardPage") content.Add(child);
                foreach (Transform child in content) child.SetParent(home, false); // full-screen parent: same layout
            }
            RectTransform shop = canvas.Find("ShopPage") as RectTransform;
            if (shop == null) shop = InstantiatePage(shopPage, canvas);
            RectTransform leaderboard = canvas.Find("LeaderboardPage") as RectTransform;
            if (leaderboard == null) leaderboard = InstantiatePage(leaderboardPage, canvas);
            home.SetSiblingIndex(0);
            if (shop != null) shop.SetSiblingIndex(1);
            if (leaderboard != null) leaderboard.SetSiblingIndex(2);
            if (nav != null)
            {
                nav.SetAsLastSibling();
                // The bar art's large rect sits over the pages: it must not swallow their taps (its buttons still work).
                if (nav.TryGetComponent(out Image bar)) bar.raycastTarget = false;
            }

            if (!canvas.TryGetComponent(out MenuPages pages)) pages = canvas.gameObject.AddComponent<MenuPages>();
            pages.SetPages(new List<MenuPages.Page>
            {
                new MenuPages.Page { section = MenuNavigation.Section.Home, root = home },
                new MenuPages.Page { section = MenuNavigation.Section.Shop, root = shop },
                new MenuPages.Page { section = MenuNavigation.Section.Leaderboard, root = leaderboard }
            });
            EditorUtility.SetDirty(pages);
            if (nav != null && nav.TryGetComponent(out MenuNavigation navigation))
            {
                navigation.SetSection(MenuNavigation.Section.Home);
                navigation.SetPages(pages);
                EditorUtility.SetDirty(navigation);
            }
            EditorSceneManager.MarkSceneDirty(menu);
            EditorSceneManager.SaveScene(menu);
        }

        // A page prefab holding copies of a screen scene's existing UI objects.
        private static GameObject SavePagePrefab(string scenePath, string prefabPath, string pageName, params string[] parts)
        {
            if (!File.Exists(scenePath)) return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Canvas canvas = scene.GetRootGameObjects().Select(r => r.GetComponent<Canvas>()).FirstOrDefault(c => c != null);
            if (canvas == null) return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            RectTransform page = NewPage(pageName, null);
            foreach (string part in parts)
            {
                Transform source = canvas.transform.Find(part);
                if (source == null)
                {
                    Debug.LogWarning($"[Economy] {scenePath} has no '{part}'.");
                    continue;
                }
                CopyInto(source.gameObject, page, part);
            }
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(page.gameObject, prefabPath);
            Object.DestroyImmediate(page.gameObject);
            return prefab;
        }

        private static RectTransform NewPage(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)go.transform;
            if (parent != null) rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform InstantiatePage(GameObject prefab, Transform canvas)
        {
            if (prefab == null) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas);
            instance.name = prefab.name;
            return (RectTransform)instance.transform;
        }

        private static void EnsureNavigation(GameObject nav, MenuNavigation.Section section)
        {
            MenuNavigation navigation = nav.GetComponent<MenuNavigation>();
            if (navigation == null) navigation = nav.AddComponent<MenuNavigation>();
            navigation.SetSection(section);
            EditorUtility.SetDirty(navigation);
        }

        private static GameObject CopyInto(GameObject source, Transform parent, string name)
        {
            GameObject copy = Object.Instantiate(source);
            copy.name = name;
            if (parent != null) copy.transform.SetParent(parent, false);
            if (copy.transform is RectTransform rect && source.transform is RectTransform sourceRect)
            {
                rect.anchorMin = sourceRect.anchorMin;
                rect.anchorMax = sourceRect.anchorMax;
                rect.pivot = sourceRect.pivot;
                rect.anchoredPosition = sourceRect.anchoredPosition;
                rect.sizeDelta = sourceRect.sizeDelta;
            }
            return copy;
        }

        private static void EnsureBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            foreach (string path in new[] { ShopScenePath, LeaderboardScenePath })
                if (!scenes.Any(s => s.path == path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------ helpers

        private static void SetObject(Object target, string property, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite LargestSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderByDescending(s => s.rect.width * s.rect.height).FirstOrDefault();
            if (sprite == null) Debug.LogWarning($"[Economy] No sprite at {path}.");
            return sprite;
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(folder) && !AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(Path.GetDirectoryName(folder), Path.GetFileName(folder));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
