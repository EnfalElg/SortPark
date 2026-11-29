using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The Color Reader's indicator: a gold strap around the bottle's neck holding a small purple frame on the right,
    /// with a copy of the required ball (its real sprite, untinted) in the frame's window. Visual only.
    ///
    /// The artwork (Assets/Sprites/RenkOkuyucu/Top okuyucu.png) is used as two slices of the same PNG, each scaled
    /// uniformly (never stretched): the Ring slice (the strap band) is sized to hug the bottle, and the Frame slice
    /// (buckle, bar and frame) is sized to the reference proportions and hung on the band's end. One scale for both
    /// would make the frame about as wide as 1.5 bottles; the reference shows it about as wide as the bottle.
    /// Every size is relative to the bottle width, so the indicator follows any board scale.
    ///
    /// The frame and the ball never move or scale. Activation (the reader recognized the selected color) only fades
    /// in a soft glow in the required color behind the ball.
    ///
    /// Hierarchy (built by Tools ▸ Ball Sort ▸ Rebuild Color Reader):
    ///   Indicator - this component, at the bottle origin
    ///   ├─ Ring   - SpriteRenderer, strap band around the bottle
    ///   ├─ Frame  - SpriteRenderer, buckle + frame, in front of the band's end
    ///   ├─ Glow   - SpriteRenderer, generated soft disc tinted with the required color
    ///   └─ Ball   - SpriteRenderer, the required color's ball sprite
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ColorReaderIndicator : MonoBehaviour
    {
        private const int GlowTextureSize = 64;
        private const float GlowFalloff = 3.2f;

        [Header("Renderers")]
        [SerializeField] private SpriteRenderer ring;
        [SerializeField] private SpriteRenderer frame;
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private SpriteRenderer ball;

        [Header("Artwork (normalized 0..1 inside each slice, origin bottom-left)")]
        [Tooltip("Ring slice: center of the strap loop (midway between the band's two ends).")]
        [SerializeField] private Vector2 ringCenter = new Vector2(0.5f, 0.5639f);
        [Tooltip("Ring slice: where the band ends at the buckle.")]
        [SerializeField] private Vector2 ringJoint = new Vector2(1f, 0.6082f);
        [Tooltip("Frame slice: where the buckle meets the band.")]
        [SerializeField] private Vector2 frameJoint = new Vector2(0f, 0.487f);
        [Tooltip("Frame slice: center of the dark window that holds the ball.")]
        [SerializeField] private Vector2 windowCenter = new Vector2(0.5391f, 0.497f);
        [Tooltip("Frame slice: height of the dark window relative to the slice height.")]
        [Range(0.05f, 1f)] [SerializeField] private float windowHeight = 0.7378f;

        [Header("Placement (bottle widths, matched to the reference image)")]
        [Tooltip("Strap loop width; just wider than the glass below the lip so the band hugs it.")]
        [Range(0.5f, 1.4f)] [SerializeField] private float ringWidthRatio = 0.9f;
        [Tooltip("How far below the bottle mouth the strap sits; leaves a strip of glass under the sliding lid's rim.")]
        [Range(0f, 2f)] [SerializeField] private float ringDepth = 0.42f;
        [Tooltip("Height of the frame (buckle included).")]
        [Range(0.1f, 1.5f)] [SerializeField] private float frameHeight = 0.5f;
        [Tooltip("Ball diameter relative to the window height.")]
        [Range(0.3f, 1f)] [SerializeField] private float ballSize = 0.86f;

        [Header("Activation glow (subtle; the ball itself never moves)")]
        [Tooltip("Opacity of the colored glow behind the ball while active.")]
        [Range(0f, 1f)] [SerializeField] private float activeGlowOpacity = 0.6f;
        [Tooltip("Glow diameter relative to the ball diameter.")]
        [Range(1f, 2.5f)] [SerializeField] private float glowSize = 1.45f;
        [Min(0f)] [SerializeField] private float activateDuration = 0.24f;
        [SerializeField] private Ease activateEase = Ease.OutSine;
        [Min(0f)] [SerializeField] private float deactivateDuration = 0.2f;
        [SerializeField] private Ease deactivateEase = Ease.InOutSine;

        private static Sprite glowSprite;

        private Tween tween;
        private float activation;
        private Color glowColor = Color.white;

        /// <summary>The glow's target state.</summary>
        public bool IsActive { get; private set; }

        /// <summary>0 = no glow, 1 = full glow.</summary>
        public float Activation => activation;

        public SpriteRenderer RingRenderer => ring;
        public SpriteRenderer FrameRenderer => frame;
        public SpriteRenderer BallRenderer => ball;
        public SpriteRenderer GlowRenderer => glow;

        /// <summary>World bounds of the whole indicator artwork (strap and frame).</summary>
        public Bounds Bounds
        {
            get
            {
                if (frame == null) return new Bounds(transform.position, Vector3.zero);
                Bounds bounds = frame.bounds;
                if (ring != null) bounds.Encapsulate(ring.bounds);
                return bounds;
            }
        }

        /// <summary>World bounds of the frame artwork only (buckle included).</summary>
        public Bounds FrameBounds => frame != null ? frame.bounds : new Bounds(transform.position, Vector3.zero);

        private void OnDisable()
        {
            KillTween();
            Apply(IsActive ? 1f : 0f);
        }

        /// <summary>Shows <paramref name="ballSprite"/> in the window and uses <paramref name="color"/> for the glow.</summary>
        public void Show(Sprite ballSprite, Color color)
        {
            if (ball == null || ring == null || ring.sprite == null || frame == null || frame.sprite == null)
            {
                Debug.LogError($"{name}: ColorReaderIndicator needs Ring and Frame (with sprites) and Ball. Run Tools ▸ Ball Sort ▸ Rebuild Color Reader.", this);
                return;
            }

            ball.sprite = ballSprite;
            ball.color = Color.white; // the real artwork, never tinted
            glowColor = color;
            if (glow != null && glow.sprite == null) glow.sprite = GetGlowSprite();
            Apply(activation);
        }

        /// <summary>
        /// Places the indicator for a bottle whose mouth center is <paramref name="mouthCenter"/> (in the parent's
        /// local space) and whose visible width is <paramref name="bottleWidth"/> (parent local units).
        /// </summary>
        public void Fit(Vector3 mouthCenter, float bottleWidth)
        {
            if (ring == null || ring.sprite == null || frame == null || frame.sprite == null || bottleWidth <= 0f) return;

            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            // Band: centered on the bottle, just below the mouth.
            Bounds ringArt = ring.sprite.bounds;
            float ringScale = bottleWidth * ringWidthRatio / ringArt.size.x;
            Vector3 ringPosition = mouthCenter + Vector3.down * (ringDepth * bottleWidth) - ArtPoint(ringArt, ringCenter) * ringScale;
            Place(ring.transform, ringPosition, ringScale);

            // Frame: its own (smaller) scale, buckle hung on the band's end.
            Bounds frameArt = frame.sprite.bounds;
            float frameScale = bottleWidth * frameHeight / frameArt.size.y;
            Vector3 joint = ringPosition + ArtPoint(ringArt, ringJoint) * ringScale;
            Vector3 framePosition = joint - ArtPoint(frameArt, frameJoint) * frameScale;
            Place(frame.transform, framePosition, frameScale);

            // Ball and glow: centered in the window, sized from its height.
            Vector3 window = framePosition + ArtPoint(frameArt, windowCenter) * frameScale;
            float diameter = frameArt.size.y * windowHeight * ballSize * frameScale;
            FitCentered(ball, window, diameter);
            FitCentered(glow, window, diameter * glowSize);
        }

        /// <summary>Fades the glow in or out: animated by default, at once with <paramref name="instant"/>.</summary>
        public void SetActive(bool active, bool instant = false)
        {
            if (IsActive == active && !instant) return; // already there or on the way

            IsActive = active;
            KillTween();
            float target = active ? 1f : 0f;
            float duration = active ? activateDuration : deactivateDuration;
            if (instant || duration <= 0f || !Application.isPlaying || !isActiveAndEnabled)
            {
                Apply(target);
                return;
            }

            tween = DOTween.To(() => activation, Apply, target, duration)
                .SetEase(active ? activateEase : deactivateEase)
                .SetLink(gameObject)
                .OnKill(() => tween = null);
        }

        private static void Place(Transform target, Vector3 position, float scale)
        {
            target.localRotation = Quaternion.identity;
            target.localScale = new Vector3(scale, scale, 1f);
            target.localPosition = position;
        }

        private static void FitCentered(SpriteRenderer renderer, Vector3 center, float diameter)
        {
            if (renderer == null || renderer.sprite == null) return;

            Bounds bounds = renderer.sprite.bounds;
            float scale = diameter / Mathf.Max(bounds.size.x, bounds.size.y);
            Place(renderer.transform, center - bounds.center * scale, scale);
        }

        private static Vector3 ArtPoint(Bounds art, Vector2 normalized) =>
            new Vector3(art.min.x + art.size.x * normalized.x, art.min.y + art.size.y * normalized.y, 0f);

        private void Apply(float value)
        {
            activation = value;
            if (glow == null) return;

            float alpha = Mathf.Clamp01(value) * activeGlowOpacity;
            glow.enabled = alpha > 0f;
            Color color = glowColor;
            color.a *= alpha;
            glow.color = color;
        }

        private void KillTween()
        {
            tween?.Kill();
            tween = null;
        }

        // Soft disc generated once and shared by every indicator (same approach as the completion glow).
        private static Sprite GetGlowSprite()
        {
            if (glowSprite != null) return glowSprite;

            var texture = new Texture2D(GlowTextureSize, GlowTextureSize, TextureFormat.RGBA32, false)
            {
                name = "ColorReaderGlow",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[GlowTextureSize * GlowTextureSize];
            float half = (GlowTextureSize - 1) * 0.5f;
            for (int y = 0; y < GlowTextureSize; y++)
            {
                for (int x = 0; x < GlowTextureSize; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float r2 = dx * dx + dy * dy;
                    float alpha = r2 >= 1f ? 0f : Mathf.Exp(-GlowFalloff * r2) * (1f - r2);
                    pixels[y * GlowTextureSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            glowSprite = Sprite.Create(texture, new Rect(0f, 0f, GlowTextureSize, GlowTextureSize), new Vector2(0.5f, 0.5f), GlowTextureSize);
            glowSprite.name = "ColorReaderGlow";
            glowSprite.hideFlags = HideFlags.DontSave;
            return glowSprite;
        }
    }
}
