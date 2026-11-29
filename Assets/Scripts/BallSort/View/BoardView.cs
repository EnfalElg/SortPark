using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Spawns bottle and ball views for a <see cref="Board"/>, maps each <see cref="Ball"/> to its <see cref="BallView"/>,
    /// and can resynchronize every visual to the logical state at any time.
    ///
    /// Bottles built from the level are permanent; bottles added at runtime (Extra Bottle) are removed again by
    /// <see cref="RestoreInitialLayout"/>, which also brings back the level's original positions and scale.
    ///
    /// Magazine Bottles use their own prefab (<see cref="MagazineBottleView"/>): one visible ball, the reserve balls
    /// built like any ball but parked hidden inside the magazine. A Pressure Button's bottle uses the assembly prefab
    /// (<see cref="PressureButtonView"/>), which draws the whole mechanism; the bottle it controls uses a glassless
    /// bottle (<see cref="PressureControlledBottleView"/>) standing inside the assembly's long tube.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private BottleView bottlePrefab;
        [SerializeField] private BallView ballPrefab;
        [Tooltip("Key Balls (bubble with a key, KeyBallView). Assigned by Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.")]
        [SerializeField] private BallView keyBallPrefab;
        [Tooltip("Magazine Bottles (BottleView + MagazineBottleView). Assigned by Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle.")]
        [SerializeField] private BottleView magazineBottlePrefab;
        [Tooltip("Pressure Button assemblies (BottleView + PressureButtonView). Assigned by Tools ▸ Ball Sort ▸ Rebuild Pressure Button.")]
        [SerializeField] private BottleView pressureButtonPrefab;
        [Tooltip("Bottles controlled by a Pressure Button (BottleView + PressureControlledBottleView, no glass). Assigned by Tools ▸ Ball Sort ▸ Rebuild Pressure Button.")]
        [SerializeField] private BottleView pressureControlledPrefab;
        [SerializeField] private Transform bottlesRoot;
        [SerializeField] private Transform ballsRoot;

        private readonly List<BottleView> bottleViews = new List<BottleView>();
        private readonly List<Vector3> homePositions = new List<Vector3>(); // JSON-solved anchor per level bottle view
        private readonly Dictionary<Ball, BallView> ballViews = new Dictionary<Ball, BallView>();
        private readonly HashSet<BallView> placed = new HashSet<BallView>();
        private readonly List<MysteryRevealVFX> revealEffects = new List<MysteryRevealVFX>(); // pooled, one per simultaneous reveal
        private readonly Dictionary<Bottle, MagazineBottleView> magazines = new Dictionary<Bottle, MagazineBottleView>();
        private int levelBottleCount;
        private BoardMetrics initialMetrics;

        public IReadOnlyList<BottleView> BottleViews => bottleViews;

        public IReadOnlyCollection<MagazineBottleView> Magazines => magazines.Values;

        /// <summary>
        /// A Magazine Bottle's whole visible footprint at <paramref name="unit"/> (board scale 1), from the magazine
        /// prefab; null when no prefab is assigned.
        /// </summary>
        public MagazineFootprint? GetMagazineFootprint(BoardMetrics unit)
        {
            MagazineBottleView shape = magazineBottlePrefab != null ? magazineBottlePrefab.GetComponent<MagazineBottleView>() : null;
            return shape != null ? shape.Footprint(unit) : (MagazineFootprint?)null;
        }

        /// <summary>
        /// A Pressure Button assembly as one layout element at <paramref name="unit"/> (board scale 1), from the assembly
        /// prefab; null when the Pressure Button prefabs are not assigned.
        /// </summary>
        public PressureButtonFootprint? GetPressureButtonFootprint(BoardMetrics unit)
        {
            PressureButtonView shape = pressureButtonPrefab != null ? pressureButtonPrefab.GetComponent<PressureButtonView>() : null;
            return shape != null && pressureControlledPrefab != null ? shape.Footprint(unit) : (PressureButtonFootprint?)null;
        }

        public bool TryGetMagazine(Bottle bottle, out MagazineBottleView magazine)
        {
            if (bottle != null && bottle.IsMagazine) return magazines.TryGetValue(bottle, out magazine);
            magazine = null;
            return false;
        }

        /// <summary>Element sizes currently applied to every bottle and ball (one shared board scale).</summary>
        public BoardMetrics Metrics { get; private set; }

        /// <summary>
        /// Creates views for every bottle and ball. Each bottle is placed at its solved anchor in
        /// <paramref name="fit"/>; <paramref name="metrics"/> must already be scaled by <see cref="BoardFit.Scale"/>.
        /// </summary>
        public void Build(Board board, BoardFit fit, BoardMetrics metrics, ColorCatalog colors)
        {
            if (bottleViews.Count > 0)
            {
                Debug.LogError($"{name}: Build called twice. Rebuilding levels is not supported yet.", this);
                return;
            }

            foreach (Bottle bottle in board.Bottles)
            {
                if (!fit.TryGetAnchor(bottle.Id, out float x, out float y))
                {
                    Debug.LogError($"{name}: no layout slot for bottle '{bottle.Id}'.", this);
                    continue;
                }

                var home = new Vector3(x, y, 0f);
                BottleView bottleTemplate = bottle.IsMagazine ? magazineBottlePrefab
                    : bottle.IsPressureButton ? pressureButtonPrefab
                    : board.TryGetButtonControlling(bottle, out _) ? pressureControlledPrefab
                    : bottlePrefab;
                if (bottleTemplate == null)
                {
                    Debug.LogError($"{name}: no prefab assigned for bottle '{bottle.Id}' (Magazine Bottle / Pressure Button). " +
                                   "Run Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle / Rebuild Pressure Button.", this);
                    bottleTemplate = bottlePrefab;
                }
                BottleView bottleView = Instantiate(bottleTemplate, home, Quaternion.identity, bottlesRoot);
                bottleView.name = $"Bottle '{bottle.Id}'";
                bottleView.Configure(bottle, metrics);
                bottleViews.Add(bottleView);
                homePositions.Add(home);

                for (int b = 0; b < bottle.Count; b++)
                {
                    Ball ball = bottle.GetBall(b);
                    colors.TryGet(ball.ColorId, out BallColorDefinition appearance);

                    BallView prefab = ball.IsKey && keyBallPrefab != null ? keyBallPrefab : ballPrefab;
                    if (ball.IsKey && keyBallPrefab == null)
                        Debug.LogError($"{name}: the level has Key Balls but no Key Ball prefab is assigned. Run Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.", this);
                    BallView ballView = Instantiate(prefab, ballsRoot);
                    ballView.name = ball.IsKey ? $"Ball #{ball.Id} (key {ball.KeyVariant})" : $"Ball #{ball.Id} ({ball.ColorId})";
                    ballView.Bind(ball, appearance, metrics.BallDiameter);
                    ballViews.Add(ball, ballView);
                }

                if (bottle.IsMagazine && bottleView.TryGetComponent(out MagazineBottleView magazine))
                {
                    bottleView.name = $"Magazine Bottle '{bottle.Id}'";
                    // Before anything is drawn: the mask interaction of a ball must never change once it has rendered.
                    for (int b = 0; b < bottle.Count; b++)
                        GetBallView(bottle.GetBall(b)).ClipOutsideMasks();
                    magazine.Bind(GetBallView);
                    magazines.Add(bottle, magazine);
                }
            }

            levelBottleCount = bottleViews.Count;
            initialMetrics = metrics;
            Metrics = metrics;
            SnapAllToModel();
        }

        /// <summary>A view for a bottle added at runtime (empty), configured with the given metrics.</summary>
        public BottleView AddBottleView(Bottle bottle, Vector3 position, BoardMetrics metrics)
        {
            if (!bottle.IsEmpty) Debug.LogError($"{name}: runtime bottles are expected to be empty.", this);

            BottleView bottleView = Instantiate(bottlePrefab, position, Quaternion.identity, bottlesRoot);
            bottleView.name = $"Bottle '{bottle.Id}' (extra)";
            bottleView.Configure(bottle, metrics);
            bottleView.SetCompletedImmediate(false);
            bottleViews.Add(bottleView);
            return bottleView;
        }

        /// <summary>
        /// Applies one shared board scale to every bottle (sprite, touch area, slots, lid) and ball (diameter), then
        /// places the balls in their slots. Only call while nothing is animating.
        /// </summary>
        public void ApplyMetrics(BoardMetrics metrics)
        {
            Metrics = metrics;
            foreach (BottleView bottleView in bottleViews)
                bottleView.Configure(bottleView.Bottle, metrics);
            foreach (BallView ballView in ballViews.Values)
                ballView.SetDiameter(metrics.BallDiameter);
            SnapAllToModel();
        }

        public BottleView GetBottleView(string bottleId)
        {
            for (int i = 0; i < bottleViews.Count; i++)
            {
                if (bottleViews[i].Bottle.Id == bottleId) return bottleViews[i];
            }
            Debug.LogError($"{name}: no BottleView for bottle '{bottleId}'.", this);
            return null;
        }

        /// <summary>
        /// After an undo restored the model: brings every bottle's state visuals (lids, Magazine Bottles) back in line
        /// with it and returns the bottles whose lid changed. Balls are not touched (the undo animation moves them),
        /// except a ball sinking back into its magazine.
        /// </summary>
        public List<BottleView> SyncBottleStatesAfterUndo()
        {
            var changed = new List<BottleView>();
            for (int i = 0; i < bottleViews.Count; i++)
            {
                if (bottleViews[i].SyncCompletionAfterUndo()) changed.Add(bottleViews[i]);
            }
            foreach (MagazineBottleView magazine in magazines.Values)
                magazine.SyncAfterUndo();
            return changed;
        }

        /// <summary>
        /// Plays the Mystery Ball reveal of <paramref name="ball"/> (already revealed in the model) in its slot, with
        /// the centre sparkle. <paramref name="onComplete"/> fires once the ball rests showing its real color.
        /// </summary>
        public void PlayReveal(Ball ball, Action onComplete)
        {
            BallView view = GetBallView(ball);
            if (view == null)
            {
                onComplete?.Invoke();
                return;
            }

            view.PlayReveal(onComplete);
            MysteryRevealSettings settings = view.RevealSettings;
            if (settings == null || settings.VfxPrefab == null) return;

            MysteryRevealVFX effect = revealEffects.Find(e => e != null && !e.IsPlaying);
            if (effect == null)
            {
                effect = Instantiate(settings.VfxPrefab, transform);
                effect.name = settings.VfxPrefab.name;
                revealEffects.Add(effect);
            }
            effect.Play(view.transform.position, Metrics.BallDiameter, settings);
        }

        /// <summary>Shows every ball's hidden / revealed state from the model at once (undo, snapshot restore).</summary>
        public void SyncBallAppearances()
        {
            foreach (BallView view in ballViews.Values)
            {
                if (view.ShowsHidden != view.Ball.IsHidden) view.ApplyAppearance();
            }
        }

        public BallView GetBallView(Ball ball)
        {
            if (ball != null && ballViews.TryGetValue(ball, out BallView view)) return view;
            Debug.LogError($"{name}: no BallView registered for ball.", this);
            return null;
        }

        /// <summary>
        /// Restart: destroys the views of runtime-added bottles, restores the level's board scale and moves every
        /// bottle back to the anchor it was built at (the level's JSON layout), with root scale 1. The board model
        /// must already be back to the level's bottles. Call <see cref="SnapAllToModel"/> afterwards (resync).
        /// </summary>
        public void RestoreInitialLayout()
        {
            for (int i = bottleViews.Count - 1; i >= levelBottleCount; i--)
            {
                BottleView extra = bottleViews[i];
                bottleViews.RemoveAt(i);
                extra.gameObject.SetActive(false);
                Destroy(extra.gameObject);
            }

            for (int i = 0; i < bottleViews.Count; i++)
            {
                Transform t = bottleViews[i].transform;
                t.position = homePositions[i];
                t.localScale = Vector3.one;
            }
            foreach (BallView ballView in ballViews.Values)
                ballView.transform.localScale = Vector3.one;

            if (!SameScale(Metrics, initialMetrics)) ApplyMetrics(initialMetrics);
        }

        private static bool SameScale(BoardMetrics a, BoardMetrics b) => Mathf.Approximately(a.Scale, b.Scale);

        /// <summary>
        /// Cancels every ball, reveal, lid and magazine animation, places each ball exactly at its logical slot with
        /// scale 1, shows Mystery Balls hidden or revealed as in the model, hides consumed Key Balls and magazine
        /// reserves, and shows lids closed exactly on completed bottles. Safe at any moment (mid-transfer, after a snapshot restore),
        /// because the model is always committed first.
        /// </summary>
        public void SnapAllToModel()
        {
            foreach (MysteryRevealVFX effect in revealEffects)
            {
                if (effect != null) effect.StopAndClear();
            }
            placed.Clear();
            for (int i = 0; i < bottleViews.Count; i++)
            {
                BottleView bottleView = bottleViews[i];
                Bottle bottle = bottleView.Bottle;
                bottleView.SetCompletedImmediate(bottle.IsCompleted);
                for (int b = 0; b < bottle.Count; b++)
                {
                    BallView view = GetBallView(bottle.GetBall(b));
                    placed.Add(view);
                    if (!view.gameObject.activeSelf) view.gameObject.SetActive(true); // a Key Ball back after restart
                    view.SnapTo(bottleView.GetSlotPosition(b));
                }
            }
            // Balls on no bottle are consumed Key Balls: not drawn until a restart puts them back.
            foreach (BallView view in ballViews.Values)
            {
                if (!placed.Contains(view) && view.gameObject.activeSelf) view.gameObject.SetActive(false);
            }
            // Reserve balls hidden, counters and exhausted states as in the model.
            foreach (MagazineBottleView magazine in magazines.Values)
                magazine.SnapToModel();
        }
    }
}
