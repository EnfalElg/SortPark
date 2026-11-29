using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The released key's flight to its cabinet's lock: a soft rise out of the burst bubble, a curved arc toward the
    /// lock with a gentle spin that ends upright, an approach that slows down, then a short insertion with an impact.
    /// Distances are in ball diameters, so the flight looks the same at every board scale.
    /// </summary>
    [CreateAssetMenu(fileName = "KeyFlightSettings", menuName = "Ball Sort/Key Flight Settings")]
    public sealed class KeyFlightSettings : ScriptableObject
    {
        [Header("Release")]
        [Tooltip("How far the key rises out of the bubble before turning toward the lock (ball diameters).")]
        [Min(0f)] [SerializeField] private float initialRise = 0.9f;
        [Min(0.01f)] [SerializeField] private float riseDuration = 0.2f;
        [SerializeField] private Ease riseEase = Ease.OutSine;
        [Tooltip("The key grows a little as it leaves the bubble (relative to its size inside it).")]
        [Range(1f, 2f)] [SerializeField] private float releaseScale = 1.25f;

        [Header("Flight")]
        [Min(0.05f)] [SerializeField] private float flightDuration = 0.72f;
        [Tooltip("How far the arc bulges away from the straight line, upward or to the side (ball diameters).")]
        [Min(0f)] [SerializeField] private float arcHeight = 1.8f;
        [Tooltip("Extra bulge growing with the flight distance, as a fraction of it (longer flights curve more).")]
        [Range(0f, 0.6f)] [SerializeField] private float curvature = 0.16f;
        [Tooltip("Extra spin during the flight, degrees; rounded to whole turns so the key always ends aligned with the lock.")]
        [SerializeField] private float rotationAmount = 360f;
        [Tooltip("Speed along the arc: eases in after the rise and slows down before the lock.")]
        [SerializeField] private Ease movementEase = Ease.InOutSine;
        [Tooltip("Rotation that stands the key artwork upright with its bit pointing down into the keyhole, degrees.")]
        [SerializeField] private float alignedAngle = 45f;
        [Tooltip("Key height when it reaches the lock, relative to the lock's height.")]
        [Range(0.2f, 1.5f)] [SerializeField] private float sizeAtLock = 0.72f;

        [Header("Insertion")]
        [Tooltip("Pause just above the lock while the key settles into alignment.")]
        [Min(0f)] [SerializeField] private float alignDuration = 0.1f;
        [Tooltip("Height above the lock center where the insertion starts (ball diameters).")]
        [Min(0f)] [SerializeField] private float approachHeight = 0.35f;
        [Min(0.01f)] [SerializeField] private float insertDuration = 0.09f;
        [SerializeField] private Ease insertEase = Ease.InCubic;
        [Tooltip("Squash on impact (key scale along its length).")]
        [Range(0.5f, 1f)] [SerializeField] private float impactScale = 0.82f;
        [Min(0.01f)] [SerializeField] private float vanishDuration = 0.12f;

        [Header("Rendering")]
        [Tooltip("Sorting order of the flying key: above bottles, balls, cabinets and their effects.")]
        [SerializeField] private int sortingOrder = 40;

        public float InitialRise => initialRise;
        public float RiseDuration => riseDuration;
        public Ease RiseEase => riseEase;
        public float ReleaseScale => releaseScale;
        public float FlightDuration => flightDuration;
        public float ArcHeight => arcHeight;
        public float Curvature => curvature;
        public float RotationAmount => rotationAmount;
        public float AlignedAngle => alignedAngle;
        public Ease MovementEase => movementEase;
        public float SizeAtLock => sizeAtLock;
        public float AlignDuration => alignDuration;
        public float ApproachHeight => approachHeight;
        public float InsertDuration => insertDuration;
        public Ease InsertEase => insertEase;
        public float ImpactScale => impactScale;
        public float VanishDuration => vanishDuration;
        public int SortingOrder => sortingOrder;
    }
}
