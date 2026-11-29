using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Tunable parameters for ball lift / travel / fall / impact / settle animations.
    /// Squash values are the vertical scale factor "s"; horizontal scale is derived to preserve area.
    /// Values below 1 squash, values above 1 stretch.
    /// </summary>
    [CreateAssetMenu(fileName = "TransferAnimationSettings", menuName = "Ball Sort/Transfer Animation Settings")]
    public sealed class TransferAnimationSettings : ScriptableObject
    {
        [Header("Lift (select)")]
        [Min(0.01f)] [SerializeField] private float liftDuration = 0.18f;
        [SerializeField] private Ease liftEase = Ease.OutCubic;
        [Range(1f, 1.5f)] [SerializeField] private float liftStretch = 1.08f;
        [Tooltip("Gap between the bottle mouth and the bottom of the hovering top ball (also the height where flights enter the destination).")]
        [Min(0f)] [SerializeField] private float hoverClearance = 0.25f;
        [Tooltip("Delay between consecutive group balls starting to rise (top first) and returning (bottom first).")]
        [Range(0f, 0.15f)] [SerializeField] private float groupLiftStagger = 0.04f;

        [Header("Selection idle attention (picked-up balls waiting for a destination)")]
        [Tooltip("Gently wiggle the lifted balls when the player waits with a selection.")]
        [SerializeField] private bool idleAttention = true;
        [Tooltip("Seconds without interaction after the pick-up before the first wiggle.")]
        [Min(0.5f)] [SerializeField] private float idleAttentionDelay = 5f;
        [Tooltip("Peak tilt of the wobble, degrees.")]
        [Range(0f, 30f)] [SerializeField] private float idleWobbleAngle = 10f;
        [Min(0.1f)] [SerializeField] private float idleWobbleDuration = 0.6f;
        [Tooltip("Small hop during the wobble, in ball diameters (0 = none).")]
        [Range(0f, 0.5f)] [SerializeField] private float idleBounce = 0.1f;
        [Tooltip("Pause between wiggles while the player keeps waiting.")]
        [Min(0f)] [SerializeField] private float idleRepeatInterval = 2.2f;
        [Tooltip("Each swing is this fraction of the previous one (lower = settles faster).")]
        [Range(0.1f, 0.95f)] [SerializeField] private float idleDamping = 0.5f;
        [SerializeField] private Ease idleEase = Ease.InOutSine;
        [Tooltip("Delay between the balls of a group.")]
        [Range(0f, 0.2f)] [SerializeField] private float idleGroupStagger = 0.05f;

        [Header("Flight (source -> destination, continuous)")]
        [Tooltip("Flight time for a path of 'Flight Reference Length'; scales with sqrt(path length).")]
        [Min(0.01f)] [SerializeField] private float flightBaseDuration = 0.42f;
        [Tooltip("Path length (board scale 1) that takes exactly 'Flight Base Duration'.")]
        [Min(0.01f)] [SerializeField] private float flightReferenceLength = 4f;
        [Tooltip("Speed profile along the path: 1 = constant speed, 2 = constant acceleration from rest. Never slows at the mouth.")]
        [Range(1f, 3f)] [SerializeField] private float flightEasePower = 1.7f;
        [Tooltip("How high the hop climbs: rising control point above the higher of source exit and destination entry (board scale 1).")]
        [Min(0f)] [SerializeField] private float travelArcHeight = 0.25f;
        [Tooltip("How early and gently the hop turns downward into the destination, as a fraction of the horizontal distance. " +
                 "0 = late sharp hook at the mouth; 0.35 = smooth drop-in with a slightly higher arc.")]
        [Range(0f, 0.8f)] [SerializeField] private float flightEntrySteepness = 0.35f;
        [Tooltip("Narrowest a steep hop may be (board scale 1). A pour between bottles closer horizontally than this, e.g. " +
                 "stacked in one column, bows sideways by the difference so a group can fly together without balls passing " +
                 "through each other. Hops between bottles of one row are unaffected. 0 = never bow.")]
        [Min(0f)] [SerializeField] private float minHopWidth = 2.1f;

        [Header("Fall (returns to the source + stretch)")]
        [Tooltip("Fall duration when dropping exactly 'Fall Reference Distance'. Scales with sqrt(distance), like gravity.")]
        [Min(0.01f)] [SerializeField] private float fallBaseDuration = 0.22f;
        [Min(0.01f)] [SerializeField] private float fallReferenceDistance = 3f;
        [SerializeField] private Ease fallEase = Ease.InQuad;
        [Tooltip("Peak vertical stretch while falling (flights stretch with their vertical speed).")]
        [Range(1f, 1.6f)] [SerializeField] private float fallStretch = 1.22f;

        [Header("Impact (Stage C - squash)")]
        [Range(0.4f, 1f)] [SerializeField] private float impactSquash = 0.72f;
        [Min(0.01f)] [SerializeField] private float impactDuration = 0.06f;

        [Header("Rebound + Settle (Stage E)")]
        [Range(1f, 1.4f)] [SerializeField] private float reboundStretch = 1.10f;
        [Min(0f)] [SerializeField] private float reboundHeight = 0.08f;
        [Min(0.01f)] [SerializeField] private float reboundDuration = 0.10f;
        [Min(0.01f)] [SerializeField] private float settleFallDuration = 0.08f;
        [Range(0.6f, 1f)] [SerializeField] private float settleSquash = 0.93f;
        [Min(0.01f)] [SerializeField] private float settleSquashDuration = 0.05f;
        [Min(0.01f)] [SerializeField] private float recoverDuration = 0.16f;
        [SerializeField] private Ease recoverEase = Ease.OutBack;

        [Header("Lower Ball Reaction (Stage D)")]
        [Tooltip("Offset from the landing ball's impact moment. Positive = the reaction starts slightly later.")]
        [Range(-0.05f, 0.2f)] [SerializeField] private float reactionDelay = 0.015f;
        [Range(0.6f, 1f)] [SerializeField] private float reactionSquash = 0.88f;
        [Min(0.01f)] [SerializeField] private float reactionSquashDuration = 0.06f;
        [Min(0.01f)] [SerializeField] private float reactionRecoverDuration = 0.16f;
        [SerializeField] private Ease reactionRecoverEase = Ease.OutBack;
        [Tooltip("How far (0..1) the landing ball follows the lower ball's compression to keep visual contact.")]
        [Range(0f, 1f)] [SerializeField] private float contactFollow = 1f;
        [Tooltip("Strength multiplier per ball further down the stack (0.5 = each lower ball reacts half as much).")]
        [Range(0f, 1f)] [SerializeField] private float reactionFalloff = 0.55f;
        [Tooltip("Extra delay per ball as the reaction travels down the stack.")]
        [Range(0f, 0.15f)] [SerializeField] private float reactionPropagationDelay = 0.03f;
        [Tooltip("How many balls below the impact react (0 = none).")]
        [Range(0, 8)] [SerializeField] private int reactionMaxDepth = 3;

        [Header("Group Transfer")]
        [Tooltip("Minimum time between consecutive balls leaving the source. Departures are pushed later only when the trajectories would come too close.")]
        [Range(0f, 0.3f)] [SerializeField] private float groupTransferStagger = 0.06f;
        [Tooltip("Minimum center distance between flying balls, in ball diameters (1 = touching).")]
        [Range(0.8f, 2f)] [SerializeField] private float groupMinSeparation = 1.05f;

        [Header("Partial Transfer")]
        [Tooltip("Hop height (board scale 1) of the first ball that doesn't fit before it settles back.")]
        [Min(0f)] [SerializeField] private float partialHopHeight = 0.3f;
        [Min(0.01f)] [SerializeField] private float partialHopDuration = 0.14f;

        [Header("Undo (reverse transfer)")]
        [Tooltip("Playback speed of the undo flight relative to a normal transfer (same curved path, landing and reactions).")]
        [Range(1f, 3f)] [SerializeField] private float undoSpeed = 1.35f;
        [Tooltip("Minimum delay between consecutive departures of an undone group, before the speed-up (s).")]
        [Range(0f, 0.3f)] [SerializeField] private float undoStagger = 0.05f;
        [Tooltip("Arc height (board scale 1) added above the higher of the two mouths. Lower than a transfer reads as 'rewind'.")]
        [Min(0f)] [SerializeField] private float undoArcHeight = 0.18f;

        public float LiftDuration => liftDuration;
        public Ease LiftEase => liftEase;
        public float LiftStretch => liftStretch;
        public float HoverClearance => hoverClearance;
        public float GroupLiftStagger => groupLiftStagger;

        public float FlightBaseDuration => flightBaseDuration;
        public float FlightReferenceLength => flightReferenceLength;
        public float FlightEasePower => flightEasePower;
        public float TravelArcHeight => travelArcHeight;
        public float FlightEntrySteepness => flightEntrySteepness;
        public float MinHopWidth => minHopWidth;

        public float FallBaseDuration => fallBaseDuration;
        public float FallReferenceDistance => fallReferenceDistance;
        public Ease FallEase => fallEase;
        public float FallStretch => fallStretch;

        public float ImpactSquash => impactSquash;
        public float ImpactDuration => impactDuration;

        public float ReboundStretch => reboundStretch;
        public float ReboundHeight => reboundHeight;
        public float ReboundDuration => reboundDuration;
        public float SettleFallDuration => settleFallDuration;
        public float SettleSquash => settleSquash;
        public float SettleSquashDuration => settleSquashDuration;
        public float RecoverDuration => recoverDuration;
        public Ease RecoverEase => recoverEase;

        public float ReactionDelay => reactionDelay;
        public float ReactionSquash => reactionSquash;
        public float ReactionSquashDuration => reactionSquashDuration;
        public float ReactionRecoverDuration => reactionRecoverDuration;
        public Ease ReactionRecoverEase => reactionRecoverEase;
        public float ContactFollow => contactFollow;
        public float ReactionFalloff => reactionFalloff;
        public float ReactionPropagationDelay => reactionPropagationDelay;
        public int ReactionMaxDepth => reactionMaxDepth;

        public float GroupTransferStagger => groupTransferStagger;
        public float GroupMinSeparation => groupMinSeparation;

        public float PartialHopHeight => partialHopHeight;

        public bool IdleAttention => idleAttention;
        public float IdleAttentionDelay => idleAttentionDelay;
        public float IdleWobbleAngle => idleWobbleAngle;
        public float IdleWobbleDuration => idleWobbleDuration;
        public float IdleBounce => idleBounce;
        public float IdleRepeatInterval => idleRepeatInterval;
        public float IdleDamping => idleDamping;
        public Ease IdleEase => idleEase;
        public float IdleGroupStagger => idleGroupStagger;
        public float PartialHopDuration => partialHopDuration;

        public float UndoSpeed => undoSpeed;
        public float UndoStagger => undoStagger;
        public float UndoArcHeight => undoArcHeight;
    }
}
