using System;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Access to the player's economy from any scene. Not a manager: <see cref="Current"/> is a stateless
    /// <see cref="PlayerEconomy"/> view over the one save (<see cref="GameSaveStore"/>), so every caller sees the same
    /// coins, lives and boosters, and UI follows <see cref="PlayerEconomy.Changed"/>.
    /// </summary>
    public static class Economy
    {
        private static EconomySettings settings;
        private static bool settingsLoaded;

        /// <summary>Tests: replace the wall clock (null = real UTC time).</summary>
        internal static IEconomyClock ClockOverrideForTests;

        public static EconomySettings Settings
        {
            get
            {
                if (!settingsLoaded)
                {
                    settings = Resources.Load<EconomySettings>(EconomySettings.ResourceName);
                    settingsLoaded = true;
                    if (settings == null)
                        Debug.LogWarning("Economy: Resources/EconomySettings is missing; default numbers are used. " +
                                         "Run Tools ▸ Ball Sort ▸ Set Up Economy, Shop and Leaderboard.");
                }
                return settings;
            }
        }

        public static IEconomyClock Clock => ClockOverrideForTests ?? new SystemEconomyClock();

        public static PlayerEconomy Current =>
            new PlayerEconomy(GameSaveStore.Current, Settings != null ? Settings.ToRules() : new EconomyRules(), Clock);

        public static DifficultyTable Difficulty => Settings != null ? Settings.Difficulty : DifficultyTable.Default;

        /// <summary>Whether lives apply to <paramref name="level"/> (onboarding levels are free when so configured).</summary>
        public static bool LivesApplyTo(int level)
        {
            bool onboarding = OnboardingRules.IsOnboardingLevel(level, OnboardingRules.LastOnboardingLevel);
            bool onboardingFree = Settings == null || Settings.OnboardingIsFree;
            return !(onboarding && onboardingFree);
        }

        /// <summary>"mm:ss" (or "h:mm:ss").</summary>
        public static string FormatTime(int seconds)
        {
            var span = TimeSpan.FromSeconds(Mathf.Max(0, seconds));
            return span.TotalHours >= 1 ? $"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}" : $"{span.Minutes:00}:{span.Seconds:00}";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            settings = null;
            settingsLoaded = false;
            ClockOverrideForTests = null;
        }
    }
}
