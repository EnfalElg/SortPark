using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Opens and closes a sliding lid: two halves that retract horizontally into the gold rim. Visual only: which
    /// systems open a lid, and when, is decided elsewhere.
    ///
    /// Both halves follow one openness value (0 = closed, 1 = open), so they always move symmetrically. Positions
    /// are computed from the serialized closed positions, never accumulated, so repeated or interrupted slides
    /// cannot drift. The halves disappear through clipping, not fading: they are masked to the lid opening
    /// (LidMask) and slide out of it.
    ///
    /// Hierarchy (SlidingLid prefab, built by Tools ▸ Ball Sort ▸ Rebuild Sliding Lid):
    ///   SlidingLid  - this component, <see cref="SlidingLidMount"/>, SortingGroup (keeps the mask local to this lid)
    ///   ├─ BackRim  - gold rim, back half (behind the lids)
    ///   ├─ LeftLid  - visible inside the mask
    ///   ├─ RightLid - visible inside the mask
    ///   ├─ FrontRim - gold rim, front half (in front of the lids)
    ///   ├─ LidMask  - SpriteMask filling the opening; its custom range covers only the two lids
    ///   └─ LidLight - optional <see cref="SlidingLidLight"/> beam, driven by <see cref="OpennessChanged"/>
    /// The root is the center of the opening; all distances are in its local units, so any parent scale works.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SlidingLidAnimator : MonoBehaviour
    {
        public enum LidState
        {
            Closed,
            Opening,
            Open,
            Closing
        }

        [SerializeField] private SlidingLidSettings settings;

        [Header("Lids")]
        [SerializeField] private Transform leftLid;
        [SerializeField] private Transform rightLid;

        [Header("Geometry (lid-local units, measured from the artwork by the builder)")]
        [Tooltip("Local positions where the two halves meet exactly at the center.")]
        [SerializeField] private Vector3 leftClosedPosition;
        [SerializeField] private Vector3 rightClosedPosition;
        [Tooltip("Slide distance that hides a half completely behind the rim (it no longer overlaps LidMask).")]
        [Min(0.01f)] [SerializeField] private float hiddenTravel = 1f;

        [Tooltip("State shown when the lid is first enabled.")]
        [SerializeField] private bool startOpen;

        private Sequence sequence;
        private float openness;
        private bool initialized;
        private Action pendingCallback;
        private bool closeSoundPending;

        /// <summary>Raised when an opening slide finishes (not by <see cref="SetOpenInstant"/>).</summary>
        public event Action Opened;

        /// <summary>Raised when a closing slide finishes (not by <see cref="SetClosedInstant"/>).</summary>
        public event Action Closed;

        /// <summary>
        /// Raised every time the halves move, with the new <see cref="Openness"/>: each slide frame and every
        /// instant change. Lets visuals that follow the lid (e.g. <see cref="SlidingLidLight"/>) stay in sync.
        /// </summary>
        public event Action<float> OpennessChanged;

        public LidState State { get; private set; }
        public bool IsOpen => State == LidState.Open;
        public bool IsClosed => State == LidState.Closed;
        public bool IsAnimating => sequence != null;

        /// <summary>0 = closed, 1 = open. Briefly outside 0..1 during anticipation and overshoot.</summary>
        public float Openness => openness;

        /// <summary>Slide distance of each half in lid-local units.</summary>
        public float Travel => hiddenTravel * (settings != null ? settings.Travel : 1f);

        private void Awake() => EnsureInitialized();

        // Pooling: a lid disabled mid-slide is left at the end it was heading to, and the interrupted callback is
        // dropped (a reused lid must not notify its previous user).
        private void OnDisable()
        {
            if (sequence == null) return;
            SetInstant(State == LidState.Opening ? LidState.Open : LidState.Closed);
        }

        private void OnDestroy() => KillSequence();

        /// <summary>
        /// Slides both halves outward until the opening is clear. Interrupts a closing slide from the current
        /// positions. <paramref name="onComplete"/> runs when the lid is fully open (immediately if it already is);
        /// it is dropped if another slide interrupts this one.
        /// </summary>
        public void Open(Action onComplete = null) => SlideTo(LidState.Open, onComplete);

        /// <summary>
        /// Slides both halves inward until they meet at the center. Interrupts an opening slide from the current
        /// positions. <paramref name="onComplete"/> runs when the lid is fully closed (immediately if it already is);
        /// it is dropped if another slide interrupts this one.
        /// </summary>
        public void Close(Action onComplete = null) => SlideTo(LidState.Closed, onComplete);

        /// <summary>Shows the lid fully open without animation, cancelling any slide (its callback is dropped).</summary>
        public void SetOpenInstant() => SetInstant(LidState.Open);

        /// <summary>Shows the lid exactly closed without animation, cancelling any slide (its callback is dropped). Use it to reset a pooled lid.</summary>
        public void SetClosedInstant() => SetInstant(LidState.Closed);

        private void SlideTo(LidState rest, Action onComplete)
        {
            EnsureInitialized();
            LidState moving = rest == LidState.Open ? LidState.Opening : LidState.Closing;

            if (State == rest)
            {
                onComplete?.Invoke();
                return;
            }
            if (State == moving)
            {
                pendingCallback += onComplete;
                return;
            }

            bool fromRest = sequence == null;
            KillSequence();
            pendingCallback = onComplete;
            float target = rest == LidState.Open ? 1f : 0f;

            SlidingLidSettings.Motion motion = settings != null ? (rest == LidState.Open ? settings.Opening : settings.Closing) : null;
            List<SlideStep> steps = motion != null && Application.isPlaying && isActiveAndEnabled
                ? SlidePlan.Build(openness, target, fromRest, motion.Profile)
                : null;
            if (steps == null || steps.Count == 0)
            {
                Finish(rest);
                return;
            }

            Sequence seq = DOTween.Sequence().SetRecyclable(false).SetLink(gameObject);
            foreach (SlideStep step in steps)
            {
                float from = step.From;
                seq.Append(DOTween.To(() => from, ApplyOpenness, step.To, step.Duration).SetEase(motion.EaseFor(step.Kind)));
            }
            seq.OnComplete(() =>
            {
                sequence = null;
                Finish(rest);
            });
            State = moving;
            closeSoundPending = rest == LidState.Closed;
            sequence = seq;
        }

        private void Finish(LidState rest)
        {
            ApplyOpenness(rest == LidState.Open ? 1f : 0f);
            State = rest;

            Action callback = pendingCallback;
            pendingCallback = null;
            callback?.Invoke();
            if (rest == LidState.Open) Opened?.Invoke();
            else Closed?.Invoke();
        }

        private void SetInstant(LidState rest)
        {
            EnsureInitialized();
            KillSequence();
            pendingCallback = null;
            ApplyOpenness(rest == LidState.Open ? 1f : 0f);
            State = rest;
        }

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            if (leftLid == null || rightLid == null)
                Debug.LogError($"{name}: SlidingLidAnimator needs both lid transforms.", this);
            if (settings == null)
                Debug.LogWarning($"{name}: SlidingLidAnimator has no settings; Open/Close will be instant.", this);
            SetInstant(startOpen ? LidState.Open : LidState.Closed);
        }

        private void ApplyOpenness(float value)
        {
            openness = value;
            // The halves meet the first time a closing slide reaches 0 (before any overshoot settles).
            if (closeSoundPending && value <= 0f && State == LidState.Closing)
            {
                closeSoundPending = false;
                AudioManager.Play(SoundEffect.LidClose);
            }
            float offset = value * Travel;
            if (leftLid != null) leftLid.localPosition = leftClosedPosition + Vector3.left * offset;
            if (rightLid != null) rightLid.localPosition = rightClosedPosition + Vector3.right * offset;
            OpennessChanged?.Invoke(value);
        }

        private void KillSequence()
        {
            closeSoundPending = false; // instant changes and interrupted slides make no sound
            if (sequence == null) return;
            sequence.Kill();
            sequence = null;
        }

#if UNITY_EDITOR
        // Re-captures the closed pose after moving the lid halves by hand in the prefab.
        [ContextMenu("Capture Closed Positions From Lids")]
        private void CaptureClosedPositions()
        {
            if (leftLid == null || rightLid == null) return;
            UnityEditor.Undo.RecordObject(this, "Capture Closed Positions");
            leftClosedPosition = leftLid.localPosition;
            rightClosedPosition = rightLid.localPosition;
        }

        [ContextMenu("Open")] private void OpenFromMenu() => Open();
        [ContextMenu("Close")] private void CloseFromMenu() => Close();
#endif
    }
}
