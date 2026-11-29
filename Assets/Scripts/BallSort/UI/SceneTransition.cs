using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// The single persistent scene transition: an iris ("eye blink") closes toward the centre, the destination scene
    /// loads while the screen is fully covered, then the iris opens on the new scene once it has started. The loading
    /// artwork belongs to the app launch only (<see cref="LoadFromCovered"/>, <see cref="RevealLaunchScene"/>); ordinary
    /// scene changes never show it. Created on first use and kept across scenes (never placed in a scene, so it can't
    /// be duplicated). While it runs, a full-screen raycast target swallows every tap (UI and gameplay: gameplay ignores
    /// taps over UI), and further transition requests are refused.
    ///
    /// Look and timing come from <see cref="SceneTransitionSettings"/> in Resources; the iris is drawn by the
    /// BallSort/UI/IrisTransition shader.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneTransition : MonoBehaviour
    {
        private const int SortingOrder = 1000;

        private static SceneTransition instance;
        private static event Action PendingReveal;

        private SceneTransitionSettings settings;
        private Canvas canvas;
        private RawImage iris;
        private Material irisMaterial;
        private CanvasGroup loadingGroup;
        private Image loadingArt;
        private bool busy;
        private float radius;
        private float maxRadius = 2f;

        /// <summary>Raised when the screen is fully covered, just before the destination starts loading.</summary>
        public static event Action Covered;

        /// <summary>Raised when the iris has fully opened on the new scene.</summary>
        public static event Action Revealed;

        /// <summary>A transition is closing, loading or opening.</summary>
        public static bool IsBusy => instance != null && instance.busy;

        /// <summary>Current opening radius (screen heights); 0 = fully covered.</summary>
        public static float Radius => instance != null ? instance.radius : float.PositiveInfinity;

        /// <summary>Whether the screen is completely covered right now.</summary>
        public static bool IsFullyCovered => instance != null && instance.busy && instance.radius <= 0f;

        /// <summary>The loading artwork is on screen.</summary>
        public static bool LoadingVisible => instance != null && instance.loadingGroup.gameObject.activeSelf && instance.loadingGroup.alpha > 0f;

        internal static Image LoadingImage => instance != null ? instance.loadingArt : null;
        internal static bool BlocksInput => instance != null && instance.canvas.gameObject.activeSelf && instance.iris.raycastTarget;

        /// <summary>
        /// Iris-close, load <paramref name="scene"/> (asynchronously, iris kept fully closed until it has started),
        /// iris-open. No loading artwork. False (nothing happens) while another transition runs or when the scene isn't in
        /// Build Settings. Without settings it falls back to a plain scene load.
        /// </summary>
        public static bool TryLoad(string scene, Vector2? center = null) => Start(scene, false, center, startCovered: false);

        /// <summary>
        /// App launch into another scene (onboarding level): the launch artwork covers the screen from the first frame,
        /// the scene loads, then the iris opens on it.
        /// </summary>
        public static bool LoadFromCovered(string scene) => Start(scene, true, null, startCovered: true);

        /// <summary>
        /// App launch staying in the current scene (main menu): the launch artwork covers it from the first frame while it
        /// initialises, then the iris opens on it. Nothing is loaded.
        /// </summary>
        public static bool RevealLaunchScene()
        {
            if (IsBusy) return false;
            SceneTransition transition = Ensure();
            if (transition == null) return false;
            transition.StartCoroutine(transition.Run(null, true, transition.settings.Center, startCovered: true));
            return true;
        }

        /// <summary>Runs <paramref name="action"/> once the running transition has revealed its scene (at once if none runs).</summary>
        public static void WhenRevealed(Action action)
        {
            if (action == null) return;
            if (!IsBusy) action();
            else PendingReveal += action;
        }

        private static bool Start(string scene, bool showLoading, Vector2? center, bool startCovered)
        {
            if (IsBusy) return false;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"SceneTransition: scene '{scene}' is not in Build Settings.");
                return false;
            }

            SceneTransition transition = Ensure();
            if (transition == null)
            {
                SceneManager.LoadScene(scene);
                return true;
            }
            transition.StartCoroutine(transition.Run(scene, showLoading, center ?? transition.settings.Center, startCovered));
            return true;
        }

        private static SceneTransition Ensure()
        {
            if (instance != null) return instance;
            var settings = Resources.Load<SceneTransitionSettings>(SceneTransitionSettings.ResourceName);
            if (settings == null || settings.IrisMaterial == null)
            {
                Debug.LogWarning("SceneTransition: Resources/SceneTransitionSettings (with its iris material) is missing; scenes load without a transition. " +
                                 "Run Tools ▸ Ball Sort ▸ Set Up Onboarding and Tutorials.");
                return null;
            }

            var go = new GameObject("SceneTransition", typeof(RectTransform));
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SceneTransition>();
            instance.Build(settings);
            return instance;
        }

        private void Build(SceneTransitionSettings source)
        {
            settings = source;
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            irisMaterial = new Material(settings.IrisMaterial) { name = "IrisTransition (instance)" };
            iris = NewStretched("Iris").gameObject.AddComponent<RawImage>();
            iris.material = irisMaterial;
            iris.color = Color.white;

            RectTransform loadingRoot = NewStretched("Loading");
            loadingGroup = loadingRoot.gameObject.AddComponent<CanvasGroup>();
            loadingGroup.blocksRaycasts = false;
            var background = loadingRoot.gameObject.AddComponent<Image>();
            background.color = settings.LoadingBackground;
            background.raycastTarget = false;
            if (settings.LoadingSprite != null)
            {
                var artRect = new GameObject("Art", typeof(RectTransform)).GetComponent<RectTransform>();
                artRect.SetParent(loadingRoot, false);
                artRect.anchorMin = artRect.anchorMax = artRect.pivot = new Vector2(0.5f, 0.5f);
                loadingArt = artRect.gameObject.AddComponent<Image>();
                loadingArt.sprite = settings.LoadingSprite;
                loadingArt.preserveAspect = true;
                loadingArt.raycastTarget = false;
                // Fills the screen without distortion: covers it, cropping the overflowing side on other aspect ratios.
                var fitter = artRect.gameObject.AddComponent<AspectRatioFitter>();
                Rect r = settings.LoadingSprite.rect;
                fitter.aspectRatio = r.width / r.height;
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            loadingRoot.gameObject.SetActive(false);
            SetRadius(float.PositiveInfinity);
            gameObject.SetActive(true);
            canvas.enabled = false;
        }

        private RectTransform NewStretched(string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private IEnumerator Run(string scene, bool showLoading, Vector2 center, bool startCovered)
        {
            busy = true;
            canvas.enabled = true;
            iris.raycastTarget = true;
            Configure(center);
            float coveredSince = Time.unscaledTime;

            if (startCovered)
            {
                SetRadius(0f);
                if (showLoading) ShowLoading(1f);
            }
            else
            {
                SetRadius(maxRadius);
                Tween close = DOTween.To(() => radius, SetRadius, 0f, settings.CloseDuration).SetEase(settings.CloseEase).SetUpdate(true);
                yield return close.WaitForCompletion();
                SetRadius(0f);
            }

            Covered?.Invoke();
            if (showLoading && !LoadingVisible)
            {
                ShowLoading(0f);
                yield return DOTween.To(() => loadingGroup.alpha, a => loadingGroup.alpha = a, 1f, settings.LoadingFade).SetUpdate(true).WaitForCompletion();
            }

            if (scene != null)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(scene);
                while (load != null && !load.isDone) yield return null;
            }
            // The scene has run Awake / Start and rendered under the cover before anything is revealed.
            yield return null;
            yield return null;
            // Launch artwork: stays at least this long so it reads as a launch screen rather than a flash (no progress shown).
            if (showLoading)
                while (Time.unscaledTime - coveredSince < settings.LaunchMinimumDisplay) yield return null;

            if (loadingGroup.gameObject.activeSelf)
            {
                yield return DOTween.To(() => loadingGroup.alpha, a => loadingGroup.alpha = a, 0f, settings.LoadingFade).SetUpdate(true).WaitForCompletion();
                loadingGroup.gameObject.SetActive(false);
            }

            Configure(center); // the aspect can differ after a resolution change
            float open = maxRadius + settings.Softness;
            yield return DOTween.To(() => radius, SetRadius, open, settings.OpenDuration).SetEase(settings.OpenEase).SetUpdate(true).WaitForCompletion();

            SetRadius(float.PositiveInfinity);
            iris.raycastTarget = false;
            canvas.enabled = false;
            busy = false;

            Revealed?.Invoke();
            Action pending = PendingReveal;
            PendingReveal = null;
            pending?.Invoke();
        }

        private void ShowLoading(float alpha)
        {
            loadingGroup.gameObject.SetActive(true);
            loadingGroup.alpha = alpha;
            loadingGroup.transform.SetAsLastSibling();
        }

        // Radius big enough to clear the farthest screen corner from the centre, in screen heights.
        private void Configure(Vector2 center)
        {
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            float dx = Mathf.Max(center.x, 1f - center.x) * aspect;
            float dy = Mathf.Max(center.y, 1f - center.y);
            maxRadius = Mathf.Sqrt(dx * dx + dy * dy) + 0.01f;
            irisMaterial.SetVector("_Center", new Vector4(center.x, center.y, 0f, 0f));
            irisMaterial.SetFloat("_Aspect", aspect);
            irisMaterial.SetFloat("_Softness", settings.Softness);
            irisMaterial.SetColor("_Color", settings.IrisColor);
        }

        private void SetRadius(float value)
        {
            radius = Mathf.Max(0f, value);
            if (irisMaterial != null) irisMaterial.SetFloat("_Radius", float.IsPositiveInfinity(radius) ? 100f : radius);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (irisMaterial != null) Destroy(irisMaterial);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            PendingReveal = null;
            Covered = null;
            Revealed = null;
        }
    }
}
