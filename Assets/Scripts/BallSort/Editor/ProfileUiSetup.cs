using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Tools ▸ Ball Sort ▸ Set Up Profile, Out of Moves and Font. Idempotent; safe to run again.
    ///
    /// - Font: Lilita One becomes the game font (with Titan One, then the system font, as fallbacks for glyphs it lacks,
    ///   e.g. Turkish ğ ş İ and ₺) on every legacy Text and TextMesh of the scenes and prefabs, on every settings asset
    ///   and component that holds a font, and for code-built text (Resources/UiFont). Faux bold is turned off (Lilita
    ///   One has a single, already heavy weight); sizes, colours, outlines and alignment are kept.
    /// - Profile art catalog (Resources/ProfileArt): the avatars and frames the player can choose, with stable ids.
    /// - Out of Moves: the No Moves panel prefab gets its art (its content is built in code) and sits above the HUD.
    /// - Main Menu: one shared top bar (avatar, coins, lives, settings) outside the pages, the Profile and Edit Profile
    ///   popups, and the Settings panel moved out of the Home page so it works on every page.
    /// </summary>
    public static class ProfileUiSetup
    {
        public const string LilitaPath = "Assets/Fonts/Fredoka,Lilita_One,Titan_One-2/Lilita_One/LilitaOne-Regular.ttf";
        public const string TitanPath = "Assets/Fonts/Fredoka,Lilita_One,Titan_One-2/Titan_One/TitanOne-Regular.ttf";
        public const string UiFontPath = "Assets/Resources/UiFont.asset";
        public const string ProfileArtPath = "Assets/Resources/ProfileArt.asset";
        public const string TopBarName = "TopBar";
        public const string ProfilePanelName = "ProfilePanel";
        public const string EditProfilePanelName = "EditProfilePanel";

        private const string ProfileFolder = "Assets/profil";
        private const string ShopFolder = "Assets/Sprites/ShopAndLeaderBoard";
        private const string AvatarFolder = "Assets/Sprites/ShopAndLeaderBoard/Avatarlar";
        private const string NoMovesFolder = "Assets/no avaliable moves";
        private const string BarFolder = "Assets/can para barı";

        private static int missing;

        [MenuItem("Tools/Ball Sort/Set Up Profile, Out of Moves and Font")]
        public static void SetUp()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            missing = 0;
            Font lilita = SetUpFont();
            ProfileArtCatalog catalog = SetUpCatalog();
            int texts = 0;
            bool game = SetUpGameScene(lilita, ref texts); // opens the game scene: the booster icon is read from its HUD
            bool prefab = SetUpOutOfMovesPrefab(lilita);
            texts += ApplyFontToPrefabs(lilita);
            bool menu = SetUpMainMenu(lilita, catalog, ref texts);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Profile & Font] font: {(lilita != null ? lilita.name : "MISSING")}, texts updated: {texts}, " +
                      $"catalog: {catalog.Avatars.Count} avatars / {catalog.Frames.Count} frames, out of moves: {Ok(prefab)}, " +
                      $"game scene: {Ok(game)}, main menu: {Ok(menu)}, missing sprites: {missing}.");
        }

        /// <summary>Batch mode entry point.</summary>
        public static void SetUpBatch() => SetUp();

        private static string Ok(bool value) => value ? "ok" : "FAILED";

        internal static UiArt ArtOf(string folder, string fileName) => Art(folder, fileName);
        internal static Sprite SpriteOf(string folder, string fileName) => Sprite(folder, fileName);
        internal static T FindIn<T>(Scene scene) where T : Component => Find<T>(scene);
        internal static void Dim(PopupPanel popup) => SetDim(popup);

        /// <summary>The game font for editor builders (the built-in font if Lilita One is missing).</summary>
        public static Font UiFont()
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>(LilitaPath);
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ------------------------------------------------------------ font

        private static Font SetUpFont()
        {
            // Fallbacks for glyphs Lilita One lacks: Titan One (in the project), then the device's system font.
            AssetImporter importer = AssetImporter.GetAtPath(LilitaPath);
            Font titan = AssetDatabase.LoadAssetAtPath<Font>(TitanPath);
            if (importer != null && titan != null)
            {
                var serialized = new SerializedObject(importer);
                SerializedProperty names = serialized.FindProperty("m_FontNames") ?? serialized.FindProperty("fontNames");
                SerializedProperty fallbacks = serialized.FindProperty("m_FallbackFontReferences") ?? serialized.FindProperty("fallbackFontReferences");
                bool changed = false;
                if (names != null && names.arraySize != 2)
                {
                    names.arraySize = 2;
                    names.GetArrayElementAtIndex(0).stringValue = "Lilita One";
                    names.GetArrayElementAtIndex(1).stringValue = "Titan One";
                    changed = true;
                }
                if (fallbacks != null && (fallbacks.arraySize != 1 || fallbacks.GetArrayElementAtIndex(0).objectReferenceValue != titan))
                {
                    fallbacks.arraySize = 1;
                    fallbacks.GetArrayElementAtIndex(0).objectReferenceValue = titan;
                    changed = true;
                }
                if (changed)
                {
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    importer.SaveAndReimport();
                }
            }
            Font lilita = AssetDatabase.LoadAssetAtPath<Font>(LilitaPath);
            if (lilita == null)
            {
                Debug.LogError("[Profile & Font] " + LilitaPath + " is missing.");
                return null;
            }

            UiFontSettings settings = GetOrCreate<UiFontSettings>(UiFontPath);
            settings.SetMain(lilita);
            EditorUtility.SetDirty(settings);

            // Every settings asset that holds a font (Economy, Shop, Leaderboard, Tutorial, ...).
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Data", "Assets/Resources" }))
            {
                Object asset = AssetDatabase.LoadAssetAtPath<Object>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset is ScriptableObject so && AssignFontFields(so, lilita)) EditorUtility.SetDirty(so);
            }
            return lilita;
        }

        // Serialized Font fields that are empty or the old built-in font.
        private static bool AssignFontFields(Object target, Font font)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.GetIterator();
            bool changed = false;
            while (property.NextVisible(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference || !IsFontReference(property)) continue;
                if (property.name == "m_Font") continue; // Text components are handled with their style
                var current = property.objectReferenceValue as Font;
                if (current == font || (current != null && !GameFonts.IsBuiltin(current))) continue;
                property.objectReferenceValue = font;
                changed = true;
            }
            if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        private static bool IsFontReference(SerializedProperty property) => property.type == "PPtr<Font>" || property.type == "PPtr<$Font>";

        /// <summary>Lilita One on every Text / TextMesh / font field under <paramref name="root"/>. Returns how many changed.</summary>
        public static int ApplyFont(GameObject root, Font font)
        {
            if (font == null) return 0;
            int changed = 0;
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                bool dirty = false;
                if (text.font != font && (text.font == null || GameFonts.IsBuiltin(text.font)))
                {
                    text.font = font;
                    dirty = true;
                }
                if (text.font == font && (text.fontStyle == FontStyle.Bold || text.fontStyle == FontStyle.BoldAndItalic))
                {
                    text.fontStyle = text.fontStyle == FontStyle.Bold ? FontStyle.Normal : FontStyle.Italic;
                    dirty = true;
                }
                if (!dirty) continue;
                EditorUtility.SetDirty(text);
                changed++;
            }
            foreach (TextMesh mesh in root.GetComponentsInChildren<TextMesh>(true))
            {
                if (mesh.font == font) continue;
                mesh.font = font;
                if (mesh.fontStyle == FontStyle.Bold) mesh.fontStyle = FontStyle.Normal;
                if (mesh.TryGetComponent(out MeshRenderer renderer)) renderer.sharedMaterial = font.material;
                EditorUtility.SetDirty(mesh);
                changed++;
            }
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour is Text) continue;
                if (AssignFontFields(behaviour, font)) changed++;
            }
            return changed;
        }

        private static int ApplyFontToPrefabs(Font font)
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs", "Assets/Resources" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int count = ApplyFont(root, font);
                    if (count == 0) continue;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changed += count;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            return changed;
        }

        // ------------------------------------------------------------ profile art

        private static ProfileArtCatalog SetUpCatalog()
        {
            var avatars = new List<ProfileArtCatalog.Item>
            {
                Item("avatar_purple_monster", Sprite(AvatarFolder, "Untitled_Artwork")),
                Item("avatar_yellow_monster", Sprite(AvatarFolder, "Untitled_Artwork 1")),
                Item("avatar_red_monster", Sprite(AvatarFolder, "Untitled_Artwork 2")),
            };
            var frames = new List<ProfileArtCatalog.Item>
            {
                Item("frame_purple", Sprite(ProfileFolder, "F4893B66-62CC-409E-99BF-7AE27F9CF3F3")),
                Item("frame_orange", Sprite(ShopFolder, "56DF8B6C-418B-49A1-A0B8-5D05C9F8B21B")),
                Item("frame_yellow", Sprite(ShopFolder, "C349D374-307C-4AB6-BF95-64B9B081E5AC")),
                Item("frame_green", Sprite(ShopFolder, "D47585EA-98A5-4674-AF49-DAC6CB0C3276")),
                Item("frame_blue", Sprite(ShopFolder, "76823E5B-34BE-4A18-99AB-8AA0A9E56DE0")),
                Item("frame_red", Sprite(ShopFolder, "D9D7290F-17B9-4244-B9AD-09C4078CE520")),
            };
            ProfileArtCatalog catalog = GetOrCreate<ProfileArtCatalog>(ProfileArtPath);
            // Entries already in the asset (art added by hand) are kept; the ones above are (re)assigned by id.
            catalog.SetUp(Merge(catalog.Avatars, avatars), Merge(catalog.Frames, frames), "avatar_purple_monster", "frame_purple",
                          Sprite(ProfileFolder, "Blank lilac statistic card backplate-5"), 0.13f);
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static ProfileArtCatalog.Item Item(string id, Sprite sprite) => new ProfileArtCatalog.Item { id = id, sprite = sprite };

        private static List<ProfileArtCatalog.Item> Merge(IReadOnlyList<ProfileArtCatalog.Item> existing, List<ProfileArtCatalog.Item> defaults)
        {
            var result = new List<ProfileArtCatalog.Item>(defaults.Where(d => d.sprite != null));
            foreach (ProfileArtCatalog.Item item in existing)
                if (item != null && !string.IsNullOrEmpty(item.id) && result.All(r => r.id != item.id)) result.Add(item);
            return result;
        }

        // ------------------------------------------------------------ Out of Moves

        /// <summary>The No Moves panel prefab becomes the Out of Moves popup (its content is built in code from this art).</summary>
        public static bool SetUpOutOfMovesPrefab(Font font)
        {
            string path = GameSessionSetup.NoMovesPrefabPath;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) return false;
            try
            {
                if (!root.TryGetComponent(out NoMovesView view))
                {
                    Debug.LogError($"[Profile & Font] {path} has no NoMovesView.");
                    return false;
                }
                for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                if (root.TryGetComponent(out CanvasGroup group))
                {
                    group.alpha = 1f;
                    group.interactable = true;
                    group.blocksRaycasts = true;
                }
                EconomySettings economy = Resources.Load<EconomySettings>(EconomySettings.ResourceName);
                Sprite booster = HudBoosterIcon();
                view.SetArt(Art(ProfileFolder, "Empty cream panel with satin purple rim"),
                            Art(ProfileFolder, "Blank purple level pill badge-9"),
                            Art(ProfileFolder, "Satin Purple Close Button-8"),
                            booster != null ? new UiArt(booster, SpriteAlpha.VisibleRect(booster)) : default,
                            Art(ShopFolder, "fiyat butonu"),
                            Art(NoMovesFolder, "Parlak altın sarısı yuvarlak oyun düğmesi"),
                            economy != null && economy.CoinIcon != null ? new UiArt(economy.CoinIcon, SpriteAlpha.VisibleRect(economy.CoinIcon))
                                                                         : Art("Assets/Sprites/LastPanels", "Golden Star Coin Icon"),
                            Art(NoMovesFolder, "D0B566F2-990F-465E-BC5C-EF7A16805EAB"),
                            font);
                SetDim(view);
                EditorUtility.SetDirty(view);
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                return success;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // The Extra Bottle booster's own icon: the art of the game scene's HUD button (the HUD prefab's is a placeholder).
        private const string BoosterIconPath = "Assets/Sprites/9e18b147-17a4-4b8e-882b-731eda7b8d62.png";

        private static Sprite HudBoosterIcon()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                GameHudView hud = Find<GameHudView>(scene);
                Transform button = hud != null ? hud.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ExtraBottleButton") : null;
                if (button != null && button.TryGetComponent(out Image image) && image.sprite != null) return image.sprite;
            }
            Sprite sprite = MenuPolishSetup.MainSprite(BoosterIconPath);
            if (sprite == null)
            {
                Debug.LogError("[Profile & Font] No Extra Bottle booster icon found (" + BoosterIconPath + ").");
                missing++;
            }
            return sprite;
        }

        private static bool SetUpGameScene(Font font, ref int texts)
        {
            if (!File.Exists(GameSessionSetup.GameScenePath)) return false;
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.GameScenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects()) texts += ApplyFont(root, font);

            // The Out of Moves popup is modal: above the HUD (it also moves itself to the top when it opens).
            NoMovesView noMoves = Find<NoMovesView>(scene);
            GameHudView hud = Find<GameHudView>(scene);
            bool ok = noMoves != null && hud != null && noMoves.transform.parent == hud.transform.parent;
            if (ok)
            {
                // Directly above the HUD (moving it out first shifts the HUD's index when it was below).
                int hudIndex = hud.transform.GetSiblingIndex();
                noMoves.transform.SetSiblingIndex(noMoves.transform.GetSiblingIndex() < hudIndex ? hudIndex : hudIndex + 1);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return ok;
        }

        // ------------------------------------------------------------ Main Menu

        private static bool SetUpMainMenu(Font font, ProfileArtCatalog catalog, ref int texts)
        {
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Single);
            MenuPages pages = Find<MenuPages>(scene);
            if (pages == null)
            {
                Debug.LogError("[Profile & Font] MainMenu has no MenuPages.");
                return false;
            }
            var canvas = (RectTransform)pages.transform;
            RectTransform home = pages.RootOf(MenuNavigation.Section.Home);
            RectTransform shop = pages.RootOf(MenuNavigation.Section.Shop);

            // Popups first: the bar's profile button opens them.
            EditProfilePanel edit = Popup<EditProfilePanel>(canvas, EditProfilePanelName);
            edit.SetArt(Art(ProfileFolder, "Empty cream panel with satin purple rim"),
                        Art(ProfileFolder, "Polished yellow header plaque-3"),
                        Art(ProfileFolder, "Satin Purple Close Button-8"),
                        Art(ProfileFolder, "Blank pale lilac score pill-7"),
                        Art(ProfileFolder, "Yeşil dairesel kalem düzenleme simgesi"),
                        Art(ProfileFolder, "Polished purple divider stroke-1"),
                        Art(ShopFolder, "fiyat butonu"),
                        Sprite(ShopFolder, "C349D374-307C-4AB6-BF95-64B9B081E5AC"), // yellow tile: selected avatar
                        Sprite(ProfileFolder, "F4893B66-62CC-409E-99BF-7AE27F9CF3F3"), // purple tile: the others
                        Sprite(ProfileFolder, "Blank lilac statistic card backplate-5"),
                        font);
            SetDim(edit);
            EditorUtility.SetDirty(edit);
            ProfilePanel profile = Popup<ProfilePanel>(canvas, ProfilePanelName);
            profile.SetArt(Art(ProfileFolder, "Empty cream panel with satin purple rim"),
                           Art(ProfileFolder, "Polished yellow header plaque-3"),
                           Art(ProfileFolder, "Satin Purple Close Button-8"),
                           Art(ProfileFolder, "Blank pale lilac score pill-7"),
                           Art(ProfileFolder, "Yeşil dairesel kalem düzenleme simgesi"),
                           Art(ProfileFolder, "Polished purple divider stroke-1"),
                           Art(ProfileFolder, "Blank purple level pill badge-9"),
                           edit, font);
            SetDim(profile);
            EditorUtility.SetDirty(profile);

            MenuTopBar bar = BuildTopBar(canvas, home, shop, profile, font);
            if (bar == null) return false;

            // Settings panel: out of the Home page, so the shared Settings button works on every page.
            SettingsPanelView settingsPanel = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SettingsPanelView>(true)).FirstOrDefault();
            if (settingsPanel != null && settingsPanel.transform.parent != canvas) settingsPanel.transform.SetParent(canvas, false);

            // Order (bottom to top): pages, top bar, navigation, settings, profile, edit profile.
            MenuNavigation navigation = canvas.GetComponentInChildren<MenuNavigation>(true);
            var above = new List<RectTransform> { (RectTransform)bar.transform };
            if (navigation != null) above.Add((RectTransform)navigation.transform);
            if (settingsPanel != null) above.Add((RectTransform)settingsPanel.transform);
            above.Add((RectTransform)profile.transform);
            above.Add((RectTransform)edit.transform);
            foreach (RectTransform shared in above) shared.SetAsLastSibling();
            pages.SetKeepAbovePages(above);
            EditorUtility.SetDirty(pages);

            foreach (GameObject root in scene.GetRootGameObjects()) texts += ApplyFont(root, font);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            RemoveShopPrefabBar();
            return true;
        }

        private static T Popup<T>(RectTransform canvas, string name) where T : Component
        {
            Transform existing = canvas.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            if (!go.TryGetComponent(out T component)) component = go.AddComponent<T>();
            return component;
        }

        // Layout from the reference (1080-wide design): avatar | coins | lives | settings, one row under the top edge.
        // Every element is anchored at its share of the width, so the row spreads with wider screens at a fixed size.
        private static MenuTopBar BuildTopBar(RectTransform canvas, RectTransform home, RectTransform shop, ProfilePanel profile, Font font)
        {
            Transform existing = canvas.Find(TopBarName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(TopBarName, typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var bar = (RectTransform)go.transform;
            bar.SetParent(canvas, false);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.anchoredPosition = new Vector2(0f, -52f);
            bar.sizeDelta = new Vector2(0f, 190f);
            bar.localScale = Vector3.one;

            // Every element sits in one row that MenuTopBar fits to the screen width (scaled down when narrower than 1080).
            RectTransform row = Child(bar, "Row");
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 0.5f);
            row.anchoredPosition = Vector2.zero;
            row.sizeDelta = new Vector2(1080f, bar.sizeDelta.y);
            row.localScale = Vector3.one;

            // Profile: avatar in its frame.
            RectTransform profileRect = Child(bar, "ProfileButton");
            if (profileRect.parent != row) profileRect.SetParent(row, false);
            Anchor(profileRect, 0.112f, new Vector2(176f, 176f));
            Image hit = Ensure<Image>(profileRect.gameObject);
            hit.sprite = null;
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
            Button profileButton = Ensure<Button>(profileRect.gameObject);
            profileButton.targetGraphic = hit;
            profileButton.transition = Selectable.Transition.None;
            RectTransform avatarRect = Child(profileRect, "Avatar");
            avatarRect.anchorMin = Vector2.zero;
            avatarRect.anchorMax = Vector2.one;
            avatarRect.offsetMin = avatarRect.offsetMax = Vector2.zero;
            ProfileAvatarView avatar = Ensure<ProfileAvatarView>(avatarRect.gameObject);
            avatar.SetFollowSavedProfile(true);

            // Coins and lives: the existing bar (its CurrencyBarView + EconomyBarPresenter), rebuilt in the reference style.
            CurrencyBarView currency = bar.GetComponentInChildren<CurrencyBarView>(true);
            if (currency == null && home != null) currency = home.GetComponentInChildren<CurrencyBarView>(true);
            if (currency == null)
            {
                Debug.LogError("[Profile & Font] The Main Menu has no CurrencyBar to move into the top bar.");
                return null;
            }
            BuildCurrency(currency, row, font);

            // The Shop page's own copy of the bar is replaced by the shared one.
            if (shop != null)
                foreach (CurrencyBarView copy in shop.GetComponentsInChildren<CurrencyBarView>(true))
                    if (copy != currency) Object.DestroyImmediate(copy.gameObject);

            // Settings: the existing button (still opens the settings panel), moved into the bar.
            Button settings = bar.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "SettingsButton");
            if (settings == null && home != null) settings = home.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "SettingsButton");
            if (settings != null)
            {
                var settingsRect = (RectTransform)settings.transform;
                settingsRect.SetParent(row, false);
                Anchor(settingsRect, 0.905f, new Vector2(140f, 140f));
                if (settings.TryGetComponent(out Image gear)) gear.preserveAspect = true;
            }
            else Debug.LogWarning("[Profile & Font] The Main Menu has no SettingsButton.");

            MenuTopBar topBar = Ensure<MenuTopBar>(go);
            topBar.SetUp(profileButton, avatar, profile, currency, settings, row);
            EditorUtility.SetDirty(topBar);
            return topBar;
        }

        // Coin and heart icons overlapping the left end of lilac pills, the count in the pill; the life countdown under
        // the heart's pill. The CurrencyBarView / EconomyBarPresenter components and their behaviour are unchanged.
        private static void BuildCurrency(CurrencyBarView currency, RectTransform bar, Font font)
        {
            var rect = (RectTransform)currency.transform;
            rect.SetParent(bar, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            currency.gameObject.SetActive(true);
            for (int i = rect.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rect.GetChild(i).gameObject);

            UiArt pill = Art(ProfileFolder, "Blank pale lilac score pill-7");
            EconomySettings economy = Resources.Load<EconomySettings>(EconomySettings.ResourceName);
            Sprite coin = economy != null && economy.CoinIcon != null ? economy.CoinIcon
                : FirstSprite("Golden Star Coin Icon", "Assets/Sprites/LastPanels", BarFolder);
            Sprite heart = FirstSprite("Softly lit dimensional red heart", "Assets/Sprites/LastPanels", BarFolder);
            var ink = new Color32(92, 26, 130, 255);

            Text coins = Counter(rect, "Coins", 0.385f, pill, coin, font, ink);
            // Lives: the count sits on the heart; the pill shows the time to the next life ("Full" at the maximum).
            Text timer = Counter(rect, "Lives", 0.695f, pill, heart, font, ink);
            timer.name = "LivesTimer";
            Transform heartIcon = timer.transform.parent.parent.Find("Icon");
            Text lives = UiKit.Text("Count", heartIcon, font, "5", 58, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            UiKit.Stretch(lives.rectTransform, 0f, 8f, 0f, 0f); // optically centred on the heart's body
            lives.resizeTextForBestFit = true;
            lives.resizeTextMinSize = 30;
            lives.resizeTextMaxSize = 58;
            lives.verticalOverflow = VerticalWrapMode.Truncate;
            UiKit.Outline(lives, new Color32(120, 8, 24, 255), 3.5f);

            var view = new SerializedObject(currency);
            view.FindProperty("coinsLabel").objectReferenceValue = coins;
            view.FindProperty("livesLabel").objectReferenceValue = lives;
            view.ApplyModifiedPropertiesWithoutUndo();
            if (!currency.TryGetComponent(out EconomyBarPresenter presenter)) presenter = currency.gameObject.AddComponent<EconomyBarPresenter>();
            var serializedPresenter = new SerializedObject(presenter);
            serializedPresenter.FindProperty("livesTimer").objectReferenceValue = timer;
            serializedPresenter.FindProperty("showMaxLives").boolValue = false; // just the number on the heart
            serializedPresenter.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Text Counter(RectTransform parent, string name, float anchorX, UiArt pillArt, Sprite icon, Font font, Color ink)
        {
            RectTransform group = UiKit.Rect(name, parent);
            Anchor(group, anchorX, new Vector2(300f, 120f));

            RectTransform pillRect = UiKit.Place(UiKit.Rect("Pill", group), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                                 new Vector2(40f, 0f), new Vector2(230f, 84f));
            if (pillArt.IsSet) MenuScreenKit.CardBackground(pillRect, pillArt.sprite, pillArt.visible, "Art");

            Image iconImage = UiKit.Image("Icon", group, icon);
            UiKit.Place(iconImage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-92f, 0f), new Vector2(120f, 120f));

            Text count = UiKit.Text("Count", pillRect, font, "0", 50, ink, TextAnchor.MiddleCenter, FontStyle.Normal);
            count.resizeTextForBestFit = true;
            count.resizeTextMinSize = 26;
            count.resizeTextMaxSize = 50;
            count.horizontalOverflow = HorizontalWrapMode.Wrap;
            count.verticalOverflow = VerticalWrapMode.Truncate;
            UiKit.Stretch(count.rectTransform, 62f, 6f, 18f, 6f); // right of the overlapping icon
            return count;
        }

        // The Shop page prefab (source of the Shop tab) no longer carries its own bar either.
        private static void RemoveShopPrefabBar()
        {
            string path = EconomySetup.ShopPagePrefabPath;
            if (!File.Exists(path)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                CurrencyBarView[] bars = root.GetComponentsInChildren<CurrencyBarView>(true);
                if (bars.Length == 0) return;
                foreach (CurrencyBarView bar in bars) Object.DestroyImmediate(bar.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ------------------------------------------------------------ helpers

        // Popups dim the screen like the references (UI blends in linear colour space: 0.8 reads as ~45% brightness).
        private static void SetDim(PopupPanel popup)
        {
            var serialized = new SerializedObject(popup);
            serialized.FindProperty("dimAlpha").floatValue = 0.8f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform Child(RectTransform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing == null && parent.Find("Row") is Transform rowChild) existing = rowChild.Find(name); // already in the row
            if (existing != null) return (RectTransform)existing;
            RectTransform rect = UiKit.Rect(name, parent);
            rect.gameObject.layer = parent.gameObject.layer;
            return rect;
        }

        private static void Anchor(RectTransform rect, float anchorX, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(anchorX, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }

        private static T Ensure<T>(GameObject go) where T : Component =>
            go.TryGetComponent(out T component) ? component : go.AddComponent<T>();

        private static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static UiArt Art(string folder, string fileName)
        {
            Sprite sprite = Sprite(folder, fileName);
            return sprite != null ? new UiArt(sprite, SpriteAlpha.VisibleRect(sprite)) : default;
        }

        // The first folder that has the sprite (art gets reorganised between folders); reports only if none has it.
        private static Sprite FirstSprite(string fileName, params string[] folders)
        {
            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                int before = missing;
                Sprite sprite = Sprite(folder, fileName, report: false);
                missing = before;
                if (sprite != null) return sprite;
            }
            return Sprite(folders[folders.Length - 1], fileName);
        }

        // The texture's main sprite in a folder by file name (compared in NFC: Turkish names may be stored decomposed).
        private static Sprite Sprite(string folder, string fileName, bool report = true)
        {
            string wanted = fileName.Normalize(NormalizationForm.FormC);
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetDirectoryName(path)?.Replace('\\', '/').Normalize(NormalizationForm.FormC) != folder.Normalize(NormalizationForm.FormC)) continue;
                if (Path.GetFileNameWithoutExtension(path).Normalize(NormalizationForm.FormC) != wanted) continue;
                Sprite sprite = MenuPolishSetup.MainSprite(path);
                if (sprite != null) return sprite;
            }
            if (!report) return null;
            Debug.LogError($"[Profile & Font] Sprite '{fileName}' not found in {folder}.");
            missing++;
            return null;
        }
    }
}
