using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Timing and look of the session result presentation: when the win celebration and result screen, and the
    /// No Available Moves overlay, appear. Purely visual; when a result happens is decided by <see cref="GameSession"/>.
    /// The panels' own animations live in <see cref="WinResultView"/> and <see cref="NoMovesView"/>.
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

        [Header("No Available Moves")]
        [Tooltip("Pause after the last animation before the overlay appears.")]
        [Min(0f)] [SerializeField] private float noMovesDelay = 0.2f;

        public float ConfettiDelay => confettiDelay;
        public float ConfettiLeadTime => confettiLeadTime;
        public float WinDimAlpha => winDimAlpha;
        public float NoMovesDelay => noMovesDelay;
    }
}
