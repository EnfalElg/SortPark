using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// An avatar inside its frame: the avatar is clipped to a rounded square inset in the frame
    /// (<see cref="ProfileArtCatalog.AvatarInset"/>), and the frame is drawn over it, so the frame surrounds the avatar
    /// rather than replacing it. Used by the Main Menu top bar, the Profile and Edit Profile panels and their choice grids.
    /// With <see cref="followSavedProfile"/> it shows the saved profile and refreshes whenever it is saved.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProfileAvatarView : MonoBehaviour
    {
        [Tooltip("Show the saved profile's avatar and frame, refreshed whenever the profile is saved.")]
        [SerializeField] private bool followSavedProfile;

        private Image mask;
        private Image avatar;
        private AspectRatioFitter avatarFit;
        private Image frame;

        public Sprite AvatarSprite => avatar != null ? avatar.sprite : null;
        public Sprite FrameSprite => frame != null ? frame.sprite : null;
        public Image FrameImage
        {
            get
            {
                Build();
                return frame;
            }
        }

        /// <summary>A new view filling <paramref name="parent"/> (code-built UI).</summary>
        public static ProfileAvatarView Create(RectTransform parent, string name = "Avatar")
        {
            RectTransform rect = UiKit.Stretch(UiKit.Rect(name, parent));
            var view = rect.gameObject.AddComponent<ProfileAvatarView>();
            view.Build();
            return view;
        }

        private void Awake() => Build();

        private void OnEnable()
        {
            if (!followSavedProfile) return;
            PlayerProfile.Changed += ShowSaved;
            ShowSaved();
        }

        private void OnDisable()
        {
            if (followSavedProfile) PlayerProfile.Changed -= ShowSaved;
        }

        public void ShowSaved()
        {
            PlayerProfile profile = Profile.Current;
            Show(Profile.AvatarSprite(profile.AvatarId), Profile.FrameSprite(profile.FrameId));
        }

        public void Show(Sprite avatarSprite, Sprite frameSprite)
        {
            Build();
            avatar.sprite = avatarSprite;
            avatar.enabled = avatarSprite != null;
            if (avatarSprite != null) avatarFit.aspectRatio = avatarSprite.rect.width / Mathf.Max(1f, avatarSprite.rect.height);
            frame.sprite = frameSprite;
            frame.enabled = frameSprite != null;
        }

        private void Build()
        {
            if (frame != null) return;
            var root = (RectTransform)transform;
            ProfileArtCatalog catalog = Profile.Catalog;
            float inset = catalog != null ? catalog.AvatarInset : 0.1f;
            Sprite maskSprite = catalog != null ? catalog.AvatarMask : null;

            // Rounded clip inside the frame's ring.
            mask = UiKit.Image("Clip", root, maskSprite, Color.white);
            mask.preserveAspect = false;
            RectTransform clip = mask.rectTransform;
            clip.anchorMin = new Vector2(inset, inset);
            clip.anchorMax = new Vector2(1f - inset, 1f - inset);
            clip.offsetMin = clip.offsetMax = Vector2.zero;
            if (maskSprite != null) mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            else mask.enabled = false;

            // The avatar covers the clip whatever its aspect (cropped, never stretched).
            avatar = UiKit.Image("Face", clip, null);
            avatar.preserveAspect = false;
            avatarFit = avatar.gameObject.AddComponent<AspectRatioFitter>();
            avatarFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            avatar.enabled = false;

            frame = UiKit.Image("Frame", root, null);
            frame.preserveAspect = true;
            UiKit.Stretch(frame.rectTransform);
            frame.enabled = false;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetFollowSavedProfile(bool value) => followSavedProfile = value;
#endif
    }
}
