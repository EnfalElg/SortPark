using System;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Tuning for the sliding lid (<see cref="SlidingLidAnimator"/>): two lid halves that retract sideways into the
    /// gold rim. Distances are relative to the lid's travel (the slide that hides a lid completely behind the rim),
    /// so the same settings work at any lid size or board scale. Purely visual; when a lid opens is decided elsewhere.
    /// </summary>
    [CreateAssetMenu(fileName = "SlidingLidSettings", menuName = "Ball Sort/Sliding Lid Settings")]
    public sealed class SlidingLidSettings : ScriptableObject
    {
        /// <summary>One direction of the slide: anticipation, main move, settle.</summary>
        [Serializable]
        public sealed class Motion
        {
            [Tooltip("Short move against the slide direction before the main move (seconds). Only played from rest. 0 disables it.")]
            [Min(0f)] [SerializeField] private float anticipationDuration;
            [Tooltip("Anticipation distance as a fraction of the travel. Keep it tiny: the halves press into each other at the seam.")]
            [Range(0f, 0.05f)] [SerializeField] private float anticipationDistance;
            [SerializeField] private Ease anticipationEase = Ease.OutSine;

            [Tooltip("Duration of the full slide (seconds). Opening/closing speed.")]
            [Min(0.01f)] [SerializeField] private float duration = 0.3f;
            [SerializeField] private Ease ease = Ease.InOutCubic;
            [Tooltip("Ease used when this slide interrupts the opposite one and turns the lids around mid-way.")]
            [SerializeField] private Ease reversalEase = Ease.InOutSine;

            [Tooltip("How far the slide continues past its end before settling back, as a fraction of the travel. 0 disables the settle.")]
            [Range(0f, 0.1f)] [SerializeField] private float overshoot;
            [Tooltip("Settle duration (seconds). 0 disables the settle.")]
            [Min(0f)] [SerializeField] private float settleDuration;
            [SerializeField] private Ease settleEase = Ease.OutSine;

            public Motion() { }

            public Motion(float anticipationDuration, float anticipationDistance, float duration, Ease ease, float overshoot, float settleDuration)
            {
                this.anticipationDuration = anticipationDuration;
                this.anticipationDistance = anticipationDistance;
                this.duration = duration;
                this.ease = ease;
                this.overshoot = overshoot;
                this.settleDuration = settleDuration;
            }

            public SlideProfile Profile => new SlideProfile(anticipationDuration, anticipationDistance, duration, overshoot, settleDuration);

            public Ease EaseFor(SlideStepKind kind)
            {
                switch (kind)
                {
                    case SlideStepKind.Anticipation: return anticipationEase;
                    case SlideStepKind.Reversal: return reversalEase;
                    case SlideStepKind.Settle: return settleEase;
                    default: return ease;
                }
            }
        }

        [Header("Travel")]
        [Tooltip("How far each lid slides, relative to the distance that hides it completely behind the rim (1 = just hidden). " +
                 "Values above 1 only make the visible part of the slide faster.")]
        [Range(1f, 1.5f)] [SerializeField] private float travel = 1f;

        [Header("Opening")]
        [Tooltip("A tiny inward press, a smooth outward acceleration, a soft deceleration while the halves tuck into the rim.")]
        [SerializeField] private Motion opening = new Motion(0.06f, 0.012f, 0.32f, Ease.InOutCubic, 0.03f, 0.05f);

        [Header("Closing")]
        [Tooltip("The halves come out of the rim already moving and decelerate into an exact meeting at the center.")]
        [SerializeField] private Motion closing = new Motion(0f, 0f, 0.3f, Ease.OutCubic, 0f, 0f);

        public float Travel => travel;
        public Motion Opening => opening;
        public Motion Closing => closing;
    }
}
