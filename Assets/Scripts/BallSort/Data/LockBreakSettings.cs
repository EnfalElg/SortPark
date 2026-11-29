using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>The lock's reaction when the key arrives: a punchy pulse and shake, a brief flash, then it breaks apart.</summary>
    [CreateAssetMenu(fileName = "LockBreakSettings", menuName = "Ball Sort/Lock Break Settings")]
    public sealed class LockBreakSettings : ScriptableObject
    {
        [Header("Impact")]
        [Range(1f, 1.6f)] [SerializeField] private float pulseScale = 1.2f;
        [Min(0.01f)] [SerializeField] private float pulseDuration = 0.16f;
        [SerializeField] private Ease pulseEase = Ease.OutQuad;
        [Tooltip("Rotation shake on impact, degrees.")]
        [Range(0f, 30f)] [SerializeField] private float shakeAngle = 9f;
        [Range(1, 12)] [SerializeField] private int shakeVibrato = 6;

        [Header("Flash")]
        [SerializeField] private Color flashColor = new Color(1f, 0.96f, 0.8f, 1f);
        [Range(0f, 1f)] [SerializeField] private float flashOpacity = 0.9f;
        [Tooltip("Flash size relative to the lock.")]
        [Range(0.5f, 4f)] [SerializeField] private float flashSize = 2.1f;
        [Min(0.01f)] [SerializeField] private float flashDuration = 0.26f;

        [Header("Break")]
        [Tooltip("Time from the key's impact until the lock splits.")]
        [Min(0f)] [SerializeField] private float breakDelay = 0.12f;
        [SerializeField] private FragmentBurstSettings pieces =
            new FragmentBurstSettings(2.6f, new Vector2(0f, 1.6f), 1f, 1.2f,
                                      11f, 420f, 0.35f, 0.4f, 0.4f, 0.08f);

        public float PulseScale => pulseScale;
        public float PulseDuration => pulseDuration;
        public Ease PulseEase => pulseEase;
        public float ShakeAngle => shakeAngle;
        public int ShakeVibrato => shakeVibrato;
        public Color FlashColor => flashColor;
        public float FlashOpacity => flashOpacity;
        public float FlashSize => flashSize;
        public float FlashDuration => flashDuration;
        public float BreakDelay => breakDelay;
        public FragmentBurstSettings Pieces => pieces;
    }
}
