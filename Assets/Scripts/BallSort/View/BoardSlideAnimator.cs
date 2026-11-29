using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Slides the whole board in (level start) or out (onboarding carousel) horizontally, one layout unit at a time:
    /// a bottle with its balls; a Locked Cabinet with all its bottles (the cabinet art is parented to its first bottle);
    /// a Pressure Button assembly with both of its bottles. Attachments parented to a bottle (Color Reader lid and
    /// indicator, curtains, lids, cabinets) follow it. Purely visual: it records every transform's laid-out position,
    /// moves them by a common offset and restores those exact positions when the slide ends or is killed, so BoardFit's
    /// result is never changed.
    /// </summary>
    public sealed class BoardSlideAnimator
    {
        private sealed class Unit
        {
            public readonly List<Transform> Transforms = new List<Transform>();
            public readonly List<Vector3> Rest = new List<Vector3>();
            public float SortX = float.MaxValue;
            public float Offset;
            public Vector3 Direction;

            public void Add(Transform t)
            {
                if (t == null) return;
                foreach (Transform existing in Transforms)
                    if (t == existing || t.IsChildOf(existing)) return; // moved with its parent
                Transforms.Add(t);
                Rest.Add(t.position);
            }

            public void Apply()
            {
                Vector3 shift = Direction * Offset;
                for (int i = 0; i < Transforms.Count; i++)
                    if (Transforms[i] != null) Transforms[i].position = Rest[i] + shift;
            }
        }

        private readonly List<Unit> units = new List<Unit>();
        private readonly GameObject link;
        private Sequence sequence;

        private BoardSlideAnimator(GameObject link)
        {
            this.link = link;
        }

        public int UnitCount => units.Count;
        public bool IsPlaying => sequence != null && sequence.IsActive();

        /// <summary>Groups the built board into slide units, ordered left to right by their laid-out position.</summary>
        public static BoardSlideAnimator ForBoard(Board board, BoardView view)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (view == null) throw new ArgumentNullException(nameof(view));

            var animator = new BoardSlideAnimator(view.gameObject);
            var groupOf = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Cabinet cabinet in board.Cabinets)
                foreach (string id in cabinet.BottleIds) groupOf[id] = "cabinet:" + cabinet.Id;
            foreach (PressureButton pair in board.PressureButtons)
            {
                groupOf[pair.Button.Id] = "pressure:" + pair.Id;
                groupOf[pair.Controlled.Id] = "pressure:" + pair.Id;
            }

            var viewsById = new Dictionary<string, BottleView>(StringComparer.Ordinal);
            foreach (BottleView bottleView in view.BottleViews)
                if (bottleView != null && bottleView.Bottle != null) viewsById[bottleView.Bottle.Id] = bottleView;

            var byKey = new Dictionary<string, Unit>(StringComparer.Ordinal);
            foreach (Bottle bottle in board.Bottles)
            {
                if (!viewsById.TryGetValue(bottle.Id, out BottleView bottleView)) continue;
                string key = groupOf.TryGetValue(bottle.Id, out string group) ? group : bottle.Id;
                if (!byKey.TryGetValue(key, out Unit unit))
                {
                    unit = new Unit();
                    byKey.Add(key, unit);
                    animator.units.Add(unit);
                }
                unit.Add(bottleView.transform);
                unit.SortX = Mathf.Min(unit.SortX, bottleView.transform.position.x);
                for (int i = 0; i < bottle.Count; i++)
                {
                    BallView ball = view.GetBallView(bottle.GetBall(i));
                    if (ball != null) unit.Add(ball.transform);
                }
            }
            animator.units.Sort((a, b) => a.SortX.CompareTo(b.SortX));
            return animator;
        }

        /// <summary>Moves every unit <paramref name="distance"/> toward <paramref name="from"/> at once (before the first frame).</summary>
        public void PrepareEntrance(Vector3 from, float distance)
        {
            Kill();
            foreach (Unit unit in units)
            {
                unit.Direction = from.normalized;
                unit.Offset = distance;
                unit.Apply();
            }
        }

        /// <summary>Slides the prepared units back to their laid-out positions; <paramref name="onComplete"/> once all have arrived.</summary>
        public void PlayEntrance(float duration, float stagger, Ease ease, float overshoot, Action onComplete)
        {
            Play(0f, duration, stagger, ease, overshoot, 0f, onComplete);
        }

        /// <summary>
        /// Slides every unit <paramref name="distance"/> toward <paramref name="to"/> after <paramref name="hold"/> seconds;
        /// <paramref name="onComplete"/> once the last one has left. The units stay off screen afterwards.
        /// </summary>
        public void PlayExit(Vector3 to, float distance, float duration, float stagger, Ease ease, float overshoot, float hold, Action onComplete)
        {
            Kill();
            foreach (Unit unit in units)
            {
                unit.Direction = to.normalized;
                unit.Offset = 0f;
            }
            Play(distance, duration, stagger, ease, overshoot, hold, onComplete, restoreAtEnd: false);
        }

        /// <summary>
        /// Interrupts a running slide and puts its transforms back at the positions recorded for it. Does nothing once a
        /// slide has finished: the recorded positions are a snapshot of the moment the slide was set up (e.g. the level's
        /// start), and re-applying them later would drag balls back to where they were then.
        /// </summary>
        public void Kill()
        {
            if (sequence == null) return;
            sequence.Kill();
            sequence = null;
            foreach (Unit unit in units)
            {
                unit.Offset = 0f;
                unit.Apply();
            }
        }

        private void Play(float target, float duration, float stagger, Ease ease, float overshoot, float hold, Action onComplete,
                          bool restoreAtEnd = true)
        {
            sequence?.Kill();
            Sequence seq = DOTween.Sequence();
            if (link != null) seq.SetLink(link);
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                Tween tween = DOTween.To(() => unit.Offset, v =>
                {
                    unit.Offset = v;
                    unit.Apply();
                }, target, duration);
                if (overshoot > 0f && (ease == Ease.OutBack || ease == Ease.InBack || ease == Ease.InOutBack)) tween.SetEase(ease, overshoot);
                else tween.SetEase(ease);
                seq.Insert(hold + i * stagger, tween);
            }
            if (units.Count == 0) seq.AppendInterval(hold);
            seq.OnComplete(() =>
            {
                sequence = null;
                foreach (Unit unit in units)
                {
                    unit.Offset = target;
                    if (restoreAtEnd) unit.Offset = 0f;
                    unit.Apply();
                }
                onComplete?.Invoke();
            });
            sequence = seq;
        }
    }
}
