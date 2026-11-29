using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Builds the art-based UI panels from the supplied sprites (Tools ▸ Ball Sort ▸ Set Up UI Panels):
    ///   • Can / Para bar  - lives and coins pills (Assets/can para barı) at the top-left of GameHUD.prefab;
    ///   • Settings panel  - SettingsPanel.prefab (Assets/settingsSprites), nested in GameHUD.prefab and opened by a gear
    ///                       button next to Restart; Music / Sound drive the existing AudioManager;
    ///   • Out of Moves    - NoMovesPanel.prefab gets the Out of Moves popup's art (see <see cref="ProfileUiSetup"/>).
    ///
    /// The prefabs are edited in place: GameHUD's existing buttons, the prefab roots and their components are kept, so
    /// the scene's prefab overrides and GameSessionController's references stay valid. Safe to run again (it replaces
    /// only what it built). Run it again after Tools ▸ Ball Sort ▸ Set Up Game Session, which regenerates those prefabs.
    /// Only existing sprites are used; nothing is drawn or generated.
    /// </summary>
    public static class UIPanelsSetup
    {
        public const string SettingsPanelPath = GameSessionSetup.UIFolder + "/SettingsPanel.prefab";

        private const string BarFolder = "Assets/can para barı";
        private const string SettingsFolder = "Assets/settingsSprites";
        private const string AIDesignsFolder = "Assets/Sprites/AIDesigns";

        private const string CurrencyBarName = "CurrencyBar";
        private const string SettingsButtonName = "SettingsButton";
        private const string SettingsPanelName = "SettingsPanel";

        // Palette sampled from the reference images.
        private static readonly Color Cream = new Color32(252, 238, 219, 255);
        private static readonly Color LabelPurple = new Color32(50, 6, 81, 255);
        private static readonly Color SupportPurple = new Color32(58, 19, 92, 255);
        private static readonly Color LinkInk = new Color32(43, 20, 52, 255);
        private static readonly Color Divider = new Color32(222, 205, 186, 255);
        private static readonly Color PlaqueTint = new Color(0.62f, 0.3f, 0.92f);
        private static readonly Color TitleCream = new Color32(255, 246, 228, 255);
        private static readonly Color TitleOutline = new Color32(74, 16, 102, 255);
        private static readonly Color CountBrown = new Color32(99, 52, 22, 255);

        private static Font font;
        private static Sprite roundedSprite;
        private static int missingSprites;

        [MenuItem("Tools/Ball Sort/Set Up UI Panels")]
        public static void SetUp()
        {
            font = ProfileUiSetup.UiFont();
            roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            missingSprites = 0;

            var art = new Art();
            if (missingSprites > 0)
            {
                Debug.LogError($"[UI Panels] {missingSprites} sprite(s) missing (see above); nothing was changed.");
                return;
            }

            GameObject settingsPrefab = BuildSettingsPanelPrefab(art);
            if (settingsPrefab == null) return;
            if (!AddToHud(art, settingsPrefab)) return;
            // The No Moves panel is the Out of Moves popup now (built in code from its art).
            if (!ProfileUiSetup.SetUpOutOfMovesPrefab(font)) return;

            AssetDatabase.SaveAssets();
            Debug.Log($"[UI Panels] Built {SettingsPanelPath}, added the lives / coins bar and the Settings button to " +
                      $"{GameSessionSetup.HudPrefabPath} and rebuilt {GameSessionSetup.NoMovesPrefabPath}.");
        }

        // ---------------------------------------------------------------- sprites

        private sealed class Art
        {
            public readonly Sprite Coin = Find(BarFolder, "Golden Star Coin Icon");
            public readonly Sprite Heart = Find(BarFolder, "Softly lit dimensional red heart");
            public readonly Sprite BarPill = Find(BarFolder, "Sıcak bej boş liderlik satırı");


            public readonly Sprite MusicOn = Find(SettingsFolder, "Mor müzik düğmesi-5");
            public readonly Sprite MusicOff = Find(SettingsFolder, "Fildişi notalı gri düğme-4");
            public readonly Sprite SoundOn = Find(SettingsFolder, "Mor hoparlör düğmesi-2");
            public readonly Sprite SoundOff = Find(SettingsFolder, "Gri ses düğmesi-1");
            public readonly Sprite VibrationOff = Find(SettingsFolder, "Gri titreşimli telefon düğmesi-4");
            public readonly Sprite NotificationsOff = Find(SettingsFolder, "Gri bildirim zili düğmesi-2");
            public readonly Sprite Headset = Find(SettingsFolder, "Fildişi müşteri destek kulaklığı simgesi-6");
            public readonly Sprite LavenderPill = Find(SettingsFolder, "Lavanta tonlarında boş destek butonu-5");

            // Already imported (sliced) project sprites.
            public readonly Sprite Frame = FindNamed(AIDesignsFolder + "/F4893B66-62CC-409E-99BF-7AE27F9CF3F3.PNG", "F4893B66-62CC-409E-99BF-7AE27F9CF3F3_0");
            public readonly Sprite Close = FindNamed(AIDesignsFolder + "/21D697D4-DCE7-40E3-99ED-77B18DAA284E.PNG", "21D697D4-DCE7-40E3-99ED-77B18DAA284E_0");
            public readonly Sprite Gear = FindNamed(AIDesignsFolder + "/31BD7397-12B3-45C3-ADF1-403D27C80461.PNG", "31BD7397-12B3-45C3-ADF1-403D27C80461_0");
        }

        // The texture's sprite in a folder by file name (compared in NFC: Turkish names may be stored decomposed).
        private static Sprite Find(string folder, string fileName)
        {
            string wanted = fileName.Normalize(NormalizationForm.FormC);
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path).Normalize(NormalizationForm.FormC) != wanted) continue;
                Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
                if (sprite != null) return sprite;
            }
            Debug.LogError($"[UI Panels] Sprite '{fileName}' not found in {folder} (is the texture imported as a Sprite?).");
            missingSprites++;
            return null;
        }

        private static Sprite FindNamed(string path, string spriteName)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(s => s.name == spriteName);
            if (sprite != null) return sprite;
            Debug.LogError($"[UI Panels] Sprite '{spriteName}' not found at {path}.");
            missingSprites++;
            return null;
        }

        // ---------------------------------------------------------------- settings panel

        // Window measured from settingsSprites/Mor kremli dairesel ayarlar paneli.png (frame 565 x 612 at half scale,
        // drawn here 860 wide: x 1.522). Positions are relative to the window center.
        private static GameObject BuildSettingsPanelPrefab(Art art)
        {
            GameObject root = CreateRect(SettingsPanelName, null);
            Stretch(root);
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            var view = root.AddComponent<SettingsPanelView>();

            GameObject dimObject = CreateRect("Dim", root.transform);
            Stretch(dimObject);
            var dim = dimObject.AddComponent<Image>();
            dim.color = new Color(0.03f, 0.01f, 0.06f, 0.6f);

            GameObject window = CreateRect("Window", root.transform);
            var windowRect = (RectTransform)window.transform;
            Place(windowRect, new Vector2(0f, -25f), new Vector2(860f, 932f));

            // Cream face under the frame (its edges hide under the ring).
            Image fill = AddImage(CreateRect("Fill", window.transform), roundedSprite, Cream, Image.Type.Sliced, 0.25f);
            Inset(fill.rectTransform, 30f);
            fill.raycastTarget = true; // taps on the window don't reach the dim

            // Purple rim: the frame slice keeps some transparent padding (93 / 65 / 88 / 94 px at its left / right /
            // bottom / top), so its rect extends past the window by that padding at the drawn scale.
            const float frameScale = 2.2f; // ring 109 px -> ~50 units
            Image frame = AddImage(CreateRect("Frame", window.transform), art.Frame, Color.white, Image.Type.Sliced, frameScale);
            Stretch(frame.gameObject);
            frame.rectTransform.offsetMin = new Vector2(-93f, -88f) / frameScale;
            frame.rectTransform.offsetMax = new Vector2(65f, 94f) / frameScale;
            frame.raycastTarget = false;

            // Title plaque (the lavender pill tinted purple) with the title.
            Image plaque = AddImage(CreateRect("TitlePlaque", window.transform), art.LavenderPill, PlaqueTint, Image.Type.Sliced, 619f / 145f);
            Place(plaque.rectTransform, new Vector2(0f, 444f), new Vector2(487f, 145f));
            plaque.raycastTarget = false;
            Text title = CreateText("Title", plaque.transform, "Settings", 84, TitleCream);
            Stretch(title.gameObject);
            AddOutline(title.gameObject, TitleOutline, new Vector2(4f, -4f));
            AddShadow(title.gameObject, new Color(0.2f, 0.02f, 0.3f, 0.6f), new Vector2(0f, -5f));

            // Close (red X), over the frame's top-right corner.
            Button close = CreateImageButton("CloseButton", window.transform, art.Close, new Vector2(337f, 384f), new Vector2(100f, 100f));

            // Music / Sound: purple when on, grey when off (the existing AudioToggleButton, sprite swap mode).
            Button music = CreateImageButton("MusicButton", window.transform, art.MusicOn, new Vector2(-169f, 247f), new Vector2(198f, 198f));
            ConfigureAudioToggle(music, AudioToggleButton.Channel.Music, art.MusicOn, art.MusicOff);
            CreateLabel("MusicLabel", window.transform, "Music", new Vector2(-169f, 120f));

            Button sound = CreateImageButton("SoundButton", window.transform, art.SoundOn, new Vector2(169f, 247f), new Vector2(198f, 198f));
            ConfigureAudioToggle(sound, AudioToggleButton.Channel.Sound, art.SoundOn, art.SoundOff);
            CreateLabel("SoundLabel", window.transform, "Sound", new Vector2(169f, 120f));

            // No vibration / notification system exists: shown in the reference's off (grey) state, not interactive.
            Image vibration = AddImage(CreateRect("VibrationIcon", window.transform), art.VibrationOff, Color.white, Image.Type.Simple, 1f);
            Place(vibration.rectTransform, new Vector2(-169f, -20f), new Vector2(198f, 198f));
            vibration.preserveAspect = true;
            vibration.raycastTarget = false;
            CreateLabel("VibrationLabel", window.transform, "Vibration", new Vector2(-169f, -142f));

            Image notifications = AddImage(CreateRect("NotificationsIcon", window.transform), art.NotificationsOff, Color.white, Image.Type.Simple, 1f);
            Place(notifications.rectTransform, new Vector2(169f, -20f), new Vector2(198f, 198f));
            notifications.preserveAspect = true;
            notifications.raycastTarget = false;
            CreateLabel("NotificationsLabel", window.transform, "Notifications", new Vector2(169f, -142f));

            Image divider = AddImage(CreateRect("Divider", window.transform), roundedSprite, Divider, Image.Type.Sliced, 3.4f);
            Place(divider.rectTransform, new Vector2(0f, -207f), new Vector2(723f, 7f));
            divider.raycastTarget = false;

            // Support: lavender pill with the headset and the label.
            Button support = CreateImageButton("SupportButton", window.transform, art.LavenderPill, new Vector2(0f, -286f), new Vector2(475f, 108f));
            var supportImage = (Image)support.targetGraphic;
            supportImage.type = Image.Type.Sliced;
            supportImage.preserveAspect = false;
            supportImage.pixelsPerUnitMultiplier = 619f / 108f;
            Image headset = AddImage(CreateRect("Headset", support.transform), art.Headset, Color.white, Image.Type.Simple, 1f);
            Place(headset.rectTransform, new Vector2(-132f, 0f), new Vector2(92f, 92f));
            headset.preserveAspect = true;
            headset.raycastTarget = false;
            Text supportLabel = CreateText("Label", support.transform, "Support", 60, SupportPurple);
            Place(supportLabel.rectTransform, new Vector2(46f, 0f), new Vector2(300f, 100f));

            Button terms = CreateLink("TermsButton", window.transform, "Terms of Service", new Vector2(-164f, -379f));
            Button privacy = CreateLink("PrivacyButton", window.transform, "Privacy Policy", new Vector2(180f, -379f));

            SetReference(view, "closeButton", close);
            SetReference(view, "dim", dim);
            SetReference(view, "window", windowRect);
            SetReference(view, "supportButton", support);
            SetReference(view, "termsButton", terms);
            SetReference(view, "privacyButton", privacy);

            return SavePrefab(root, SettingsPanelPath);
        }

        private static void ConfigureAudioToggle(Button button, AudioToggleButton.Channel channel, Sprite on, Sprite off)
        {
            var toggle = button.gameObject.AddComponent<AudioToggleButton>();
            var so = new SerializedObject(toggle);
            so.FindProperty("channel").enumValueIndex = (int)channel;
            so.FindProperty("label").objectReferenceValue = null;
            so.FindProperty("caption").stringValue = channel.ToString();
            so.FindProperty("tintBackground").boolValue = false;
            so.FindProperty("onSprite").objectReferenceValue = on;
            so.FindProperty("offSprite").objectReferenceValue = off;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateLabel(string name, Transform parent, string content, Vector2 position)
        {
            Text text = CreateText(name, parent, content, 54, LabelPurple);
            Place(text.rectTransform, position, new Vector2(400f, 70f));
        }

        // Underlined text link; the text itself is the button's graphic.
        private static Button CreateLink(string name, Transform parent, string content, Vector2 position)
        {
            Text text = CreateText(name, parent, content, 34, LinkInk);
            Place(text.rectTransform, position, new Vector2(330f, 56f));
            text.raycastTarget = true;
            var fitter = text.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image underline = AddImage(CreateRect("Underline", text.transform), roundedSprite, LinkInk, Image.Type.Sliced, 6f);
            var rect = underline.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(0f, 4f);
            rect.anchoredPosition = new Vector2(0f, 6f);
            underline.raycastTarget = false;

            var button = text.gameObject.AddComponent<Button>();
            button.targetGraphic = text;
            SetPressTint(button);
            return button;
        }

        // ---------------------------------------------------------------- HUD: bar + settings button + panel

        private static bool AddToHud(Art art, GameObject settingsPrefab)
        {
            string path = GameSessionSetup.HudPrefabPath;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null)
            {
                Debug.LogError($"[UI Panels] Could not open {path}.");
                return false;
            }

            try
            {
                foreach (string child in new[] { CurrencyBarName, SettingsButtonName, SettingsPanelName })
                {
                    Transform old = root.transform.Find(child);
                    if (old != null) Object.DestroyImmediate(old.gameObject);
                }

                BuildCurrencyBar(art, root.transform);

                // Gear left of Restart (280 wide, 48 from the right edge), centered on Restart's row.
                Button gear = CreateImageButton(SettingsButtonName, root.transform, art.Gear, Vector2.zero, new Vector2(116f, 105f));
                var gearRect = (RectTransform)gear.transform;
                gearRect.anchorMin = gearRect.anchorMax = new Vector2(1f, 1f);
                gearRect.pivot = new Vector2(1f, 0.5f);
                gearRect.anchoredPosition = new Vector2(-(48f + 280f + 20f), -124f);

                // Last child: drawn over the rest of the HUD.
                var panel = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, root.transform);
                panel.name = SettingsPanelName;
                Stretch(panel);
                SetReference(panel.GetComponent<SettingsPanelView>(), "openButton", gear);

                PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (!success) Debug.LogError($"[UI Panels] Could not save {path}.");
                return success;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Two beige pills at the top-left in the HUD band (BoardLayoutSettings keeps the top 10% for the HUD), each with
        // its icon over the pill's left end, as the coin pill in no avaliable moves/Ekran görüntüsü.
        private static void BuildCurrencyBar(Art art, Transform hud)
        {
            GameObject bar = CreateRect(CurrencyBarName, hud);
            var barRect = (RectTransform)bar.transform;
            barRect.anchorMin = barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 0.5f);
            barRect.sizeDelta = new Vector2(436f, 92f);
            barRect.anchoredPosition = new Vector2(32f, -124f);
            var view = bar.AddComponent<CurrencyBarView>();

            Text lives = BuildBarItem("Lives", bar.transform, art.Heart, art.BarPill, 0f, 190f, "5");
            Text coins = BuildBarItem("Coins", bar.transform, art.Coin, art.BarPill, 206f, 230f, "510");
            SetReference(view, "livesLabel", lives);
            SetReference(view, "coinsLabel", coins);
        }

        private static Text BuildBarItem(string name, Transform parent, Sprite icon, Sprite pill, float x, float width, string count)
        {
            const float height = 92f, pillHeight = 70f, iconSize = 92f;
            GameObject item = CreateRect(name, parent);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, 0f);

            // Pill from under the icon's center to the item's right end; scaled uniformly from the sprite's height.
            Image back = AddImage(CreateRect("Pill", item.transform), pill, Color.white, Image.Type.Sliced, 361f / pillHeight);
            var backRect = back.rectTransform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(0f, 0.5f);
            backRect.pivot = new Vector2(0f, 0.5f);
            backRect.sizeDelta = new Vector2(width - iconSize * 0.5f, pillHeight);
            backRect.anchoredPosition = new Vector2(iconSize * 0.5f, 0f);
            back.raycastTarget = false;

            Image iconImage = AddImage(CreateRect("Icon", item.transform), icon, Color.white, Image.Type.Simple, 1f);
            var iconRect = iconImage.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(iconSize, iconSize);
            iconRect.anchoredPosition = Vector2.zero;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            Text label = CreateText("Count", item.transform, count, 44, CountBrown);
            var labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.offsetMin = new Vector2(iconSize - 4f, 0f);
            labelRect.offsetMax = new Vector2(-14f, -2f);
            return label;
        }

        // ---------------------------------------------------------------- UI helpers

        private static GameObject CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(GameObject go)
        {
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Inset(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static Image AddImage(GameObject go, Sprite sprite, Color color, Image.Type type, float pixelsPerUnitMultiplier)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = type;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            image.color = color;
            return image;
        }

        private static Button CreateImageButton(string name, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            Image image = AddImage(CreateRect(name, parent), sprite, Color.white, Image.Type.Simple, 1f);
            image.preserveAspect = true;
            Place(image.rectTransform, position, size);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            SetPressTint(button);
            return button;
        }

        private static void SetPressTint(Button button)
        {
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.75f);
            button.colors = colors;
        }

        private static Text CreateText(string name, Transform parent, string content, int size, Color color)
        {
            GameObject go = CreateRect(name, parent);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static void AddOutline(GameObject go, Color color, Vector2 distance)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
        }

        private static void AddShadow(GameObject go, Color color, Vector2 distance)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = distance;
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            try
            {
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (success && prefab != null) return prefab;
                Debug.LogError($"[UI Panels] Could not save {path}.");
                return null;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void SetReference(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"[UI Panels] {target.GetType().Name} has no serialized field '{field}'.", target);
                return;
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
