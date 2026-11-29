using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// One bottle's placement request for <see cref="BoardFit"/>: normalized anchor plus footprint at scale 1.
    /// The initial slots come from level JSON; runtime changes (e.g. an extra-bottle booster) can pass an edited
    /// copy without touching the level data.
    /// </summary>
    public readonly struct LayoutSlot
    {
        public string BottleId { get; }

        /// <summary>Normalized anchor of the bottle's bottom-center inside the gameplay area (0..1).</summary>
        public float X { get; }
        public float Y { get; }

        /// <summary>Footprint at scale 1, including headroom above the mouth (and later blocker extents).</summary>
        public float Width { get; }
        public float Height { get; }

        /// <summary>
        /// Bottles laid out inside this slot (a Locked Cabinet's or Pressure Button's bottles): ids with offsets from the slot's anchor at
        /// scale 1. They move and scale with the slot, so their spacing never changes. Empty for a plain bottle.
        /// </summary>
        public IReadOnlyList<LayoutMember> Members { get; }

        public LayoutSlot(string bottleId, float x, float y, float width, float height, IReadOnlyList<LayoutMember> members = null)
        {
            BottleId = bottleId;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Members = members ?? NoMembers;
        }

        private static readonly LayoutMember[] NoMembers = new LayoutMember[0];

        /// <summary>The same slot (footprint and members) at another normalized x.</summary>
        public LayoutSlot WithX(float x) => new LayoutSlot(BottleId, x, Y, Width, Height, Members);

        /// <summary>
        /// Slots for a validated level, in file order: one per bottle, then one per Locked Cabinet (its footprint, with
        /// its bottles as members). <paramref name="cabinetRules"/> is required only when the level has cabinets, and
        /// <paramref name="magazine"/> (a Magazine Bottle's whole visible bounds, one grouped element) only when it has
        /// Magazine Bottles, and <paramref name="pressureButton"/> only when it has Pressure Buttons. A Pressure Button
        /// assembly is one slot (id = the pair's id, at the pair's position) as large as the whole mechanism, with its
        /// button and controlled bottle as members at the assembly's fixed offsets. <paramref name="curtain"/> (the closed
        /// curtain) is required only when the level has Curtain Bottles: their slot is as wide and tall as the curtain.
        /// </summary>
        public static List<LayoutSlot> FromLevel(LevelData level, BoardMetrics baseMetrics, float headroom,
                                                 CabinetLayoutRules cabinetRules = null, MagazineFootprint? magazine = null,
                                                 PressureButtonFootprint? pressureButton = null, CurtainFootprint? curtain = null)
        {
            var slots = new List<LayoutSlot>(level.bottles.Length);
            foreach (BottleData bottle in level.bottles)
            {
                if (bottle.type == BottleTypes.Magazine)
                {
                    if (magazine == null) throw new ArgumentNullException(nameof(magazine), "The level has Magazine Bottles but no magazine footprint was given.");
                    MagazineFootprint footprint = magazine.Value;
                    slots.Add(new LayoutSlot(bottle.id, bottle.position[0], bottle.position[1], footprint.Width, footprint.Height + headroom));
                    continue;
                }
                if (bottle.type == BottleTypes.Curtain)
                {
                    if (curtain == null) throw new ArgumentNullException(nameof(curtain), "The level has Curtain Bottles but no curtain footprint was given.");
                    CurtainFootprint footprint = curtain.Value;
                    float body = Math.Max(baseMetrics.BottleBodyHeight(bottle.capacity), footprint.Height);
                    slots.Add(new LayoutSlot(bottle.id, bottle.position[0], bottle.position[1],
                                             Math.Max(baseMetrics.BottleWidth, footprint.Width), body + headroom));
                    continue;
                }
                float height = baseMetrics.BottleBodyHeight(bottle.capacity) + headroom;
                slots.Add(new LayoutSlot(bottle.id, bottle.position[0], bottle.position[1], baseMetrics.BottleWidth, height));
            }

            if (level.pressureButtons != null && level.pressureButtons.Length > 0)
            {
                if (pressureButton == null) throw new ArgumentNullException(nameof(pressureButton), "The level has Pressure Buttons but no button footprint was given.");
                PressureButtonFootprint footprint = pressureButton.Value;
                foreach (PressureButtonData pair in level.pressureButtons)
                {
                    slots.Add(new LayoutSlot(pair.id, pair.position[0], pair.position[1], footprint.Width, footprint.Height + headroom, new[]
                    {
                        new LayoutMember(pair.button.id, footprint.ButtonOffsetX, footprint.ButtonOffsetY),
                        new LayoutMember(pair.controlledBottle.id, footprint.ControlledOffsetX, footprint.ControlledOffsetY)
                    }));
                }
            }

            if (level.cabinets == null || level.cabinets.Length == 0) return slots;
            if (cabinetRules == null) throw new ArgumentNullException(nameof(cabinetRules), "The level has Locked Cabinets but no cabinet layout was given.");

            foreach (CabinetData cabinet in level.cabinets)
            {
                CabinetPlacement placement = CabinetLayout.Compute(cabinet.bottles.Length, cabinetRules, baseMetrics);
                var members = new LayoutMember[cabinet.bottles.Length];
                for (int i = 0; i < members.Length; i++)
                    members[i] = new LayoutMember(cabinet.bottles[i].id, placement.BottleOffsetsX[i], placement.BottleOffsetY);
                // Room above the hidden bottles' mouths once the cabinet has opened, like any bottle.
                float height = Math.Max(placement.Height, placement.BottleOffsetY + baseMetrics.BottleBodyHeight(Cabinet.BottleCapacity) + headroom);
                slots.Add(new LayoutSlot(cabinet.id, cabinet.position[0], cabinet.position[1], placement.Width, height, members));
            }
            return slots;
        }
    }

    /// <summary>A bottle laid out inside a group slot (Locked Cabinet, Pressure Button): offset of its anchor at scale 1.</summary>
    public readonly struct LayoutMember
    {
        public string Id { get; }
        public float OffsetX { get; }
        public float OffsetY { get; }

        public LayoutMember(string id, float offsetX, float offsetY)
        {
            Id = id;
            OffsetX = offsetX;
            OffsetY = offsetY;
        }
    }
}
