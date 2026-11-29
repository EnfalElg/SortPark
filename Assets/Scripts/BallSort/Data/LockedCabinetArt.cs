using System;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The Locked Cabinet / Key Ball artwork from Assets/Sprites/AnahtarVeKilitliKapi, wired by
    /// Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet: per key/lock variant the key, the intact lock and its broken pieces,
    /// and the cabinet's broken fragments with where each one sits on the housing.
    /// </summary>
    [CreateAssetMenu(fileName = "LockedCabinetArt", menuName = "Ball Sort/Locked Cabinet Art")]
    public sealed class LockedCabinetArt : ScriptableObject
    {
        [Serializable]
        public sealed class LockPiece
        {
            public Sprite sprite;
            [Tooltip("Where the piece sits on the intact lock, in lock widths from its center.")]
            public Vector2 offset;
        }

        [Serializable]
        public sealed class Variant
        {
            [Tooltip("One of the key / lock variant ids (red, blue, green).")]
            public string id;
            public Sprite key;
            public Sprite lockSprite;
            public LockPiece[] pieces;
        }

        public enum FragmentAnchor
        {
            LeftEdge,
            RightEdge,
            AlongTop
        }

        [Serializable]
        public sealed class CabinetFragment
        {
            public Sprite sprite;
            public FragmentAnchor anchor;
            [Tooltip("Fragment center in housing pixels: x from its edge (inward), y from the bottom.")]
            public Vector2 position;
            [Tooltip("AlongTop only: repeat every this many housing pixels across the opening.")]
            public float spacing;
        }

        [SerializeField] private Variant[] variants = new Variant[0];
        [SerializeField] private CabinetFragment[] housingFragments = new CabinetFragment[0];
        [Tooltip("Pieces of the door, bursting out of the top of the housing after it has retracted.")]
        [SerializeField] private Sprite[] doorChunks = new Sprite[0];

        public CabinetFragment[] HousingFragments => housingFragments;
        public Sprite[] DoorChunks => doorChunks;

        public bool TryGetVariant(string id, out Variant variant)
        {
            foreach (Variant v in variants)
            {
                if (v != null && v.id == id)
                {
                    variant = v;
                    return true;
                }
            }
            variant = null;
            return false;
        }
    }
}
