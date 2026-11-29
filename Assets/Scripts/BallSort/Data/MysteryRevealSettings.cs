
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Settings for Mystery Ball reveal animations.
    ///
    /// Animation order:
    /// 1. Mystery Ball grows slightly.
    /// 2. Mystery visual shrinks and fades.
    /// 3. Real colored ball grows from the center.
    /// 4. Real ball overshoots and settles.
    /// 5. Real ball gently wobbles.
    ///
    /// Sparkles and glow play during the reveal.
    /// All visual sizes are relative to the ball diameter.
    /// </summary>
    [CreateAssetMenu(
        fileName = "MysteryRevealSettings",
        menuName = "Ball Sort/Mystery Reveal Settings"
    )]
    public sealed class MysteryRevealSettings : ScriptableObject
    {
        // ---------------------------------------------------------
        // MYSTERY ANTICIPATION
        // ---------------------------------------------------------

        [Header("Mystery Anticipation")]

        [Tooltip("How long the Mystery Ball takes to grow before revealing.")]
        [Min(0.01f)]
        [SerializeField]
        private float anticipationDuration = 0.24f;

        [Tooltip("Maximum Mystery Ball scale before revealing. 1.2 = 120% of normal size.")]
        [Range(1f, 1.5f)]
        [SerializeField]
        private float anticipationScale = 1.10f;

        [Tooltip("Easing used when the Mystery Ball grows.")]
        [SerializeField]
        private Ease anticipationEase = Ease.InOutSine;


        // ---------------------------------------------------------
        // MYSTERY VISUAL OUT
        // ---------------------------------------------------------

        [Header("Mystery Visual Out")]

        [Tooltip("Duration of the Mystery Ball shrinking and fading out.")]
        [Min(0.01f)]
        [SerializeField]
        private float hideDuration = 0.22f;

        [Tooltip("Final Mystery Ball scale while fading out.")]
        [Range(0.3f, 1f)]
        [SerializeField]
        private float hideEndScale = 0.72f;

        [SerializeField]
        private Ease hideEase = Ease.InQuad;


        // ---------------------------------------------------------
        // REAL BALL GROWTH
        // ---------------------------------------------------------

        [Header("Real Ball Growth")]

        [Tooltip("Delay after anticipation before the real ball starts growing.")]
        [Min(0f)]
        [SerializeField]
        private float growDelay = 0.07f;

        [Tooltip("Duration of the real ball growth animation.")]
        [Min(0.01f)]
        [SerializeField]
        private float growDuration = 0.38f;

        [Tooltip("Initial scale of the real ball.")]
        [Range(0.01f, 0.5f)]
        [SerializeField]
        private float startScale = 0.05f;

        [Tooltip("OutBack overshoot amplitude during real ball growth.")]
        [Range(0f, 3f)]
        [SerializeField]
        private float growOvershoot = 0.65f;


        // ---------------------------------------------------------
        // SETTLE
        // ---------------------------------------------------------

        [Header("Real Ball Settle")]

        [Tooltip("Scale reached during the small compression after growing.")]
        [Range(0.85f, 1f)]
        [SerializeField]
        private float settleScale = 0.97f;

        [Tooltip("Duration of each settle phase.")]
        [Min(0.01f)]
        [SerializeField]
        private float settleDuration = 0.09f;


        // ---------------------------------------------------------
        // WOBBLE
        // ---------------------------------------------------------

        [Header("Real Ball Wobble")]

        [Tooltip("Maximum rotation angle when the real ball settles. Set to 0 to disable wobble.")]
        [Range(0f, 20f)]
        [SerializeField]
        private float wobbleAngle = 6f;

        [Tooltip("Duration of each wobble rotation phase.")]
        [Min(0.01f)]
        [SerializeField]
        private float wobbleDuration = 0.19f;

        [Tooltip("Sideways movement as a fraction of the ball diameter. 0.12 = 12% of its diameter.")]
        [Range(0f, 0.3f)]
        [SerializeField] private float wobbleHorizontal = 0.12f;

        [Tooltip("How high the real ball rises while swinging, relative to its diameter.")]
        [Range(0f, 0.4f)]
        [SerializeField] private float wobbleHeight = 0.18f;


        // ---------------------------------------------------------
        // SPARKLES AND GLOW
        // ---------------------------------------------------------

        [Header("Centre Sparkle and Glow")]

        [Tooltip("Sparkle and glow prefab.")]
        [SerializeField]
        private MysteryRevealVFX vfxPrefab;

        [Tooltip("Number of sparkle particles emitted during reveal.")]
        [Range(0, 32)]
        [SerializeField]
        private int sparkleCount = 18;

        [Tooltip("Minimum and maximum sparkle lifetime in seconds.")]
        [SerializeField]
        private Vector2 sparkleLifetime = new Vector2(0.30f, 0.50f);

        [Tooltip("Sparkle size relative to ball diameter.")]
        [SerializeField]
        private Vector2 sparkleSize = new Vector2(0.08f, 0.16f);

        [Tooltip("Sparkle speed in ball diameters per second.")]
        [SerializeField]
        private Vector2 sparkleSpeed = new Vector2(0.9f, 1.8f);

        [Tooltip("Colors used by the sparkle particles.")]
        [SerializeField]
        private Gradient sparkleColors = DefaultSparkleColors();

        [Tooltip("Color of the central glow.")]
        [SerializeField]
        private Color glowColor = new Color(1f, 0.97f, 0.88f, 1f);

        [Tooltip("Maximum glow opacity.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float glowIntensity = 0.85f;

        [Tooltip("Glow size relative to ball diameter.")]
        [Range(0.2f, 4f)]
        [SerializeField]
        private float glowSize = 1.8f;

        [Tooltip("Duration of the glow animation.")]
        [Min(0.01f)]
        [SerializeField]
        private float glowDuration = 0.40f;

        [Tooltip("Sorting order for sparkle particles.")]
        [SerializeField]
        private int sortingOrder = 3;


        // ---------------------------------------------------------
        // PUBLIC PROPERTIES
        // ---------------------------------------------------------

        // Anticipation
        public float AnticipationDuration => anticipationDuration;
        public float AnticipationScale => anticipationScale;
        public Ease AnticipationEase => anticipationEase;

        // Mystery hide
        public float HideDuration => hideDuration;
        public float HideEndScale => hideEndScale;
        public Ease HideEase => hideEase;

        // Real ball growth
        public float GrowDelay => growDelay;
        public float GrowDuration => growDuration;
        public float StartScale => startScale;
        public float GrowOvershoot => growOvershoot;

        // Settle
        public float SettleScale => settleScale;
        public float SettleDuration => settleDuration;

        // Wobble
        public float WobbleAngle => wobbleAngle;
        public float WobbleDuration => wobbleDuration;
        public float WobbleHorizontal => wobbleHorizontal;
        public float WobbleHeight => wobbleHeight;

        // Sparkles and glow
        public MysteryRevealVFX VfxPrefab => vfxPrefab;
        public int SparkleCount => sparkleCount;
        public Vector2 SparkleLifetime => sparkleLifetime;
        public Vector2 SparkleSize => sparkleSize;
        public Vector2 SparkleSpeed => sparkleSpeed;
        public Gradient SparkleColors => sparkleColors;
        public Color GlowColor => glowColor;
        public float GlowIntensity => glowIntensity;
        public float GlowSize => glowSize;
        public float GlowDuration => glowDuration;
        public int SortingOrder => sortingOrder;


        // ---------------------------------------------------------
        // TOTAL ANIMATION DURATION
        // ---------------------------------------------------------

        /// <summary>
        /// Total duration of the complete reveal animation.
        /// Includes anticipation, growth, settle and wobble.
        /// </summary>
        public float TotalDuration
        {
            get
            {
                float realStart =
                    anticipationDuration + growDelay;

                float settleTime =
                    settleScale < 1f
                        ? settleDuration * 2f
                        : 0f;

                float wobbleTime =
                    wobbleAngle > 0f || wobbleHorizontal > 0f || wobbleHeight > 0f
                        ? wobbleDuration * 3f
                        : 0f;

                float mysteryEnd =
                    anticipationDuration + hideDuration;

                float realEnd =
                    realStart +
                    growDuration +
                    Mathf.Max(settleTime, wobbleTime);

                return Mathf.Max(mysteryEnd, realEnd);
            }
        }


        // ---------------------------------------------------------
        // DEFAULT SPARKLE COLORS
        // ---------------------------------------------------------

        private static Gradient DefaultSparkleColors()
        {
            var gradient = new Gradient();

            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(
                        Color.white,
                        0f
                    ),

                    new GradientColorKey(
                        new Color(0.6f, 0.95f, 1f),
                        0.55f
                    ),

                    new GradientColorKey(
                        new Color(1f, 0.85f, 0.45f),
                        1f
                    )
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                }
            );

            return gradient;
        }
    }
}
