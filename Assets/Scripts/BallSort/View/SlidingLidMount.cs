using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Places a sliding lid on a bottle opening: one uniform scale from the opening width (the artwork keeps its
    /// proportions) and a position relative to the opening center. Knows nothing about a specific bottle type;
    /// the caller passes the opening in the parent's local space, e.g. for a <see cref="BottleView"/>:
    /// <code>mount.Attach(view.transform, view.transform.InverseTransformPoint(view.MouthPosition), metrics.BottleWidth);</code>
    /// Call it again whenever the bottle is resized (board scale, capacity).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SlidingLidMount : MonoBehaviour
    {
        [Tooltip("Visible rim width in lid-local units, measured from the artwork by the builder (transparent padding excluded).")]
        [Min(0.01f)] [SerializeField] private float rimWidth = 1f;

        [Tooltip("Overall size: rim width relative to the opening width (1 = rim exactly as wide as the opening).")]
        [Range(0.3f, 2f)] [SerializeField] private float widthRatio = 1f;

        [Tooltip("Lid center relative to the opening center, in opening widths (X right, Y up).")]
        [SerializeField] private Vector2 offset;

        public float RimWidth => rimWidth;

        /// <summary>Parents the lid to <paramref name="parent"/> and fits it to the opening (see <see cref="Fit"/>).</summary>
        public void Attach(Transform parent, Vector3 openingCenter, float openingWidth)
        {
            transform.SetParent(parent, false);
            Fit(openingCenter, openingWidth);
        }

        /// <param name="openingCenter">Center of the opening in the parent's local space.</param>
        /// <param name="openingWidth">Width of the opening in the parent's local units.</param>
        public void Fit(Vector3 openingCenter, float openingWidth)
        {
            if (openingWidth <= 0f)
            {
                Debug.LogError($"{name}: opening width must be positive.", this);
                return;
            }

            float scale = openingWidth * widthRatio / rimWidth;
            transform.localRotation = Quaternion.identity;
            transform.localScale = new Vector3(scale, scale, 1f);
            transform.localPosition = openingCenter + (Vector3)(offset * openingWidth);
        }
    }
}
