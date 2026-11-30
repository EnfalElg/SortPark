using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>Where an extra bottle goes: the edited slot list to hand to <see cref="BoardFit"/>.</summary>
    public sealed class ExtraBottlePlan
    {
        /// <summary>Every slot after insertion (existing bottles in their original list order, the new one last).</summary>
        public List<LayoutSlot> Slots { get; }

        /// <summary>Normalized y shared by the chosen row (unchanged by the insertion).</summary>
        public float RowY { get; }

        /// <summary>Ids of the chosen row's bottles, left to right, including the new one (last).</summary>
        public IReadOnlyList<string> RowBottleIds { get; }

        public ExtraBottlePlan(List<LayoutSlot> slots, float rowY, IReadOnlyList<string> rowBottleIds)
        {
            Slots = slots;
            RowY = rowY;
            RowBottleIds = rowBottleIds;
        }
    }

    /// <summary>
    /// Runtime row layout for the Extra Bottle booster, in normalized coordinates. Plain C#; the scale and world
    /// positions still come from <see cref="BoardFit"/>.
    ///
    /// Rows are the bottles sharing a normalized y (within a tolerance). The row with the fewest bottles gets the
    /// new bottle; ties go to the uppermost row. With a fit check (<see cref="TryPlan"/>) a row whose result fails the
    /// check is skipped for the next one in that order, and no plan is made when no existing row passes (no new rows).
    /// The row keeps its y and its left-to-right order; its n + 1 bottles
    /// are spaced evenly with the row's current average spacing, centred where the row was (so an evenly spaced row
    /// moves each bottle by half a spacing) and the new bottle joins at the right end. If that would leave the
    /// 0..1 range the row is shifted back inside, and if it can't fit at that spacing it spreads over 0..1.
    /// Other rows keep their slots exactly.
    /// </summary>
    public static class ExtraBottlePlacement
    {
        /// <param name="slots">Current runtime slots (JSON slots plus earlier extra bottles).</param>
        /// <param name="width">New bottle footprint width at scale 1.</param>
        /// <param name="height">New bottle footprint height at scale 1 (body + headroom).</param>
        /// <param name="defaultSpacing">Normalized spacing when no row has two bottles to measure from.</param>
        /// <param name="rowTolerance">Normalized y difference still treated as the same row.</param>
        public static ExtraBottlePlan Plan(IReadOnlyList<LayoutSlot> slots, string newBottleId, float width, float height,
                                           float defaultSpacing, float rowTolerance)
        {
            TryPlan(slots, newBottleId, width, height, defaultSpacing, rowTolerance, null, out ExtraBottlePlan plan);
            return plan;
        }

        /// <summary>
        /// Plans the insertion into the most preferred row whose result passes <paramref name="fits"/> (null: any).
        /// False, with no plan, when no existing row can take the bottle.
        /// </summary>
        /// <param name="fits">Accepts a candidate slot list, e.g. "fits the board at the current scale".</param>
        /// <param name="keepRowSpacing">
        /// Continue after a loss (the board may shrink): the row keeps its own spacing and may extend past 0..1 instead
        /// of being squeezed back inside; a uniformly smaller board then brings it on screen.
        /// </param>
        public static bool TryPlan(IReadOnlyList<LayoutSlot> slots, string newBottleId, float width, float height,
                                   float defaultSpacing, float rowTolerance, Func<IReadOnlyList<LayoutSlot>, bool> fits,
                                   out ExtraBottlePlan plan, bool keepRowSpacing = false)
        {
            if (slots == null || slots.Count == 0) throw new ArgumentException("At least one slot is required.", nameof(slots));
            if (string.IsNullOrEmpty(newBottleId)) throw new ArgumentException("A bottle id is required.", nameof(newBottleId));
            if (width <= 0f || height <= 0f) throw new ArgumentOutOfRangeException(nameof(width), "The new bottle needs a size.");
            if (defaultSpacing <= 0f) throw new ArgumentOutOfRangeException(nameof(defaultSpacing));
            if (rowTolerance < 0f) throw new ArgumentOutOfRangeException(nameof(rowTolerance));
            foreach (LayoutSlot slot in slots)
            {
                if (slot.BottleId == newBottleId) throw new ArgumentException($"Bottle id '{newBottleId}' is already used.", nameof(newBottleId));
            }

            List<List<int>> rows = GroupRows(slots, rowTolerance);
            foreach (List<int> row in RowsByPreference(rows))
            {
                plan = PlanRow(slots, rows, row, newBottleId, width, height, defaultSpacing, keepRowSpacing);
                if (fits == null || fits(plan.Slots)) return true;
            }
            plan = null;
            return false;
        }

        private static ExtraBottlePlan PlanRow(IReadOnlyList<LayoutSlot> slots, List<List<int>> rows, List<int> row,
                                               string newBottleId, float width, float height, float defaultSpacing,
                                               bool keepRowSpacing)
        {
            row = new List<int>(row);
            row.Sort((a, b) => slots[a].X.CompareTo(slots[b].X));

            int n = row.Count;
            float first = slots[row[0]].X;
            float last = slots[row[n - 1]].X;
            float spacing = n >= 2 ? (last - first) / (n - 1) : TypicalSpacing(rows, slots, defaultSpacing);
            if (spacing <= 0f) spacing = defaultSpacing;
            if (!keepRowSpacing && n * spacing > 1f) spacing = 1f / n;

            // n + 1 bottles span n spacings, centred on the current row centre, kept inside 0..1 (unless the row keeps
            // its spacing for a board that will shrink).
            float start = (first + last) * 0.5f - n * spacing * 0.5f;
            if (!keepRowSpacing) start = Clamp(start, 0f, 1f - n * spacing);

            float rowY = AverageY(row, slots);
            var result = new List<LayoutSlot>(slots.Count + 1);
            for (int i = 0; i < slots.Count; i++) result.Add(slots[i]);
            var rowIds = new List<string>(n + 1);
            for (int k = 0; k < n; k++)
            {
                LayoutSlot s = slots[row[k]];
                result[row[k]] = s.WithX(start + k * spacing);
                rowIds.Add(s.BottleId);
            }
            result.Add(new LayoutSlot(newBottleId, start + n * spacing, rowY, width, height));
            rowIds.Add(newBottleId);

            return new ExtraBottlePlan(result, rowY, rowIds);
        }

        /// <summary>Slot indices grouped by y, uppermost row first.</summary>
        private static List<List<int>> GroupRows(IReadOnlyList<LayoutSlot> slots, float rowTolerance)
        {
            var order = new List<int>(slots.Count);
            for (int i = 0; i < slots.Count; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                int byY = slots[b].Y.CompareTo(slots[a].Y);
                return byY != 0 ? byY : a.CompareTo(b);
            });

            var rows = new List<List<int>>();
            foreach (int index in order)
            {
                List<int> current = rows.Count > 0 ? rows[rows.Count - 1] : null;
                // Compare with the row's first (highest) member so a long chain of small steps can't merge rows.
                if (current != null && slots[current[0]].Y - slots[index].Y <= rowTolerance) current.Add(index);
                else rows.Add(new List<int> { index });
            }
            return rows;
        }

        // Fewest bottles first; ties go to the uppermost row (rows are ordered top-down).
        private static List<List<int>> RowsByPreference(List<List<int>> rows)
        {
            var order = new List<int>(rows.Count);
            for (int r = 0; r < rows.Count; r++) order.Add(r);
            order.Sort((a, b) =>
            {
                int byCount = rows[a].Count.CompareTo(rows[b].Count);
                return byCount != 0 ? byCount : a.CompareTo(b);
            });

            var result = new List<List<int>>(rows.Count);
            foreach (int r in order) result.Add(rows[r]);
            return result;
        }

        // Average spacing of the other multi-bottle rows, so a lone bottle gets a familiar gap.
        private static float TypicalSpacing(List<List<int>> rows, IReadOnlyList<LayoutSlot> slots, float fallback)
        {
            float total = 0f;
            int gaps = 0;
            foreach (List<int> row in rows)
            {
                if (row.Count < 2) continue;
                float min = float.MaxValue, max = float.MinValue;
                foreach (int i in row)
                {
                    min = Math.Min(min, slots[i].X);
                    max = Math.Max(max, slots[i].X);
                }
                total += max - min;
                gaps += row.Count - 1;
            }
            return gaps > 0 && total > 0f ? total / gaps : fallback;
        }

        private static float AverageY(List<int> row, IReadOnlyList<LayoutSlot> slots)
        {
            float sum = 0f;
            foreach (int i in row) sum += slots[i].Y;
            return sum / row.Count;
        }

        private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
    }
}
