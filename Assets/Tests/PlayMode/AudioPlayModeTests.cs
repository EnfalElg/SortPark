using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>
    /// The audio system in the real scenes: one persistent <see cref="AudioManager"/> from any start scene, looping music
    /// across scene loads, independent saved Music / Sound switches and the main menu buttons, and every effect played
    /// once, at its gameplay moment. The player's saved choices are restored after each test.
    /// </summary>
    public class AudioPlayModeTests : PlayModeTestBase
    {
        private readonly List<(SoundEffect effect, int frame)> played = new List<(SoundEffect, int)>();
        private System.Action<SoundEffect> onPlayed;
        private int savedMusic, savedSfx;
        private bool hadMusic, hadSfx;

        private static AudioManager Audio => AudioManager.Instance;

        [SetUp]
        public void SetUpAudio()
        {
            hadMusic = PlayerPrefs.HasKey(AudioManager.MusicPrefKey);
            hadSfx = PlayerPrefs.HasKey(AudioManager.SfxPrefKey);
            savedMusic = PlayerPrefs.GetInt(AudioManager.MusicPrefKey, 1);
            savedSfx = PlayerPrefs.GetInt(AudioManager.SfxPrefKey, 1);

            if (Audio == null) AudioManager.Bootstrap();
            Assert.IsNotNull(Audio, "No AudioManager. Run Tools ▸ Ball Sort ▸ Set Up Audio.");
            Audio.SetMusicEnabled(true);
            Audio.SetSfxEnabled(true);

            played.Clear();
            onPlayed = effect => played.Add((effect, Time.frameCount));
            AudioManager.EffectPlayed += onPlayed;
        }

        [TearDown]
        public void RestorePreferences()
        {
            AudioManager.EffectPlayed -= onPlayed;
            if (Audio != null)
            {
                Audio.SetMusicEnabled(savedMusic == 1);
                Audio.SetSfxEnabled(savedSfx == 1);
            }
            if (!hadMusic) PlayerPrefs.DeleteKey(AudioManager.MusicPrefKey);
            if (!hadSfx) PlayerPrefs.DeleteKey(AudioManager.SfxPrefKey);
            PlayerPrefs.Save();
        }

        private int Count(SoundEffect effect) => played.Count(p => p.effect == effect);

        private IEnumerator WaitFor(System.Func<bool> condition)
        {
            for (float t = 0f; !condition() && t < Timeout; t += Time.deltaTime) yield return null;
            Assert.IsTrue(condition(), "Timed out.");
        }

        private static IEnumerator Frames(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        private static IEnumerator LoadMainMenu()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
        }

        // ---------------------------------------------------------------- music and manager

        [UnityTest]
        public IEnumerator Music_LoopsAndKeepsPlaying_AcrossSceneLoads_WithOneManager()
        {
            yield return LoadMainMenu();
            AudioManager manager = Audio;
            AudioSource music = manager.MusicSource;
            Assert.AreSame(manager.Settings.Music, music.clip);
            Assert.IsTrue(music.loop, "The music loops.");
            Assert.AreEqual(0f, music.spatialBlend, "2D.");
            Assert.IsTrue(music.isPlaying, "Music starts with the game.");
            yield return Frames(0.3f);
            float before = music.time;

            yield return Load(Mixed);
            Assert.AreSame(manager, Audio, "The same manager survives the scene load.");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioManager>(FindObjectsSortMode.None).Length, "No duplicate manager.");
            Assert.IsTrue(music.isPlaying);
            Assert.GreaterOrEqual(music.time, before, "The music continued instead of restarting.");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Count(s => s.isPlaying && s.clip == music.clip),
                            "No second music track.");

            yield return LoadMainMenu();
            Assert.AreSame(manager, Audio);
            Assert.IsTrue(music.isPlaying);
        }

        [UnityTest]
        public IEnumerator EveryScene_HasExactlyOneActiveListener()
        {
            yield return LoadMainMenu();
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled), "Main menu.");
            yield return Load(Mixed);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled), "Game scene.");
        }

        [UnityTest]
        public IEnumerator MusicAndSound_SwitchIndependently()
        {
            yield return Load(Mixed);
            Audio.SetMusicEnabled(false);
            Assert.IsFalse(Audio.MusicEnabled);
            Assert.IsTrue(Audio.SfxEnabled, "Music off leaves the effects on.");
            Assert.IsFalse(Audio.MusicSource.isPlaying);
            AudioManager.Play(SoundEffect.LevelWin);
            Assert.AreEqual(1, Count(SoundEffect.LevelWin));

            Audio.SetMusicEnabled(true);
            Audio.SetSfxEnabled(false);
            yield return null;
            Assert.IsTrue(Audio.MusicSource.isPlaying, "The music resumes.");
            AudioManager.Play(SoundEffect.LevelStuck);
            Assert.AreEqual(0, Count(SoundEffect.LevelStuck), "Sound off stops every later effect at once.");
            Assert.IsTrue(Audio.MusicEnabled, "Sound off leaves the music on.");
        }

        [UnityTest]
        public IEnumerator Preferences_DefaultOn_AndSurviveARestart()
        {
            PlayerPrefs.DeleteKey(AudioManager.MusicPrefKey);
            PlayerPrefs.DeleteKey(AudioManager.SfxPrefKey);
            yield return Restart();
            Assert.IsTrue(Audio.MusicEnabled, "A new player hears music...");
            Assert.IsTrue(Audio.SfxEnabled, "...and effects.");

            Audio.SetMusicEnabled(false);
            yield return Restart();
            Assert.IsFalse(Audio.MusicEnabled, "Saved: music off.");
            Assert.IsTrue(Audio.SfxEnabled);
            Assert.IsFalse(Audio.MusicSource.isPlaying);

            Audio.SetMusicEnabled(true);
            Audio.SetSfxEnabled(false);
            yield return Restart();
            Assert.IsTrue(Audio.MusicEnabled);
            Assert.IsFalse(Audio.SfxEnabled, "Saved: sound off.");
            Assert.IsTrue(Audio.MusicSource.isPlaying);

            // A new game session: the manager is created again from the saved choices.
            IEnumerator Restart()
            {
                Object.Destroy(Audio.gameObject);
                yield return null;
                Assert.IsNull(Audio);
                AudioManager.Bootstrap();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Effects_Overlap_AndRepeatsInsideTheMinimumIntervalAreSkipped()
        {
            yield return Load(Mixed);
            AudioManager.Play(SoundEffect.LevelWin);
            AudioManager.Play(SoundEffect.CabinetUnlock);
            AudioManager.Play(SoundEffect.BallLand);
            AudioManager.Play(SoundEffect.BallLand);
            Assert.AreEqual(1, Count(SoundEffect.LevelWin));
            Assert.AreEqual(1, Count(SoundEffect.CabinetUnlock), "Started while another effect plays.");
            Assert.AreEqual(1, Count(SoundEffect.BallLand), "Same-frame repeats are thinned out.");
            Assert.AreEqual(0f, Audio.SfxSource.spatialBlend, "2D.");

            yield return Frames(Audio.Settings.Get(SoundEffect.BallLand).MinInterval + 0.05f);
            AudioManager.Play(SoundEffect.BallLand);
            Assert.AreEqual(2, Count(SoundEffect.BallLand));
        }

        // ---------------------------------------------------------------- main menu

        [UnityTest]
        public IEnumerator MenuToggles_ShowTheState_AndSwitchOnlyTheirChannel()
        {
            Audio.SetSfxEnabled(false);
            yield return LoadMainMenu();
            AudioToggleButton music = FindButton("MusicButton").GetComponent<AudioToggleButton>();
            AudioToggleButton sound = FindButton("SoundButton").GetComponent<AudioToggleButton>();
            Text musicLabel = music.GetComponentInChildren<Text>();
            Text soundLabel = sound.GetComponentInChildren<Text>();
            Assert.AreEqual("Music: On", musicLabel.text, "Correct as soon as the menu opens.");
            Assert.AreEqual("Sound: Off", soundLabel.text);

            music.GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(Audio.MusicEnabled, "One tap, one switch (no duplicate listener).");
            Assert.IsFalse(Audio.SfxEnabled);
            Assert.AreEqual("Music: Off", musicLabel.text);
            Assert.AreEqual(0, PlayerPrefs.GetInt(AudioManager.MusicPrefKey, 1), "Saved.");

            sound.GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(Audio.SfxEnabled);
            Assert.IsFalse(Audio.MusicEnabled, "Sound leaves the music alone.");
            Assert.AreEqual("Sound: On", soundLabel.text);

            // Reopened (disabled and enabled again): still one switch per tap, state still shown.
            music.gameObject.SetActive(false);
            music.gameObject.SetActive(true);
            music.GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(Audio.MusicEnabled);
            Assert.AreEqual("Music: On", musicLabel.text);

            // Back to the menu: the new buttons show the saved state.
            Audio.SetMusicEnabled(false);
            yield return LoadMainMenu();
            Assert.AreEqual("Music: Off", FindButton("MusicButton").GetComponentInChildren<Text>().text);
        }

        [UnityTest]
        public IEnumerator PlayButton_TapSound_PlaysOnceAtThePress_NotAtTheLevelStart()
        {
            // Independent of the machine's real save (whose current level might not exist yet, which disables Play).
            GameSaveStore.OverrideForTests(new MemoryKeyValueStore());
            try
            {
                yield return LoadMainMenu();
                Assert.Less(Audio.Settings.Get(SoundEffect.PlayButton).Clip.length, 1.3f, "The 0.75 s of leading silence is gone.");
                FindButton("PlayButton").onClick.Invoke();
                Assert.AreEqual(1, Count(SoundEffect.PlayButton), "Played once, at the press.");
                FindButton("PlayButton").onClick.Invoke(); // a repeated tap during the transition
                yield return WaitFor(() => SceneManager.GetActiveScene().name == "SampleScene");
                yield return WaitFor(() => !SceneTransition.IsBusy); // the iris finishes inside this test
                Assert.AreEqual(1, Count(SoundEffect.PlayButton), "Never again, and nothing as the level starts.");
            }
            finally
            {
                GameSaveStore.OverrideForTests(null);
            }
        }

        // ---------------------------------------------------------------- gameplay moments

        [UnityTest]
        public IEnumerator BallLand_PlaysAtFirstContact_BeforeTheBounce()
        {
            yield return Load(Mixed); // top_middle = [b, r] -> bottom_left = [r]
            BottleView destination = View("bottom_left");
            Vector3 slot = destination.GetSlotPosition(1);
            BallView lander = null;
            Vector3 atSound = default;
            bool movingAtSound = false;
            void Capture(SoundEffect effect)
            {
                if (effect != SoundEffect.BallLand || lander != null) return;
                lander = Board.GetBallView(destination.Bottle.Top);
                atSound = lander.transform.position;
                movingAtSound = lander.IsMoving;
            }
            AudioManager.EffectPlayed += Capture;
            try
            {
                yield return Move("top_middle", "bottom_left");
            }
            finally
            {
                AudioManager.EffectPlayed -= Capture;
            }

            Assert.AreEqual(1, Count(SoundEffect.BallLand));
            Assert.IsNotNull(lander);
            Assert.IsTrue(movingAtSound, "The bounce was still to come.");
            Assert.Less(Mathf.Abs(atSound.y - slot.y), lander.Radius * 0.25f, "The ball was touching its slot.");
            Assert.AreEqual(0, Count(SoundEffect.BottleComplete));
        }

        [UnityTest]
        public IEnumerator GroupLanding_PlaysPerBallWithinTheMinimumInterval()
        {
            yield return LoadJson("audio_group.json", @"{ ""schemaVersion"": 1, ""id"": ""audio_group"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.3, 0.4], ""balls"": [ { ""color"": ""blue"" }, { ""color"": ""blue"" }, { ""color"": ""red"" }, { ""color"": ""red"" } ] },
                { ""id"": ""b"", ""capacity"": 4, ""position"": [0.5, 0.4], ""balls"": [] },
                { ""id"": ""c"", ""capacity"": 4, ""position"": [0.7, 0.4], ""balls"": [ { ""color"": ""red"" }, { ""color"": ""red"" }, { ""color"": ""blue"" }, { ""color"": ""blue"" } ] } ] }");
            yield return Move("a", "b");
            Assert.AreEqual(2, View("b").Bottle.Count, "Both reds moved as a group.");
            Assert.That(Count(SoundEffect.BallLand), Is.InRange(1, 2));
            AssertAtRest();
        }

        [UnityTest]
        public IEnumerator Completion_PlaysOnce_ThenTheCapClose_AndTheWinOnce()
        {
            yield return LoadJson("audio_win.json", @"{ ""schemaVersion"": 1, ""id"": ""audio_win"", ""bottles"": [
                { ""id"": ""a"", ""capacity"": 4, ""position"": [0.35, 0.4], ""balls"": [ { ""color"": ""red"" }, { ""color"": ""red"" }, { ""color"": ""red"" } ] },
                { ""id"": ""b"", ""capacity"": 4, ""position"": [0.65, 0.4], ""balls"": [ { ""color"": ""red"" } ] } ] }");
            Tap("b");
            yield return WaitWhileBusy();
            Tap("a");
            yield return null;
            Assert.AreEqual(0, Count(SoundEffect.BottleComplete), "Not before the ball lands.");

            var win = Object.FindFirstObjectByType<WinResultView>();
            yield return WaitFor(() => win.IsShown);
            Assert.AreEqual(1, Count(SoundEffect.BottleComplete));
            Assert.AreEqual(1, Count(SoundEffect.LidClose), "The cap closed once.");
            int completeFrame = played.First(p => p.effect == SoundEffect.BottleComplete).frame;
            int lidFrame = played.First(p => p.effect == SoundEffect.LidClose).frame;
            int landFrame = played.First(p => p.effect == SoundEffect.BallLand).frame;
            Assert.Less(landFrame, completeFrame, "Completion follows the landing...");
            Assert.Less(completeFrame, lidFrame, "...and the cap seats after the light.");
            Assert.AreEqual(1, Count(SoundEffect.LevelWin));

            yield return Frames(1f);
            Assert.AreEqual(1, Count(SoundEffect.LevelWin), "Not replayed while the result shows.");
            Assert.AreEqual(1, Count(SoundEffect.BottleComplete), "Not replayed for an already completed bottle.");
            Assert.AreEqual(0, Count(SoundEffect.LevelStuck));
        }

        [UnityTest]
        public IEnumerator Undo_OfACompletion_PlaysNoCompletionOrCapSound()
        {
            yield return Load("level_completion_test.json"); // mix = [b, r, r] -> reds (7 of 8): completes reds
            yield return Move("mix", "reds");
            yield return WaitFor(() => Count(SoundEffect.LidClose) == 1);
            Assert.AreEqual(1, Count(SoundEffect.BottleComplete));

            yield return UndoAndWait();
            yield return Frames(0.6f);
            Assert.AreEqual(1, Count(SoundEffect.BottleComplete));
            Assert.AreEqual(1, Count(SoundEffect.LidClose), "Lifting the cap off is silent.");
        }

        [UnityTest]
        public IEnumerator NoMoves_PlaysOnce_WhenTheScreenAppears()
        {
            yield return Load("level_no_moves_test.json");
            yield return Move("left", "middle");
            NoMovesView overlay = NoMovesOverlay;
            Assert.AreEqual(0, Count(SoundEffect.LevelStuck), "Not before the screen.");
            yield return WaitFor(() => overlay.IsShown);
            Assert.AreEqual(1, Count(SoundEffect.LevelStuck));
            yield return Frames(1f);
            Assert.AreEqual(1, Count(SoundEffect.LevelStuck), "Not replayed while it shows.");
            Assert.AreEqual(0, Count(SoundEffect.LevelWin));
        }

        [UnityTest]
        public IEnumerator PressureButton_PlaysWhenThePlatformStartsDown_AndTheLidOnlyWhenClosing()
        {
            yield return Load("level_pressure_button_test.json");
            PressureButtonsView.Pair pair = level.PressureButtons.Pairs.Single();
            bool ballStillLanding = false;
            float pressAtSound = -1f;
            void Capture(SoundEffect effect)
            {
                if (effect != SoundEffect.PressureDown) return;
                ballStillLanding = Board.GetBallView(pair.Model.Button.Top).IsMoving;
                pressAtSound = pair.Button.Press;
            }
            AudioManager.EffectPlayed += Capture;
            try
            {
                yield return Move("mix", "button_1");
                yield return WaitFor(() => pair.Controlled.Lid.IsOpen);
            }
            finally
            {
                AudioManager.EffectPlayed -= Capture;
            }

            Assert.AreEqual(1, Count(SoundEffect.PressureDown));
            Assert.IsTrue(ballStillLanding, "Doesn't wait for the ball's bounce.");
            Assert.Less(pressAtSound, 0.5f, "At the start of the press.");
            Assert.AreEqual(0, Count(SoundEffect.LidClose), "Opening the lid is silent.");

            yield return Move("button_1", "spare");
            yield return WaitFor(() => pair.Controlled.Lid.IsClosed && !pair.Button.IsReleasing);
            Assert.AreEqual(1, Count(SoundEffect.LidClose), "The lid closed once.");
            Assert.AreEqual(1, Count(SoundEffect.PressureDown), "Rising is silent.");
        }

        [UnityTest]
        public IEnumerator Cabinet_PlaysOnceAtTheUnlock()
        {
            yield return Load("level_locked_cabinet_test.json");
            Assert.IsTrue(level.Cabinets.TryGetView("cabinet_red", out LockedCabinetView cabinet));
            bool doorStillClosed = false;
            void Capture(SoundEffect effect)
            {
                if (effect == SoundEffect.CabinetUnlock) doorStillClosed = cabinet.gameObject.activeSelf && !cabinet.IsPlaying;
            }
            AudioManager.EffectPlayed += Capture;
            try
            {
                Tap("keys");
                yield return WaitWhileBusy();
                Tap("empty");
                yield return WaitFor(() => !Controller.IsBusy && !cabinet.IsPlaying);
            }
            finally
            {
                AudioManager.EffectPlayed -= Capture;
            }

            Assert.AreEqual(1, Count(SoundEffect.CabinetUnlock));
            Assert.IsTrue(doorStillClosed, "At the key's impact, before the opening plays.");
        }

        [UnityTest]
        public IEnumerator MysteryReveal_PlaysOncePerReveal()
        {
            yield return Load("level_mystery_test.json");
            BallView mystery = Board.GetBallView(View("left").Bottle.GetBall(1));
            bool hiddenAtSound = false;
            void Capture(SoundEffect effect)
            {
                if (effect == SoundEffect.MysteryReveal) hiddenAtSound = mystery.ShowsHidden;
            }
            AudioManager.EffectPlayed += Capture;
            try
            {
                yield return Move("left", "helper_a"); // reveals one ball
            }
            finally
            {
                AudioManager.EffectPlayed -= Capture;
            }
            Assert.AreEqual(1, Count(SoundEffect.MysteryReveal));
            Assert.IsTrue(hiddenAtSound, "As that ball's reveal starts (still showing the mystery sprite).");
            Assert.IsFalse(mystery.ShowsHidden);

            yield return UndoAndWait();
            Assert.AreEqual(1, Count(SoundEffect.MysteryReveal), "Undo hides it again silently.");
        }

        [UnityTest]
        public IEnumerator Magazine_PlaysWhenTheNextBallAdvances()
        {
            yield return Load("level_magazine_bottle_test.json");
            yield return Move("magazine", "red_jar");
            Assert.AreEqual(1, Count(SoundEffect.MagazineAdvance));
            yield return Move("magazine", "red_jar");
            Assert.AreEqual(2, Count(SoundEffect.MagazineAdvance));
        }

        [UnityTest]
        public IEnumerator Restart_PlaysNoGameplaySounds()
        {
            yield return Load("level_pressure_button_test.json");
            yield return Move("mix", "button_1");
            played.Clear();
            level.SessionController.Restart();
            yield return Frames(0.5f);
            Assert.AreEqual(0, played.Count, "Restoring the board snaps silently.");
        }
    }
}
