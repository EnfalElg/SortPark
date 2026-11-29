using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BallSort
{
    /// <summary>
    /// Scene-side owner of the game session flow: presents the result the <see cref="GameSession"/> reports,
    /// restarts the level and navigates back to the main menu. Game-state decisions stay in the session;
    /// animation details stay in the views.
    ///
    /// Win: the session reports Won only after the final ball has landed and the final lid has settled
    /// (see <see cref="TransferController"/>), then this plays confetti and shows the result screen.
    /// No Available Moves: reported once every running transfer and lid animation has finished, then the overlay
    /// appears. From there the player continues with the Extra Bottle booster (dismisses the overlay) or restarts;
    /// Undo is only offered while playing. The Shuffle booster (HUD) enters target selection whenever some bottle could be
    /// shuffled; pressed again while selecting it leaves selection. Restart is unavailable only while a bottle is being
    /// shuffled (selection itself is left by a restart).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameSessionController : MonoBehaviour
    {
        [SerializeField] private GameSessionUISettings settings;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private GameHudView hud;
        [SerializeField] private WinResultView winResult;
        [SerializeField] private NoMovesView noMoves;
        [SerializeField] private ConfettiCelebration confetti;
        [Tooltip("Scene loaded when the player taps the win result. Must be in Build Settings.")]
        [SerializeField] private string mainMenuScene = "MainMenu";

        private GameSession session;
        private TransferController transfers;
        private BoardView boardView;
        private ExtraBottleBooster booster; // optional
        private ShuffleBooster shuffle;     // optional
        private Sequence presentation;
        private Action winContinuation; // optional (onboarding): replaces the interactive win result
        private bool celebrateWin = true;
        private Func<bool> restartGate;   // optional (lives): may refuse a restart
        private bool economyEnabled;      // boosters are paid from the inventory / coins (progression levels)

        public GameSession Session => session;

        /// <summary>The level continued after a loss with an extra bottle (<see cref="ContinueAfterLossWithExtraBottle"/>).</summary>
        public event Action ContinuedAfterLoss;

        /// <summary>
        /// Out of Moves X: the player gives up the lost level. <see cref="LevelFlow"/> answers it with its exit flow (one
        /// life, iris to the main menu); without a listener the controller returns to the main menu itself.
        /// </summary>
        public event Action GiveUpRequested;

        private int winReward;

        /// <summary>
        /// The coins this win has paid (set by <see cref="LevelFlow"/> when it grants the reward), shown on the win panel.
        /// Display only: nothing is paid here.
        /// </summary>
        public void SetWinReward(int coins) => winReward = Mathf.Max(0, coins);

        /// <summary>Whether <see cref="ContinueAfterLossWithExtraBottle"/> would succeed right now (for a loss panel's button).</summary>
        public bool CanContinueAfterLoss => session != null && booster != null && booster.CanContinueAfterLoss;

        /// <summary>
        /// Onboarding: once the win celebration has played (same moment the win result would appear), runs
        /// <paramref name="continuation"/> instead of showing the interactive win result. Null restores the result screen.
        /// </summary>
        public void SetWinContinuation(Action continuation) => SetWinContinuation(continuation, true);

        /// <summary>
        /// As <see cref="SetWinContinuation(Action)"/>; with <paramref name="celebrate"/> false (onboarding carousel) the
        /// confetti is skipped and <paramref name="continuation"/> runs as soon as the win is reported.
        /// </summary>
        public void SetWinContinuation(Action continuation, bool celebrate)
        {
            winContinuation = continuation;
            celebrateWin = celebrate || continuation == null;
        }

        /// <summary>Lives: asked before every restart; returning false cancels it (e.g. the last life was just used).</summary>
        public void SetRestartGate(Func<bool> gate) => restartGate = gate;

        /// <summary>
        /// Progression levels: boosters come from the player's inventory, or cost coins when it is empty. Without this
        /// (test / free-play levels) boosters stay free as before.
        /// </summary>
        public void EnableEconomy()
        {
            if (economyEnabled) return;
            economyEnabled = true;
            PlayerEconomy.Changed += RefreshBoosterBadges;
            RefreshBoosterBadges();
        }

        public bool EconomyEnabled => economyEnabled;

        private void RefreshBoosterBadges()
        {
            if (hud == null || !economyEnabled) return;
            PlayerEconomy economy = Economy.Current;
            foreach (BoosterKind kind in new[] { BoosterKind.Undo, BoosterKind.Shuffle, BoosterKind.ExtraBottle })
                hud.SetBoosterBadge(kind, economy.BoosterCount(kind), economy.BoosterPrice);
        }

        // Inventory first, else coins; charged only when the booster really acted. Returns whether it acted.
        private bool UseBooster(BoosterKind kind, Func<bool> activate)
        {
            if (!economyEnabled) return activate();
            BoosterUseResult result = Economy.Current.TryUseBooster(kind, activate);
            if (result == BoosterUseResult.NotEnoughCoins && hud != null) hud.ShowNotEnoughCoins(kind);
            return result == BoosterUseResult.UsedFromInventory || result == BoosterUseResult.Purchased;
        }

        private void HandleShuffleUsed()
        {
            if (economyEnabled) Economy.Current.PayForUse(BoosterKind.Shuffle);
        }

        /// <summary>Called once by the composition root after the level is built.</summary>
        public void Bind(GameSession session, TransferController transfers, BoardView boardView, ExtraBottleBooster booster,
                         ShuffleBooster shuffle = null)
        {
            if (this.session != null)
            {
                Debug.LogError($"{name}: GameSessionController is already bound.", this);
                return;
            }

            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));
            this.boardView = boardView ? boardView : throw new ArgumentNullException(nameof(boardView));
            this.booster = booster;
            this.shuffle = shuffle;
            if (shuffle != null) shuffle.Used += HandleShuffleUsed;

            session.ResultReady += HandleResultReady;
            if (hud != null)
            {
                hud.UndoRequested += Undo;
                hud.RestartRequested += Restart;
                hud.ExtraBottleRequested += AddExtraBottle;
                hud.ShuffleRequested += Shuffle;
            }
            if (noMoves != null)
            {
                noMoves.TryAgainRequested += HandleTryAgain;
                noMoves.ContinueRequested += HandleContinueRequested;
                noMoves.CloseRequested += GiveUp;
            }
            if (winResult != null) winResult.ContinueRequested += ReturnToMainMenu;

            HideResults();
            // Nothing is animating yet; publishes the result right away if the level starts finished.
            session.ResetPresentation();
        }

        private void OnDestroy()
        {
            KillPresentation();
            PlayerEconomy.Changed -= RefreshBoosterBadges;
            if (shuffle != null) shuffle.Used -= HandleShuffleUsed;
            if (session == null) return;
            session.ResultReady -= HandleResultReady;
            if (hud != null)
            {
                hud.UndoRequested -= Undo;
                hud.RestartRequested -= Restart;
                hud.ExtraBottleRequested -= AddExtraBottle;
                hud.ShuffleRequested -= Shuffle;
            }
            if (noMoves != null)
            {
                noMoves.TryAgainRequested -= HandleTryAgain;
                noMoves.ContinueRequested -= HandleContinueRequested;
                noMoves.CloseRequested -= GiveUp;
            }
            if (winResult != null) winResult.ContinueRequested -= ReturnToMainMenu;
        }

        private void Update()
        {
            if (hud == null || session == null) return;
            // The win result covers the HUD; Undo and Restart are never offered once the level is won.
            hud.SetUndoInteractable(transfers.CanUndo);
            hud.SetRestartInteractable(session.State != GameSessionState.Won && (shuffle == null || !shuffle.IsShuffling));
            bool extraBottle = booster != null && booster.CanActivate;
            hud.SetExtraBottleInteractable(extraBottle);
            hud.SetShuffleInteractable(shuffle != null && (shuffle.CanActivate || shuffle.IsSelecting));
            if (!economyEnabled) hud.SetShuffleCount(shuffle != null ? shuffle.Remaining : -1);
        }

        /// <summary>
        /// Extra Bottle booster (free; available while a row has room). From No Available Moves it dismisses the overlay; the session
        /// is playing again at once and input returns when the new bottle has settled.
        /// </summary>
        public void AddExtraBottle()
        {
            if (session == null || booster == null) return;
            if (!UseBooster(BoosterKind.ExtraBottle, booster.TryActivate)) return;

            KillPresentation();
            if (noMoves != null) noMoves.Hide();
        }

        /// <summary>
        /// Continue after a loss (entry point for the loss panel's "Continue with Extra Bottle"): from No Available Moves,
        /// the same attempt goes on with one more empty bottle. Bottles, balls, completed bottles, blockers and the undo
        /// history are kept exactly; nothing is restarted, saved, rewarded or charged here (the panel decides any price).
        /// The board keeps its scale when a row has room, otherwise it shrinks uniformly just enough while the bottle is
        /// added; input returns when the bottle has settled. Returns false, with nothing changed, when it isn't
        /// possible (not lost, something still animating, or no valid placement even after shrinking), so a failed or
        /// repeated tap never spends a Continue.
        /// </summary>
        public bool ContinueAfterLossWithExtraBottle()
        {
            if (session == null || booster == null || session.State != GameSessionState.NoAvailableMoves) return false;
            if (!booster.TryContinueAfterLoss()) return false;
            KillPresentation();
            if (noMoves != null) noMoves.Hide();
            ContinuedAfterLoss?.Invoke();
            return true;
        }

        /// <summary>
        /// Out of Moves Continue: one extra bottle for <see cref="PlayerEconomy.ContinuePrice"/> coins, through the loss
        /// Continue above (same attempt, board kept; the board shrinks only if the bottle doesn't fit at its scale).
        /// Atomic: the coins are checked first, the bottle is added, and only then are the coins spent, all in this call
        /// (nothing can change the balance in between), so a refused or failed continue never costs anything. Not
        /// enough coins: nothing happens and the panel says so. Once continued, the level is no longer lost, so repeated
        /// taps do nothing. Free when the economy is off (scenes run without the level flow).
        /// </summary>
        public bool ContinueAfterLossForCoins()
        {
            if (session == null || session.State != GameSessionState.NoAvailableMoves) return false;
            PlayerEconomy economy = economyEnabled ? Economy.Current : null;
            int price = economy != null ? economy.ContinuePrice : 0;
            if (economy != null && economy.Coins < price)
            {
                if (noMoves != null) noMoves.ShowNotEnoughCoins();
                return false;
            }
            if (!ContinueAfterLossWithExtraBottle())
            {
                if (noMoves != null) noMoves.ShowContinueUnavailable();
                return false;
            }
            if (economy != null && price > 0)
            {
                if (economy.TrySpendCoins(price)) Debug.Log($"Continued after a loss with an extra bottle for {price} coins ({economy.Coins} left).");
                else Debug.LogError($"{name}: the continue price could not be charged after the bottle was added.", this);
            }
            return true;
        }

        private void HandleContinueRequested() => ContinueAfterLossForCoins();

        /// <summary>Out of Moves X: hands over to the exit flow (see <see cref="GiveUpRequested"/>).</summary>
        public void GiveUp()
        {
            if (session == null) return;
            if (GiveUpRequested != null) GiveUpRequested.Invoke();
            else ReturnToMainMenu();
        }

        /// <summary>
        /// Shuffle booster: enters target selection (the player then taps the bottle to shuffle), or leaves it when pressed
        /// again; nothing is used until a bottle has been shuffled. From No Available Moves it dismisses the overlay.
        /// </summary>
        public void Shuffle()
        {
            if (session == null || shuffle == null) return;
            if (shuffle.CancelSelection())
            {
                // Entering selection dismissed a pending loss (the panel's short delay); backing out shuffled nothing, so the
                // level is still lost: present it again (the session reports a result only once per state change).
                if (session.State == GameSessionState.NoAvailableMoves) HandleResultReady(session.State);
                return;
            }
            // Shuffle is paid when a bottle is actually shuffled (HandleShuffleUsed); entering selection is free.
            if (economyEnabled && !Economy.Current.CanUseBooster(BoosterKind.Shuffle))
            {
                if (hud != null) hud.ShowNotEnoughCoins(BoosterKind.Shuffle);
                return;
            }
            if (!shuffle.TryActivate()) return;

            KillPresentation();
            if (noMoves != null) noMoves.Hide();
        }

        /// <summary>Free, unlimited undo of the latest move (only while playing).</summary>
        public void Undo()
        {
            if (session == null) return;
            UseBooster(BoosterKind.Undo, transfers.TryUndo); // nothing to undo = nothing charged
        }

        /// <summary>
        /// Immediate restart: cancels every animation and celebration, restores the initial board, completion states
        /// and JSON layout, clears history and selection. The level is playable again right away.
        /// </summary>
        public void Restart() => TryRestart();

        // True when the restart is handled: done, or refused by the gate because the player is leaving (no life left).
        private bool TryRestart()
        {
            if (session == null || (shuffle != null && shuffle.IsShuffling)) return false;
            if (restartGate != null && !restartGate()) return true;
            ResetBoard(() =>
            {
                shuffle?.Cancel();             // leaves shuffle selection, every view at rest, before the layout is restored
                booster?.ResetToLevelLayout(); // stops an insertion, back to the JSON slots and scale
                session.Restart();             // ball distribution, completion, history; removes added bottles
            }, restoreLayout: true);
            Debug.Log("Level restarted.");
            return true;
        }

        // Out of Moves Try Again: the same restart (a lost attempt costs a life through the gate); if it couldn't run,
        // the panel accepts a choice again instead of staying locked.
        private void HandleTryAgain()
        {
            if (!TryRestart() && noMoves != null) noMoves.Unlock();
        }

        /// <summary>Applies any snapshot of this board (debug tools) with the same cleanup as restart.</summary>
        public void RestoreSnapshot(BoardSnapshot snapshot)
        {
            if (session == null) return;
            ResetBoard(() => session.Restore(snapshot), restoreLayout: false);
        }

        private void ResetBoard(Action applyModel, bool restoreLayout)
        {
            HideResults();
            applyModel();
            if (restoreLayout) boardView.RestoreInitialLayout();
            // Snaps every view to the model and tells the session nothing is animating, which re-publishes a
            // terminal result if the restored state is one.
            transfers.Resync();
        }

        private void HandleResultReady(GameSessionState state)
        {
            KillPresentation();
            Debug.Log(state == GameSessionState.Won ? "Level solved!" : "No available moves.");
            if (settings == null)
            {
                Debug.LogError($"{name}: GameSessionController has no settings assigned.", this);
                return;
            }

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            if (state == GameSessionState.Won && !celebrateWin && winContinuation != null)
            {
                seq.AppendCallback(() => winContinuation());
            }
            else if (state == GameSessionState.Won)
            {
                seq.AppendInterval(settings.ConfettiDelay);
                seq.AppendCallback(PlayConfetti);
                seq.AppendInterval(settings.ConfettiLeadTime);
                seq.AppendCallback(() =>
                {
                    if (winContinuation != null) winContinuation();
                    else if (winResult != null)
                    {
                        winResult.SetReward(winReward);
                        winResult.Show();
                    }
                });
            }
            else
            {
                seq.AppendInterval(settings.NoMovesDelay);
                seq.AppendCallback(() =>
                {
                    if (noMoves == null) return;
                    noMoves.SetContinueAvailable(CanContinueAfterLoss); // no valid placement even after shrinking: Continue is off
                    noMoves.Show();
                });
            }
            seq.OnComplete(() => presentation = null);
            presentation = seq;
        }

        private void PlayConfetti()
        {
            if (confetti == null) return;
            confetti.Play(worldCamera != null ? worldCamera : Camera.main);
        }

        private void ReturnToMainMenu()
        {
            if (!Application.CanStreamedLevelBeLoaded(mainMenuScene))
            {
                Debug.LogError($"{name}: main menu scene '{mainMenuScene}' is not in Build Settings. Restarting the level instead.", this);
                Restart();
                return;
            }

            KillPresentation();
            SceneTransition.TryLoad(mainMenuScene); // iris; ignored while a transition already runs
        }

        private void HideResults()
        {
            KillPresentation();
            if (confetti != null) confetti.StopImmediate();
            if (winResult != null) winResult.HideImmediate();
            if (noMoves != null) noMoves.HideImmediate();
        }

        private void KillPresentation()
        {
            presentation?.Kill();
            presentation = null;
        }
    }
}
