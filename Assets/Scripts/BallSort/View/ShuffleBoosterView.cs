using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace BallSort
{
    /// <summary>
    /// The Shuffle Booster's effect, in two steps driven by <see cref="ShuffleBooster"/>:
    ///   1. selection (<see cref="BeginSelection"/>): a dark overlay fades in over the board; every bottle that could be
    ///      shuffled and its balls are lifted above it (their sorting orders raised by
    ///      <see cref="ShuffleBoosterSettings.HighlightSortingOffset"/>), so only they stay bright while the player picks one;
    ///   2. once the model has shuffled the picked bottle (<see cref="PlayShuffle"/>), that bottle alone wobbles around its
    ///      bottom: tilt, sway and a little squash, ramping up;
    ///   3. at full strength a soft glow and sparkles appear and the balls change places: each squashes, slips to its new
    ///      slot slightly smaller along a narrow arc (alternating sides, so they pass each other inside the glass), then
    ///      lands with a little pop and squash;
    ///   4. the wobble settles to exactly still, the overlay fades out and every sorting order is restored. Leaving the
    ///      selection without a shuffle (<see cref="EndSelection"/>) only fades the overlay out and restores.
    ///
    /// One driver tween per bottle writes that bottle's root transform and its balls, from rest values recorded at the
    /// start (the balls move in the bottle's local space, so bottle and balls shake as one), so nothing else fights over
    /// them and nothing lags a frame. At the end, or on <see cref="Cancel"/> (restart, resync), every bottle is exactly
    /// back at its rest transform, its balls exactly in their (new) slots, and every temporary change is undone.
    /// Never decides anything.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShuffleBoosterView : MonoBehaviour
    {
        private static Sprite square, glowSprite, sparkleSprite;

        private readonly List<Shaken> shaking = new List<Shaken>();
        private readonly List<BottleView> highlighted = new List<BottleView>();
        private readonly Dictionary<Renderer, int> liftedRenderers = new Dictionary<Renderer, int>();
        private readonly Dictionary<SortingGroup, int> liftedGroups = new Dictionary<SortingGroup, int>();
        private readonly List<SpriteRenderer> sparklePool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> glowPool = new List<SpriteRenderer>();
        private readonly List<Tween> tweens = new List<Tween>();
        private ShuffleBoosterSettings settings;
        private BoardView boardView;
        private Camera worldCamera;
        private TransferController transfers;
        private SpriteRenderer overlay;
        private System.Random random = new System.Random();

        // A bottle being shuffled: its rest transform, and each ball's way from its old to its new slot (bottle-local).
        private sealed class Shaken
        {
            public BottleView View;
            public Vector3 RestPosition, RestScale;
            public Quaternion RestRotation;
            public float Start, End;
            public SpriteRenderer Glow;
            public readonly List<(BallView ball, Vector3 from, Vector3 to, float start, float side)> Balls =
                new List<(BallView, Vector3, Vector3, float, float)>();
        }

        /// <summary>The overlay is up (selection, shuffle, or fading out after them).</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>A bottle is shaking (the shuffle animation itself).</summary>
        public bool IsShaking => shaking.Count > 0;

        /// <summary>The dark overlay (its alpha is the current dimming).</summary>
        public SpriteRenderer Overlay => overlay;

        /// <summary>The bottles kept bright above the overlay: every eligible bottle while selecting and shuffling.</summary>
        public IReadOnlyList<BottleView> Highlighted => highlighted;

        /// <summary>The bottles shaking right now (the picked one).</summary>
        public IEnumerable<BottleView> Shaking
        {
            get
            {
                foreach (Shaken s in shaking) yield return s.View;
            }
        }

        /// <summary>Whether <paramref name="renderer"/> is lifted above the overlay right now.</summary>
        public bool IsLifted(Renderer renderer) => liftedRenderers.ContainsKey(renderer);

        public void Initialize(ShuffleBoosterSettings settings, BoardView boardView, Camera worldCamera, TransferController transfers)
        {
            this.settings = settings ? settings : throw new ArgumentNullException(nameof(settings));
            this.boardView = boardView ? boardView : throw new ArgumentNullException(nameof(boardView));
            this.worldCamera = worldCamera ? worldCamera : throw new ArgumentNullException(nameof(worldCamera));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
            transfers.Resynced += Cancel;

            overlay = NewSprite("DimOverlay", Square());
            overlay.color = new Color(0f, 0f, 0f, 0f);
            overlay.sortingOrder = settings.DimSortingOrder;
            overlay.gameObject.SetActive(false);
        }

        /// <summary>Seeds the sparkle placement (tests).</summary>
        internal void SetRandom(System.Random value) => random = value ?? new System.Random();

        private void OnDestroy()
        {
            if (transfers != null) transfers.Resynced -= Cancel;
            KillTweens();
        }

        /// <summary>Dims the board and keeps <paramref name="eligible"/> (bottles and balls) bright for the player's pick.</summary>
        public void BeginSelection(IEnumerable<BottleView> eligible)
        {
            Cancel();
            IsPlaying = true;
            foreach (BottleView view in eligible)
                if (view != null) highlighted.Add(view);
            Lift();
            FitOverlay();
            overlay.gameObject.SetActive(true);
            tweens.Add(Fade(overlay, settings.DimOpacity, settings.DimFadeIn).SetEase(Ease.OutSine).SetLink(gameObject));
        }

        /// <summary>Leaves the selection without a shuffle: the overlay fades out, then everything is restored.</summary>
        public void EndSelection()
        {
            if (!IsPlaying) return;
            KillTweens();
            FadeOutAndRestore(null);
        }

        /// <summary>
        /// Plays the shuffle of the picked bottle (the model already has its new order): it wobbles, its balls change places,
        /// it settles, then the overlay fades out and everything is restored. <paramref name="done"/> fires once all rests;
        /// never after <see cref="Cancel"/>.
        /// </summary>
        public void PlayShuffle(BottleShuffle shuffle, Action done)
        {
            ShuffleBoosterSettings s = settings;
            BottleView view = shuffle != null ? boardView.GetBottleView(shuffle.Bottle.Id) : null;
            if (view == null)
            {
                FadeOutAndRestore(done);
                return;
            }
            IsPlaying = true;
            float diameter = boardView.Metrics.BallDiameter;

            // Wobble, then the balls (top first) once the wobble is at full strength.
            Transform root = view.transform;
            var shaken = new Shaken
            {
                View = view, RestPosition = root.localPosition, RestRotation = root.localRotation, RestScale = root.localScale,
                Start = Mathf.Max(0f, s.DimFadeIn - Mathf.Max(0f, FadedInFor))
            };
            float swap = s.RampDuration;
            int moved = 0;
            for (int i = shuffle.Before.Count - 1; i >= 0; i--) // top first
            {
                Ball ball = shuffle.Before[i];
                BallView ballView = boardView.GetBallView(ball);
                if (ballView == null) continue;
                Vector3 from = root.InverseTransformPoint(ballView.transform.position);
                Vector3 to = root.InverseTransformPoint(view.GetSlotPosition(shuffle.NewSlotOf(ball)));
                float side = (moved % 2 == 0 ? 1f : -1f) * s.PassArc * diameter / Mathf.Max(0.0001f, root.lossyScale.x);
                shaken.Balls.Add((ballView, from, to, swap + moved * s.BallStagger, side));
                moved++;
            }
            float ballsEnd = swap + Mathf.Max(0, moved - 1) * s.BallStagger + s.BallTransitionDuration;
            shaken.End = Mathf.Max(s.ShakeDuration + s.SettleDuration, ballsEnd);
            shaking.Add(shaken);
            if (!highlighted.Contains(view))
            {
                highlighted.Add(view);
                Lift();
            }

            PrepareGlow(shaken);
            tweens.Add(DOTween.To(() => 0f, t => Drive(shaken, t), shaken.End, shaken.End)
                .SetDelay(shaken.Start).SetEase(Ease.Linear).SetLink(gameObject)
                .OnComplete(() => Rest(shaken)));
            tweens.Add(DOVirtual.DelayedCall(shaken.Start + s.RampDuration, () => PlaySparkles(shaken), false).SetLink(gameObject));

            Sequence finish = DOTween.Sequence().SetLink(gameObject);
            finish.AppendInterval(shaken.Start + shaken.End);
            finish.AppendCallback(() => FadeOutAndRestore(done));
            tweens.Add(finish);
        }

        // The overlay fades out from wherever it is, then every temporary change is undone and 'done' fires.
        private void FadeOutAndRestore(Action done)
        {
            Tween fade = Fade(overlay, 0f, settings.DimFadeOut).SetEase(Ease.InSine).SetLink(gameObject);
            fade.OnComplete(() =>
            {
                tweens.Clear();
                RestoreAll();
                IsPlaying = false;
                done?.Invoke();
            });
            tweens.Add(fade);
        }

        // How long the overlay has been fading in (the shake waits for the dimming to finish).
        private float FadedInFor => overlay != null && overlay.gameObject.activeSelf && settings.DimOpacity > 0f
            ? overlay.color.a / settings.DimOpacity * settings.DimFadeIn
            : 0f;

        /// <summary>Stops at once without callbacks and leaves everything exactly at rest (restart, resync).</summary>
        public void Cancel()
        {
            if (!IsPlaying && shaking.Count == 0 && liftedRenderers.Count == 0 && highlighted.Count == 0) return;
            KillTweens();
            foreach (Shaken shaken in shaking) Rest(shaken);
            RestoreAll();
            IsPlaying = false;
        }

        // ------------------------------------------------------------------ per frame

        private void Drive(Shaken shaken, float t)
        {
            ShuffleBoosterSettings s = settings;
            Transform root = shaken.View.transform;

            // Wobble envelope: eased ramp to full strength, hold, then settle to exactly still.
            float ramp = s.RampDuration;
            float strength = t < ramp ? DOVirtual.EasedValue(0f, 1f, t / ramp, s.ShakeEase)
                : t < s.ShakeDuration ? 1f
                : 1f - DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01((t - s.ShakeDuration) / s.SettleDuration), Ease.InOutSine);
            float phase = 2f * Mathf.PI * s.ShakeFrequency * t;
            float width = shaken.View.Width;
            float squash = strength * s.SquashIntensity * Mathf.Sin(2f * phase);

            root.localRotation = shaken.RestRotation * Quaternion.Euler(0f, 0f, strength * s.ShakeRotation * Mathf.Sin(phase));
            root.localPosition = shaken.RestPosition + Vector3.right * (strength * s.SwayDistance * width * Mathf.Sin(phase + 0.6f));
            root.localScale = Vector3.Scale(shaken.RestScale, new Vector3(1f - squash * 0.6f, 1f + squash, 1f));

            float duration = s.BallTransitionDuration;
            bool glowing = false;
            foreach ((BallView ball, Vector3 from, Vector3 to, float start, float side) in shaken.Balls)
            {
                float u = Mathf.Clamp01((t - start) / duration);
                glowing |= u > 0f && u < 1f;
                // Compress, slip (smaller) to the new slot along a narrow arc, land with a pop and a squash, recover.
                float travel = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01((u - 0.25f) / 0.55f), s.TransitionEase);
                float arc = Mathf.Sin(Mathf.PI * travel);
                float land = u < 0.8f ? 0f : Mathf.Sin(Mathf.PI * (u - 0.8f) / 0.2f);
                Vector3 local = Vector3.Lerp(from, to, travel) + Vector3.right * (from == to ? 0f : side * arc);
                float squashBall = u < 0.25f ? Mathf.Lerp(1f, s.BallCompression, Mathf.Sin(u / 0.25f * Mathf.PI * 0.5f))
                    : u < 0.8f ? Mathf.Lerp(s.BallCompression, 1f, Mathf.Clamp01((u - 0.25f) / 0.2f))
                    : 1f - s.LandingBounce * land;

                Transform bt = ball.transform;
                bt.position = root.TransformPoint(local);
                bt.rotation = root.rotation;
                bt.localScale = Vector3.one * ((1f + (s.PassScale - 1f) * arc) * (1f + (s.BallPopScale - 1f) * land));
                ball.ApplySquash(u >= 1f ? 1f : squashBall);
            }

            if (shaken.Glow != null)
            {
                float since = t - s.RampDuration, span = shaken.End - s.RampDuration;
                float glow = since <= 0f || span <= 0f ? 0f : Mathf.Sin(Mathf.PI * Mathf.Clamp01(since / span));
                Color c = s.GlowColor;
                c.a = s.GlowIntensity * glow;
                shaken.Glow.color = c;
                shaken.Glow.enabled = c.a > 0.001f;
            }
        }

        // Exactly at rest: the bottle's own transform, its balls in their slots, round and upright.
        private void Rest(Shaken shaken)
        {
            Transform root = shaken.View.transform;
            root.localPosition = shaken.RestPosition;
            root.localRotation = shaken.RestRotation;
            root.localScale = shaken.RestScale;
            Bottle bottle = shaken.View.Bottle;
            for (int i = 0; i < bottle.Count; i++)
            {
                BallView ball = boardView.GetBallView(bottle.GetBall(i));
                if (ball == null) continue;
                ball.transform.rotation = Quaternion.identity;
                ball.transform.localScale = Vector3.one;
                ball.SnapTo(shaken.View.GetSlotPosition(i));
            }
            if (shaken.Glow != null) shaken.Glow.enabled = false;
        }

        // ------------------------------------------------------------------ highlight

        // The shuffled bottles' own renderers (not a cabinet's or a curtain's attached to them) and their balls go above
        // the overlay, keeping their order among themselves.
        private void Lift()
        {
            int offset = settings.HighlightSortingOffset;
            foreach (BottleView view in highlighted)
            {
                Transform root = view.transform;
                foreach (SortingGroup group in root.GetComponentsInChildren<SortingGroup>(true))
                {
                    if (IsAttachment(group.transform, root) || liftedGroups.ContainsKey(group)) continue;
                    liftedGroups[group] = group.sortingOrder;
                    group.sortingOrder += offset;
                }
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) LiftRenderer(r, root, offset);
                Bottle bottle = view.Bottle;
                for (int i = 0; i < bottle.Count; i++)
                {
                    BallView ball = boardView.GetBallView(bottle.GetBall(i));
                    if (ball == null) continue;
                    foreach (Renderer r in ball.GetComponentsInChildren<Renderer>(true)) LiftRenderer(r, ball.transform, offset);
                }
            }
        }

        private void LiftRenderer(Renderer r, Transform root, int offset)
        {
            if (IsAttachment(r.transform, root) || liftedRenderers.ContainsKey(r)) return;
            SortingGroup group = r.GetComponentInParent<SortingGroup>();
            if (group != null && group.transform.IsChildOf(root)) return; // sorted by its (lifted) group
            liftedRenderers[r] = r.sortingOrder;
            r.sortingOrder += offset;
        }

        // Views attached to a bottle that aren't the bottle itself (a cabinet's frame, a curtain) stay where they are.
        private static bool IsAttachment(Transform t, Transform root) =>
            (t.GetComponentInParent<LockedCabinetView>(true) is LockedCabinetView cabinet && cabinet.transform.IsChildOf(root)) ||
            (t.GetComponentInParent<CurtainBottleView>(true) is CurtainBottleView curtain && curtain.transform.IsChildOf(root));

        private void RestoreAll()
        {
            foreach (KeyValuePair<Renderer, int> entry in liftedRenderers)
                if (entry.Key != null) entry.Key.sortingOrder = entry.Value;
            foreach (KeyValuePair<SortingGroup, int> entry in liftedGroups)
                if (entry.Key != null) entry.Key.sortingOrder = entry.Value;
            liftedRenderers.Clear();
            liftedGroups.Clear();
            foreach (Shaken shaken in shaking)
            {
                if (shaken.Glow == null) continue;
                shaken.Glow.transform.SetParent(transform, false);
                shaken.Glow.gameObject.SetActive(false);
            }
            shaking.Clear();
            highlighted.Clear();
            foreach (SpriteRenderer sparkle in sparklePool) sparkle.gameObject.SetActive(false);
            if (overlay != null)
            {
                overlay.color = new Color(0f, 0f, 0f, 0f);
                overlay.gameObject.SetActive(false);
            }
        }

        private void KillTweens()
        {
            foreach (Tween tween in tweens) tween?.Kill();
            tweens.Clear();
        }

        // ------------------------------------------------------------------ overlay and effects

        // Covers the whole camera view (with a margin, for the camera's own movement and aspect changes).
        private void FitOverlay()
        {
            float height = worldCamera.orthographicSize * 2f, width = height * worldCamera.aspect;
            Vector3 center = worldCamera.transform.position;
            overlay.transform.position = new Vector3(center.x, center.y, 0f);
            overlay.transform.localScale = new Vector3(width * 1.5f, height * 1.5f, 1f);
        }

        // A soft glow inside the bottle, behind its balls; it wobbles with the bottle.
        private void PrepareGlow(Shaken shaken)
        {
            SpriteRenderer glow = Rent(glowPool, "Glow", GlowSprite());
            Transform root = shaken.View.transform;
            glow.transform.SetParent(root, false);
            float height = shaken.View.MouthHeight, width = shaken.View.Width;
            Vector3 scale = root.lossyScale;
            glow.transform.localPosition = new Vector3(0f, height * 0.5f / Mathf.Max(0.0001f, scale.y), 0f);
            glow.transform.localRotation = Quaternion.identity;
            glow.transform.localScale = new Vector3(width * 1.15f / scale.x, height * 1.05f / scale.y, 1f);
            glow.sortingOrder = settings.HighlightSortingOffset - 1;
            glow.color = new Color(1f, 1f, 1f, 0f);
            glow.enabled = false;
            shaken.Glow = glow;
        }

        // Little twinkling stars around the bottle as its balls change places.
        private void PlaySparkles(Shaken shaken)
        {
            ShuffleBoosterSettings s = settings;
            BottleView view = shaken.View;
            Vector3 center = view.transform.TransformPoint(new Vector3(0f, view.MouthHeight * 0.55f, 0f));
            float spread = s.SparkleSpread * view.Width, size = s.SparkleSize * boardView.Metrics.BallDiameter;
            for (int i = 0; i < s.SparkleCount; i++)
            {
                SpriteRenderer sparkle = Rent(sparklePool, "Sparkle", SparkleSprite());
                Transform t = sparkle.transform;
                t.SetParent(transform, false);
                var offset = new Vector3((float)(random.NextDouble() * 2.0 - 1.0) * spread,
                                         (float)(random.NextDouble() * 2.0 - 1.0) * view.MouthHeight * 0.5f, 0f);
                t.position = center + offset;
                t.localScale = Vector3.zero;
                t.localRotation = Quaternion.Euler(0f, 0f, (float)random.NextDouble() * 90f);
                sparkle.sortingOrder = s.HighlightSortingOffset + 20;
                sparkle.color = Color.white;
                sparkle.gameObject.SetActive(true);

                float delay = (float)random.NextDouble() * 0.15f, d = s.SparkleDuration;
                Sequence seq = DOTween.Sequence().SetLink(gameObject);
                seq.AppendInterval(delay);
                seq.Append(t.DOScale(size, d * 0.4f).SetEase(Ease.OutBack));
                seq.Join(t.DOMoveY(t.position.y + size * 0.6f, d).SetEase(Ease.OutSine));
                seq.Join(t.DORotate(new Vector3(0f, 0f, 90f), d, RotateMode.LocalAxisAdd).SetEase(Ease.OutSine));
                seq.Insert(delay + d * 0.45f, t.DOScale(0f, d * 0.55f).SetEase(Ease.InSine));
                seq.OnComplete(() => sparkle.gameObject.SetActive(false));
                tweens.Add(seq);
            }
        }

        private static Tween Fade(SpriteRenderer renderer, float alpha, float duration) =>
            DOTween.To(() => renderer.color.a, a =>
            {
                Color c = renderer.color;
                c.a = a;
                renderer.color = c;
            }, alpha, duration);

        private SpriteRenderer Rent(List<SpriteRenderer> pool, string name, Sprite sprite)
        {
            foreach (SpriteRenderer r in pool)
            {
                if (r.gameObject.activeSelf) continue;
                r.gameObject.SetActive(true);
                return r;
            }
            SpriteRenderer created = NewSprite(name, sprite);
            pool.Add(created);
            return created;
        }

        private SpriteRenderer NewSprite(string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            return r;
        }

        private static Sprite Square()
        {
            if (square != null) return square;
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "ShuffleDim", hideFlags = HideFlags.DontSave };
            var pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            texture.SetPixels32(pixels);
            texture.Apply();
            square = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            square.hideFlags = HideFlags.DontSave;
            return square;
        }

        // Soft round glow (1 unit across).
        private static Sprite GlowSprite() => glowSprite != null ? glowSprite : glowSprite = Generate("ShuffleGlow", 64, (dx, dy) =>
        {
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
        });

        // A four-pointed twinkle with a bright core (1 unit across).
        private static Sprite SparkleSprite() => sparkleSprite != null ? sparkleSprite : sparkleSprite = Generate("ShuffleSparkle", 64, (dx, dy) =>
        {
            float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
            float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 3f);
            float rays = Mathf.Clamp01(1f - ax * 9f) * Mathf.Clamp01(1f - ay) + Mathf.Clamp01(1f - ay * 9f) * Mathf.Clamp01(1f - ax);
            return Mathf.Clamp01(core + rays * 0.9f);
        });

        private static Sprite Generate(string name, int size, Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha(dx, dy) * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
