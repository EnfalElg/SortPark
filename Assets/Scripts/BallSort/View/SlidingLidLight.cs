using System;
using System.Collections.Generic;
using DG.Tweening;
using DG.Tweening.Core;
using DG.Tweening.Core.Easing;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Light rising from a sliding lid's opening: a soft glow inside the mouth and a feathered beam, narrow at the
    /// base and wider and fainter toward the top. Visual only, and separate from the lid's motion: it reads the
    /// lid's openness (<see cref="SlidingLidAnimator.OpennessChanged"/>), so the light always matches where the
    /// halves are, through anticipation, reversals, instant states and pooling. The light is fully gone at
    /// openness 0 and fully grown when open; while open it breathes gently (a DOTween yoyo).
    ///
    /// Hierarchy (child of the SlidingLid root, built by Tools ▸ Ball Sort ▸ Rebuild Sliding Lid):
    ///   LidLight      - this component, at the opening center
    ///   ├─ Glow       - soft ellipse in the mouth
    ///   ├─ BeamHaze   - wide, faint outer beam
    ///   └─ BeamCore   - narrower, brighter inner beam
    /// All three sort between the back rim and the lid halves (inside the lid's SortingGroup): the beam rises in
    /// front of the back rim, shows only through the gap while the halves part, and its base stays behind the front
    /// rim. None of them interacts with the lid's SpriteMask. Sizes are relative to the opening width, so the
    /// light follows <see cref="SlidingLidMount"/> scaling. Textures are generated once and shared by all lids.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SlidingLidLight : MonoBehaviour
    {
        // Texture resolution and shape constants of the generated sprites.
        private const int BeamTextureWidth = 128;
        private const int BeamTextureHeight = 256;
        private const float BeamVerticalFalloff = 1.6f;   // exponent: brighter base, gradual fade upward
        private const float BeamBaseFade = 0.06f;         // soft bottom edge (fraction of the height)
        private const int GlowTextureWidth = 128;
        private const int GlowTextureHeight = 64;
        private const float GlowFalloff = 2.6f;            // gaussian falloff of the mouth glow
        private const float CoreHeightRatio = 0.8f;       // the core fades out below the haze top: brighter base
        private const float StartGlowSize = 0.6f;         // glow size when it starts appearing

        [SerializeField] private SlidingLidLightSettings settings;
        [SerializeField] private SlidingLidAnimator lid;

        [Header("Renderers")]
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private SpriteRenderer beamHaze;
        [SerializeField] private SpriteRenderer beamCore;

        [Tooltip("Opening width in lid-local units, measured from the artwork by the builder. Light sizes are relative to it.")]
        [Min(0.01f)] [SerializeField] private float openingWidth = 1f;

        private static readonly Dictionary<int, Sprite> BeamSprites = new Dictionary<int, Sprite>();
        private static Sprite glowSprite;

        private Color color;
        private bool colorInitialized;
        private bool? idlePulseOverride;

        // Displayed emergence (0..1) of the glow and the beam, and the reversal blend between the two curves.
        private float glowAmount;
        private float beamAmount;
        private bool lastClosing;
        private float blendFromGlow;
        private float blendFromBeam;
        private float blend = 1f;
        private float pulse = 0.5f;

        private Tween blendTween;
        private Tween pulseTween;
        private Tween colorTween;

        // Cached delegates: no allocations per frame.
        private Action<float> onOpenness;
        private TweenCallback refresh;
        private DOGetter<float> getPulse;
        private DOSetter<float> setPulse;
        private DOGetter<float> getBlend;
        private DOSetter<float> setBlend;

        /// <summary>Current light color (the alpha scales the whole light).</summary>
        public Color Color
        {
            get
            {
                EnsureColor();
                return color;
            }
        }

        /// <summary>Gentle breathing while open. Defaults to the settings; can be switched at runtime.</summary>
        public bool IdlePulse
        {
            get => idlePulseOverride ?? (settings != null && settings.IdlePulse);
            set
            {
                idlePulseOverride = value;
                Refresh();
            }
        }

        /// <summary>Emergence of the beam, 0 (none) to 1 (full size and opacity).</summary>
        public float BeamAmount => beamAmount;

        /// <summary>Emergence of the mouth glow, 0 (none) to 1 (full).</summary>
        public float GlowAmount => glowAmount;

        /// <summary>Whether any part of the light is visible.</summary>
        public bool IsVisible => glowAmount > 0f || beamAmount > 0f;

        private void Awake()
        {
            if (lid == null) lid = GetComponentInParent<SlidingLidAnimator>();
            onOpenness = _ => OnLidMoved();
            refresh = Refresh;
            getPulse = () => pulse;
            setPulse = value => pulse = value;
            getBlend = () => blend;
            setBlend = value => blend = value;
        }

        private void OnEnable()
        {
            if (settings == null || lid == null)
            {
                Debug.LogError($"{name}: SlidingLidLight needs settings and a SlidingLidAnimator.", this);
                return;
            }
            AssignSprites();
            lid.OpennessChanged += onOpenness;
            lastClosing = IsClosing();
            blend = 1f;
            Refresh();
        }

        // Pooling: tweens stop, a running color change lands on its target, and the light is re-synced from the
        // lid's openness when enabled again.
        private void OnDisable()
        {
            if (lid != null) lid.OpennessChanged -= onOpenness;
            Kill(ref blendTween);
            Kill(ref pulseTween);
            Kill(ref colorTween);
            blend = 1f;
            pulse = 0.5f;
        }

        private void OnDestroy()
        {
            Kill(ref blendTween);
            Kill(ref pulseTween);
            Kill(ref colorTween);
        }

        /// <summary>Tints the whole light (glow and beam) at once. The alpha scales the light's opacity.</summary>
        public void SetColor(Color value) => SetColor(value, 0f);

        /// <summary>Tints the whole light, blending from the current color over <paramref name="duration"/> seconds.</summary>
        public void SetColor(Color value, float duration)
        {
            EnsureColor();
            Kill(ref colorTween);
            if (duration <= 0f || !isActiveAndEnabled || !Application.isPlaying)
            {
                color = value;
                Refresh();
                return;
            }
            colorTween = DOTween.To(() => color, c => color = c, value, duration)
                .SetEase(Ease.InOutSine).SetLink(gameObject).OnUpdate(refresh)
                .OnComplete(() => colorTween = null);
        }

        /// <summary>Re-applies the light from the lid's current openness (e.g. after changing settings at runtime).</summary>
        public void Refresh()
        {
            if (settings == null || lid == null || !isActiveAndEnabled) return;
            EnsureColor();

            bool closing = IsClosing();
            float targetGlow = Emergence(lid.Openness, settings.GlowRange, closing);
            float targetBeam = Emergence(lid.Openness, settings.BeamRange, closing);
            glowAmount = Mathf.Lerp(blendFromGlow, targetGlow, blend);
            beamAmount = Mathf.Lerp(blendFromBeam, targetBeam, blend);

            UpdatePulse();
            // Breathing weighs in with the beam, so it is only noticeable once the lid is (nearly) open.
            float breath = pulseTween != null ? (pulse * 2f - 1f) * beamAmount * beamAmount : 0f;

            float width = openingWidth;
            Color tint = color;

            float glowScale = Mathf.Lerp(StartGlowSize, 1f, glowAmount);
            glow.transform.localPosition = Vector3.zero;
            glow.transform.localScale = new Vector3(settings.GlowSize.x * width * glowScale / glow.sprite.bounds.size.x,
                                                    settings.GlowSize.y * width * glowScale / glow.sprite.bounds.size.y, 1f);
            SetAlpha(glow, tint, settings.GlowOpacity * glowAmount * (1f + settings.PulseGlowIntensity * breath));

            float height = settings.BeamHeight * width * Mathf.Lerp(settings.StartHeight, 1f, beamAmount);
            float topWidth = settings.BeamTopWidth * width * Mathf.Lerp(settings.StartWidth, 1f, beamAmount) * (1f + settings.PulseWidth * breath);
            float opacity = beamAmount * (1f + settings.PulseIntensity * breath);
            var basePosition = new Vector3(0f, settings.BeamBaseOffset * width, 0f);
            Vector3 beamSize = beamHaze.sprite.bounds.size;

            beamHaze.transform.localPosition = basePosition;
            beamHaze.transform.localScale = new Vector3(topWidth / beamSize.x, height / beamSize.y, 1f);
            SetAlpha(beamHaze, tint, settings.BeamOpacity * opacity);

            beamCore.transform.localPosition = basePosition;
            beamCore.transform.localScale = new Vector3(topWidth * settings.CoreWidth / beamSize.x, height * CoreHeightRatio / beamSize.y, 1f);
            SetAlpha(beamCore, tint, settings.CoreOpacity * opacity);
        }

        private void OnLidMoved()
        {
            bool closing = IsClosing();
            if (!lid.IsAnimating)
            {
                // Rest or instant change: show the exact state immediately.
                Kill(ref blendTween);
                blend = 1f;
            }
            else if (closing != lastClosing && settings.ReversalBlend > 0f && Application.isPlaying)
            {
                // Reversed mid-slide: the growth and fade curves differ, so blend from what is shown now.
                blendFromGlow = glowAmount;
                blendFromBeam = beamAmount;
                blend = 0f;
                Kill(ref blendTween);
                blendTween = DOTween.To(getBlend, setBlend, 1f, settings.ReversalBlend)
                    .SetEase(Ease.OutSine).SetLink(gameObject).OnUpdate(refresh)
                    .OnComplete(() => blendTween = null);
            }
            lastClosing = closing;
            Refresh();
        }

        private bool IsClosing() => lid.State == SlidingLidAnimator.LidState.Closing || lid.State == SlidingLidAnimator.LidState.Closed;

        // 0..1 emergence for an openness range, shaped by the growth (opening) or fade (closing) curve.
        private float Emergence(float openness, Vector2 range, bool closing)
        {
            float t = range.y > range.x ? Mathf.Clamp01((openness - range.x) / (range.y - range.x)) : (openness >= range.x ? 1f : 0f);
            if (t <= 0f || t >= 1f) return t;
            Ease ease = closing ? settings.FadeEase : settings.GrowthEase;
            return Mathf.Clamp01(EaseManager.Evaluate(ease, null, t, 1f, DOTween.defaultEaseOvershootOrAmplitude, DOTween.defaultEasePeriod));
        }

        private void UpdatePulse()
        {
            bool wanted = IdlePulse && beamAmount > 0f && Application.isPlaying;
            if (wanted == (pulseTween != null)) return;
            if (!wanted)
            {
                Kill(ref pulseTween);
                pulse = 0.5f;
                return;
            }
            // Starts at the neutral point and breathes up and down around it.
            pulse = 0.5f;
            pulseTween = DOTween.To(getPulse, setPulse, 1f, settings.PulseDuration * 0.25f).SetEase(Ease.OutSine)
                .SetLink(gameObject).OnUpdate(refresh)
                .OnComplete(() =>
                {
                    pulseTween = DOTween.To(getPulse, setPulse, 0f, settings.PulseDuration * 0.5f).SetEase(Ease.InOutSine)
                        .SetLoops(-1, LoopType.Yoyo).SetLink(gameObject).OnUpdate(refresh);
                });
        }

        private void EnsureColor()
        {
            if (colorInitialized) return;
            colorInitialized = true;
            color = settings != null ? settings.DefaultColor : Color.white;
        }

        private static void SetAlpha(SpriteRenderer renderer, Color tint, float alpha)
        {
            alpha = Mathf.Clamp01(alpha * tint.a);
            renderer.enabled = alpha > 0f;
            renderer.color = new Color(tint.r, tint.g, tint.b, alpha);
        }

        private static void Kill(ref Tween tween)
        {
            if (tween == null) return;
            tween.Kill();
            tween = null;
        }

        // ---------------------------------------------------------------- generated sprites

        private void AssignSprites()
        {
            glow.sprite = GetGlowSprite();
            Sprite beam = GetBeamSprite(settings.BeamBottomWidth / Mathf.Max(settings.BeamTopWidth, settings.BeamBottomWidth),
                                        settings.EdgeSoftness, settings.Streaks);
            beamHaze.sprite = beam;
            beamCore.sprite = beam;
        }

        // White, tintable beam: tapered (bottom = bottomRatio of the top width), feathered sides, brighter base fading
        // upward, faint streaks that follow the taper. Pivot bottom-center, 1 unit tall. Shared by every lid with the
        // same shape.
        private static Sprite GetBeamSprite(float bottomRatio, float softness, float streaks)
        {
            int key = Mathf.RoundToInt(bottomRatio * 100f) * 1000000 + Mathf.RoundToInt(softness * 100f) * 1000 + Mathf.RoundToInt(streaks * 100f);
            if (BeamSprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            const int w = BeamTextureWidth, h = BeamTextureHeight;
            var pixels = new Color32[w * h];
            float inner = 1f - softness;
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float halfWidth = Mathf.Lerp(bottomRatio, 1f, v);
                float vertical = Mathf.Pow(1f - v, BeamVerticalFalloff) * Mathf.SmoothStep(0f, 1f, v / BeamBaseFade);
                for (int x = 0; x < w; x++)
                {
                    float across = ((x + 0.5f) / w * 2f - 1f) / halfWidth; // -1..1 inside the beam at this height
                    float d = Mathf.Abs(across);
                    float side = d >= 1f ? 0f : d <= inner ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (d - inner) / softness);
                    float streak = 0.5f + 0.25f * Mathf.Sin(across * 7.3f + 1.1f) + 0.25f * Mathf.Sin(across * 13.7f + 2.3f);
                    float alpha = side * vertical * (1f - streaks * streak);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                }
            }

            Sprite sprite = CreateSprite("SlidingLidBeam", w, h, pixels, new Vector2(0.5f, 0f));
            BeamSprites[key] = sprite;
            return sprite;
        }

        // Soft elliptical glow, centered, 1 unit tall and 2 wide.
        private static Sprite GetGlowSprite()
        {
            if (glowSprite != null) return glowSprite;

            const int w = GlowTextureWidth, h = GlowTextureHeight;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f;
                    float dy = (y + 0.5f) / h * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Exp(-GlowFalloff * r * r) * (1f - Mathf.SmoothStep(0f, 1f, (r - 0.7f) / 0.3f));
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                }
            }

            glowSprite = CreateSprite("SlidingLidGlow", w, h, pixels, new Vector2(0.5f, 0.5f));
            return glowSprite;
        }

        private static Sprite CreateSprite(string name, int width, int height, Color32[] pixels, Vector2 pivot)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), pivot, height, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
