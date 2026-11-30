using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Settings popup: the Music and Sound buttons are <see cref="AudioToggleButton"/>s on the existing
    /// <see cref="AudioManager"/> (saved in PlayerPrefs). Opened by <see cref="openButton"/> (the HUD's gear), closed by
    /// the close button. While shown, its full-screen dim blocks gameplay taps (<see cref="BottleInput"/> ignores
    /// pointers over UI).
    ///
    /// Vibration is a <see cref="HapticsToggleButton"/>; Notifications has no system and is shown in its off (grey) state only.
    /// Support / Terms of Service / Privacy Policy open their URL when one is set in the Inspector, otherwise do nothing.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class SettingsPanelView : MonoBehaviour
    {
        [Tooltip("Opens the panel (e.g. the HUD's gear button). Optional.")]
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [Tooltip("Full-screen dim behind the window; blocks gameplay taps.")]
        [SerializeField] private Image dim;
        [Range(0f, 1f)] [SerializeField] private float dimAlpha = 0.6f;
        [Tooltip("The window; pops in with a scale.")]
        [SerializeField] private RectTransform window;
        [Min(0f)] [SerializeField] private float showDuration = 0.25f;
        [Min(0f)] [SerializeField] private float hideDuration = 0.15f;

        [Header("Links (do nothing while the URL is empty)")]
        [SerializeField] private Button supportButton;
        [SerializeField] private string supportUrl = "";
        [SerializeField] private Button termsButton;
        [SerializeField] private string termsUrl = "";
        [SerializeField] private Button privacyButton;
        [SerializeField] private string privacyUrl = "";

        private CanvasGroup group;
        private Sequence sequence;

        public bool IsShown { get; private set; }

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (openButton != null) openButton.onClick.AddListener(Show);
            if (closeButton != null) closeButton.onClick.AddListener(Hide);
            if (supportButton != null) supportButton.onClick.AddListener(OpenSupport);
            if (termsButton != null) termsButton.onClick.AddListener(OpenTerms);
            if (privacyButton != null) privacyButton.onClick.AddListener(OpenPrivacy);
            HideImmediate();
        }

        private void OnDestroy()
        {
            KillSequence();
            if (openButton != null) openButton.onClick.RemoveListener(Show);
            if (closeButton != null) closeButton.onClick.RemoveListener(Hide);
            if (supportButton != null) supportButton.onClick.RemoveListener(OpenSupport);
            if (termsButton != null) termsButton.onClick.RemoveListener(OpenTerms);
            if (privacyButton != null) privacyButton.onClick.RemoveListener(OpenPrivacy);
        }

        public void Show()
        {
            if (IsShown) return;
            KillSequence();
            IsShown = true;
            group.blocksRaycasts = true;
            group.interactable = true;

            Sequence seq = DOTween.Sequence().SetLink(gameObject).SetUpdate(true);
            seq.Insert(0f, DOTween.To(() => group.alpha, a => group.alpha = a, 1f, showDuration * 0.6f));
            if (dim != null)
            {
                SetAlpha(dim, 0f);
                seq.Insert(0f, DOTween.To(() => dim.color.a, a => SetAlpha(dim, a), dimAlpha, showDuration));
            }
            if (window != null)
            {
                window.localScale = Vector3.one * 0.85f;
                seq.Insert(0f, DOTween.To(() => window.localScale, s => window.localScale = s, Vector3.one, showDuration)
                                      .SetEase(Ease.OutBack));
            }
            seq.OnComplete(() => sequence = null);
            sequence = seq;
        }

        /// <summary>Stops blocking input at once, then fades out.</summary>
        public void Hide()
        {
            if (!IsShown) return;
            KillSequence();
            IsShown = false;
            group.blocksRaycasts = false;
            group.interactable = false;

            Sequence seq = DOTween.Sequence().SetLink(gameObject).SetUpdate(true);
            seq.Append(DOTween.To(() => group.alpha, a => group.alpha = a, 0f, hideDuration));
            seq.OnComplete(() =>
            {
                sequence = null;
                HideImmediate();
            });
            sequence = seq;
        }

        public void HideImmediate()
        {
            KillSequence();
            IsShown = false;
            if (group == null) group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            if (window != null) window.localScale = Vector3.one;
            if (dim != null) SetAlpha(dim, dimAlpha);
        }

        private void OpenSupport() => OpenUrl(supportUrl);

        private void OpenTerms() => OpenUrl(termsUrl);

        private void OpenPrivacy() => OpenUrl(privacyUrl);

        private static void OpenUrl(string url)
        {
            if (!string.IsNullOrWhiteSpace(url)) Application.OpenURL(url);
        }

        private void KillSequence()
        {
            sequence?.Kill();
            sequence = null;
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
