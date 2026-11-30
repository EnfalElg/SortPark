using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// The board's Curtain Bottles on screen (<see cref="Curtain"/>): puts a curtain (<see cref="CurtainBottleView"/>) in
    /// front of each curtain bottle, and opens it once the move that completed its color has landed
    /// (<see cref="IMoveFollowUp.TryPlayAfterLanding"/>), so an opening never interrupts a pour; input waits until it
    /// is done. Curtains the level's start already satisfies show open from the beginning.
    ///
    /// Never decides anything: the model opens curtains as part of the move (<see cref="Board.OpenSatisfiedCurtains"/>).
    /// Undo never closes one (the model doesn't), and a resync (restart, snapshot restore) shows each as the model has it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CurtainsView : MonoBehaviour, IMoveFollowUp
    {
        [SerializeField] private CurtainSettings settings;
        [Tooltip("The curtain put in front of each Curtain Bottle. Built by Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle.")]
        [SerializeField] private CurtainBottleView curtainPrefab;

        private readonly List<CurtainBottleView> curtains = new List<CurtainBottleView>();
        private TransferController transfers;
        private int generation; // a resync drops openings still running

        public CurtainSettings Settings => settings;
        public IReadOnlyList<CurtainBottleView> Curtains => curtains;

        /// <summary>The closed curtain's footprint at <paramref name="unit"/> (board scale 1), for the level layout.</summary>
        public CurtainFootprint? Footprint(BoardMetrics unit) => settings != null ? settings.Footprint(unit) : (CurtainFootprint?)null;

        /// <summary>Puts a curtain in front of every curtain bottle of <paramref name="board"/> and follows <paramref name="transfers"/>.</summary>
        public void Build(Board board, BoardView boardView, TransferController transfers)
        {
            if (boardView == null) throw new ArgumentNullException(nameof(boardView));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
            if (curtainPrefab == null)
            {
                Debug.LogError($"{name}: no curtain prefab. Run Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle.", this);
                return;
            }

            foreach (Curtain model in board.Curtains)
            {
                BottleView host = boardView.GetBottleView(model.Bottle.Id);
                if (host == null) continue;
                CurtainBottleView view = Instantiate(curtainPrefab);
                view.name = $"Curtain ({model.TargetColorId})";
                view.Bind(model, host, boardView.GetBallView);
                curtains.Add(view);
            }
            transfers.Resynced += SnapToModel;
        }

        private void OnDestroy()
        {
            if (transfers != null) transfers.Resynced -= SnapToModel;
        }

        /// <summary>Every curtain as the model has it, at once.</summary>
        public void SnapToModel()
        {
            generation++;
            foreach (CurtainBottleView curtain in curtains)
                curtain.SnapToModel();
        }

        public void OnModelChanged(MoveFootprint involved) { } // curtains only ever open, after the move has landed

        public bool TryPlayAfterLanding(MoveFootprint involved, Action done)
        {
            var opening = new List<CurtainBottleView>();
            foreach (CurtainBottleView curtain in curtains)
            {
                // Only the curtains this move opened (they are in its footprint); another move's open after its own landing.
                if (curtain.Model.IsOpen && curtain.ShowsClosed && (involved == null || involved.Contains(curtain.Model.Bottle))) opening.Add(curtain);
            }
            if (opening.Count == 0) return false;

            int playing = generation;
            int pending = opening.Count;
            foreach (CurtainBottleView curtain in opening)
            {
                curtain.PlayOpen(() =>
                {
                    if (playing == generation && --pending == 0) done?.Invoke();
                });
            }
            return true;
        }
    }
}
