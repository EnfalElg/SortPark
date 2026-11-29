using System;
using DG.Tweening;
using DG.Tweening.Core;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Visual representation of one <see cref="Ball"/>.
    ///
    /// Hierarchy (required):
    ///   BallView (root)      - position only. Root transform position == logical ball center.
    ///   └─ DeformPivot       - scale only (squash / stretch). Placed at the ball's bottom contact point.
    ///      ├─ Sprite         - SpriteRenderer (real color), offset so the visible ball sits on the pivot.
    ///      └─ MysterySprite  - optional SpriteRenderer shown while a Mystery Ball is hidden (same layout).
    ///
    /// Tween ownership: at most one motion tween (position + deform), one reaction tween (deform only) and one
    /// reveal tween (the two sprites' transforms and opacity). Cancelling a tween never snaps or fires callbacks;
    /// only natural completion applies the exact rest pose. A resync (<see cref="SnapTo"/>) shows the model's
    /// hidden / revealed state at once.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BallView : MonoBehaviour
    {
        private const float MinSquash = 0.05f;

        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Transform deformPivot;

        // Default matches the auto-sliced 'Ball designs 1' sprites (IMG_xxxx_0): 781 px slice, 777 px ball, 2 px soft fringe.
        // If those textures are re-imported as Single (full 1024 px canvas), use (0.1172, 0.1396, 0.7588, 0.7588) instead.
        [Tooltip("Normalized rect (0..1, origin bottom-left) of the visible ball inside the sprite. Shared by every ball color.")]
        [SerializeField] private Rect visibleRect = new Rect(0.0026f, 0.0026f, 0.9949f, 0.9949f);

        [Tooltip("1 = squash/stretch preserves area exactly (x = 1/y). 0 = only Y scales.")]
        [Range(0f, 1f)] [SerializeField] private float volumePreservation = 1f;

        [Header("Mystery Ball")]
        [Tooltip("Shown instead of the real sprite while the ball is hidden. Assigned by Tools ▸ Ball Sort ▸ Rebuild Mystery Ball.")]
        [SerializeField] private SpriteRenderer mysteryRenderer;
        [Tooltip("Normalized visible rect of the mystery sprite (same convention as Visible Rect).")]
        [SerializeField] private Rect mysteryVisibleRect = new Rect(0.0026f, 0.0026f, 0.9949f, 0.9949f);
        [SerializeField] private MysteryRevealSettings revealSettings;

        private Material ownMaterial; // Magazine Bottle balls only (see ClipOutsideMasks)
        private Tween motionTween;
        private Tween reactionTween;
        private Tween revealTween;
        private Action revealCompleted;
        private Vector3 spriteRestScale = Vector3.one, spriteRestPosition;
        private Vector3 mysteryRestScale = Vector3.one, mysteryRestPosition;
        private float revealRealScale = 1f;
        private Vector2 revealRealOffset;
        private float revealRealAngle;
        private static readonly Color HiddenFallbackTint = new Color(0.35f, 0.35f, 0.4f, 1f);
        private Vector3 motionTarget;
        private Func<Vector3> liveMotionTarget; // a target that moves while the motion runs (e.g. a pressed platform)
        private Action motionCompleted;
        private float squash = 1f;

        // Cached once so building tweens does not allocate closures.
        private DOGetter<float> squashGetter;
        private DOSetter<float> squashSetter;
        private TweenCallback motionCompleteHandler;
        private TweenCallback reactionCompleteHandler;

        public Ball Ball { get; private set; }
        public float Radius { get; private set; }
        public bool IsMoving => motionTween != null && motionTween.IsActive();
        public bool IsRevealing => revealTween != null && revealTween.IsActive();
        public MysteryRevealSettings RevealSettings => revealSettings;

        /// <summary>Not drawn at all (a Magazine Bottle's reserve ball), whatever its appearance.</summary>
        public bool IsConcealed { get; private set; }

        /// <summary>The ball currently looks hidden (mystery visual shown, real color not).</summary>
        public bool ShowsHidden { get; private set; }

        internal SpriteRenderer RealRenderer => spriteRenderer;
        internal SpriteRenderer MysteryRenderer => mysteryRenderer;

        private void Awake()
        {
            squashGetter = () => squash;
            squashSetter = SetSquash;
            motionCompleteHandler = HandleMotionComplete;
            reactionCompleteHandler = HandleReactionComplete;
        }

        // OnDisable also runs before OnDestroy. Cancellation only: no snapping, no callbacks.
        private void OnDisable() => StopAnimations();

        private void OnDestroy()
        {
            if (ownMaterial != null) Destroy(ownMaterial);
        }

        public void Bind(Ball ball, BallColorDefinition appearance, float diameter)
        {
            Ball = ball;
            Radius = diameter * 0.5f;

            if (appearance != null && appearance.Sprite != null)
            {
                spriteRenderer.sprite = appearance.Sprite;
            }
            else if (!ball.IsKey) // a Key Ball has no color: the prefab's bubble is its sprite
            {
                Debug.LogWarning($"{name}: no sprite for color '{ball.ColorId}'; using the prefab's default sprite.", this);
            }
            spriteRenderer.color = Color.white;

            ApplyLayout(diameter, visibleRect);
            SetSquash(1f);
            ApplyAppearance();
        }

        /// <summary>Resizes the ball for a new board scale (Extra Bottle relayout). Keeps sprite and rest pose.</summary>
        public void SetDiameter(float diameter)
        {
            Radius = diameter * 0.5f;
            ApplyLayout(diameter, visibleRect);
            SetSquash(squash);
            ApplyAppearance();
        }

        /// <summary>
        /// Shows the model's state immediately: the mystery visual while the ball is hidden, the real color otherwise.
        /// Sprites return to their exact rest transforms and full opacity. Never animates.
        /// </summary>
        public void ApplyAppearance()
        {
            bool hidden = Ball != null && Ball.IsHidden;
            ShowsHidden = hidden;
            RestoreSpriteRest();

            if (mysteryRenderer != null)
            {
                mysteryRenderer.enabled = hidden;
                spriteRenderer.enabled = !hidden;
                spriteRenderer.color = Color.white;
            }
            else
            {
                // No mystery visual configured: never show the real color of a hidden ball.
                spriteRenderer.enabled = true;
                spriteRenderer.color = hidden ? HiddenFallbackTint : Color.white;
            }
            if (IsConcealed) ApplyConcealment();
        }

        /// <summary>
        /// Reveal: the mystery visual fades and shrinks away while the real ball grows out of the slot's centre
        /// (uniformly, from <see cref="MysteryRevealSettings.StartScale"/> with a subtle OutBack), then settles.
        /// The model must already be revealed. <paramref name="onComplete"/> fires once the ball is at rest.
        /// </summary>
        public void PlayReveal(Action onComplete)
{
    KillReveal();

    if (revealSettings == null || mysteryRenderer == null)
    {
        ApplyAppearance();
        onComplete?.Invoke();
        return;
    }

    MysteryRevealSettings st = revealSettings;
    AudioManager.Play(SoundEffect.MysteryReveal);

    RestoreSpriteRest();

    ShowsHidden = false;

    mysteryRenderer.enabled = true;
    SetAlpha(mysteryRenderer, 1f);

    spriteRenderer.enabled = false;
    spriteRenderer.color = Color.white;

    revealCompleted = onComplete;

    float anticipationEnd = st.AnticipationDuration;
    float realStart = anticipationEnd + st.GrowDelay;

    Sequence seq = DOTween.Sequence();

    // 1. Mystery Ball önce büyür.
    seq.Insert(
        0f,
        DOTween.To(
            () => 1f,
            ScaleMystery,
            st.AnticipationScale,
            st.AnticipationDuration
        ).SetEase(st.AnticipationEase)
    );

    // 2. Büyüdükten sonra Mystery görseli küçülerek kaybolur.
    seq.Insert(
        anticipationEnd,
        DOTween.To(
            () => st.AnticipationScale,
            ScaleMystery,
            st.HideEndScale,
            st.HideDuration
        ).SetEase(st.HideEase)
    );

    // Mystery görselinin opaklığı azalır.
    seq.Insert(
        anticipationEnd,
        DOTween.To(
            () => 1f,
            alpha => SetAlpha(mysteryRenderer, alpha),
            0f,
            st.HideDuration
        ).SetEase(st.HideEase)
    );

    // 3. Mystery küçülürken gerçek top içeriden görünmeye başlar.
    seq.InsertCallback(realStart, () =>
    {
        revealRealOffset = Vector2.zero;
        revealRealAngle = 0f;
        ScaleReal(st.StartScale);
        spriteRenderer.enabled = true;
    });

    seq.Insert(
        realStart,
        DOTween.To(
            () => st.StartScale,
            ScaleReal,
            1f,
            st.GrowDuration
        ).SetEase(Ease.OutBack, st.GrowOvershoot)
    );

    // 4. Top büyürken aynı anda sağa-yukarı, sonra sola ve aşağıya doğru
    // yumuşak bir yay çizer. Yerine tam merkezde, rotasyonsuz oturur.
    if (st.WobbleHorizontal > 0f || st.WobbleHeight > 0f || st.WobbleAngle > 0f)
    {
        float diameter = Radius * 2f;
        float horizontal = st.WobbleHorizontal * diameter;
        float height = st.WobbleHeight * diameter;

        Sequence sway = DOTween.Sequence();
        sway.Append(DOTween.To(
            () => revealRealOffset,
            value => { revealRealOffset = value; ApplyRealRevealPose(); },
            new Vector2(horizontal, height),
            st.WobbleDuration).SetEase(Ease.InOutSine));
        sway.Join(DOTween.To(
            () => revealRealAngle,
            value => { revealRealAngle = value; ApplyRealRevealPose(); },
            -st.WobbleAngle,
            st.WobbleDuration).SetEase(Ease.InOutSine));

        sway.Append(DOTween.To(
            () => revealRealOffset,
            value => { revealRealOffset = value; ApplyRealRevealPose(); },
            new Vector2(-horizontal * 0.65f, height * 0.65f),
            st.WobbleDuration).SetEase(Ease.InOutSine));
        sway.Join(DOTween.To(
            () => revealRealAngle,
            value => { revealRealAngle = value; ApplyRealRevealPose(); },
            st.WobbleAngle * 0.65f,
            st.WobbleDuration).SetEase(Ease.InOutSine));

        sway.Append(DOTween.To(
            () => revealRealOffset,
            value => { revealRealOffset = value; ApplyRealRevealPose(); },
            Vector2.zero,
            st.WobbleDuration).SetEase(Ease.OutSine));
        sway.Join(DOTween.To(
            () => revealRealAngle,
            value => { revealRealAngle = value; ApplyRealRevealPose(); },
            0f,
            st.WobbleDuration).SetEase(Ease.OutSine));

        seq.Insert(realStart, sway);
    }

    // 4. Gerçek top hafifçe esneyip normal boyutuna oturur.
    if (st.SettleScale < 1f)
    {
        float settleStart = realStart + st.GrowDuration;

        seq.Insert(
            settleStart,
            DOTween.To(
                () => 1f,
                ScaleReal,
                st.SettleScale,
                st.SettleDuration
            ).SetEase(Ease.OutQuad)
        );

        seq.Insert(
            settleStart + st.SettleDuration,
            DOTween.To(
                () => st.SettleScale,
                ScaleReal,
                1f,
                st.SettleDuration
            ).SetEase(Ease.OutSine)
        );
    }

    revealTween = seq
        .SetRecyclable(false)
        .SetLink(gameObject)
        .OnComplete(HandleRevealComplete);
}

        /// <summary>Hidden wherever a SpriteMask in range of its sorting order covers it (a Magazine Bottle's ball).</summary>
        public bool ClipsOutsideMasks => spriteRenderer.maskInteraction == SpriteMaskInteraction.VisibleOutsideMask;

        /// <summary>
        /// Magazine Bottle: the ball is not drawn where the magazine's mask covers the inside of the magazine below the cup,
        /// so it rises out of the cup's opening instead of showing through the collar. Set once, before the ball is first
        /// drawn, and never changed back.
        ///
        /// The ball gets its own material instance: sprites that use a mask interaction and share one material are drawn
        /// with the texture of the first of them (the stencil variant of the shared material under the SRP Batcher), so
        /// every magazine ball would show the first magazine ball's color. (Magazine balls are never Mystery Balls, so the
        /// mystery visual is left as it is.)
        /// </summary>
        public void ClipOutsideMasks()
        {
            if (ownMaterial == null)
            {
                ownMaterial = new Material(spriteRenderer.sharedMaterial) { name = $"{spriteRenderer.sharedMaterial.name} ({name})" };
                spriteRenderer.sharedMaterial = ownMaterial;
            }
            spriteRenderer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        }

        /// <summary>
        /// Magazine Bottle reserve: true stops drawing the ball entirely (its color can never show), false draws it again
        /// as the model says (real or mystery visual). Kept through <see cref="ApplyAppearance"/> and resyncs.
        /// </summary>
        public void SetConcealed(bool concealed)
        {
            if (IsConcealed == concealed) return;
            IsConcealed = concealed;
            if (concealed) ApplyConcealment();
            else ApplyAppearance();
        }

        private void ApplyConcealment()
        {
            spriteRenderer.enabled = false;
            if (mysteryRenderer != null) mysteryRenderer.enabled = false;
        }

        /// <summary>Tween of the squash factor. Intended to be nested inside a sequence passed to PlayMotion / PlayReaction.</summary>
        public Tween DOSquash(float target, float duration)
        {
            return DOTween.To(squashGetter, squashSetter, target, duration);
        }

        /// <summary>Sets the squash factor directly. Only for custom tweens inside this ball's own motion sequence.</summary>
        public void ApplySquash(float value) => SetSquash(value);

        /// <summary>
        /// Takes ownership of a motion sequence. Any running tween on this ball is cancelled first (without snapping).
        /// On natural completion the ball is set exactly to <paramref name="target"/> with scale 1, then <paramref name="onCompleted"/> fires.
        /// </summary>
        public void PlayMotion(Sequence motion, Vector3 target, Action onCompleted)
        {
            StopAnimations();
            motionTarget = target;
            liveMotionTarget = null;
            motionCompleted = onCompleted;
            motionTween = motion
                .SetRecyclable(false)
                .SetLink(gameObject)
                .OnComplete(motionCompleteHandler);
        }

        /// <summary>
        /// As <see cref="PlayMotion(Sequence, Vector3, Action)"/>, for a target that may move while the motion runs: on
        /// natural completion the ball is set exactly to <paramref name="target"/>'s value at that moment.
        /// </summary>
        public void PlayMotion(Sequence motion, Func<Vector3> target, Action onCompleted)
        {
            PlayMotion(motion, target(), onCompleted);
            liveMotionTarget = target;
        }

        /// <summary>
        /// Takes ownership of a deform-only reaction. Ignored while a motion owns this ball's deform channel.
        /// </summary>
        public void PlayReaction(Sequence reaction)
        {
            if (IsMoving)
            {
                reaction.Kill();
                return;
            }

            KillReaction();
            reactionTween = reaction
                .SetRecyclable(false)
                .SetLink(gameObject)
                .OnComplete(reactionCompleteHandler);
        }

        /// <summary>
        /// Cancels all tweens on this ball and fires no callbacks. Leaves the transform where it is; an interrupted
        /// reveal snaps to the model's appearance (no stale scale or opacity).
        /// </summary>
        public void StopAnimations()
        {
            motionCompleted = null;
            liveMotionTarget = null;
            if (motionTween != null)
            {
                motionTween.Kill();
                motionTween = null;
            }
            KillReaction();
            if (revealTween != null)
            {
                KillReveal();
                ApplyAppearance();
            }
        }

        /// <summary>Explicit resynchronization: cancel everything, apply the exact rest pose and the model's appearance.</summary>
        public void SnapTo(Vector3 position)
        {
            StopAnimations();
            ApplyRestPose(position);
            ApplyAppearance();
        }

        private void KillReveal()
        {
            revealCompleted = null;
            if (revealTween == null) return;
            revealTween.Kill();
            revealTween = null;
        }

        private void HandleRevealComplete()
        {
            revealTween = null;
            ApplyAppearance();
            Action callback = revealCompleted;
            revealCompleted = null;
            callback?.Invoke();
        }

        // Uniform scale of a sprite around the ball's centre (one radius above DeformPivot): grows out of the middle
        // of the slot and never distorts the artwork.
        private void ScaleReal(float k)
        {
            revealRealScale = k;
            ApplyRealRevealPose();
        }

        private void ApplyRealRevealPose()
        {
            ScaleAroundCenter(spriteRenderer.transform, spriteRestScale, spriteRestPosition, revealRealScale);
            spriteRenderer.transform.localPosition += (Vector3)revealRealOffset;
            spriteRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, revealRealAngle);
        }

        private void ScaleMystery(float k) => ScaleAroundCenter(mysteryRenderer.transform, mysteryRestScale, mysteryRestPosition, k);

        private void ScaleAroundCenter(Transform t, Vector3 restScale, Vector3 restPosition, float k)
        {
            var center = new Vector3(0f, Radius, restPosition.z);
            t.localScale = new Vector3(restScale.x * k, restScale.y * k, 1f);
            t.localPosition = center + (restPosition - center) * k;
        }

        private void RestoreSpriteRest()
        {
            revealRealScale = 1f;
            revealRealOffset = Vector2.zero;
            revealRealAngle = 0f;
            spriteRenderer.transform.localScale = spriteRestScale;
            spriteRenderer.transform.localPosition = spriteRestPosition;
            spriteRenderer.transform.localRotation = Quaternion.identity;
            if (mysteryRenderer == null) return;
            mysteryRenderer.transform.localScale = mysteryRestScale;
            mysteryRenderer.transform.localPosition = mysteryRestPosition;
            mysteryRenderer.transform.localRotation = Quaternion.identity;
            SetAlpha(mysteryRenderer, 1f);
        }

        private static void SetAlpha(SpriteRenderer renderer, float alpha)
        {
            Color color = renderer.color;
            color.a = alpha;
            renderer.color = color;
        }

        private void KillReaction()
        {
            if (reactionTween == null) return;
            reactionTween.Kill();
            reactionTween = null;
        }

        private void HandleMotionComplete()
        {
            motionTween = null;
            ApplyRestPose(liveMotionTarget != null ? liveMotionTarget() : motionTarget);
            liveMotionTarget = null;

            Action callback = motionCompleted;
            motionCompleted = null;
            callback?.Invoke();
        }

        private void HandleReactionComplete()
        {
            reactionTween = null;
            SetSquash(1f);
        }

        private void ApplyRestPose(Vector3 position)
        {
            transform.position = position;
            SetSquash(1f);
        }

        private void SetSquash(float value)
        {
            squash = Mathf.Max(value, MinSquash);
            float x = Mathf.Lerp(1f, 1f / squash, volumePreservation);
            deformPivot.localScale = new Vector3(x, squash, 1f);
        }

        /// <summary>
        /// Sizes the sprite so its visible area has the requested diameter, and offsets it so the visible bottom
        /// sits exactly on DeformPivot, which itself sits one radius below the root. Works for any sprite PPU,
        /// sprite pivot, or transparent padding.
        /// </summary>
        private void ApplyLayout(float diameter, Rect visibleRect)
        {
            Transform spriteTransform = spriteRenderer.transform;
            if (deformPivot == transform || spriteTransform.parent != deformPivot)
            {
                Debug.LogError($"{name}: expected hierarchy Ball (root) > DeformPivot > Sprite. Layout skipped.", this);
                return;
            }

            if (visibleRect.width <= 0f || visibleRect.height <= 0f)
            {
                Debug.LogError($"{name}: sprite visible rect must have a positive width and height. Layout skipped.", this);
                return;
            }

            deformPivot.localPosition = new Vector3(0f, -Radius, 0f);
            deformPivot.localRotation = Quaternion.identity;
            FitSprite(spriteRenderer, visibleRect, diameter, 0f, out spriteRestScale, out spriteRestPosition);

            // The mystery visual sits just behind the real sprite (same sorting order, slightly farther away).
            if (mysteryRenderer != null && mysteryRenderer.sprite != null && mysteryRenderer.transform.parent == deformPivot)
                FitSprite(mysteryRenderer, mysteryVisibleRect, diameter, 0.001f, out mysteryRestScale, out mysteryRestPosition);
        }

        // Per-sprite bounds + per-sprite visible rect + uniform scale: every sprite ends up with the same
        // visible diameter and its visible bottom on DeformPivot, regardless of pixel size, PPU or padding.
        private static void FitSprite(SpriteRenderer renderer, Rect rect, float diameter, float z, out Vector3 restScale, out Vector3 restPosition)
        {
            Bounds bounds = renderer.sprite.bounds;
            float visibleHeight = bounds.size.y * rect.height;
            float visibleCenterX = bounds.min.x + bounds.size.x * (rect.x + rect.width * 0.5f);
            float visibleBottom = bounds.min.y + bounds.size.y * rect.y;
            float scale = diameter / visibleHeight;

            Transform t = renderer.transform;
            t.localRotation = Quaternion.identity;
            restScale = new Vector3(scale, scale, 1f);
            restPosition = new Vector3(-visibleCenterX * scale, -visibleBottom * scale, z);
            t.localScale = restScale;
            t.localPosition = restPosition;
        }
    }
}
