using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>What the running game supports; supplied by the presentation layer (catalogs).</summary>
    public sealed class LevelValidationContext
    {
        public ISet<string> ColorIds { get; }
        public ISet<string> BottleTypes { get; }

        /// <summary>
        /// The bottle capacities the game has artwork for (e.g. 1, 2, 4, 8, 10); null allows any capacity in range
        /// (pure model checks). Bottles with their own geometry (Magazine Bottles, Pressure Buttons) aren't affected.
        /// </summary>
        public ISet<int> Capacities { get; }

        public LevelValidationContext(ISet<string> colorIds, ISet<string> bottleTypes, ISet<int> capacities = null)
        {
            ColorIds = colorIds ?? throw new ArgumentNullException(nameof(colorIds));
            BottleTypes = bottleTypes ?? throw new ArgumentNullException(nameof(bottleTypes));
            Capacities = capacities;
        }
    }

    /// <summary>
    /// Structural (schema) validation of level data. Answers "can this level be built?",
    /// never "can this level be solved?" — solvability is a separate check.
    /// </summary>
    public static class LevelValidator
    {
        public const int SupportedSchemaVersion = 1;
        public const int MaxCapacity = 16;

        /// <summary>Returns every problem found; an empty list means the level is valid.</summary>
        public static List<string> Validate(LevelData level, LevelValidationContext context)
        {
            var errors = new List<string>();

            if (level == null)
            {
                errors.Add("Level data is null.");
                return errors;
            }

            if (level.schemaVersion != SupportedSchemaVersion)
                errors.Add($"schemaVersion: expected {SupportedSchemaVersion}, found {level.schemaVersion}.");

            if (string.IsNullOrWhiteSpace(level.id))
                errors.Add("id: level id is required.");

            if (level.bottles == null || level.bottles.Length == 0)
            {
                errors.Add("bottles: at least one bottle is required.");
                return errors;
            }

            var bottleIds = new HashSet<string>(StringComparer.Ordinal);
            var keys = new List<KeyReference>();
            for (int i = 0; i < level.bottles.Length; i++)
                ValidateBottle(level.bottles[i], $"bottles[{i}]", null, bottleIds, keys, context, errors);

            var cabinets = new Dictionary<string, CabinetData>(StringComparer.Ordinal);
            if (level.cabinets != null)
            {
                for (int c = 0; c < level.cabinets.Length; c++)
                    ValidateCabinet(level.cabinets[c], c, bottleIds, cabinets, keys, context, errors);
            }
            if (level.pressureButtons != null)
            {
                var pairIds = new HashSet<string>(StringComparer.Ordinal);
                for (int p = 0; p < level.pressureButtons.Length; p++)
                    ValidatePressureButton(level.pressureButtons[p], p, bottleIds, cabinets, pairIds, keys, context, errors);
            }
            ValidateKeys(keys, cabinets, errors);

            return errors;
        }

        // A button and its controlled bottle: one fixed assembly with one position (the bottles have none of their own),
        // the button holding at most one plain ball, the controlled bottle a standard bottle of the tube's fixed capacity.
        private static void ValidatePressureButton(PressureButtonData pair, int index, HashSet<string> bottleIds,
                                                   Dictionary<string, CabinetData> cabinets, HashSet<string> pairIds,
                                                   List<KeyReference> keys, LevelValidationContext context, List<string> errors)
        {
            if (pair == null)
            {
                errors.Add($"pressureButtons[{index}]: entry is null.");
                return;
            }

            string path = string.IsNullOrWhiteSpace(pair.id) ? $"pressureButtons[{index}]" : $"pressureButtons[{index}] '{pair.id}'";
            if (string.IsNullOrWhiteSpace(pair.id))
                errors.Add($"{path}: id is required.");
            else if (bottleIds.Contains(pair.id) || cabinets.ContainsKey(pair.id))
                errors.Add($"{path}: id is already used by a bottle or cabinet; ids must be distinct.");
            else if (!pairIds.Add(pair.id))
                errors.Add($"{path}: duplicate pressure button id.");
            ValidatePosition(pair.position, path, errors);

            BottleData button = pair.button;
            if (button == null)
            {
                errors.Add($"{path}: a \"button\" (id and at most one ball) is required.");
            }
            else
            {
                string buttonPath = $"{path}.button";
                if (string.IsNullOrWhiteSpace(button.id))
                    errors.Add($"{buttonPath}: id is required.");
                else if (!bottleIds.Add(button.id))
                    errors.Add($"{buttonPath} '{button.id}': duplicate bottle id.");
                if (!string.IsNullOrEmpty(button.type) && button.type != BottleTypes.Standard)
                    errors.Add($"{buttonPath}: a button has no type; remove \"type\".");
                if (button.capacity != 0 && button.capacity != PressureButton.ButtonCapacity)
                    errors.Add($"{buttonPath}: a Pressure Button holds exactly {PressureButton.ButtonCapacity} ball; remove capacity (found {button.capacity}).");
                if (button.position != null && button.position.Length > 0)
                    errors.Add($"{buttonPath}: the button is positioned by its assembly; remove its position and set the pair's \"position\".");

                int count = button.balls?.Length ?? 0;
                if (count > PressureButton.ButtonCapacity)
                    errors.Add($"{buttonPath}: a Pressure Button holds at most {PressureButton.ButtonCapacity} ball, found {count}.");
                for (int b = 0; b < count; b++)
                {
                    BallData ball = button.balls[b];
                    if (ball == null || string.IsNullOrWhiteSpace(ball.color))
                        errors.Add($"{buttonPath}.balls[{b}]: color is required.");
                    else if (!context.ColorIds.Contains(ball.color))
                        errors.Add($"{buttonPath}.balls[{b}]: unknown color '{ball.color}'.");
                    if (ball != null && (ball.mystery || !string.IsNullOrEmpty(ball.type)))
                        errors.Add($"{buttonPath}.balls[{b}]: a button's ball is a plain colored ball (no Mystery or Key Ball).");
                }
            }

            BottleData controlled = pair.controlledBottle;
            if (controlled == null)
            {
                errors.Add($"{path}: a \"controlledBottle\" (a standard bottle: id, capacity {PressureButton.ControlledCapacity}, balls) is required.");
                return;
            }
            string controlledPath = $"{path}.controlledBottle";
            ValidateBottle(controlled, controlledPath, null, bottleIds, keys, context, errors, "assembly");
            if (!string.IsNullOrEmpty(controlled.type) && controlled.type != BottleTypes.Standard)
                errors.Add($"{controlledPath}: a controlled bottle must be a standard bottle, found type '{controlled.type}'.");
            if (controlled.capacity != PressureButton.ControlledCapacity)
                errors.Add($"{controlledPath}: the controlled tube is drawn for exactly {PressureButton.ControlledCapacity} balls; " +
                           $"set capacity {PressureButton.ControlledCapacity} (found {controlled.capacity}).");
        }

        // A Key Ball as found in the level: where it is and what it opens.
        private readonly struct KeyReference
        {
            public readonly string Path, Variant, TargetCabinetId, ContainingCabinetId;

            public KeyReference(string path, string variant, string targetCabinetId, string containingCabinetId)
            {
                Path = path;
                Variant = variant;
                TargetCabinetId = targetCabinetId;
                ContainingCabinetId = containingCabinetId;
            }
        }

        private static void ValidateCabinet(CabinetData cabinet, int index, HashSet<string> bottleIds,
                                            Dictionary<string, CabinetData> cabinets, List<KeyReference> keys,
                                            LevelValidationContext context, List<string> errors)
        {
            if (cabinet == null)
            {
                errors.Add($"cabinets[{index}]: cabinet is null.");
                return;
            }

            string path = string.IsNullOrWhiteSpace(cabinet.id) ? $"cabinets[{index}]" : $"cabinets[{index}] '{cabinet.id}'";
            if (string.IsNullOrWhiteSpace(cabinet.id))
                errors.Add($"{path}: id is required.");
            else if (bottleIds.Contains(cabinet.id))
                errors.Add($"{path}: id is already used by a bottle; cabinet and bottle ids must be distinct.");
            else if (!cabinets.TryAdd(cabinet.id, cabinet))
                errors.Add($"{path}: duplicate cabinet id.");

            if (string.IsNullOrWhiteSpace(cabinet.lockVariant))
                errors.Add($"{path}: lockVariant is required ({string.Join(", ", LockVariants.All)}).");
            else if (!LockVariants.IsKnown(cabinet.lockVariant))
                errors.Add($"{path}: unknown lockVariant '{cabinet.lockVariant}' (expected {string.Join(", ", LockVariants.All)}).");

            ValidatePosition(cabinet.position, path, errors);

            int count = cabinet.bottles?.Length ?? 0;
            if (count < 1 || count > Cabinet.MaxBottles)
            {
                errors.Add($"{path}: a cabinet holds 1 to {Cabinet.MaxBottles} bottles, found {count}.");
                if (count == 0) return;
            }

            for (int b = 0; b < cabinet.bottles.Length; b++)
            {
                BottleData bottle = cabinet.bottles[b];
                string bottlePath = $"{path}.bottles[{b}]";
                ValidateBottle(bottle, bottlePath, cabinet.id, bottleIds, keys, context, errors);
                if (bottle == null) continue;
                if (bottle.capacity != Cabinet.BottleCapacity)
                    errors.Add($"{bottlePath}: cabinet bottles must have capacity {Cabinet.BottleCapacity}, found {bottle.capacity}.");
                if (!string.IsNullOrEmpty(bottle.type) && bottle.type != BottleTypes.Standard)
                    errors.Add($"{bottlePath}: cabinet bottles must be standard bottles, found type '{bottle.type}'.");
            }
        }

        // Every key opens exactly one existing cabinet of its own variant, every cabinet has exactly one key, and no
        // key is out of reach: inside its own cabinet, or in a chain of cabinets that lock each other.
        private static void ValidateKeys(List<KeyReference> keys, Dictionary<string, CabinetData> cabinets, List<string> errors)
        {
            var keysPerCabinet = new Dictionary<string, int>(StringComparer.Ordinal);
            var opener = new Dictionary<string, string>(StringComparer.Ordinal); // cabinet -> cabinet holding its key
            foreach (KeyReference key in keys)
            {
                if (string.IsNullOrWhiteSpace(key.TargetCabinetId)) continue; // reported with the ball
                if (!cabinets.TryGetValue(key.TargetCabinetId, out CabinetData target))
                {
                    errors.Add($"{key.Path}: targetCabinetId '{key.TargetCabinetId}' is not a cabinet of this level.");
                    continue;
                }
                if (LockVariants.IsKnown(key.Variant) && LockVariants.IsKnown(target.lockVariant) && key.Variant != target.lockVariant)
                    errors.Add($"{key.Path}: a {key.Variant} key can't open cabinet '{target.id}', whose lock is {target.lockVariant}.");
                if (key.ContainingCabinetId == key.TargetCabinetId)
                    errors.Add($"{key.Path}: the key for cabinet '{key.TargetCabinetId}' is locked inside that same cabinet and can never be reached.");

                keysPerCabinet[target.id] = keysPerCabinet.TryGetValue(target.id, out int n) ? n + 1 : 1;
                if (key.ContainingCabinetId != null) opener[target.id] = key.ContainingCabinetId;
            }

            foreach (CabinetData cabinet in cabinets.Values)
            {
                keysPerCabinet.TryGetValue(cabinet.id, out int count);
                if (count == 0)
                    errors.Add($"cabinet '{cabinet.id}': no Key Ball targets it, so it can never open; add a keyBall with targetCabinetId '{cabinet.id}'.");
                else if (count > 1)
                    errors.Add($"cabinet '{cabinet.id}': {count} Key Balls target it; exactly one key opens a cabinet.");
            }

            // Cabinets whose keys are inside each other (A's key in B, B's key in A, ...) can never open.
            foreach (string start in opener.Keys)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal) { start };
                string current = start;
                while (opener.TryGetValue(current, out string next) && next != current)
                {
                    if (!seen.Add(next))
                    {
                        if (next == start)
                            errors.Add($"cabinet '{start}': its key is locked inside a chain of cabinets that lead back to it ({string.Join(" -> ", seen)}); none of them can open.");
                        break;
                    }
                    current = next;
                }
            }
        }

        // cabinetId: the cabinet holding the bottle (its position comes from the cabinet), or null. positionedBy: what
        // else positions the bottle (e.g. a Pressure Button "assembly"), so it must have no position of its own.
        private static void ValidateBottle(BottleData bottle, string basePath, string cabinetId, HashSet<string> bottleIds,
                                           List<KeyReference> keys, LevelValidationContext context, List<string> errors,
                                           string positionedBy = null)
        {
            if (bottle == null)
            {
                errors.Add($"{basePath}: bottle is null.");
                return;
            }

            string path = string.IsNullOrWhiteSpace(bottle.id) ? basePath : $"{basePath} '{bottle.id}'";

            if (string.IsNullOrWhiteSpace(bottle.id))
                errors.Add($"{path}: id is required.");
            else if (!bottleIds.Add(bottle.id))
                errors.Add($"{path}: duplicate bottle id.");

            if (!string.IsNullOrEmpty(bottle.type) && !context.BottleTypes.Contains(bottle.type))
                errors.Add($"{path}: unknown bottle type '{bottle.type}'.");

            bool isMagazine = bottle.type == BottleTypes.Magazine;
            if (!isMagazine && (bottle.capacity < 1 || bottle.capacity > MaxCapacity))
                errors.Add($"{path}: capacity must be between 1 and {MaxCapacity}, found {bottle.capacity}.");
            else if (!isMagazine && context.Capacities != null && !context.Capacities.Contains(bottle.capacity))
                errors.Add($"{path}: capacity {bottle.capacity} is not supported; bottles have artwork for capacities " +
                           $"{string.Join(", ", SortedCapacities(context.Capacities))} only.");

            ValidateColorReader(bottle, path, context, errors);
            ValidateMagazine(bottle, path, context, errors);
            ValidateCurtain(bottle, path, context, errors);
            positionedBy = positionedBy ?? (cabinetId != null ? "cabinet" : null);
            if (positionedBy == null)
                ValidatePosition(bottle.position, path, errors);
            else if (bottle.position != null && bottle.position.Length > 0)
                errors.Add($"{path}: {positionedBy} bottles are positioned by their {positionedBy}; remove the position.");

            if (isMagazine) return; // its balls are visibleBall + reserveBalls, never "balls"

            if (bottle.balls == null) return;

            if (bottle.capacity >= 1 && bottle.balls.Length > bottle.capacity)
                errors.Add($"{path}: {bottle.balls.Length} balls exceed capacity {bottle.capacity}.");

            for (int b = 0; b < bottle.balls.Length; b++)
            {
                BallData ball = bottle.balls[b];
                if (ball != null && (ball.type == BallTypes.Key || !string.IsNullOrEmpty(ball.keyVariant) || !string.IsNullOrEmpty(ball.targetCabinetId)))
                {
                    ValidateKeyBall(ball, $"{path}.balls[{b}]", b == bottle.balls.Length - 1, cabinetId, keys, errors);
                    continue;
                }
                if (ball != null && !string.IsNullOrEmpty(ball.type))
                    errors.Add($"{path}.balls[{b}]: unknown ball type '{ball.type}' (only \"{BallTypes.Key}\" is supported).");
                if (ball == null || string.IsNullOrWhiteSpace(ball.color))
                    errors.Add($"{path}.balls[{b}]: color is required.");
                else if (!context.ColorIds.Contains(ball.color))
                    errors.Add($"{path}.balls[{b}]: unknown color '{ball.color}'.");

                // A Mystery Ball must start under another ball; on top it would be revealed before play begins.
                if (ball != null && ball.mystery && b == bottle.balls.Length - 1)
                    errors.Add($"{path}.balls[{b}]: a Mystery Ball can't start as the top ball of its bottle (it would be revealed immediately); put a ball above it.");
            }
        }

        // A Color Reader is explicit (type + requiredColor) and only exists on capacity-4 bottles; never inferred or defaulted.
        private static void ValidateColorReader(BottleData bottle, string path, LevelValidationContext context, List<string> errors)
        {
            bool isReader = bottle.type == BottleTypes.ColorReader;
            bool hasRequiredColor = !string.IsNullOrWhiteSpace(bottle.requiredColor);

            if (!isReader)
            {
                if (hasRequiredColor)
                    errors.Add($"{path}: requiredColor is only valid on \"type\": \"{BottleTypes.ColorReader}\" bottles; " +
                               $"set the type or remove requiredColor.");
                return;
            }

            if (bottle.capacity != ColorReader.SupportedCapacity)
                errors.Add($"{path}: a Color Reader must have capacity {ColorReader.SupportedCapacity}, found {bottle.capacity}.");

            if (!hasRequiredColor)
                errors.Add($"{path}: a Color Reader needs a requiredColor (one of the level's color ids, e.g. \"red\").");
            else if (!context.ColorIds.Contains(bottle.requiredColor))
                errors.Add($"{path}: unknown requiredColor '{bottle.requiredColor}'.");
        }

        // A Curtain Bottle is explicit (type + curtainColor) and only exists on capacity-4 bottles; never inferred.
        private static void ValidateCurtain(BottleData bottle, string path, LevelValidationContext context, List<string> errors)
        {
            bool isCurtain = bottle.type == BottleTypes.Curtain;
            bool hasColor = !string.IsNullOrWhiteSpace(bottle.curtainColor);

            if (!isCurtain)
            {
                if (hasColor)
                    errors.Add($"{path}: curtainColor is only valid on \"type\": \"{BottleTypes.Curtain}\" bottles; " +
                               "set the type or remove curtainColor.");
                return;
            }

            if (bottle.capacity != Curtain.BottleCapacity)
                errors.Add($"{path}: a Curtain Bottle must have capacity {Curtain.BottleCapacity}, found {bottle.capacity}.");
            if (!hasColor)
                errors.Add($"{path}: a Curtain Bottle needs a curtainColor (the ball color that opens it, e.g. \"red\").");
            else if (!context.ColorIds.Contains(bottle.curtainColor))
                errors.Add($"{path}: unknown curtainColor '{bottle.curtainColor}'.");
        }

        // A Magazine Bottle is explicit (type + visibleBall); its reserve is optional and kept in file order. The counter
        // and the capacity follow from the balls, so neither is ever written by hand.
        private static void ValidateMagazine(BottleData bottle, string path, LevelValidationContext context, List<string> errors)
        {
            bool isMagazine = bottle.type == BottleTypes.Magazine;
            bool hasVisible = !string.IsNullOrWhiteSpace(bottle.visibleBall);
            int reserveCount = bottle.reserveBalls?.Length ?? 0;

            if (!isMagazine)
            {
                if (hasVisible || reserveCount > 0)
                    errors.Add($"{path}: visibleBall / reserveBalls are only valid on \"type\": \"{BottleTypes.Magazine}\" bottles; " +
                               "set the type or remove them.");
                return;
            }

            if (bottle.capacity != 0 && bottle.capacity != Magazine.VisibleCapacity)
                errors.Add($"{path}: a Magazine Bottle's capacity follows from its balls (its tube shows {Magazine.VisibleCapacity}); " +
                           $"remove capacity (found {bottle.capacity}).");
            if (bottle.balls != null && bottle.balls.Length > 0)
                errors.Add($"{path}: a Magazine Bottle has no \"balls\"; use visibleBall for the ball in the tube and reserveBalls for the hidden sequence.");

            if (!hasVisible)
                errors.Add($"{path}: a Magazine Bottle needs a visibleBall (the color of the ball its tube shows at the start, e.g. \"red\").");
            else if (!context.ColorIds.Contains(bottle.visibleBall))
                errors.Add($"{path}.visibleBall: unknown color '{bottle.visibleBall}'.");

            if (Magazine.VisibleCapacity + reserveCount > MaxCapacity)
                errors.Add($"{path}: a Magazine Bottle holds at most {MaxCapacity - Magazine.VisibleCapacity} reserve balls, found {reserveCount}.");
            for (int i = 0; i < reserveCount; i++)
            {
                string color = bottle.reserveBalls[i];
                if (string.IsNullOrWhiteSpace(color))
                    errors.Add($"{path}.reserveBalls[{i}]: color is required.");
                else if (!context.ColorIds.Contains(color))
                    errors.Add($"{path}.reserveBalls[{i}]: unknown color '{color}'.");
            }
        }

        private static void ValidateKeyBall(BallData ball, string path, bool isTop, string cabinetId,
                                            List<KeyReference> keys, List<string> errors)
        {
            if (ball.type != BallTypes.Key)
                errors.Add($"{path}: keyVariant / targetCabinetId are only valid on \"type\": \"{BallTypes.Key}\" balls.");
            if (!string.IsNullOrEmpty(ball.color))
                errors.Add($"{path}: a Key Ball has no color; remove \"color\".");
            if (ball.mystery)
                errors.Add($"{path}: a Key Ball can't be a Mystery Ball.");
            if (string.IsNullOrWhiteSpace(ball.keyVariant))
                errors.Add($"{path}: a Key Ball needs a keyVariant ({string.Join(", ", LockVariants.All)}).");
            else if (!LockVariants.IsKnown(ball.keyVariant))
                errors.Add($"{path}: unknown keyVariant '{ball.keyVariant}' (expected {string.Join(", ", LockVariants.All)}).");
            if (string.IsNullOrWhiteSpace(ball.targetCabinetId))
                errors.Add($"{path}: a Key Ball needs a targetCabinetId (the cabinet it opens).");
            // Activation happens when a move exposes the key; on top it would open the cabinet before play begins.
            if (isTop)
                errors.Add($"{path}: a Key Ball can't start as the top ball of its bottle (it would open its cabinet immediately); put a ball above it.");

            keys.Add(new KeyReference(path, ball.keyVariant, ball.targetCabinetId, cabinetId));
        }

        private static List<int> SortedCapacities(ISet<int> capacities)
        {
            var sorted = new List<int>(capacities);
            sorted.Sort();
            return sorted;
        }

        private static void ValidatePosition(float[] position, string path, List<string> errors)
        {
            if (position == null || position.Length != 2)
            {
                errors.Add($"{path}: position must be [x, y].");
                return;
            }

            for (int axis = 0; axis < 2; axis++)
            {
                float value = position[axis];
                if (float.IsNaN(value) || value < 0f || value > 1f)
                    errors.Add($"{path}: position[{axis}] must be in the normalized range 0..1, found {value}.");
            }
        }
    }
}
