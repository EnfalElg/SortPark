using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// Edit Profile popup of the Main Menu (over the Profile panel). Works on a draft: choosing an avatar or a frame
    /// updates the preview at once (the frame is drawn around the avatar), the pencil activates the username field.
    /// Save validates the name (<see cref="PlayerProfile.TryNormalizeName"/>: not empty or whitespace only, at most
    /// <see cref="PlayerProfile.MaxNameLength"/> characters, any letters incl. Turkish), saves all three values and
    /// closes; every profile view refreshes from <see cref="PlayerProfile.Changed"/>. X closes without saving: the draft
    /// is discarded and the saved profile stays as it was. The avatars and frames offered are the art catalog's
    /// (<see cref="ProfileArtCatalog"/>): adding an entry there adds a choice here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EditProfilePanel : PopupPanel
    {
        [Header("Art")]
        [SerializeField] private UiArt panelArt;
        [SerializeField] private float panelBorder = 170f;
        [SerializeField] private float panelDensity = 1.05f;
        [SerializeField] private UiArt headerArt;
        [SerializeField] private UiArt closeArt;
        [SerializeField] private UiArt namePillArt;
        [SerializeField] private UiArt pencilArt;
        [SerializeField] private UiArt dividerArt;
        [SerializeField] private UiArt saveButtonArt;
        [Tooltip("Tile around the selected avatar choice.")]
        [SerializeField] private Sprite selectedTile;
        [Tooltip("Tile around the other avatar choices.")]
        [SerializeField] private Sprite normalTile;
        [Tooltip("Soft backing behind the selected frame choice.")]
        [SerializeField] private Sprite frameHighlight;

        [Header("Text")]
        [SerializeField] private string title = "Edit Profile";
        [SerializeField] private string saveLabel = "Save";
        [SerializeField] private Color ink = new Color32(92, 26, 130, 255);
        [SerializeField] private Color headerInk = new Color32(120, 60, 8, 255);
        [SerializeField] private Color errorColor = new Color32(205, 30, 60, 255);

        private static readonly Vector2 Size = new Vector2(893f, 1330f);
        private const float AvatarCell = 225f, AvatarSpacing = 22f;
        private const float FrameCell = 150f, FrameSpacingX = 50f, FrameSpacingY = 34f;
        private const int FrameColumns = 3;

        private sealed class Choice
        {
            public string Id;
            public Button Button;
            public ProfileAvatarView Tile; // avatars
            public Image Highlight;        // frames
            public RectTransform Art;      // frames
        }

        private readonly List<Choice> avatarChoices = new List<Choice>();
        private readonly List<Choice> frameChoices = new List<Choice>();
        private ProfileAvatarView preview;
        private InputField nameField;
        private Text error;
        private Button pencilButton;
        private Button saveButton;
        private Button closeButton;
        private string draftAvatar;
        private string draftFrame;

        public string DraftAvatarId => draftAvatar;
        public string DraftFrameId => draftFrame;
        public string NameText => Built(nameField)?.text;
        public string ErrorText => error != null && error.gameObject.activeSelf ? error.text : null;
        public ProfileAvatarView Preview => Built(preview);
        public InputField NameField => Built(nameField);
        public Button PencilButton => Built(pencilButton);
        public Button SaveButton => Built(saveButton);
        public Button CloseButton => Built(closeButton);
        public IReadOnlyList<string> AvatarIds => Ids(avatarChoices);
        public IReadOnlyList<string> FrameIds => Ids(frameChoices);

        protected override Vector2 DesignSize => new Vector2(960f, 1540f);
        protected override Vector2 PanelSize => Size;
        protected override float PanelOffsetY => -40f;

        /// <summary>Opening starts a fresh draft from the saved profile.</summary>
        protected override void OnOpening()
        {
            PlayerProfile profile = Profile.Current;
            draftAvatar = profile.AvatarId;
            draftFrame = profile.FrameId;
            nameField.text = profile.Name;
            nameField.interactable = false;
            SetError(null);
            RefreshDraft();
        }

        public void SelectAvatar(string id)
        {
            if (!IsOpen) return;
            draftAvatar = id;
            RefreshDraft();
        }

        public void SelectFrame(string id)
        {
            if (!IsOpen) return;
            draftFrame = id;
            RefreshDraft();
        }

        /// <summary>Pencil: the username field becomes editable and takes the focus (the keyboard opens on mobile).</summary>
        public void BeginNameEdit()
        {
            if (!IsOpen) return;
            nameField.interactable = true;
            nameField.Select();
            nameField.ActivateInputField();
            nameField.MoveTextEnd(false);
        }

        /// <summary>Save: validates and saves everything, then closes. An invalid name keeps the panel open with a message.</summary>
        public bool Save()
        {
            if (!IsOpen) return false;
            if (nameField.isFocused) nameField.DeactivateInputField();
            if (!Profile.Current.TrySave(nameField.text, draftAvatar, draftFrame, out string message))
            {
                SetError(message);
                return false;
            }
            Hide();
            return true;
        }

        /// <summary>X: discards the draft; nothing is saved.</summary>
        public void Cancel()
        {
            if (!IsOpen) return;
            if (nameField.isFocused) nameField.DeactivateInputField();
            Hide();
        }

        private void RefreshDraft()
        {
            preview.Show(Profile.AvatarSprite(draftAvatar), Profile.FrameSprite(draftFrame));
            foreach (Choice choice in avatarChoices)
            {
                bool selected = choice.Id == draftAvatar;
                choice.Tile.Show(Profile.AvatarSprite(choice.Id), selected ? selectedTile : normalTile);
                choice.Tile.transform.localScale = Vector3.one * (selected ? 1f : 0.94f);
            }
            foreach (Choice choice in frameChoices)
            {
                bool selected = choice.Id == draftFrame;
                choice.Highlight.enabled = selected;
                choice.Art.localScale = Vector3.one * (selected ? 1f : 0.86f);
            }
        }

        private void SetError(string message)
        {
            if (error == null) return;
            error.text = message ?? string.Empty;
            error.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        private T Built<T>(T value)
        {
            EnsureBuilt();
            return value;
        }

        private static IReadOnlyList<string> Ids(List<Choice> choices)
        {
            var ids = new List<string>(choices.Count);
            foreach (Choice choice in choices) ids.Add(choice.Id);
            return ids;
        }

        // ------------------------------------------------------------ construction

        protected override void BuildContent(RectTransform panel)
        {
            RectTransform frame = UiKit.Stretch(UiKit.Rect("Frame", panel));
            SlicedArt("PanelArt", frame, panelArt, panelBorder, panelDensity, new Color(1f, 0.95f, 0.89f));

            RectTransform header = Slot("Header", panel, new Vector2(0f, 655f), new Vector2(580f, 170f));
            PillArt("Plaque", header, headerArt, new Color(1f, 0.82f, 0.2f));
            Label("Title", header, title, 74, headerInk, new Vector2(80f, 36f));

            // Preview: the draft avatar in the draft frame.
            RectTransform previewSlot = Slot("Preview", panel, new Vector2(-240f, 420f), new Vector2(285f, 285f));
            preview = ProfileAvatarView.Create(previewSlot, "PreviewAvatar");

            BuildNameField(panel);

            RectTransform divider = Slot("Divider", panel, new Vector2(0f, 236f), new Vector2(760f, 16f));
            dividerArt.Place(divider, "Line", new Color(0.85f, 0.78f, 0.9f));

            BuildAvatarChoices(panel);
            BuildFrameChoices(panel);

            RectTransform save = Slot("SaveButton", panel, new Vector2(0f, -548f), new Vector2(525f, 150f));
            Image saveImage = PillArt("Pill", save, saveButtonArt, new Color(0.3f, 0.8f, 0.2f));
            saveImage.raycastTarget = true;
            saveButton = UiKit.Button(saveImage, () => Save());
            saveButton.name = "SaveButton";
            Text saveText = Label("Label", save, saveLabel, 80, Color.white, new Vector2(60f, 30f));
            UiKit.Outline(saveText, new Color32(28, 92, 10, 255), 4f);

            RectTransform close = Slot("CloseButton", panel, new Vector2(388f, 598f), new Vector2(104f, 104f));
            closeButton = MakeButton(closeArt.Place(close, "X", new Color(0.55f, 0.25f, 0.8f)), Cancel, new Vector2(160f, 160f));
            closeButton.name = "CloseButton";
        }

        private void BuildNameField(RectTransform panel)
        {
            RectTransform pill = Slot("NameField", panel, new Vector2(118f, 430f), new Vector2(470f, 100f));
            PillArt("Pill", pill, namePillArt, new Color(0.88f, 0.82f, 0.97f));

            RectTransform textArea = UiKit.Stretch(UiKit.Rect("Text Area", pill), 40f, 10f, 70f, 10f);
            textArea.gameObject.AddComponent<RectMask2D>();
            Text text = UiKit.Text("Text", textArea, Font, string.Empty, 54, ink, TextAnchor.MiddleLeft, FontStyle.Normal);
            UiKit.Stretch(text.rectTransform);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.supportRichText = false;

            nameField = pill.gameObject.AddComponent<InputField>();
            nameField.textComponent = text;
            nameField.transition = Selectable.Transition.None;
            nameField.characterLimit = PlayerProfile.MaxNameLength;
            nameField.lineType = InputField.LineType.SingleLine;
            nameField.contentType = InputField.ContentType.Standard;
            nameField.caretColor = ink;
            nameField.customCaretColor = true;
            nameField.selectionColor = new Color(0.62f, 0.4f, 0.9f, 0.45f);
            nameField.onValidateInput = (input, index, added) => char.IsControl(added) ? '\0' : added;
            nameField.onValueChanged.AddListener(_ => SetError(null));
            nameField.interactable = false;

            RectTransform pencil = Slot("PencilButton", panel, new Vector2(340f, 400f), new Vector2(112f, 112f));
            pencilButton = MakeButton(pencilArt.Place(pencil, "Pencil", new Color(0.3f, 0.75f, 0.2f)), BeginNameEdit, new Vector2(150f, 150f));
            pencilButton.name = "PencilButton";

            RectTransform errorSlot = Slot("Error", panel, new Vector2(118f, 348f), new Vector2(560f, 54f));
            error = Label("Text", errorSlot, string.Empty, 36, errorColor, Vector2.zero);
            error.gameObject.SetActive(false);
        }

        // One row of avatar tiles; scrolls sideways when the catalog has more than fit.
        private void BuildAvatarChoices(RectTransform panel)
        {
            IReadOnlyList<ProfileArtCatalog.Item> avatars = Profile.Catalog != null ? Profile.Catalog.Avatars : new List<ProfileArtCatalog.Item>();
            RectTransform content = ScrollArea("Avatars", panel, new Vector2(0f, 76f), new Vector2(770f, AvatarCell + 20f), horizontal: true);
            int count = 0;
            foreach (ProfileArtCatalog.Item item in avatars) if (item != null && item.sprite != null) count++;
            float width = count * AvatarCell + Mathf.Max(0, count - 1) * AvatarSpacing;
            content.sizeDelta = new Vector2(Mathf.Max(width, 770f), AvatarCell + 20f);
            float x = (content.sizeDelta.x - width) * 0.5f + AvatarCell * 0.5f;

            foreach (ProfileArtCatalog.Item item in avatars)
            {
                if (item == null || item.sprite == null) continue;
                string id = item.id;
                RectTransform cell = UiKit.Place(UiKit.Rect("Avatar_" + id, content), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                                                 new Vector2(x, 0f), new Vector2(AvatarCell, AvatarCell));
                x += AvatarCell + AvatarSpacing;
                ProfileAvatarView tile = ProfileAvatarView.Create(cell, "Tile");
                Image hit = UiKit.Image("Hit", cell, null, new Color(0f, 0f, 0f, 0f), raycast: true);
                hit.preserveAspect = false;
                UiKit.Stretch(hit.rectTransform);
                Button button = UiKit.Button(hit, () => SelectAvatar(id));
                avatarChoices.Add(new Choice { Id = id, Button = button, Tile = tile });
            }
        }

        // A grid of frames (3 per row); scrolls vertically when the catalog has more than fit.
        private void BuildFrameChoices(RectTransform panel)
        {
            IReadOnlyList<ProfileArtCatalog.Item> frames = Profile.Catalog != null ? Profile.Catalog.Frames : new List<ProfileArtCatalog.Item>();
            const float areaHeight = 370f, areaWidth = 640f;
            RectTransform content = ScrollArea("Frames", panel, new Vector2(0f, -258f), new Vector2(areaWidth, areaHeight), horizontal: false);
            int count = 0;
            foreach (ProfileArtCatalog.Item item in frames) if (item != null && item.sprite != null) count++;
            int rows = Mathf.CeilToInt(count / (float)FrameColumns);
            float height = rows * FrameCell + Mathf.Max(0, rows - 1) * FrameSpacingY;
            content.sizeDelta = new Vector2(areaWidth, Mathf.Max(height, areaHeight));
            float top = (content.sizeDelta.y - height) * 0.5f; // centred when it fits
            float rowWidth = FrameColumns * FrameCell + (FrameColumns - 1) * FrameSpacingX;

            int index = 0;
            foreach (ProfileArtCatalog.Item item in frames)
            {
                if (item == null || item.sprite == null) continue;
                string id = item.id;
                int row = index / FrameColumns, column = index % FrameColumns;
                index++;
                var position = new Vector2((areaWidth - rowWidth) * 0.5f + column * (FrameCell + FrameSpacingX) + FrameCell * 0.5f,
                                           -(top + row * (FrameCell + FrameSpacingY) + FrameCell * 0.5f));
                RectTransform cell = UiKit.Place(UiKit.Rect("Frame_" + id, content), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                                                 position, new Vector2(FrameCell, FrameCell));
                Image highlight = UiKit.Image("Selected", cell, frameHighlight, new Color(1f, 0.93f, 0.55f, 0.9f));
                highlight.preserveAspect = false;
                UiKit.Stretch(highlight.rectTransform, -14f, -14f, -14f, -14f);
                RectTransform art = UiKit.Stretch(UiKit.Rect("Art", cell));
                Image ring = UiKit.Image("Ring", art, item.sprite);
                UiKit.Stretch(ring.rectTransform);
                Image hit = UiKit.Image("Hit", cell, null, new Color(0f, 0f, 0f, 0f), raycast: true);
                hit.preserveAspect = false;
                UiKit.Stretch(hit.rectTransform);
                Button button = UiKit.Button(hit, () => SelectFrame(id));
                frameChoices.Add(new Choice { Id = id, Button = button, Highlight = highlight, Art = art });
            }
        }

        private static RectTransform ScrollArea(string name, RectTransform parent, Vector2 position, Vector2 size, bool horizontal)
        {
            RectTransform viewport = Slot(name, parent, position, size);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image catcher = viewport.gameObject.AddComponent<Image>(); // drags anywhere in the area scroll it
            catcher.color = new Color(0f, 0f, 0f, 0f);
            RectTransform content = UiKit.Rect("Content", viewport);
            content.anchorMin = content.anchorMax = horizontal ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 1f);
            content.pivot = horizontal ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;
            return content;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only.</summary>
        public void SetArt(UiArt panel, UiArt header, UiArt close, UiArt namePill, UiArt pencil, UiArt divider, UiArt saveButtonPill,
                           Sprite selectedAvatarTile, Sprite normalAvatarTile, Sprite selectedFrameBacking, Font textFont)
        {
            panelArt = panel;
            headerArt = header;
            closeArt = close;
            namePillArt = namePill;
            pencilArt = pencil;
            dividerArt = divider;
            saveButtonArt = saveButtonPill;
            selectedTile = selectedAvatarTile;
            normalTile = normalAvatarTile;
            frameHighlight = selectedFrameBacking;
            font = textFont;
        }
#endif
    }
}
