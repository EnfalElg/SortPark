using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The Key Ball's look on top of its <see cref="BallView"/>: the transparent bubble (the ball sprite) with the
    /// colored key centered inside, and the burst played once the key is exposed. Visual only: the model has already
    /// consumed the key (<see cref="Board.ActivateExposedKeys"/>).
    ///
    /// Burst: a soft squeeze while the key wiggles, a slight swell, then a fast pop that scatters droplets of the
    /// bubble; at the pop the key is handed over (<see cref="Released"/> pose) to the flying key and this ball hides.
    ///
    /// Hierarchy (KeyBall prefab, built by Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet):
    ///   KeyBall           - BallView + this
    ///   └─ DeformPivot
    ///      └─ Sprite      - bubble (BallView's renderer)
    ///         └─ Key      - the key, sized and centered inside the bubble
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BallView))]
    public sealed class KeyBallView : MonoBehaviour
    {
        // In front of the bottle glass (1) and the balls (0) while the droplets fly out of the mouth.
        private const int DropletSortingOrder = 7;

        /// <summary>Where the key is at the pop, in world space, for the flight to start from.</summary>
        public readonly struct Released
        {
            public Sprite Sprite { get; }
            public Vector3 Position { get; }
            public float Angle { get; }
            public float Scale { get; }

            public Released(Sprite sprite, Vector3 position, float angle, float scale)
            {
                Sprite = sprite;
                Position = position;
                Angle = angle;
                Scale = scale;
            }
        }

        [SerializeField] private SpriteRenderer bubble;
        [SerializeField] private SpriteRenderer key;
        [Tooltip("The key's longest side relative to the bubble's diameter.")]
        [Range(0.3f, 0.95f)] [SerializeField] private float keySize = 0.62f;

        private BallView ball;
        private Sequence burst;

        public SpriteRenderer Bubble => bubble;
        public SpriteRenderer Key => key;
        public bool IsBursting => burst != null;

        private void Awake() => ball = GetComponent<BallView>();

        private void OnDisable() => KillBurst();

        /// <summary>Shows <paramref name="keySprite"/> (the variant's key) inside the bubble.</summary>
        public void ShowKey(Sprite keySprite)
        {
            if (bubble == null || key == null)
            {
                Debug.LogError($"{name}: KeyBallView needs its bubble and key renderers. Run Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.", this);
                return;
            }
            key.sprite = keySprite;
            LayoutKey();
            ResetVisual();
        }

        /// <summary>Back to an intact Key Ball at rest (restart, resync): stops a burst without callbacks.</summary>
        public void ResetVisual()
        {
            KillBurst();
            if (ball == null) ball = GetComponent<BallView>();
            ball.ApplyAppearance(); // bubble transform, color and visibility at rest
            if (key == null) return;
            key.enabled = true;
            key.color = Color.white;
            LayoutKey();
        }

        /// <summary>
        /// Plays the burst. <paramref name="onReleased"/> runs at the pop with the key's pose (this view stops drawing
        /// the key then); <paramref name="onComplete"/> runs once the bubble is gone. Droplets fly on
        /// <paramref name="droplets"/>; <paramref name="distanceScale"/> is the board scale.
        /// </summary>
        public void PlayBurst(KeyBubbleBurstSettings settings, FragmentBurst droplets, float distanceScale,
                              Action<Released> onReleased, Action onComplete)
        {
            KillBurst();
            if (settings == null || bubble == null || key == null)
            {
                onReleased?.Invoke(CurrentPose());
                if (key != null) key.enabled = false;
                onComplete?.Invoke();
                return;
            }

            Transform bubbleTransform = bubble.transform;
            Vector3 rest = bubbleTransform.localScale;
            Transform keyTransform = key.transform;
            float keyAngle = keyTransform.localEulerAngles.z;

            float anticipation = settings.AnticipationDuration;
            float squeezeX = settings.AnticipationScale * (1f + settings.Squash);
            float squeezeY = settings.AnticipationScale * (1f - settings.Squash);
            float swell = settings.Expansion;

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.AppendInterval(settings.StartDelay);

            // 1. A soft squeeze, wider than tall, while the key wiggles as if it wants out.
            seq.Append(bubbleTransform.DOScale(Vector3.Scale(rest, new Vector3(squeezeX, squeezeY, 1f)), anticipation)
                                      .SetEase(settings.AnticipationEase));
            if (settings.KeyWiggle > 0f)
            {
                Sequence wiggle = DOTween.Sequence();
                wiggle.Append(keyTransform.DOLocalRotate(new Vector3(0f, 0f, keyAngle + settings.KeyWiggle), anticipation * 0.4f).SetEase(Ease.OutSine));
                wiggle.Append(keyTransform.DOLocalRotate(new Vector3(0f, 0f, keyAngle - settings.KeyWiggle * 0.6f), anticipation * 0.35f).SetEase(Ease.InOutSine));
                wiggle.Append(keyTransform.DOLocalRotate(new Vector3(0f, 0f, keyAngle), anticipation * 0.25f).SetEase(Ease.InSine));
                seq.Join(wiggle);
            }

            // 2. Swell, slightly taller than wide (the rebound of the squeeze).
            seq.Append(bubbleTransform.DOScale(Vector3.Scale(rest, new Vector3(swell * (1f - settings.Squash * 0.5f), swell * (1f + settings.Squash * 0.5f), 1f)),
                                               settings.ExpansionDuration).SetEase(settings.ExpansionEase));

            // 3. Pop: droplets fly, the key is released, the bubble flashes larger and vanishes.
            seq.AppendCallback(() =>
            {
                SpawnDroplets(settings, droplets, distanceScale);
                Released pose = CurrentPose();
                key.enabled = false;
                onReleased?.Invoke(pose);
            });
            seq.Append(bubbleTransform.DOScale(rest * settings.PopScale, settings.PopDuration).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => bubble.color.a, a => SetBubbleAlpha(a), 0f, settings.PopDuration).SetEase(Ease.OutQuad));
            seq.OnComplete(() =>
            {
                burst = null;
                bubble.enabled = false;
                onComplete?.Invoke();
            });
            burst = seq;
        }

        private Released CurrentPose()
        {
            Transform t = key != null ? key.transform : transform;
            float scale = key != null ? Mathf.Abs(t.lossyScale.y) : 1f;
            return new Released(key != null ? key.sprite : null, t.position, t.eulerAngles.z, scale);
        }

        private void SpawnDroplets(KeyBubbleBurstSettings settings, FragmentBurst droplets, float distanceScale)
        {
            if (droplets == null || settings.FragmentCount <= 0 || bubble.sprite == null) return;

            Bounds bounds = bubble.bounds;
            Vector3 center = bounds.center;
            float radius = Mathf.Max(bounds.extents.x, bounds.extents.y);
            float dropletScale = radius * 2f * settings.FragmentSize / Mathf.Max(bubble.sprite.bounds.size.x, 0.0001f);
            var pieces = new List<FragmentBurst.Piece>(settings.FragmentCount);
            for (int i = 0; i < settings.FragmentCount; i++)
            {
                // Evenly around the rim, nudged so the ring doesn't look mechanical.
                float angle = (i + 0.37f * (i % 3)) / settings.FragmentCount * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius * settings.FragmentSpread;
                float rotation = (i % 2 == 0 ? 1f : -1f) * settings.FragmentRotation * ((i * 0.618f) % 1f);
                pieces.Add(new FragmentBurst.Piece(bubble.sprite, center + offset, dropletScale, rotation,
                                                   new Color(1f, 1f, 1f, settings.FragmentOpacity)));
            }
            droplets.Play(pieces, center, settings.Fragments, distanceScale, DropletSortingOrder, bubble.sharedMaterial);
        }

        // The key is a child of the bubble sprite, so it follows the ball's size and squash; it is sized and
        // centered here in the bubble's own units.
        private void LayoutKey()
        {
            if (bubble == null || bubble.sprite == null || key == null || key.sprite == null) return;

            Bounds bubbleArt = bubble.sprite.bounds;
            Bounds keyArt = key.sprite.bounds;
            float scale = Mathf.Min(bubbleArt.size.x, bubbleArt.size.y) * keySize / Mathf.Max(keyArt.size.x, keyArt.size.y);
            Transform t = key.transform;
            t.localRotation = Quaternion.identity;
            t.localScale = new Vector3(scale, scale, 1f);
            t.localPosition = bubbleArt.center - keyArt.center * scale;
        }

        private void SetBubbleAlpha(float alpha)
        {
            Color color = bubble.color;
            color.a = alpha;
            bubble.color = color;
        }

        private void KillBurst()
        {
            burst?.Kill();
            burst = null;
        }
    }
}
