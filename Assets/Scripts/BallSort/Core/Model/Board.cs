using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// The logical level state: all bottles, id lookups, the single place where moves are committed,
    /// the win condition, and snapshot capture/restore. Empty bottles can be added at runtime (Extra Bottle booster)
    /// and removed again (restart); the set of balls never changes.
    ///
    /// Locked Cabinets and Key Balls: a key that becomes the top ball of its bottle is consumed (taken off the board)
    /// and unlocks its cabinet (<see cref="ActivateExposedKeys"/>). Both are permanent for the attempt and live outside
    /// the snapshots: restoring a snapshot (Undo) keeps every cabinet unlocked and leaves consumed keys out, so the
    /// balls that sat above a consumed key settle one slot lower. Only <see cref="ResetLocksAndKeys"/> (restart) brings
    /// them back.
    ///
    /// Pressure Buttons: each links a button bottle to the bottle it controls (<see cref="IsBlockedByButton"/>). Their
    /// state is simply whether the button holds a ball, so snapshots cover it.
    ///
    /// Curtain Bottles: a bottle behind a closed curtain is covered (<see cref="IsCovered"/>) until an uncovered bottle is
    /// completed in the curtain's color (<see cref="OpenSatisfiedCurtains"/>). Like cabinets, opened curtains live outside
    /// the snapshots (Undo never closes one); <see cref="ResetLocksAndKeys"/> closes them again.
    /// </summary>
    public sealed class Board
    {
        private readonly List<Bottle> bottles;
        private readonly Dictionary<string, Bottle> bottlesById;
        private readonly Dictionary<int, Ball> ballsById;
        private readonly List<Cabinet> cabinets = new List<Cabinet>();
        private readonly Dictionary<string, Cabinet> cabinetsById = new Dictionary<string, Cabinet>(StringComparer.Ordinal);
        private readonly Dictionary<string, Cabinet> cabinetByBottle = new Dictionary<string, Cabinet>(StringComparer.Ordinal);
        private readonly HashSet<int> consumedKeyIds = new HashSet<int>();
        private readonly List<PressureButton> pressureButtons = new List<PressureButton>();
        private readonly Dictionary<string, PressureButton> buttonByControlled = new Dictionary<string, PressureButton>(StringComparer.Ordinal);
        private readonly List<Curtain> curtains = new List<Curtain>();
        private readonly Dictionary<string, Curtain> curtainByBottle = new Dictionary<string, Curtain>(StringComparer.Ordinal);

        public IReadOnlyList<Bottle> Bottles => bottles;

        /// <summary>Every ball of the level, consumed keys included (the set never changes).</summary>
        public int BallCount => ballsById.Count;

        /// <summary>Balls currently in bottles (<see cref="BallCount"/> minus consumed keys).</summary>
        public int BallsInPlay => ballsById.Count - consumedKeyIds.Count;

        public IReadOnlyList<Cabinet> Cabinets => cabinets;

        public IReadOnlyList<PressureButton> PressureButtons => pressureButtons;

        public IReadOnlyList<Curtain> Curtains => curtains;

        /// <summary>Key Balls consumed in this attempt (they stay consumed through Undo).</summary>
        public IReadOnlyCollection<int> ConsumedKeyIds => consumedKeyIds;

        public bool IsSolved
        {
            get
            {
                for (int i = 0; i < bottles.Count; i++)
                {
                    if (!bottles[i].IsSolved) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// The set of balls is fixed for the lifetime of the board; ids must be unique. Every cabinet bottle must be on
        /// the board, and a bottle belongs to at most one cabinet. Every Pressure Button's bottles must be on the board,
        /// and a bottle is controlled by at most one button. Every curtain's bottle must be on the board, behind one curtain.
        /// Curtains start closed (see <see cref="OpenSatisfiedCurtains"/>).
        /// </summary>
        public Board(List<Bottle> bottles, IEnumerable<Cabinet> cabinets = null, IEnumerable<PressureButton> pressureButtons = null,
                     IEnumerable<Curtain> curtains = null)
        {
            this.bottles = bottles ?? throw new ArgumentNullException(nameof(bottles));
            bottlesById = new Dictionary<string, Bottle>(bottles.Count, StringComparer.Ordinal);
            ballsById = new Dictionary<int, Ball>();

            for (int i = 0; i < bottles.Count; i++)
            {
                Bottle bottle = bottles[i];
                if (!bottlesById.TryAdd(bottle.Id, bottle))
                    throw new ArgumentException($"Duplicate bottle id '{bottle.Id}'.", nameof(bottles));

                for (int b = 0; b < bottle.Count; b++)
                {
                    Ball ball = bottle.GetBall(b);
                    if (!ballsById.TryAdd(ball.Id, ball))
                        throw new ArgumentException($"Duplicate ball id {ball.Id}.", nameof(bottles));
                }
            }

            if (pressureButtons != null)
            {
                foreach (PressureButton button in pressureButtons)
                {
                    if (button == null) throw new ArgumentException("Pressure buttons can't contain null.", nameof(pressureButtons));
                    if (!bottlesById.TryGetValue(button.Button.Id, out Bottle b) || b != button.Button ||
                        !bottlesById.TryGetValue(button.Controlled.Id, out Bottle c) || c != button.Controlled)
                        throw new ArgumentException($"Pressure button '{button.Id}' uses a bottle that is not on the board.", nameof(pressureButtons));
                    if (!buttonByControlled.TryAdd(button.Controlled.Id, button))
                        throw new ArgumentException($"Bottle '{button.Controlled.Id}' is controlled by more than one button.", nameof(pressureButtons));
                    this.pressureButtons.Add(button);
                }
            }

            if (curtains != null)
            {
                foreach (Curtain curtain in curtains)
                {
                    if (curtain == null) throw new ArgumentException("Curtains can't contain null.", nameof(curtains));
                    if (!bottlesById.TryGetValue(curtain.Bottle.Id, out Bottle b) || b != curtain.Bottle)
                        throw new ArgumentException($"Curtain bottle '{curtain.Bottle.Id}' is not on the board.", nameof(curtains));
                    if (!curtainByBottle.TryAdd(curtain.Bottle.Id, curtain))
                        throw new ArgumentException($"Bottle '{curtain.Bottle.Id}' has more than one curtain.", nameof(curtains));
                    this.curtains.Add(curtain);
                }
            }

            if (cabinets == null) return;
            foreach (Cabinet cabinet in cabinets)
            {
                if (cabinet == null) throw new ArgumentException("Cabinets can't contain null.", nameof(cabinets));
                if (!cabinetsById.TryAdd(cabinet.Id, cabinet))
                    throw new ArgumentException($"Duplicate cabinet id '{cabinet.Id}'.", nameof(cabinets));
                foreach (string bottleId in cabinet.BottleIds)
                {
                    if (!bottlesById.ContainsKey(bottleId))
                        throw new ArgumentException($"Cabinet '{cabinet.Id}' holds unknown bottle '{bottleId}'.", nameof(cabinets));
                    if (!cabinetByBottle.TryAdd(bottleId, cabinet))
                        throw new ArgumentException($"Bottle '{bottleId}' is in more than one cabinet.", nameof(cabinets));
                }
                this.cabinets.Add(cabinet);
            }
        }

        public bool TryGetCabinet(string id, out Cabinet cabinet)
        {
            if (id != null) return cabinetsById.TryGetValue(id, out cabinet);
            cabinet = null;
            return false;
        }

        /// <summary>The cabinet holding <paramref name="bottle"/>, if any (locked or not).</summary>
        private bool TryGetCabinetOf(Bottle bottle, out Cabinet cabinet)
        {
            if (bottle != null) return cabinetByBottle.TryGetValue(bottle.Id, out cabinet);
            cabinet = null;
            return false;
        }

        /// <summary>The Pressure Button controlling <paramref name="bottle"/>, if any (pressed or not).</summary>
        public bool TryGetButtonControlling(Bottle bottle, out PressureButton button)
        {
            if (bottle != null) return buttonByControlled.TryGetValue(bottle.Id, out button);
            button = null;
            return false;
        }

        /// <summary>The bottle is controlled by a Pressure Button that holds no ball: nothing may enter or leave it.</summary>
        public bool IsBlockedByButton(Bottle bottle) => TryGetButtonControlling(bottle, out PressureButton button) && button.Blocks(bottle);

        /// <summary>The bottle is hidden in a cabinet that is still locked: nothing may enter or leave it.</summary>
        public bool IsLocked(Bottle bottle) => TryGetCabinetOf(bottle, out Cabinet cabinet) && !cabinet.IsUnlocked;

        public bool IsConsumed(int ballId) => consumedKeyIds.Contains(ballId);

        private bool TryGetCurtain(Bottle bottle, out Curtain curtain)
        {
            if (bottle != null) return curtainByBottle.TryGetValue(bottle.Id, out curtain);
            curtain = null;
            return false;
        }

        /// <summary>The bottle is behind a curtain that is still closed: hidden, and nothing may enter or leave it.</summary>
        public bool IsCovered(Bottle bottle) => TryGetCurtain(bottle, out Curtain curtain) && !curtain.IsOpen;

        /// <summary>
        /// Opens every closed curtain whose color has a completed, uncovered bottle of four balls on the board, repeatedly
        /// (a bottle revealed completed opens the curtains of its color in turn). Returns the curtains opened, in order.
        /// Part of the move that completed the bottle (no history entry); also run at level start and after a restart.
        /// </summary>
        public List<Curtain> OpenSatisfiedCurtains()
        {
            var opened = new List<Curtain>();
            bool changed = curtains.Count > 0;
            while (changed)
            {
                changed = false;
                foreach (Curtain curtain in curtains)
                {
                    if (curtain.IsOpen || !IsCompletedInColor(curtain)) continue;
                    curtain.Open();
                    opened.Add(curtain);
                    changed = true;
                }
            }
            return opened;
        }

        private bool IsCompletedInColor(Curtain curtain)
        {
            foreach (Bottle bottle in bottles)
            {
                if (!IsCovered(bottle) && curtain.IsOpenedBy(bottle)) return true;
            }
            return false;
        }

        /// <summary>
        /// Consumes every Key Ball that is the top ball of its bottle, repeatedly (a key right below a consumed one is
        /// exposed in turn), and unlocks each key's cabinet. Returns the activations in order. Part of the move that
        /// exposed them: call before <see cref="RevealAccessibleTops"/>, so a Mystery Ball under a key is revealed too.
        /// </summary>
        public List<KeyActivation> ActivateExposedKeys()
        {
            var activations = new List<KeyActivation>();
            foreach (Bottle bottle in bottles)
            {
                while (bottle.Top != null && bottle.Top.IsKey)
                {
                    int slot = bottle.Count - 1;
                    Ball key = bottle.Pop();
                    consumedKeyIds.Add(key.Id);
                    if (cabinetsById.TryGetValue(key.TargetCabinetId, out Cabinet cabinet)) cabinet.Unlock();
                    activations.Add(new KeyActivation(key, bottle.Id, slot, key.TargetCabinetId));
                }
            }
            return activations;
        }

        /// <summary>
        /// Restart only: relocks every cabinet, closes every curtain and forgets consumed keys, so restoring the level's
        /// initial snapshot puts the keys back (then <see cref="OpenSatisfiedCurtains"/> opens those the start satisfies).
        /// Not used by Undo.
        /// </summary>
        public void ResetLocksAndKeys()
        {
            foreach (Cabinet cabinet in cabinets) cabinet.Relock();
            foreach (Curtain curtain in curtains) curtain.Close();
            consumedKeyIds.Clear();
        }

        public bool TryGetBottle(string id, out Bottle bottle) => bottlesById.TryGetValue(id, out bottle);

        /// <summary>Appends a new empty bottle (runtime only; the level data is untouched).</summary>
        public void AddBottle(Bottle bottle)
        {
            if (bottle == null) throw new ArgumentNullException(nameof(bottle));
            if (!bottle.IsEmpty) throw new ArgumentException("Only empty bottles can be added.", nameof(bottle));
            if (!bottlesById.TryAdd(bottle.Id, bottle)) throw new ArgumentException($"Duplicate bottle id '{bottle.Id}'.", nameof(bottle));
            bottles.Add(bottle);
        }

        /// <summary>Removes an empty bottle added with <see cref="AddBottle"/>.</summary>
        public void RemoveBottle(Bottle bottle)
        {
            if (bottle == null) throw new ArgumentNullException(nameof(bottle));
            if (!bottlesById.TryGetValue(bottle.Id, out Bottle registered) || registered != bottle)
                throw new ArgumentException($"Bottle '{bottle.Id}' is not on this board.", nameof(bottle));
            if (!bottle.IsEmpty) throw new InvalidOperationException($"Bottle '{bottle.Id}' still holds balls.");
            bottles.Remove(bottle);
            bottlesById.Remove(bottle.Id);
        }

        public Bottle GetBottle(string id)
        {
            if (bottlesById.TryGetValue(id, out Bottle bottle)) return bottle;
            throw new KeyNotFoundException($"No bottle with id '{id}'.");
        }

        public bool TryGetBall(int id, out Ball ball) => ballsById.TryGetValue(id, out ball);

        /// <summary>
        /// Commits a move. Callers must validate with an <see cref="ITransferRule"/> first;
        /// this only guards structural invariants.
        /// </summary>
        public Ball MoveTopBall(Bottle source, Bottle destination)
        {
            if (source == destination) throw new InvalidOperationException("Source and destination are the same bottle.");
            if (destination.IsMagazine) throw new InvalidOperationException($"Magazine Bottle '{destination.Id}' is source only.");
            if (destination.IsFull) throw new InvalidOperationException("Destination bottle is full.");

            Ball ball = source.Pop();
            destination.Push(ball);
            return ball;
        }

        /// <summary>
        /// Reveals every hidden Mystery Ball that is the top ball of its bottle (only the top one per bottle; balls
        /// underneath stay hidden). Returns the revealed balls in bottle order. Not a move.
        /// </summary>
        public List<Ball> RevealAccessibleTops()
        {
            var revealed = new List<Ball>();
            foreach (Bottle bottle in bottles)
            {
                Ball top = bottle.Top;
                if (top == null || !top.IsHidden) continue;
                top.SetHidden(false);
                revealed.Add(top);
            }
            return revealed;
        }

        public BoardSnapshot CreateSnapshot() => BoardSnapshot.Capture(this);

        /// <summary>
        /// Restores a snapshot taken from this board. Ball and bottle instances are preserved,
        /// so views keyed by them stay valid. Bottles added after the snapshot was taken are emptied (they did not
        /// exist, so they held nothing). Consumed Key Balls stay consumed and cabinets keep their lock state (see the
        /// class summary). Throws without changing anything if the snapshot doesn't fit.
        /// </summary>
        public void Restore(BoardSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            snapshot.ApplyTo(this);
        }
    }
}
