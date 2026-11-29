using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Iris ("eye blink") scene transition and loading screen. Lives in Resources (like AudioSettings) so the single
    /// persistent <see cref="SceneTransition"/> can find it from any scene. Created by Tools ▸ Ball Sort ▸ Set Up Onboarding.
    /// </summary>
    [CreateAssetMenu(fileName = "SceneTransitionSettings", menuName = "Ball Sort/Scene Transition Settings")]
    public sealed class SceneTransitionSettings : ScriptableObject
    {
        public const string ResourceName = "SceneTransitionSettings";

        [Header("Iris")]
        [Tooltip("Material using the BallSort/UI/IrisTransition shader (instanced at runtime).")]
        [SerializeField] private Material irisMaterial;
        [SerializeField] private Color irisColor = new Color(0.1f, 0.04f, 0.2f, 1f);
        [Tooltip("Centre of the opening, in screen fractions (0.5, 0.5 = middle).")]
        [SerializeField] private Vector2 center = new Vector2(0.5f, 0.5f);
        [Tooltip("Soft edge width, as a fraction of the screen height.")]
        [Range(0f, 0.3f)] [SerializeField] private float softness = 0.04f;
        [Min(0.05f)] [SerializeField] private float closeDuration = 0.45f;
        [SerializeField] private Ease closeEase = Ease.InCubic;
        [Min(0.05f)] [SerializeField] private float openDuration = 0.5f;
        [SerializeField] private Ease openEase = Ease.OutCubic;

        [Header("Launch screen (app start only)")]
        [Tooltip("The loading artwork (Assets/Loading arayuz .png), shown only while the app launches. Fills the screen keeping its aspect ratio.")]
        [SerializeField] private Sprite loadingSprite;
        [Tooltip("Behind the artwork, visible only if it can't cover the screen.")]
        [SerializeField] private Color loadingBackground = new Color(0.27f, 0.62f, 0.66f, 1f);
        [Min(0f)] [SerializeField] private float loadingFade = 0.15f;
        [Tooltip("Shortest time the launch artwork stays up (it stays longer while the first scene initialises).")]
        [Min(0f)] [SerializeField] private float launchMinimumDisplay = 0.8f;

        public Material IrisMaterial => irisMaterial;
        public Color IrisColor => irisColor;
        public Vector2 Center => center;
        public float Softness => softness;
        public float CloseDuration => closeDuration;
        public Ease CloseEase => closeEase;
        public float OpenDuration => openDuration;
        public Ease OpenEase => openEase;
        public Sprite LoadingSprite => loadingSprite;
        public Color LoadingBackground => loadingBackground;
        public float LoadingFade => loadingFade;
        public float LaunchMinimumDisplay => launchMinimumDisplay;

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetAssets(Material material, Sprite loading)
        {
            irisMaterial = material;
            loadingSprite = loading;
        }
#endif
    }
}
