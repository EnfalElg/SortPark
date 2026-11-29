// TEMPORARY verification helper (deleted after use): renders the Shop and Leaderboard pages to PNG in batch mode.
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    public static class ZzTempUiCapture
    {
        public static void Run()
        {
            string outDir = System.Environment.GetEnvironmentVariable("CAPTURE_OUT");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (Vector2Int size in new[] { new Vector2Int(1080, 1920), new Vector2Int(1080, 2400) })
            {
                Capture(EconomySetup.ShopPagePrefabPath, typeof(ShopScreen), size, Path.Combine(outDir, $"shop_{size.x}x{size.y}.png"));
                Capture(EconomySetup.LeaderboardPagePrefabPath, typeof(LeaderboardScreen), size, Path.Combine(outDir, $"leaderboard_{size.x}x{size.y}.png"));
                Capture(EconomySetup.ShopPagePrefabPath, typeof(ShopScreen), size, Path.Combine(outDir, $"shopbottom_{size.x}x{size.y}.png"), true);
            }
        }

        private static void Capture(string prefabPath, System.Type screenType, Vector2Int size, string file, bool scrollToEnd = false)
        {
            var rt = new RenderTexture(size.x, size.y, 24);
            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.25f, 0.11f, 0.45f);
            cam.targetTexture = rt;
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            float logW = Mathf.Log(size.x / 1080f, 2f), logH = Mathf.Log(size.y / 1920f, 2f);
            canvas.scaleFactor = Mathf.Pow(2f, Mathf.Lerp(logW, logH, 0.5f));

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject page = Object.Instantiate(prefab, canvasGo.transform);
            var rect = (RectTransform)page.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Component screen = page.GetComponentInChildren(screenType, true);
            screenType.GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, null);
            for (int i = 0; i < 3; i++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (var group in page.GetComponentsInChildren<LayoutGroup>(true))
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)group.transform);
            }
            if (scrollToEnd)
            {
                ScrollRect scroll = page.GetComponentInChildren<ScrollRect>(true);
                RectTransform content = scroll.content, viewport = scroll.viewport;
                content.anchoredPosition = new Vector2(0f, Mathf.Max(0f, content.rect.height - viewport.rect.height));
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Debug.Log($"[Capture] {file}");
            Object.DestroyImmediate(canvasGo);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(tex);
            rt.Release();
        }
    }
}
