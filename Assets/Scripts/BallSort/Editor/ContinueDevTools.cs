using UnityEditor;
using UnityEngine;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Temporary stand-in for the future loss panel's "Continue with Extra Bottle" button: in Play Mode, once a level
    /// reaches No Available Moves, Tools ▸ Ball Sort ▸ Continue After Loss (Extra Bottle) calls the same entry point the
    /// panel will (<see cref="GameSessionController.ContinueAfterLossWithExtraBottle"/>). Editor only; nothing in the game.
    /// </summary>
    public static class ContinueDevTools
    {
        private const string MenuPath = "Tools/Ball Sort/Continue After Loss (Extra Bottle)";

        [MenuItem(MenuPath)]
        public static void Continue()
        {
            var controller = Object.FindFirstObjectByType<GameSessionController>();
            if (controller == null)
            {
                Debug.LogWarning("[Continue] No level is running.");
                return;
            }
            bool done = controller.ContinueAfterLossWithExtraBottle();
            Debug.Log(done
                ? "[Continue] Continued with an extra bottle."
                : $"[Continue] Not possible now (state: {controller.Session?.State}; it needs No Available Moves, an idle board and room for a bottle).");
        }

        [MenuItem(MenuPath, true)]
        private static bool CanContinue() => Application.isPlaying;
    }
}
