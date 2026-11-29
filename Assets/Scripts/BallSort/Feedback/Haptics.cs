using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace BallSort
{
    /// <summary>What a single haptic event is for (tests and the editor log see these; devices map them to native effects).</summary>
    public enum HapticKind
    {
        /// <summary>A light tick for an ordinary tap (buttons, tabs, bottle selection).</summary>
        Tap,
        /// <summary>One soft pulse of the bottle completion pattern.</summary>
        CompletionPulse,
        /// <summary>The slightly firmer pulse when the completed bottle's lid seats.</summary>
        CompletionAccent
    }

    /// <summary>
    /// The game's one haptic feedback system. Every caller goes through here: <see cref="Tap"/> for interactions (all
    /// buttons are wired automatically, see <see cref="AttachTap"/>; bottle taps call it directly) and
    /// <see cref="PlayCompletion"/> for the bottle completion pattern, started by the completion VFX itself.
    ///
    /// - On/off is saved in PlayerPrefs (<see cref="EnabledPrefKey"/>) like the Music / Sound choices; off silences
    ///   everything at once, including a running pattern.
    /// - A tap plays at most once per frame, so one interaction never produces two effects.
    /// - Completion patterns never stack: a bottle completing while another pattern runs extends the one pattern.
    ///   Patterns run on unscaled time in a coroutine (nothing blocks) and stop on a scene change, on
    ///   <see cref="StopCompletion"/> (undo / restart) or when haptics are switched off.
    /// - iOS: UIKit feedback generators (light / soft / medium impacts) through a tiny native plugin
    ///   (Assets/Plugins/iOS/BallSortHaptics.mm). Android: the system Vibrator with predefined effects (API 29+) or very
    ///   short one-shot pulses (API 26+), plain short vibrations on older devices. Everywhere else (editor, desktop)
    ///   nothing vibrates and nothing throws; events are still reported through <see cref="Played"/>.
    /// </summary>
    public static class Haptics
    {
        public const string EnabledPrefKey = "BallSort.Haptics.On";

        // Completion pattern shape.
        private const float PulseInterval = 0.1f;
        private const float AccentMerge = 0.15f; // accents closer together than this play once

        private static bool? enabled;
        private static int lastTapFrame = -1;
        private static IHapticsBackend backend;
        private static HapticsRunner runner;

        /// <summary>Raised whenever the on/off choice changes.</summary>
        public static event Action SettingsChanged;

        /// <summary>Raised for every haptic event actually played (never while off): kind and intensity 0..1.</summary>
        public static event Action<HapticKind, float> Played;

        /// <summary>Editor only: log every event to the Console (Tools ▸ Ball Sort ▸ Haptics Tester).</summary>
        public static bool LogInEditor;

        /// <summary>Tests: replace the platform backend (null = the platform's own).</summary>
        internal static IHapticsBackend BackendOverrideForTests;

        public static bool Enabled
        {
            get
            {
                if (!enabled.HasValue) enabled = PlayerPrefs.GetInt(EnabledPrefKey, 1) == 1;
                return enabled.Value;
            }
        }

        /// <summary>Whether this device can play haptics at all (false in the editor and on desktop).</summary>
        public static bool IsSupported => Backend.IsSupported;

        /// <summary>A bottle completion pattern is running.</summary>
        public static bool IsCompletionPlaying => runner != null && runner.IsPlaying;

        public static void SetEnabled(bool on)
        {
            if (Enabled == on) return;
            enabled = on;
            PlayerPrefs.SetInt(EnabledPrefKey, on ? 1 : 0);
            PlayerPrefs.Save();
            if (!on) StopAll();
            SettingsChanged?.Invoke();
        }

        /// <summary>One light tick for a valid interaction. Further taps in the same frame are ignored.</summary>
        public static void Tap()
        {
            if (!Enabled) return;
            int frame = Time.frameCount;
            if (frame == lastTapFrame) return;
            lastTapFrame = frame;
            Send(HapticKind.Tap, 0.5f);
        }

        /// <summary>
        /// The bottle completion pattern: gentle pulses that swell until <paramref name="accentAt"/> (the lid seating /
        /// final flash), one firmer pulse there, then fade until <paramref name="duration"/> (the end of the glitter).
        /// Times are seconds from now. A pattern already running is extended instead of stacked.
        /// </summary>
        public static void PlayCompletion(object owner, float duration, float accentAt)
        {
            if (!Enabled || owner == null || duration <= 0f) return;
            Runner.Add(owner, duration, Mathf.Clamp(accentAt, 0f, duration));
        }

        /// <summary>Cancels <paramref name="owner"/>'s part of the completion pattern (undo, restart); the pattern ends when no part is left.</summary>
        public static void StopCompletion(object owner)
        {
            if (runner != null && owner != null) runner.Remove(owner);
        }

        /// <summary>Stops any running pattern and the motor at once.</summary>
        public static void StopAll()
        {
            if (runner != null) runner.Clear();
            Backend.Stop();
        }

        /// <summary>
        /// Gives <paramref name="button"/> the tap feedback: one tick when it is clicked (only clicks the button accepts,
        /// i.e. while interactable). Safe to call repeatedly: a button is wired once.
        /// </summary>
        public static void AttachTap(Button button)
        {
            if (button == null || button.GetComponent<TapHaptic>() != null) return;
            button.gameObject.AddComponent<TapHaptic>().hideFlags = HideFlags.HideInInspector;
            button.onClick.AddListener(Tap);
        }

        /// <summary>Whether <paramref name="button"/> gives the tap feedback.</summary>
        public static bool HasTap(Button button) => button != null && button.GetComponent<TapHaptic>() != null;

        /// <summary>Wires every button of <paramref name="scene"/> (inactive ones included).</summary>
        public static void AttachTaps(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                AttachTap(button);
        }

        internal static void Send(HapticKind kind, float intensity)
        {
            intensity = Mathf.Clamp01(intensity);
            try
            {
                Backend.Play(kind, intensity);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Haptics: {kind} failed ({e.Message}); haptics stay silent.");
            }
#if UNITY_EDITOR
            if (LogInEditor) Debug.Log($"[Haptics] {kind} ({intensity:0.00})");
#endif
            Played?.Invoke(kind, intensity);
        }

        private static IHapticsBackend Backend
        {
            get
            {
                if (BackendOverrideForTests != null) return BackendOverrideForTests;
                if (backend != null) return backend;
#if UNITY_IOS && !UNITY_EDITOR
                backend = new IosHaptics();
#elif UNITY_ANDROID && !UNITY_EDITOR
                backend = AndroidHaptics.TryCreate() ?? (IHapticsBackend)new SilentHaptics();
#else
                backend = new SilentHaptics();
#endif
                return backend;
            }
        }

        private static HapticsRunner Runner
        {
            get
            {
                if (runner != null) return runner;
                var go = new GameObject("Haptics") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<HapticsRunner>();
                return runner;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            enabled = null;
            lastTapFrame = -1;
            backend = null;
            runner = null;
            BackendOverrideForTests = null;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        }

        // Every scene's buttons get the tap feedback; buttons built later in code get it from UiKit.Button.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            SceneManager.activeSceneChanged += HandleActiveSceneChanged;
            for (int i = 0; i < SceneManager.sceneCount; i++) AttachTaps(SceneManager.GetSceneAt(i));
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => AttachTaps(scene);

        // Leaving a scene cancels its celebration.
        private static void HandleActiveSceneChanged(Scene from, Scene to)
        {
            if (runner != null) runner.Clear();
        }

        // ------------------------------------------------------------ pattern runner

        /// <summary>Marks a button already wired by <see cref="AttachTap"/>.</summary>
        private sealed class TapHaptic : MonoBehaviour
        {
        }

        private sealed class HapticsRunner : MonoBehaviour
        {
            private sealed class Part
            {
                public float End;
                public float Accent;
                public bool AccentPlayed;
            }

            private readonly Dictionary<object, Part> parts = new Dictionary<object, Part>();
            private Coroutine routine;

            public bool IsPlaying => routine != null;

            public void Add(object owner, float duration, float accentAt)
            {
                float now = Time.unscaledTime;
                var part = new Part { End = now + duration, Accent = now + accentAt };
                // Accents of near-simultaneous completions merge into one.
                foreach (Part other in parts.Values)
                    if (Mathf.Abs(other.Accent - part.Accent) < AccentMerge)
                        part.AccentPlayed = true;
                parts[owner] = part;
                if (routine == null) routine = StartCoroutine(Play());
            }

            public void Remove(object owner)
            {
                parts.Remove(owner);
                if (parts.Count == 0) Clear();
            }

            public void Clear()
            {
                parts.Clear();
                if (routine != null) StopCoroutine(routine);
                routine = null;
            }

            private IEnumerator Play()
            {
                var due = new List<Part>();
                while (parts.Count > 0)
                {
                    float now = Time.unscaledTime;
                    due.Clear();
                    float end = 0f, nextAccent = float.MaxValue;
                    foreach (Part part in parts.Values)
                    {
                        end = Mathf.Max(end, part.End);
                        if (!part.AccentPlayed && now >= part.Accent) due.Add(part);
                        else if (!part.AccentPlayed) nextAccent = Mathf.Min(nextAccent, part.Accent);
                    }
                    if (now >= end) break;

                    if (due.Count > 0)
                    {
                        foreach (Part part in due) part.AccentPlayed = true;
                        Send(HapticKind.CompletionAccent, 0.8f);
                    }
                    else
                    {
                        // Swell toward the next accent, then fade out toward the end.
                        float intensity = nextAccent < float.MaxValue
                            ? Mathf.Lerp(0.35f, 0.6f, 1f - Mathf.Clamp01((nextAccent - now) / 0.6f))
                            : Mathf.Lerp(0.15f, 0.45f, Mathf.Clamp01((end - now) / 0.5f));
                        Send(HapticKind.CompletionPulse, intensity);
                    }

                    // Wait one pulse, or less when an accent falls inside it.
                    float wait = Mathf.Min(PulseInterval, Mathf.Max(0.02f, nextAccent - now), end - now);
                    yield return new WaitForSecondsRealtime(Mathf.Max(0.02f, wait));
                }
                parts.Clear();
                routine = null;
            }

            private void OnDestroy()
            {
                if (runner == this) runner = null;
            }
        }
    }

    // ------------------------------------------------------------ platform backends

    internal interface IHapticsBackend
    {
        bool IsSupported { get; }
        void Play(HapticKind kind, float intensity);
        void Stop();
    }

    /// <summary>Editor, desktop, or a device without a vibrator: nothing happens.</summary>
    internal sealed class SilentHaptics : IHapticsBackend
    {
        public bool IsSupported => false;
        public void Play(HapticKind kind, float intensity) { }
        public void Stop() { }
    }

#if UNITY_IOS && !UNITY_EDITOR
    /// <summary>UIKit feedback generators (Taptic Engine) via Assets/Plugins/iOS/BallSortHaptics.mm.</summary>
    internal sealed class IosHaptics : IHapticsBackend
    {
        // Styles understood by the plugin: 0 light, 1 medium, 2 soft.
        [DllImport("__Internal")] private static extern void BallSortHaptics_Impact(int style, float intensity);
        [DllImport("__Internal")] private static extern int BallSortHaptics_IsSupported();

        public bool IsSupported => BallSortHaptics_IsSupported() != 0;

        public void Play(HapticKind kind, float intensity)
        {
            switch (kind)
            {
                case HapticKind.Tap: BallSortHaptics_Impact(0, 0.55f); break;
                case HapticKind.CompletionPulse: BallSortHaptics_Impact(2, intensity); break;
                default: BallSortHaptics_Impact(1, intensity); break;
            }
        }

        public void Stop() { } // impacts are single taps: nothing keeps running
    }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// android.os.Vibrator: predefined TICK / CLICK effects on API 29+, short one-shot pulses with amplitude on API 26+,
    /// and plain very short vibrations below that. The VIBRATE permission is added to the manifest by Unity because
    /// <see cref="Handheld.Vibrate"/> is referenced below (never called for ordinary taps: it is too long).
    /// </summary>
    internal sealed class AndroidHaptics : IHapticsBackend
    {
        private const int EffectClick = 0, EffectTick = 2;
        private readonly AndroidJavaObject vibrator;
        private readonly AndroidJavaClass effects;
        private readonly int sdk;
        private readonly bool amplitude;

        // Never true: only makes Unity add android.permission.VIBRATE.
        private static readonly bool referenceVibratePermission = Environment.TickCount == int.MinValue;

        private AndroidHaptics(AndroidJavaObject vibrator, int sdk)
        {
            this.vibrator = vibrator;
            this.sdk = sdk;
            if (sdk >= 26)
            {
                effects = new AndroidJavaClass("android.os.VibrationEffect");
                amplitude = vibrator.Call<bool>("hasAmplitudeControl");
            }
            if (referenceVibratePermission) Handheld.Vibrate();
        }

        public static AndroidHaptics TryCreate()
        {
            try
            {
                int sdk = new AndroidJavaClass("android.os.Build$VERSION").GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    AndroidJavaObject vibrator;
                    if (sdk >= 31)
                    {
                        using (AndroidJavaObject manager = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager"))
                            vibrator = manager?.Call<AndroidJavaObject>("getDefaultVibrator");
                    }
                    else vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    if (vibrator == null || !vibrator.Call<bool>("hasVibrator")) return null;
                    return new AndroidHaptics(vibrator, sdk);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Haptics: no Android vibrator ({e.Message}).");
                return null;
            }
        }

        public bool IsSupported => true;

        public void Play(HapticKind kind, float intensity)
        {
            if (kind == HapticKind.Tap && sdk >= 29)
            {
                Vibrate(effects.CallStatic<AndroidJavaObject>("createPredefined", EffectTick));
                return;
            }
            if (kind == HapticKind.CompletionAccent && sdk >= 29 && !amplitude)
            {
                Vibrate(effects.CallStatic<AndroidJavaObject>("createPredefined", EffectClick));
                return;
            }
            long ms = kind == HapticKind.CompletionAccent ? 28 : kind == HapticKind.CompletionPulse ? 14 : 12;
            if (sdk >= 26)
            {
                int amp = amplitude ? Mathf.Clamp(Mathf.RoundToInt(intensity * 200f), 1, 255) : -1; // -1 = DEFAULT_AMPLITUDE
                Vibrate(effects.CallStatic<AndroidJavaObject>("createOneShot", ms, amp));
            }
            else vibrator.Call("vibrate", ms);
        }

        private void Vibrate(AndroidJavaObject effect)
        {
            using (effect) vibrator.Call("vibrate", effect);
        }

        public void Stop() => vibrator.Call("cancel");
    }
#endif
}
