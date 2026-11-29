using System;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Presents a Pressure Button assembly (<see cref="PressureButton"/>): one fixed mechanism drawn from the artwork in
    /// Assets/Sprites/DugmeliBlocker exactly as composed there - the short button tube with its spring platform, the
    /// long controlled tube with the SlidingLid on its mouth, both standing in gold cups on one purple base joined by the
    /// bridge, and the white light along the bridge. Every part keeps its place and proportions from the artwork; the
    /// whole assembly only scales uniformly with the board (<see cref="VisualRoot"/>). Nothing ever stretches.
    ///
    /// It is the button bottle's view (its <see cref="BottleView"/> is on the same root) and its <see cref="IBottleShape"/>:
    /// the one ball rests on the platform's top surface, wherever the platform currently is, so the ball rides the
    /// platform while it moves. The controlled bottle is an ordinary bottle view with no artwork of its own, laid out at
    /// the assembly's fixed offset (<see cref="Footprint"/>), so its balls stand inside the long tube; its lid
    /// (<see cref="PressureLidController"/>) and the light (<see cref="PressureConnectionView"/>) live here.
    ///
    /// One value drives the button: <see cref="Press"/> (0 = raised, 1 = pressed; the tweens overshoot past both). The
    /// platform sinks by Press x the press distance, the spring's top follows the platform's underside exactly (it scales
    /// from its foot), and a resting ball sits on the platform. Never decides anything: whether the button is pressed is
    /// the model's (<see cref="PressureButton.IsPressed"/>); <see cref="PressureButtonsView"/> tells this view when to
    /// press (after a ball has landed or been put back) and when to rise (as the ball is lifted or departs).
    ///
    /// Sorting (see <see cref="PressureButtonSettings"/>): cup backs and floors -3 &lt; spring -2 &lt; platform -1 &lt;
    /// balls 0 &lt; glass tubes 1 &lt; SlidingLid group 2 &lt; base with the cup fronts and bridge 3 &lt; light 4-5. The
    /// base hides both tubes' rounded bottoms, and a ball's foot inside a cup, as in the artwork.
    ///
    /// Hierarchy (PressureButtonAssembly prefab, built by Tools ▸ Ball Sort ▸ Rebuild Pressure Button):
    ///   PressureButtonAssembly - BottleView (the button bottle), BoxCollider2D, this; root = under the short tube's
    ///                            center, on the bottom of the base
    ///   └─ VisualRoot          - the assembly's pivot (bottom-center of the base); uniform scale only
    ///      ├─ BackAssembly     - ButtonCupBack, ControlledCupBack
    ///      ├─ ButtonSpring (pivot at its foot), ButtonPlatform
    ///      ├─ ButtonTube, ControlledTube
    ///      ├─ ControlledLid    - PressureLidController, at the long tube's mouth
    ///      │  └─ SlidingLid    - the SlidingLid prefab, unmodified
    ///      ├─ FrontAssembly    - the whole base: both cup fronts and the bridge, as drawn
    ///      └─ ConnectionLight  - PressureConnectionView: Glow, Indicator along the bridge
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BottleView))]
    public sealed class PressureButtonView : MonoBehaviour, IBottleShape, ILandingSurface
    {
        [SerializeField] private PressureButtonSettings settings;

        [Header("Parts (built by Tools ▸ Ball Sort ▸ Rebuild Pressure Button)")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform platform;
        [SerializeField] private Transform spring;
        [SerializeField] private SpriteRenderer buttonTube;
        [SerializeField] private SpriteRenderer controlledTube;
        [SerializeField] private SpriteRenderer frontAssembly;
        [SerializeField] private PressureLidController controlledLid;
        [SerializeField] private PressureConnectionView connection;

        [Header("Geometry (VisualRoot-local units from the pivot, baked from the artwork)")]
        [Tooltip("Width of the long tube's rim; VisualRoot is scaled so it equals a standard bottle's width.")]
        [SerializeField] private float referenceWidth = 8.02f;
        [SerializeField] private float buttonTubeX = -5.77f;
        [SerializeField] private float buttonMouthY = 11.87f;
        [Tooltip("Height of the raised platform's top surface, where a ball's bottom rests.")]
        [SerializeField] private float platformSurfaceY = 6.23f;
        [Tooltip("Height of the spring at rest (from its foot to its top).")]
        [SerializeField] private float springHeight = 2.74f;
        [SerializeField] private float controlledTubeX = 5.92f;
        [Tooltip("Top of the long tube's rim: the controlled bottle's mouth.")]
        [SerializeField] private float controlledMouthY = 27.08f;
        [Tooltip("Whole assembly (width centred on the pivot, height from the base's bottom), lid included.")]
        [SerializeField] private Vector2 size = new Vector2(20.4f, 27.2f);

        private BottleView host;
        private float scale = 1f;
        private float diameter = 1f;
        private Vector3 platformRest;
        private Vector3 springRestScale = Vector3.one;
        private Tween releaseTween;
        private Tween pressTween;
        private BallView landingBall;  // the ball whose landing touched the platform last, and how to keep it on it
        private Action landingFollow;

        public PressureButtonSettings Settings => settings;
        public Bottle Bottle => host != null ? host.Bottle : null;

        /// <summary>0 = raised, 1 = pressed (beyond both while overshooting).</summary>
        public float Press { get; private set; }

        /// <summary>The platform rests (or is heading to rest) pressed.</summary>
        public bool ShowsPressed { get; private set; }

        public bool IsReleasing => releaseTween != null && releaseTween.IsActive();

        /// <summary>The platform is sinking under a ball that touched it (<see cref="PlayPressOnContact"/>).</summary>
        public bool IsPressing => pressTween != null && pressTween.IsActive();

        /// <summary>A landing ball has just touched the platform (its bounce is still to come).</summary>
        public event Action<BallView> BallContact;
        public Transform VisualRoot => visualRoot;
        public Transform Platform => platform;
        public Transform Spring => spring;
        public SpriteRenderer ButtonTube => buttonTube;
        public SpriteRenderer ControlledTube => controlledTube;
        public SpriteRenderer FrontAssembly => frontAssembly;
        public PressureLidController ControlledLid => controlledLid;
        public PressureConnectionView Connection => connection;
        public Vector3 PlatformRestLocalPosition => platformRest;

        /// <summary>Where a ball resting on the platform has its center, wherever the platform is right now (world).</summary>
        public Vector3 OnPlatformPosition => transform.TransformPoint(SlotLocal(Press));
        public Vector3 SpringRestLocalScale => springRestScale;
        public bool ShowsStack => false;

        /// <summary>The assembly's pivot (its JSON position): the bottom-center of the shared base, in world space.</summary>
        public Vector3 PivotPosition => visualRoot.position;

        /// <summary>World position of the controlled bottle's mouth as drawn (top of the long tube's rim).</summary>
        public Vector3 ControlledMouthPosition => visualRoot.TransformPoint(new Vector3(controlledTubeX, controlledMouthY, 0f));

        /// <summary>The whole assembly in world space (see <see cref="Footprint"/>).</summary>
        public Bounds AssemblyBounds
        {
            get
            {
                Vector3 pivot = PivotPosition;
                float s = visualRoot.lossyScale.x;
                return new Bounds(new Vector3(pivot.x, pivot.y + size.y * s * 0.5f, 0f), new Vector3(size.x * s, size.y * s, 1f));
            }
        }

        private void Awake()
        {
            host = GetComponent<BottleView>();
            if (platform != null) platformRest = platform.localPosition;
            if (spring != null) springRestScale = spring.localScale;
        }

        private void OnDestroy()
        {
            KillRelease();
            KillPress();
        }

        public void OnBallContact(BallView ball, Action follow)
        {
            landingBall = ball;
            landingFollow = follow;
            BallContact?.Invoke(ball);
        }

        /// <summary>
        /// The assembly as one layout element at <paramref name="unit"/> (board scale 1): its size and where its two bottles
        /// stand. The button's anchor is under its tube on the base's bottom; the controlled bottle's is its visible bottom,
        /// placed so a standard capacity-<see cref="PressureButton.ControlledCapacity"/> bottle's mouth is the long tube's.
        /// </summary>
        public PressureButtonFootprint Footprint(BoardMetrics unit)
        {
            float s = unit.BottleWidth / referenceWidth;
            return new PressureButtonFootprint(size.x * s, size.y * s, buttonTubeX * s, 0f, controlledTubeX * s,
                                               controlledMouthY * s - unit.BottleBodyHeight(PressureButton.ControlledCapacity));
        }

        public void Fit(Bottle bottle, BoardMetrics metrics, out float width, out float mouthHeight)
        {
            if (host == null) host = GetComponent<BottleView>();
            scale = metrics.BottleWidth / referenceWidth;
            diameter = metrics.BallDiameter;
            if (visualRoot != null)
            {
                visualRoot.localPosition = new Vector3(-buttonTubeX * scale, 0f, 0f);
                visualRoot.localRotation = Quaternion.identity;
                visualRoot.localScale = new Vector3(scale, scale, 1f);
            }
            ApplyPress(Press);
            width = metrics.BottleWidth;
            mouthHeight = buttonMouthY * scale;
        }

        // While the platform is pressed (or pressing) the ball rides it; while it rises or rests raised, a ball arriving
        // (a cancelled selection, an Undo) aims at the raised platform's surface, where the platform comes to rest.
        public Vector3 GetSlotLocalPosition(int index) => SlotLocal(ShowsPressed ? Press : 0f);

        // The ball's center on the platform's top surface for a given press.
        private Vector3 SlotLocal(float press) =>
            new Vector3(0f, platformSurfaceY * scale - press * PressTravel + diameter * 0.5f, 0f);

        // Platform travel at Press = 1, in root units.
        private float PressTravel => (settings != null ? settings.PressDistance : 0.15f) * diameter;

        /// <summary>Shows raised or pressed at once (level load, resync). Cancels a release without callbacks.</summary>
        public void SnapTo(bool pressed)
        {
            KillRelease();
            KillPress();
            ShowsPressed = pressed;
            ApplyPress(pressed ? 1f : 0f);
        }

        /// <summary>
        /// A ball has landed on the raised platform: platform and ball sink together past the pressed position, then the
        /// platform springs back a little and settles exactly pressed; the ball squashes softly as it gives way.
        /// <paramref name="lightOn"/> fires at the configured moment of the press; <paramref name="done"/> once all rests.
        /// The sequence belongs to the ball (<see cref="BallView.PlayMotion"/>), so a resync cancels it with the ball.
        /// </summary>
        public void PlayPress(BallView ball, Action lightOn, Action done)
        {
            KillRelease();
            KillPress();
            ShowsPressed = true;
            AudioManager.Play(SoundEffect.PressureDown); // the platform starts sinking now
            PressureButtonSettings s = settings;
            if (s == null || ball == null)
            {
                ApplyPress(1f);
                if (ball != null) ball.SnapTo(transform.TransformPoint(SlotLocal(1f)));
                lightOn?.Invoke();
                done?.Invoke();
                return;
            }

            Transform ballTransform = ball.transform;
            void Drive(float press)
            {
                ApplyPress(press);
                ballTransform.position = transform.TransformPoint(SlotLocal(press));
            }

            float start = Press;
            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => start, Drive, 1f + s.PressOvershoot, s.PressDuration).SetEase(s.PressEase));
            seq.Join(ball.DOSquash(s.BallSquash, s.PressDuration).SetEase(Ease.OutQuad));
            seq.Append(DOTween.To(() => 1f + s.PressOvershoot, Drive, 1f, s.PressSettleDuration).SetEase(s.PressSettleEase));
            seq.Join(ball.DOSquash(1f, s.PressSettleDuration).SetEase(Ease.OutBack));
            if (lightOn != null) seq.InsertCallback(s.LightOnDelay, () => lightOn());
            ball.PlayMotion(seq, transform.TransformPoint(SlotLocal(1f)), () =>
            {
                ApplyPress(1f);
                done?.Invoke();
            });
        }

        /// <summary>
        /// <paramref name="ball"/> has just touched the raised platform and is still landing (its own bounce runs on its
        /// motion, relative to the slot, which follows the platform): the platform sinks past the pressed position at once,
        /// springs back a little and settles exactly pressed, with the same press settings. This tween moves the platform
        /// and re-applies the ball's own landing placement after each step (the same formula: the live slot plus its
        /// bounce), or places the resting ball once its landing has ended, so the two never disagree about the ball. <paramref name="lightOn"/> fires at the configured moment, <paramref name="done"/> once the
        /// platform rests; nothing fires after a resync (<see cref="SnapTo"/>).
        /// </summary>
        public void PlayPressOnContact(BallView ball, Action lightOn, Action done)
        {
            KillRelease();
            KillPress();
            ShowsPressed = true;
            AudioManager.Play(SoundEffect.PressureDown); // the platform starts sinking now
            PressureButtonSettings s = settings;
            Action follow = ball != null && ball == landingBall ? landingFollow : null;
            void Drive(float press)
            {
                ApplyPress(press);
                if (ball == null) return;
                if (ball.IsMoving) follow?.Invoke(); // its landing places it: same formula, on the platform as it is now
                else ball.transform.position = transform.TransformPoint(SlotLocal(press));
            }
            if (s == null)
            {
                Drive(1f);
                lightOn?.Invoke();
                done?.Invoke();
                return;
            }

            float start = Press;
            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => start, Drive, 1f + s.PressOvershoot, s.PressDuration).SetEase(s.PressEase));
            seq.Append(DOTween.To(() => 1f + s.PressOvershoot, Drive, 1f, s.PressSettleDuration).SetEase(s.PressSettleEase));
            if (lightOn != null) seq.InsertCallback(s.LightOnDelay, () => lightOn());
            pressTween = seq.SetLink(gameObject).OnComplete(() =>
            {
                pressTween = null;
                Drive(1f);
                done?.Invoke();
            });
            landingBall = null;
            landingFollow = null;
        }

        /// <summary>
        /// The ball has been moved off: the platform springs up past its raised position and settles exactly raised.
        /// <paramref name="lightOff"/> fires at the configured moment; nothing fires after a resync.
        /// </summary>
        public void PlayRelease(Action lightOff)
        {
            KillRelease();
            KillPress();
            ShowsPressed = false;
            PressureButtonSettings s = settings;
            if (s == null)
            {
                ApplyPress(0f);
                lightOff?.Invoke();
                return;
            }

            float start = Press;
            Sequence seq = DOTween.Sequence();
            seq.AppendInterval(s.ReleaseDelay);
            seq.Append(DOTween.To(() => start, ApplyPress, -s.ReleaseOvershoot, s.ReleaseDuration).SetEase(s.ReleaseEase));
            seq.Append(DOTween.To(() => -s.ReleaseOvershoot, ApplyPress, 0f, s.ReleaseSettleDuration).SetEase(s.ReleaseSettleEase));
            if (lightOff != null) seq.InsertCallback(s.ReleaseDelay + s.LightOffDelay, () => lightOff());
            releaseTween = seq.SetLink(gameObject).OnComplete(() =>
            {
                releaseTween = null;
                ApplyPress(0f);
            });
        }

        // Platform down by the travel; the spring's top (its scaled height above its foot) stays on the platform's underside.
        private void ApplyPress(float press)
        {
            Press = press;
            if (platform == null || spring == null) return;
            float travel = press * PressTravel / scale; // VisualRoot-local
            platform.localPosition = platformRest + Vector3.down * travel;
            float height = Mathf.Max(springHeight - travel, springHeight * 0.05f);
            spring.localScale = new Vector3(springRestScale.x, springRestScale.y * height / springHeight, springRestScale.z);
        }

        private void KillPress()
        {
            if (pressTween == null) return;
            pressTween.Kill();
            pressTween = null;
        }

        private void KillRelease()
        {
            if (releaseTween == null) return;
            releaseTween.Kill();
            releaseTween = null;
        }
    }
}
