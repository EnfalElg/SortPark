using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Screen-space spotlight targets from the live views: bottles from their own geometry (bottom-centre, width, mouth),
    /// blockers from the bounds of their visible sprites. Always computed from runtime positions, so every board scale,
    /// aspect ratio and safe area is handled by the camera projection; nothing is read from fixed screen coordinates.
    /// </summary>
    internal static class TutorialTargets
    {
        /// <summary>World bounds of a bottle's body (bottom to mouth) plus padding, optionally extended upward.</summary>
        public static Bounds BottleBounds(BottleView view, float padding, float extraTop)
        {
            Vector3 bottom = view.transform.position;
            float top = view.MouthPosition.y + padding + extraTop;
            float minY = bottom.y - padding;
            float halfWidth = view.Width * 0.5f + padding;
            var bounds = new Bounds();
            bounds.SetMinMax(new Vector3(bottom.x - halfWidth, minY, 0f), new Vector3(bottom.x + halfWidth, top, 0f));
            return bounds;
        }

        /// <summary>Union of the visible sprites under <paramref name="root"/> (hidden, empty or transparent ones excluded).</summary>
        public static bool TryVisibleBounds(Component root, out Bounds bounds)
        {
            bounds = default;
            if (root == null) return false;
            bool any = false;
            foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (!renderer.enabled || renderer.sprite == null || renderer.color.a < 0.05f) continue;
                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            return any;
        }

        /// <summary>World bounds of every instance of <paramref name="mechanic"/> in the built level (empty when absent).</summary>
        public static List<Bounds> MechanicBounds(Mechanic mechanic, LevelBootstrapper level, float padding)
        {
            var result = new List<Bounds>();
            BoardView board = level.BoardView;
            switch (mechanic)
            {
                case Mechanic.MysteryBall:
                    // One spotlight per bottle around its hidden balls.
                    foreach (BottleView bottle in board.BottleViews)
                    {
                        bool any = false;
                        Bounds union = default;
                        for (int i = 0; i < bottle.Bottle.Count; i++)
                        {
                            Ball ball = bottle.Bottle.GetBall(i);
                            if (!ball.IsHidden) continue;
                            BallView view = board.GetBallView(ball);
                            if (view == null || !view.gameObject.activeInHierarchy) continue;
                            var b = new Bounds(view.transform.position, new Vector3(view.Radius * 2f, view.Radius * 2f, 0f));
                            if (any) union.Encapsulate(b);
                            else
                            {
                                union = b;
                                any = true;
                            }
                        }
                        if (any) result.Add(Pad(union, padding));
                    }
                    break;

                case Mechanic.Curtain:
                    if (level.Curtains != null)
                        foreach (CurtainBottleView curtain in level.Curtains.Curtains)
                            AddVisible(curtain, padding, result);
                    break;

                case Mechanic.LockedCabinet:
                    if (level.Cabinets != null)
                        foreach (LockedCabinetView cabinet in level.Cabinets.Views.Values)
                            AddVisible(cabinet, padding, result);
                    break;

                case Mechanic.ColorReader:
                    foreach (ColorReaderController reader in level.ColorReaders)
                    {
                        if (reader == null || reader.Host == null) continue;
                        Bounds b = BottleBounds(reader.Host, padding, 0f);
                        if (TryVisibleBounds(reader, out Bounds parts)) b.Encapsulate(Pad(parts, padding));
                        result.Add(b);
                    }
                    break;

                case Mechanic.MagazineBottle:
                    foreach (MagazineBottleView magazine in board.Magazines)
                        AddVisible(magazine, padding, result);
                    break;

                case Mechanic.PressureButton:
                    if (level.PressureButtons != null)
                        foreach (PressureButtonsView.Pair pair in level.PressureButtons.Pairs)
                            if (pair.Button != null) result.Add(Pad(pair.Button.AssemblyBounds, padding));
                    break;
            }
            return result;
        }

        public static SpotlightHole ToHole(Camera camera, Bounds world, float cornerFraction, float residual = 0f)
        {
            Vector3 a = camera.WorldToScreenPoint(new Vector3(world.min.x, world.min.y, 0f));
            Vector3 b = camera.WorldToScreenPoint(new Vector3(world.max.x, world.max.y, 0f));
            float minX = Mathf.Min(a.x, b.x), maxX = Mathf.Max(a.x, b.x);
            float minY = Mathf.Min(a.y, b.y), maxY = Mathf.Max(a.y, b.y);
            float radius = Mathf.Min(maxX - minX, maxY - minY) * cornerFraction;
            return SpotlightHole.FromMinMax(minX, minY, maxX, maxY, radius, residual);
        }

        public static Vector2 ToScreen(Camera camera, Vector3 world) => camera.WorldToScreenPoint(world);

        private static void AddVisible(Component root, float padding, List<Bounds> result)
        {
            if (TryVisibleBounds(root, out Bounds b)) result.Add(Pad(b, padding));
        }

        private static Bounds Pad(Bounds b, float padding)
        {
            b.Expand(new Vector3(padding * 2f, padding * 2f, 0f));
            return b;
        }
    }
}
