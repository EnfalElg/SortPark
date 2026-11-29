using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The white light of a Pressure Button assembly, along the bridge of the base artwork between the two cups, with a
    /// glowing indicator in the bridge's middle. Both sit at fixed places on the bridge as drawn (the bridge itself is
    /// part of the base and never stretches); they scale with the assembly. Lit (white, from the settings) while the button is pressed: the
    /// light fades in, then breathes gently; released, it fades out to a dim grey indicator.
    ///
    /// Hierarchy (inside the PressureButtonAssembly prefab, built by Tools ▸ Ball Sort ▸ Rebuild Pressure Button):
    ///   ConnectionLight - this; in the middle of the bridge's front face
    ///   ├─ Glow         - soft light along the bridge (unlit, tinted)
    ///   └─ Indicator    - soft dot in the bridge's middle (unlit, tinted)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PressureConnectionView : MonoBehaviour
    {
        [SerializeField] private PressureButtonSettings settings;
        [SerializeField] private SpriteRenderer glow;
        [SerializeField] private SpriteRenderer indicator;

        private Vector3 indicatorRestScale = Vector3.one;
        private Sequence lightTween;
        private float lightLevel; // 0 = off .. 1 = full intensity (pulse on top)
        private float pulse = 1f;

        public bool IsLit { get; private set; }
        public float LightAmount => lightLevel * pulse;
        public SpriteRenderer Glow => glow;
        public SpriteRenderer Indicator => indicator;

        private void Awake()
        {
            if (indicator != null) indicatorRestScale = indicator.transform.localScale;
            if (settings != null)
            {
                Color color = settings.LightColor;
                if (glow != null) glow.color = color;
                if (indicator != null) indicator.color = color;
            }
            ApplyLight();
        }

        private void OnDestroy() => KillLight();

        /// <summary>Turns the light on (fade in, then breathe) or off (fade out). Nothing happens if it already is.</summary>
        public void SetLit(bool lit)
        {
            if (IsLit == lit) return;
            IsLit = lit;
            KillLight();
            if (settings == null)
            {
                lightLevel = lit ? 1f : 0f;
                pulse = 1f;
                ApplyLight();
                return;
            }

            float duration = lit ? settings.GlowFadeIn : settings.GlowFadeOut;
            lightTween = DOTween.Sequence();
            lightTween.Append(DOTween.To(() => lightLevel, v => { lightLevel = v; ApplyLight(); }, lit ? 1f : 0f, duration).SetEase(lit ? Ease.OutSine : Ease.InSine));
            lightTween.Join(DOTween.To(() => pulse, v => { pulse = v; ApplyLight(); }, 1f, duration));
            lightTween.SetLink(gameObject).OnComplete(() =>
            {
                lightTween = null;
                if (IsLit) StartBreathing();
            });
        }

        /// <summary>Shows lit or dark at once (level load, resync).</summary>
        public void SnapLit(bool lit)
        {
            KillLight();
            IsLit = lit;
            lightLevel = lit ? 1f : 0f;
            pulse = 1f;
            ApplyLight();
            if (lit) StartBreathing();
        }

        // The idle pulse at full light: down to the minimum and back, until released or resynced.
        private void StartBreathing()
        {
            if (settings == null) return;
            lightTween = DOTween.Sequence();
            lightTween.Append(DOTween.To(() => 1f, v => { pulse = v; ApplyLight(); }, settings.PulseMinimum, settings.PulseDuration * 0.5f).SetEase(Ease.InOutSine));
            lightTween.Append(DOTween.To(() => settings.PulseMinimum, v => { pulse = v; ApplyLight(); }, 1f, settings.PulseDuration * 0.5f).SetEase(Ease.InOutSine));
            lightTween.SetLoops(-1).SetLink(gameObject);
        }

        private void ApplyLight()
        {
            float full = settings != null ? settings.GlowIntensity : 0.8f;
            float intensity = full * lightLevel;
            if (glow != null)
            {
                SetAlpha(glow, intensity * Mathf.Lerp(0.75f, 1f, pulse));
                glow.enabled = lightLevel > 0.001f;
            }
            if (indicator != null)
            {
                // Grey and dim while inactive, cross-fading to the breathing active color as the light comes on.
                Color inactive = settings != null ? settings.InactiveColor : Color.grey;
                Color color = Color.Lerp(inactive, settings != null ? settings.LightColor : Color.white, lightLevel);
                color.a = Mathf.Lerp(settings != null ? settings.InactiveIntensity : 0.5f, full * pulse, lightLevel);
                indicator.color = color;
                indicator.enabled = color.a > 0.001f;
                float grow = Mathf.Lerp(1f, settings != null ? settings.IndicatorPulseScale : 1.1f, Mathf.InverseLerp(settings != null ? settings.PulseMinimum : 0.65f, 1f, pulse));
                indicator.transform.localScale = indicatorRestScale * Mathf.Lerp(0.6f, grow, lightLevel);
            }
        }

        private static void SetAlpha(SpriteRenderer renderer, float alpha)
        {
            Color c = renderer.color;
            c.a = alpha;
            renderer.color = c;
        }

        private void KillLight()
        {
            if (lightTween == null) return;
            lightTween.Kill();
            lightTween = null;
        }
    }
}
