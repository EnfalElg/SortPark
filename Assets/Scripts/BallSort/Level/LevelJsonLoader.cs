using System;
using UnityEngine;

namespace BallSort
{
    /// <summary>Parses level JSON into <see cref="LevelData"/>. Parsing only; validation is <see cref="LevelValidator"/>.</summary>
    public static class LevelJsonLoader
    {
        public static bool TryParse(string json, out LevelData level, out string error)
        {
            level = null;
            error = null;

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Level JSON is empty.";
                return false;
            }

            try
            {
                level = JsonUtility.FromJson<LevelData>(json);
            }
            catch (ArgumentException exception)
            {
                error = $"Malformed level JSON: {exception.Message}";
                return false;
            }

            if (level == null)
            {
                error = "Level JSON did not contain an object.";
                return false;
            }

            return true;
        }
    }
}
