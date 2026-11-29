using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The Key Ball's bubble bursting once the key is exposed: a soft squeeze (anticipation), a slight swell, then a
    /// fast pop that scatters small transparent droplets while the key is released. Sizes are relative to the ball.
    /// </summary>
    [CreateAssetMenu(fileName = "KeyBubbleBurstSettings", menuName = "Ball Sort/Key Bubble Burst Settings")]
    public sealed class KeyBubbleBurstSettings : ScriptableObject
    {
        [Header("Anticipation")]
        [Tooltip("Short pause after the exposing transfer lands, so the bubble reads as 'noticed'.")]
        [Min(0f)] [SerializeField] private float startDelay = 0.06f;
        [Min(0.01f)] [SerializeField] private float anticipationDuration = 0.16f;
        [Tooltip("Bubble scale at the bottom of the squeeze (slightly below 1).")]
        [Range(0.7f, 1f)] [SerializeField] private float anticipationScale = 0.9f;
        [Tooltip("Squash / stretch during the squeeze: wider than tall by this fraction.")]
        [Range(0f, 0.3f)] [SerializeField] private float squash = 0.08f;
        [SerializeField] private Ease anticipationEase = Ease.InOutSine;

        [Header("Swell and pop")]
        [Tooltip("Bubble scale reached just before it pops.")]
        [Range(1f, 1.6f)] [SerializeField] private float expansion = 1.16f;
        [Min(0.01f)] [SerializeField] private float expansionDuration = 0.1f;
        [SerializeField] private Ease expansionEase = Ease.OutQuad;
        [Tooltip("The pop itself: the bubble flashes larger and vanishes in this time.")]
        [Min(0.01f)] [SerializeField] private float popDuration = 0.07f;
        [Tooltip("Scale of the bubble at the end of the pop.")]
        [Range(1f, 2f)] [SerializeField] private float popScale = 1.35f;

        [Header("Droplets")]
        [Range(0, 24)] [SerializeField] private int fragmentCount = 10;
        [Tooltip("Droplet size relative to the ball diameter.")]
        [Range(0.05f, 0.5f)] [SerializeField] private float fragmentSize = 0.2f;
        [Tooltip("How far around the rim droplets start (1 = on the bubble's edge).")]
        [Range(0f, 1.2f)] [SerializeField] private float fragmentSpread = 0.9f;
        [Tooltip("Largest initial droplet rotation, degrees.")]
        [Range(0f, 360f)] [SerializeField] private float fragmentRotation = 180f;
        [Tooltip("Droplet opacity at the pop.")]
        [Range(0f, 1f)] [SerializeField] private float fragmentOpacity = 0.85f;
        [SerializeField] private FragmentBurstSettings fragments =
            new FragmentBurstSettings(2.4f, new Vector2(0f, 0.6f), 0.5f, 0.6f,
                                      6f, 280f, 0.08f, 0.3f, 0.5f, 0.35f);

        [Header("Key")]
        [Tooltip("The key wiggles this many degrees during the squeeze, as if it wants out.")]
        [Range(0f, 30f)] [SerializeField] private float keyWiggle = 8f;

        public float StartDelay => startDelay;
        public float AnticipationDuration => anticipationDuration;
        public float AnticipationScale => anticipationScale;
        public float Squash => squash;
        public Ease AnticipationEase => anticipationEase;
        public float Expansion => expansion;
        public float ExpansionDuration => expansionDuration;
        public Ease ExpansionEase => expansionEase;
        public float PopDuration => popDuration;
        public float PopScale => popScale;
        public int FragmentCount => fragmentCount;
        public float FragmentSize => fragmentSize;
        public float FragmentSpread => fragmentSpread;
        public float FragmentRotation => fragmentRotation;
        public float FragmentOpacity => fragmentOpacity;
        public FragmentBurstSettings Fragments => fragments;
        public float KeyWiggle => keyWiggle;
    }
}
