using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Look and feel of the Magazine Bottle (Şarjörlü Tüp): how its artwork is assembled (read by Tools ▸ Ball Sort ▸
    /// Rebuild Magazine Bottle, which bakes it into the prefab), the next ball's emergence, the counter and the exhausted
    /// state (read at runtime by <see cref="MagazineBottleView"/>).
    ///
    /// Artwork values are source pixels on the shared 2480 x 4355 canvas of Assets/Sprites/SarjorluTup, origin top-left
    /// (as an image editor shows them). Motion distances are in ball diameters, so they follow the board scale.
    /// Squash values are the vertical scale factor (below 1 squashes, above 1 stretches; width keeps the area).
    /// </summary>
    [CreateAssetMenu(fileName = "MagazineBottleSettings", menuName = "Ball Sort/Magazine Bottle Settings")]
    public sealed class MagazineBottleSettings : ScriptableObject
    {
        [Header("Artwork layout (source pixels, origin top-left; rebuild the prefab after editing)")]
        [Tooltip("Center of the glass tube (IMG_5778) on the canvas.")]
        [SerializeField] private float tubeCenterX = 1187f;
        [Tooltip("Visible width of the tube's outline. It is shown as wide as a standard bottle, so balls keep their size.")]
        [Min(1f)] [SerializeField] private float tubeVisibleWidth = 800f;
        [Tooltip("Where the bottom of the visible ball rests: on the floor of the gold cup (IMG_5777).")]
        [SerializeField] private float ballRestBottom = 2372f;
        [Tooltip("Free space between the top of the resting ball and the tube's mouth, in ball diameters " +
                 "(a standard bottle's top padding is about 0.33).")]
        [Range(0.1f, 1.5f)] [SerializeField] private float tubeTopClearance = 0.33f;
        [Tooltip("Last row of the long tube kept above the cut (rim and upper glass). The rows below it, down to where the " +
                 "short tube needs them, are removed; the tube's bottom stays where it is drawn, seated in the cup.")]
        [SerializeField] private int tubeTopCut = 750;
        [Tooltip("Rows over which the two kept parts of the tube cross-fade, hiding the cut.")]
        [Range(0, 200)] [SerializeField] private int tubeSeamBlend = 90;
        [Tooltip("The opening in the cup floor the next ball rises out of (ellipse center and radii). The tube mask " +
                 "clips the ball below its front edge.")]
        [SerializeField] private Vector2 holeCenter = new Vector2(1187f, 2385f);
        [SerializeField] private Vector2 holeRadii = new Vector2(300f, 70f);
        [Tooltip("The counter window on the reservoir's upper front (IMG_5779): x, y of the top-left corner, width, height.")]
        [SerializeField] private Rect counterWindow = new Rect(750f, 3268f, 464f, 273f);

        [Header("Sorting (balls are 0, standard bottle glass is 1)")]
        [Tooltip("Gold cup back wall and floor (IMG_5777): behind the ball.")]
        [SerializeField] private int supportOrder = -1;
        [Tooltip("Short glass tube: in front of the ball, like every bottle's glass.")]
        [SerializeField] private int tubeOrder = 1;
        [Tooltip("Reservoir, collar and the cup's front rim (IMG_5779): in front of the ball and the tube's foot.")]
        [SerializeField] private int bodyOrder = 3;
        [SerializeField] private int counterOrder = 4;

        [Header("Next ball emergence")]
        [Tooltip("Seconds after the visible ball starts its transfer (it is already lifted clear of the tube).")]
        [Min(0f)] [SerializeField] private float emergenceDelay = 0.1f;
        [Tooltip("How deep below its resting place a reserve ball waits, in ball diameters (fully hidden by the mask).")]
        [Range(1.1f, 3f)] [SerializeField] private float startDepth = 1.35f;
        [Tooltip("From the hidden start up to the top of the overshoot.")]
        [Min(0.01f)] [SerializeField] private float riseDuration = 0.26f;
        [SerializeField] private Ease riseEase = Ease.OutCubic;
        [Tooltip("How far above its resting place the ball shoots, in ball diameters.")]
        [Range(0f, 0.5f)] [SerializeField] private float overshootHeight = 0.16f;
        [Tooltip("Vertical stretch while rising fast.")]
        [Range(1f, 1.4f)] [SerializeField] private float stretchAmount = 1.15f;
        [Tooltip("Fall from the overshoot back onto the cup floor.")]
        [Min(0.01f)] [SerializeField] private float dropDuration = 0.11f;
        [Tooltip("Compression on landing.")]
        [Range(0.6f, 1f)] [SerializeField] private float squashAmount = 0.83f;
        [Min(0.01f)] [SerializeField] private float landDuration = 0.06f;
        [Tooltip("The small soft hop after landing (up and down).")]
        [Min(0.01f)] [SerializeField] private float bounceDuration = 0.18f;
        [Tooltip("Height of that hop, in ball diameters.")]
        [Range(0f, 0.2f)] [SerializeField] private float bounceHeight = 0.045f;
        [Tooltip("Final soft squash and recovery to exactly round.")]
        [Min(0.01f)] [SerializeField] private float settleDuration = 0.16f;
        [SerializeField] private Ease settleEase = Ease.OutBack;

        [Header("Counter")]
        [Tooltip("Digit height as a fraction of the counter window's height.")]
        [Range(0.2f, 1f)] [SerializeField] private float counterTextHeight = 0.6f;
        [SerializeField] private Color counterColor = Color.white;
        [Tooltip("Pop when the number changes (peak scale).")]
        [Range(1f, 1.6f)] [SerializeField] private float counterPunchScale = 1.28f;
        [Min(0.01f)] [SerializeField] private float counterPunchDuration = 0.26f;

        [Header("Exhausted (last ball moved out)")]
        [Min(0.01f)] [SerializeField] private float exhaustDuration = 0.42f;
        [Tooltip("Tint of the whole mechanism once nothing is left: dimmed, clearly inactive.")]
        [SerializeField] private Color exhaustedTint = new Color(0.62f, 0.6f, 0.68f, 1f);
        [Tooltip("Opacity of the counter's 0 once exhausted.")]
        [Range(0f, 1f)] [SerializeField] private float exhaustedCounterAlpha = 0.45f;
        [Tooltip("The mechanism settles: it dips to this height (scale) and springs back.")]
        [Range(0.85f, 1f)] [SerializeField] private float exhaustSettleScale = 0.965f;
        [Tooltip("Undo brings a ball back into an exhausted magazine: back to full colour.")]
        [Min(0.01f)] [SerializeField] private float reopenDuration = 0.25f;

        [Header("Undo")]
        [Tooltip("A ball that was visible sinks back into the magazine when Undo returns the previous ball.")]
        [Min(0.01f)] [SerializeField] private float retractDuration = 0.2f;
        [SerializeField] private Ease retractEase = Ease.InQuad;

        public float TubeCenterX => tubeCenterX;
        public float TubeVisibleWidth => tubeVisibleWidth;
        public float BallRestBottom => ballRestBottom;
        public float TubeTopClearance => tubeTopClearance;
        public int TubeTopCut => tubeTopCut;
        public int TubeSeamBlend => tubeSeamBlend;
        public Vector2 HoleCenter => holeCenter;
        public Vector2 HoleRadii => holeRadii;
        public Rect CounterWindow => counterWindow;

        public int SupportOrder => supportOrder;
        public int TubeOrder => tubeOrder;
        public int BodyOrder => bodyOrder;
        public int CounterOrder => counterOrder;

        public float EmergenceDelay => emergenceDelay;
        public float StartDepth => startDepth;
        public float RiseDuration => riseDuration;
        public Ease RiseEase => riseEase;
        public float OvershootHeight => overshootHeight;
        public float StretchAmount => stretchAmount;
        public float DropDuration => dropDuration;
        public float SquashAmount => squashAmount;
        public float LandDuration => landDuration;
        public float BounceDuration => bounceDuration;
        public float BounceHeight => bounceHeight;
        public float SettleDuration => settleDuration;
        public Ease SettleEase => settleEase;

        /// <summary>From the start of the emergence (after the delay) until the ball rests.</summary>
        public float EmergenceDuration => riseDuration + dropDuration + landDuration + bounceDuration + settleDuration;

        public float CounterTextHeight => counterTextHeight;
        public Color CounterColor => counterColor;
        public float CounterPunchScale => counterPunchScale;
        public float CounterPunchDuration => counterPunchDuration;

        public float ExhaustDuration => exhaustDuration;
        public Color ExhaustedTint => exhaustedTint;
        public float ExhaustedCounterAlpha => exhaustedCounterAlpha;
        public float ExhaustSettleScale => exhaustSettleScale;
        public float ReopenDuration => reopenDuration;

        public float RetractDuration => retractDuration;
        public Ease RetractEase => retractEase;
    }
}
