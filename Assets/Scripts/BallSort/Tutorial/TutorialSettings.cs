using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Every tutorial in one data asset: the basic guided levels (which moves are required, which hints show, the
    /// messages), the blocker introductions (level, mechanic, texts) and the overlay's look and timing. All player-facing
    /// text lives here; scripts never hard-code it. Created and wired by Tools ▸ Ball Sort ▸ Set Up Onboarding.
    /// </summary>
    [CreateAssetMenu(fileName = "TutorialSettings", menuName = "Ball Sort/Tutorial Settings")]
    public sealed class TutorialSettings : ScriptableObject
    {
        // ------------------------------------------------------------ data types

        /// <summary>One required move: the player must pick up from the source and drop into the destination.</summary>
        [Serializable]
        public sealed class GuidedMove
        {
            [Tooltip("Bottle id (from the level JSON) the player must pick up from.")]
            public string sourceBottleId;
            [Tooltip("Bottle id (from the level JSON) the player must drop into. Must be a legal move at that point.")]
            public string destinationBottleId;
            [Tooltip("Shown while waiting for the pick-up.")]
            [TextArea] public string selectMessage = "Tap to pick from the top";
            [Tooltip("Shown once the balls are lifted. Empty = the level's hint message.")]
            [TextArea] public string dropMessage;

            public GuidedMove() { }

            public GuidedMove(string source, string destination, string select, string drop)
            {
                sourceBottleId = source;
                destinationBottleId = destination;
                selectMessage = select;
                dropMessage = drop;
            }
        }

        /// <summary>Basic tutorial content of one level.</summary>
        [Serializable]
        public sealed class LevelGuide
        {
            [Min(1)] public int level = 1;
            [Tooltip("Required moves, in order, played once (until finished). Empty = no forced moves.")]
            public List<GuidedMove> guidedMoves = new List<GuidedMove>();
            [Tooltip("After a pick-up, show a green check over every bottle that can legally receive the balls and a red X over the others.")]
            public bool showDestinationHints;
            [Tooltip("Rule explanation shown with the hints.")]
            [TextArea] public string hintMessage;

            public LevelGuide() { }

            public LevelGuide(int level, bool hints, string hintMessage, params GuidedMove[] moves)
            {
                this.level = level;
                showDestinationHints = hints;
                this.hintMessage = hintMessage;
                guidedMoves = new List<GuidedMove>(moves);
            }
        }

        /// <summary>One sprite of an introduction's centred illustration.</summary>
        [Serializable]
        public sealed class VisualLayer
        {
            public Sprite sprite;
            [Tooltip("Centre inside the illustration box (0..1, origin bottom-left).")]
            public Vector2 center = new Vector2(0.5f, 0.5f);
            [Tooltip("Height as a fraction of the box (width follows the sprite's aspect).")]
            [Range(0.02f, 1.5f)] public float height = 0.8f;
            public Color tint = Color.white;
            [Tooltip("Part of the sprite that is actually drawn (0..1, origin bottom-left), transparent padding excluded. " +
                     "Center and Height refer to this part, so padded artwork (e.g. a curtain on a large canvas) is framed by " +
                     "what is visible. (0, 0, 1, 1) = the whole sprite.")]
            public Rect visibleRect = new Rect(0f, 0f, 1f, 1f);

            public VisualLayer() { }

            public VisualLayer(Sprite sprite, Vector2 center, float height)
            {
                this.sprite = sprite;
                this.center = center;
                this.height = height;
            }

            /// <summary>The visible rect, or the whole sprite when it is unset or degenerate.</summary>
            public Rect VisibleRect => visibleRect.width > 0.001f && visibleRect.height > 0.001f ? visibleRect : new Rect(0f, 0f, 1f, 1f);
        }

        /// <summary>A one-time introduction of a mechanic on the level where it first appears.</summary>
        [Serializable]
        public sealed class BlockerIntro
        {
            [Tooltip("Stable save id. Changing it shows the introduction again to players who saw it.")]
            public string id;
            [Min(1)] public int level = 1;
            public Mechanic mechanic;
            public string title;
            public string subtitle = "New item unlocked!";
            [Tooltip("Rich text is allowed, e.g. <color=#D81B60>LOCKER</color>.")]
            [TextArea] public string description;
            [Tooltip("Large centred illustration (existing art), drawn back to front. Empty = spotlight the real blocker instead.")]
            public List<VisualLayer> visual = new List<VisualLayer>();
            [Tooltip("Opacity of a soft dark disc behind the illustration, so the dimmed board never shows through transparent " +
                     "art (glass) or around it. 0 = none.")]
            [Range(0f, 1f)] public float backdrop;

            public BlockerIntro() { }

            public BlockerIntro(string id, int level, Mechanic mechanic, string title, string description)
            {
                this.id = id;
                this.level = level;
                this.mechanic = mechanic;
                this.title = title;
                this.description = description;
            }
        }

        // ------------------------------------------------------------ content

        [Header("Basic tutorial (Levels 1-4)")]
        [SerializeField] private List<LevelGuide> levelGuides = new List<LevelGuide>
        {
            new LevelGuide(1, false, "",
                new GuidedMove("bottle_01", "bottle_02", "Tap to pick from the top", "Tap the other tube to drop them")),
            new LevelGuide(2, true, "Only stack balls of the same color",
                new GuidedMove("bottle_01", "bottle_03", "Tap to pick from the top", "")),
            new LevelGuide(3, true, "Only stack balls of the same color"),
            new LevelGuide(4, true, "An empty tube accepts any color")
        };

        [Header("Blocker introductions")]
        [SerializeField] private List<BlockerIntro> blockerIntros = new List<BlockerIntro>
        {
            new BlockerIntro("mystery_ball", 11, Mechanic.MysteryBall, "Mystery Ball!", "Clear the balls above it to reveal its color!"),
            new BlockerIntro("curtain", 21, Mechanic.Curtain, "Curtain!", "Complete a tube in the curtain's color to open it!"),
            new BlockerIntro("locked_cabinet", 31, Mechanic.LockedCabinet, "Tube Locker!", "Free the key to open the <color=#D81B60>LOCKER</color>!"),
            new BlockerIntro("color_reader", 51, Mechanic.ColorReader, "Color Reader!", "Only balls of the shown color can go in!"),
            new BlockerIntro("magazine_bottle", 71, Mechanic.MagazineBottle, "Magazine Bottle!", "Take the top ball to release the next stored one!"),
            new BlockerIntro("pressure_button", 91, Mechanic.PressureButton, "Pressure Button!", "Keep a ball on the button to hold the lid open!")
        };

        [Tooltip("Shown under an introduction's panel.")]
        [SerializeField] private string continueText = "Tap to continue";

        // ------------------------------------------------------------ look

        [Header("Art (existing project assets; empty = built-in fallback)")]
        [Tooltip("Hand / pointer art. Not in the project yet: without it a pulsing tap marker is drawn.")]
        [SerializeField] private Sprite pointerSprite;
        [Tooltip("Green check art. Not in the project yet: without it a green disc with a drawn check is used.")]
        [SerializeField] private Sprite validSprite;
        [SerializeField] private Sprite invalidSprite;
        [Tooltip("Filled circle (built-in Knob).")]
        [SerializeField] private Sprite circleSprite;
        [Tooltip("Rounded bar (built-in UISprite).")]
        [SerializeField] private Sprite roundedSprite;
        [Tooltip("Description panel of introductions (sliced at runtime with Panel Border).")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite sparkleSprite;
        [Tooltip("Soft glow behind an introduction's illustration.")]
        [SerializeField] private Sprite glowSprite;
        [SerializeField] private Color glowColor = new Color(0.62f, 0.3f, 1f, 0.75f);
        [Tooltip("Colour of the soft disc behind an illustration (its opacity is set per introduction: Backdrop).")]
        [SerializeField] private Color backdropColor = new Color(0.06f, 0.02f, 0.14f, 1f);
        [Tooltip("Backdrop diameter relative to the illustration box.")]
        [Range(0.5f, 3f)] [SerializeField] private float backdropSize = 1.5f;
        [Tooltip("Text font. Empty = the game font (Lilita One).")]
        [SerializeField] private Font font;

        [Header("Dimmer")]
        [Range(0f, 1f)] [SerializeField] private float guidanceDim = 0.72f;
        [Range(0f, 1f)] [SerializeField] private float introDim = 0.84f;
        [Tooltip("How much of the dim stays over bottles that can't receive the balls (0 = clear).")]
        [Range(0f, 1f)] [SerializeField] private float invalidBottleResidual = 0.45f;
        [Tooltip("Soft edge of a spotlight, as a fraction of the screen height.")]
        [Range(0f, 0.05f)] [SerializeField] private float feather = 0.012f;
        [Tooltip("Spotlight corner radius, as a fraction of the hole's smaller side.")]
        [Range(0f, 0.5f)] [SerializeField] private float cornerRadius = 0.22f;
        [Tooltip("Space around a highlighted bottle, in world units at board scale 1.")]
        [Min(0f)] [SerializeField] private float holePadding = 0.14f;
        [Tooltip("Glow around introduction spotlights.")]
        [SerializeField] private Color introGlow = new Color(0.62f, 0.33f, 1f, 0.6f);
        [Range(0f, 0.1f)] [SerializeField] private float introGlowWidth = 0.035f;
        [Tooltip("Dimmer texture resolution divisor (higher = cheaper, softer).")]
        [Range(1, 8)] [SerializeField] private int dimmerDownscale = 4;

        [Header("Text")]
        [SerializeField] private Color messageColor = Color.white;
        [SerializeField] private Color titleColor = Color.white;
        [SerializeField] private Color titleOutline = new Color(0.45f, 0.2f, 0.9f);
        [SerializeField] private Color descriptionColor = new Color(0.24f, 0.11f, 0.47f);
        [Min(10)] [SerializeField] private int messageSize = 64;
        [Min(10)] [SerializeField] private int titleSize = 116;
        [Min(10)] [SerializeField] private int subtitleSize = 58;
        [Min(10)] [SerializeField] private int descriptionSize = 56;
        [Min(10)] [SerializeField] private int continueSize = 40;
        [Tooltip("Slice border of the panel sprite, in its pixels.")]
        [Min(0f)] [SerializeField] private float panelBorder = 120f;

        [Header("Hints")]
        [Tooltip("Check / X size, in ball diameters.")]
        [Min(0.1f)] [SerializeField] private float indicatorSize = 0.85f;
        [SerializeField] private Color validColor = new Color(0.3f, 0.82f, 0.25f);

        [Header("Timing (seconds, unscaled)")]
        [Min(0f)] [SerializeField] private float fadeDuration = 0.22f;
        [Min(0f)] [SerializeField] private float popDuration = 0.38f;
        [Tooltip("An introduction can't be dismissed sooner (prevents dismissing it with the tap that finished the last level).")]
        [Min(0f)] [SerializeField] private float minIntroDisplay = 0.6f;

        // ------------------------------------------------------------ accessors

        public IReadOnlyList<LevelGuide> LevelGuides => levelGuides;
        public IReadOnlyList<BlockerIntro> BlockerIntros => blockerIntros;
        public string ContinueText => continueText;

        public Sprite PointerSprite => pointerSprite;
        public Sprite ValidSprite => validSprite;
        public Sprite InvalidSprite => invalidSprite;
        public Sprite CircleSprite => circleSprite;
        public Sprite RoundedSprite => roundedSprite;
        public Sprite PanelSprite => panelSprite;
        public Sprite SparkleSprite => sparkleSprite;
        public Sprite GlowSprite => glowSprite;
        public Color GlowColor => glowColor;
        public Color BackdropColor => backdropColor;
        public float BackdropSize => backdropSize;
        public Font Font => font;

        public float GuidanceDim => guidanceDim;
        public float IntroDim => introDim;
        public float InvalidBottleResidual => invalidBottleResidual;
        public float Feather => feather;
        public float CornerRadius => cornerRadius;
        public float HolePadding => holePadding;
        public Color IntroGlow => introGlow;
        public float IntroGlowWidth => introGlowWidth;
        public int DimmerDownscale => Mathf.Max(1, dimmerDownscale);

        public Color MessageColor => messageColor;
        public Color TitleColor => titleColor;
        public Color TitleOutline => titleOutline;
        public Color DescriptionColor => descriptionColor;
        public int MessageSize => messageSize;
        public int TitleSize => titleSize;
        public int SubtitleSize => subtitleSize;
        public int DescriptionSize => descriptionSize;
        public int ContinueSize => continueSize;
        public float PanelBorder => panelBorder;

        public float IndicatorSize => indicatorSize;
        public Color ValidColor => validColor;

        public float FadeDuration => fadeDuration;
        public float PopDuration => popDuration;
        public float MinIntroDisplay => minIntroDisplay;

        public bool TryGetLevelGuide(int level, out LevelGuide guide)
        {
            foreach (LevelGuide g in levelGuides)
            {
                if (g != null && g.level == level)
                {
                    guide = g;
                    return true;
                }
            }
            guide = null;
            return false;
        }

        /// <summary>Introductions configured for <paramref name="level"/>, in list order.</summary>
        public List<BlockerIntro> IntrosForLevel(int level)
        {
            var result = new List<BlockerIntro>();
            foreach (BlockerIntro intro in blockerIntros)
                if (intro != null && intro.level == level && !string.IsNullOrWhiteSpace(intro.id)) result.Add(intro);
            return result;
        }

        public bool TryGetIntro(string id, out BlockerIntro intro)
        {
            foreach (BlockerIntro i in blockerIntros)
            {
                if (i != null && i.id == id)
                {
                    intro = i;
                    return true;
                }
            }
            intro = null;
            return false;
        }

        public List<string> IntroIds()
        {
            var ids = new List<string>();
            foreach (BlockerIntro intro in blockerIntros)
                if (intro != null && !string.IsNullOrWhiteSpace(intro.id)) ids.Add(intro.id);
            return ids;
        }

        public List<int> BasicTutorialLevels()
        {
            var levels = new List<int>();
            foreach (LevelGuide guide in levelGuides)
                if (guide != null) levels.Add(guide.level);
            return levels;
        }

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only: assigns the reused project art.</summary>
        public void SetArt(Sprite invalid, Sprite circle, Sprite rounded, Sprite panel, Sprite sparkle)
        {
            invalidSprite = invalid;
            circleSprite = circle;
            roundedSprite = rounded;
            panelSprite = panel;
            sparkleSprite = sparkle;
        }
#endif

#if UNITY_EDITOR
        /// <summary>Editor (setup tool) only: the glow sprite and each introduction's illustration (by id).</summary>
        public void SetIntroVisuals(Sprite glow, Dictionary<string, List<VisualLayer>> visuals)
        {
            glowSprite = glow;
            foreach (BlockerIntro intro in blockerIntros)
                if (intro != null && visuals.TryGetValue(intro.id, out List<VisualLayer> layers)) intro.visual = layers;
        }

        /// <summary>Editor (setup tool) only: one introduction's illustration and backdrop; false if the id is unknown.</summary>
        public bool SetIntroVisual(string id, List<VisualLayer> layers, float backdropOpacity)
        {
            bool found = false;
            foreach (BlockerIntro intro in blockerIntros)
            {
                if (intro == null || intro.id != id) continue;
                intro.visual = layers;
                intro.backdrop = Mathf.Clamp01(backdropOpacity);
                found = true;
            }
            return found;
        }
#endif

        /// <summary>Tests: replaces the content lists.</summary>
        internal void SetContent(List<LevelGuide> guides, List<BlockerIntro> intros)
        {
            if (guides != null) levelGuides = guides;
            if (intros != null) blockerIntros = intros;
        }
    }
}
