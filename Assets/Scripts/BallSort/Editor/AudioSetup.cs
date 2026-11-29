using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Sets up the audio (Tools ▸ Ball Sort ▸ Set Up Audio): creates <see cref="AudioSettings"/> in Resources (volumes
    /// already tuned are kept) with every clip assigned from <see cref="ClipFolder"/>, sets the clips' import settings
    /// (streamed music, decompressed effects) and adds Music / Sound on-off buttons under the main menu's Play button,
    /// copied from it so they share its style. <see cref="AudioManager"/> creates itself at launch; no scene needs it.
    /// Missing clip files are reported, never replaced.
    /// </summary>
    public static class AudioSetup
    {
        public const string SettingsPath = "Assets/Resources/AudioSettings.asset";
        public const string ClipFolder = "Assets/Audio/Sort-Park-Ses-Efektleri";
        public const string MusicFile = "Sort_Park_Playloop_2026-11-25T200026 copy.mp3";
        public const string MusicButtonName = "MusicButton";
        public const string SoundButtonName = "SoundButton";

        /// <summary>The effect clips by file name.</summary>
        public static readonly (SoundEffect effect, string file)[] EffectFiles =
        {
            (SoundEffect.PlayButton, "playbutton_tap.wav"),
            (SoundEffect.BallLand, "ball_land_02.wav"),
            (SoundEffect.BottleComplete, "tube_complete.wav"),
            (SoundEffect.LidClose, "cap_close.wav"),
            (SoundEffect.PressureDown, "pressure_down.wav"),
            (SoundEffect.CabinetUnlock, "locker_unlock.wav"),
            (SoundEffect.MysteryReveal, "mystery_reveal.wav"),
            (SoundEffect.MagazineAdvance, "ballcharger_advance.wav"),
            (SoundEffect.LevelWin, "level_win.wav"),
            (SoundEffect.LevelStuck, "level_stuck.wav"),
        };

        private static readonly Color MusicColor = new Color(0.27f, 0.53f, 0.95f);
        private static readonly Color SoundColor = new Color(0.55f, 0.42f, 0.9f);
        private static readonly Color OffColor = new Color(0.55f, 0.58f, 0.66f);

        [MenuItem("Tools/Ball Sort/Set Up Audio")]
        public static void SetUp()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            AudioSettings settings = GetOrCreateSettings();
            int missing = AssignClips(settings);
            AddMenuButtons();
            AssetDatabase.SaveAssets();

            if (missing > 0) Debug.LogError($"[Audio] {missing} audio file(s) missing in {ClipFolder}; see the errors above.");
            Debug.Log($"[Audio] Settings {SettingsPath} (clips assigned), import settings and main menu Music / Sound buttons are set up.");
        }

        private static AudioSettings GetOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<AudioSettings>(SettingsPath);
            if (settings != null) return settings;

            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            settings = ScriptableObject.CreateInstance<AudioSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        // Returns the number of missing files.
        private static int AssignClips(AudioSettings settings)
        {
            int missing = 0;
            settings.Music = LoadClip(MusicFile, streamed: true, ref missing);
            foreach ((SoundEffect effect, string file) in EffectFiles)
                settings.Get(effect).Clip = LoadClip(file, streamed: false, ref missing);
            EditorUtility.SetDirty(settings);
            return missing;
        }

        private static AudioClip LoadClip(string file, bool streamed, ref int missing)
        {
            string path = $"{ClipFolder}/{file}";
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer))
            {
                Debug.LogError($"[Audio] Missing audio file: {path}");
                missing++;
                return null;
            }

            // Music streams (one long clip); short effects are decompressed on load so they start without latency.
            AudioImporterSampleSettings sample = importer.defaultSampleSettings;
            AudioClipLoadType loadType = streamed ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            if (sample.loadType != loadType || sample.preloadAudioData != !streamed)
            {
                sample.loadType = loadType;
                sample.preloadAudioData = !streamed;
                importer.defaultSampleSettings = sample;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // Two half-width copies of the Play button side by side under it. Existing buttons are kept (re-wired only).
        private static void AddMenuButtons()
        {
            if (!File.Exists(GameSessionSetup.MainMenuScenePath))
            {
                Debug.LogError($"[Audio] No {GameSessionSetup.MainMenuScenePath}; run Tools ▸ Ball Sort ▸ Set Up Game Session first.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Single);
            Button play = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Button>(true))
                               .FirstOrDefault(b => b.name == "PlayButton");
            if (play == null)
            {
                Debug.LogError($"[Audio] {GameSessionSetup.MainMenuScenePath} has no PlayButton; Music / Sound buttons not added.");
                return;
            }

            var playRect = (RectTransform)play.transform;
            float y = playRect.anchoredPosition.y - playRect.sizeDelta.y * 0.5f - 140f;
            AddToggle(play, MusicButtonName, AudioToggleButton.Channel.Music, "Music", MusicColor, new Vector2(-220f, y));
            AddToggle(play, SoundButtonName, AudioToggleButton.Channel.Sound, "Sound", SoundColor, new Vector2(220f, y));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void AddToggle(Button play, string name, AudioToggleButton.Channel channel, string caption, Color color, Vector2 position)
        {
            Transform parent = play.transform.parent;
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : Object.Instantiate(play.gameObject, parent);
            go.name = name;

            if (existing == null)
            {
                var rect = (RectTransform)go.transform;
                rect.sizeDelta = new Vector2(400f, 130f);
                rect.anchoredPosition = position;
            }

            Text label = go.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.fontSize = 52;
                label.text = $"{caption}: On";
            }
            var image = go.GetComponent<Image>();
            if (image != null) image.color = color;

            AudioToggleButton toggle = go.GetComponent<AudioToggleButton>();
            if (toggle == null) toggle = go.AddComponent<AudioToggleButton>();
            var so = new SerializedObject(toggle);
            so.FindProperty("channel").enumValueIndex = (int)channel;
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("caption").stringValue = caption;
            so.FindProperty("onColor").colorValue = color;
            so.FindProperty("offColor").colorValue = OffColor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
