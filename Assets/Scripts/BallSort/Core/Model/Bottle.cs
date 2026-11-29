using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Logical bottle: a stable id and an ordered stack of balls (index 0 = bottom) with its own capacity.
    /// Enforces only structural invariants; game rules live in <see cref="ITransferRule"/> implementations.
    ///
    /// Magazine Bottle (<see cref="Magazine"/> is not null): the stack holds the magazine's whole fixed sequence, with
    /// the one visible ball on top and the hidden reserve below it in release order (the next ball to emerge right
    /// under the top). Nothing can ever be pushed onto it, it never counts as completed, and it is solved only once
    /// empty, so every reserve ball must be played out like any other ball.
    ///
    /// Pressure Button (<see cref="IsPressureButton"/>): a capacity-1 bottle that takes a ball of any color and never
    /// counts as completed, so it must be empty for the level to be solved (see <see cref="PressureButton"/>).
    /// </summary>
    public sealed class Bottle
    {
        private readonly List<Ball> balls;

        public string Id { get; }
        public int Capacity { get; }
        public int Count => balls.Count;
        public bool IsEmpty => balls.Count == 0;
        public bool IsFull => balls.Count >= Capacity;
        public Ball Top => balls.Count > 0 ? balls[balls.Count - 1] : null;

        /// <summary>The Magazine Bottle behaviour of this bottle, or null for every other bottle.</summary>
        public Magazine Magazine { get; }

        /// <summary>A source-only Magazine Bottle (see <see cref="Magazine"/>).</summary>
        public bool IsMagazine => Magazine != null;

        /// <summary>The capacity-1 bottle of a <see cref="PressureButton"/>: never completes, solved only when empty.</summary>
        public bool IsPressureButton { get; }

        /// <summary>
        /// Filled to this bottle's own capacity with a single color, every ball revealed (a hidden Mystery Ball never
        /// counts, even if its real color would match).
        /// </summary>
        public bool IsCompleted
        {
            get
            {
                if (IsEmpty || !IsFull || IsMagazine || IsPressureButton) return false;

                Ball first = balls[0];
                if (first.IsHidden) return false;
                for (int i = 1; i < balls.Count; i++)
                {
                    if (!first.HasSameColor(balls[i])) return false;
                }
                return true;
            }
        }

        /// <summary>Empty or completed (a Magazine Bottle or Pressure Button: empty). The level is won when every bottle is solved.</summary>
        public bool IsSolved => IsEmpty || IsCompleted;

        public Bottle(string id, int capacity)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Bottle id is required.", nameof(id));
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be at least 1.");
            Id = id;
            Capacity = capacity;
            balls = new List<Ball>(capacity);
        }

        private Bottle(string id, Ball visible, IReadOnlyList<Ball> reserve)
            : this(id, BallSort.Magazine.VisibleCapacity + reserve.Count)
        {
            if (visible == null) throw new ArgumentNullException(nameof(visible));
            for (int i = reserve.Count - 1; i >= 0; i--)
                balls.Add(reserve[i] ?? throw new ArgumentException("Reserve balls can't be null.", nameof(reserve)));
            balls.Add(visible);
            Magazine = new Magazine(this);
        }

        private Bottle(string id, bool isPressureButton) : this(id, PressureButton.ButtonCapacity)
        {
            IsPressureButton = isPressureButton;
        }

        /// <summary>An empty Pressure Button bottle (capacity 1, see <see cref="PressureButton"/>).</summary>
        public static Bottle CreatePressureButton(string id) => new Bottle(id, true);

        /// <summary>
        /// A Magazine Bottle showing <paramref name="visible"/>, with <paramref name="reserve"/> hidden below it in release
        /// order (index 0 emerges first). Its capacity is the whole sequence; it is full from the start and only empties.
        /// </summary>
        public static Bottle CreateMagazine(string id, Ball visible, IReadOnlyList<Ball> reserve) =>
            new Bottle(id, visible, reserve ?? Array.Empty<Ball>());

        public Ball GetBall(int index) => balls[index];

        public void Push(Ball ball)
        {
            if (ball == null) throw new ArgumentNullException(nameof(ball));
            if (IsMagazine) throw new InvalidOperationException($"Magazine Bottle '{Id}' is source only; nothing can be pushed onto it.");
            if (IsFull) throw new InvalidOperationException($"Cannot push onto full bottle '{Id}'.");
            balls.Add(ball);
        }

        public Ball Pop()
        {
            if (IsEmpty) throw new InvalidOperationException($"Cannot pop from empty bottle '{Id}'.");
            int last = balls.Count - 1;
            Ball ball = balls[last];
            balls.RemoveAt(last);
            return ball;
        }

        /// <summary>Snapshot restore and the Shuffle Booster (the same balls, reordered) only. Callers must have validated capacity.</summary>
        internal void ReplaceContents(Ball[] contents)
        {
            balls.Clear();
            balls.AddRange(contents);
        }
    }
}
