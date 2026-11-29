using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Win result screen: a dark backdrop fades in, the result panel pops in and a pulsing "Tap to continue" prompt
    /// appears. A tap anywhere (after a short guard delay) raises <see cref="ContinueRequested"/>.
    /// Hidden through its CanvasGroup, so the GameObject stays active and is always initialized.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class WinResultView : MonoBehaviour
    {
        [SerializeField] private GameSessionUISettings settings;
        [Tooltip("Full-screen dark backdrop; its alpha comes from the settings.")]
        [SerializeField] private Image backdrop;
        [SerializeField] private RectTransform panel;
        [SerializeField] private CanvasGroup tapPrompt;
        [Tooltip("Full-screen button that receives the continue tap.")]
        [SerializeField] private Button tapArea;

        private CanvasGroup group;
        private Sequence sequence;
        private Tween pulse;
        private bool acceptingTap;

        public bool IsShown { get; private set; }

        public event Action ContinueRequested;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (tapArea != null) tapArea.onClick.AddListener(HandleTap);
            HideImmediate();
        }

        private void OnDestroy()
        {
            KillTweens();
            if (tapArea != null) tapArea.onClick.RemoveListener(HandleTap);
        }

        public void Show()
        {
            if (settings == null)
            {
                Debug.LogError($"{name}: WinResultView has no settings assigned.", this);
                return;
            }

            KillTweens();
            if (!IsShown) AudioManager.Play(SoundEffect.LevelWin);
            IsShown = true;
            acceptingTap = false;
            group.alpha = 0f;
            group.blocksRaycasts = true;
            group.interactable = true;
            if (backdrop != null) SetAlpha(backdrop, settings.WinDimAlpha);
            if (panel != null) panel.localScale = Vector3.one * settings.WinPanelStartScale;
            if (tapPrompt != null) tapPrompt.alpha = 0f;

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.Insert(0f, Fade(group, 1f, settings.WinFadeDuration));
            if (panel != null) seq.Insert(0f, panel.DOScale(1f, settings.WinPanelPopDuration).SetEase(settings.WinPanelPopEase));
            seq.InsertCallback(settings.WinTapDelay, () => acceptingTap = true);
            if (tapPrompt != null)
            {
                float promptStart = Mathf.Max(settings.WinPanelPopDuration, settings.WinTapDelay);
                seq.Insert(promptStart, Fade(tapPrompt, 1f, settings.WinFadeDuration));
                seq.InsertCallback(promptStart + settings.WinFadeDuration, StartPulse);
            }
            seq.OnComplete(() => sequence = null);
            sequence = seq;
        }

        public void HideImmediate()
        {
            KillTweens();
            IsShown = false;
            acceptingTap = false;
            if (group == null) group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        private void StartPulse()
        {
            pulse = Fade(tapPrompt, settings.TapPromptMinAlpha, settings.TapPromptPulseDuration)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetLink(gameObject);
        }

        private void HandleTap()
        {
            if (!IsShown || !acceptingTap) return;
            acceptingTap = false;
            ContinueRequested?.Invoke();
        }

        private void KillTweens()
        {
            sequence?.Kill();
            sequence = null;
            pulse?.Kill();
            pulse = null;
        }

        // DOTween's UI module is not enabled in this project, so UI properties are tweened with DOTween.To.
        private static Tween Fade(CanvasGroup target, float alpha, float duration)
        {
            return DOTween.To(() => target.alpha, a => target.alpha = a, alpha, duration);
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
