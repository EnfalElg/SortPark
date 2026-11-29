using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Level entrance (every progression level) and the onboarding carousel exit (Levels 1-8): the board's bottles slide
    /// in from one side and, after an onboarding win, slide out to the other before the next level slides in. Purely
    /// visual: final positions always come from the layout (BoardFit) and are restored exactly.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelTransitionSettings", menuName = "Ball Sort/Level Transition Settings")]
    public sealed class LevelTransitionSettings : ScriptableObject
    {
        public enum Side
        {
            Right,
            Left
        }

        [Header("Entrance (level start)")]
        [Tooltip("Side the bottles come in from.")]
        [SerializeField] private Side entranceFrom = Side.Right;
        [Tooltip("Starting distance, in screen widths (1 = just off screen).")]
        [Min(0.5f)] [SerializeField] private float entranceOffset = 1.1f;
        [Min(0.05f)] [SerializeField] private float entranceDuration = 0.55f;
        [Tooltip("Delay between neighbouring bottles (left to right).")]
        [Min(0f)] [SerializeField] private float entranceStagger = 0.06f;
        [SerializeField] private Ease entranceEase = Ease.OutBack;
        [Tooltip("Settle overshoot (OutBack amplitude). 0 = none; small values feel soft.")]
        [Range(0f, 3f)] [SerializeField] private float entranceOvershoot = 0.9f;

        [Header("Exit (onboarding Levels 1-8, after the win)")]
        [Tooltip("Side the bottles leave toward.")]
        [SerializeField] private Side exitTo = Side.Left;
        [Min(0.5f)] [SerializeField] private float exitOffset = 1.1f;
        [Min(0.05f)] [SerializeField] private float exitDuration = 0.42f;
        [Min(0f)] [SerializeField] private float exitStagger = 0.04f;
        [SerializeField] private Ease exitEase = Ease.InBack;
        [Tooltip("Anticipation before leaving (InBack amplitude).")]
        [Range(0f, 3f)] [SerializeField] private float exitOvershoot = 0.8f;
        [Tooltip("Pause after the last lid settled, so the solved board reads before it leaves.")]
        [Min(0f)] [SerializeField] private float winHold = 0.25f;

        public Vector3 EntranceDirection => entranceFrom == Side.Right ? Vector3.right : Vector3.left;
        public float EntranceOffset => entranceOffset;
        public float EntranceDuration => entranceDuration;
        public float EntranceStagger => entranceStagger;
        public Ease EntranceEase => entranceEase;
        public float EntranceOvershoot => entranceOvershoot;

        public Vector3 ExitDirection => exitTo == Side.Left ? Vector3.left : Vector3.right;
        public float ExitOffset => exitOffset;
        public float ExitDuration => exitDuration;
        public float ExitStagger => exitStagger;
        public Ease ExitEase => exitEase;
        public float ExitOvershoot => exitOvershoot;
        public float WinHold => winHold;
    }
}
