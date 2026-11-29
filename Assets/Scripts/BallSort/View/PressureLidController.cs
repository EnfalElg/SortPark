using System;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The controlled bottle's lid in a Pressure Button assembly: the existing SlidingLid prefab (as is) mounted on the
    /// long tube's mouth at a fixed place in the assembly, so it scales with the assembly and never moves on its own.
    /// Opens the lid while its button is active, and never closes it on a ball: a committed move into or out of the
    /// bottle holds it open until its balls have landed, and an Undo taking balls out waits for it to open
    /// (<see cref="IBottleMouthGate"/> of the controlled bottle, like the Color Reader).
    ///
    /// Never decides anything: the bottle is playable or blocked by <see cref="PressureButtonRule"/>, whatever the lid
    /// shows. A completed bottle keeps its lid closed (the lid is its cap; the completion light still plays), pressed or
    /// not. A resync (restart, snapshot restore) snaps the lid at once.
    ///
    /// Hierarchy (inside the PressureButtonAssembly prefab, built by Tools ▸ Ball Sort ▸ Rebuild Pressure Button):
    ///   ControlledLid - this; at the center of the long tube's mouth
    ///   └─ SlidingLid - the SlidingLid prefab, unmodified (fitted to the rim once by its SlidingLidMount)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PressureLidController : MonoBehaviour, IBottleMouthGate
    {
        [SerializeField] private SlidingLidAnimator lid;

        [Tooltip("How far the lid must be open (0..1) before balls leave through it during an Undo.")]
        [Range(0.3f, 1f)] [SerializeField] private float exitOpenness = 0.85f;

        private SlidingLidLight lidLight;
        private TransferController transfers;
        private bool active;
        private int passing;   // committed moves whose balls are entering or leaving right now
        private int exitHolds; // Undo exits waiting for / passing through the lid
        private Action exitReady;
        private Action opened;

        public BottleView Host { get; private set; }
        public SlidingLidAnimator Lid => lid;
        public SlidingLidLight Light => lidLight;

        /// <summary>The button is active (pressed and its light on).</summary>
        public bool IsActive => active;

        /// <summary>Whether the lid should be open now: active and not completed, or balls passing through it.</summary>
        public bool WantsOpen => (active && !Host.Bottle.IsCompleted) || passing > 0 || exitHolds > 0;

        public bool IsHoldingForBalls => passing > 0 || exitHolds > 0;

        private void Awake()
        {
            if (lid != null) lidLight = lid.GetComponentInChildren<SlidingLidLight>(true);
        }

        private void OnDestroy() => Unbind();

        /// <summary>Becomes <paramref name="host"/>'s (the controlled bottle's) own lid and follows <paramref name="transfers"/>.</summary>
        public void Bind(BottleView host, TransferController transfers, Color lightColor)
        {
            if (Host != null)
            {
                Debug.LogError($"{name}: PressureLidController is already bound.", this);
                return;
            }
            if (lid == null)
            {
                Debug.LogError($"{name}: needs its SlidingLid. Run Tools ▸ Ball Sort ▸ Rebuild Pressure Button.", this);
                return;
            }

            Host = host ? host : throw new ArgumentNullException(nameof(host));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
            if (lidLight != null) lidLight.SetColor(lightColor);

            host.AttachMouthGate(this);
            lid.OpennessChanged += HandleLidMoved;
            transfers.TransferStarted += HandleTransferStarted;
            transfers.TransferCompleted += HandleTransferCompleted;
            transfers.Resynced += HandleResynced;
        }

        private void Unbind()
        {
            if (Host != null) Host.DetachMouthGate(this);
            if (lid != null) lid.OpennessChanged -= HandleLidMoved;
            if (transfers == null) return;
            transfers.TransferStarted -= HandleTransferStarted;
            transfers.TransferCompleted -= HandleTransferCompleted;
            transfers.Resynced -= HandleResynced;
            transfers = null;
        }

        /// <summary>
        /// The button became active or inactive. Opening calls <paramref name="onOpened"/> once the lid is open (at once
        /// if it stays closed because the bottle is completed); closing waits for balls still passing through.
        /// </summary>
        public void SetActive(bool value, Action onOpened = null)
        {
            active = value;
            opened = onOpened;
            Refresh();
        }

        /// <summary>Shows the model at once (level load, resync): open exactly when active and not completed.</summary>
        public void SnapActive(bool value)
        {
            active = value;
            passing = exitHolds = 0;
            exitReady = opened = null;
            if (WantsOpen) lid.SetOpenInstant();
            else lid.SetClosedInstant();
        }

        /// <summary>Re-applies the rule for the lid (e.g. an Undo took the completion back).</summary>
        public void Refresh()
        {
            if (WantsOpen)
            {
                lid.Open(FireOpened);
            }
            else
            {
                lid.Close();
                FireOpened(); // stays closed (completed): nothing to wait for
            }
        }

        private void FireOpened()
        {
            Action callback = opened;
            opened = null;
            callback?.Invoke();
        }

        public void OpenForExit(Action ready)
        {
            exitHolds++;
            exitReady += ready;
            Refresh();
            HandleLidMoved(lid.Openness); // already open enough: go at once
        }

        public void EndExit()
        {
            if (exitHolds == 0) return;
            exitHolds--;
            if (exitHolds == 0) exitReady = null;
            Refresh();
        }

        private void HandleLidMoved(float openness)
        {
            if (exitReady == null || openness < exitOpenness) return;
            Action ready = exitReady;
            exitReady = null;
            ready();
        }

        // Raised before the button reacts to the same move, so a ball poured in or out keeps the lid open throughout.
        private void HandleTransferStarted(Bottle source, Bottle destination)
        {
            if (source != Host.Bottle && destination != Host.Bottle) return;
            passing++;
            Refresh();
        }

        private void HandleTransferCompleted(Bottle source, Bottle destination)
        {
            if ((source != Host.Bottle && destination != Host.Bottle) || passing == 0) return;
            passing--;
            Refresh();
        }

        private void HandleResynced()
        {
            passing = exitHolds = 0;
            exitReady = opened = null;
        }
    }
}
