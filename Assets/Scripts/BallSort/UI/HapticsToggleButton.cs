using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// The Vibration on/off button (Main Menu settings panel, gameplay settings menu). A tap switches
    /// <see cref="Haptics"/> (which saves the choice); the background swaps between the purple (on) and grey (off) art,
    /// like the Music and Sound buttons (<see cref="AudioToggleButton"/>), and always shows the current state.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class HapticsToggleButton : MonoBehaviour
    {
        [SerializeField] private Sprite onSprite;
        [SerializeField] private Sprite offSprite;
        [Tooltip("Optional label; the state is appended (\"Vibration: On\").")]
        [SerializeField] private Text label;
        [SerializeField] private string caption = "Vibration";

        private Button button;
        private Image background;

        public bool IsOn => Haptics.Enabled;
        public Image Background => background;

        private void Awake()
        {
            button = GetComponent<Button>();
            background = button.targetGraphic as Image;
            UiKit.KeepArtColors(button); // the on/off art carries the state, no tint
            button.onClick.AddListener(Toggle);
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(Toggle);
        }

        private void OnEnable()
        {
            Haptics.SettingsChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => Haptics.SettingsChanged -= Refresh;

        // Turning vibration on confirms itself with the tap feedback (the tap listener runs after this one).
        public void Toggle() => Haptics.SetEnabled(!Haptics.Enabled);

        private void Refresh()
        {
            bool on = IsOn;
            if (label != null) label.text = $"{caption}: {(on ? "On" : "Off")}";
            Sprite sprite = on ? onSprite : offSprite;
            if (background != null && sprite != null) background.sprite = sprite;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetSprites(Sprite on, Sprite off)
        {
            onSprite = on;
            offSprite = off;
        }
#endif
    }
}
