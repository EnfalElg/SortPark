using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The bottle controlled by a Pressure Button: an ordinary bottle (standard slots, mouth, touch area, completion light)
    /// whose glass is drawn by its assembly (<see cref="PressureButtonView"/>), the long tube there, so it has no sprite of
    /// its own. The layout stands it at the assembly's fixed offset, where this geometry and the long tube coincide; its
    /// lid is the assembly's (<see cref="PressureLidController"/>).
    ///
    /// Hierarchy (PressureControlledBottle prefab, built by Tools ▸ Ball Sort ▸ Rebuild Pressure Button from the Bottle
    /// prefab without its glass sprite):
    ///   PressureControlledBottle - BottleView, BoxCollider2D, BottleCompletionView, this; root = visible bottom-center
    ///   ├─ Lid / CompletionLight - the standard completion parts (the cap stays hidden: the SlidingLid closes it)
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BottleView))]
    public sealed class PressureControlledBottleView : MonoBehaviour, IBottleShape
    {
        private float firstSlotY;
        private float slotStep;

        public bool ShowsStack => true;

        public void Fit(Bottle bottle, BoardMetrics metrics, out float width, out float mouthHeight)
        {
            slotStep = metrics.BallDiameter + metrics.BallSpacing;
            firstSlotY = metrics.BottleBottomPadding + metrics.BallDiameter * 0.5f;
            width = metrics.BottleWidth;
            mouthHeight = metrics.BottleBodyHeight(bottle.Capacity);
        }

        public Vector3 GetSlotLocalPosition(int index) => new Vector3(0f, firstSlotY + index * slotStep, 0f);
    }
}
