using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Visual tuning for <see cref="BottleCompletionVFX"/>: a bright light spiralling up the bottle with a cyan trail
    /// and sparkles, a sparkle burst at the mouth, and a final flash when the lid seats.
    /// Sizes and distances are authored at board scale 1 (they follow the BoardFit scale).
    /// </summary>
    [CreateAssetMenu(fileName = "CompletionVfxSettings", menuName = "Ball Sort/Completion VFX Settings")]
    public sealed class CompletionVfxSettings : ScriptableObject
    {
        [Header("Spiral")]
        [Tooltip("Time for the light to rise from the bottom of the bottle to the mouth.")]
        [Min(0.05f)] [SerializeField] private float spiralDuration = 0.6f;
        [SerializeField] private Ease spiralEase = Ease.InOutSine;
        [Range(0.5f, 4f)] [SerializeField] private float rotations = 2f;
        [Tooltip("Spiral radius as a fraction of half the bottle width (1 = hugging the outline).")]
        [Range(0.2f, 1.5f)] [SerializeField] private float radiusMultiplier = 0.95f;
        [Tooltip("Start height above the inner floor, in ball diameters.")]
        [Range(0f, 1f)] [SerializeField] private float startHeight = 0.3f;

        [Header("Depth (behind / in front of the bottle)")]
        [Tooltip("Light size multiplier while behind the bottle.")]
        [Range(0.2f, 1f)] [SerializeField] private float backSize = 0.65f;
        [Tooltip("Light opacity multiplier while behind the bottle.")]
        [Range(0f, 1f)] [SerializeField] private float backAlpha = 0.45f;
        [Tooltip("Sorting order in front of the glass (glass = 1, balls = 0).")]
        [SerializeField] private int frontSortingOrder = 3;
        [Tooltip("Sorting order behind the balls and glass.")]
        [SerializeField] private int backSortingOrder = -1;

        [Header("Main light")]
        [Tooltip("Light size in ball diameters.")]
        [Range(0.1f, 1.5f)] [SerializeField] private float lightSize = 0.45f;
        [SerializeField] private Color lightColor = Color.white;

        [Header("Trail")]
        [Min(0f)] [SerializeField] private float trailWidth = 0.14f;
        [Tooltip("How long trail points take to fade out.")]
        [Min(0.01f)] [SerializeField] private float trailFadeDuration = 0.22f;
        [SerializeField] private Color trailColor = new Color(0.55f, 0.9f, 1f, 0.85f);

        [Header("Traveling sparkles")]
        [Min(0f)] [SerializeField] private float sparkleRate = 50f;
        [SerializeField] private Vector2 sparkleLifetime = new Vector2(0.25f, 0.45f);
        [SerializeField] private Vector2 sparkleSize = new Vector2(0.08f, 0.18f);
        [SerializeField] private Vector2 sparkleSpeed = new Vector2(0.2f, 0.6f);
        [Tooltip("Each sparkle picks a random color from this gradient.")]
        [SerializeField] private Gradient sparkleColors = DefaultSparkleColors();

        [Header("Mouth burst")]
        [Range(0, 64)] [SerializeField] private int burstCount = 18;
        [SerializeField] private Vector2 burstLifetime = new Vector2(0.25f, 0.45f);
        [SerializeField] private Vector2 burstSize = new Vector2(0.1f, 0.22f);
        [SerializeField] private Vector2 burstSpeed = new Vector2(0.8f, 1.6f);

        [Header("Final flash (lid seats)")]
        [Tooltip("Flash size relative to the bottle width.")]
        [Range(0.2f, 3f)] [SerializeField] private float flashSize = 1.3f;
        [Range(0f, 1f)] [SerializeField] private float flashIntensity = 0.7f;
        [Min(0.01f)] [SerializeField] private float flashDuration = 0.28f;
        [SerializeField] private Color flashColor = new Color(1f, 0.96f, 0.85f, 1f);
        [Range(0, 32)] [SerializeField] private int finalSparkleCount = 8;

        public float SpiralDuration => spiralDuration;
        public Ease SpiralEase => spiralEase;
        public float Rotations => rotations;
        public float RadiusMultiplier => radiusMultiplier;
        public float StartHeight => startHeight;

        public float BackSize => backSize;
        public float BackAlpha => backAlpha;
        public int FrontSortingOrder => frontSortingOrder;
        public int BackSortingOrder => backSortingOrder;

        public float LightSize => lightSize;
        public Color LightColor => lightColor;

        public float TrailWidth => trailWidth;
        public float TrailFadeDuration => trailFadeDuration;
        public Color TrailColor => trailColor;

        public float SparkleRate => sparkleRate;
        public Vector2 SparkleLifetime => sparkleLifetime;
        public Vector2 SparkleSize => sparkleSize;
        public Vector2 SparkleSpeed => sparkleSpeed;
        public Gradient SparkleColors => sparkleColors;

        public int BurstCount => burstCount;
        public Vector2 BurstLifetime => burstLifetime;
        public Vector2 BurstSize => burstSize;
        public Vector2 BurstSpeed => burstSpeed;

        public float FlashSize => flashSize;
        public float FlashIntensity => flashIntensity;
        public float FlashDuration => flashDuration;
        public Color FlashColor => flashColor;
        public int FinalSparkleCount => finalSparkleCount;

        private static Gradient DefaultSparkleColors()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(0.6f, 0.95f, 1f), 0.55f),
                    new GradientColorKey(new Color(1f, 0.85f, 0.45f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return gradient;
        }
    }
}
