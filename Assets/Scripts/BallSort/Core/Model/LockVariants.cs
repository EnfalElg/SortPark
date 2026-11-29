using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// The key / lock variants the artwork provides. A key opens only the cabinet it names, and that cabinet's lock
    /// must be of the same variant (checked by <see cref="LevelValidator"/>).
    /// </summary>
    public static class LockVariants
    {
        public const string Red = "red";
        public const string Blue = "blue";
        public const string Green = "green";

        public static readonly IReadOnlyList<string> All = new[] { Red, Blue, Green };

        public static bool IsKnown(string variant) => variant == Red || variant == Blue || variant == Green;
    }
}
