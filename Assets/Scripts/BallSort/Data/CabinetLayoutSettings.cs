using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Layout of the five Locked Cabinet sizes (1-5 capacity-4 bottles) at board scale 1: the gap between
    /// neighbouring bottles per size and the free space around them. The cabinet's size and every bottle position are
    /// computed from these (<see cref="CabinetLayout"/>); designers never place cabinet bottles by hand. The artwork
    /// proportions are measured from the housing PNG by Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.
    /// </summary>
    [CreateAssetMenu(fileName = "CabinetLayoutSettings", menuName = "Ball Sort/Cabinet Layout Settings")]
    public sealed class CabinetLayoutSettings : ScriptableObject
    {
        [Header("Bottles inside (world units at board scale 1)")]
        [Tooltip("Gap between neighbouring bottles for a cabinet of 1, 2, 3, 4 and 5 bottles (the first is unused).")]
        [SerializeField] private float[] gaps = { 0f, 0.2f, 0.18f, 0.16f, 0.14f };
        [Tooltip("Free space between the outer bottles and the posts.")]
        [Min(0f)] [SerializeField] private float sidePadding = 0.14f;
        [Tooltip("Free space between the bottle mouths and the top bar.")]
        [Min(0f)] [SerializeField] private float topClearance = 0.12f;
        [Tooltip("Bottle bottoms above the cabinet's bottom edge; keeps them behind the door, whose lower edge is above the feet.")]
        [Min(0f)] [SerializeField] private float bottomPadding = 0.16f;

        [Header("Lock")]
        [Tooltip("Lock width in bottle widths (the same for every cabinet size).")]
        [Range(0.2f, 1.2f)] [SerializeField] private float lockWidth = 0.56f;
        [Tooltip("Lock center height, as a fraction of the cabinet height.")]
        [Range(0.2f, 0.8f)] [SerializeField] private float lockHeight = 0.5f;

        [Header("Housing artwork (pixels, measured by the builder)")]
        [SerializeField] private float artWidth = 1482f;
        [SerializeField] private float artHeight = 4461f;
        [Tooltip("Post width on each side of the opening.")]
        [SerializeField] private float leftPost = 178f;
        [SerializeField] private float rightPost = 179f;
        [Tooltip("Top bar height above the opening.")]
        [SerializeField] private float topBar = 281f;
        [Tooltip("Door edges inside the housing: left, right, top, bottom insets.")]
        [SerializeField] private Vector4 doorInsets = new Vector4(21f, 21f, 208f, 132f);

        public float LockWidth => lockWidth;
        public float LockHeight => lockHeight;
        public Vector4 DoorInsets => doorInsets;

        public CabinetArtGeometry Art => new CabinetArtGeometry(artWidth, artHeight, leftPost, rightPost, topBar);

        public CabinetLayoutRules Rules => new CabinetLayoutRules(gaps, sidePadding, topClearance, bottomPadding, Art);

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (gaps == null || gaps.Length != Cabinet.MaxBottles) System.Array.Resize(ref gaps, Cabinet.MaxBottles);
        }
#endif
    }
}
