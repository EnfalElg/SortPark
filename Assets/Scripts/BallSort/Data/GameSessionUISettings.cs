using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Timing and look of the session result presentation: win celebration and result screen, and the
    /// No Available Moves overlay. Purely visual; when a result happens is decided by <see cref="GameSession"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "GameSessionUISettings", menuName = "Ball Sort/Game Session UI Settings")]
    public sealed class GameSessionUISettings : ScriptableObject
    {
        [Header("Win")]
        [Tooltip("Pause after the final lid has settled before the confetti starts.")]
        [Min(0f)] [SerializeField] private float confettiDelay = 0.08f;
        [Tooltip("How long the confetti plays on its own before the result screen appears.")]
        [Min(0f)] [SerializeField] private float confettiLeadTime = 0.85f;
        [Tooltip("Opacity of the dark backdrop behind the win result.")]
        [Range(0f, 1f)] [SerializeField] private float winDimAlpha = 0.6f;
        [Min(0.01f)] [SerializeField] private float winFadeDuration = 0.25f;
        [Tooltip("The result panel pops in from this scale.")]
        [Range(0.3f, 1f)] [SerializeField] private float winPanelStartScale = 0.75f;
        [Min(0.01f)] [SerializeField] private float winPanelPopDuration = 0.4f;
        [SerializeField] private Ease winPanelPopEase = Ease.OutBack;
        [Tooltip("Taps are ignored until this long after the result screen starts appearing (avoids accidental skips).")]
        [Min(0f)] [SerializeField] private float winTapDelay = 0.5f;
        [Tooltip("Duration of one fade cycle of the 'Tap to continue' prompt.")]
        [Min(0.05f)] [SerializeField] private float tapPromptPulseDuration = 0.7f;
        [Range(0f, 1f)] [SerializeField] private float tapPromptMinAlpha = 0.35f;

        [Header("No Available Moves")]
        [Tooltip("Pause after the last animation before the overlay appears.")]
        [Min(0f)] [SerializeField] private float noMovesDelay = 0.2f;
        [Tooltip("Opacity of the dim over the gameplay screen. Kept low: the board stays readable.")]
        [Range(0f, 1f)] [SerializeField] private float noMovesDimAlpha = 0.35f;
        [Min(0.01f)] [SerializeField] private float noMovesDimDuration = 0.25f;
        [Tooltip("Slide of the message from above and the options from below.")]
        [Min(0.01f)] [SerializeField] private float slideDuration = 0.45f;
        [SerializeField] private Ease slideEase = Ease.OutBack;
        [Tooltip("The options start this long after the message.")]
        [Min(0f)] [SerializeField] private float optionsDelay = 0.1f;

        public float ConfettiDelay => confettiDelay;
        public float ConfettiLeadTime => confettiLeadTime;
        public float WinDimAlpha => winDimAlpha;
        public float WinFadeDuration => winFadeDuration;
        public float WinPanelStartScale => winPanelStartScale;
        public float WinPanelPopDuration => winPanelPopDuration;
        public Ease WinPanelPopEase => winPanelPopEase;
        public float WinTapDelay => winTapDelay;
        public float TapPromptPulseDuration => tapPromptPulseDuration;
        public float TapPromptMinAlpha => tapPromptMinAlpha;

        public float NoMovesDelay => noMovesDelay;
        public float NoMovesDimAlpha => noMovesDimAlpha;
        public float NoMovesDimDuration => noMovesDimDuration;
        public float SlideDuration => slideDuration;
        public Ease SlideEase => slideEase;
        public float OptionsDelay => optionsDelay;
    }
}
