using System.Collections.Generic;

namespace BallSort.Tests
{
    /// <summary>Small builders shared by the Core tests.</summary>
    internal static class TestLevels
    {
        public static readonly HashSet<string> Colors = new HashSet<string> { "red", "blue", "green" };
        public static readonly HashSet<string> BottleTypes = new HashSet<string> { BallSort.BottleTypes.Standard };

        public static LevelValidationContext Context => new LevelValidationContext(Colors, BottleTypes);

        /// <param name="colors">
        /// Bottom to top. A leading '?' marks a Mystery Ball of that real color ("?red"); "key:red@cab" is a Key Ball
        /// of variant red opening cabinet "cab".
        /// </param>
        public static BottleData Bottle(string id, int capacity, float x, float y, params string[] colors)
        {
            var balls = new BallData[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                if (colors[i].StartsWith("key:"))
                {
                    string[] parts = colors[i].Substring(4).Split('@');
                    balls[i] = new BallData { type = BallTypes.Key, keyVariant = parts[0], targetCabinetId = parts.Length > 1 ? parts[1] : null };
                    continue;
                }
                bool mystery = colors[i].StartsWith("?");
                balls[i] = new BallData { color = mystery ? colors[i].Substring(1) : colors[i], mystery = mystery };
            }

            return new BottleData { id = id, type = BallSort.BottleTypes.Standard, capacity = capacity, position = new[] { x, y }, balls = balls };
        }

        /// <summary>Validation context that also supports Color Reader bottles.</summary>
        public static LevelValidationContext ReaderContext =>
            new LevelValidationContext(Colors, new HashSet<string> { BallSort.BottleTypes.Standard, BallSort.BottleTypes.ColorReader });

        /// <summary>A Color Reader bottle (capacity 4 unless given) requiring <paramref name="requiredColor"/>.</summary>
        public static BottleData Reader(string id, string requiredColor, float x, float y, params string[] colors) =>
            ReaderWithCapacity(id, requiredColor, ColorReader.SupportedCapacity, x, y, colors);

        public static BottleData ReaderWithCapacity(string id, string requiredColor, int capacity, float x, float y, params string[] colors)
        {
            BottleData bottle = Bottle(id, capacity, x, y, colors);
            bottle.type = BallSort.BottleTypes.ColorReader;
            bottle.requiredColor = requiredColor;
            return bottle;
        }

        /// <summary>Validation context that also supports Curtain Bottles.</summary>
        public static LevelValidationContext CurtainContext =>
            new LevelValidationContext(Colors, new HashSet<string> { BallSort.BottleTypes.Standard, BallSort.BottleTypes.Curtain });

        /// <summary>A capacity-4 Curtain Bottle opened by <paramref name="curtainColor"/>, hiding <paramref name="colors"/>.</summary>
        public static BottleData Curtain(string id, string curtainColor, float x, float y, params string[] colors)
        {
            BottleData bottle = Bottle(id, BallSort.Curtain.BottleCapacity, x, y, colors);
            bottle.type = BallSort.BottleTypes.Curtain;
            bottle.curtainColor = curtainColor;
            return bottle;
        }

        /// <summary>Validation context that also supports Magazine (and Curtain) Bottles: every type the game supports.</summary>
        public static LevelValidationContext MagazineContext =>
            new LevelValidationContext(Colors, new HashSet<string> { BallSort.BottleTypes.Standard, BallSort.BottleTypes.ColorReader, BallSort.BottleTypes.Magazine, BallSort.BottleTypes.Curtain });

        /// <summary>A Magazine Bottle showing <paramref name="visible"/> over <paramref name="reserve"/> (release order).</summary>
        public static BottleData Magazine(string id, float x, float y, string visible, params string[] reserve) =>
            new BottleData { id = id, type = BallSort.BottleTypes.Magazine, position = new[] { x, y }, visibleBall = visible, reserveBalls = reserve };

        /// <summary>
        /// A Pressure Button assembly at (<paramref name="x"/>, <paramref name="y"/>): button <paramref name="buttonId"/>
        /// holding <paramref name="buttonBall"/> (null = empty), controlling <paramref name="controlledId"/> (capacity 4)
        /// with <paramref name="controlled"/> (bottom to top). The bottles have no positions of their own.
        /// </summary>
        public static PressureButtonData Pressure(string id, string buttonId, string controlledId, float x, float y,
                                                  string buttonBall, params string[] controlled)
        {
            BottleData button = Bottle(buttonId, 0, 0f, 0f, buttonBall == null ? new string[0] : new[] { buttonBall });
            button.type = null;
            button.position = null;
            BottleData bottle = Bottle(controlledId, PressureButton.ControlledCapacity, 0f, 0f, controlled);
            bottle.position = null;
            return new PressureButtonData { id = id, position = new[] { x, y }, button = button, controlledBottle = bottle };
        }

        public static LevelData WithPressureButtons(LevelData level, params PressureButtonData[] buttons)
        {
            level.pressureButtons = buttons;
            return level;
        }

        /// <summary>A Locked Cabinet holding <paramref name="bottles"/> (their positions are dropped: the cabinet places them).</summary>
        public static CabinetData Cabinet(string id, string lockVariant, float x, float y, params BottleData[] bottles)
        {
            foreach (BottleData bottle in bottles) bottle.position = null;
            return new CabinetData { id = id, lockVariant = lockVariant, position = new[] { x, y }, bottles = bottles };
        }

        /// <summary>A capacity-4 cabinet bottle (no position).</summary>
        public static BottleData Hidden(string id, params string[] colors) => Bottle(id, BallSort.Cabinet.BottleCapacity, 0f, 0f, colors);

        public static LevelData WithCabinets(LevelData level, params CabinetData[] cabinets)
        {
            level.cabinets = cabinets;
            return level;
        }

        public static LevelData Level(params BottleData[] bottles)
        {
            return new LevelData { schemaVersion = LevelValidator.SupportedSchemaVersion, id = "test_level", bottles = bottles };
        }

        /// <summary>Two bottles: b1 = [red, blue] (capacity 4), b2 = [blue] (capacity 2), b3 = empty (capacity 3).</summary>
        public static LevelData Sample()
        {
            return Level(
                Bottle("b1", 4, 0.25f, 0.3f, "red", "blue"),
                Bottle("b2", 2, 0.5f, 0.3f, "blue"),
                Bottle("b3", 3, 0.75f, 0.3f));
        }
    }
}
