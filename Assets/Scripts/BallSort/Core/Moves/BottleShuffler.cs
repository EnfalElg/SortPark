using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// The Shuffle Booster's rule for one bottle: a new order of that bottle's own balls whose color sequence (bottom to
    /// top) is guaranteed to differ from the current one. Never adds, removes or exchanges balls with another bottle.
    ///
    /// Bounded, no retries: a uniform random permutation (Fisher-Yates) is drawn once; if it happens to show the same
    /// colors in the same order (e.g. only identical colors traded places), two positions holding different colors
    /// are swapped, chosen at random. Swapping two different colors always changes the sequence at exactly those two
    /// positions, so one fix-up is enough. Possible only with at least two balls of at least two colors.
    /// </summary>
    public static class BottleShuffler
    {
        /// <summary>Whether a visibly different order exists: at least two balls of at least two colors.</summary>
        public static bool CanChange(IReadOnlyList<string> colors)
        {
            if (colors == null || colors.Count < 2) return false;
            for (int i = 1; i < colors.Count; i++)
            {
                if (colors[i] != colors[0]) return true;
            }
            return false;
        }

        /// <summary>
        /// A new order for <paramref name="colors"/> (bottom to top): <c>order[i]</c> is the current index of the ball that
        /// ends up at position i. The resulting color sequence always differs from <paramref name="colors"/>.
        /// </summary>
        public static int[] CreateOrder(IReadOnlyList<string> colors, Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (!CanChange(colors)) throw new ArgumentException("A visibly different order needs at least two balls of two colors.", nameof(colors));

            int n = colors.Count;
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            if (SameColors(colors, order))
            {
                // Every pair of positions currently holding different colors; one of them is swapped.
                var pairs = new List<(int, int)>();
                for (int a = 0; a < n; a++)
                    for (int b = a + 1; b < n; b++)
                        if (colors[order[a]] != colors[order[b]]) pairs.Add((a, b));
                (int x, int y) = pairs[random.Next(pairs.Count)];
                (order[x], order[y]) = (order[y], order[x]);
            }
            return order;
        }

        /// <summary>Whether <paramref name="order"/> shows the same colors as <paramref name="colors"/>, position by position.</summary>
        private static bool SameColors(IReadOnlyList<string> colors, IReadOnlyList<int> order)
        {
            for (int i = 0; i < colors.Count; i++)
            {
                if (colors[order[i]] != colors[i]) return false;
            }
            return true;
        }
    }
}
