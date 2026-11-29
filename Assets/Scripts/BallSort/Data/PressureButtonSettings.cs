using DG.Tweening;
using UnityEngine;
using UnityEngine.Serialization;

namespace BallSort
{
    /// <summary>
    /// Look and feel of the Pressure Button assembly: how the platform artwork in Assets/Sprites/DugmeliBlocker is sliced
    /// and where a ball rests on it, the sorting of the assembly's layers (read by Tools ▸ Ball Sort ▸ Rebuild Pressure
    /// Button, which bakes them into the prefab), and the press / release, connection light and lid timing (runtime).
    /// Every part's placement is the artwork's own (the PNGs share one canvas); nothing here moves or stretches a part.
    ///
    /// Artwork values are source pixels on the shared 2480 x 3508 canvas, origin top-left. Press distances are in ball
    /// diameters, so they follow the board scale. The lid itself keeps the SlidingLid prefab's own settings.
    /// </summary>
    [CreateAssetMenu(fileName = "PressureButtonSettings", menuName = "Ball Sort/Pressure Button Settings")]
    public sealed class PressureButtonSettings : ScriptableObject
    {
        [Header("Artwork (source pixels, origin top-left; rebuild the prefab after editing)")]
        [Tooltip("Rows of Untitled_Artwork-5 that are the platform disc (from its top to this row) and the spring (from this row down).")]
        [SerializeField] private int platformBottomRow = 2318;
        [SerializeField] private int springTopRow = 2300;
        [Tooltip("Where the bottom of a ball touches the raised platform's top surface.")]
        [SerializeField] private float platformSurfaceRow = 2205f;

        [Header("Sorting (balls are 0, bottle glass is 1, the SlidingLid group is 2)")]
        [Tooltip("Back of both gold cups and their floors (Untitled_Artwork-1 and -3): behind the balls.")]
        [FormerlySerializedAs("cupFloorOrder")] [SerializeField] private int backOrder = -3;
        [SerializeField] private int springOrder = -2;
        [SerializeField] private int platformOrder = -1;
        [Tooltip("Both glass tubes (Untitled_Artwork-2 and -4): in front of the balls, like every bottle's glass.")]
        [SerializeField] private int tubeOrder = 1;
        [Tooltip("The shared base with both cup front rims and the bridge (Untitled_Artwork-6): in front of the balls' feet and both tubes' bottoms.")]
        [SerializeField] private int baseOrder = 3;
        [SerializeField] private int glowOrder = 4;

        [Header("Press (a ball landed on the button)")]
        [Tooltip("How far the platform sinks under a ball, in ball diameters.")]
        [Range(0.02f, 0.4f)] [SerializeField] private float pressDistance = 0.15f;
        [Min(0.01f)] [SerializeField] private float pressDuration = 0.14f;
        [SerializeField] private Ease pressEase = Ease.OutQuad;
        [Tooltip("Extra sink past the pressed position, as a fraction of the press distance.")]
        [Range(0f, 1f)] [SerializeField] private float pressOvershoot = 0.35f;
        [Tooltip("Spring back up from the overshoot, small bounce included, to rest exactly pressed.")]
        [Min(0.01f)] [SerializeField] private float pressSettleDuration = 0.26f;
        [SerializeField] private Ease pressSettleEase = Ease.OutBack;
        [Tooltip("The ball's squash as the platform gives way under it (1 = none).")]
        [Range(0.8f, 1f)] [SerializeField] private float ballSquash = 0.93f;

        [Header("Release (the ball was moved off the button)")]
        [Tooltip("After the move is committed (the ball is already lifted off the platform).")]
        [Min(0f)] [SerializeField] private float releaseDelay = 0.05f;
        [Min(0.01f)] [SerializeField] private float releaseDuration = 0.16f;
        [SerializeField] private Ease releaseEase = Ease.OutCubic;
        [Tooltip("Rise past the raised position, as a fraction of the press distance.")]
        [Range(0f, 1f)] [SerializeField] private float releaseOvershoot = 0.3f;
        [Min(0.01f)] [SerializeField] private float releaseSettleDuration = 0.24f;
        [SerializeField] private Ease releaseSettleEase = Ease.OutBack;

        [Header("Connection light")]
        [Tooltip("The active light: the bridge's glow and indicator, and the controlled bottle's SlidingLid light (tinted for this mechanic only).")]
        [SerializeField] private Color lightColor = Color.white;
        [Tooltip("Peak opacity of the glow along the connection.")]
        [Range(0f, 1f)] [SerializeField] private float glowIntensity = 0.8f;
        [Tooltip("The indicator while the button is inactive (empty, or its ball lifted): a dim grey dot.")]
        [SerializeField] private Color inactiveColor = new Color(0.62f, 0.63f, 0.68f, 1f);
        [Range(0f, 1f)] [SerializeField] private float inactiveIntensity = 0.55f;
        [Min(0.01f)] [SerializeField] private float glowFadeIn = 0.22f;
        [Min(0.01f)] [SerializeField] private float glowFadeOut = 0.2f;
        [Tooltip("Idle pulse while active: the glow breathes between this fraction of its intensity and full.")]
        [Range(0f, 1f)] [SerializeField] private float pulseMinimum = 0.65f;
        [Tooltip("One full breath of the idle pulse.")]
        [Min(0.1f)] [SerializeField] private float pulseDuration = 1.4f;
        [Tooltip("The center indicator grows by this much at the peak of a breath.")]
        [Range(1f, 1.5f)] [SerializeField] private float indicatorPulseScale = 1.12f;

        [Header("Timing of the whole mechanism")]
        [Tooltip("Seconds after the press starts when the light comes on (the platform is near the bottom by then).")]
        [Min(0f)] [SerializeField] private float lightOnDelay = 0.1f;
        [Tooltip("Seconds after the light comes on when the controlled bottle's lid starts opening.")]
        [Min(0f)] [SerializeField] private float lidOpenDelay = 0.06f;
        [Tooltip("Seconds after the release starts when the light goes off.")]
        [Min(0f)] [SerializeField] private float lightOffDelay = 0.04f;
        [Tooltip("Seconds after the light goes off when the lid starts closing (unless balls still pass through it).")]
        [Min(0f)] [SerializeField] private float lidCloseDelay = 0.04f;

        public int PlatformBottomRow => platformBottomRow;
        public int SpringTopRow => springTopRow;
        public float PlatformSurfaceRow => platformSurfaceRow;

        public int BackOrder => backOrder;
        public int SpringOrder => springOrder;
        public int PlatformOrder => platformOrder;
        public int TubeOrder => tubeOrder;
        public int BaseOrder => baseOrder;
        public int GlowOrder => glowOrder;

        public float PressDistance => pressDistance;
        public float PressDuration => pressDuration;
        public Ease PressEase => pressEase;
        public float PressOvershoot => pressOvershoot;
        public float PressSettleDuration => pressSettleDuration;
        public Ease PressSettleEase => pressSettleEase;
        public float BallSquash => ballSquash;

        /// <summary>
        /// The spring has no separate setting: its top always follows the platform's underside (it compresses by exactly
        /// the platform's travel), so the two can never come apart. Press distance and overshoot set how much it squeezes.
        /// </summary>

        public float ReleaseDelay => releaseDelay;
        public float ReleaseDuration => releaseDuration;
        public Ease ReleaseEase => releaseEase;
        public float ReleaseOvershoot => releaseOvershoot;
        public float ReleaseSettleDuration => releaseSettleDuration;
        public Ease ReleaseSettleEase => releaseSettleEase;

        public Color LightColor => lightColor;
        public float GlowIntensity => glowIntensity;
        public Color InactiveColor => inactiveColor;
        public float InactiveIntensity => inactiveIntensity;
        public float GlowFadeIn => glowFadeIn;
        public float GlowFadeOut => glowFadeOut;
        public float PulseMinimum => pulseMinimum;
        public float PulseDuration => pulseDuration;
        public float IndicatorPulseScale => indicatorPulseScale;

        public float LightOnDelay => lightOnDelay;
        public float LidOpenDelay => lidOpenDelay;
        public float LightOffDelay => lightOffDelay;
        public float LidCloseDelay => lidCloseDelay;

        /// <summary>From the start of a press until the platform rests exactly pressed.</summary>
        public float PressTotal => pressDuration + pressSettleDuration;
    }
}
