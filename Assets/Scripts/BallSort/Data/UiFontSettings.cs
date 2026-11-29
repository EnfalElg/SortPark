using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The UI font asset (<see cref="GameFonts.Main"/>), in Resources so code-built UI in every scene uses the same font.
    /// Glyphs the font lacks (e.g. Turkish ğ ş İ, ₺) come from the fallbacks set on the font's importer (Titan One, then
    /// the device's system font).
    /// </summary>
    [CreateAssetMenu(fileName = "UiFont", menuName = "Ball Sort/UI Font")]
    public sealed class UiFontSettings : ScriptableObject
    {
        public const string ResourceName = "UiFont";

        [SerializeField] private Font main;

        public Font Main => main;

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetMain(Font font) => main = font;
#endif
    }
}
