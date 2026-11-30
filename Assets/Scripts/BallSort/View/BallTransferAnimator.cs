using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Builds the DOTween sequences for lifting, returning and transferring groups of balls (squash &amp; stretch).
    /// Holds no game state: callers pass in already-resolved views, final stacks and slot indices.
    /// Each built sequence is handed to the ball's own <see cref="BallView"/>, which owns its lifecycle.
    /// Groups are always ordered top-first (index 0 = the source's top ball).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BallTransferAnimator : MonoBehaviour
    {
        private const float StretchProbe = 1f / 120f;

        [SerializeField] private TransferAnimationSettings settings;

        // Distances in the settings are authored at board scale 1; timings and eases are not scaled.
        private float distanceScale = 1f;

        // Visible horizontal range: a sideways-bowing hop stays inside it.
        private float playMinX = float.NegativeInfinity;
        private float playMaxX = float.PositiveInfinity;

        /// <summary>Matches animation distances (hover, arc, rebound, fall/flight reference, hop) to the fitted board scale.</summary>
        public void SetDistanceScale(float scale) => distanceScale = scale;

        /// <summary>The visible horizontal range (world x). Hops that bow sideways (stacked bottles) stay inside it.</summary>
        public void SetPlayArea(float minX, float maxX)
        {
            playMinX = minX;
            playMaxX = maxX;
        }

        // ---------------------------------------------------------
        // SELECTION IDLE ATTENTION
        // ---------------------------------------------------------

        private readonly List<BallView> idleBalls = new List<BallView>();
        private readonly List<Vector3> idlePositions = new List<Vector3>();
        private readonly List<Quaternion> idleRotations = new List<Quaternion>();
        private Tween idleTimer;
        private Sequence idleLoop;

        /// <summary>A wiggle is scheduled or playing for the lifted group.</summary>
        public bool IsIdleAttentionArmed => idleTimer != null || idleLoop != null;

        /// <summary>The wiggle itself is running (the delay has elapsed).</summary>
        public bool IsIdleAttentionPlaying => idleLoop != null;

        /// <summary>
        /// The lifted <paramref name="group"/> is resting at its hover points: after the idle delay, a soft damped wobble
        /// with a tiny hop repeats until <see cref="StopIdleAttention"/>. Only rotation and a small offset around the
        /// recorded rest pose are animated, and that pose is restored exactly when stopped.
        /// </summary>
        public void StartIdleAttention(IReadOnlyList<BallView> group)
        {
            StopIdleAttention();
            if (settings == null || !settings.IdleAttention || group == null || group.Count == 0) return;

            foreach (BallView ball in group)
            {
                if (ball == null) continue;
                idleBalls.Add(ball);
                idlePositions.Add(ball.transform.position);
                idleRotations.Add(ball.transform.localRotation);
            }
            if (idleBalls.Count == 0) return;

            idleTimer = DOVirtual.DelayedCall(settings.IdleAttentionDelay, BeginIdleLoop, false).SetLink(gameObject);
        }

        /// <summary>Stops any wiggle at once and puts the balls back exactly where they rested.</summary>
        public void StopIdleAttention()
        {
            idleTimer?.Kill();
            idleTimer = null;
            idleLoop?.Kill();
            idleLoop = null;
            for (int i = 0; i < idleBalls.Count; i++)
            {
                if (idleBalls[i] == null) continue;
                Transform t = idleBalls[i].transform;
                t.position = idlePositions[i];
                t.localRotation = idleRotations[i];
            }
            idleBalls.Clear();
            idlePositions.Clear();
            idleRotations.Clear();
        }

        private void BeginIdleLoop()
        {
            idleTimer = null;
            float duration = settings.IdleWobbleDuration;
            float quarter = duration * 0.25f;
            float angle = settings.IdleWobbleAngle;
            float damping = settings.IdleDamping;
            Ease ease = settings.IdleEase;

            Sequence loop = DOTween.Sequence().SetLink(gameObject);
            for (int i = 0; i < idleBalls.Count; i++)
            {
                Transform t = idleBalls[i].transform;
                Quaternion rest = idleRotations[i];
                Vector3 restPosition = idlePositions[i];
                float hop = settings.IdleBounce * idleBalls[i].Radius * 2f;
                float start = i * settings.IdleGroupStagger;

                // Damped swing: +a, -a·d, +a·d², back to rest.
                Sequence swing = DOTween.Sequence()
                    .Append(t.DOLocalRotateQuaternion(rest * Quaternion.Euler(0f, 0f, angle), quarter).SetEase(ease))
                    .Append(t.DOLocalRotateQuaternion(rest * Quaternion.Euler(0f, 0f, -angle * damping), quarter).SetEase(ease))
                    .Append(t.DOLocalRotateQuaternion(rest * Quaternion.Euler(0f, 0f, angle * damping * damping), quarter).SetEase(ease))
                    .Append(t.DOLocalRotateQuaternion(rest, quarter).SetEase(ease));
                loop.Insert(start, swing);
                if (hop > 0f)
                {
                    loop.Insert(start, t.DOMoveY(restPosition.y + hop, duration * 0.3f).SetEase(Ease.OutQuad));
                    loop.Insert(start + duration * 0.3f, t.DOMoveY(restPosition.y, duration * 0.3f).SetEase(Ease.InQuad));
                }
            }
            loop.AppendInterval(settings.IdleRepeatInterval);
            loop.SetLoops(-1, LoopType.Restart);
            idleLoop = loop;
        }

        private void OnDestroy()
        {
            idleTimer?.Kill();
            idleLoop?.Kill();
        }

        /// <summary>
        /// Selection: the group rises as a column. The top ball reaches the hover point above the mouth, the others
        /// keep their slot spacing below it. Starts are staggered top-first, so lower balls trail and never touch.
        /// </summary>
        public void PlayGroupLift(IReadOnlyList<BallView> group, BottleView bottle, Action onComplete)
        {
            var completion = new Completion(group.Count, onComplete);
            Vector3 hover = GetHoverPosition(group[0], bottle);
            Vector3 step = SlotStep(bottle);

            for (int k = 0; k < group.Count; k++)
            {
                BallView ball = group[k];
                Vector3 target = hover - step * k;

                Sequence seq = DOTween.Sequence();
                if (k > 0) seq.AppendInterval(k * settings.GroupLiftStagger);
                AppendLift(seq, ball, target);
                ball.PlayMotion(seq, target, completion.Signal);
            }
        }

        /// <summary>
        /// Cancel: every lifted group ball returns to its own slot, bottom-first, with landing reactions below, and the
        /// landing sound at each ball's first contact (as a transfer's balls have). <paramref name="stack"/> is the
        /// bottle's ball views, bottom to top.
        /// </summary>
        public void PlayGroupReturn(IReadOnlyList<BallView> group, IReadOnlyList<BallView> stack, BottleView bottle, Action onComplete)
        {
            var completion = new Completion(group.Count, onComplete);
            PlayReturn(group, stack, bottle, 0f, false, completion.Signal, landingSound: true);
        }

        /// <summary>
        /// Transfer: <paramref name="moving"/> balls (lifted, top-first) fly continuously into the destination;
        /// ball i lands in slot <paramref name="firstSlot"/> + i. Departures follow the real trajectories so
        /// balls flow without overlapping. <paramref name="remaining"/> (partial transfers) are the lifted group
        /// balls that didn't fit; they return to the source once the departing balls have cleared them.
        /// Stacks are the final (post-move) ball views, bottom to top.
        /// </summary>
        public void PlayGroupTransfer(IReadOnlyList<BallView> moving, IReadOnlyList<BallView> remaining,
                                      BottleView source, IReadOnlyList<BallView> sourceStack,
                                      BottleView destination, IReadOnlyList<BallView> destinationStack,
                                      int firstSlot, Action onComplete)
        {
            var completion = new Completion(moving.Count + remaining.Count, onComplete);
            float[] departures = PlayFlights(moving, source, destination, destinationStack, firstSlot,
                                             settings.TravelArcHeight, settings.GroupTransferStagger, 1f, completion.Signal,
                                             out FlightPath[] paths);

            if (remaining.Count > 0)
            {
                // Start returning once the last departing ball is clear of the top remaining ball plus its hop.
                int last = moving.Count - 1;
                Vector3 top = remaining[0].transform.position;
                float clearance = SlotStep(source).magnitude + settings.PartialHopHeight * distanceScale;
                float returnStart = GroupTransferSchedule.FirstClearTime(paths[last], departures[last], top.x, top.y, clearance);
                PlayReturn(remaining, sourceStack, source, returnStart, true, completion.Signal);
            }
        }

        /// <summary>
        /// Undo: <paramref name="moving"/> balls (resting at the top of <paramref name="source"/>, top-first) rise out
        /// and fly back along the same kind of continuous curved path a transfer uses, slightly lower and faster
        /// (Undo settings). Ball i lands in slot <paramref name="firstSlot"/> + i, so a group keeps its original order.
        /// Stacks are the restored ball views, bottom to top.
        /// </summary>
        public void PlayUndoTransfer(IReadOnlyList<BallView> moving, BottleView source, BottleView destination,
                                     IReadOnlyList<BallView> destinationStack, int firstSlot, Action onComplete)
        {
            var completion = new Completion(moving.Count, onComplete);
            PlayFlights(moving, source, destination, destinationStack, firstSlot,
                        settings.UndoArcHeight, settings.UndoStagger, settings.UndoSpeed, completion.Signal, out _);
        }

        // Continuous flights of a top-first group from wherever the balls are now into consecutive destination slots,
        // departures spaced so the balls never overlap. Returns the departure times (unscaled by speed).
        private float[] PlayFlights(IReadOnlyList<BallView> moving, BottleView source, BottleView destination,
                                    IReadOnlyList<BallView> destinationStack, int firstSlot,
                                    float arcHeight, float stagger, float speed, Action onBallLanded, out FlightPath[] paths)
        {
            float radius = moving[0].Radius;
            float exitY = source.MouthPosition.y + radius;
            Vector3 entry = GetHoverPosition(moving[0], destination);
            float arc = arcHeight * distanceScale;
            float referenceLength = settings.FlightReferenceLength * distanceScale;
            float swing = GroupSwing(moving[0], exitY, entry);

            paths = new FlightPath[moving.Count];
            for (int i = 0; i < paths.Length; i++)
            {
                Vector3 start = moving[i].transform.position;
                float slotY = destination.GetSlotPosition(firstSlot + i).y;
                float apexY = Mathf.Max(Mathf.Max(start.y, exitY), entry.y) + arc;
                paths[i] = new FlightPath(start.x, start.y, exitY, entry.x, entry.y, slotY, apexY, settings.FlightEntrySteepness,
                                          settings.FlightBaseDuration, referenceLength, settings.FlightEasePower, swing);
            }

            float[] departures = GroupTransferSchedule.ComputeDepartures(
                paths, stagger, radius * 2f * settings.GroupMinSeparation);
            ILandingSurface surface = destination.GetComponent<ILandingSurface>();

            for (int i = 0; i < moving.Count; i++)
            {
                BallView ball = moving[i];
                int slotIndex = firstSlot + i;
                Vector3 slot = destination.GetSlotPosition(slotIndex);

                Sequence seq = DOTween.Sequence();
                if (departures[i] > 0f) seq.AppendInterval(departures[i]);
                AppendFlight(seq, ball, paths[i]);
                seq.AppendCallback(PlayLandSound); // first contact with the slot, before any bounce

                // Only the first ball lands on a resting ball; every ball except the last gets landed on (pinned).
                BallView restingBelow = i == 0 && destination.ShowsStack ? RestingBallBelow(destinationStack, slotIndex) : null;
                bool pinned = i < moving.Count - 1;
                if (surface != null)
                {
                    // A reacting surface (Pressure Button): told at first contact, the bounce rides its moving slot.
                    LandOnSurface(seq, ball, surface, destination, slotIndex, pinned);
                    if (speed != 1f) seq.timeScale = speed;
                    ball.PlayMotion(seq, () => destination.GetSlotPosition(slotIndex), onBallLanded);
                    continue;
                }
                float impactTime = AppendImpactAndSettle(seq, ball, restingBelow, slot, pinned);
                if (destination.ShowsStack) InsertStackReaction(seq, destinationStack, slotIndex, impactTime);

                // A uniform time scale keeps every ball's departure spacing, so a faster undo still never overlaps.
                if (speed != 1f) seq.timeScale = speed;
                ball.PlayMotion(seq, slot, onBallLanded);
            }
            return departures;
        }

        // One swing for the whole group, from the top ball's hop, so every ball follows the same shape. Aligned columns
        // bow toward the board's center; a bow that would leave the visible area bows the other way.
        private float GroupSwing(BallView top, float exitY, Vector3 entry)
        {
            float startX = top.transform.position.x;
            float departureY = Mathf.Max(top.transform.position.y, exitY);
            bool hasArea = !float.IsInfinity(playMinX) && !float.IsInfinity(playMaxX);
            float towardCenter = hasArea && (playMinX + playMaxX) * 0.5f > startX ? 1f : -1f;
            float swing = FlightPath.HopSwing(entry.x - startX, entry.y - departureY, settings.MinHopWidth * distanceScale, towardCenter);

            float peak = (startX + entry.x) * 0.5f + swing; // the bump's widest point, midway along the hop
            if (swing != 0f && (peak - top.Radius < playMinX || peak + top.Radius > playMaxX)) swing = -swing;
            return swing;
        }

        // Returns lifted group balls (top-first list) to their slots, bottom-first. Optionally the top ball first
        // makes a small hop (partial transfer: it "tries" to follow, then settles back).
        // With landingSound, each ball plays the landing sound at its first contact with its slot (a cancelled selection);
        // the remainder of a partial transfer settles back silently, as it always has.
        private void PlayReturn(IReadOnlyList<BallView> group, IReadOnlyList<BallView> stack, BottleView bottle,
                                float startDelay, bool hopTopBall, Action onBallSettled, bool landingSound = false)
        {
            ILandingSurface surface = bottle.GetComponent<ILandingSurface>();
            for (int k = 0; k < group.Count; k++)
            {
                BallView ball = group[k];
                int slotIndex = IndexOf(stack, ball);
                Vector3 slot = bottle.GetSlotPosition(slotIndex);
                bool isTop = k == 0;
                bool isLowest = k == group.Count - 1;

                Sequence seq = DOTween.Sequence();
                float delay = startDelay + (group.Count - 1 - k) * settings.GroupLiftStagger;
                if (delay > 0f) seq.AppendInterval(delay);

                float startY = ball.transform.position.y;
                if (isTop && hopTopBall && settings.PartialHopHeight > 0f)
                {
                    startY += settings.PartialHopHeight * distanceScale;
                    seq.Append(ball.transform.DOMoveY(startY, settings.PartialHopDuration).SetEase(Ease.OutQuad));
                    seq.Join(ball.DOSquash(settings.LiftStretch, settings.PartialHopDuration).SetEase(Ease.OutQuad));
                }

                if (surface != null)
                {
                    // Straight fall onto a reacting surface (Pressure Button), then the bounce on its moving slot.
                    float fall = FallDuration(startY - slot.y);
                    seq.Append(ball.transform.DOMove(slot, fall).SetEase(settings.FallEase));
                    seq.Join(ball.DOSquash(settings.FallStretch, fall).SetEase(settings.FallEase));
                    if (landingSound) seq.AppendCallback(PlayLandSound); // first contact, before the bounce
                    LandOnSurface(seq, ball, surface, bottle, slotIndex, !isTop);
                    ball.PlayMotion(seq, () => bottle.GetSlotPosition(slotIndex), onBallSettled);
                    continue;
                }

                BallView restingBelow = isLowest && bottle.ShowsStack ? RestingBallBelow(stack, slotIndex) : null;
                float impactTime = AppendFallAndSettle(seq, ball, restingBelow, startY, slot, pinned: !isTop);
                if (landingSound) seq.InsertCallback(impactTime, PlayLandSound); // first contact, before the bounce
                if (bottle.ShowsStack) InsertStackReaction(seq, stack, slotIndex, impactTime);

                ball.PlayMotion(seq, slot, onBallSettled);
            }
        }

        private Vector3 GetHoverPosition(BallView ball, BottleView bottle)
        {
            return bottle.MouthPosition + Vector3.up * (ball.Radius + settings.HoverClearance * distanceScale);
        }

        private static Vector3 SlotStep(BottleView bottle) => bottle.GetSlotPosition(1) - bottle.GetSlotPosition(0);

        private float FallDuration(float distance)
        {
            return Mathf.Max(0.05f, settings.FallBaseDuration * Mathf.Sqrt(Mathf.Max(0f, distance) / (settings.FallReferenceDistance * distanceScale)));
        }

        // Straight move to the target with a brief stretch and no overshoot (selection shouldn't bounce).
        private void AppendLift(Sequence seq, BallView ball, Vector3 target)
        {
            float start = seq.Duration(false);
            float duration = settings.LiftDuration;
            float stretchTime = duration * 0.4f;

            seq.Append(ball.transform.DOMove(target, duration).SetEase(settings.LiftEase));
            seq.Join(ball.DOSquash(settings.LiftStretch, stretchTime).SetEase(Ease.OutQuad));
            seq.Insert(start + stretchTime, ball.DOSquash(1f, duration - stretchTime).SetEase(Ease.OutSine));
        }

        // One continuous tween along the flight path: position plus a vertical stretch that follows vertical speed.
        private void AppendFlight(Sequence seq, BallView ball, FlightPath path)
        {
            Transform t = ball.transform;
            float z = t.position.z;
            float maxStretch = settings.FallStretch;
            float referenceSpeed = Mathf.Max(path.SpeedAt(path.Duration), 0.001f);

            seq.Append(DOTween.To(() => 0f, time =>
            {
                path.Evaluate(time, out float x, out float y);
                path.Evaluate(time - StretchProbe, out _, out float previousY);
                t.position = new Vector3(x, y, z);

                float verticalSpeed = Mathf.Abs(y - previousY) / StretchProbe;
                ball.ApplySquash(1f + (maxStretch - 1f) * Mathf.Clamp01(verticalSpeed / referenceSpeed));
            }, path.Duration, path.Duration).SetEase(Ease.Linear));
        }

        /// <summary>Straight fall to the slot, then impact and settle. Returns the impact time.</summary>
        private float AppendFallAndSettle(Sequence seq, BallView ball, BallView ballBelow, float startY, Vector3 slot, bool pinned)
        {
            float fallDuration = FallDuration(startY - slot.y);
            seq.Append(ball.transform.DOMove(slot, fallDuration).SetEase(settings.FallEase));
            seq.Join(ball.DOSquash(settings.FallStretch, fallDuration).SetEase(settings.FallEase));
            return AppendImpactAndSettle(seq, ball, ballBelow, slot, pinned);
        }

        /// <summary>
        /// Stages C and E, starting at the current end of <paramref name="seq"/> (the impact). A pinned ball is about
        /// to be landed on by another group ball, so it skips the rebound hop and settles in place.
        /// </summary>
        private float AppendImpactAndSettle(Sequence seq, BallView ball, BallView ballBelow, Vector3 slot, bool pinned)
        {
            Transform t = ball.transform;
            float impactTime = seq.Duration(false);

            // Stage C - impact: squash around the contact point. If resting on a ball, follow its compression
            // so there's no visible gap between the two.
            float contactDip = ballBelow != null
                ? ballBelow.Radius * 2f * (1f - settings.ReactionSquash) * settings.ContactFollow
                : 0f;
            seq.Append(ball.DOSquash(settings.ImpactSquash, settings.ImpactDuration).SetEase(Ease.OutQuad));
            seq.Join(t.DOMoveY(slot.y - contactDip, settings.ImpactDuration).SetEase(Ease.OutQuad));

            if (pinned)
            {
                seq.Append(t.DOMoveY(slot.y, settings.ReboundDuration).SetEase(Ease.OutQuad));
                seq.Join(ball.DOSquash(1f, settings.ReboundDuration).SetEase(Ease.OutQuad));
            }
            else
            {
                // Stage C/E - rebound: overshoot into a stretch with a small hop, then fall back.
                seq.Append(t.DOMoveY(slot.y + settings.ReboundHeight * distanceScale, settings.ReboundDuration).SetEase(Ease.OutQuad));
                seq.Join(ball.DOSquash(settings.ReboundStretch, settings.ReboundDuration).SetEase(Ease.OutQuad));
                seq.Append(t.DOMoveY(slot.y, settings.SettleFallDuration).SetEase(Ease.InQuad));
                seq.Join(ball.DOSquash(1f, settings.SettleFallDuration).SetEase(Ease.InOutSine));
            }

            // Stage E - small secondary squash, damped recovery to exactly 1.
            seq.Append(ball.DOSquash(settings.SettleSquash, settings.SettleSquashDuration).SetEase(Ease.OutQuad));
            seq.Append(ball.DOSquash(1f, settings.RecoverDuration).SetEase(settings.RecoverEase));

            return impactTime;
        }

        // The landing on a reacting surface: the same impact and settle as AppendImpactAndSettle (stages, durations, eases,
        // squash and rebound height), but its vertical motion is an offset above the slot's live position, so the surface
        // may move the slot meanwhile; the surface is told at the first contact. One follower places the ball from both
        // for the whole landing (also through the squash-only stages); the surface may re-apply the same placement right
        // after it moves the slot, so the ball never lags a frame behind it.
        private void LandOnSurface(Sequence seq, BallView ball, ILandingSurface surface, BottleView bottle, int slotIndex, bool pinned)
        {
            Transform t = ball.transform;
            float impactTime = seq.Duration(false);
            float offset = 0f;
            void Place()
            {
                Vector3 slot = bottle.GetSlotPosition(slotIndex);
                t.position = new Vector3(slot.x, slot.y + offset, t.position.z);
            }
            Tween Offset(float to, float duration) => DOTween.To(() => offset, v => { offset = v; Place(); }, to, duration);

            bool landing = true;
            seq.InsertCallback(impactTime, () => surface.OnBallContact(ball, () =>
            {
                if (landing && ball.IsMoving) Place();
            }));
            seq.Append(ball.DOSquash(settings.ImpactSquash, settings.ImpactDuration).SetEase(Ease.OutQuad));
            seq.Join(Offset(0f, settings.ImpactDuration).SetEase(Ease.OutQuad));
            if (pinned)
            {
                seq.Append(Offset(0f, settings.ReboundDuration).SetEase(Ease.OutQuad));
                seq.Join(ball.DOSquash(1f, settings.ReboundDuration).SetEase(Ease.OutQuad));
            }
            else
            {
                seq.Append(Offset(settings.ReboundHeight * distanceScale, settings.ReboundDuration).SetEase(Ease.OutQuad));
                seq.Join(ball.DOSquash(settings.ReboundStretch, settings.ReboundDuration).SetEase(Ease.OutQuad));
                seq.Append(Offset(0f, settings.SettleFallDuration).SetEase(Ease.InQuad));
                seq.Join(ball.DOSquash(1f, settings.SettleFallDuration).SetEase(Ease.InOutSine));
            }
            seq.Append(ball.DOSquash(settings.SettleSquash, settings.SettleSquashDuration).SetEase(Ease.OutQuad));
            seq.Append(ball.DOSquash(1f, settings.RecoverDuration).SetEase(settings.RecoverEase));
            seq.Insert(impactTime, DOTween.To(() => 0f, _ => Place(), 1f, seq.Duration(false) - impactTime).SetEase(Ease.Linear));
            seq.OnKill(() => landing = false);
        }

        // Stage D is started at the moment of impact (not pre-scheduled), so overlapping landings in a group
        // each get their reaction instead of cancelling each other's pending reactions. If the motion is
        // cancelled before impact, no reaction plays.
        private void InsertStackReaction(Sequence seq, IReadOnlyList<BallView> stack, int landedSlot, float impactTime)
        {
            if (landedSlot <= 0 || settings.ReactionMaxDepth <= 0) return;
            seq.InsertCallback(Mathf.Max(0f, impactTime + settings.ReactionDelay), () => PlayStackReaction(stack, landedSlot));
        }

        // Each ball below the impact squashes and recovers, weaker and slightly later the further down it is.
        // Balls that are still moving ignore the reaction (BallView.PlayReaction). The bottle never moves.
        private void PlayStackReaction(IReadOnlyList<BallView> stack, int landedSlot)
        {
            for (int depth = 0; depth < settings.ReactionMaxDepth; depth++)
            {
                int index = landedSlot - 1 - depth;
                if (index < 0) break;

                BallView ball = stack[index];
                float strength = GroupTransferSchedule.ReactionStrength(depth, settings.ReactionFalloff);
                float squash = 1f - (1f - settings.ReactionSquash) * strength;

                Sequence reaction = DOTween.Sequence();
                if (depth > 0) reaction.AppendInterval(depth * settings.ReactionPropagationDelay);
                reaction.Append(ball.DOSquash(squash, settings.ReactionSquashDuration).SetEase(Ease.OutQuad));
                reaction.Append(ball.DOSquash(1f, settings.ReactionRecoverDuration).SetEase(settings.ReactionRecoverEase));

                ball.PlayReaction(reaction);
            }
        }

        private static void PlayLandSound() => AudioManager.Play(SoundEffect.BallLand);

        private static BallView RestingBallBelow(IReadOnlyList<BallView> stack, int slotIndex)
        {
            return slotIndex > 0 ? stack[slotIndex - 1] : null;
        }

        private static int IndexOf(IReadOnlyList<BallView> stack, BallView ball)
        {
            for (int i = 0; i < stack.Count; i++)
            {
                if (stack[i] == ball) return i;
            }
            throw new ArgumentException("Ball is not part of the given stack.", nameof(ball));
        }

        // Fires the callback once every participating ball's motion has completed naturally.
        private sealed class Completion
        {
            private readonly Action done;
            private int pending;

            public readonly Action Signal;

            public Completion(int count, Action done)
            {
                pending = count;
                this.done = done;
                Signal = HandleSignal;
            }

            private void HandleSignal()
            {
                if (--pending == 0) done?.Invoke();
            }
        }
    }
}
