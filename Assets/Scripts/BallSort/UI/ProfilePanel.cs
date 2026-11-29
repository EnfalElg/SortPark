using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Small Profile popup of the Main Menu (opened by the top bar's avatar): the username on the golden plaque, the
    /// selected avatar in its frame, the player's level and the username again in the purple pill. The level is read
    /// from progression each time it opens (never stored on the profile). The green pencil, the avatar and the frame
    /// open <see cref="EditProfilePanel"/>; X closes it, back to the current menu page. Refreshes whenever the profile
    /// is saved.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProfilePanel : PopupPanel
    {
        [Header("Art")]
        [SerializeField] private UiArt panelArt;
        [SerializeField] private float panelBorder = 170f;
        [SerializeField] private float panelDensity = 1.05f;
        [SerializeField] private UiArt headerArt;
        [SerializeField] private UiArt closeArt;
        [SerializeField] private UiArt cardArt;
        [SerializeField] private UiArt pencilArt;
        [SerializeField] private UiArt dividerArt;
        [SerializeField] private UiArt namePillArt;

        [Header("Behaviour")]
        [SerializeField] private EditProfilePanel editPanel;

        [Header("Text")]
        [SerializeField] private string levelCaption = "Level";
        [SerializeField] private Color ink = new Color32(92, 26, 130, 255);
        [SerializeField] private Color headerInk = new Color32(120, 60, 8, 255);

        private static readonly Vector2 Size = new Vector2(905f, 607f);

        private Text headerName;
        private Text levelNumber;
        private Text pillName;
        private ProfileAvatarView avatar;
        private Button editButton;
        private Button avatarButton;
        private Button closeButton;

        public string HeaderText => Built(headerName)?.text;
        public string NameText => Built(pillName)?.text;
        public string LevelText => Built(levelNumber)?.text;
        public ProfileAvatarView Avatar => Built(avatar);
        public Button EditButton => Built(editButton);
        public Button AvatarButton => Built(avatarButton);
        public Button CloseButton => Built(closeButton);
        public EditProfilePanel EditPanel => editPanel;

        protected override Vector2 DesignSize => new Vector2(990f, 780f);
        protected override Vector2 PanelSize => Size;

        private bool returnAfterEdit;

        private void OnEnable()
        {
            PlayerProfile.Changed += Refresh;
            if (editPanel != null) editPanel.Closed += HandleEditClosed;
        }

        private void OnDisable()
        {
            PlayerProfile.Changed -= Refresh;
            if (editPanel != null) editPanel.Closed -= HandleEditClosed;
        }

        protected override void OnOpening() => Refresh();

        /// <summary>Shows the saved profile and the progression level.</summary>
        public void Refresh()
        {
            EnsureBuilt();
            PlayerProfile profile = Profile.Current;
            headerName.text = profile.Name;
            pillName.text = profile.Name;
            levelNumber.text = Profile.Level.ToString(System.Globalization.CultureInfo.InvariantCulture);
            avatar.Show(Profile.AvatarSprite(profile.AvatarId), Profile.FrameSprite(profile.FrameId));
        }

        /// <summary>Pencil, avatar or frame: Edit Profile replaces this panel, which comes back (refreshed) when it closes.</summary>
        public void OpenEditor()
        {
            if (!IsOpen || editPanel == null || editPanel.IsOpen) return;
            returnAfterEdit = true;
            HideImmediate();
            editPanel.Show();
        }

        // Saved or cancelled: back to the Profile panel (showing the saved profile).
        private void HandleEditClosed()
        {
            if (!returnAfterEdit) return;
            returnAfterEdit = false;
            Show();
        }

        private T Built<T>(T value)
        {
            EnsureBuilt();
            return value;
        }

        protected override void BuildContent(RectTransform panel)
        {
            RectTransform frame = UiKit.Stretch(UiKit.Rect("Frame", panel));
            SlicedArt("PanelArt", frame, panelArt, panelBorder, panelDensity, new Color(1f, 0.95f, 0.89f));

            // Golden plaque with the username.
            RectTransform header = Slot("Header", panel, new Vector2(0f, 300f), new Vector2(540f, 150f));
            PillArt("Plaque", header, headerArt, new Color(1f, 0.82f, 0.2f));
            headerName = Label("Name", header, string.Empty, 68, headerInk, new Vector2(80f, 34f));

            // Lilac card: avatar | level, the purple name pill under it.
            RectTransform card = Slot("Card", panel, new Vector2(-10f, -20f), new Vector2(740f, 290f));
            PillArt("Background", card, cardArt, new Color(0.88f, 0.82f, 0.97f));

            RectTransform avatarSlot = Slot("Avatar", panel, new Vector2(-185f, 40f), new Vector2(270f, 270f));
            avatar = ProfileAvatarView.Create(avatarSlot, "AvatarView");
            Image avatarHit = UiKit.Image("Hit", avatarSlot, null, new Color(0f, 0f, 0f, 0f), raycast: true);
            avatarHit.preserveAspect = false;
            UiKit.Stretch(avatarHit.rectTransform);
            avatarButton = UiKit.Button(avatarHit, OpenEditor); // the avatar and its frame open Edit Profile
            avatarButton.name = "AvatarButton";

            RectTransform pencil = Slot("EditButton", panel, new Vector2(-305f, -62f), new Vector2(100f, 100f));
            editButton = MakeButton(pencilArt.Place(pencil, "Pencil", new Color(0.3f, 0.75f, 0.2f)), OpenEditor, new Vector2(140f, 140f));
            editButton.name = "EditButton";

            RectTransform divider = Slot("Divider", panel, new Vector2(20f, 10f), new Vector2(150f, 12f));
            divider.localEulerAngles = new Vector3(0f, 0f, 90f);
            dividerArt.Place(divider, "Line", new Color(0.6f, 0.35f, 0.85f));

            RectTransform caption = Slot("LevelCaption", panel, new Vector2(165f, 62f), new Vector2(250f, 84f));
            Label("Text", caption, levelCaption, 66, ink, Vector2.zero);
            RectTransform number = Slot("LevelNumber", panel, new Vector2(165f, -22f), new Vector2(250f, 90f));
            levelNumber = Label("Text", number, "1", 78, ink, Vector2.zero);

            RectTransform namePill = Slot("NamePill", panel, new Vector2(-10f, -170f), new Vector2(450f, 116f));
            PillArt("Pill", namePill, namePillArt, new Color(0.5f, 0.2f, 0.8f));
            pillName = UiKit.Outline(Label("Name", namePill, string.Empty, 56, Color.white, new Vector2(70f, 26f)),
                                     new Color32(60, 10, 90, 255), 3f);

            RectTransform close = Slot("CloseButton", panel, new Vector2(408f, 258f), new Vector2(100f, 100f));
            closeButton = MakeButton(closeArt.Place(close, "X", new Color(0.55f, 0.25f, 0.8f)), Hide, new Vector2(150f, 150f));
            closeButton.name = "CloseButton";
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(UiArt panel, UiArt header, UiArt close, UiArt card, UiArt pencil, UiArt divider, UiArt namePill,
                           EditProfilePanel editor, Font textFont)
        {
            panelArt = panel;
            headerArt = header;
            closeArt = close;
            cardArt = card;
            pencilArt = pencil;
            dividerArt = divider;
            namePillArt = namePill;
            editPanel = editor;
            font = textFont;
        }
#endif
    }
}
