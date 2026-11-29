using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Plays pieces flying apart (bubble droplets, lock pieces, cabinet fragments): each piece starts where it sits,
    /// is pushed away from the burst center on top of a shared launch velocity, falls under gravity, spins and fades
    /// out late (<see cref="FragmentBurstSettings"/>). Every piece varies in speed, direction, spin and scale, so a
    /// burst never looks symmetric.
    ///
    /// One tween drives a whole burst; renderers are pooled children reused by later bursts. Nothing stays visible
    /// after a burst ends, and <see cref="StopAll"/> clears everything at once (restart).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FragmentBurst : MonoBehaviour
    {
        /// <summary>One piece of a burst: its sprite and where / how it starts, in world space.</summary>
        public readonly struct Piece
        {
            public Sprite Sprite { get; }
            public Vector3 Position { get; }
            public float Scale { get; }
            public float Angle { get; }
            public Color Color { get; }

            public Piece(Sprite sprite, Vector3 position, float scale, float angle, Color color)
            {
                Sprite = sprite;
                Position = position;
                Scale = scale;
                Angle = angle;
                Color = color;
            }
        }

        private sealed class Flying
        {
            public SpriteRenderer Renderer;
            public Vector3 Start;
            public Vector2 Velocity;
            public float Angle, Spin, Alpha;
            public Color Color;
        }

        private sealed class Burst
        {
            public readonly List<Flying> Pieces = new List<Flying>();
            public FragmentBurstSettings Settings;
            public float DistanceScale;
            public Tween Tween;
            public Action Completed;
        }

        private readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        private readonly List<Burst> bursts = new List<Burst>();
        // Fixed seed: bursts vary from piece to piece but replay identically (tests, captures).
        private readonly System.Random random = new System.Random(7919);

        /// <summary>Pieces currently flying.</summary>
        public int ActivePieces
        {
            get
            {
                int count = 0;
                foreach (Burst burst in bursts) count += burst.Pieces.Count;
                return count;
            }
        }

        public bool IsPlaying => bursts.Count > 0;

        private void OnDisable() => StopAll();

        /// <summary>
        /// Launches <paramref name="pieces"/> away from <paramref name="center"/>. Speeds and distances in
        /// <paramref name="settings"/> are multiplied by <paramref name="distanceScale"/> (the board scale).
        /// <paramref name="onComplete"/> runs once every piece has faded (not after <see cref="StopAll"/>).
        /// </summary>
        public void Play(IReadOnlyList<Piece> pieces, Vector3 center, FragmentBurstSettings settings, float distanceScale,
                         int sortingOrder, Material material, Action onComplete = null)
        {
            if (pieces == null || pieces.Count == 0 || settings == null)
            {
                onComplete?.Invoke();
                return;
            }

            var burst = new Burst { Settings = settings, DistanceScale = distanceScale, Completed = onComplete };
            float jitter = 0.5f + settings.Randomness;
            foreach (Piece piece in pieces)
            {
                SpriteRenderer renderer = Rent(material, sortingOrder);
                renderer.sprite = piece.Sprite;

                Vector2 away = (Vector2)(piece.Position - center);
                Vector2 direction = away.sqrMagnitude > 1e-6f ? away.normalized : RandomDirection();
                // Bend the direction a little so neighbours never fly in parallel.
                direction = Rotate(direction, Range(-35f, 35f) * settings.Randomness);
                float speed = settings.ExplosionStrength * (1f + Range(-0.5f, 0.5f) * settings.Randomness);
                Vector2 velocity = settings.InitialVelocity + direction * speed +
                                   new Vector2(Range(-1f, 1f) * settings.HorizontalSpread * jitter,
                                               Range(0.3f, 1f) * settings.VerticalImpulse);

                float spin = Range(0.35f, 1f) * settings.RotationSpeed * (random.NextDouble() < 0.5 ? -1f : 1f);
                float scale = piece.Scale * (1f + Range(-1f, 1f) * settings.ScaleVariation);

                renderer.transform.position = piece.Position;
                renderer.transform.rotation = Quaternion.Euler(0f, 0f, piece.Angle);
                renderer.transform.localScale = new Vector3(scale, scale, 1f);
                renderer.color = piece.Color;
                renderer.gameObject.SetActive(true);

                burst.Pieces.Add(new Flying
                {
                    Renderer = renderer, Start = piece.Position, Velocity = velocity * distanceScale,
                    Angle = piece.Angle, Spin = spin, Alpha = piece.Color.a, Color = piece.Color
                });
            }

            bursts.Add(burst);
            float time = 0f;
            burst.Tween = DOTween.To(() => time, t => { time = t; Apply(burst, t); }, settings.Duration, settings.Duration)
                .SetEase(Ease.Linear)
                .SetLink(gameObject)
                .OnComplete(() => Finish(burst, true));
        }

        /// <summary>Stops every burst at once and hides all pieces; their completion callbacks never run.</summary>
        public void StopAll()
        {
            for (int i = bursts.Count - 1; i >= 0; i--) Finish(bursts[i], false);
        }

        private void Apply(Burst burst, float t)
        {
            FragmentBurstSettings s = burst.Settings;
            float gravity = s.Gravity * burst.DistanceScale;
            float fade = t <= s.FadeDelay ? 1f : 1f - Mathf.Clamp01((t - s.FadeDelay) / s.FadeDuration);
            fade *= fade; // quick at first, then a soft tail
            foreach (Flying piece in burst.Pieces)
            {
                Vector2 offset = piece.Velocity * t + 0.5f * gravity * t * t * Vector2.down;
                piece.Renderer.transform.position = piece.Start + (Vector3)offset;
                piece.Renderer.transform.rotation = Quaternion.Euler(0f, 0f, piece.Angle + piece.Spin * t);
                Color color = piece.Color;
                color.a = piece.Alpha * fade;
                piece.Renderer.color = color;
            }
        }

        private void Finish(Burst burst, bool completed)
        {
            if (!bursts.Remove(burst)) return;
            if (!completed) burst.Tween?.Kill();
            foreach (Flying piece in burst.Pieces)
            {
                if (piece.Renderer == null) continue;
                piece.Renderer.gameObject.SetActive(false);
                pool.Add(piece.Renderer);
            }
            burst.Pieces.Clear();
            if (completed) burst.Completed?.Invoke();
        }

        private SpriteRenderer Rent(Material material, int sortingOrder)
        {
            SpriteRenderer renderer;
            if (pool.Count > 0)
            {
                renderer = pool[pool.Count - 1];
                pool.RemoveAt(pool.Count - 1);
            }
            else
            {
                var go = new GameObject("Fragment");
                go.transform.SetParent(transform, false);
                renderer = go.AddComponent<SpriteRenderer>();
                go.SetActive(false);
            }
            if (material != null) renderer.sharedMaterial = material;
            renderer.sortingOrder = sortingOrder;
            renderer.maskInteraction = SpriteMaskInteraction.None;
            return renderer;
        }

        private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        private Vector2 RandomDirection()
        {
            float angle = Range(0f, Mathf.PI * 2f);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
