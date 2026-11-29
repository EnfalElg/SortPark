using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Access to the local player profile from any scene, like <see cref="Economy"/>: not a manager, just a stateless
    /// <see cref="PlayerProfile"/> view over the one save (<see cref="GameSaveStore"/>) with the art catalog's defaults.
    /// The level shown on the profile is <see cref="Level"/>, read from progression (never stored on the profile).
    /// </summary>
    public static class Profile
    {
        private static ProfileArtCatalog catalog;
        private static bool catalogLoaded;

        public static ProfileArtCatalog Catalog
        {
            get
            {
                if (!catalogLoaded)
                {
                    catalog = Resources.Load<ProfileArtCatalog>(ProfileArtCatalog.ResourceName);
                    catalogLoaded = true;
                    if (catalog == null)
                        Debug.LogWarning("Profile: Resources/ProfileArt is missing; no avatars or frames. " +
                                         "Run Tools ▸ Ball Sort ▸ Set Up Profile, Out of Moves and Font.");
                }
                return catalog;
            }
        }

        public static PlayerProfile Current =>
            Catalog != null ? Catalog.ProfileFor(GameSaveStore.Current) : new PlayerProfile(GameSaveStore.Current, string.Empty, string.Empty);

        /// <summary>The player's level as progression knows it (the level Play starts: the first one not completed).</summary>
        public static int Level => new LevelProgress(GameSaveStore.Current).CurrentLevel;

        public static Sprite AvatarSprite(string id) => Catalog != null ? Catalog.Avatar(id) : null;
        public static Sprite FrameSprite(string id) => Catalog != null ? Catalog.Frame(id) : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            catalog = null;
            catalogLoaded = false;
        }
    }
}
