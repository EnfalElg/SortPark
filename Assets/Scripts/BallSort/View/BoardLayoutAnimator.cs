using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Animates a board layout change (Extra Bottle): existing bottles move to their new anchors while the shared
    /// board scale eases to its new value, then the new bottle rises in with a soft settle and its spawn effect.
    ///
    /// Bottles and balls live under separate roots, so balls are carried explicitly: every frame each ball is placed
    /// in its bottle's slot (the slot follows the bottle's transform) and scaled with it. During the move the board
    /// scale is shown as a uniform root scale on bottles and balls (lids, VFX and other children follow for free);
    /// at the end the real metrics are applied and every root scale is back to 1, so nothing drifts.
    ///
    /// No pass-through: one function (<see cref="Timeline.Evaluate"/>) defines where every bottle is at any time, and
    /// the same function is sampled by <see cref="LayoutTransition"/> before playing. The liveliest overlap-free
    /// timing wins: a staggered one-phase move, a simultaneous one, then two phases through a waypoint BoardFit keeps
    /// clear (a layout that fits at a scale fits at every smaller one): when the board shrinks, first shrink the old
    /// arrangement to the new scale, then slide; when it grows, first slide at the old scale, then grow. The new
    /// bottle enters early when that is clear too, otherwise after everything has moved.
    ///
    /// The new bottle's spawn effect (<see cref="ExtraBottleSpawnVFX"/>, optional) starts with its entrance and follows
    /// it; a single instance is reused for every insertion and cleared whenever the insertion is interrupted.
    /// </summary>
    public sealed class BoardLayoutAnimator
    {
        private readonly BoardView boardView;
        private readonly ExtraBottleSettings settings;

        private Tween shift;
        private Sequence enter;
        private Action finish;
        private ExtraBottleSpawnVFX spawnVfx;

        public BoardLayoutAnimator(BoardView boardView, ExtraBottleSettings settings)
        {
            this.boardView = boardView ? boardView : throw new ArgumentNullException(nameof(boardView));
            this.settings = settings ? settings : throw new ArgumentNullException(nameof(settings));
        }

        public bool IsAnimating => finish != null;

        public ExtraBottleSpawnVFX SpawnVfx => spawnVfx;

        /// <summary>
        /// Plays the insertion. <paramref name="targets"/> holds the final anchor of every existing bottle view and
        /// <paramref name="waypoints"/> its two-phase waypoint: the old arrangement at the new scale when the board
        /// shrinks, the new arrangement at the old scale when it grows.
        /// <paramref name="newBottle"/> is already configured with <paramref name="endMetrics"/> at its final anchor.
        /// <paramref name="onComplete"/> fires once everything rests in the final layout.
        /// </summary>
        public void PlayInsertion(IReadOnlyDictionary<BottleView, Vector3> targets, IReadOnlyDictionary<BottleView, Vector3> waypoints,
                                  BottleView newBottle, BoardMetrics endMetrics, Action onComplete)
        {
            Kill();

            BoardMetrics startMetrics = boardView.Metrics;
            Vector3 newBottleHome = newBottle.transform.position;

            var movers = new List<Mover>();
            foreach (BottleView bottleView in boardView.BottleViews)
            {
                if (bottleView == newBottle || !targets.TryGetValue(bottleView, out Vector3 end)) continue;
                Vector3 start = bottleView.transform.position;
                Vector3 mid = waypoints != null && waypoints.TryGetValue(bottleView, out Vector3 m) ? m : start;
                var mover = new Mover(bottleView, start, mid, end);
                for (int i = 0; i < bottleView.Bottle.Count; i++)
                {
                    BallView ball = boardView.GetBallView(bottleView.Bottle.GetBall(i));
                    ball.SnapTo(bottleView.GetSlotPosition(i)); // clears any leftover landing reaction
                    mover.Balls.Add(ball);
                }
                movers.Add(mover);
            }

            Timeline timeline = ChooseTimeline(movers, startMetrics, endMetrics, newBottle, newBottleHome);

            // The new bottle waits invisible (scale 0) in place until its entrance.
            Transform added = newBottle.transform;
            added.localScale = Vector3.zero;

            finish = () =>
            {
                shift = null;
                enter = null;
                finish = null;
                foreach (Mover m in movers)
                {
                    m.Bottle.transform.position = m.End;
                    m.Bottle.transform.localScale = Vector3.one;
                    foreach (BallView ball in m.Balls) ball.transform.localScale = Vector3.one;
                }
                added.position = newBottleHome;
                added.localScale = Vector3.one;
                boardView.ApplyMetrics(endMetrics); // exact final sizes, balls snapped to their slots
                onComplete?.Invoke();
            };

            // One driver tween moves every bottle and its balls in the same frame.
            shift = DOTween.To(() => 0f, time =>
                {
                    foreach (Mover m in movers)
                    {
                        timeline.Evaluate(m, time, out Vector3 position, out float scale);
                        Transform t = m.Bottle.transform;
                        t.position = position;
                        t.localScale = new Vector3(scale, scale, 1f);
                        for (int i = 0; i < m.Balls.Count; i++)
                        {
                            m.Balls[i].transform.position = m.Bottle.GetSlotPosition(i);
                            m.Balls[i].transform.localScale = new Vector3(scale, scale, 1f);
                        }
                    }
                }, timeline.Total, timeline.Total)
                .SetEase(Ease.Linear)
                .SetLink(boardView.gameObject);

            // Entrance: rises from slightly below while growing, with a small OutBack settle, sparkling.
            float rise = settings.EnterRise * endMetrics.Scale;
            enter = DOTween.Sequence().SetLink(boardView.gameObject);
            enter.AppendInterval(timeline.EnterAt);
            enter.AppendCallback(() =>
            {
                added.position = newBottleHome + Vector3.down * rise;
                added.localScale = Vector3.one * settings.EnterStartScale;
                ExtraBottleSpawnVFX vfx = EnsureSpawnVfx();
                if (vfx != null) vfx.Play(newBottle, endMetrics);
            });
            enter.Append(added.DOMove(newBottleHome, settings.EnterDuration).SetEase(settings.EnterMoveEase));
            enter.Join(added.DOScale(Vector3.one, settings.EnterDuration).SetEase(Ease.OutBack, settings.SettleOvershoot));

            int pending = 2;
            void PartDone()
            {
                if (--pending == 0) finish?.Invoke();
            }
            shift.OnComplete(PartDone);
            enter.OnComplete(PartDone);
        }

        /// <summary>Jumps to the final layout immediately (callbacks fire). Used before a debug resync.</summary>
        public void CompleteNow()
        {
            if (finish == null) return;
            Action done = finish;
            KillTweens();
            if (spawnVfx != null) spawnVfx.StopAndClear();
            done();
        }

        /// <summary>Stops without callbacks or final placement (restart restores the layout itself).</summary>
        public void Kill()
        {
            KillTweens();
            if (spawnVfx != null) spawnVfx.StopAndClear();
            finish = null;
        }

        private void KillTweens()
        {
            shift?.Kill();
            enter?.Kill();
            shift = null;
            enter = null;
        }

        // Created on first use next to the board (not under a bottle, which restart may destroy).
        private ExtraBottleSpawnVFX EnsureSpawnVfx()
        {
            if (spawnVfx != null || settings.SpawnVfx == null) return spawnVfx;
            spawnVfx = UnityEngine.Object.Instantiate(settings.SpawnVfx, boardView.transform);
            spawnVfx.name = settings.SpawnVfx.name;
            return spawnVfx;
        }

        // ---------------------------------------------------------------- timing

        private Timeline ChooseTimeline(List<Mover> movers, BoardMetrics startMetrics, BoardMetrics endMetrics,
                                        BottleView newBottle, Vector3 newBottleHome)
        {
            // Bottles leading in the direction of travel start first, so followers never catch up.
            float leftward = 0f;
            foreach (Mover m in movers) leftward += m.Start.x - m.End.x;
            movers.Sort((a, b) => leftward >= 0f ? a.Start.x.CompareTo(b.Start.x) : b.Start.x.CompareTo(a.Start.x));

            float ratio = endMetrics.Scale / startMetrics.Scale;
            float slide = settings.ShiftDuration;
            float phase = slide * 0.6f;
            float stagger = movers.Count > 1 ? settings.ShiftStagger : 0f;

            bool growing = ratio > 1f;
            var candidates = new[]
            {
                new Timeline(ratio, slide, 0f, stagger, settings.EnterDelay, settings.ShiftEase, growing),
                new Timeline(ratio, slide, 0f, 0f, settings.EnterDelay, settings.ShiftEase, growing),
                new Timeline(ratio, phase, phase, stagger, phase + settings.EnterDelay * 0.5f, settings.ShiftEase, growing),
                new Timeline(ratio, phase, phase, 0f, float.NaN, settings.ShiftEase, growing) // entrance once everything has moved
            };

            BoardMetrics unit = startMetrics.Scaled(1f / startMetrics.Scale);
            float newWidth = unit.BottleWidth * endMetrics.Scale;
            float newHeight = unit.BottleBodyHeight(newBottle.Bottle.Capacity) * endMetrics.Scale;

            foreach (Timeline candidate in candidates)
            {
                candidate.Prepare(movers);
                bool clear = LayoutTransition.IsOverlapFree(movers.Count + 1, Mathf.Max(candidate.Total, candidate.EnterAt), (i, time) =>
                {
                    if (i == movers.Count)
                    {
                        bool present = time >= candidate.EnterAt;
                        return (newBottleHome.x, newBottleHome.y, present ? newWidth : 0f, present ? newHeight : 0f);
                    }
                    Mover m = movers[i];
                    candidate.Evaluate(m, time, out Vector3 p, out float s);
                    float size = startMetrics.Scale * s;
                    // The view's own extents at scale 1 (a Magazine Bottle is wider than a tube).
                    return (p.x, p.y, m.Bottle.Width / startMetrics.Scale * size, m.Bottle.MouthHeight / startMetrics.Scale * size);
                });
                if (clear) return candidate;
            }

            // Only reachable if even the two-phase move can't avoid a crossing (a bottle would have to pass a bottle of
            // another row at constant scale); keep the most conservative timing.
            Debug.LogWarning("Extra bottle: no overlap-free transition found; using the two-phase move.");
            Timeline fallback = candidates[candidates.Length - 1];
            fallback.Prepare(movers);
            return fallback;
        }

        /// <summary>
        /// When and how bottles move. One phase: position and scale ease together. Two phases through the waypoint:
        /// shrinking boards scale first (start -> waypoint) then slide (waypoint -> end, staggered); growing boards
        /// slide first (start -> waypoint, staggered) then grow (waypoint -> end).
        /// </summary>
        private sealed class Timeline
        {
            private readonly float ratio;
            private readonly float movePhase;  // the whole move (one phase) or the scaling phase (two phases)
            private readonly float slidePhase; // 0 = one phase
            private readonly float stagger;
            private readonly Ease ease;
            private readonly bool slideFirst;
            private float maxDelay;

            public float EnterAt { get; private set; }
            public float Total { get; private set; }

            /// <param name="enterAt">When the new bottle appears; NaN = once every bottle has arrived.</param>
            public Timeline(float ratio, float movePhase, float slidePhase, float stagger, float enterAt, Ease ease, bool growing)
            {
                this.ratio = ratio;
                this.movePhase = movePhase;
                this.slidePhase = slidePhase;
                this.stagger = stagger;
                this.ease = ease;
                slideFirst = growing;
                EnterAt = enterAt;
            }

            private bool TwoPhase => slidePhase > 0f;

            /// <summary>Assigns this timing's per-bottle delays and computes its end.</summary>
            public void Prepare(List<Mover> movers)
            {
                int moving = 0;
                maxDelay = 0f;
                foreach (Mover m in movers)
                {
                    Vector3 travel = !TwoPhase ? m.End - m.Start : slideFirst ? m.Mid - m.Start : m.End - m.Mid;
                    m.Delay = travel.sqrMagnitude > 1e-8f ? stagger * moving++ : 0f;
                    maxDelay = Mathf.Max(maxDelay, m.Delay);
                }
                Total = movePhase + slidePhase + maxDelay;
                if (float.IsNaN(EnterAt)) EnterAt = Total;
            }

            public void Evaluate(Mover m, float time, out Vector3 position, out float scale)
            {
                if (!TwoPhase)
                {
                    position = Vector3.LerpUnclamped(m.Start, m.End, Eased((time - m.Delay) / movePhase));
                    scale = Mathf.LerpUnclamped(1f, ratio, Eased(time / movePhase));
                    return;
                }

                if (slideFirst)
                {
                    float slideEnd = slidePhase + maxDelay;
                    if (time <= slideEnd)
                    {
                        position = Vector3.LerpUnclamped(m.Start, m.Mid, Eased((time - m.Delay) / slidePhase));
                        scale = 1f;
                        return;
                    }
                    float g = Eased((time - slideEnd) / movePhase);
                    position = Vector3.LerpUnclamped(m.Mid, m.End, g);
                    scale = Mathf.LerpUnclamped(1f, ratio, g);
                    return;
                }

                if (time <= movePhase)
                {
                    float q = Eased(time / movePhase);
                    position = Vector3.LerpUnclamped(m.Start, m.Mid, q);
                    scale = Mathf.LerpUnclamped(1f, ratio, q);
                    return;
                }

                position = Vector3.LerpUnclamped(m.Mid, m.End, Eased((time - movePhase - m.Delay) / slidePhase));
                scale = ratio;
            }

            private float Eased(float t) => DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(t), ease);
        }

        private sealed class Mover
        {
            public readonly BottleView Bottle;
            public readonly Vector3 Start;
            public readonly Vector3 Mid;
            public readonly Vector3 End;
            public readonly List<BallView> Balls = new List<BallView>();
            public float Delay;

            public Mover(BottleView bottle, Vector3 start, Vector3 mid, Vector3 end)
            {
                Bottle = bottle;
                Start = start;
                Mid = mid;
                End = end;
            }
        }
    }
}
 