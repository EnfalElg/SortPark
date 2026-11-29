using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>
    /// The board fits between the gameplay HUDs on every supported screen: the real gameplay scene is rendered at each
    /// device's pixel size (world camera into a RenderTexture of that size, the HUD canvas on that camera at the scale the
    /// CanvasScaler gives that size, the device's safe area), then the board's footprints and rendered blockers are checked
    /// against the HUD rectangles read back in world space (independently of the layout's own pixel → world conversion).
    /// </summary>
    public class BoardGameplayAreaPlayModeTests
    {
        private const float Timeout = 10f;

        public readonly struct Device
        {
            public readonly string Name;
            public readonly int Width, Height, SafeTop, SafeBottom;

            public Device(string name, int width, int height, int safeTop, int safeBottom)
            {
                Name = name;
                Width = width;
                Height = height;
                SafeTop = safeTop;
                SafeBottom = safeBottom;
            }

            public override string ToString() => $"{Name} {Width}x{Height}";
        }

        // Pixel sizes and safe-area insets (status bar / notch / Dynamic Island at the top, home indicator at the bottom).
        public static readonly Device[] Devices =
        {
            new Device("FullHD", 1080, 1920, 0, 0),
            new Device("iPhone12-14", 1170, 2532, 141, 102),
            new Device("Android20x9", 1080, 2400, 96, 0),
            new Device("iPhone12mini", 1080, 2340, 150, 102),
            new Device("iPhone15ProDynamicIsland", 1179, 2556, 177, 102),
            new Device("iPhone15ProMax", 1290, 2796, 177, 102),
            new Device("AndroidTall", 1440, 3200, 110, 0),
            new Device("Android18x9", 720, 1440, 48, 0),
            new Device("iPad10", 1620, 2160, 40, 0),
            new Device("iPadPro12", 2048, 2732, 48, 40),
        };

        private MemoryKeyValueStore store;
        private ProgressionSettings shipped;
        private Device device;
        private RenderTexture target;
        private string captureFolder;

        private LevelBootstrapper Level => Object.FindFirstObjectByType<LevelBootstrapper>();
        private LevelFlow Flow => Object.FindFirstObjectByType<LevelFlow>();

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            BallSort.Economy.ClockOverrideForTests = new ManualEconomyClock();
            DeveloperLevelOverride.Clear();
#if UNITY_EDITOR
            shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<ProgressionSettings>("Assets/Data/ProgressionSettings.asset");
#endif
            captureFolder = System.Environment.GetEnvironmentVariable("BALLSORT_CAPTURE");
            SceneManager.sceneLoaded += Configure;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            SceneManager.sceneLoaded -= Configure;
            float t = 0f;
            while (SceneTransition.IsBusy && t < Timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            BoardLayoutSettings.SafeAreaOverrideForTests = null;
            foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (camera.targetTexture == target) camera.targetTexture = null;
            if (target != null)
            {
                target.Release();
                Object.Destroy(target);
            }
            BallSort.Economy.ClockOverrideForTests = null;
            GameSaveStore.OverrideForTests(null);
            LevelFlow.ProgressionOverrideForTests = null;
        }

        // Before Start: the gameplay scene renders at the device's size (the layout is solved in Start).
        private void Configure(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "SampleScene") return;
            Camera camera = Camera.main;
            if (target == null || target.width != device.Width || target.height != device.Height)
            {
                if (target != null) target.Release();
                target = new RenderTexture(device.Width, device.Height, 24) { name = device.Name };
            }
            camera.targetTexture = target;

            GameplayAreaBounds hud = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameplayAreaBounds>(true)).Single();
            Canvas canvas = hud.GetComponent<Canvas>();
            var scaler = canvas.GetComponent<CanvasScaler>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5f;
            // The CanvasScaler's own "scale with screen size" rule (match width/height in log space), for this size.
            float logWidth = Mathf.Log(device.Width / scaler.referenceResolution.x, 2f);
            float logHeight = Mathf.Log(device.Height / scaler.referenceResolution.y, 2f);
            float scale = Mathf.Pow(2f, Mathf.Lerp(logWidth, logHeight, scaler.matchWidthOrHeight));
            scaler.enabled = false;
            canvas.scaleFactor = scale;
            BoardLayoutSettings.SafeAreaOverrideForTests = new Rect(0f, device.SafeBottom, device.Width, device.Height - device.SafeTop - device.SafeBottom);
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float t = 0f;
            while (!condition() && t < Timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for {what}.");
        }

        private IEnumerator Load(int number)
        {
            new LevelProgress(store).SetCurrentLevel(number);
            SceneManager.LoadScene("SampleScene");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Flow != null && (Flow.IsReady || Flow.LevelMissing) && Level.Session != null, $"level {number}");
            Assert.IsFalse(Flow.LevelMissing, $"Level {number} loads.");
            yield return WaitUntil(() => !Level.Controller.IsBusy, "an idle board");
        }

        // Levels covering every blocker, several rows, mixed capacities, the densest board, and the reported Level 49.
        private List<int> CoverageLevels()
        {
            var parsed = new List<(int number, LevelData data)>();
            foreach (LevelCatalog.Entry entry in shipped.Catalog.Entries)
                if (entry.number > OnboardingRules.LastOnboardingLevel && entry.json != null &&
                    LevelJsonLoader.TryParse(entry.json.text, out LevelData data, out _)) parsed.Add((entry.number, data));

            var picks = new List<int> { 49 };
            foreach (Mechanic mechanic in System.Enum.GetValues(typeof(Mechanic)))
            {
                int first = parsed.Where(p => MechanicDetector.LevelUses(p.data, mechanic)).Select(p => p.number).DefaultIfEmpty(0).First();
                if (first > 0) picks.Add(first);
            }
            int Rows(LevelData d) => d.bottles.Select(b => Mathf.Round(b.position[1] * 20f)).Distinct().Count();
            picks.Add(parsed.OrderByDescending(p => p.data.bottles.Length).First().number);
            picks.Add(parsed.OrderByDescending(p => Rows(p.data)).First().number);
            picks.Add(parsed.OrderByDescending(p => p.data.bottles.Select(b => b.capacity).Distinct().Count()).First().number);
            picks.Add(parsed.OrderBy(p => p.data.bottles.Length).First().number);
            return picks.Distinct().ToList();
        }

        // ------------------------------------------------------------ geometry

        private static readonly Vector3[] Corners = new Vector3[4];

        private static Rect WorldRect(RectTransform element)
        {
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            void Add(RectTransform r)
            {
                r.GetWorldCorners(Corners); // a camera-space canvas: world coordinates on the camera's plane
                foreach (Vector3 c in Corners)
                {
                    xMin = Mathf.Min(xMin, c.x);
                    xMax = Mathf.Max(xMax, c.x);
                    yMin = Mathf.Min(yMin, c.y);
                    yMax = Mathf.Max(yMax, c.y);
                }
            }
            Add(element);
            foreach (Graphic g in element.GetComponentsInChildren<Graphic>(false)) Add(g.rectTransform);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static bool Overlaps(Rect a, Rect b, float tolerance) =>
            a.xMin < b.xMax - tolerance && b.xMin < a.xMax - tolerance && a.yMin < b.yMax - tolerance && b.yMin < a.yMax - tolerance;

        // Every rendered piece of the board (bottles, balls, cabinets, curtains, pressure buttons, readers), by its visible pixels.
        private List<(string name, Rect rect)> BoardRenderers()
        {
            var roots = new List<Transform> { Level.BoardView.transform };
            if (Level.Cabinets != null) roots.Add(Level.Cabinets.transform);
            if (Level.Curtains != null) roots.Add(Level.Curtains.transform);
            if (Level.PressureButtons != null) roots.Add(Level.PressureButtons.transform);
            roots.AddRange(Level.ColorReaders.Select(r => r.transform));
            var result = new List<(string, Rect)>();
            foreach (SpriteRenderer r in roots.Distinct().SelectMany(t => t.GetComponentsInChildren<SpriteRenderer>(false)))
            {
                if (!r.enabled || r.sprite == null || r.color.a < 0.05f) continue;
                result.Add((r.name, VisibleRect(r)));
            }
            return result;
        }

        // The sprite's visible pixels: its tight mesh outline (transparent padding in the texture excluded), in world space.
        private static Rect VisibleRect(SpriteRenderer r)
        {
            if (r.drawMode != SpriteDrawMode.Simple)
            {
                Bounds b = r.bounds;
                return Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
            }
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            foreach (Vector2 v in r.sprite.vertices)
            {
                Vector3 p = r.transform.TransformPoint(new Vector3(r.flipX ? -v.x : v.x, r.flipY ? -v.y : v.y, 0f));
                xMin = Mathf.Min(xMin, p.x);
                xMax = Mathf.Max(xMax, p.x);
                yMin = Mathf.Min(yMin, p.y);
                yMax = Mathf.Max(yMax, p.y);
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private IEnumerator CheckLevel(int number, bool interact)
        {
            yield return Load(number);
            yield return null; // one rendered frame (captures, canvas)
            string where = $"{device} level {number}";
            if (!string.IsNullOrEmpty(captureFolder)) Capture($"{device.Name}_{device.Width}x{device.Height}_level{number:000}.png");
            Camera camera = Level.FitCamera;
            Assert.AreSame(target, camera.targetTexture);
            Assert.AreEqual(device.Width, camera.pixelWidth);

            GameplayAreaBounds hud = GameplayAreaBounds.Active;
            Assert.IsNotNull(hud, "The gameplay HUD bounds are present.");
            LayoutBounds area = Level.Layout.GetGameplayBounds(camera);
            float pixel = camera.orthographicSize * 2f / device.Height; // world units per pixel
            Canvas canvas = hud.GetComponent<Canvas>();
            float gap = hud.Gap * canvas.scaleFactor * pixel;

            // Independent conversion: the HUD rects straight from the camera-space canvas.
            List<Rect> top = hud.TopElements.Select(WorldRect).ToList();
            List<Rect> bottom = hud.BottomElements.Select(WorldRect).ToList();
            float topHud = top.Min(r => r.yMin), bottomHud = bottom.Max(r => r.yMax);
            float cameraBottom = camera.transform.position.y - camera.orthographicSize;
            float safeTop = cameraBottom + (device.Height - device.SafeTop) * pixel;
            float safeBottom = cameraBottom + device.SafeBottom * pixel;
            Assert.AreEqual(Mathf.Min(topHud - gap, safeTop), area.MaxY, 2f * pixel, $"{where}: the area ends below the top HUD.");
            Assert.AreEqual(Mathf.Max(bottomHud + gap, safeBottom), area.MinY, 2f * pixel, $"{where}: the area starts above the boosters.");

            // Footprints (bottles with their lift headroom, cabinets, magazines, buttons, curtains) inside the area.
            ExtraBottleBooster booster = Level.Booster;
            BoardFrame frame = booster.Frame;
            float baseScale = booster.CurrentScale / frame.Zoom;
            IReadOnlyList<LayoutSlot> slots = booster.Slots;
            Dictionary<string, (float x, float y)> anchors = Level.Layout.AnchorsInFrame(camera, slots, baseScale, frame);
            LayoutBounds footprint = LayoutBounds.Of(slots, anchors, booster.CurrentScale);
            Assert.IsTrue(footprint.IsInside(area), $"{where}: the board {Describe(footprint)} fits the area {Describe(area)}.");

            // Rigid: every bottle exactly where the uniformly scaled layout puts it.
            foreach (BottleView view in Level.BoardView.BottleViews)
            {
                (float x, float y) = anchors[view.Bottle.Id];
                Assert.Less(Vector2.Distance(new Vector2(x, y), view.transform.position), 1e-3f, $"{where}: '{view.Bottle.Id}' keeps its place.");
            }

            // Nothing rendered touches the HUD; everything is on screen.
            float halfWidth = camera.orthographicSize * camera.aspect;
            var screen = Rect.MinMaxRect(camera.transform.position.x - halfWidth, cameraBottom, camera.transform.position.x + halfWidth, cameraBottom + camera.orthographicSize * 2f);
            foreach ((string name, Rect rect) in BoardRenderers())
            {
                foreach (Rect hudRect in top.Concat(bottom))
                    Assert.IsFalse(Overlaps(rect, hudRect, pixel), $"{where}: '{name}' {rect} overlaps the HUD {hudRect} (area {Describe(area)}, footprint {Describe(footprint)}, zoom {frame.Zoom:0.###}).");
                Assert.IsTrue(rect.yMin >= safeBottom - pixel && rect.yMax <= safeTop + pixel && rect.xMin >= screen.xMin - pixel && rect.xMax <= screen.xMax + pixel,
                              $"{where}: '{name}' {rect} is fully visible.");
            }

            // As large as possible: the board (with the reserved Extra Bottle) touches the area's width or height, or the max scale.
            IReadOnlyList<LayoutSlot> reserved = ExtraBottleBooster.PlanReservation(slots, Level.Layout, AssetLoad<ExtraBottleSettings>(), camera, baseScale);
            if (reserved != null)
                Assert.IsTrue(Level.Layout.FitsInFrame(camera, reserved, baseScale, frame), $"{where}: room for one Extra Bottle at this scale.");
            if (frame.Zoom > 1f + 1e-4f)
            {
                LayoutBounds content = frame.Apply(Level.Layout.BaseBounds(camera, slots, baseScale));
                if (reserved != null) content = content.Union(frame.Apply(Level.Layout.BaseBounds(camera, reserved, baseScale)));
                bool maxed = Mathf.Abs(content.Width - area.Width) < 1e-2f || Mathf.Abs(content.Height - area.Height) < 1e-2f || booster.CurrentScale >= 1.25f - 1e-3f;
                Assert.IsTrue(maxed, $"{where}: the largest uniform scale (content {Describe(content)}, area {Describe(area)}).");
                Assert.AreEqual(area.CenterX, content.CenterX, 1e-2f, $"{where}: centred horizontally.");
                Assert.AreEqual((area.MinY + area.MaxY) * 0.5f, (content.MinY + content.MaxY) * 0.5f, 1e-2f, $"{where}: centred vertically.");
            }

            if (interact)
            {
                BottleView pick = Level.BoardView.BottleViews.FirstOrDefault(v =>
                {
                    Level.Controller.SimulateTap(v);
                    return Level.Controller.SelectedBottle == v;
                });
                Assert.IsNotNull(pick, $"{where}: a bottle can be selected.");
                yield return WaitUntil(() => !Level.Controller.IsBusy, "the selection");
                Level.Controller.SimulateTap(pick);
                yield return WaitUntil(() => !Level.Controller.IsBusy, "the deselection");
                Assert.IsNull(Level.Controller.SelectedBottle, $"{where}: tapping it again puts it back.");
            }

        }

        private void Capture(string file)
        {
            Directory.CreateDirectory(captureFolder);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(captureFolder, file), texture.EncodeToPNG());
            Object.Destroy(texture);
        }

        private static string Describe(LayoutBounds b) =>
            string.Format(CultureInfo.InvariantCulture, "[{0:0.###},{1:0.###} .. {2:0.###},{3:0.###}]", b.MinX, b.MinY, b.MaxX, b.MaxY);

        private static T AssetLoad<T>() where T : Object
        {
#if UNITY_EDITOR
            string guid = UnityEditor.AssetDatabase.FindAssets("t:" + typeof(T).Name).First();
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
#else
            return null;
#endif
        }

        // ------------------------------------------------------------ tests

        [UnityTest]
        public IEnumerator Board_FitsBetweenTheHuds_OnEveryScreen([ValueSource(nameof(Devices))] Device screen)
        {
            device = screen;
            LogAssert.ignoreFailingMessages = true; // content errors (e.g. missing curtain colour art) are not what this checks
            List<int> levels = CoverageLevels();
            for (int i = 0; i < levels.Count; i++)
                yield return CheckLevel(levels[i], interact: i == 0);
        }

        // A full row with no room: Continue after the loss shrinks the board, which must stay between the HUDs.
        [UnityTest]
        public IEnumerator ContinueAfterLoss_ShrunkBoard_StaysBetweenTheHuds(
            [ValueSource(nameof(ContinueDevices))] Device screen)
        {
            device = screen;
            string Bottle(string id, int capacity, float x, params string[] colors) =>
                "{\"id\":\"" + id + "\",\"capacity\":" + capacity + ",\"position\":[" + x.ToString(CultureInfo.InvariantCulture) + ",0.6],\"balls\":[" +
                string.Join(",", colors.Select(c => "{\"color\":\"" + c + "\"}")) + "]}";
            var bottles = new List<string> { Bottle("a", 2, 0f, "red", "blue"), Bottle("b", 2, 0.1f, "green"), Bottle("c", 1, 0.2f) };
            for (int i = 0; i < 8; i++) bottles.Add(Bottle("f" + i, 2, 0.3f + 0.1f * i, "red", "blue"));
            string json = "{\"schemaVersion\":1,\"id\":\"12\",\"bottles\":[" + string.Join(",", bottles) + "]}";
            var entries = shipped.Catalog.Entries.Where(e => e.number != 12).Select(e => new LevelCatalog.Entry { number = e.number, json = e.json }).ToList();
            entries.Add(new LevelCatalog.Entry { number = 12, json = new TextAsset(json) { name = "dense_12" } });
            LevelFlow.ProgressionOverrideForTests = ProgressionSettings.Create(LevelCatalog.Create(entries));

            yield return Load(12);
            float before = Level.Booster.CurrentScale;
            Level.Controller.SimulateTap(Level.BoardView.GetBottleView("a"));
            yield return WaitUntil(() => !Level.Controller.IsBusy, "the selection");
            Level.Controller.SimulateTap(Level.BoardView.GetBottleView("c"));
            yield return WaitUntil(() => Level.Session.State == GameSessionState.NoAvailableMoves && Level.Session.IsPresentationIdle, "the loss");
            yield return null;
            Assert.IsTrue(Level.SessionController.ContinueAfterLossWithExtraBottle(), "Continue after the loss.");
            yield return WaitUntil(() => !Level.Booster.IsAnimating && !Level.Controller.IsBusy, "the extra bottle");
            Assert.Less(Level.Booster.CurrentScale, before, "The full row needed a smaller board.");
            yield return CheckLevelInPlace($"{device} after Continue");
        }

        public static IEnumerable<Device> ContinueDevices => new[] { Devices[0], Devices[1], Devices[4], Devices[8] };

        // The board as it is now (after a runtime change) against the HUD and the area.
        private IEnumerator CheckLevelInPlace(string where)
        {
            yield return null;
            Camera camera = Level.FitCamera;
            LayoutBounds area = Level.Layout.GetGameplayBounds(camera);
            GameplayAreaBounds hud = GameplayAreaBounds.Active;
            List<Rect> huds = hud.TopElements.Concat(hud.BottomElements).Select(WorldRect).ToList();
            float pixel = camera.orthographicSize * 2f / device.Height;
            float headroom = Level.Layout.BottleHeadroom * Level.BoardView.Metrics.Scale;
            foreach (BottleView view in Level.BoardView.BottleViews)
            {
                Vector3 p = view.transform.position;
                var withHeadroom = new LayoutBounds(p.x - view.Width / 2f, p.y, p.x + view.Width / 2f, p.y + view.MouthHeight + headroom);
                Assert.IsTrue(withHeadroom.IsInside(area), $"{where}: '{view.Bottle.Id}' {Describe(withHeadroom)} inside {Describe(area)}.");
            }
            foreach ((string name, Rect rect) in BoardRenderers())
            foreach (Rect hudRect in huds)
                Assert.IsFalse(Overlaps(rect, hudRect, pixel), $"{where}: '{name}' overlaps the HUD.");
            if (!string.IsNullOrEmpty(captureFolder)) Capture($"{device.Name}_{device.Width}x{device.Height}_continue.png");
        }
    }
}
