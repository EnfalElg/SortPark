using System;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// How a set of fragments flies apart (bubble droplets, lock pieces, cabinet fragments): an outward push from the
    /// burst center plus a shared launch velocity, gravity, spin and a late fade. Distances and speeds are at board
    /// scale 1 (world units, per second). Every fragment varies by <see cref="randomness"/>, so no burst looks symmetric.
    /// </summary>
    [Serializable]
    public sealed class FragmentBurstSettings
    {
        [Tooltip("Outward speed away from the burst center.")]
        [Min(0f)] [SerializeField] private float explosionStrength = 3f;
        [Tooltip("Velocity every fragment starts with on top of the outward push (e.g. a little upward).")]
        [SerializeField] private Vector2 initialVelocity = new Vector2(0f, 1f);
        [Tooltip("Extra random horizontal speed, either way.")]
        [Min(0f)] [SerializeField] private float horizontalSpread = 1.2f;
        [Tooltip("Extra random upward speed.")]
        [Min(0f)] [SerializeField] private float verticalImpulse = 1.5f;
        [Tooltip("Downward acceleration.")]
        [Min(0f)] [SerializeField] private float gravity = 14f;
        [Tooltip("Largest spin, degrees per second (each fragment spins a random amount and direction).")]
        [Min(0f)] [SerializeField] private float rotationSpeed = 360f;
        [Tooltip("Seconds before fragments start fading.")]
        [Min(0f)] [SerializeField] private float fadeDelay = 0.35f;
        [Min(0.01f)] [SerializeField] private float fadeDuration = 0.45f;
        [Tooltip("0 = every fragment identical, 1 = speeds and directions vary a lot.")]
        [Range(0f, 1f)] [SerializeField] private float randomness = 0.45f;
        [Tooltip("Random scale change per fragment (0.2 = 80%..120%).")]
        [Range(0f, 0.6f)] [SerializeField] private float scaleVariation = 0.15f;

        public FragmentBurstSettings() { }

        public FragmentBurstSettings(float explosionStrength, Vector2 initialVelocity, float horizontalSpread, float verticalImpulse,
                                     float gravity, float rotationSpeed, float fadeDelay, float fadeDuration, float randomness,
                                     float scaleVariation)
        {
            this.explosionStrength = explosionStrength;
            this.initialVelocity = initialVelocity;
            this.horizontalSpread = horizontalSpread;
            this.verticalImpulse = verticalImpulse;
            this.gravity = gravity;
            this.rotationSpeed = rotationSpeed;
            this.fadeDelay = fadeDelay;
            this.fadeDuration = fadeDuration;
            this.randomness = randomness;
            this.scaleVariation = scaleVariation;
        }

        public float Duration => fadeDelay + fadeDuration;

        public float ExplosionStrength => explosionStrength;
        public Vector2 InitialVelocity => initialVelocity;
        public float HorizontalSpread => horizontalSpread;
        public float VerticalImpulse => verticalImpulse;
        public float Gravity => gravity;
        public float RotationSpeed => rotationSpeed;
        public float FadeDelay => fadeDelay;
        public float FadeDuration => fadeDuration;
        public float Randomness => randomness;
        public float ScaleVariation => scaleVariation;
    }
}
