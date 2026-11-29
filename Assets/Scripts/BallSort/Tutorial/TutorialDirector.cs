using System;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Runs the tutorials of one level on top of the real gameplay, driven only by gameplay events:
    ///   1. Blocker introductions configured for this level (not yet dismissed, mechanic really present) — the overlay
    ///      blocks every tap until the player dismisses each one; only then is it saved as seen.
    ///   2. Guided moves (<see cref="GuidedTutorial"/>) — the overlay spotlights the required bottle(s) and a
    ///      <see cref="TransferController.TapFilter"/> ignores every other tap; a step completes only when its move has
    ///      landed. Each step is checked against the session's rules first and skipped (logged) if it isn't legal,
    ///      so the tutorial can never force an illegal move.
    ///   3. Destination hints — after any pick-up, a check / X over every bottle from <see cref="DestinationHints"/>.
    /// Selection, moves, undo and win detection stay entirely in the existing systems.
    /// </summary>
    internal sealed class TutorialDirector : IDisposable
    {
        private readonly LevelBootstrapper level;
        private readonly int levelNumber;
        private readonly TutorialSettings settings;
        private readonly TutorialProgress progress;
        private readonly Func<TutorialOverlayView> overlayFactory;
        private readonly TutorialSettings.LevelGuide guide;
        private readonly Queue<TutorialSettings.BlockerIntro> intros = new Queue<TutorialSettings.BlockerIntro>();

        private GameSession session;
        private TransferController controller;
        private BoardView board;
        private Camera camera;
        private TutorialOverlayView overlay;
        private GuidedTutorial guided;
        private Func<Bottle, Bottle, bool> tapFilter;
        private bool started;
        private bool levelWon;
        private bool disposed;

        public TutorialDirector(LevelBootstrapper level, int levelNumber, TutorialSettings settings, TutorialProgress progress,
                                Func<TutorialOverlayView> overlayFactory)
        {
            this.level = level ? level : throw new ArgumentNullException(nameof(level));
            this.settings = settings ? settings : throw new ArgumentNullException(nameof(settings));
            this.progress = progress ?? throw new ArgumentNullException(nameof(progress));
            this.overlayFactory = overlayFactory ?? throw new ArgumentNullException(nameof(overlayFactory));
            this.levelNumber = levelNumber;

            settings.TryGetLevelGuide(levelNumber, out guide);
            foreach (TutorialSettings.BlockerIntro intro in settings.IntrosForLevel(levelNumber))
            {
                if (progress.IsIntroSeen(intro.id)) continue;
                if (level.Level == null || !MechanicDetector.LevelUses(level.Level, intro.mechanic))
                {
                    Debug.LogWarning($"Tutorial: introduction '{intro.id}' ({intro.mechanic}) is configured for level {levelNumber}, " +
                                     $"but that level has no {intro.mechanic}. It is not shown and stays unseen.");
                    continue;
                }
                intros.Enqueue(intro);
            }
        }

        /// <summary>Whether this level has anything to show (introductions, guided moves or hints).</summary>
        public bool HasWork => intros.Count > 0 || HasGuidedMoves || (guide != null && guide.showDestinationHints);

        public bool IsShowingIntro => overlay != null && overlay.IsShowingIntro;
        public GuidedTutorial Guided => guided;
        public TutorialOverlayView Overlay => overlay;

        private bool HasGuidedMoves => guide != null && guide.guidedMoves != null && guide.guidedMoves.Count > 0 && !progress.IsBasicLevelDone(levelNumber);
        private bool GuidedActive => guided != null && !guided.IsFinished;

        /// <summary>Call once the level's views exist and are positioned (after <c>LevelBootstrapper.Built</c>).</summary>
        public void Begin()
        {
            if (started || disposed) return;
            started = true;
            session = level.Session;
            controller = level.Controller;
            board = level.BoardView;
            camera = level.FitCamera != null ? level.FitCamera : Camera.main;
            if (session == null || controller == null || board == null || camera == null) return;
            if (!HasWork) return;

            overlay = overlayFactory();
            controller.SelectionChanged += HandleSelectionChanged;
            controller.TransferStarted += HandleTransferStarted;
            controller.TransferCompleted += HandleTransferCompleted;
            controller.Resynced += HandleResynced;
            session.ResultReady += HandleResult;
            tapFilter = FilterTap;
            controller.TapFilter = tapFilter;

            if (HasGuidedMoves)
            {
                guided = new GuidedTutorial(BuildSteps());
                // A selection made before observing started (it should be impossible now that input opens only after
                // Begin, but never leave a dead end) counts as the step's pick-up.
                guided.Synchronize(controller.SelectedBottle != null ? controller.SelectedBottle.Bottle.Id : null);
            }
            ShowNextIntroOrGuidance();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (controller != null)
            {
                controller.SelectionChanged -= HandleSelectionChanged;
                controller.TransferStarted -= HandleTransferStarted;
                controller.TransferCompleted -= HandleTransferCompleted;
                controller.Resynced -= HandleResynced;
                if (controller.TapFilter == tapFilter) controller.TapFilter = null;
                controller.SuppressIdleAttention = false;
            }
            if (session != null) session.ResultReady -= HandleResult;
            if (overlay != null) overlay.HideAll();
        }

        // ------------------------------------------------------------ introductions

        private void ShowNextIntroOrGuidance()
        {
            while (intros.Count > 0)
            {
                TutorialSettings.BlockerIntro intro = intros.Peek();
                if (intro.visual != null && intro.visual.Count > 0)
                {
                    // Centred illustration (independent of the gameplay object); the level stays dimmed behind it.
                    overlay.ShowIntroCard(intro.title, intro.subtitle, intro.description, intro.visual, () => HandleIntroDismissed(intro), intro.backdrop);
                    UpdateIdleSuppression();
                    return;
                }
                List<SpotlightHole> holes = MechanicHoles(intro.mechanic);
                if (holes.Count == 0)
                {
                    Debug.LogWarning($"Tutorial: no visible {intro.mechanic} found for introduction '{intro.id}'; skipped (stays unseen).");
                    intros.Dequeue();
                    continue;
                }
                overlay.ShowIntro(intro.title, intro.subtitle, intro.description, holes, () => HandleIntroDismissed(intro));
                UpdateIdleSuppression();
                return;
            }
            ValidateGuidedStep();
            Refresh();
        }

        private void HandleIntroDismissed(TutorialSettings.BlockerIntro intro)
        {
            if (disposed) return;
            progress.MarkIntroSeen(intro.id); // only now: closing the app before this shows it again next time
            if (intros.Count > 0 && intros.Peek() == intro) intros.Dequeue();
            ShowNextIntroOrGuidance();
        }

        private List<SpotlightHole> MechanicHoles(Mechanic mechanic)
        {
            var holes = new List<SpotlightHole>();
            foreach (Bounds b in TutorialTargets.MechanicBounds(mechanic, level, Padding))
                holes.Add(TutorialTargets.ToHole(camera, b, settings.CornerRadius));
            return holes;
        }

        // ------------------------------------------------------------ gameplay events

        private bool FilterTap(Bottle selected, Bottle tapped)
        {
            if (disposed || levelWon) return true;
            if (IsShowingIntro) return false;
            if (GuidedActive) return guided.AllowsTap(selected?.Id, tapped?.Id);
            return true;
        }

        private void HandleSelectionChanged(Bottle selected)
        {
            if (GuidedActive) guided.OnSelectionChanged(selected?.Id);
            Refresh();
        }

        private void HandleTransferStarted(Bottle source, Bottle destination)
        {
            if (GuidedActive) guided.OnTransferStarted(source.Id, destination.Id);
            Refresh();
        }

        private void HandleTransferCompleted(Bottle source, Bottle destination)
        {
            if (GuidedActive && guided.OnTransferCompleted(source.Id, destination.Id))
            {
                if (guided.IsFinished) progress.MarkBasicLevelDone(levelNumber);
                else ValidateGuidedStep();
            }
            Refresh();
        }

        // Restart (or snapshot restore): unfinished guidance starts over on the restored board.
        private void HandleResynced()
        {
            levelWon = false;
            if (guided != null && !progress.IsBasicLevelDone(levelNumber))
            {
                guided.Restart();
                ValidateGuidedStep();
            }
            Refresh();
        }

        private void HandleResult(GameSessionState state)
        {
            if (state == GameSessionState.Won) levelWon = true;
            if (overlay != null && !overlay.IsShowingIntro) overlay.HideGuidance();
        }

        // ------------------------------------------------------------ guided steps

        private List<GuidedMoveStep> BuildSteps()
        {
            var steps = new List<GuidedMoveStep>();
            foreach (TutorialSettings.GuidedMove move in guide.guidedMoves)
            {
                if (move == null || string.IsNullOrEmpty(move.sourceBottleId) || string.IsNullOrEmpty(move.destinationBottleId) ||
                    move.sourceBottleId == move.destinationBottleId)
                {
                    Debug.LogWarning($"Tutorial: level {levelNumber} has an incomplete guided move; guidance stops before it.");
                    break;
                }
                steps.Add(new GuidedMoveStep(move.sourceBottleId, move.destinationBottleId));
            }
            return steps;
        }

        // A step is guided only if it is a legal move right now; otherwise guidance ends (never an illegal or impossible move).
        private void ValidateGuidedStep()
        {
            if (!GuidedActive || guided.Phase != GuidedPhase.AwaitSelect) return;
            GuidedMoveStep step = guided.CurrentStep;
            Board model = session.Board;
            string problem = null;
            if (!model.TryGetBottle(step.SourceId, out Bottle source)) problem = $"bottle '{step.SourceId}' does not exist";
            else if (!model.TryGetBottle(step.DestinationId, out Bottle destination)) problem = $"bottle '{step.DestinationId}' does not exist";
            else if (!session.CanSelect(source)) problem = $"'{step.SourceId}' can't be picked up";
            else
            {
                MovePlan plan = session.Preview(source, destination);
                if (!plan.IsAllowed) problem = $"the move is not legal ({plan.Result})";
            }
            if (problem == null) return;

            Debug.LogWarning($"Tutorial: guided step {guided.StepIndex + 1} of level {levelNumber} ({step}) is skipped: {problem}. " +
                             "Guidance ends here; fix the step in TutorialSettings.");
            guided.Abandon();
        }

        private TutorialSettings.GuidedMove CurrentMoveConfig => guide.guidedMoves[guided.StepIndex];

        // ------------------------------------------------------------ presentation

        private float Padding => settings.HolePadding * board.Metrics.Scale;

        // The lifted balls don't wiggle while a tutorial overlay is on screen.
        private void UpdateIdleSuppression()
        {
            if (controller != null && overlay != null && !disposed)
                controller.SuppressIdleAttention = overlay.IsShowingIntro || overlay.IsShowingGuidance;
        }

        private void Refresh()
        {
            RefreshOverlay();
            UpdateIdleSuppression();
        }

        private void RefreshOverlay()
        {
            if (overlay == null || disposed || IsShowingIntro) return;
            if (levelWon || session.State != GameSessionState.Playing)
            {
                overlay.HideGuidance();
                return;
            }

            Bottle selected = controller.SelectedBottle != null ? controller.SelectedBottle.Bottle : null;
            var frame = new GuidanceFrame();
            if (GuidedActive)
            {
                BuildGuidedFrame(frame);
                overlay.ShowGuidance(frame);
            }
            else if (guide != null && guide.showDestinationHints && selected != null)
            {
                AddHints(frame, selected, null);
                frame.Message = guide.hintMessage;
                frame.Blocking = false;
                overlay.ShowGuidance(frame);
            }
            else
            {
                overlay.HideGuidance();
            }
        }

        private void BuildGuidedFrame(GuidanceFrame frame)
        {
            GuidedMoveStep step = guided.CurrentStep;
            TutorialSettings.GuidedMove config = CurrentMoveConfig;
            BottleView source = board.GetBottleView(step.SourceId);
            BottleView destination = board.GetBottleView(step.DestinationId);
            frame.Blocking = true;
            if (source == null || destination == null) return;

            switch (guided.Phase)
            {
                case GuidedPhase.AwaitSelect:
                    frame.Holes.Add(Hole(source, 0f, 0f));
                    frame.Pointer = TutorialTargets.ToScreen(camera, TopBallPosition(source));
                    frame.Message = config.selectMessage;
                    break;

                case GuidedPhase.AwaitDestination:
                    if (guide.showDestinationHints) AddHints(frame, source.Bottle, destination);
                    else
                    {
                        frame.Holes.Add(Hole(source, LiftHeight, 0f));
                        frame.Holes.Add(Hole(destination, 0f, 0f));
                    }
                    frame.Pointer = TutorialTargets.ToScreen(camera, DropPosition(destination));
                    frame.Message = string.IsNullOrWhiteSpace(config.dropMessage) ? guide.hintMessage : config.dropMessage;
                    break;

                case GuidedPhase.AwaitLanding:
                    frame.Holes.Add(Hole(source, LiftHeight, 0f));
                    frame.Holes.Add(Hole(destination, LiftHeight, 0f));
                    frame.Message = string.IsNullOrWhiteSpace(config.dropMessage) ? guide.hintMessage : config.dropMessage;
                    break;
            }
        }

        // Check / X over every other bottle, from the session's own move validation; the source keeps a clear spotlight.
        private void AddHints(GuidanceFrame frame, Bottle source, BottleView required)
        {
            BottleView sourceView = board.GetBottleView(source.Id);
            if (sourceView != null) frame.Holes.Add(Hole(sourceView, LiftHeight, 0f));
            float markSize = MarkSizePixels;
            foreach (DestinationHint hint in DestinationHints.Evaluate(session, source))
            {
                BottleView view = board.GetBottleView(hint.Bottle.Id);
                if (view == null || !view.gameObject.activeInHierarchy) continue;
                bool emphasised = hint.IsLegal || view == required;
                frame.Holes.Add(Hole(view, 0f, emphasised ? 0f : settings.InvalidBottleResidual));
                Vector3 markWorld = view.MouthPosition + Vector3.up * (board.Metrics.BallDiameter * 0.95f);
                frame.Marks.Add(new HintMark(TutorialTargets.ToScreen(camera, markWorld), hint.IsLegal, markSize));
            }
        }

        private SpotlightHole Hole(BottleView view, float extraTop, float residual) =>
            TutorialTargets.ToHole(camera, TutorialTargets.BottleBounds(view, Padding, extraTop), settings.CornerRadius, residual);

        // Room for the lifted ball hovering above the mouth.
        private float LiftHeight => board.Metrics.BallDiameter * 1.15f + 0.3f * board.Metrics.Scale;

        private float MarkSizePixels
        {
            get
            {
                float world = board.Metrics.BallDiameter * settings.IndicatorSize;
                Vector2 a = camera.WorldToScreenPoint(Vector3.zero), b = camera.WorldToScreenPoint(new Vector3(world, 0f, 0f));
                return Mathf.Abs(b.x - a.x);
            }
        }

        private Vector3 TopBallPosition(BottleView view)
        {
            Bottle bottle = view.Bottle;
            if (bottle.IsEmpty) return (view.transform.position + view.MouthPosition) * 0.5f;
            BallView ball = board.GetBallView(bottle.Top);
            return ball != null ? ball.transform.position : view.GetSlotPosition(bottle.Count - 1);
        }

        private static Vector3 DropPosition(BottleView view)
        {
            Bottle bottle = view.Bottle;
            int slot = Mathf.Clamp(bottle.Count, 0, Mathf.Max(0, bottle.Capacity - 1));
            return view.GetSlotPosition(slot);
        }
    }
}
