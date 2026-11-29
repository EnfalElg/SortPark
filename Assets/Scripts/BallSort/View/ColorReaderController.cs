using System;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Presents one Color Reader bottle: opens its sliding lid (light in the required color) while the reader is
    /// relevant to what the player is doing, and highlights the indicator. Never decides whether a move is allowed:
    /// that is <see cref="ColorReaderRule"/> (input only, required color), so an open lid never lets a wrong color in.
    ///
    /// The lid is open while any of these holds:
    ///   - the selected source's top color is the required color (and this bottle isn't completed);
    ///   - a committed move is pouring into this bottle: it stays open until the balls have landed;
    ///   - an Undo takes balls back out (<see cref="IBottleMouthGate"/>): the balls wait until the lid is open
    ///     enough, and it closes once the undo has landed.
    /// Driven by <see cref="TransferController"/> notifications (no polling). A resync (restart, snapshot restore)
    /// closes it at once.
    ///
    /// The reader is the bottle's own lid, so a completed reader stays closed and never gets the completion cap.
    ///
    /// Hierarchy (ColorReader prefab, built by Tools ▸ Ball Sort ▸ Rebuild Color Reader):
    ///   ColorReader   - this component; parented to the bottle root at its origin by <see cref="Bind"/>
    ///   ├─ SlidingLid - the SlidingLid prefab, unmodified (lid, mask, light); fitted with its own SlidingLidMount
    ///   └─ Indicator  - <see cref="ColorReaderIndicator"/>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ColorReaderController : MonoBehaviour, IBottleMouthGate
    {
        [SerializeField] private SlidingLidAnimator lid;
        [SerializeField] private ColorReaderIndicator indicator;

        [Tooltip("How far the lid must be open (0..1) before balls leave through it during an Undo.")]
        [Range(0.3f, 1f)] [SerializeField] private float exitOpenness = 0.85f;

        private SlidingLidMount mount;
        private SlidingLidLight lidLight;
        private TransferController transfers;
        private bool recognizesSelection;
        private bool receivingPour;
        private int exitHolds;
        private Action exitReady;

        public ColorReader Reader { get; private set; }
        public BottleView Host { get; private set; }
        public SlidingLidAnimator Lid => lid;
        public SlidingLidLight Light => lidLight;
        public ColorReaderIndicator Indicator => indicator;

        /// <summary>The color the light and the indicator glow use (the required color's palette tint).</summary>
        public Color LightColor { get; private set; } = Color.white;

        /// <summary>Whether the presentation wants the lid open right now (the lid may still be sliding).</summary>
        public bool WantsOpen => recognizesSelection || receivingPour || exitHolds > 0;

        /// <summary>Balls are waiting to leave or leaving through the lid (Undo).</summary>
        public bool IsHoldingForExit => exitHolds > 0;

        private void Awake()
        {
            if (lid == null) return;
            mount = lid.GetComponent<SlidingLidMount>();
            lidLight = lid.GetComponentInChildren<SlidingLidLight>(true);
        }

        private void OnDestroy() => Unbind();

        /// <summary>
        /// Attaches this reader to <paramref name="host"/> (which must hold the reader's bottle) as the bottle's own
        /// lid, shows <paramref name="color"/> (the required color's definition) in the indicator and the light, and
        /// starts following <paramref name="transfers"/>. Call once.
        /// </summary>
        public void Bind(ColorReader reader, BottleView host, BallColorDefinition color, TransferController transfers)
        {
            if (Reader != null)
            {
                Debug.LogError($"{name}: ColorReaderController is already bound.", this);
                return;
            }
            if (lid == null || mount == null || indicator == null)
            {
                Debug.LogError($"{name}: the Color Reader needs its SlidingLid (with SlidingLidMount) and Indicator. " +
                               "Run Tools ▸ Ball Sort ▸ Rebuild Color Reader.", this);
                return;
            }

            Reader = reader ?? throw new ArgumentNullException(nameof(reader));
            Host = host ? host : throw new ArgumentNullException(nameof(host));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
            if (color == null) throw new ArgumentNullException(nameof(color));
            if (host.Bottle == null || host.Bottle.Id != reader.BottleId)
                throw new ArgumentException($"BottleView does not show bottle '{reader.BottleId}'.", nameof(host));

            transform.SetParent(host.transform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            LightColor = color.Tint;
            if (lidLight != null) lidLight.SetColor(LightColor);
            indicator.Show(color.Sprite, LightColor);
            Fit(host);

            host.AttachMouthGate(this);
            host.Configured += Fit;
            lid.OpennessChanged += HandleLidMoved;
            transfers.SelectionChanged += HandleSelectionChanged;
            transfers.TransferStarted += HandleTransferStarted;
            transfers.TransferCompleted += HandleTransferCompleted;
            transfers.Resynced += HandleResynced;

            HandleResynced();
        }

        private void Unbind()
        {
            if (Host != null)
            {
                Host.Configured -= Fit;
                Host.DetachMouthGate(this);
            }
            if (lid != null) lid.OpennessChanged -= HandleLidMoved;
            if (transfers == null) return;
            transfers.SelectionChanged -= HandleSelectionChanged;
            transfers.TransferStarted -= HandleTransferStarted;
            transfers.TransferCompleted -= HandleTransferCompleted;
            transfers.Resynced -= HandleResynced;
            transfers = null;
        }

        // Lid and indicator are sized from the bottle (mouth and width), so they follow every board rescale.
        private void Fit(BottleView host)
        {
            Vector3 mouth = transform.InverseTransformPoint(host.MouthPosition);
            mount.Fit(mouth, host.Width);
            indicator.Fit(mouth, host.Width);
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

        private void HandleSelectionChanged(Bottle source)
        {
            // A reader is never a source (input only), so only another bottle's selection can open it.
            recognizesSelection = source != null && !Host.Bottle.IsCompleted && Reader.Accepts(source.Top);
            Refresh();
        }

        // Raised before the selection clears, so a pour into this reader keeps the lid open without a flicker.
        private void HandleTransferStarted(Bottle source, Bottle destination)
        {
            if (destination != Host.Bottle) return;
            receivingPour = true;
            Refresh();
        }

        private void HandleTransferCompleted(Bottle source, Bottle destination)
        {
            if (destination != Host.Bottle) return;
            receivingPour = false;
            Refresh();
        }

        private void HandleResynced()
        {
            recognizesSelection = receivingPour = false;
            exitHolds = 0;
            exitReady = null;
            lid.SetClosedInstant();
            indicator.SetActive(false, instant: true);
        }

        private void Refresh()
        {
            if (WantsOpen) lid.Open();
            else lid.Close();
            indicator.SetActive(recognizesSelection || receivingPour);
        }
    }
}
