using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Tuning for the light beam of a sliding lid (<see cref="SlidingLidLight"/>): a soft glow inside the opening and
    /// a feathered beam rising from it. Sizes are relative to the opening width, so one asset fits every lid size and
    /// board scale. Appearance follows the lid's openness (0 = closed, 1 = open); only the idle breathing is timed.
    /// </summary>
    [CreateAssetMenu(fileName = "SlidingLidLightSettings", menuName = "Ball Sort/Sliding Lid Light Settings")]
    public sealed class SlidingLidLightSettings : ScriptableObject
    {
        [Tooltip("Light color until SetColor is called. Every layer is tinted with it.")]
        [SerializeField] private Color defaultColor = Color.white;

        [Header("Beam shape (opening widths)")]
        [Tooltip("Height of the fully grown beam above its base.")]
        [Min(0.1f)] [SerializeField] private float beamHeight = 2f;
        [Tooltip("Width at the base (narrower than the top).")]
        [Min(0.05f)] [SerializeField] private float beamBottomWidth = 0.7f;
        [Tooltip("Width at the top.")]
        [Min(0.05f)] [SerializeField] private float beamTopWidth = 1.6f;
        [Tooltip("Base height relative to the opening center. Slightly negative: the base starts inside the bottle, behind the front rim.")]
        [Range(-0.3f, 0.3f)] [SerializeField] private float beamBaseOffset = -0.06f;
        [Tooltip("Feathering of the beam's sides (0 = crisp, 1 = very soft).")]
        [Range(0.1f, 1f)] [SerializeField] private float edgeSoftness = 0.9f;
        [Tooltip("Faint vertical light streaks inside the beam (0 = none).")]
        [Range(0f, 0.4f)] [SerializeField] private float streaks = 0.15f;

        [Header("Beam opacity")]
        [Tooltip("Peak opacity of the wide, soft outer beam.")]
        [Range(0f, 1f)] [SerializeField] private float beamOpacity = 0.3f;
        [Tooltip("Peak opacity of the brighter inner core.")]
        [Range(0f, 1f)] [SerializeField] private float coreOpacity = 0.4f;
        [Tooltip("Core width relative to the beam width.")]
        [Range(0.1f, 1f)] [SerializeField] private float coreWidth = 0.45f;

        [Header("Mouth glow (opening widths)")]
        [Tooltip("Glow ellipse size (X = width, Y = height) around the opening center.")]
        [SerializeField] private Vector2 glowSize = new Vector2(1.25f, 0.55f);
        [Range(0f, 1f)] [SerializeField] private float glowOpacity = 0.5f;

        [Header("Emergence (lid openness 0..1)")]
        [Tooltip("Openness where the glow starts / reaches full strength.")]
        [SerializeField] private Vector2 glowRange = new Vector2(0f, 0.35f);
        [Tooltip("Openness where the beam starts / reaches its full size and opacity.")]
        [SerializeField] private Vector2 beamRange = new Vector2(0.08f, 0.85f);
        [Tooltip("Beam height when it starts emerging, relative to the full height.")]
        [Range(0f, 1f)] [SerializeField] private float startHeight = 0.2f;
        [Tooltip("Beam width when it starts emerging, relative to the full width.")]
        [Range(0f, 1f)] [SerializeField] private float startWidth = 0.7f;
        [Tooltip("Curve of the emergence while the lid opens.")]
        [SerializeField] private Ease growthEase = Ease.OutSine;
        [Tooltip("Curve of the retraction while the lid closes.")]
        [SerializeField] private Ease fadeEase = Ease.InQuad;
        [Tooltip("When the lid reverses mid-slide, the light blends between the two curves over this time (seconds).")]
        [Min(0f)] [SerializeField] private float reversalBlend = 0.12f;

        [Header("Idle breathing (while open)")]
        [SerializeField] private bool idlePulse = true;
        [Tooltip("One full breath (seconds).")]
        [Min(0.2f)] [SerializeField] private float pulseDuration = 2.6f;
        [Tooltip("Beam opacity variation (fraction of the opacity).")]
        [Range(0f, 0.5f)] [SerializeField] private float pulseIntensity = 0.12f;
        [Tooltip("Glow opacity variation (fraction of the opacity).")]
        [Range(0f, 0.5f)] [SerializeField] private float pulseGlowIntensity = 0.18f;
        [Tooltip("Beam width variation (fraction of the width).")]
        [Range(0f, 0.2f)] [SerializeField] private float pulseWidth = 0.03f;

        public Color DefaultColor => defaultColor;
        public float BeamHeight => beamHeight;
        public float BeamBottomWidth => beamBottomWidth;
        public float BeamTopWidth => beamTopWidth;
        public float BeamBaseOffset => beamBaseOffset;
        public float EdgeSoftness => edgeSoftness;
        public float Streaks => streaks;
        public float BeamOpacity => beamOpacity;
        public float CoreOpacity => coreOpacity;
        public float CoreWidth => coreWidth;
        public Vector2 GlowSize => glowSize;
        public float GlowOpacity => glowOpacity;
        public Vector2 GlowRange => glowRange;
        public Vector2 BeamRange => beamRange;
        public float StartHeight => startHeight;
        public float StartWidth => startWidth;
        public Ease GrowthEase => growthEase;
        public Ease FadeEase => fadeEase;
        public float ReversalBlend => reversalBlend;
        public bool IdlePulse => idlePulse;
        public float PulseDuration => pulseDuration;
        public float PulseIntensity => pulseIntensity;
        public float PulseGlowIntensity => pulseGlowIntensity;
        public float PulseWidth => pulseWidth;
    }
}
