using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort
{
    /// <summary>
    /// Plays the background music and the sound effects, and keeps the player's Music / Sound on-off choices.
    ///
    /// Created once before the first scene loads (whichever scene that is: the main menu, the game scene or a test
    /// level) from <see cref="AudioSettings"/> in Resources, and kept across scene loads, so the music never restarts
    /// and a sound started just before a scene change plays to its end. Two non-spatial sources: a looping music
    /// source and one shared SFX source whose <see cref="AudioSource.PlayOneShot(AudioClip, float)"/> lets effects overlap.
    /// Scenes without an AudioListener of their own (the main menu) use the manager's.
    ///
    /// Gameplay code calls <see cref="Play"/> at the moment the event happens; it does nothing when sound effects are
    /// off or no manager exists (e.g. EditMode tests). Both choices default to on and are saved in PlayerPrefs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour
    {
        public const string MusicPrefKey = "BallSort.Audio.MusicOn";
        public const string SfxPrefKey = "BallSort.Audio.SfxOn";

        private static AudioManager instance;

        private AudioSettings settings;
        private AudioSource musicSource;
        private AudioSource sfxSource;
        private AudioListener ownListener;
        private float[] lastPlayed;
        private bool musicStarted;

        public static AudioManager Instance => instance;

        /// <summary>Raised when Music or Sound is switched on or off.</summary>
        public static event Action SettingsChanged;

        /// <summary>Raised for each effect actually played (not skipped).</summary>
        public static event Action<SoundEffect> EffectPlayed;

        public bool MusicEnabled { get; private set; }
        public bool SfxEnabled { get; private set; }
        public AudioSettings Settings => settings;
        public AudioSource MusicSource => musicSource;
        public AudioSource SfxSource => sfxSource;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Bootstrap()
        {
            if (instance != null) return;
            var loaded = Resources.Load<AudioSettings>(AudioSettings.ResourcePath);
            if (loaded == null)
            {
                Debug.LogWarning($"[Audio] No AudioSettings at Resources/{AudioSettings.ResourcePath}; the game runs without sound. " +
                                 "Run Tools ▸ Ball Sort ▸ Set Up Audio.");
                return;
            }

            var go = new GameObject("AudioManager");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioManager>().Initialize(loaded);
        }

        /// <summary>Plays <paramref name="effect"/> once, overlapping any sound already playing.</summary>
        public static void Play(SoundEffect effect)
        {
            if (instance != null) instance.PlayEffect(effect);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Initialize(AudioSettings audioSettings)
        {
            settings = audioSettings;
            lastPlayed = new float[Enum.GetValues(typeof(SoundEffect)).Length];
            for (int i = 0; i < lastPlayed.Length; i++) lastPlayed[i] = float.NegativeInfinity;

            musicSource = CreateSource("Music");
            musicSource.loop = true;
            musicSource.clip = settings.Music;
            sfxSource = CreateSource("SFX");
            ownListener = gameObject.AddComponent<AudioListener>();
            ownListener.enabled = false;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            MusicEnabled = PlayerPrefs.GetInt(MusicPrefKey, 1) == 1;
            SfxEnabled = PlayerPrefs.GetInt(SfxPrefKey, 1) == 1;
            ApplyVolumes();
            UpdateMusic();
        }

#if UNITY_EDITOR
        // Volumes follow the settings asset live, so they can be tuned in the Inspector during play (editor only;
        // in a build nothing changes them after Initialize).
        private void Update()
        {
            if (settings != null) ApplyVolumes();
        }
#endif

        // Exactly one listener: the manager's only when the scene brings none (2D sounds don't depend on its position).
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            bool sceneHasListener = false;
            foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (listener != ownListener && listener.isActiveAndEnabled) sceneHasListener = true;
            }
            ownListener.enabled = !sceneHasListener;
        }

        public void SetMusicEnabled(bool enabled)
        {
            if (MusicEnabled == enabled) return;
            MusicEnabled = enabled;
            PlayerPrefs.SetInt(MusicPrefKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            UpdateMusic();
            SettingsChanged?.Invoke();
        }

        public void SetSfxEnabled(bool enabled)
        {
            if (SfxEnabled == enabled) return;
            SfxEnabled = enabled;
            PlayerPrefs.SetInt(SfxPrefKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            if (!enabled) sfxSource.Stop(); // cuts the effects still ringing
            SettingsChanged?.Invoke();
        }

        private void PlayEffect(SoundEffect effect)
        {
            if (!SfxEnabled) return;
            AudioSettings.Sound sound = settings.Get(effect);
            if (sound.Clip == null) return;

            int index = (int)effect;
            float now = Time.unscaledTime;
            if (now - lastPlayed[index] < sound.MinInterval) return;
            lastPlayed[index] = now;

            sfxSource.PlayOneShot(sound.Clip, sound.Volume);
            EffectPlayed?.Invoke(effect);
        }

        // Off pauses the music; on resumes it where it stopped (or starts it, if it was off since launch).
        private void UpdateMusic()
        {
            if (musicSource.clip == null) return;
            if (!MusicEnabled)
            {
                musicSource.Pause();
            }
            else if (musicStarted)
            {
                musicSource.UnPause();
            }
            else
            {
                musicStarted = true;
                musicSource.Play();
            }
        }

        private void ApplyVolumes()
        {
            musicSource.volume = settings.MusicVolume;
            sfxSource.volume = settings.SfxVolume;
        }

        private AudioSource CreateSource(string sourceName)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D
            return source;
        }
    }
}
