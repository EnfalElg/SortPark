using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Generates the game session presentation and wires it into the gameplay scene:
    /// the settings asset, the HUD / win result / No Available Moves UI prefabs, the confetti prefab,
    /// a minimal MainMenu scene (created only if missing) and the Build Settings scene list.
    ///
    /// Tools ▸ Ball Sort ▸ Set Up Game Session. Rebuilding regenerates the prefabs and the scene instances but keeps
    /// the settings asset's values and an existing MainMenu scene. Text uses the built-in legacy font, so no
    /// TextMeshPro resources are required.
    /// </summary>
    public static class GameSessionSetup
    {
        public const string SettingsPath = "Assets/Data/GameSessionUISettings.asset";
        public const string ExtraBottleSettingsPath = "Assets/Data/ExtraBottleSettings.asset";
        public const string UIFolder = "Assets/Prefabs/UI";
        public const string HudPrefabPath = UIFolder + "/GameHUD.prefab";
        public const string WinPrefabPath = UIFolder + "/WinResultPanel.prefab";
        public const string NoMovesPrefabPath = UIFolder + "/NoMovesPanel.prefab";
        public const string ConfettiPrefabPath = "Assets/Prefabs/VFX/ConfettiCelebration.prefab";
        public const string GameScenePath = "Assets/Scenes/SampleScene.unity";
        public const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        public const string MainMenuSceneName = "MainMenu";

        private const string ConfettiTexturePath = "Assets/VFX/Textures/VFX_Confetti.png";
        private const string ConfettiMaterialPath = "Assets/VFX/Materials/VFX_Confetti.mat";
        private const string CanvasName = "GameUI";
        private const string ConfettiInstanceName = "Confetti";
        private const int ConfettiSortingOrder = 50;
        private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        private static readonly Color Ink = new Color(0.13f, 0.16f, 0.27f);
        private static readonly Color CardColor = new Color(1f, 1f, 1f, 0.97f);
        private static readonly Color AlertColor = new Color(0.91f, 0.33f, 0.37f);
        private static readonly Color CoinColor = new Color(0.98f, 0.74f, 0.2f);
        private static readonly Color AdColor = new Color(0.33f, 0.74f, 0.47f);
        private static readonly Color RestartColor = new Color(0.27f, 0.53f, 0.95f);
        private static readonly Color UndoColor = new Color(0.55f, 0.42f, 0.9f);
        internal static readonly Color ShuffleColor = new Color(0.36f, 0.78f, 0.86f);
        private static readonly Color PlayColor = new Color(0.33f, 0.74f, 0.47f);

        [MenuItem("Tools/Ball Sort/Set Up Game Session")]
        public static void SetUp()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(UIFolder);
            EnsureFolder("Assets/Prefabs/VFX");
            EnsureFolder("Assets/VFX/Textures");
            EnsureFolder("Assets/VFX/Materials");
            EnsureFolder("Assets/Data");

            GameSessionUISettings settings = GetOrCreateSettings();
            GetOrCreateAsset<ExtraBottleSettings>(ExtraBottleSettingsPath);
            GetOrCreateAsset<ShuffleBoosterSettings>(ShuffleBoosterSetup.SettingsPath);
            Font font = ProfileUiSetup.UiFont();
            Sprite rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject hud = SavePrefab(BuildHud(font, rounded), HudPrefabPath);
            GameObject win = SavePrefab(BuildWinPanel(settings, font, rounded), WinPrefabPath);
            GameObject noMoves = SavePrefab(BuildNoMovesPanel(settings, font, rounded), NoMovesPrefabPath);
            GameObject confetti = SavePrefab(BuildConfetti(GetOrCreateConfettiMaterial()), ConfettiPrefabPath);
            if (hud == null || win == null || noMoves == null || confetti == null) return;

            Color background = ReadGameBackground();
            EnsureMainMenuScene(font, rounded, background);
            EnsureBuildSettings();
            WireGameScene();

            AssetDatabase.SaveAssets();
            Debug.Log("[Game Session] Generated UI prefabs, confetti and settings, ensured the MainMenu scene and Build Settings, " +
                      $"and wired {GameScenePath}.");
        }

        // ---------------------------------------------------------------- prefabs

        private static GameObject BuildHud(Font font, Sprite rounded)
        {
            GameObject root = CreateRect("GameHUD", null);
            Stretch(root);
            var view = root.AddComponent<GameHudView>();

            // Undo is free and unlimited for now: no cost, no counter.
            Button undo = CreateButton("UndoButton", root.transform, rounded, UndoColor, font, "Undo", 44);
            var undoRect = (RectTransform)undo.transform;
            undoRect.anchorMin = undoRect.anchorMax = undoRect.pivot = new Vector2(0f, 1f);
            undoRect.sizeDelta = new Vector2(280f, 120f);
            undoRect.anchoredPosition = new Vector2(48f, -64f);

            Button restart = CreateButton("RestartButton", root.transform, rounded, RestartColor, font, "Restart", 44);
            var rect = (RectTransform)restart.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.sizeDelta = new Vector2(280f, 120f);
            rect.anchoredPosition = new Vector2(-48f, -64f);

            // Booster bar in the bottom margin BoardLayoutSettings reserves for it. Free while testing: no price; Shuffle
            // shows its uses left.
            Button extraBottle = CreateButton("ExtraBottleButton", root.transform, rounded, CoinColor, font, "+1 Bottle", 44);
            var extraRect = (RectTransform)extraBottle.transform;
            extraRect.anchorMin = extraRect.anchorMax = extraRect.pivot = new Vector2(0.5f, 0f);
            extraRect.sizeDelta = new Vector2(360f, 96f);
            extraRect.anchoredPosition = new Vector2(-ShuffleBoosterSetup.BarOffset, 14f);

            Button shuffle = CreateButton(ShuffleBoosterSetup.ButtonName, root.transform, rounded, ShuffleColor, font, "Shuffle", 44);
            var shuffleRect = (RectTransform)shuffle.transform;
            shuffleRect.anchorMin = shuffleRect.anchorMax = shuffleRect.pivot = new Vector2(0.5f, 0f);
            shuffleRect.sizeDelta = new Vector2(360f, 96f);
            shuffleRect.anchoredPosition = new Vector2(ShuffleBoosterSetup.BarOffset, 14f);
            SetReference(view, "shuffleButton", shuffle);
            SetReference(view, "shuffleLabel", shuffle.GetComponentInChildren<Text>());

            SetReference(view, "undoButton", undo);
            SetReference(view, "restartButton", restart);
            SetReference(view, "extraBottleButton", extraBottle);
            return root;
        }

        private static GameObject BuildWinPanel(GameSessionUISettings settings, Font font, Sprite rounded)
        {
            GameObject root = CreateRect("WinResultPanel", null);
            Stretch(root);
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            var view = root.AddComponent<WinResultView>();

            // The backdrop is the tap target: everything in front of it ignores raycasts.
            GameObject backdropObject = CreateRect("Backdrop", root.transform);
            Stretch(backdropObject);
            var backdrop = backdropObject.AddComponent<Image>();
            backdrop.color = new Color(0.04f, 0.06f, 0.12f, settings.WinDimAlpha);
            var tapArea = backdropObject.AddComponent<Button>();
            tapArea.transition = Selectable.Transition.None;
            tapArea.navigation = new Navigation { mode = Navigation.Mode.None };

            GameObject panel = CreateRect("Panel", root.transform);
            var panelRect = (RectTransform)panel.transform;
            panelRect.sizeDelta = new Vector2(840f, 520f);
            panelRect.anchoredPosition = new Vector2(0f, 80f);
            Image card = AddImage(panel, rounded, CardColor);
            card.raycastTarget = false;
            AddShadow(panel, new Color(0f, 0f, 0f, 0.35f), new Vector2(0f, -10f));

            Text title = CreateText("Title", panel.transform, font, "Level Complete!", 88, Ink, FontStyle.Bold);
            Place(title, new Vector2(0f, 70f), new Vector2(800f, 140f));
            Text subtitle = CreateText("Subtitle", panel.transform, font, "Every bottle is sorted", 46, new Color(0.38f, 0.42f, 0.52f), FontStyle.Normal);
            Place(subtitle, new Vector2(0f, -60f), new Vector2(800f, 90f));

            Text prompt = CreateText("TapPrompt", root.transform, font, "Tap to continue", 56, Color.white, FontStyle.Bold);
            Place(prompt, new Vector2(0f, -420f), new Vector2(900f, 110f));
            AddShadow(prompt.gameObject, new Color(0f, 0f, 0f, 0.5f), new Vector2(0f, -4f));
            var promptGroup = prompt.gameObject.AddComponent<CanvasGroup>();
            promptGroup.blocksRaycasts = false;
            promptGroup.interactable = false;

            SetReference(view, "settings", settings);
            SetReference(view, "backdrop", backdrop);
            SetReference(view, "panel", panelRect);
            SetReference(view, "tapPrompt", promptGroup);
            SetReference(view, "tapArea", tapArea);
            return root;
        }

        private static GameObject BuildNoMovesPanel(GameSessionUISettings settings, Font font, Sprite rounded)
        {
            GameObject root = CreateRect("NoMovesPanel", null);
            Stretch(root);
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            var view = root.AddComponent<NoMovesView>();

            // Raycast target: blocks gameplay taps while the overlay is up.
            GameObject dimObject = CreateRect("Dim", root.transform);
            Stretch(dimObject);
            var dim = dimObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0f);

            GameObject message = CreateRect("Message", root.transform);
            var messageRect = (RectTransform)message.transform;
            messageRect.anchorMin = messageRect.anchorMax = messageRect.pivot = new Vector2(0.5f, 1f);
            messageRect.sizeDelta = new Vector2(900f, 200f);
            messageRect.anchoredPosition = new Vector2(0f, -240f);
            AddImage(message, rounded, AlertColor).raycastTarget = false;
            AddShadow(message, new Color(0f, 0f, 0f, 0.3f), new Vector2(0f, -8f));
            Text messageText = CreateText("Text", message.transform, font, "No Available Moves", 72, Color.white, FontStyle.Bold);
            Place(messageText, Vector2.zero, new Vector2(860f, 180f));

            GameObject options = CreateRect("Options", root.transform);
            var optionsRect = (RectTransform)options.transform;
            optionsRect.anchorMin = optionsRect.anchorMax = optionsRect.pivot = new Vector2(0.5f, 0f);
            optionsRect.sizeDelta = new Vector2(860f, 600f);
            optionsRect.anchoredPosition = new Vector2(0f, 150f);

            // Extra Bottle works and is free while testing (no coins yet). Rewarded ads don't exist yet: kept disabled.
            Button extraBottle = CreateOptionButton("ExtraBottleButton", options.transform, rounded, CoinColor, font,
                                                    "Extra Bottle", "Free while testing", 0);
            Button watchAd = CreateOptionButton("WatchAdButton", options.transform, rounded, AdColor, font,
                                                "Watch Ad to Continue", "Coming soon", 1);
            watchAd.interactable = false;
            Button restart = CreateOptionButton("RestartButton", options.transform, rounded, RestartColor, font,
                                                "Restart Level", null, 2);

            SetReference(view, "settings", settings);
            SetReference(view, "dim", dim);
            SetReference(view, "message", messageRect);
            SetReference(view, "options", optionsRect);
            SetReference(view, "restartButton", restart);
            SetReference(view, "extraBottleButton", extraBottle);
            SetReference(view, "watchAdButton", watchAd);
            return root;
        }

        // Stacked top to bottom inside the options rect.
        private static Button CreateOptionButton(string name, Transform parent, Sprite sprite, Color color, Font font,
                                                 string label, string caption, int row)
        {
            const float height = 170f, spacing = 45f;
            Button button = CreateButton(name, parent, sprite, color, font, caption == null ? label : null, 54);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(860f, height);
            rect.anchoredPosition = new Vector2(0f, -row * (height + spacing));

            if (caption != null)
            {
                Text main = CreateText("Label", button.transform, font, label, 54, Color.white, FontStyle.Bold);
                Place(main, new Vector2(0f, 22f), new Vector2(820f, 80f));
                Text sub = CreateText("Caption", button.transform, font, caption, 36, new Color(1f, 1f, 1f, 0.9f), FontStyle.Italic);
                Place(sub, new Vector2(0f, -40f), new Vector2(820f, 56f));
            }
            return button;
        }

        private static GameObject BuildConfetti(Material material)
        {
            var root = new GameObject("ConfettiCelebration");
            var celebration = root.AddComponent<ConfettiCelebration>();
            ParticleSystem left = CreateConfettiCannon("LeftCannon", root.transform, material);
            ParticleSystem right = CreateConfettiCannon("RightCannon", root.transform, material);
            SetReference(celebration, "leftCannon", left);
            SetReference(celebration, "rightCannon", right);
            return root;
        }

        // Values are authored for an orthographic size of 5 (ConfettiCelebration scales them to the camera).
        private static ParticleSystem CreateConfettiCannon(string name, Transform parent, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.duration = 0.5f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(13f, 19f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = 250;
            main.startColor = new ParticleSystem.MinMaxGradient(ConfettiColors()) { mode = ParticleSystemGradientMode.RandomColor };
            system.useAutoRandomSeed = true;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, 70),
                new ParticleSystem.Burst(0.14f, 40)
            });

            // Cone along +Y (the cannon's up); ConfettiCelebration tilts the cannon inward.
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            // Air drag: a fast launch, then a slow, fluttering fall.
            ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 1000f;
            drag.drag = 1.6f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;

            ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-9f, 9f);

            // Width oscillation reads as the paper flipping over; two phase-shifted curves vary it per particle.
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            size.x = new ParticleSystem.MinMaxCurve(1f, FlipCurve(0f), FlipCurve(0.5f));
            size.y = new ParticleSystem.MinMaxCurve(1f);
            size.z = new ParticleSystem.MinMaxCurve(1f);

            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.6f;
            noise.scrollSpeed = 0.4f;
            noise.damping = true;

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = ConfettiSortingOrder;
            return system;
        }

        private static AnimationCurve FlipCurve(float phase)
        {
            const int cycles = 4;
            var keys = new List<Keyframe>();
            for (int i = 0; i <= cycles * 2; i++)
            {
                float t = i / (cycles * 2f);
                bool wide = (i + (phase > 0f ? 1 : 0)) % 2 == 0;
                keys.Add(new Keyframe(t, wide ? 1f : 0.2f));
            }
            var curve = new AnimationCurve(keys.ToArray());
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }

        private static Gradient ConfettiColors()
        {
            var gradient = new Gradient { mode = GradientMode.Fixed };
            gradient.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.36f, 0.42f), 0.17f),
                new GradientColorKey(new Color(1f, 0.78f, 0.2f), 0.34f),
                new GradientColorKey(new Color(0.35f, 0.82f, 0.45f), 0.5f),
                new GradientColorKey(new Color(0.3f, 0.65f, 1f), 0.67f),
                new GradientColorKey(new Color(0.72f, 0.45f, 1f), 0.84f),
                new GradientColorKey(new Color(1f, 0.55f, 0.85f), 1f)
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return gradient;
        }

        // ---------------------------------------------------------------- scenes

        private static Color ReadGameBackground()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            Camera camera = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
            return camera != null ? camera.backgroundColor : new Color(0.19f, 0.3f, 0.47f);
        }

        private static void EnsureMainMenuScene(Font font, Sprite rounded, Color background)
        {
            if (File.Exists(MainMenuScenePath)) return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = background;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            Canvas canvas = CreateCanvas("MenuUI");
            CreateEventSystem();

            Text title = CreateText("Title", canvas.transform, font, "Ball Sort", 150, Color.white, FontStyle.Bold);
            Place(title, new Vector2(0f, 320f), new Vector2(1000f, 240f));
            AddShadow(title.gameObject, new Color(0f, 0f, 0f, 0.4f), new Vector2(0f, -8f));

            Button play = CreateButton("PlayButton", canvas.transform, rounded, PlayColor, font, "Play", 80);
            Place((RectTransform)play.transform, new Vector2(0f, -200f), new Vector2(560f, 200f));
            AddShadow(play.gameObject, new Color(0f, 0f, 0f, 0.3f), new Vector2(0f, -8f));

            var menu = canvas.gameObject.AddComponent<MainMenuController>();
            SetReference(menu, "playButton", play);
            var serialized = new SerializedObject(menu);
            serialized.FindProperty("gameScene").stringValue = Path.GetFileNameWithoutExtension(GameScenePath);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            AssetDatabase.ImportAsset(MainMenuScenePath);
        }

        // MainMenu and gameplay at the front; LoadingScene (the launch scene), once it exists, stays first. Existing entries are kept.
        private static void EnsureBuildSettings()
        {
            if (System.IO.File.Exists(OnboardingSetup.LoadingScenePath))
            {
                OnboardingSetup.ApplyBuildSceneOrder();
                return;
            }
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != MainMenuScenePath && s.path != GameScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(GameScenePath, true));
            scenes.Insert(0, new EditorBuildSettingsScene(MainMenuScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void WireGameScene()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

            // Opening scenes unloads unused assets, so earlier in-memory references may be stale: reload by path.
            var settings = AssetDatabase.LoadAssetAtPath<GameSessionUISettings>(SettingsPath);
            var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabPath);
            var winPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WinPrefabPath);
            var noMovesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NoMovesPrefabPath);
            var confettiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ConfettiPrefabPath);
            GameObject[] roots = scene.GetRootGameObjects();

            LevelBootstrapper bootstrapper = roots.SelectMany(go => go.GetComponentsInChildren<LevelBootstrapper>(true)).FirstOrDefault();
            if (bootstrapper == null)
            {
                Debug.LogError($"[Game Session] No LevelBootstrapper in {GameScenePath}; scene not wired.");
                return;
            }
            Camera worldCamera = new SerializedObject(bootstrapper).FindProperty("worldCamera").objectReferenceValue as Camera;

            Canvas canvas = roots.Select(go => go.GetComponent<Canvas>()).FirstOrDefault(c => c != null && c.name == CanvasName);
            if (canvas == null) canvas = CreateCanvas(CanvasName);
            foreach (string child in new[] { hudPrefab.name, noMovesPrefab.name, winPrefab.name })
            {
                Transform old = canvas.transform.Find(child);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            if (!roots.Any(go => go.GetComponentInChildren<EventSystem>(true) != null)) CreateEventSystem();

            // Order = draw order: the No Available Moves overlay, then the HUD (Undo / Restart stay usable above its
            // dim), then the win result covering everything.
            var noMoves = (GameObject)PrefabUtility.InstantiatePrefab(noMovesPrefab, canvas.transform);
            var hud = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab, canvas.transform);
            var win = (GameObject)PrefabUtility.InstantiatePrefab(winPrefab, canvas.transform);

            GameObject oldConfetti = roots.FirstOrDefault(go => go.name == ConfettiInstanceName);
            if (oldConfetti != null) Object.DestroyImmediate(oldConfetti);
            roots = scene.GetRootGameObjects();
            var confetti = (GameObject)PrefabUtility.InstantiatePrefab(confettiPrefab, scene);
            confetti.name = ConfettiInstanceName;

            GameSessionController controller = roots.SelectMany(go => go.GetComponentsInChildren<GameSessionController>(true)).FirstOrDefault();
            if (controller == null) controller = new GameObject("GameSession").AddComponent<GameSessionController>();

            var serialized = new SerializedObject(controller);
            serialized.FindProperty("settings").objectReferenceValue = settings;
            serialized.FindProperty("worldCamera").objectReferenceValue = worldCamera;
            serialized.FindProperty("hud").objectReferenceValue = hud.GetComponent<GameHudView>();
            serialized.FindProperty("winResult").objectReferenceValue = win.GetComponent<WinResultView>();
            serialized.FindProperty("noMoves").objectReferenceValue = noMoves.GetComponent<NoMovesView>();
            serialized.FindProperty("confetti").objectReferenceValue = confetti.GetComponent<ConfettiCelebration>();
            serialized.FindProperty("mainMenuScene").stringValue = MainMenuSceneName;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            SetReference(bootstrapper, "sessionController", controller);
            SetReference(bootstrapper, "extraBottle", AssetDatabase.LoadAssetAtPath<ExtraBottleSettings>(ExtraBottleSettingsPath));
            SetReference(bootstrapper, "shuffleBooster", AssetDatabase.LoadAssetAtPath<ShuffleBoosterSettings>(ShuffleBoosterSetup.SettingsPath));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static Canvas CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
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

        private static void Place(Graphic graphic, Vector2 position, Vector2 size) => Place(graphic.rectTransform, position, size);

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static Image AddImage(GameObject go, Sprite sprite, Color color)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.25f; // larger corner radius at the 1080p reference resolution
            image.color = color;
            return image;
        }

        private static void AddShadow(GameObject go, Color color, Vector2 distance)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = distance;
        }

        private static Text CreateText(string name, Transform parent, Font font, string content, int size, Color color, FontStyle style)
        {
            GameObject go = CreateRect(name, parent);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <param name="label">Centered label, or null to add custom labels afterwards.</param>
        private static Button CreateButton(string name, Transform parent, Sprite sprite, Color color, Font font, string label, int fontSize)
        {
            GameObject go = CreateRect(name, parent);
            Image image = AddImage(go, sprite, color);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.75f);
            button.colors = colors;

            if (label != null)
            {
                Text text = CreateText("Label", go.transform, font, label, fontSize, Color.white, FontStyle.Bold);
                Stretch(text.gameObject);
            }
            return button;
        }

        // ---------------------------------------------------------------- assets

        private static GameSessionUISettings GetOrCreateSettings() => GetOrCreateAsset<GameSessionUISettings>(SettingsPath);

        // Existing assets keep their values.
        private static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material GetOrCreateConfettiMaterial()
        {
            Texture2D texture = WriteConfettiTexture();

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            bool urp = shader != null;
            if (!urp) shader = Shader.Find("Sprites/Default");

            var material = AssetDatabase.LoadAssetAtPath<Material>(ConfettiMaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, ConfettiMaterialPath);
            }
            else
            {
                material.shader = shader;
            }

            if (urp)
            {
                SetFloatIfPresent(material, "_Surface", 1f); // Transparent
                SetFloatIfPresent(material, "_Blend", 0f);   // Alpha
                SetFloatIfPresent(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
                SetFloatIfPresent(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                SetFloatIfPresent(material, "_SrcBlendAlpha", (float)BlendMode.One);
                SetFloatIfPresent(material, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                SetFloatIfPresent(material, "_ZWrite", 0f);
                SetFloatIfPresent(material, "_Cull", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.DisableKeyword("_ALPHAMODULATE_ON");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            }
            else
            {
                material.mainTexture = texture;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetFloatIfPresent(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        // White paper strip (2:1) with slightly soft edges; tinted per particle.
        private static Texture2D WriteConfettiTexture()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                    float ny = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                    float alpha = Mathf.Clamp01((1f - nx) * 8f) * Mathf.Clamp01((0.5f - ny) * 16f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);

            string fullPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ConfettiTexturePath);
            File.WriteAllBytes(fullPath, png);
            AssetDatabase.ImportAsset(ConfettiTexturePath, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(ConfettiTexturePath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Texture2D>(ConfettiTexturePath);
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            try
            {
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (success && prefab != null) return prefab;
                Debug.LogError($"[Game Session] Could not save {path}.");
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
                Debug.LogError($"[Game Session] {target.GetType().Name} has no serialized field '{field}'.", target);
                return;
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
