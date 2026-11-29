using System;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Coordinates the completion visuals of one bottle: the completion light effect and the lid closing it.
    /// Visual only: whether a bottle is completed is decided by the model (<see cref="Bottle.IsCompleted"/>).
    /// A bottle with a lid of its own (<see cref="SetCapEnabled"/>, e.g. a Color Reader) keeps the light effect and the
    /// timing but never shows the cap.
    ///
    /// Light effect: the <see cref="BottleCompletionVFX"/> prefab (spiral light, trail, sparkles, final flash) when
    /// assigned, otherwise the simple CompletionLight sweep. Timing comes from <see cref="CompletionTimeline"/>.
    ///
    /// Hierarchy (children of the Bottle root):
    ///   Lid               - animated pivot; rests on the bottle mouth (plug/cap seam).
    ///   └─ LidSprite      - SpriteRenderer with the lid sprite, offset/scaled by <see cref="LidLayout"/>.
    ///   CompletionLight   - optional SpriteRenderer; fallback sweep when no VFX prefab is assigned.
    ///   (VFX instance)    - created from the VFX prefab the first time this bottle completes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BottleCompletionView : MonoBehaviour
    {
        [SerializeField] private BottleCompletionSettings settings;

        [Header("Lid")]
        [SerializeField] private Transform lid;
        [SerializeField] private SpriteRenderer lidRenderer;
        [Tooltip("Normalized rect (0..1, origin bottom-left) of the visible lid inside its sprite.")]
        [SerializeField] private Rect lidVisibleRect = new Rect(0.0031f, 0.0043f, 0.9938f, 0.9915f);
        [Tooltip("Normalized height from the sprite bottom where the plug meets the cap. This line rests on the bottle mouth.")]
        [Range(0f, 1f)] [SerializeField] private float lidSeamHeight = 0.3205f;
        [Tooltip("Cap width relative to the bottle width.")]
        [Range(0.5f, 1.5f)] [SerializeField] private float lidWidthRatio = 1f;
        [Tooltip("Vertical adjustment of the closed lid at board scale 1 (positive raises it).")]
        [SerializeField] private float lidSeatOffset;

        [Header("Completion VFX")]
        [Tooltip("Spiral light + sparkles effect. Assigned automatically by Tools ▸ Ball Sort ▸ Rebuild Completion VFX.")]
        [SerializeField] private BottleCompletionVFX vfxPrefab;

        [Header("Fallback light (used only without a VFX prefab)")]
        [SerializeField] private SpriteRenderer lightRenderer;

        private static Sprite generatedGlow;

        private Sequence sequence;
        private BottleCompletionVFX vfx;
        private BoardMetrics metrics;
        private bool configured;
        private Vector3 closedLocalPosition;
        private float boardScale = 1f;
        private float bottleWidth;
        private float lightStartY;
        private float mouthY;
        private float ballDiameter;

        private bool capEnabled = true;

        /// <summary>Completed (closed by the completion), whether or not the cap is shown.</summary>
        public bool IsClosed { get; private set; }

        /// <summary>False for bottles that close themselves (their own lid): completion then never shows the cap.</summary>
        public bool IsCapEnabled => capEnabled;

        /// <summary>Shows or hides the completion cap for this bottle; the current state is applied at once.</summary>
        public void SetCapEnabled(bool enabled)
        {
            if (capEnabled == enabled) return;
            capEnabled = enabled;
            SetClosedImmediate(IsClosed);
        }

        private void OnDisable() => KillSequence();

        /// <summary>Sizes and positions the lid and light for this bottle. <paramref name="mouthLocalY"/> is in bottle-local units.</summary>
        public void Configure(BoardMetrics metrics, float mouthLocalY)
        {
            this.metrics = metrics;
            configured = true;
            boardScale = metrics.Scale;
            bottleWidth = metrics.BottleWidth;
            ballDiameter = metrics.BallDiameter;
            lightStartY = metrics.BottleBottomPadding;
            mouthY = mouthLocalY;

            if (lid != null && lidRenderer != null && lidRenderer.sprite != null)
            {
                Bounds bounds = lidRenderer.sprite.bounds;
                LidPlacement placement = LidLayout.Compute(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y,
                                                           lidVisibleRect.x, lidVisibleRect.width, lidSeamHeight,
                                                           bottleWidth * lidWidthRatio, mouthLocalY, lidSeatOffset * boardScale);

                Transform spriteTransform = lidRenderer.transform;
                spriteTransform.localRotation = Quaternion.identity;
                spriteTransform.localScale = new Vector3(placement.SpriteScale, placement.SpriteScale, 1f);
                spriteTransform.localPosition = new Vector3(placement.SpriteOffsetX, placement.SpriteOffsetY, 0f);
                closedLocalPosition = new Vector3(0f, placement.ClosedY, 0f);
            }
            else
            {
                Debug.LogError($"{name}: BottleCompletionView needs a Lid transform and a LidSprite renderer with a sprite.", this);
            }

            if (lightRenderer != null)
            {
                if (lightRenderer.sprite == null) lightRenderer.sprite = GetGeneratedGlow();
                Vector3 size = lightRenderer.sprite.bounds.size;
                float width = bottleWidth * (settings != null ? settings.LightWidth : 0.8f);
                float height = ballDiameter * (settings != null ? settings.LightHeight : 1.3f);
                lightRenderer.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
                lightRenderer.enabled = false;
            }

            if (vfx != null) vfx.Configure(metrics, lightStartY, mouthY);
            SetClosedImmediate(IsClosed);
        }

        /// <summary>Shows the final state without animation and cancels any running completion effect.</summary>
        public void SetClosedImmediate(bool closed)
        {
            KillSequence();
            Haptics.StopCompletion(this);
            IsClosed = closed;
            if (lightRenderer != null) lightRenderer.enabled = false;
            if (vfx != null) vfx.StopAndReset();
            if (lid == null) return;

            lid.gameObject.SetActive(closed && capEnabled);
            if (closed && capEnabled) ApplyClosedPose();
        }

        /// <summary>Plays the light sweep and the lid closing. <paramref name="onComplete"/> fires when the lid has settled.</summary>
        public void PlayClose(Action onComplete)
        {
            if (settings == null || lid == null || lidRenderer == null)
            {
                SetClosedImmediate(true);
                onComplete?.Invoke();
                return;
            }

            KillSequence();
            IsClosed = true;

            Sequence seq = DOTween.Sequence().SetRecyclable(false).SetLink(gameObject);
            BottleCompletionVFX effect = EnsureVfx();
            float lightDuration;
            if (effect != null)
            {
                effect.PlayAscent();
                lightDuration = effect.AscentDuration;
            }
            else
            {
                lightDuration = AppendLightSweep(seq);
            }

            CompletionTimeline timeline = CompletionTimeline.Compute(lightDuration, settings.LidStartDelay,
                settings.LidMoveDuration, settings.LidDropDuration, settings.LidSettleDuration);

            // Celebration haptics for exactly the glitter's lifetime: pulses from the light's start, a firmer one when
            // the lid seats (final flash and sparkles), fading out as the effect ends. Concurrent completions merge.
            float effectEnd = timeline.Seat + settings.LidSettleDuration;
            if (effect != null) effectEnd = Mathf.Max(effectEnd, timeline.Seat + effect.FinalFlashDuration);
            Haptics.PlayCompletion(this, effectEnd, timeline.Seat);

            // The lid starts behind the bottle (sorted behind the glass), rises above the mouth, drops onto it and settles.
            if (!capEnabled)
            {
                // No cap: the same light and final flash on the same timeline, finished when the cap would have settled.
                if (effect != null) seq.InsertCallback(timeline.Seat, effect.PlayFinalFlash);
                seq.AppendInterval(Mathf.Max(0f, timeline.Seat + settings.LidSettleDuration - seq.Duration(false)));
                seq.OnComplete(() =>
                {
                    sequence = null;
                    if (lightRenderer != null) lightRenderer.enabled = false;
                    onComplete?.Invoke();
                });
                sequence = seq;
                return;
            }

            float lidStart = timeline.LidStart;
            Vector3 start = closedLocalPosition + (Vector3)(settings.LidStartOffset * boardScale);
            Vector3 above = closedLocalPosition + Vector3.up * (settings.LidRiseHeight * boardScale);
            lid.gameObject.SetActive(true);
            lid.localPosition = start;
            lid.localScale = Vector3.one;
            SetLidAlpha(0f);

            seq.Insert(lidStart, DOTween.To(() => lidRenderer.color.a, SetLidAlpha, 1f, settings.LidFadeInDuration));
            seq.Insert(lidStart, lid.DOLocalMove(above, settings.LidMoveDuration).SetEase(settings.LidMoveEase));
            float dropStart = timeline.DropStart;
            seq.Insert(dropStart, lid.DOLocalMove(closedLocalPosition, settings.LidDropDuration).SetEase(settings.LidDropEase));

            // The lid seats: final flash and sparkles, synchronized with the settle squash.
            float settleStart = timeline.Seat;
            if (effect != null) seq.InsertCallback(settleStart, effect.PlayFinalFlash);
            seq.InsertCallback(settleStart, PlayCloseSound);
            float squash = settings.LidSettleIntensity;
            float squashTime = settings.LidSettleDuration * 0.35f;
            seq.Insert(settleStart, lid.DOScale(new Vector3(1f + squash * 0.6f, 1f - squash, 1f), squashTime).SetEase(Ease.OutQuad));
            seq.Insert(settleStart + squashTime, lid.DOScale(Vector3.one, settings.LidSettleDuration - squashTime).SetEase(Ease.OutBack));

            seq.OnComplete(() =>
            {
                sequence = null;
                ApplyClosedPose();
                if (lightRenderer != null) lightRenderer.enabled = false;
                onComplete?.Invoke();
            });
            sequence = seq;
        }

        /// <summary>
        /// Undo made the bottle incomplete: stops any completion effect still running (light, trail, particles, lid
        /// tween) without callbacks, then lifts the lid off and fades it out. Never replays the completion.
        /// </summary>
        public void PlayRemove()
        {
            KillSequence();
            Haptics.StopCompletion(this);
            IsClosed = false;
            if (lightRenderer != null) lightRenderer.enabled = false;
            if (vfx != null) vfx.StopAndReset();
            if (lid == null) return;

            float duration = settings != null ? settings.LidRemoveDuration : 0f;
            if (!lid.gameObject.activeSelf || lidRenderer == null || duration <= 0f)
            {
                lid.gameObject.SetActive(false);
                return;
            }

            Vector3 lifted = lid.localPosition + Vector3.up * (settings.LidRemoveRise * boardScale);
            Sequence seq = DOTween.Sequence().SetRecyclable(false).SetLink(gameObject);
            seq.Insert(0f, lid.DOLocalMove(lifted, duration).SetEase(Ease.OutQuad));
            seq.Insert(0f, lid.DOScale(Vector3.one, duration * 0.5f));
            seq.Insert(0f, DOTween.To(() => lidRenderer.color.a, SetLidAlpha, 0f, duration).SetEase(Ease.InQuad));
            seq.OnComplete(() =>
            {
                sequence = null;
                lid.gameObject.SetActive(false);
            });
            sequence = seq;
        }

        // One VFX instance per bottle, created on first use so idle bottles carry no particle systems.
        private BottleCompletionVFX EnsureVfx()
        {
            if (vfx != null || vfxPrefab == null) return vfx;

            vfx = Instantiate(vfxPrefab, transform);
            vfx.name = vfxPrefab.name;
            vfx.transform.localPosition = Vector3.zero;
            vfx.transform.localRotation = Quaternion.identity;
            vfx.transform.localScale = Vector3.one;
            if (configured) vfx.Configure(metrics, lightStartY, mouthY);
            return vfx;
        }

        // Fallback when no VFX prefab is assigned. Returns the light duration actually used (0 when disabled).
        private float AppendLightSweep(Sequence seq)
        {
            float duration = settings.LightDuration;
            if (lightRenderer == null || duration <= 0f) return 0f;

            Transform lightTransform = lightRenderer.transform;
            lightTransform.localPosition = new Vector3(0f, lightStartY, 0f);
            SetAlpha(lightRenderer, 0f);
            lightRenderer.enabled = true;

            seq.Insert(0f, lightTransform.DOLocalMoveY(mouthY, duration).SetEase(settings.LightEase));
            seq.Insert(0f, DOTween.To(() => lightRenderer.color.a, a => SetAlpha(lightRenderer, a), settings.LightIntensity, duration * 0.3f));
            seq.Insert(duration * 0.6f, DOTween.To(() => lightRenderer.color.a, a => SetAlpha(lightRenderer, a), 0f, duration * 0.4f));
            seq.InsertCallback(duration, () => lightRenderer.enabled = false);
            return duration;
        }

        private void ApplyClosedPose()
        {
            lid.localPosition = closedLocalPosition;
            lid.localRotation = Quaternion.identity;
            lid.localScale = Vector3.one;
            SetLidAlpha(1f);
        }

        private void KillSequence()
        {
            if (sequence == null) return;
            sequence.Kill();
            sequence = null;
        }

        private void SetLidAlpha(float alpha) => SetAlpha(lidRenderer, alpha);

        private static void PlayCloseSound() => AudioManager.Play(SoundEffect.LidClose);

        private static void SetAlpha(SpriteRenderer renderer, float alpha)
        {
            Color color = renderer.color;
            color.a = alpha;
            renderer.color = color;
        }

        // Soft elliptical white glow, generated once and shared by all bottles.
        private static Sprite GetGeneratedGlow()
        {
            if (generatedGlow != null) return generatedGlow;

            const int width = 32, height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "CompletionGlow",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = (x + 0.5f) / width * 2f - 1f;
                    float dy = (y + 0.5f) / height * 2f - 1f;
                    float alpha = Mathf.Exp(-3.5f * dx * dx) * Mathf.Exp(-4.5f * dy * dy);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();

            generatedGlow = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), height);
            generatedGlow.hideFlags = HideFlags.DontSave;
            return generatedGlow;
        }
    }
}
