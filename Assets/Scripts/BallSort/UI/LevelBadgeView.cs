using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// "Level X" at the top of the gameplay screen, in the frame of the level's difficulty (green Normal, navy Hard, red
    /// Super Hard, from the one difficulty table <see cref="Economy.Difficulty"/>). The number is the level actually
    /// being played (<see cref="LevelFlow.LevelNumber"/>, so a Developer Level Selector choice shows its own number);
    /// hidden when no progression level is playing (e.g. a level opened directly by a test or Play Level). Display only:
    /// never a raycast target, so bottles and buttons under it are unaffected.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelBadgeView : MonoBehaviour
    {
        [SerializeField] private LevelFlow flow;
        [SerializeField] private Image frame;
        [SerializeField] private Text label;
        [SerializeField] private string format = "Level {0}";
        [SerializeField] private Sprite normalFrame;
        [SerializeField] private Sprite hardFrame;
        [SerializeField] private Sprite superHardFrame;

        private int shown = -1;

        public int ShownLevel => shown;
        public string Text => label != null ? label.text : null;
        public Sprite FrameSprite => frame != null ? frame.sprite : null;
        public bool IsVisible => frame != null && frame.gameObject.activeSelf;

        public Sprite FrameFor(LevelDifficulty difficulty)
        {
            switch (difficulty)
            {
                case LevelDifficulty.Hard: return hardFrame;
                case LevelDifficulty.SuperHard: return superHardFrame;
                default: return normalFrame;
            }
        }

        private void Awake() => Show(0);

        // The level can change without a scene load (onboarding carousel, restarts): a cheap int compare per frame.
        private void LateUpdate()
        {
            int level = flow != null ? flow.LevelNumber : 0;
            if (level != shown) Show(level);
        }

        private void Show(int level)
        {
            shown = level;
            bool visible = level > 0;
            if (frame != null) frame.gameObject.SetActive(visible);
            if (!visible) return;
            if (label != null) label.text = string.Format(format, level);
            Sprite sprite = FrameFor(Economy.Difficulty.Resolve(level));
            if (frame != null && sprite != null) frame.sprite = sprite;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetUp(LevelFlow levelFlow, Image frameImage, Text text, Sprite normal, Sprite hard, Sprite superHard)
        {
            flow = levelFlow;
            frame = frameImage;
            label = text;
            normalFrame = normal;
            hardFrame = hard;
            superHardFrame = superHard;
        }
#endif
    }
}
