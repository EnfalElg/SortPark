using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// No Available Moves overlay: the gameplay screen dims slightly, the message enters from above and the
    /// continuation options enter from below. Presentation only; the state comes from <see cref="GameSession"/>.
    ///
    /// Extra Bottle continues the level (free for now: no coins yet). The rewarded-ad option is a placeholder that
    /// stays non-interactable until an ad system exists. Restart is always available.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class NoMovesView : MonoBehaviour
    {
        [SerializeField] private GameSessionUISettings settings;
        [Tooltip("Full-screen dim over the gameplay screen; its alpha comes from the settings.")]
        [SerializeField] private Image dim;
        [Tooltip("'No Available Moves' message; enters from above.")]
        [SerializeField] private RectTransform message;
        [Tooltip("Continuation options; enter from below.")]
        [SerializeField] private RectTransform options;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button extraBottleButton;

        [Header("Not implemented yet (always unavailable)")]
        [SerializeField] private Button watchAdButton;

        private CanvasGroup group;
        private Sequence sequence;
        private Vector2 messageRest;
        private Vector2 optionsRest;

        public bool IsShown { get; private set; }

        public event Action RestartRequested;
        public event Action ExtraBottleRequested;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (message != null) messageRest = message.anchoredPosition;
            if (options != null) optionsRest = options.anchoredPosition;
            if (restartButton != null) restartButton.onClick.AddListener(HandleRestart);
            if (extraBottleButton != null) extraBottleButton.onClick.AddListener(HandleExtraBottle);

            // No ad system yet: never let this look like it works.
            if (watchAdButton != null) watchAdButton.interactable = false;

            HideImmediate();
        }

        private void OnDestroy()
        {
            KillSequence();
            if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestart);
            if (extraBottleButton != null) extraBottleButton.onClick.RemoveListener(HandleExtraBottle);
        }

        /// <summary>Whether the booster can be used right now (e.g. not while another animation runs).</summary>
        public void SetExtraBottleAvailable(bool available)
        {
            if (extraBottleButton != null && extraBottleButton.interactable != available) extraBottleButton.interactable = available;
        }

        public void Show()
        {
            if (settings == null)
            {
                Debug.LogError($"{name}: NoMovesView has no settings assigned.", this);
                return;
            }

            KillSequence();
            if (!IsShown) AudioManager.Play(SoundEffect.LevelStuck);
            IsShown = true;
            group.alpha = 1f;
            group.blocksRaycasts = true;
            group.interactable = true;

            // A full screen height is always enough to start off-screen, whatever the anchors.
            float offscreen = ((RectTransform)transform).rect.height;
            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            if (dim != null)
            {
                SetAlpha(dim, 0f);
                seq.Insert(0f, DOTween.To(() => dim.color.a, a => SetAlpha(dim, a), settings.NoMovesDimAlpha, settings.NoMovesDimDuration));
            }
            if (message != null)
            {
                message.anchoredPosition = messageRest + Vector2.up * offscreen;
                seq.Insert(0f, Slide(message, messageRest, settings.SlideDuration).SetEase(settings.SlideEase));
            }
            if (options != null)
            {
                options.anchoredPosition = optionsRest + Vector2.down * offscreen;
                seq.Insert(settings.OptionsDelay, Slide(options, optionsRest, settings.SlideDuration).SetEase(settings.SlideEase));
            }
            seq.OnComplete(() => sequence = null);
            sequence = seq;
        }

        /// <summary>
        /// Dismisses the overlay (e.g. after an undo). Stops blocking input at once, then fades out.
        /// </summary>
        public void Hide()
        {
            if (!IsShown) return;
            KillSequence();
            IsShown = false;
            group.blocksRaycasts = false;
            group.interactable = false;

            float duration = settings != null ? settings.NoMovesDimDuration : 0f;
            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.Append(DOTween.To(() => group.alpha, a => group.alpha = a, 0f, duration));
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
            if (message != null) message.anchoredPosition = messageRest;
            if (options != null) options.anchoredPosition = optionsRest;
        }

        private void HandleRestart()
        {
            if (IsShown) RestartRequested?.Invoke();
        }

        private void HandleExtraBottle()
        {
            if (IsShown) ExtraBottleRequested?.Invoke();
        }

        private void KillSequence()
        {
            sequence?.Kill();
            sequence = null;
        }

        // DOTween's UI module is not enabled in this project, so UI properties are tweened with DOTween.To.
        private static Tween Slide(RectTransform target, Vector2 to, float duration)
        {
            return DOTween.To(() => target.anchoredPosition, p => target.anchoredPosition = p, to, duration);
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }
    }
}
