using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The game's one UI font (Lilita One), for every text built in code. Scene and prefab texts reference the font
    /// asset directly (Tools ▸ Ball Sort ▸ Set Up Profile, Out of Moves and Font assigns it). Read from
    /// Resources/<see cref="UiFontSettings.ResourceName"/>; without it the built-in font is used, so text never vanishes.
    /// </summary>
    public static class GameFonts
    {
        private static Font main;
        private static bool loaded;

        public static Font Main
        {
            get
            {
                if (!loaded || main == null)
                {
                    loaded = true;
                    var settings = Resources.Load<UiFontSettings>(UiFontSettings.ResourceName);
                    main = settings != null && settings.Main != null ? settings.Main : Builtin;
                }
                return main;
            }
        }

        public static Font Builtin => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary><paramref name="font"/> unless it is empty or the old built-in default, then <see cref="Main"/>.</summary>
        public static Font Or(Font font) => font == null || IsBuiltin(font) ? Main : font;

        public static bool IsBuiltin(Font font) => font != null && (font.name == "LegacyRuntime" || font.name == "Arial");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            main = null;
            loaded = false;
        }
    }
}
