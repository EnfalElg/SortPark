using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// A Music or Sound on/off button. A tap switches only its own channel in <see cref="AudioManager"/> (which saves the
    /// choice); the label and color always show the current state, also when the button is first shown.
    /// Optionally the state is shown by swapping the background between an on and an off sprite (the Settings panel's
    /// purple / grey buttons) instead of tinting it.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class AudioToggleButton : MonoBehaviour
    {
        public enum Channel
        {
            Music,
            Sound
        }

        [SerializeField] private Channel channel;
        [SerializeField] private Text label;
        [Tooltip("Label prefix; the state is appended (\"Music: On\").")]
        [SerializeField] private string caption = "Music";
        [SerializeField] private Color onColor = new Color(0.27f, 0.53f, 0.95f);
        [SerializeField] private Color offColor = new Color(0.55f, 0.58f, 0.66f);
        [Tooltip("Tint the background with the on / off colors (off when the state is shown by sprites).")]
        [SerializeField] private bool tintBackground = true;
        [Header("Sprite swap (optional)")]
        [SerializeField] private Sprite onSprite;
        [SerializeField] private Sprite offSprite;

        private Button button;
        private Image background;

        public Channel Target => channel;

        /// <summary>The state shown (on when there is no audio manager).</summary>
        public bool IsOn
        {
            get
            {
                AudioManager audio = AudioManager.Instance;
                if (audio == null) return true;
                return channel == Channel.Music ? audio.MusicEnabled : audio.SfxEnabled;
            }
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            background = button.targetGraphic as Image;
            button.onClick.AddListener(Toggle);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(Toggle);
        }

        private void OnEnable()
        {
            AudioManager.SettingsChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => AudioManager.SettingsChanged -= Refresh;

        public void Toggle()
        {
            AudioManager audio = AudioManager.Instance;
            if (audio == null) return;
            if (channel == Channel.Music) audio.SetMusicEnabled(!audio.MusicEnabled);
            else audio.SetSfxEnabled(!audio.SfxEnabled);
        }

        private void Refresh()
        {
            bool on = IsOn;
            if (label != null) label.text = $"{caption}: {(on ? "On" : "Off")}";
            if (background == null) return;
            if (tintBackground) background.color = on ? onColor : offColor;
            Sprite sprite = on ? onSprite : offSprite;
            if (sprite != null) background.sprite = sprite;
        }
    }
}
