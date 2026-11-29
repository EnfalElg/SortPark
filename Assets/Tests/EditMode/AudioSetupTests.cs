using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.Tests
{
    // Checks the generated audio setup inside the Unity Editor (Test Runner ▸ EditMode).
    // Run Tools ▸ Ball Sort ▸ Set Up Audio first.
    public class AudioSetupTests
    {
        private const string Hint = "Run Tools ▸ Ball Sort ▸ Set Up Audio.";
        private const string ClipFolder = "Assets/Audio/Sort-Park-Ses-Efektleri/";

        private static AudioSettings Settings()
        {
            var settings = Resources.Load<AudioSettings>(AudioSettings.ResourcePath);
            Assert.IsNotNull(settings, $"No AudioSettings in Resources. {Hint}");
            return settings;
        }

        [Test]
        public void Music_IsTheProvidedLoop_Streamed()
        {
            AudioSettings settings = Settings();
            Assert.IsNotNull(settings.Music, Hint);
            Assert.AreEqual(ClipFolder + "Sort_Park_Playloop_2026-11-25T200026 copy.mp3", AssetDatabase.GetAssetPath(settings.Music));
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(settings.Music));
            Assert.AreEqual(AudioClipLoadType.Streaming, importer.defaultSampleSettings.loadType);
        }

        [TestCase(SoundEffect.PlayButton, "playbutton_tap.wav")]
        [TestCase(SoundEffect.BallLand, "ball_land_02.wav")]
        [TestCase(SoundEffect.BottleComplete, "tube_complete.wav")]
        [TestCase(SoundEffect.LidClose, "cap_close.wav")]
        [TestCase(SoundEffect.PressureDown, "pressure_down.wav")]
        [TestCase(SoundEffect.CabinetUnlock, "locker_unlock.wav")]
        [TestCase(SoundEffect.MysteryReveal, "mystery_reveal.wav")]
        [TestCase(SoundEffect.MagazineAdvance, "ballcharger_advance.wav")]
        [TestCase(SoundEffect.LevelWin, "level_win.wav")]
        [TestCase(SoundEffect.LevelStuck, "level_stuck.wav")]
        public void EachEffect_UsesItsProvidedClip(SoundEffect effect, string file)
        {
            AudioClip clip = Settings().Get(effect).Clip;
            Assert.IsNotNull(clip, $"{effect} has no clip. {Hint}");
            Assert.AreEqual(ClipFolder + file, AssetDatabase.GetAssetPath(clip));
        }

        [Test]
        public void EveryEffect_HasAClip()
        {
            AudioSettings settings = Settings();
            foreach (SoundEffect effect in System.Enum.GetValues(typeof(SoundEffect)))
                Assert.IsNotNull(settings.Get(effect).Clip, $"{effect} has no clip. {Hint}");
        }

        [Test]
        public void BallLand_HasAMinimumInterval()
        {
            Assert.Greater(Settings().Get(SoundEffect.BallLand).MinInterval, 0f, "Rapid group landings are thinned out.");
        }

        [Test]
        public void MainMenu_HasMusicAndSoundToggles()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Additive);
            try
            {
                AudioToggleButton[] toggles = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<AudioToggleButton>(true)).ToArray();
                Assert.AreEqual(2, toggles.Length, Hint);
                AudioToggleButton music = toggles.Single(t => t.Target == AudioToggleButton.Channel.Music);
                AudioToggleButton sound = toggles.Single(t => t.Target == AudioToggleButton.Channel.Sound);
                Assert.AreEqual("MusicButton", music.name);
                Assert.AreEqual("SoundButton", sound.name);
                foreach (AudioToggleButton toggle in toggles)
                {
                    Assert.IsNotNull(new SerializedObject(toggle).FindProperty("label").objectReferenceValue, $"{toggle.name} has no label.");
                    Assert.AreEqual(0, toggle.GetComponent<Button>().onClick.GetPersistentEventCount(), $"{toggle.name} must not start the game.");
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
