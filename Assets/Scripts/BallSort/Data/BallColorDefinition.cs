using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Visual definition of a ball color. Game rules match balls by <see cref="Id"/> (the id used in level JSON),
    /// never by RGB value or sprite.
    /// </summary>
    [CreateAssetMenu(fileName = "BallColor", menuName = "Ball Sort/Ball Color")]
    public sealed class BallColorDefinition : ScriptableObject
    {
        [Tooltip("Color id used in level JSON, e.g. \"red\". Case-sensitive and unique within the ColorCatalog.")]
        [SerializeField] private string id;

        [Tooltip("Fully colored ball sprite, rendered untinted.")]
        [SerializeField] private Sprite sprite;

        [Tooltip("Reference color for UI/VFX. Not applied to the ball sprite.")]
        [SerializeField] private Color tint = Color.white;

        public string Id => id;
        public Sprite Sprite => sprite;
        public Color Tint => tint;
    }
}
