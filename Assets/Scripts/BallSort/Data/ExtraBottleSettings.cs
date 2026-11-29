using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Extra Bottle booster: the bottle it adds, how rows are recognised, and the insertion animation.
    /// No economy yet: the booster is free, limited only by room for another bottle at the current board scale.
    /// </summary>
    [CreateAssetMenu(fileName = "ExtraBottleSettings", menuName = "Ball Sort/Extra Bottle Settings")]
    public sealed class ExtraBottleSettings : ScriptableObject
    {
        [Header("Bottle")]
        [Range(1, 12)] [SerializeField] private int capacity = 4;

        [Header("Row layout (normalized)")]
        [Tooltip("Bottles whose normalized y differs by at most this much form one row.")]
        [Range(0f, 0.2f)] [SerializeField] private float rowTolerance = 0.02f;
        [Tooltip("Spacing used when the chosen row has a single bottle and no other row has two to measure from.")]
        [Range(0.05f, 1f)] [SerializeField] private float defaultRowSpacing = 0.3f;

        [Header("Existing bottles: slide (and rescale)")]
        [Min(0.05f)] [SerializeField] private float shiftDuration = 0.45f;
        [SerializeField] private Ease shiftEase = Ease.InOutSine;
        [Tooltip("Delay between neighbouring bottles starting to slide. Dropped automatically if it would make bottles overlap.")]
        [Range(0f, 0.1f)] [SerializeField] private float shiftStagger = 0.03f;

        [Header("New bottle: enter")]
        [Tooltip("When the new bottle starts appearing, measured from the start of the slide.")]
        [Min(0f)] [SerializeField] private float enterDelay = 0.22f;
        [Min(0.05f)] [SerializeField] private float enterDuration = 0.32f;
        [SerializeField] private Ease enterMoveEase = Ease.OutCubic;
        [Tooltip("The new bottle rises from this far below its place (board scale 1).")]
        [Min(0f)] [SerializeField] private float enterRise = 0.45f;
        [Tooltip("Starting scale of the new bottle.")]
        [Range(0.1f, 1f)] [SerializeField] private float enterStartScale = 0.6f;
        [Tooltip("Overshoot of the final settle (DOTween OutBack amplitude). Small values read as a soft bounce.")]
        [Range(0f, 3f)] [SerializeField] private float settleOvershoot = 1.2f;

        [Header("New bottle: spawn effect")]
        [Tooltip("Glitter and glow played as the new bottle rises in. Assigned by Tools ▸ Ball Sort ▸ Rebuild Extra Bottle Spawn VFX.")]
        [SerializeField] private ExtraBottleSpawnVFX spawnVfx;

        public int Capacity => capacity;
        public float RowTolerance => rowTolerance;
        public float DefaultRowSpacing => defaultRowSpacing;

        public float ShiftDuration => shiftDuration;
        public Ease ShiftEase => shiftEase;
        public float ShiftStagger => shiftStagger;

        public float EnterDelay => enterDelay;
        public float EnterDuration => enterDuration;
        public Ease EnterMoveEase => enterMoveEase;
        public float EnterRise => enterRise;
        public float EnterStartScale => enterStartScale;
        public float SettleOvershoot => settleOvershoot;
        public ExtraBottleSpawnVFX SpawnVfx => spawnVfx;
    }
}
