using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The board's Locked Cabinets and Key Balls on screen: builds one <see cref="LockedCabinetView"/> per cabinet in
    /// front of its hidden bottles, gives every Key Ball its variant's key, and plays key activations
    /// (<see cref="IKeyActivationPresenter"/>): the bubble bursts (<see cref="KeyBallView"/>), the key flies to its
    /// cabinet's lock (<see cref="KeyFlight"/>), and the cabinet opens (<see cref="LockedCabinetView.PlayUnlock"/>).
    /// Several activations from one move follow each other: the next bubble bursts when the previous key reaches its lock.
    ///
    /// Never decides anything: the model already consumed the keys and unlocked the cabinets. A resync
    /// (<see cref="SnapToModel"/>: restart, snapshot restore) stops every effect at once and shows each cabinet as the
    /// model has it; a generation counter makes callbacks of the stopped effects harmless.
    ///
    /// Each cabinet view is attached to its first bottle (offset by that bottle's place in the cabinet), so it follows
    /// every layout move and rescale of the group, like the Color Reader follows its bottle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LockedCabinetsView : MonoBehaviour, IKeyActivationPresenter
    {
        [Header("Prefab and art")]
        [SerializeField] private LockedCabinetView cabinetPrefab;
        [SerializeField] private LockedCabinetArt art;
        [SerializeField] private CabinetLayoutSettings layout;
        [Tooltip("Material of the flying key and the fragments (the board sprites' material).")]
        [SerializeField] private Material spriteMaterial;

        [Header("Animation")]
        [SerializeField] private KeyBubbleBurstSettings bubbleBurst;
        [SerializeField] private KeyFlightSettings keyFlight;
        [SerializeField] private LockBreakSettings lockBreak;
        [SerializeField] private CabinetDoorSettings door;
        [SerializeField] private CabinetFragmentSettings fragments;

        private readonly Dictionary<string, LockedCabinetView> views = new Dictionary<string, LockedCabinetView>(StringComparer.Ordinal);
        private readonly List<KeyFlight> flights = new List<KeyFlight>();
        private Board board;
        private BoardView boardView;
        private BoardMetrics unitMetrics;
        private FragmentBurst effects;
        private int generation;
        private int running;

        public CabinetLayoutSettings Layout => layout;
        public IReadOnlyDictionary<string, LockedCabinetView> Views => views;

        /// <summary>Droplets, lock pieces and cabinet fragments.</summary>
        public FragmentBurst Effects => effects;

        public IReadOnlyList<KeyFlight> Flights => flights;

        /// <summary>A key activation is still playing (burst, flight or door; fragments may outlast it).</summary>
        public bool IsPlaying => running > 0;

        /// <summary>
        /// Builds the cabinets of <paramref name="board"/> in front of their bottles (already built by
        /// <paramref name="boardView"/>) and shows every Key Ball's key. <paramref name="unit"/> is the board metrics
        /// at scale 1.
        /// </summary>
        public void Build(Board board, BoardView boardView, BoardMetrics unit)
        {
            this.board = board ?? throw new ArgumentNullException(nameof(board));
            this.boardView = boardView ? boardView : throw new ArgumentNullException(nameof(boardView));
            unitMetrics = unit;

            if (effects == null)
            {
                effects = new GameObject("CabinetEffects").AddComponent<FragmentBurst>();
                effects.transform.SetParent(transform, false);
            }

            foreach (Bottle bottle in board.Bottles)
            {
                for (int i = 0; i < bottle.Count; i++)
                {
                    Ball ball = bottle.GetBall(i);
                    if (ball.IsKey) ShowKey(ball);
                }
            }

            if (board.Cabinets.Count == 0) return;
            if (cabinetPrefab == null || art == null || layout == null)
            {
                Debug.LogError($"{name}: the level has Locked Cabinets but the cabinet prefab, art or layout is missing. " +
                               "Run Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.", this);
                return;
            }

            foreach (Cabinet cabinet in board.Cabinets)
            {
                LockedCabinetView view = Instantiate(cabinetPrefab);
                view.name = $"Cabinet '{cabinet.Id}' ({cabinet.LockVariant})";
                view.Setup(cabinet, layout, art);
                views.Add(cabinet.Id, view);
                BottleView anchor = boardView.GetBottleView(cabinet.BottleIds[0]);
                if (anchor == null) continue;
                anchor.Configured += _ => Fit(view);
                Fit(view);
            }
            SnapToModel();
        }

        public bool TryGetView(string cabinetId, out LockedCabinetView view) => views.TryGetValue(cabinetId, out view);

        public void Play(IReadOnlyList<KeyActivation> activations, Action onOpened)
        {
            if (activations == null || activations.Count == 0)
            {
                onOpened?.Invoke();
                return;
            }

            int current = generation;
            int pending = activations.Count;
            running++;

            void Opened()
            {
                if (current != generation) return;
                if (--pending > 0) return;
                running--;
                onOpened?.Invoke();
            }

            void Start(int index)
            {
                if (current != generation) return;
                KeyActivation activation = activations[index];
                Action next = index + 1 < activations.Count ? () => Start(index + 1) : (Action)null;
                PlayOne(activation, current, Opened, next);
            }

            Start(0);
        }

        /// <summary>
        /// Shows everything as the model has it, at once: stops bursts, flights, openings and fragments (their
        /// callbacks never run), cabinets closed or gone, Key Balls intact where they are still on the board.
        /// </summary>
        public void SnapToModel()
        {
            generation++;
            running = 0;
            if (effects != null) effects.StopAll();
            foreach (KeyFlight flight in flights) flight.Stop();
            if (board == null) return;

            foreach (LockedCabinetView view in views.Values)
            {
                if (view.Cabinet.IsUnlocked) view.ShowOpenedImmediate();
                else view.ShowLockedImmediate();
            }
            foreach (Bottle bottle in board.Bottles)
            {
                for (int i = 0; i < bottle.Count; i++)
                {
                    Ball ball = bottle.GetBall(i);
                    if (!ball.IsKey) continue;
                    BallView ballView = boardView.GetBallView(ball);
                    if (ballView != null && ballView.TryGetComponent(out KeyBallView key)) key.ResetVisual();
                }
            }
        }

        private void PlayOne(KeyActivation activation, int current, Action opened, Action next)
        {
            BallView ballView = boardView.GetBallView(activation.Key);
            KeyBallView key = ballView != null ? ballView.GetComponent<KeyBallView>() : null;
            if (key == null || !views.TryGetValue(activation.CabinetId, out LockedCabinetView cabinet))
            {
                // Nothing to show (missing view): the model is already right, so just show the result.
                if (ballView != null) ballView.gameObject.SetActive(false);
                if (views.TryGetValue(activation.CabinetId, out LockedCabinetView gone)) gone.ShowOpenedImmediate();
                opened();
                next?.Invoke();
                return;
            }

            float scale = boardView.Metrics.Scale;
            key.PlayBurst(bubbleBurst, effects, scale, released =>
            {
                if (current != generation) return;
                RentFlight().Fly(released, cabinet.LockPosition, cabinet.LockHeight, boardView.Metrics.BallDiameter, keyFlight, spriteMaterial,
                    onImpact: () =>
                    {
                        if (current != generation) return;
                        cabinet.PlayUnlock(lockBreak, door, fragments, effects, spriteMaterial, opened, null);
                        next?.Invoke();
                    },
                    onDone: null);
            },
            () => ballView.gameObject.SetActive(false));
        }

        private void ShowKey(Ball ball)
        {
            BallView ballView = boardView.GetBallView(ball);
            if (ballView == null) return;
            if (!ballView.TryGetComponent(out KeyBallView key))
            {
                Debug.LogError($"{name}: ball {ball} has no KeyBallView. Assign the KeyBall prefab to the BoardView " +
                               "(Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet).", ballView);
                return;
            }
            if (art != null && art.TryGetVariant(ball.KeyVariant, out LockedCabinetArt.Variant variant)) key.ShowKey(variant.key);
            else Debug.LogError($"{name}: no artwork for key variant '{ball.KeyVariant}'.", this);
        }

        // Sizes a cabinet for the current board scale and places it so its bottles sit where the layout put them.
        private void Fit(LockedCabinetView view)
        {
            Cabinet cabinet = view.Cabinet;
            BottleView anchor = boardView.GetBottleView(cabinet.BottleIds[0]);
            if (anchor == null) return;

            BoardMetrics metrics = boardView.Metrics;
            CabinetPlacement placement = CabinetLayout.Compute(cabinet.BottleIds.Count, layout.Rules, unitMetrics);
            view.transform.SetParent(anchor.transform, false);
            view.transform.localRotation = Quaternion.identity;
            view.transform.localScale = Vector3.one;
            view.transform.localPosition = new Vector3(-placement.BottleOffsetsX[0], -placement.BottleOffsetY, 0f) * metrics.Scale;
            view.Fit(placement, metrics);
        }

        private KeyFlight RentFlight()
        {
            foreach (KeyFlight flight in flights)
                if (!flight.IsFlying) return flight;

            var go = new GameObject("FlyingKey", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            KeyFlight created = go.AddComponent<KeyFlight>();
            go.SetActive(false);
            flights.Add(created);
            return created;
        }
    }
}
