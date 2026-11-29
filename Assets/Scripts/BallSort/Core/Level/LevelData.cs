using System;

namespace BallSort
{
    // JSON data-transfer objects. Field names are the JSON keys, so they use lowerCamelCase public fields
    // (required by Unity's JsonUtility). Missing reference fields stay null and are reported by LevelValidator.

    [Serializable]
    public sealed class LevelData
    {
        public int schemaVersion;
        public string id;
        public BottleData[] bottles;

        /// <summary>Optional. Locked Cabinets, each holding its own bottles (laid out automatically inside it).</summary>
        public CabinetData[] cabinets;

        /// <summary>Optional. Pressure Buttons, each with the bottle it controls (see <see cref="PressureButtonData"/>).</summary>
        public PressureButtonData[] pressureButtons;
    }

    /// <summary>
    /// A Pressure Button and the bottle it controls: one short capacity-1 <see cref="button"/> bottle (any color may rest
    /// on it; at most one ball, usually none) and a standard <see cref="controlledBottle"/> that is only playable while
    /// the button holds a ball. Both are drawn as one fixed mechanism (short tube, bridge, long tube on one base), so the
    /// pair has one <see cref="position"/>; the two bottles have their own ids and balls but no positions of their own.
    /// </summary>
    [Serializable]
    public sealed class PressureButtonData
    {
        public string id;

        /// <summary>
        /// Normalized [x, y] of the whole assembly: the bottom-center of its shared base (like every bottle's anchor).
        /// Both bottles stand at fixed offsets from it.
        /// </summary>
        public float[] position;

        /// <summary>id and optionally its one ball. Capacity is 1 (omit it); no position.</summary>
        public BottleData button;

        /// <summary>A standard bottle: id, capacity (<see cref="PressureButton.ControlledCapacity"/>), balls; no position.</summary>
        public BottleData controlledBottle;
    }

    /// <summary>
    /// A Locked Cabinet: one layout element at <see cref="position"/> hiding 1-5 capacity-4 bottles (left to right in
    /// file order, positioned automatically). Opened by the Key Ball whose <see cref="BallData.targetCabinetId"/> is
    /// this <see cref="id"/>; its <see cref="lockVariant"/> must match the key's.
    /// </summary>
    [Serializable]
    public sealed class CabinetData
    {
        public string id;

        /// <summary>One of <see cref="LockVariants"/>.</summary>
        public string lockVariant;

        /// <summary>Normalized [x, y] of the cabinet's bottom-center, like a bottle position.</summary>
        public float[] position;

        /// <summary>The hidden bottles: id, capacity 4 and balls; no position (it comes from the cabinet).</summary>
        public BottleData[] bottles;
    }

    [Serializable]
    public sealed class BottleData
    {
        public string id;

        /// <summary>Optional. Defaults to <see cref="BottleTypes.Standard"/>.</summary>
        public string type;

        /// <summary>
        /// Color Reader bottles only (<see cref="BottleTypes.ColorReader"/>): the only ball color the bottle accepts.
        /// Required for that type, invalid on any other.
        /// </summary>
        public string requiredColor;

        /// <summary>
        /// Curtain Bottle only (required there): the ball color whose completed bottle opens the curtain, and the
        /// curtain's own color. Unrelated to the hidden balls.
        /// </summary>
        public string curtainColor;

        /// <summary>
        /// Required for every bottle except a Magazine Bottle, whose capacity follows from its balls (omit it, or give 1:
        /// the one ball its tube shows).
        /// </summary>
        public int capacity;

        /// <summary>
        /// Normalized [x, y] of the bottle's bottom-center inside the level's reference board:
        /// (0, 0) = bottom-left, (1, 1) = top-right.
        /// </summary>
        public float[] position;

        /// <summary>Bottom to top. Null or empty = empty bottle. Not used by a Magazine Bottle.</summary>
        public BallData[] balls;

        /// <summary>
        /// Magazine Bottle only (<see cref="BottleTypes.Magazine"/>, required there): color of the one ball its tube shows
        /// at the start.
        /// </summary>
        public string visibleBall;

        /// <summary>
        /// Magazine Bottle only (optional there): colors of the hidden reserve, in the exact order they rise into the tube
        /// (first = next). Never shuffled; the counter shows how many are left, so it is never written in the file.
        /// </summary>
        public string[] reserveBalls;
    }

    [Serializable]
    public sealed class BallData
    {
        /// <summary>The real color. For a Mystery Ball it is predetermined here and revealed in play. None for a Key Ball.</summary>
        public string color;

        /// <summary>Optional. True = Mystery Ball: shown hidden until it becomes the top ball of its bottle.</summary>
        public bool mystery;

        /// <summary>Optional. <see cref="BallTypes.Key"/> = Key Ball (needs <see cref="keyVariant"/> and <see cref="targetCabinetId"/>).</summary>
        public string type;

        /// <summary>Key Ball only: one of <see cref="LockVariants"/>.</summary>
        public string keyVariant;

        /// <summary>Key Ball only: id of the cabinet the key opens (its lock must be the same variant).</summary>
        public string targetCabinetId;
    }

    public static class BallTypes
    {
        public const string Key = "keyBall";
    }

    public static class BottleTypes
    {
        public const string Standard = "standard";

        /// <summary>Accepts only balls of its <see cref="BottleData.requiredColor"/> (see <see cref="BallSort.ColorReader"/>).</summary>
        public const string ColorReader = "colorReader";

        /// <summary>
        /// Source-only ball elevator showing one ball (<see cref="BottleData.visibleBall"/>) over a hidden, fixed reserve
        /// (<see cref="BottleData.reserveBalls"/>); see <see cref="BallSort.Magazine"/>.
        /// </summary>
        public const string Magazine = "magazineBottle";

        /// <summary>
        /// A capacity-4 bottle hidden behind a curtain of <see cref="BottleData.curtainColor"/> until a bottle is completed
        /// in that color (see <see cref="BallSort.Curtain"/>).
        /// </summary>
        public const string Curtain = "curtainBottle";
    }
}
