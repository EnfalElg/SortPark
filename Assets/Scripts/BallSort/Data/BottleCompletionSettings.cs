using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Tuning for the bottle-completion effect: a light sweeping up the bottle, then the lid rising from behind
    /// the bottle, dropping onto the mouth and settling. Distances are authored at board scale 1.
    /// Purely visual; completion rules live in the model.
    /// </summary>
    [CreateAssetMenu(fileName = "BottleCompletionSettings", menuName = "Ball Sort/Bottle Completion Settings")]
    public sealed class BottleCompletionSettings : ScriptableObject
    {
        [Header("Completion light")]
        [Tooltip("Time for the light to sweep from the bottom of the bottle to the mouth. 0 disables the light.")]
        [Min(0f)] [SerializeField] private float lightDuration = 0.35f;
        [SerializeField] private Ease lightEase = Ease.InOutSine;
        [Tooltip("Peak opacity of the light.")]
        [Range(0f, 1f)] [SerializeField] private float lightIntensity = 0.6f;
        [Tooltip("Light width relative to the bottle width.")]
        [Range(0.1f, 1.5f)] [SerializeField] private float lightWidth = 0.8f;
        [Tooltip("Light height in ball diameters.")]
        [Range(0.2f, 4f)] [SerializeField] private float lightHeight = 1.3f;

        [Header("Lid")]
        [Tooltip("When the lid starts, as a fraction of the light duration (1 = after the light finishes).")]
        [Range(0f, 1.5f)] [SerializeField] private float lidStartDelay = 0.6f;
        [Tooltip("Lid start position relative to its closed position (board scale 1). Negative Y starts it behind the bottle.")]
        [SerializeField] private Vector2 lidStartOffset = new Vector2(0f, -1.2f);
        [Tooltip("How far above the closed position the lid rises before dropping on (board scale 1).")]
        [Min(0f)] [SerializeField] private float lidRiseHeight = 0.4f;
        [Min(0.01f)] [SerializeField] private float lidMoveDuration = 0.32f;
        [SerializeField] private Ease lidMoveEase = Ease.OutCubic;
        [Min(0.01f)] [SerializeField] private float lidFadeInDuration = 0.1f;
        [Min(0.01f)] [SerializeField] private float lidDropDuration = 0.12f;
        [SerializeField] private Ease lidDropEase = Ease.InQuad;
        [Min(0.01f)] [SerializeField] private float lidSettleDuration = 0.24f;
        [Tooltip("Squash of the lid when it seats (0 = none).")]
        [Range(0f, 0.3f)] [SerializeField] private float lidSettleIntensity = 0.08f;

        [Header("Lid removal (undo)")]
        [Tooltip("The lid lifts off and fades out when an undo makes the bottle incomplete again. 0 = remove instantly.")]
        [Min(0f)] [SerializeField] private float lidRemoveDuration = 0.18f;
        [Tooltip("How far the lid lifts while fading out (board scale 1).")]
        [Min(0f)] [SerializeField] private float lidRemoveRise = 0.35f;

        public float LightDuration => lightDuration;
        public Ease LightEase => lightEase;
        public float LightIntensity => lightIntensity;
        public float LightWidth => lightWidth;
        public float LightHeight => lightHeight;

        public float LidStartDelay => lidStartDelay;
        public Vector2 LidStartOffset => lidStartOffset;
        public float LidRiseHeight => lidRiseHeight;
        public float LidMoveDuration => lidMoveDuration;
        public Ease LidMoveEase => lidMoveEase;
        public float LidFadeInDuration => lidFadeInDuration;
        public float LidDropDuration => lidDropDuration;
        public Ease LidDropEase => lidDropEase;
        public float LidSettleDuration => lidSettleDuration;
        public float LidSettleIntensity => lidSettleIntensity;
        public float LidRemoveDuration => lidRemoveDuration;
        public float LidRemoveRise => lidRemoveRise;
    }
}
