using System;

namespace BallSort
{
    /// <summary>Gameplay mechanics that get a one-time introduction.</summary>
    public enum Mechanic
    {
        MysteryBall,
        Curtain,
        LockedCabinet,
        ColorReader,
        MagazineBottle,
        PressureButton
    }

    /// <summary>Whether a level actually contains a mechanic, read from its validated data.</summary>
    public static class MechanicDetector
    {
        public static bool LevelUses(LevelData level, Mechanic mechanic)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            switch (mechanic)
            {
                case Mechanic.MysteryBall: return HasMysteryBall(level);
                case Mechanic.Curtain: return AnyBottleOfType(level.bottles, BottleTypes.Curtain);
                case Mechanic.LockedCabinet: return level.cabinets != null && level.cabinets.Length > 0;
                case Mechanic.ColorReader: return AnyBottleOfType(level.bottles, BottleTypes.ColorReader);
                case Mechanic.MagazineBottle: return AnyBottleOfType(level.bottles, BottleTypes.Magazine);
                case Mechanic.PressureButton: return level.pressureButtons != null && level.pressureButtons.Length > 0;
                default: throw new ArgumentOutOfRangeException(nameof(mechanic), mechanic, null);
            }
        }

        private static bool AnyBottleOfType(BottleData[] bottles, string type)
        {
            if (bottles == null) return false;
            foreach (BottleData bottle in bottles)
                if (bottle != null && bottle.type == type) return true;
            return false;
        }

        private static bool HasMysteryBall(LevelData level)
        {
            if (HasMystery(level.bottles)) return true;
            if (level.cabinets != null)
                foreach (CabinetData cabinet in level.cabinets)
                    if (cabinet != null && HasMystery(cabinet.bottles)) return true;
            if (level.pressureButtons != null)
                foreach (PressureButtonData pair in level.pressureButtons)
                    if (pair != null && (HasMystery(pair.button) || HasMystery(pair.controlledBottle))) return true;
            return false;
        }

        private static bool HasMystery(BottleData[] bottles)
        {
            if (bottles == null) return false;
            foreach (BottleData bottle in bottles)
                if (HasMystery(bottle)) return true;
            return false;
        }

        private static bool HasMystery(BottleData bottle)
        {
            if (bottle?.balls == null) return false;
            foreach (BallData ball in bottle.balls)
                if (ball != null && ball.mystery) return true;
            return false;
        }
    }
}
