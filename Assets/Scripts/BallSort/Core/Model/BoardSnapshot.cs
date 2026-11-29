using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Immutable copy of all mutable logical state of a <see cref="Board"/>: the ball order in each bottle and
    /// which Mystery Balls are still hidden (completion follows from these).
    /// Cabinet unlocks and consumed Key Balls are deliberately not part of it: they are permanent for the attempt
    /// (see <see cref="Board"/>), so applying a snapshot leaves consumed keys out of their bottles.
    /// </summary>
    public sealed class BoardSnapshot
    {
        private readonly string[] bottleIds;
        private readonly int[][] ballIds; // per bottle, bottom to top
        private readonly HashSet<int> hiddenBallIds;

        private BoardSnapshot(string[] bottleIds, int[][] ballIds, HashSet<int> hiddenBallIds)
        {
            this.bottleIds = bottleIds;
            this.ballIds = ballIds;
            this.hiddenBallIds = hiddenBallIds;
        }

        /// <summary>Whether the ball was a still-hidden Mystery Ball when the snapshot was taken.</summary>
        public bool IsHidden(int ballId) => hiddenBallIds.Contains(ballId);

        public int BottleCount => bottleIds.Length;

        /// <summary>Ball ids of the given bottle, bottom to top (a copy).</summary>
        public int[] GetBallIds(string bottleId)
        {
            int index = Array.IndexOf(bottleIds, bottleId);
            if (index < 0) throw new KeyNotFoundException($"Snapshot has no bottle '{bottleId}'.");
            return (int[])ballIds[index].Clone();
        }

        public bool ContentEquals(BoardSnapshot other)
        {
            if (other == null || other.bottleIds.Length != bottleIds.Length) return false;

            for (int i = 0; i < bottleIds.Length; i++)
            {
                if (!string.Equals(bottleIds[i], other.bottleIds[i], StringComparison.Ordinal)) return false;

                int[] a = ballIds[i];
                int[] b = other.ballIds[i];
                if (a.Length != b.Length) return false;
                for (int j = 0; j < a.Length; j++)
                {
                    if (a[j] != b[j]) return false;
                }
            }
            return hiddenBallIds.SetEquals(other.hiddenBallIds);
        }

        /// <summary>
        /// Every ball whose (bottle, slot) differs between two snapshots of the same board, ordered by bottle pair and
        /// then top-first within the source (highest <see cref="BallRelocation.FromSlot"/> first). Used to animate an
        /// undo from whatever actually changed, so state added to snapshots later needs no special undo code.
        /// </summary>
        /// Bottles are matched by id; a bottle missing from one snapshot (added later) counts as empty there.
        public static List<BallRelocation> FindRelocations(BoardSnapshot from, BoardSnapshot to)
        {
            if (from == null) throw new ArgumentNullException(nameof(from));
            if (to == null) throw new ArgumentNullException(nameof(to));

            var target = new Dictionary<int, (string bottle, int slot)>();
            for (int i = 0; i < to.bottleIds.Length; i++)
            {
                for (int s = 0; s < to.ballIds[i].Length; s++)
                    target[to.ballIds[i][s]] = (to.bottleIds[i], s);
            }

            // Deterministic bottle order: 'from' order, then bottles only 'to' knows.
            var order = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string id in from.bottleIds) order.TryAdd(id, order.Count);
            foreach (string id in to.bottleIds) order.TryAdd(id, order.Count);

            var relocations = new List<BallRelocation>();
            for (int i = 0; i < from.bottleIds.Length; i++)
            {
                for (int s = from.ballIds[i].Length - 1; s >= 0; s--)
                {
                    int ballId = from.ballIds[i][s];
                    if (!target.TryGetValue(ballId, out (string bottle, int slot) destination))
                        throw new ArgumentException($"Ball {ballId} is missing from the target snapshot.", nameof(to));
                    if (string.Equals(destination.bottle, from.bottleIds[i], StringComparison.Ordinal) && destination.slot == s) continue;
                    relocations.Add(new BallRelocation(ballId, from.bottleIds[i], s, destination.bottle, destination.slot));
                }
            }

            // Stable: groups by (source, destination) pair while keeping each source's top-first order.
            relocations.Sort((a, b) =>
            {
                int bySource = order[a.FromBottleId].CompareTo(order[b.FromBottleId]);
                if (bySource != 0) return bySource;
                int byDestination = order[a.ToBottleId].CompareTo(order[b.ToBottleId]);
                return byDestination != 0 ? byDestination : b.FromSlot.CompareTo(a.FromSlot);
            });
            return relocations;
        }

        internal static BoardSnapshot Capture(Board board)
        {
            IReadOnlyList<Bottle> bottles = board.Bottles;
            var ids = new string[bottles.Count];
            var contents = new int[bottles.Count][];
            var hidden = new HashSet<int>();

            for (int i = 0; i < bottles.Count; i++)
            {
                Bottle bottle = bottles[i];
                ids[i] = bottle.Id;
                var balls = new int[bottle.Count];
                for (int b = 0; b < balls.Length; b++)
                {
                    Ball ball = bottle.GetBall(b);
                    balls[b] = ball.Id;
                    if (ball.IsHidden) hidden.Add(ball.Id);
                }
                contents[i] = balls;
            }

            return new BoardSnapshot(ids, contents, hidden);
        }

        // Validates everything before mutating, so a mismatched snapshot leaves the board untouched.
        // Bottles are matched by id; board bottles the snapshot doesn't know (added later) are emptied.
        // Consumed Key Balls are skipped: the balls above one settle a slot lower (Undo never brings a key back).
        internal void ApplyTo(Board board)
        {
            var resolved = new Ball[bottleIds.Length][];
            var targets = new Bottle[bottleIds.Length];
            var seen = new HashSet<int>();

            for (int i = 0; i < bottleIds.Length; i++)
            {
                if (!board.TryGetBottle(bottleIds[i], out Bottle bottle))
                    throw new InvalidOperationException($"Snapshot bottle '{bottleIds[i]}' is not on the board.");
                targets[i] = bottle;

                int[] ids = ballIds[i];
                if (ids.Length > bottle.Capacity)
                    throw new InvalidOperationException($"Snapshot exceeds capacity of bottle '{bottle.Id}'.");

                var balls = new List<Ball>(ids.Length);
                for (int b = 0; b < ids.Length; b++)
                {
                    if (board.IsConsumed(ids[b]))
                    {
                        if (!seen.Add(ids[b]))
                            throw new InvalidOperationException($"Snapshot places ball {ids[b]} twice.");
                        continue;
                    }
                    if (!board.TryGetBall(ids[b], out Ball ball))
                        throw new InvalidOperationException($"Snapshot references unknown ball {ids[b]}.");
                    if (!seen.Add(ids[b]))
                        throw new InvalidOperationException($"Snapshot places ball {ids[b]} twice.");
                    if (hiddenBallIds.Contains(ids[b]) && !ball.IsMystery)
                        throw new InvalidOperationException($"Snapshot hides ball {ids[b]}, which is not a Mystery Ball.");
                    balls.Add(ball);
                }
                resolved[i] = balls.ToArray();
            }

            // Keys consumed after the snapshot was taken are in it; keys consumed before are not.
            int consumedNotInSnapshot = 0;
            foreach (int consumed in board.ConsumedKeyIds)
                if (!seen.Contains(consumed)) consumedNotInSnapshot++;
            if (seen.Count + consumedNotInSnapshot != board.BallCount)
                throw new InvalidOperationException("Snapshot does not account for every ball on the board.");

            foreach (Bottle bottle in board.Bottles)
            {
                if (Array.IndexOf(targets, bottle) < 0) bottle.ReplaceContents(Array.Empty<Ball>());
            }
            for (int i = 0; i < resolved.Length; i++)
            {
                targets[i].ReplaceContents(resolved[i]);
                foreach (Ball ball in resolved[i])
                {
                    if (ball.IsMystery) ball.SetHidden(hiddenBallIds.Contains(ball.Id));
                }
            }
        }
    }
}
