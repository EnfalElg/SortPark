using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>Maps the color ids used in level JSON to their <see cref="BallColorDefinition"/> visuals.</summary>
    [CreateAssetMenu(fileName = "ColorCatalog", menuName = "Ball Sort/Color Catalog")]
    public sealed class ColorCatalog : ScriptableObject
    {
        [SerializeField] private List<BallColorDefinition> colors = new List<BallColorDefinition>();

        private Dictionary<string, BallColorDefinition> lookup;

        public bool TryGet(string colorId, out BallColorDefinition definition)
        {
            EnsureLookup();
            if (colorId != null) return lookup.TryGetValue(colorId, out definition);
            definition = null;
            return false;
        }

        public HashSet<string> CreateIdSet()
        {
            EnsureLookup();
            return new HashSet<string>(lookup.Keys, StringComparer.Ordinal);
        }

        private void OnEnable() => lookup = null;

        private void EnsureLookup()
        {
            if (lookup != null) return;

            lookup = new Dictionary<string, BallColorDefinition>(StringComparer.Ordinal);
            foreach (BallColorDefinition color in colors)
            {
                if (color == null) continue;

                if (string.IsNullOrWhiteSpace(color.Id))
                    Debug.LogError($"{name}: color '{color.name}' has no id and is ignored.", color);
                else if (!lookup.TryAdd(color.Id, color))
                    Debug.LogError($"{name}: duplicate color id '{color.Id}' ('{color.name}' ignored).", color);
            }
        }

#if UNITY_EDITOR
        private void OnValidate() => lookup = null;
#endif
    }
}
