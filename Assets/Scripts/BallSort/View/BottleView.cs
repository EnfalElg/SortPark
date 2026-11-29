using System;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Visual representation of one <see cref="Bottle"/>: shows the dedicated artwork of its capacity
    /// (<see cref="BottleSpriteSet"/>), uniformly scaled to the board's bottle width (never stretched for its capacity),
    /// sizes its touch area, and exposes world-space slot / mouth positions. The root transform is the visible
    /// bottom-center of the bottle. Keep the root's scale at 1; size comes from <see cref="BoardMetrics"/> (one board
    /// scale for every bottle and ball).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class BottleView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Tooltip("The artwork per capacity. Assigned by Tools ▸ Ball Sort ▸ Set Up Bottle Sprites; without it the sprite below is stretched to the capacity.")]
        [SerializeField] private BottleSpriteSet sprites;

        [Tooltip("Normalized rect (0..1, origin bottom-left) of the visible bottle inside the sprite, excluding transparent padding " +
                 "(replaced by the capacity's own when the artwork set has it).")]
        // Default matches 'Orj bottle_0': outline x 40-840, y 55-2492 inside the 883 x 2541 px slice.
        [SerializeField] private Rect visibleRect = new Rect(0.0453f, 0.0216f, 0.9071f, 0.9595f);

        [Tooltip("Extra touch area at board scale 1. X: added on each side. Y: added above the mouth (covers the hovering ball).")]
        [SerializeField] private Vector2 touchPadding = new Vector2(0.15f, 1.2f);

        [Tooltip("Lid and completion light (optional).")]
        [SerializeField] private BottleCompletionView completion;

        private float firstSlotY;
        private float slotStep;
        private float bodyHeight;

        public Bottle Bottle { get; private set; }

        /// <summary>Own artwork and slot geometry (e.g. a Magazine Bottle), found on the root; null for ordinary bottles.</summary>
        public IBottleShape Shape { get; private set; }

        /// <summary>Balls visibly rest on each other, so landings squash the ball below (false for a Magazine Bottle).</summary>
        public bool ShowsStack => Shape == null || Shape.ShowsStack;

        /// <summary>Visible bottle width in world units at the current board scale (root scale 1).</summary>
        public float Width { get; private set; }

        /// <summary>
        /// Raised at the end of every <see cref="Configure"/> (level build, board rescale), so attachments sized from
        /// the bottle (e.g. a Color Reader) can refit.
        /// </summary>
        public event Action<BottleView> Configured;

        /// <summary>The bottle's own lid, if any (see <see cref="IBottleMouthGate"/>). Null for ordinary bottles.</summary>
        public IBottleMouthGate MouthGate { get; private set; }

        /// <summary>
        /// Fits a lid of its own on this bottle (null removes it). Such a bottle closes itself, so its completion never
        /// shows the cap; the completion light still plays.
        /// </summary>
        public void AttachMouthGate(IBottleMouthGate gate)
        {
            MouthGate = gate;
            if (completion != null) completion.SetCapEnabled(gate == null);
        }

        /// <summary>
        /// Forgets <paramref name="gate"/> if it is the attached one (e.g. it is being destroyed with the bottle). The
        /// completion appearance is left as it is.
        /// </summary>
        public void DetachMouthGate(IBottleMouthGate gate)
        {
            if (ReferenceEquals(MouthGate, gate)) MouthGate = null;
        }

        /// <summary>Whether completing this bottle shows the completion cap.</summary>
        public bool ShowsCompletionCap => completion != null && completion.IsCapEnabled;

        public Vector3 MouthPosition => transform.TransformPoint(new Vector3(0f, bodyHeight, 0f));

        /// <summary>Mouth height above the bottle's visible bottom, in world units at the current board scale.</summary>
        public float MouthHeight => bodyHeight;

        public Vector3 GetSlotPosition(int index)
        {
            if (Shape != null) return transform.TransformPoint(Shape.GetSlotLocalPosition(index));
            return transform.TransformPoint(new Vector3(0f, firstSlotY + index * slotStep, 0f));
        }

        public void Configure(Bottle bottle, BoardMetrics layout)
        {
            Bottle = bottle;
            Width = layout.BottleWidth;

            float diameter = layout.BallDiameter;
            slotStep = diameter + layout.BallSpacing;
            firstSlotY = layout.BottleBottomPadding + diameter * 0.5f;
            bodyHeight = layout.BottleBodyHeight(bottle.Capacity);

            if (Shape == null) Shape = GetComponent<IBottleShape>();
            if (Shape != null)
            {
                Shape.Fit(bottle, layout, out float width, out bodyHeight);
                Width = width;
            }
            else if (HasValidSpriteHierarchy())
            {
                FitSprite(layout.BottleWidth, bodyHeight, UseArtwork(bottle.Capacity));
            }

            BoxCollider2D touchArea = GetComponent<BoxCollider2D>();
            Vector2 padding = touchPadding * layout.Scale;
            float touchHeight = bodyHeight + padding.y;
            touchArea.size = new Vector2(Width + padding.x * 2f, touchHeight);
            touchArea.offset = new Vector2(0f, touchHeight * 0.5f);

            // The completion parts may sit on a child placed by the shape (e.g. a Magazine Bottle's tube axis).
            if (completion != null)
                completion.Configure(layout, completion.transform == transform ? bodyHeight : bodyHeight - completion.transform.localPosition.y);

            Configured?.Invoke(this);
        }

        /// <summary>Whether the lid is shown (closed or closing). Without a completion view, mirrors the model.</summary>
        public bool IsLidClosed => completion != null ? completion.IsClosed : Bottle != null && Bottle.IsCompleted;

        /// <summary>
        /// After an undo: makes the lid match the model without replaying the completion. A bottle that is no longer
        /// completed loses its lid (short lift-off, effects stopped); one that is completed shows it closed at once.
        /// Returns whether anything changed. (Future per-bottle blocker visuals sync here too.)
        /// </summary>
        public bool SyncCompletionAfterUndo()
        {
            // A Magazine Bottle never completes; its cap follows its exhaustion (MagazineBottleView).
            if (completion == null || Bottle.IsMagazine || IsLidClosed == Bottle.IsCompleted) return false;
            if (Bottle.IsCompleted) completion.SetClosedImmediate(true);
            else completion.PlayRemove();
            return true;
        }

        /// <summary>Shows the lid closed or hidden without animation (level load, resync, snapshot restore).</summary>
        public void SetCompletedImmediate(bool completed)
        {
            if (completion != null) completion.SetClosedImmediate(completed);
        }

        /// <summary>Lifts the lid off (no replay of the completion), e.g. an Undo reopened the bottle.</summary>
        public void RemoveCompletion()
        {
            if (completion != null) completion.PlayRemove();
        }

        /// <summary>Plays the completion effect; <paramref name="onComplete"/> fires once the lid has settled.</summary>
        public void PlayCompletion(Action onComplete)
        {
            if (completion != null) completion.PlayClose(onComplete);
            else onComplete?.Invoke();
        }

        // FitSprite writes localPosition/localScale of the renderer's transform. If that transform were the root,
        // it would overwrite the bottle's world position and scale, so the renderer must live on a child.
        private bool HasValidSpriteHierarchy()
        {
            if (spriteRenderer == null)
            {
                Debug.LogError($"{name}: BottleView has no SpriteRenderer assigned.", this);
                return false;
            }

            Transform spriteTransform = spriteRenderer.transform;
            if (spriteTransform == transform || !spriteTransform.IsChildOf(transform))
            {
                Debug.LogError($"{name}: the bottle SpriteRenderer must be on a child GameObject (e.g. 'Sprite'), " +
                               "not on the BottleView root. Sprite fitting skipped.", this);
                return false;
            }

            return true;
        }

        /// <summary>The capacity whose dedicated artwork is shown (0 when none: the sprite is stretched to the capacity).</summary>
        public int ArtworkCapacity { get; private set; }

        public SpriteRenderer SpriteRenderer => spriteRenderer;

        // Shows the capacity's own artwork; false (logged) when the set has none for it, so it is stretched as before.
        private bool UseArtwork(int capacity)
        {
            ArtworkCapacity = 0;
            if (sprites == null) return false;
            if (!sprites.TryGet(capacity, out BottleSpriteSet.Entry entry))
            {
                Debug.LogError($"{name}: no bottle artwork for capacity {capacity} (supported: {string.Join(", ", sprites.CreateCapacitySet())}).", this);
                return false;
            }
            spriteRenderer.sprite = entry.sprite;
            visibleRect = entry.visibleRect;
            ArtworkCapacity = capacity;
            return true;
        }

        // With the capacity's own artwork: one uniform scale from the bottle width (its height follows its proportions,
        // which the layout's body height already is). Without: stretched to the capacity's formula height.
        private void FitSprite(float width, float height, bool artwork)
        {
            Transform spriteTransform = spriteRenderer.transform;
            Bounds bounds = spriteRenderer.sprite.bounds;

            float visibleWidth = bounds.size.x * visibleRect.width;
            float visibleHeight = bounds.size.y * visibleRect.height;
            float visibleCenterX = bounds.min.x + bounds.size.x * (visibleRect.x + visibleRect.width * 0.5f);
            float visibleBottom = bounds.min.y + bounds.size.y * visibleRect.y;

            float scaleX = width / visibleWidth;
            float scaleY = artwork ? scaleX : height / visibleHeight;

            spriteTransform.localRotation = Quaternion.identity;
            spriteTransform.localScale = new Vector3(scaleX, scaleY, 1f);
            spriteTransform.localPosition = new Vector3(-visibleCenterX * scaleX, -visibleBottom * scaleY, 0f);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (spriteRenderer != null && spriteRenderer.transform == transform)
                Debug.LogWarning($"{name}: move the SpriteRenderer to a child GameObject; BottleView sizes it via its transform.", this);
        }

        private void OnDrawGizmosSelected()
        {
            if (Bottle == null) return;
            Gizmos.color = Color.yellow;
            for (int i = 0; i < Bottle.Capacity; i++)
                Gizmos.DrawWireSphere(GetSlotPosition(i), slotStep * 0.1f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(MouthPosition + Vector3.left * 0.5f, MouthPosition + Vector3.right * 0.5f);
        }
#endif
    }
}
