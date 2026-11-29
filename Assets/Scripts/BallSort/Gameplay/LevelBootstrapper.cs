using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace BallSort
{
    /// <summary>
    /// Composition root: parses and validates the level JSON, builds the logical <see cref="Board"/>,
    /// fits the board to the screen, asks the <see cref="BoardView"/> to build visuals, creates the
    /// <see cref="GameSession"/> and wires the <see cref="TransferController"/> and
    /// <see cref="GameSessionController"/> with explicit dependencies. Bottles declared as Color Readers get the
    /// reader rule (<see cref="ColorReaderRule"/>) and a <see cref="ColorReaderController"/> attached to their view.
    /// Locked Cabinets are one layout slot each (their bottles inside it), follow the lock rule
    /// (<see cref="CabinetLockRule"/>) and are drawn and opened by the <see cref="LockedCabinetsView"/>.
    /// Magazine Bottles are one layout slot as large as their whole artwork (<see cref="MagazineFootprint"/>) and are
    /// drawn by the board's magazine prefab (<see cref="MagazineBottleView"/>). A Pressure Button is one layout slot as
    /// large as its whole fixed assembly (<see cref="PressureButtonFootprint"/>, both bottles inside it), follows its rule
    /// (<see cref="PressureButtonRule"/>) and is played by a <see cref="PressureButtonsView"/> created from its prefab.
    /// Curtain Bottles are one layout slot as large as their closed curtain (<see cref="CurtainFootprint"/>), follow
    /// their rule (<see cref="CurtainRule"/>) and are drawn and opened by a <see cref="CurtainsView"/> created from its
    /// prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelBootstrapper : MonoBehaviour
    {
        private static readonly HashSet<string> SupportedBottleTypes = new HashSet<string> { BottleTypes.Standard, BottleTypes.ColorReader, BottleTypes.Magazine, BottleTypes.Curtain };

#if UNITY_EDITOR
        /// <summary>Editor only: SessionState key holding a level path chosen with Tools ▸ Ball Sort ▸ Play Level.</summary>
        public const string EditorLevelOverrideKey = "BallSort.PlayLevelOverride";
#endif

        [SerializeField] private TextAsset levelJson;
        [FormerlySerializedAs("level")]
        [SerializeField] private BoardLayoutSettings layout;
        [SerializeField] private ColorCatalog colors;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private BoardView boardView;
        [SerializeField] private BallTransferAnimator animator;
        [SerializeField] private BottleInput input;
        [Tooltip("Result screens, restart and navigation. Without it the level is playable but results are only logged.")]
        [SerializeField] private GameSessionController sessionController;
        [Tooltip("Extra Bottle booster: added bottle and insertion animation. Without it the booster is unavailable.")]
        [SerializeField] private ExtraBottleSettings extraBottle;
        [Tooltip("Shuffle booster: uses per level and the effect. Without it the booster is unavailable. Assigned by Tools ▸ Ball Sort ▸ Set Up Shuffle Booster.")]
        [SerializeField] private ShuffleBoosterSettings shuffleBooster;
        [Tooltip("Lid, light and indicator attached to every bottle the level declares as a Color Reader. Assigned by Tools ▸ Ball Sort ▸ Rebuild Color Reader.")]
        [SerializeField] private ColorReaderController colorReaderPrefab;
        [Tooltip("Locked Cabinets and Key Balls (layout, views, opening effects). Assigned by Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.")]
        [SerializeField] private LockedCabinetsView cabinets;
        [Tooltip("Pressure Buttons (press / light / lid timing of every assembly). Assigned by Tools ▸ Ball Sort ▸ Rebuild Pressure Button.")]
        [SerializeField] private PressureButtonsView pressureButtonsPrefab;
        [Tooltip("Curtain Bottles (curtains, opening sequences, timing). Assigned by Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle.")]
        [SerializeField] private CurtainsView curtainsPrefab;

        private Board board;
        private GameSession session;
        private TransferController controller;
        private ExtraBottleBooster booster;
        private ShuffleBooster shuffle;
        private BoardSnapshot debugSnapshot;
        private bool levelOverridden;
        private readonly List<ColorReaderController> colorReaders = new List<ColorReaderController>();
        private PressureButtonsView pressureButtons;
        private CurtainsView curtains;
        private LevelData loadedLevel;
        private Camera fitCameraUsed;

        /// <summary>
        /// Raised once at the end of a successful <c>Start</c>: every bottle, ball and blocker view exists at its fitted
        /// position and the session is bound. Not raised when the level failed to load.
        /// </summary>
        internal event System.Action Built;

        private void Start()
        {
            if (!TryLoadLevel(out LevelData level)) return;

            board = BoardFactory.Create(level);

            // Initial layout comes from JSON. Runtime layout changes (the Extra Bottle booster) solve an edited copy
            // of these slots; restart returns to them.
            BoardMetrics baseMetrics = layout.BaseMetrics;
            bool hasCabinets = level.cabinets != null && level.cabinets.Length > 0;
            if (hasCabinets && (cabinets == null || cabinets.Layout == null))
            {
                Debug.LogError($"{name}: level '{level.id}' has Locked Cabinets but no LockedCabinetsView (with its layout) is assigned. " +
                               "Run Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet.", this);
                return;
            }
            MagazineFootprint? magazineFootprint = boardView.GetMagazineFootprint(baseMetrics);
            if (HasMagazines(level) && magazineFootprint == null)
            {
                Debug.LogError($"{name}: level '{level.id}' has Magazine Bottles but the BoardView has no Magazine Bottle prefab. " +
                               "Run Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle.", this);
                return;
            }
            bool hasButtons = level.pressureButtons != null && level.pressureButtons.Length > 0;
            PressureButtonFootprint? buttonFootprint = null;
            if (hasButtons)
            {
                buttonFootprint = boardView.GetPressureButtonFootprint(baseMetrics);
                if (pressureButtonsPrefab == null || buttonFootprint == null)
                {
                    Debug.LogError($"{name}: level '{level.id}' has Pressure Buttons but their prefabs are not assigned. " +
                                   "Run Tools ▸ Ball Sort ▸ Rebuild Pressure Button.", this);
                    return;
                }
            }
            bool hasCurtains = board.Curtains.Count > 0;
            CurtainFootprint? curtainFootprint = null;
            if (hasCurtains)
            {
                curtainFootprint = curtainsPrefab != null ? curtainsPrefab.Footprint(baseMetrics) : null;
                if (curtainFootprint == null)
                {
                    Debug.LogError($"{name}: level '{level.id}' has Curtain Bottles but no Curtains prefab (with its settings) is assigned. " +
                                   "Run Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle.", this);
                    return;
                }
            }
            List<LayoutSlot> slots = LayoutSlot.FromLevel(level, baseMetrics, layout.BottleHeadroom,
                                                          hasCabinets ? cabinets.Layout.Rules : null, magazineFootprint, buttonFootprint,
                                                          curtainFootprint);

            Camera fitCamera = worldCamera != null ? worldCamera : Camera.main;
            fitCameraUsed = fitCamera;
            loadedLevel = level;
            BoardFit fit = layout.ComputeFit(fitCamera, slots);
            foreach (string warning in fit.Warnings)
                Debug.LogWarning($"Level '{level.id}' layout: {warning}", levelJson);
            // The solved layout, magnified as one piece to fill the screen, keeping room for one Extra Bottle.
            IReadOnlyList<LayoutSlot> reserved = ExtraBottleBooster.PlanReservation(slots, layout, extraBottle, fitCamera, fit.BaseScale);
            fit = layout.FillFit(fitCamera, fit, slots, reserved);

            // The session settles the initial board (e.g. reveals accessible Mystery Balls) before views are built.
            session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));

            animator.SetDistanceScale(fit.Scale);
            float halfWidth = fitCamera.orthographicSize * fitCamera.aspect;
            animator.SetPlayArea(fitCamera.transform.position.x - halfWidth, fitCamera.transform.position.x + halfWidth);
            boardView.Build(board, fit, baseMetrics.Scaled(fit.Scale), colors);
            if (cabinets != null) cabinets.Build(board, boardView, baseMetrics);

            if (hasButtons)
            {
                pressureButtons = Instantiate(pressureButtonsPrefab);
                pressureButtons.name = pressureButtonsPrefab.name;
            }
            if (hasCurtains)
            {
                curtains = Instantiate(curtainsPrefab);
                curtains.name = curtainsPrefab.name;
            }
            var followUps = new MoveFollowUps(pressureButtons, curtains);
            controller = new TransferController(session, boardView, animator, input, cabinets, followUps.IsEmpty ? null : followUps);
            if (pressureButtons != null) pressureButtons.Build(board, boardView, controller);
            if (curtains != null) curtains.Build(board, boardView, controller);
            controller.TransferCompleted += HandleTransferCompleted;
            if (cabinets != null) controller.Resynced += cabinets.SnapToModel;
            CreateColorReaders(BoardFactory.CreateColorReaders(level), level.id, fitCamera);
            ReportMagazineOverlaps(level.id, fitCamera);
            ReportPressureButtonLayout(level.id, fitCamera);

            if (extraBottle != null)
            {
                booster = new ExtraBottleBooster(session, controller, boardView, animator, layout, fitCamera, extraBottle,
                                                 slots.AsReadOnly(), fit);
            }
            else
            {
                Debug.LogWarning($"{name}: no ExtraBottleSettings assigned; the Extra Bottle booster is unavailable.", this);
            }

            if (shuffleBooster != null)
            {
                var shuffleView = new GameObject("ShuffleBooster").AddComponent<ShuffleBoosterView>();
                shuffleView.Initialize(shuffleBooster, boardView, fitCamera, controller);
                shuffle = new ShuffleBooster(session, controller, boardView, input, shuffleView, shuffleBooster);
            }

            if (sessionController != null)
            {
                sessionController.Bind(session, controller, boardView, booster, shuffle);
            }
            else
            {
                Debug.LogWarning($"{name}: no GameSessionController assigned; results are only logged. " +
                                 "Run Tools ▸ Ball Sort ▸ Set Up Game Session.", this);
                session.ResultReady += HandleResultReady;
                session.ResetPresentation();
            }

            Debug.Log($"Level '{level.id}' loaded: {board.Bottles.Count} bottles, {board.BallCount} balls, " +
                      $"{colorReaders.Count} Color Reader(s), {board.Cabinets.Count} Locked Cabinet(s), " +
                      $"{boardView.Magazines.Count} Magazine Bottle(s), {board.PressureButtons.Count} Pressure Button(s), {board.Curtains.Count} Curtain Bottle(s), fit scale {fit.Scale:0.###} " +
                      $"(solved {fit.BaseScale:0.###} × zoom {fit.Frame.Zoom:0.###}).");
            Built?.Invoke();
        }

        private void OnDestroy()
        {
            if (controller == null) return;
            controller.TransferCompleted -= HandleTransferCompleted;
            if (cabinets != null) controller.Resynced -= cabinets.SnapToModel;
            session.ResultReady -= HandleResultReady;
            shuffle?.Dispose();
            controller.Dispose();
        }

        // Test seams (BallSort.Tests.PlayMode).
        internal GameSession Session => session;
        internal TransferController Controller => controller;
        internal GameSessionController SessionController => sessionController;
        internal BoardView BoardView => boardView;
        internal BoardLayoutSettings Layout => layout;
        internal ExtraBottleBooster Booster => booster;
        internal ShuffleBooster Shuffle => shuffle;
        internal IReadOnlyList<ColorReaderController> ColorReaders => colorReaders;
        internal LockedCabinetsView Cabinets => cabinets;
        internal PressureButtonsView PressureButtons => pressureButtons;
        internal CurtainsView Curtains => curtains;
        internal LevelData Level => loadedLevel;
        internal BallTransferAnimator Animator => animator;
        internal Camera FitCamera => fitCameraUsed;

        /// <summary>A level was supplied with <see cref="OverrideLevel"/> (tests, the level flow) before Start.</summary>
        internal bool IsLevelOverridden => levelOverridden;

#if UNITY_EDITOR
        /// <summary>Editor only: Tools ▸ Ball Sort ▸ Play Level chose a level for this play session.</summary>
        internal static bool HasEditorLevelOverride =>
            !string.IsNullOrEmpty(UnityEditor.SessionState.GetString(EditorLevelOverrideKey, string.Empty));
#endif

        /// <summary>Replaces the level before Start runs (e.g. from SceneManager.sceneLoaded).</summary>
        internal void OverrideLevel(TextAsset json)
        {
            levelJson = json;
            levelOverridden = true;
        }

        private void CreateColorReaders(IReadOnlyCollection<ColorReader> readers, string levelId, Camera fitCamera)
        {
            if (readers.Count == 0) return;
            if (colorReaderPrefab == null)
            {
                // The rule still applies; only the visuals are missing.
                Debug.LogError($"{name}: level '{levelId}' has {readers.Count} Color Reader(s) but no Color Reader prefab is assigned. " +
                               "Run Tools ▸ Ball Sort ▸ Rebuild Color Reader.", this);
                return;
            }

            foreach (ColorReader reader in readers)
            {
                BottleView host = boardView.GetBottleView(reader.BottleId);
                if (host == null) continue;
                colors.TryGet(reader.RequiredColorId, out BallColorDefinition color); // validated against the catalog

                ColorReaderController view = Instantiate(colorReaderPrefab);
                view.name = $"ColorReader ({reader.RequiredColorId})";
                view.Bind(reader, host, color, controller);
                colorReaders.Add(view);
            }
            ReportColorReaderOverlaps(levelId, fitCamera);
        }

        // Layout is never changed for an indicator; when the JSON positions leave no room for it, say so.
        private void ReportColorReaderOverlaps(string levelId, Camera fitCamera)
        {
            float halfHeight = fitCamera.orthographicSize;
            float halfWidth = halfHeight * fitCamera.aspect;
            Vector3 center = fitCamera.transform.position;

            foreach (ColorReaderController reader in colorReaders)
            {
                Bounds indicator = reader.Indicator.Bounds;
                indicator.center = new Vector3(indicator.center.x, indicator.center.y, 0f);
                indicator.size = new Vector3(indicator.size.x, indicator.size.y, 1f);
                if (indicator.min.x < center.x - halfWidth || indicator.max.x > center.x + halfWidth ||
                    indicator.min.y < center.y - halfHeight || indicator.max.y > center.y + halfHeight)
                    Debug.LogWarning($"Level '{levelId}' layout: the Color Reader indicator of '{reader.Reader.BottleId}' extends past the screen edge.", levelJson);

                foreach (BottleView other in boardView.BottleViews)
                {
                    if (other == reader.Host) continue;
                    Vector3 bottom = other.transform.position;
                    var body = new Bounds(new Vector3(bottom.x, (bottom.y + other.MouthPosition.y) * 0.5f, 0f),
                                          new Vector3(other.Width, other.MouthPosition.y - bottom.y, 1f));
                    if (indicator.Intersects(body))
                        Debug.LogWarning($"Level '{levelId}' layout: the Color Reader indicator of '{reader.Reader.BottleId}' overlaps bottle " +
                                         $"'{other.Bottle.Id}'. Leave about two bottle widths free to the right of a Color Reader.", levelJson);
                }
            }
        }

        private static bool HasMagazines(LevelData level)
        {
            foreach (BottleData bottle in level.bottles)
                if (bottle.type == BottleTypes.Magazine) return true;
            return false;
        }

        // The fit keeps every footprint apart, so this only fires when the layout couldn't (see the fit's warnings) or
        // the artwork reaches past the screen; the positions are never changed for it.
        private void ReportMagazineOverlaps(string levelId, Camera fitCamera)
        {
            float halfHeight = fitCamera.orthographicSize;
            float halfWidth = halfHeight * fitCamera.aspect;
            Vector3 center = fitCamera.transform.position;

            foreach (MagazineBottleView magazine in boardView.Magazines)
            {
                BottleView host = boardView.GetBottleView(magazine.Bottle.Id);
                Bounds bounds = BodyBounds(host);
                if (bounds.min.x < center.x - halfWidth || bounds.max.x > center.x + halfWidth ||
                    bounds.min.y < center.y - halfHeight || bounds.max.y > center.y + halfHeight)
                    Debug.LogWarning($"Level '{levelId}' layout: Magazine Bottle '{magazine.Bottle.Id}' extends past the screen edge.", levelJson);

                foreach (BottleView other in boardView.BottleViews)
                {
                    if (other == host || !bounds.Intersects(BodyBounds(other))) continue;
                    Debug.LogWarning($"Level '{levelId}' layout: Magazine Bottle '{magazine.Bottle.Id}' overlaps bottle '{other.Bottle.Id}'; " +
                                     "its reservoir is about 2.2 bottle widths wide, so move them apart in the level data.", levelJson);
                }
            }
        }

        // The fit keeps every assembly apart from other footprints, so this only fires when the layout couldn't (see the
        // fit's warnings) or the artwork reaches past the screen; the positions are never changed for it.
        private void ReportPressureButtonLayout(string levelId, Camera fitCamera)
        {
            if (pressureButtons == null) return;
            float halfHeight = fitCamera.orthographicSize;
            float halfWidth = halfHeight * fitCamera.aspect;
            Vector3 center = fitCamera.transform.position;

            foreach (PressureButtonsView.Pair pair in pressureButtons.Pairs)
            {
                Bounds bounds = pair.Button.AssemblyBounds;
                if (bounds.min.x < center.x - halfWidth || bounds.max.x > center.x + halfWidth ||
                    bounds.min.y < center.y - halfHeight || bounds.max.y > center.y + halfHeight)
                    Debug.LogWarning($"Level '{levelId}' layout: Pressure Button '{pair.Model.Id}' extends past the screen edge.", levelJson);

                foreach (BottleView other in boardView.BottleViews)
                {
                    if (other == pair.ButtonView || other == pair.ControlledView || !bounds.Intersects(BodyBounds(other))) continue;
                    Debug.LogWarning($"Level '{levelId}' layout: Pressure Button '{pair.Model.Id}' overlaps bottle '{other.Bottle.Id}'; " +
                                     "the assembly is about 2.9 bottle widths wide, so move them apart in the level data.", levelJson);
                }
            }
        }

        private static Bounds BodyBounds(BottleView bottle)
        {
            Vector3 bottom = bottle.transform.position;
            float height = bottle.MouthPosition.y - bottom.y;
            return new Bounds(new Vector3(bottom.x, bottom.y + height * 0.5f, 0f), new Vector3(bottle.Width, height, 1f));
        }

        private bool TryLoadLevel(out LevelData level)
        {
            level = null;
#if UNITY_EDITOR
            ApplyEditorLevelOverride();
#endif
            if (levelJson == null)
            {
                Debug.LogError($"{name}: no level JSON assigned.", this);
                return false;
            }

            if (!LevelJsonLoader.TryParse(levelJson.text, out level, out string parseError))
            {
                Debug.LogError($"Level '{levelJson.name}': {parseError}", levelJson);
                return false;
            }

            // Only the capacities that have bottle artwork are playable.
            var context = new LevelValidationContext(colors.CreateIdSet(), SupportedBottleTypes,
                                                     layout.BottleSprites != null ? layout.BottleSprites.CreateCapacitySet() : null);
            List<string> errors = LevelValidator.Validate(level, context);
            if (errors.Count > 0)
            {
                Debug.LogError($"Level '{levelJson.name}' is invalid ({errors.Count} errors):\n- {string.Join("\n- ", errors)}", levelJson);
                return false;
            }

            return true;
        }

#if UNITY_EDITOR
        // Tools ▸ Ball Sort ▸ Play Level stores the chosen level for this play session. Tests (OverrideLevel) win.
        private void ApplyEditorLevelOverride()
        {
            string path = UnityEditor.SessionState.GetString(EditorLevelOverrideKey, string.Empty);
            if (levelOverridden || string.IsNullOrEmpty(path)) return;

            var json = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (json != null) levelJson = json;
            else Debug.LogError($"{name}: level '{path}' chosen with Play Level was not found; playing the scene's level.", this);
        }
#endif

        private void HandleTransferCompleted(Bottle source, Bottle destination)
        {
            Debug.Log($"Transfer complete: '{source.Id}' -> '{destination.Id}' ({destination.Count}/{destination.Capacity}). History: {session.History.Count} move(s).");
        }

        private void HandleResultReady(GameSessionState state)
        {
            Debug.Log($"Session result: {state}.");
        }

        [ContextMenu("Debug/Interrupt And Resync")]
        private void DebugInterruptAndResync()
        {
            if (!IsRunning()) return;
            booster?.CompleteAnimationNow();
            controller.Resync();
        }

        [ContextMenu("Debug/Save Snapshot")]
        private void DebugSaveSnapshot()
        {
            if (!IsRunning()) return;
            debugSnapshot = board.CreateSnapshot();
            Debug.Log("Snapshot saved.");
        }

        [ContextMenu("Debug/Restore Snapshot")]
        private void DebugRestoreSnapshot()
        {
            if (!IsRunning()) return;
            if (debugSnapshot == null)
            {
                Debug.LogWarning("Save a snapshot first.");
                return;
            }
            if (sessionController != null)
            {
                sessionController.RestoreSnapshot(debugSnapshot);
            }
            else
            {
                session.Restore(debugSnapshot);
                controller.Resync();
            }
            Debug.Log("Snapshot restored.");
        }

        private bool IsRunning()
        {
            if (controller != null) return true;
            Debug.LogWarning("Enter Play Mode with a valid level first.");
            return false;
        }
    }
}
