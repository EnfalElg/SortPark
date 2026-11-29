using System;
using System.Collections;
using System.Globalization;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Presents one Magazine Bottle (<see cref="Magazine"/>): a short glass tube showing the one playable ball, the
    /// gold cup it rests in, and the purple reservoir with the reserve counter. As the bottle's <see cref="IBottleShape"/>
    /// it puts the visible ball (the stack's top) on the cup floor and parks every reserve ball deep below it, where the
    /// tube's mask hides it completely; reserve colors are never drawn.
    ///
    /// Never decides anything: the model has already advanced when <see cref="PlayAdvance"/> runs. After the visible
    /// ball leaves, the next one rises out of the cup (rise with stretch, overshoot, landing squash, a small soft hop,
    /// settle to exactly round) and the counter drops; once the last ball has left, the mechanism dims and settles
    /// (exhausted), and once the last ball has cleared the tube's opening the tube is capped with the standard completion
    /// effect (light and cap of the bottle's <see cref="BottleCompletionView"/>; purely visual, the magazine is never a
    /// completed bottle). Undo sinks a ball back into the magazine and lifts the cap off (<see cref="SyncAfterUndo"/>), a
    /// resync shows the model at once (<see cref="SnapToModel"/>). A generation counter drops callbacks of anything a
    /// resync interrupted.
    ///
    /// Sorting (see <see cref="MagazineBottleSettings"/>): cup -1 &lt; ball 0 &lt; tube glass 1 &lt; reservoir and front rim 3
    /// &lt; counter 4. Reserve balls are not drawn at all (<see cref="BallView.SetConcealed"/>). The mask covers the inside
    /// of the magazine below the cup, with the cup's oval opening cut out, and affects only order 0 and only this
    /// magazine's balls (<see cref="BallView.ClipOutsideMasks"/>, set once before they are first drawn): a ball rising
    /// or sinking back is clipped at the opening's front edge. Each of these balls has its own material (masked sprites
    /// sharing one material draw with the first one's texture, i.e. the wrong color), and no mask interaction ever
    /// changes at runtime.
    ///
    /// Hierarchy (MagazineBottle prefab, built by Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle):
    ///   MagazineBottle      - BottleView, BoxCollider2D, this; root = bottom-center of the whole artwork
    ///   └─ Art              - scaled so the tube is exactly as wide as a standard bottle
    ///      └─ Mechanism     - settles when exhausted
    ///         ├─ BackSupport    - gold cup back wall and floor (IMG_5777)
    ///         ├─ Tube           - the short tube, cut from IMG_5778
    ///         ├─ MagazineBody   - reservoir, collar and the cup's front rim (IMG_5779)
    ///         ├─ EmergenceMask  - SpriteMask over the inside of the magazine below the cup
    ///         └─ Counter        - reserve count in the reservoir's window
    ///   └─ Completion       - BottleCompletionView (Lid, CompletionLight), on the tube's axis at the cup floor
    /// The visible ball is a regular <see cref="BallView"/> (same color sprites as everywhere), not a child.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BottleView))]
    public sealed class MagazineBottleView : MonoBehaviour, IBottleShape
    {
        [SerializeField] private MagazineBottleSettings settings;

        [Header("Parts (built by Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle)")]
        [SerializeField] private Transform art;
        [SerializeField] private Transform mechanism;
        [SerializeField] private SpriteRenderer support;
        [SerializeField] private SpriteRenderer tube;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteMask emergenceMask;
        [SerializeField] private TextMesh counter;
        [Tooltip("The bottle's BottleCompletionView (cap and light), kept on the tube's axis at the cup floor.")]
        [SerializeField] private Transform completionAnchor;

        [Header("Geometry (Art-local units, baked from the artwork)")]
        [Tooltip("Visible width of the tube; Art is scaled so this equals the board's bottle width.")]
        [SerializeField] private float tubeWidth = 8f;
        [Tooltip("Height of the tube's mouth above the root.")]
        [SerializeField] private float mouthY = 22.9f;
        [Tooltip("Height of the cup floor the visible ball rests on.")]
        [SerializeField] private float restBottomY = 19.8f;
        [Tooltip("Horizontal offset of the tube's center from the root (the artwork's bottom-center).")]
        [SerializeField] private float tubeCenterX = -1.85f;
        [Tooltip("Whole visible artwork (width, height), bottom-centred on the root.")]
        [SerializeField] private Vector2 size = new Vector2(17.8f, 22.9f);
        [SerializeField] private float counterWindowHeight = 2.73f;

        private BottleView host;
        private Func<Ball, BallView> ballViews;
        private float diameter;
        private Vector3 restLocal;
        private Vector3 stashLocal;
        private Sequence counterTween;
        private Sequence stateTween;
        private int generation;
        private Vector3 counterRestScale = Vector3.one;
        private Coroutine capWait;
        private bool counterFitted;
        private float exhaustBlend;

        public MagazineBottleSettings Settings => settings;
        public Bottle Bottle => host != null ? host.Bottle : null;

        /// <summary>The reserve count the counter shows right now (-1 before the first sync).</summary>
        public int DisplayedCount { get; private set; } = -1;

        public string CounterText => counter != null ? counter.text : null;

        /// <summary>The next ball is rising and settling; it can't be selected until it rests.</summary>
        public bool IsEmerging { get; private set; }

        /// <summary>Shows the exhausted (dimmed, settled) mechanism.</summary>
        public bool ShowsExhausted { get; private set; }

        /// <summary>Capped (exhausted, or the cap is on its way once the last ball has cleared the tube).</summary>
        public bool ShowsCap => host != null && host.IsLidClosed;

        /// <summary>The last ball has left but is still near the opening: the cap waits for it.</summary>
        public bool IsCapPending => capWait != null;

        public Transform CompletionAnchor => completionAnchor;

        /// <summary>The mechanism is dimming (exhaust) or brightening again (Undo); finished once false.</summary>
        public bool IsChangingState => stateTween != null && stateTween.IsActive();

        public SpriteMask EmergenceMask => emergenceMask;
        public SpriteRenderer Support => support;
        public SpriteRenderer Tube => tube;
        public SpriteRenderer Body => body;
        public Renderer CounterRenderer => counter != null ? counter.GetComponent<Renderer>() : null;

        /// <summary>World center of the visible ball at rest on the cup floor.</summary>
        public Vector3 RestPosition => transform.TransformPoint(restLocal);

        /// <summary>World center where reserve balls wait, hidden below the cup.</summary>
        public Vector3 StashPosition => transform.TransformPoint(stashLocal);

        public bool ShowsStack => false;

        private void Awake()
        {
            host = GetComponent<BottleView>();
        }

        private void OnDestroy() => KillTweens();

        /// <summary>The whole artwork's footprint at <paramref name="unit"/> (board scale 1), for the level layout.</summary>
        public MagazineFootprint Footprint(BoardMetrics unit)
        {
            float scale = unit.BottleWidth / tubeWidth;
            return new MagazineFootprint(size.x * scale, Mathf.Max(size.y, mouthY) * scale);
        }

        public void Fit(Bottle bottle, BoardMetrics metrics, out float width, out float mouthHeight)
        {
            if (host == null) host = GetComponent<BottleView>();
            float scale = metrics.BottleWidth / tubeWidth;
            diameter = metrics.BallDiameter;

            if (art != null)
            {
                art.localPosition = Vector3.zero;
                art.localRotation = Quaternion.identity;
                art.localScale = new Vector3(scale, scale, 1f);
            }

            restLocal = new Vector3(tubeCenterX * scale, restBottomY * scale + diameter * 0.5f, 0f);
            if (completionAnchor != null) completionAnchor.localPosition = new Vector3(tubeCenterX * scale, restBottomY * scale, 0f);
            stashLocal = restLocal + Vector3.down * (settings != null ? settings.StartDepth : 1.35f) * diameter;
            width = size.x * scale;
            mouthHeight = mouthY * scale;
            FitCounter();
        }

        public Vector3 GetSlotLocalPosition(int index)
        {
            Bottle bottle = Bottle;
            return bottle == null || index >= bottle.Count - 1 ? restLocal : stashLocal;
        }

        /// <summary>Resolves ball views (the board's); call once, after the balls exist and before the first sync.</summary>
        public void Bind(Func<Ball, BallView> ballViewLookup)
        {
            ballViews = ballViewLookup ?? throw new ArgumentNullException(nameof(ballViewLookup));
            if (settings == null) Debug.LogError($"{name}: no MagazineBottleSettings assigned. Run Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle.", this);
        }

        /// <summary>
        /// Shows the model at once: the visible ball drawn, every reserve ball not drawn (it is already parked by the
        /// board's snap), the counter, and the exhausted state. Cancels this view's animations without callbacks.
        /// </summary>
        public void SnapToModel()
        {
            generation++;
            KillTweens();
            IsEmerging = false;

            Bottle bottle = Bottle;
            if (bottle == null || ballViews == null) return;
            for (int i = 0; i < bottle.Count; i++)
                SetReserve(ballViews(bottle.GetBall(i)), i < bottle.Count - 1);

            SetCounter(bottle.Magazine.ReserveCount, false);
            SetExhausted(bottle.Magazine.IsExhausted);
            host.SetCompletedImmediate(bottle.Magazine.IsExhausted);
        }

        /// <summary>
        /// The visible ball has just been moved out (the model already shows the next one on top). The next ball rises
        /// into the tube and the counter drops, or, if nothing is left, the mechanism dims and settles and, once
        /// <paramref name="departing"/> (the ball taken out) has cleared the opening, the tube is capped.
        /// <paramref name="onComplete"/> fires once the next ball or the mechanism rests (the cap closes on its own,
        /// without holding input); never after a resync.
        /// </summary>
        public void PlayAdvance(BallView departing, Action onComplete)
        {
            int playing = ++generation;
            KillTweens();

            Magazine magazine = Bottle.Magazine;
            if (magazine.IsExhausted)
            {
                PlayExhaust(playing, onComplete);
                capWait = StartCoroutine(CapWhenClear(departing, playing));
                return;
            }

            BallView next = ballViews(magazine.VisibleBall);
            if (next == null || settings == null)
            {
                SnapToModel();
                onComplete?.Invoke();
                return;
            }

            AudioManager.Play(SoundEffect.MagazineAdvance);
            next.transform.position = StashPosition; // under the mask: still invisible
            next.SetConcealed(false);
            IsEmerging = true;

            int reserve = magazine.ReserveCount;
            Sequence emergence = BuildEmergence(next, RestPosition);
            emergence.InsertCallback(settings.EmergenceDelay, () => SetCounter(reserve, true));
            next.PlayMotion(emergence, RestPosition, () =>
            {
                if (playing != generation) return;
                IsEmerging = false;
                onComplete?.Invoke();
            });
        }

        /// <summary>
        /// After an Undo restored the model: a ball that was showing but is in reserve again sinks back into the
        /// magazine, the counter shows the restored reserve and an exhausted magazine comes back to life. The ball
        /// returning to the tube is flown in by the undo animation.
        /// </summary>
        public void SyncAfterUndo()
        {
            generation++;
            KillTweens();
            IsEmerging = false;

            Bottle bottle = Bottle;
            if (bottle == null || ballViews == null) return;
            for (int i = 0; i < bottle.Count; i++)
            {
                BallView view = ballViews(bottle.GetBall(i));
                if (view == null) continue;
                bool reserve = i < bottle.Count - 1;
                if (reserve && !view.IsConcealed) Retract(view, generation);
                else SetReserve(view, reserve);
            }

            Magazine magazine = bottle.Magazine;
            if (DisplayedCount != magazine.ReserveCount) SetCounter(magazine.ReserveCount, true);
            if (ShowsExhausted && !magazine.IsExhausted)
            {
                PlayReopen();
                host.RemoveCompletion(); // lifted off, never replayed
            }
            else if (!ShowsExhausted && magazine.IsExhausted)
            {
                SetExhausted(true);
                host.SetCompletedImmediate(true);
            }
        }

        /// <summary>Whether <paramref name="ball"/> is clear of the tube's opening (beside it, or no longer moving).</summary>
        public bool IsClearOfOpening(BallView ball)
        {
            if (ball == null || !ball.IsMoving) return true;
            float clearance = (host.Width + ball.transform.lossyScale.x * diameter) * 0.5f;
            return Mathf.Abs(ball.transform.position.x - RestPosition.x) > clearance;
        }

        // The exhausted tube is capped like a completed bottle, but only once the last ball can't touch the cap.
        private IEnumerator CapWhenClear(BallView departing, int playing)
        {
            while (!IsClearOfOpening(departing)) yield return null;
            capWait = null;
            if (playing == generation && Bottle.Magazine.IsExhausted) host.PlayCompletion(null);
        }

        // Rise out of the cup with a stretch, overshoot, drop back, squash on landing, one small soft hop, a last gentle
        // squash and an exact, round rest (PlayMotion applies the exact target and scale 1 on completion). The ball's
        // deform pivot is its bottom contact point, so every squash keeps it standing on the cup floor.
        private Sequence BuildEmergence(BallView ball, Vector3 rest)
        {
            MagazineBottleSettings s = settings;
            Transform t = ball.transform;
            Vector3 apex = rest + Vector3.up * (s.OvershootHeight * diameter);
            Vector3 hop = rest + Vector3.up * (s.BounceHeight * diameter);
            float half = s.BounceDuration * 0.5f;
            float stretchIn = s.RiseDuration * 0.35f;

            Sequence seq = DOTween.Sequence();
            seq.AppendInterval(s.EmergenceDelay);

            float riseStart = seq.Duration(false);
            seq.Append(t.DOMove(apex, s.RiseDuration).SetEase(s.RiseEase));
            seq.Join(ball.DOSquash(s.StretchAmount, stretchIn).SetEase(Ease.OutQuad));
            seq.Insert(riseStart + stretchIn, ball.DOSquash(1f, s.RiseDuration - stretchIn).SetEase(Ease.InOutSine));

            seq.Append(t.DOMove(rest, s.DropDuration).SetEase(Ease.InQuad));
            seq.Join(ball.DOSquash(1f + (s.StretchAmount - 1f) * 0.4f, s.DropDuration).SetEase(Ease.InQuad));

            seq.Append(ball.DOSquash(s.SquashAmount, s.LandDuration).SetEase(Ease.OutQuad));

            seq.Append(t.DOMove(hop, half).SetEase(Ease.OutQuad));
            seq.Join(ball.DOSquash(1f + (s.StretchAmount - 1f) * 0.3f, half).SetEase(Ease.OutQuad));
            seq.Append(t.DOMove(rest, half).SetEase(Ease.InQuad));
            seq.Join(ball.DOSquash(1f, half).SetEase(Ease.InOutSine));

            float softSquash = 1f - (1f - s.SquashAmount) * 0.4f;
            seq.Append(ball.DOSquash(softSquash, s.SettleDuration * 0.35f).SetEase(Ease.OutQuad));
            seq.Append(ball.DOSquash(1f, s.SettleDuration * 0.65f).SetEase(s.SettleEase));
            return seq;
        }

        // A reserve ball is not drawn at all; the visible one is drawn normally.
        private static void SetReserve(BallView view, bool reserve)
        {
            if (view != null) view.SetConcealed(reserve);
        }

        // Sinks a ball that was showing back into the magazine, clipped at the cup's opening, then stops drawing it.
        private void Retract(BallView view, int playing)
        {
            Vector3 stash = StashPosition;
            float duration = settings != null ? settings.RetractDuration : 0.2f;
            Sequence seq = DOTween.Sequence();
            seq.Append(view.transform.DOMove(stash, duration).SetEase(settings != null ? settings.RetractEase : Ease.InQuad));
            seq.Join(view.DOSquash(settings != null ? settings.StretchAmount : 1.1f, duration).SetEase(Ease.InQuad));
            view.PlayMotion(seq, stash, () =>
            {
                if (playing == generation) view.SetConcealed(true);
            });
        }

        // The last ball has left: after it clears the tube, the mechanism dims and gives one soft settling dip.
        private void PlayExhaust(int playing, Action onComplete)
        {
            ShowsExhausted = true;
            if (settings == null)
            {
                ApplyExhaustBlend(1f);
                onComplete?.Invoke();
                return;
            }

            float duration = settings.ExhaustDuration;
            float dip = duration * 0.35f;
            stateTween = DOTween.Sequence();
            stateTween.AppendInterval(settings.EmergenceDelay);
            float start = stateTween.Duration(false);
            stateTween.Append(DOTween.To(() => exhaustBlend, ApplyExhaustBlend, 1f, duration).SetEase(Ease.OutSine));
            stateTween.Insert(start, mechanism.DOScaleY(settings.ExhaustSettleScale, dip).SetEase(Ease.OutQuad));
            stateTween.Insert(start + dip, mechanism.DOScaleY(1f, duration - dip).SetEase(Ease.OutBack));
            stateTween.SetLink(gameObject).OnComplete(() =>
            {
                stateTween = null;
                ApplyExhaustBlend(1f);
                mechanism.localScale = Vector3.one;
                if (playing == generation) onComplete?.Invoke();
            });
        }

        private void PlayReopen()
        {
            ShowsExhausted = false;
            if (settings == null)
            {
                ApplyExhaustBlend(0f);
                return;
            }
            stateTween = DOTween.Sequence();
            stateTween.Append(DOTween.To(() => exhaustBlend, ApplyExhaustBlend, 0f, settings.ReopenDuration).SetEase(Ease.OutSine));
            stateTween.SetLink(gameObject).OnComplete(() =>
            {
                stateTween = null;
                ApplyExhaustBlend(0f);
            });
        }

        private void SetExhausted(bool exhausted)
        {
            ShowsExhausted = exhausted;
            ApplyExhaustBlend(exhausted ? 1f : 0f);
            if (mechanism != null) mechanism.localScale = Vector3.one;
        }

        private void ApplyExhaustBlend(float blend)
        {
            exhaustBlend = blend;
            Color tint = Color.Lerp(Color.white, settings != null ? settings.ExhaustedTint : Color.white, blend);
            if (support != null) support.color = tint;
            if (tube != null) tube.color = tint;
            if (body != null) body.color = tint;
            if (counter == null) return;
            Color text = settings != null ? settings.CounterColor : Color.white;
            text.a *= Mathf.Lerp(1f, settings != null ? settings.ExhaustedCounterAlpha : 1f, blend);
            counter.color = text;
        }

        private void SetCounter(int value, bool punch)
        {
            value = Mathf.Max(0, value);
            DisplayedCount = value;
            if (counter == null) return;

            counter.text = value.ToString(CultureInfo.InvariantCulture);
            KillCounterTween();
            if (!punch || settings == null) return;

            Transform t = counter.transform;
            float up = settings.CounterPunchDuration * 0.35f;
            counterTween = DOTween.Sequence();
            counterTween.Append(t.DOScale(counterRestScale * settings.CounterPunchScale, up).SetEase(Ease.OutQuad));
            counterTween.Append(t.DOScale(counterRestScale, settings.CounterPunchDuration - up).SetEase(Ease.OutBack));
            counterTween.SetLink(gameObject).OnComplete(() =>
            {
                counterTween = null;
                t.localScale = counterRestScale;
            });
        }

        // Sizes the digits once (Art-local, so it follows every board scale): the height of a "0" becomes the
        // configured fraction of the counter window.
        private void FitCounter()
        {
            if (counterFitted || counter == null) return;
            counterFitted = true;

            Renderer renderer = counter.GetComponent<Renderer>();
            string text = counter.text;
            counter.text = "0";
            float height = renderer is MeshRenderer ? renderer.localBounds.size.y : 0f;
            if (height <= 1e-5f)
            {
                // Mesh not generated yet: legacy font metrics (a digit is about 0.7 of characterSize x fontSize / 10).
                height = 0.07f * counter.characterSize * Mathf.Max(1, counter.fontSize);
            }
            float target = counterWindowHeight * (settings != null ? settings.CounterTextHeight : 0.6f);
            counter.transform.localScale = Vector3.one * (target / height);
            counterRestScale = counter.transform.localScale;
            counter.text = text;
        }

        private void KillCounterTween()
        {
            if (counterTween == null) return;
            counterTween.Kill();
            counterTween = null;
            if (counter != null) counter.transform.localScale = counterRestScale;
        }

        private void KillTweens()
        {
            KillCounterTween();
            if (capWait != null)
            {
                StopCoroutine(capWait);
                capWait = null;
            }
            if (stateTween != null)
            {
                // An interrupted dim / reopen lands on the state it was heading for.
                stateTween.Kill();
                stateTween = null;
                ApplyExhaustBlend(ShowsExhausted ? 1f : 0f);
            }
            if (mechanism != null) mechanism.localScale = Vector3.one;
        }
    }
}
