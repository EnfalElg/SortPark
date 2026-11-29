using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Shuffle Booster: how many uses a level starts with, and the look of its effect (read at runtime by
    /// <see cref="ShuffleBoosterView"/>). Distances are in bottle widths and sizes relative to a ball, so the effect
    /// follows the board scale.
    /// </summary>
    [CreateAssetMenu(fileName = "ShuffleBoosterSettings", menuName = "Ball Sort/Shuffle Booster Settings")]
    public sealed class ShuffleBoosterSettings : ScriptableObject
    {
        [Header("Booster")]
        [Tooltip("Shuffles available when a level loads. One is used per shuffle that changes something; Restart and Undo don't refund it.")]
        [Min(0)] [SerializeField] private int usesPerLevel = 3;

        [Header("Screen effect")]
        [Tooltip("Opacity of the dark overlay over everything except the shuffled bottles.")]
        [Range(0f, 1f)] [SerializeField] private float dimOpacity = 0.62f;
        [Min(0.01f)] [SerializeField] private float dimFadeIn = 0.22f;
        [Min(0.01f)] [SerializeField] private float dimFadeOut = 0.28f;
        [Tooltip("The overlay's sorting order: above the whole board (which stays below 40).")]
        [SerializeField] private int dimSortingOrder = 60;
        [Tooltip("Added to the shuffled bottles' and balls' sorting orders while dimmed, so they stay above the overlay; restored afterwards.")]
        [SerializeField] private int highlightSortingOffset = 100;

        [Header("Bottle shake")]
        [Tooltip("Shaking at full strength (after ramping up), before it settles.")]
        [Min(0.05f)] [SerializeField] private float shakeDuration = 0.62f;
        [Tooltip("Largest tilt either way, in degrees (around the bottle's bottom).")]
        [Range(0f, 25f)] [SerializeField] private float shakeRotation = 6.5f;
        [Tooltip("Largest side-to-side sway, in bottle widths.")]
        [Range(0f, 0.5f)] [SerializeField] private float swayDistance = 0.05f;
        [Tooltip("Wobbles per second.")]
        [Min(0.1f)] [SerializeField] private float shakeFrequency = 3.6f;
        [Tooltip("Delay between consecutive bottles starting to shake.")]
        [Min(0f)] [SerializeField] private float shakeStagger = 0.05f;
        [Tooltip("Squash and stretch of the bottle while shaking (0 = none).")]
        [Range(0f, 0.2f)] [SerializeField] private float squashIntensity = 0.035f;
        [Tooltip("How the shake ramps up to full strength.")]
        [SerializeField] private Ease shakeEase = Ease.OutSine;
        [Tooltip("The shake fading out to exactly still.")]
        [Min(0.01f)] [SerializeField] private float settleDuration = 0.38f;

        [Header("Ball transition")]
        [Tooltip("Squash of each ball just before it moves (1 = none).")]
        [Range(0.5f, 1f)] [SerializeField] private float ballCompression = 0.84f;
        [Tooltip("Scale of a ball while it slips past the others inside the glass (below 1, so it stays inside).")]
        [Range(0.5f, 1f)] [SerializeField] private float passScale = 0.8f;
        [Tooltip("Scale a ball pops to as it lands in its new slot.")]
        [Range(1f, 1.5f)] [SerializeField] private float ballPopScale = 1.12f;
        [Tooltip("From compressing to landing in the new slot.")]
        [Min(0.05f)] [SerializeField] private float ballTransitionDuration = 0.42f;
        [Tooltip("Delay between the balls of one bottle (top first).")]
        [Min(0f)] [SerializeField] private float ballStagger = 0.035f;
        [Tooltip("Squash on landing in the new slot, then a soft recovery (0 = none).")]
        [Range(0f, 0.4f)] [SerializeField] private float landingBounce = 0.12f;
        [SerializeField] private Ease transitionEase = Ease.InOutSine;
        [Tooltip("Sideways arc of a ball passing the others, in ball diameters (alternating sides); small, so it stays in the glass.")]
        [Range(0f, 1f)] [SerializeField] private float passArc = 0.1f;

        [Header("VFX")]
        [Min(0)] [SerializeField] private int sparkleCount = 7;
        [Tooltip("How far sparkles spread around the bottle, in bottle widths.")]
        [Min(0f)] [SerializeField] private float sparkleSpread = 0.75f;
        [Min(0.05f)] [SerializeField] private float sparkleDuration = 0.55f;
        [Tooltip("Size of a sparkle, in ball diameters.")]
        [Min(0.01f)] [SerializeField] private float sparkleSize = 0.32f;
        [Tooltip("Peak opacity of the soft glow inside a bottle while its balls change places.")]
        [Range(0f, 1f)] [SerializeField] private float glowIntensity = 0.5f;
        [SerializeField] private Color glowColor = new Color(1f, 0.97f, 0.85f, 1f);

        public int UsesPerLevel => usesPerLevel;
        public float DimOpacity => dimOpacity;
        public float DimFadeIn => dimFadeIn;
        public float DimFadeOut => dimFadeOut;
        public int DimSortingOrder => dimSortingOrder;
        public int HighlightSortingOffset => highlightSortingOffset;
        public float ShakeDuration => shakeDuration;
        public float ShakeRotation => shakeRotation;
        public float SwayDistance => swayDistance;
        public float ShakeFrequency => shakeFrequency;
        public float ShakeStagger => shakeStagger;
        public float SquashIntensity => squashIntensity;
        public Ease ShakeEase => shakeEase;
        public float SettleDuration => settleDuration;
        public float BallCompression => ballCompression;
        public float PassScale => passScale;
        public float BallPopScale => ballPopScale;
        public float BallTransitionDuration => ballTransitionDuration;
        public float BallStagger => ballStagger;
        public float LandingBounce => landingBounce;
        public Ease TransitionEase => transitionEase;
        public float PassArc => passArc;
        public int SparkleCount => sparkleCount;
        public float SparkleSpread => sparkleSpread;
        public float SparkleDuration => sparkleDuration;
        public float SparkleSize => sparkleSize;
        public float GlowIntensity => glowIntensity;
        public Color GlowColor => glowColor;

        /// <summary>The shake ramps up over this part of <see cref="ShakeDuration"/>; the balls change places at its end.</summary>
        public float RampDuration => shakeDuration * 0.3f;
    }
}
