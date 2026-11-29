using System;
using System.Collections.Generic;

namespace BallSort
{
    /// <summary>
    /// Outcome of a move attempt. For a successful move, describes exactly what changed so presentation can
    /// animate it without re-deriving anything from the board.
    /// </summary>
    public sealed class MoveResult
    {
        private static readonly Ball[] NoBalls = Array.Empty<Ball>();
        private static readonly KeyActivation[] NoKeys = Array.Empty<KeyActivation>();
        private static readonly Curtain[] NoCurtains = Array.Empty<Curtain>();

        private readonly Ball[] movedBalls;
        private readonly IReadOnlyList<Ball> revealedBalls;
        private readonly IReadOnlyList<KeyActivation> keyActivations;
        private readonly IReadOnlyList<Curtain> openedCurtains;

        public MovePlan Plan { get; }
        public bool Succeeded { get; }

        /// <summary>
        /// Balls in the order they moved: index 0 was the source's top ball and now sits lowest of the moved
        /// balls in the destination, at <see cref="FirstDestinationSlot"/>.
        /// </summary>
        public IReadOnlyList<Ball> MovedBalls => movedBalls;

        /// <summary>Destination slot of <c>MovedBalls[0]</c>; ball i lands at FirstDestinationSlot + i.</summary>
        public int FirstDestinationSlot { get; }

        /// <summary>Balls of the selected group left in the source by a partial move.</summary>
        public int RemainingGroupSize => Succeeded ? Plan.GroupSize - movedBalls.Length : Plan.GroupSize;

        /// <summary>Mystery Balls the move exposed and revealed (shown after the transfer lands). Not part of the move.</summary>
        public IReadOnlyList<Ball> RevealedBalls => revealedBalls;

        /// <summary>
        /// Key Balls the move exposed: already consumed (off the board) and their cabinets already unlocked. The view
        /// plays the burst, the key's flight and the cabinet opening once the transfer has landed.
        /// </summary>
        public IReadOnlyList<KeyActivation> KeyActivations => keyActivations;

        /// <summary>
        /// Curtains the move opened (a bottle completed in their color): already open in the model, so their bottles are
        /// playable now. The view plays each opening once the transfer has landed.
        /// </summary>
        public IReadOnlyList<Curtain> OpenedCurtains => openedCurtains;

        /// <summary>The move filled the destination with a single color.</summary>
        public bool CompletedDestination { get; }

        public bool LevelSolved { get; }

        /// <summary>Board state before the move (also pushed to <see cref="MoveHistory"/>).</summary>
        public BoardSnapshot SnapshotBefore { get; }

        private MoveResult(MovePlan plan, bool succeeded, Ball[] movedBalls, int firstDestinationSlot,
                           bool completedDestination, bool levelSolved, BoardSnapshot snapshotBefore, IReadOnlyList<Ball> revealedBalls,
                           IReadOnlyList<KeyActivation> keyActivations, IReadOnlyList<Curtain> openedCurtains)
        {
            Plan = plan;
            Succeeded = succeeded;
            this.movedBalls = movedBalls;
            this.revealedBalls = revealedBalls;
            this.keyActivations = keyActivations;
            this.openedCurtains = openedCurtains;
            FirstDestinationSlot = firstDestinationSlot;
            CompletedDestination = completedDestination;
            LevelSolved = levelSolved;
            SnapshotBefore = snapshotBefore;
        }

        internal static MoveResult Rejected(MovePlan plan) => new MoveResult(plan, false, NoBalls, -1, false, false, null, NoBalls, NoKeys, NoCurtains);

        internal static MoveResult Committed(MovePlan plan, Ball[] movedBalls, int firstDestinationSlot,
                                             bool completedDestination, bool levelSolved, BoardSnapshot snapshotBefore,
                                             IReadOnlyList<Ball> revealedBalls, IReadOnlyList<KeyActivation> keyActivations = null,
                                             IReadOnlyList<Curtain> openedCurtains = null)
        {
            return new MoveResult(plan, true, movedBalls, firstDestinationSlot, completedDestination, levelSolved, snapshotBefore,
                                  revealedBalls ?? (IReadOnlyList<Ball>)NoBalls, keyActivations ?? (IReadOnlyList<KeyActivation>)NoKeys,
                                  openedCurtains ?? (IReadOnlyList<Curtain>)NoCurtains);
        }
    }
}
