using System;
using UnityEngine;

namespace BallSort
{
    /// <summary>Every sound effect the game plays (see <see cref="AudioManager.Play"/>).</summary>
    public enum SoundEffect
    {
        PlayButton,
        BallLand,
        BottleComplete,
        LidClose,
        PressureDown,
        CabinetUnlock,
        MysteryReveal,
        MagazineAdvance,
        LevelWin,
        LevelStuck
    }

    /// <summary>
    /// Audio clips and volumes, read by <see cref="AudioManager"/>. Lives in Resources so the manager finds it from any
    /// scene. Built (clips assigned) by Tools ▸ Ball Sort ▸ Set Up Audio; existing values are kept on a rebuild.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioSettings", menuName = "Ball Sort/Audio Settings")]
    public sealed class AudioSettings : ScriptableObject
    {
        /// <summary>Resources path of the asset.</summary>
        public const string ResourcePath = "AudioSettings";

        [Serializable]
        public sealed class Sound
        {
            [SerializeField] private AudioClip clip;
            [Tooltip("Relative to the SFX volume.")]
            [Range(0f, 1f)] [SerializeField] private float volume = 1f;
            [Tooltip("Repeats of this sound closer together than this (seconds) are skipped, e.g. a group of balls landing.")]
            [Min(0f)] [SerializeField] private float minInterval;

            public Sound(float volume = 1f, float minInterval = 0f)
            {
                this.volume = volume;
                this.minInterval = minInterval;
            }

            public AudioClip Clip { get => clip; set => clip = value; }
            public float Volume => volume;
            public float MinInterval => minInterval;
        }

        [Header("Music")]
        [SerializeField] private AudioClip music;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.5f;

        [Header("Sound effects")]
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 1f;
        [SerializeField] private Sound playButton = new Sound();
        [SerializeField] private Sound ballLand = new Sound(0.8f, 0.06f);
        [SerializeField] private Sound bottleComplete = new Sound();
        [SerializeField] private Sound lidClose = new Sound(1f, 0.05f);
        [SerializeField] private Sound pressureDown = new Sound();
        [SerializeField] private Sound cabinetUnlock = new Sound();
        [SerializeField] private Sound mysteryReveal = new Sound(1f, 0.05f);
        [SerializeField] private Sound magazineAdvance = new Sound();
        [SerializeField] private Sound levelWin = new Sound();
        [SerializeField] private Sound levelStuck = new Sound();

        public AudioClip Music { get => music; set => music = value; }
        public float MusicVolume => musicVolume;
        public float SfxVolume => sfxVolume;

        public Sound Get(SoundEffect effect)
        {
            switch (effect)
            {
                case SoundEffect.PlayButton: return playButton;
                case SoundEffect.BallLand: return ballLand;
                case SoundEffect.BottleComplete: return bottleComplete;
                case SoundEffect.LidClose: return lidClose;
                case SoundEffect.PressureDown: return pressureDown;
                case SoundEffect.CabinetUnlock: return cabinetUnlock;
                case SoundEffect.MysteryReveal: return mysteryReveal;
                case SoundEffect.MagazineAdvance: return magazineAdvance;
                case SoundEffect.LevelWin: return levelWin;
                case SoundEffect.LevelStuck: return levelStuck;
                default: throw new ArgumentOutOfRangeException(nameof(effect), effect, null);
            }
        }
    }
}
