using UnityEngine;

namespace BallSort
{
    /// <summary>The cabinet housing breaking into its supplied fragments once the door has retracted.</summary>
    [CreateAssetMenu(fileName = "CabinetFragmentSettings", menuName = "Ball Sort/Cabinet Fragment Settings")]
    public sealed class CabinetFragmentSettings : ScriptableObject
    {
        [Tooltip("Door chunks (from the retracted door) bursting out of the top of the housing, per bottle.")]
        [Range(0, 6)] [SerializeField] private int doorChunksPerBottle = 3;
        [Tooltip("Brief white flash on the housing as it breaks.")]
        [Range(0f, 1f)] [SerializeField] private float flashOpacity = 0.55f;
        [Min(0.01f)] [SerializeField] private float flashDuration = 0.18f;
        [Tooltip("Sorting order of the fragments: in front of bottles and balls while they fly.")]
        [SerializeField] private int sortingOrder = 8;
        [SerializeField] private FragmentBurstSettings fragments =
            new FragmentBurstSettings(3.4f, new Vector2(0f, 2.2f), 1.6f, 2.4f,
                                      16f, 300f, 0.45f, 0.5f, 0.5f, 0.12f);

        public int DoorChunksPerBottle => doorChunksPerBottle;
        public float FlashOpacity => flashOpacity;
        public float FlashDuration => flashDuration;
        public int SortingOrder => sortingOrder;
        public FragmentBurstSettings Fragments => fragments;
    }
}
