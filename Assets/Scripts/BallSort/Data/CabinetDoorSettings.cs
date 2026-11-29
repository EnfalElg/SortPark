using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The cabinet door retracting upward into the housing once the lock has broken: a tiny dip (anticipation), then
    /// an accelerating rise that disappears behind the top of the housing (masked, never faded).
    /// </summary>
    [CreateAssetMenu(fileName = "CabinetDoorSettings", menuName = "Ball Sort/Cabinet Door Settings")]
    public sealed class CabinetDoorSettings : ScriptableObject
    {
        [Tooltip("Delay after the lock breaks before the door moves.")]
        [Min(0f)] [SerializeField] private float startDelay = 0.08f;
        [Tooltip("The door first sinks this much (fraction of its height)...")]
        [Range(0f, 0.08f)] [SerializeField] private float anticipationDrop = 0.018f;
        [Min(0.01f)] [SerializeField] private float anticipationDuration = 0.11f;
        [SerializeField] private Ease anticipationEase = Ease.OutSine;
        [Tooltip("...then rises its full height into the housing in this time.")]
        [Min(0.05f)] [SerializeField] private float riseDuration = 0.5f;
        [Tooltip("Accelerates out of the dip, eases only at the very end (InQuart-like starts feel heavy, InOutCubic is smooth).")]
        [SerializeField] private Ease riseEase = Ease.InOutCubic;
        [Tooltip("Pause after the door has gone before the housing breaks apart.")]
        [Min(0f)] [SerializeField] private float holdBeforeBreak = 0.04f;

        public float StartDelay => startDelay;
        public float AnticipationDrop => anticipationDrop;
        public float AnticipationDuration => anticipationDuration;
        public Ease AnticipationEase => anticipationEase;
        public float RiseDuration => riseDuration;
        public Ease RiseEase => riseEase;
        public float HoldBeforeBreak => holdBeforeBreak;
    }
}
