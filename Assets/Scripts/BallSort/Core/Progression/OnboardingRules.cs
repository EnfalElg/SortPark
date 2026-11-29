using System;

namespace BallSort
{
    /// <summary>What happens once a level has been won.</summary>
    public enum WinContinuation
    {
        /// <summary>Normal flow: the existing win result screen (tap to return to the main menu).</summary>
        ShowResultScreen,

        /// <summary>Onboarding: load the next level right after the celebration, no interaction.</summary>
        AutoAdvanceToNextLevel,

        /// <summary>Onboarding finished (or its next level is missing): go to the main menu without interaction.</summary>
        ReturnToMainMenu
    }

    /// <summary>
    /// The onboarding flow decisions, engine-free: Levels 1..<c>lastOnboardingLevel</c> are played back to back without
    /// the main menu; afterwards the normal main-menu flow applies. A missing level file is never substituted.
    /// </summary>
    public static class OnboardingRules
    {
        /// <summary>
        /// The onboarding is exactly Levels 1-9: winning Level 1..8 loads the next level, winning Level 9 returns to the main
        /// menu, and Level 10 onward uses the normal flow. Deliberately a constant, not a tuning value.
        /// </summary>
        public const int LastOnboardingLevel = 9;

        public static bool IsOnboardingLevel(int level, int lastOnboardingLevel) =>
            level >= LevelProgress.FirstLevel && level <= lastOnboardingLevel;

        /// <summary>On app launch: skip the main menu and go straight into the current level?</summary>
        public static bool ShouldStartInGame(int currentLevel, int lastOnboardingLevel, Func<int, bool> levelExists)
        {
            if (levelExists == null) throw new ArgumentNullException(nameof(levelExists));
            return IsOnboardingLevel(currentLevel, lastOnboardingLevel) && levelExists(currentLevel);
        }

        /// <param name="wonLevel">The progression level that was just won.</param>
        public static WinContinuation AfterWin(int wonLevel, int lastOnboardingLevel, Func<int, bool> levelExists)
        {
            if (levelExists == null) throw new ArgumentNullException(nameof(levelExists));
            if (!IsOnboardingLevel(wonLevel, lastOnboardingLevel)) return WinContinuation.ShowResultScreen;
            if (wonLevel >= lastOnboardingLevel) return WinContinuation.ReturnToMainMenu;
            return levelExists(wonLevel + 1) ? WinContinuation.AutoAdvanceToNextLevel : WinContinuation.ReturnToMainMenu;
        }
    }
}
