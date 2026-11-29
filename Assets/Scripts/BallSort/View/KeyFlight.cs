using System;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The released key flying from its burst bubble into its cabinet's lock (<see cref="KeyFlightSettings"/>):
    ///   1. it rises out of the bubble with a soft acceleration and grows slightly,
    ///   2. follows a curved arc toward the lock, spinning gently and turning upright, slowing on the approach,
    ///   3. settles above the lock, aligned with the keyhole,
    ///   4. pushes in with a small squash (the impact: <c>onImpact</c>), then shrinks and fades into the lock.
    /// Positions come from the key's pose and the lock's position, never from fixed world coordinates. Pooled:
    /// <see cref="Stop"/> ends a flight at once without callbacks.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class KeyFlight : MonoBehaviour
    {
        private SpriteRenderer sprite;
        private Sequence sequence;

        public bool IsFlying => sequence != null;

        /// <summary>The lock position of the current (or last) flight.</summary>
        public Vector3 Target { get; private set; }

        private void Awake() => sprite = GetComponent<SpriteRenderer>();

        private void OnDisable() => Kill();

        /// <param name="from">The key's pose at the pop.</param>
        /// <param name="lockPosition">World position of the lock's keyhole.</param>
        /// <param name="lockHeight">World height of the lock (the key arrives at a matching size).</param>
        /// <param name="ballDiameter">World ball diameter (flight distances are in ball diameters).</param>
        public void Fly(KeyBallView.Released from, Vector3 lockPosition, float lockHeight, float ballDiameter,
                        KeyFlightSettings settings, Material material, Action onImpact, Action onDone)
        {
            if (sprite == null) sprite = GetComponent<SpriteRenderer>();
            Kill();
            Target = lockPosition;
            gameObject.SetActive(true);
            sprite.sprite = from.Sprite;
            if (material != null) sprite.sharedMaterial = material;
            sprite.sortingOrder = settings.SortingOrder;
            sprite.color = Color.white;
            sprite.enabled = true;

            float d = ballDiameter;
            Vector3 start = from.Position;
            Vector3 risen = start + Vector3.up * (settings.InitialRise * d);
            Vector3 approach = lockPosition + Vector3.up * (settings.ApproachHeight * d);
            float startScale = from.Scale;
            float releasedScale = startScale * settings.ReleaseScale;
            Vector3 artSize = from.Sprite != null ? from.Sprite.bounds.size : Vector3.one;
            float lockScale = settings.SizeAtLock * lockHeight / Mathf.Max(artSize.x, artSize.y, 0.0001f);
            float startAngle = from.Angle > 180f ? from.Angle - 360f : from.Angle;
            float endAngle = settings.AlignedAngle + Mathf.Round(settings.RotationAmount / 360f) * 360f;

            // The arc bulges away from the straight line, on its upper side: upward for a sideways flight, out to the
            // side for a steep one (a lock right below the key still gets a real curve). The approach comes from above,
            // so the key always drops onto the lock.
            Vector3 chord = approach - risen;
            float distance = chord.magnitude;
            Vector3 side = distance > 1e-4f ? new Vector3(-chord.y, chord.x, 0f) / distance : Vector3.right;
            if (side.y < 0f || (Mathf.Abs(side.y) < 1e-4f && side.x < 0f)) side = -side;
            float bulge = settings.ArcHeight * d + settings.Curvature * distance;
            Vector3 c1 = risen + side * bulge;
            Vector3 c2 = approach + side * (bulge * 0.35f) + Vector3.up * (settings.ArcHeight * 0.5f * d);

            Transform t = transform;
            t.position = start;
            t.rotation = Quaternion.Euler(0f, 0f, startAngle);
            t.localScale = new Vector3(startScale, startScale, 1f);

            Sequence seq = DOTween.Sequence().SetLink(gameObject);

            // 1. Rise out of the bubble.
            seq.Append(t.DOMove(risen, settings.RiseDuration).SetEase(settings.RiseEase));
            seq.Join(t.DOScale(new Vector3(releasedScale, releasedScale, 1f), settings.RiseDuration).SetEase(Ease.OutBack));

            // 2. The arc, with the spin and the size change following the same progress.
            float progress = 0f;
            seq.Append(DOTween.To(() => progress, u =>
            {
                progress = u;
                t.position = Bezier(risen, c1, c2, approach, u);
                float scale = Mathf.Lerp(releasedScale, lockScale, u);
                t.localScale = new Vector3(scale, scale, 1f);
                // The spin leads the movement slightly, so the key is upright well before it arrives.
                float turn = Mathf.Clamp01(u * 1.15f);
                t.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(startAngle, endAngle, 1f - (1f - turn) * (1f - turn)));
            }, 1f, settings.FlightDuration).SetEase(settings.MovementEase));

            // 3. Settle into alignment above the keyhole.
            if (settings.AlignDuration > 0f)
                seq.Append(t.DOPunchRotation(new Vector3(0f, 0f, 7f), settings.AlignDuration, 5, 0.6f));

            // 4. Insert, impact, vanish into the lock.
            seq.Append(t.DOMove(lockPosition, settings.InsertDuration).SetEase(settings.InsertEase));
            seq.AppendCallback(() => onImpact?.Invoke());
            float squash = settings.ImpactScale;
            seq.Append(t.DOScale(new Vector3(lockScale / Mathf.Sqrt(squash), lockScale * squash, 1f), 0.06f).SetEase(Ease.OutQuad));
            seq.Append(t.DOScale(new Vector3(lockScale * 0.55f, lockScale * 0.55f, 1f), settings.VanishDuration).SetEase(Ease.InQuad));
            seq.Join(DOTween.To(() => sprite.color.a, SetAlpha, 0f, settings.VanishDuration).SetEase(Ease.InQuad));
            seq.OnComplete(() =>
            {
                sequence = null;
                gameObject.SetActive(false);
                onDone?.Invoke();
            });
            sequence = seq;
        }

        /// <summary>Ends the flight at once (restart): hides the key, no callbacks.</summary>
        public void Stop()
        {
            Kill();
            gameObject.SetActive(false);
        }

        private void Kill()
        {
            sequence?.Kill();
            sequence = null;
        }

        private void SetAlpha(float alpha)
        {
            Color color = sprite.color;
            color.a = alpha;
            sprite.color = color;
        }

        private static Vector3 Bezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
        }
    }
}
