using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Visual tuning for <see cref="ExtraBottleSpawnVFX"/>: glitter rising and spreading around a newly added bottle
    /// plus a soft glow behind it. Same visual language as <see cref="CompletionVfxSettings"/> (white sparkles, light
    /// cyan highlights, warm gold accents). Sizes and speeds are authored at board scale 1 (they follow BoardFit).
    /// </summary>
    [CreateAssetMenu(fileName = "ExtraBottleSpawnVfxSettings", menuName = "Ball Sort/Extra Bottle Spawn VFX Settings")]
    public sealed class ExtraBottleSpawnVfxSettings : ScriptableObject
    {
        [Header("Timing")]
        [Tooltip("Length of the effect: emission window and glow. Particles fade out within their lifetime after it.")]
        [Min(0.1f)] [SerializeField] private float duration = 0.5f;

        [Header("Glitter")]
        [Tooltip("Total sparkles per new bottle (two soft bursts: most at the start, the rest a moment later).")]
        [Range(0, 64)] [SerializeField] private int sparkleCount = 26;
        [Tooltip("Share of the sparkles in the first burst.")]
        [Range(0f, 1f)] [SerializeField] private float firstBurstShare = 0.65f;
        [Tooltip("When the second burst fires, as a fraction of the duration.")]
        [Range(0f, 1f)] [SerializeField] private float secondBurstAt = 0.35f;
        [SerializeField] private Vector2 sparkleLifetime = new Vector2(0.3f, 0.5f);
        [SerializeField] private Vector2 sparkleSize = new Vector2(0.09f, 0.2f);
        [Tooltip("Initial random speed.")]
        [SerializeField] private Vector2 sparkleSpeed = new Vector2(0.1f, 0.35f);
        [Tooltip("Speed away from the bottle's centre.")]
        [Min(0f)] [SerializeField] private float outwardSpeed = 0.95f;
        [Tooltip("Upward drift speed.")]
        [Min(0f)] [SerializeField] private float upwardDrift = 0.8f;
        [Tooltip("Air drag: higher values make the glitter float and settle sooner.")]
        [Min(0f)] [SerializeField] private float drag = 2f;
        [Tooltip("Spawn area around the bottle body, relative to its width and height.")]
        [SerializeField] private Vector2 spawnArea = new Vector2(1.5f, 1.05f);
        [Tooltip("Each sparkle picks a random color from this gradient.")]
        [SerializeField] private Gradient sparkleColors = DefaultSparkleColors();

        [Header("Glow")]
        [SerializeField] private Color glowColor = new Color(0.75f, 0.95f, 1f, 1f);
        [Range(0f, 1f)] [SerializeField] private float glowIntensity = 0.45f;
        [Tooltip("Glow size relative to the bottle width (x) and body height (y).")]
        [SerializeField] private Vector2 glowSize = new Vector2(1.8f, 1.15f);
        [Tooltip("Fraction of the duration spent fading in; the rest fades out.")]
        [Range(0.05f, 0.9f)] [SerializeField] private float glowRise = 0.3f;
        [SerializeField] private Ease glowFadeEase = Ease.InQuad;

        [Header("Sorting (glass = 1, balls = 0)")]
        [Tooltip("Sparkles draw in front of the glass, like the completion sparkles.")]
        [SerializeField] private int sparkleSortingOrder = 3;
        [Tooltip("The glow draws behind the glass as a soft halo.")]
        [SerializeField] private int glowSortingOrder = -1;

        public float Duration => duration;
        public int SparkleCount => sparkleCount;
        public float FirstBurstShare => firstBurstShare;
        public float SecondBurstAt => secondBurstAt;
        public Vector2 SparkleLifetime => sparkleLifetime;
        public Vector2 SparkleSize => sparkleSize;
        public Vector2 SparkleSpeed => sparkleSpeed;
        public float OutwardSpeed => outwardSpeed;
        public float UpwardDrift => upwardDrift;
        public float Drag => drag;
        public Vector2 SpawnArea => spawnArea;
        public Gradient SparkleColors => sparkleColors;

        public Color GlowColor => glowColor;
        public float GlowIntensity => glowIntensity;
        public Vector2 GlowSize => glowSize;
        public float GlowRise => glowRise;
        public Ease GlowFadeEase => glowFadeEase;

        public int SparkleSortingOrder => sparkleSortingOrder;
        public int GlowSortingOrder => glowSortingOrder;

        // White, light cyan, warm gold: the completion VFX palette.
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
