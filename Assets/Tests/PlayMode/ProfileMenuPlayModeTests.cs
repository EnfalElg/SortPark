using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>
    /// The Main Menu's shared top bar and the Profile / Edit Profile popups in the real scene: the bar on every page,
    /// live coins and lives, the saved profile shown everywhere, preview, save, cancel and persistence across a restart.
    /// </summary>
    public class ProfileMenuPlayModeTests
    {
        private const float Timeout = 6f;
        private MemoryKeyValueStore store;

        private MenuTopBar Bar => Object.FindFirstObjectByType<MenuTopBar>();
        private MenuPages Pages => Object.FindFirstObjectByType<MenuPages>();
        private ProfilePanel ProfilePanel => Bar.ProfilePanel;
        private EditProfilePanel Editor => Bar.ProfilePanel.EditPanel;
        private static ProfileArtCatalog Catalog => Profile.Catalog;

        [SetUp]
        public void SetUp()
        {
            store = new MemoryKeyValueStore();
            GameSaveStore.OverrideForTests(store);
            StartupRouter.EndLaunchForTests();
            DeveloperLevelOverride.Clear();
            new LevelProgress(store).SetCurrentLevel(24);
        }

        [TearDown]
        public void TearDown() => GameSaveStore.OverrideForTests(null);

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float t = 0f;
            while (!condition() && t < Timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(condition(), $"Timed out waiting for {what}.");
        }

        private static IEnumerator LoadMenu()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;
            yield return WaitUntil(() => Object.FindFirstObjectByType<MenuTopBar>() != null, "the main menu");
        }

        private IEnumerator OpenProfile()
        {
            Bar.ProfileButton.onClick.Invoke();
            yield return WaitUntil(() => ProfilePanel.IsOpen && !ProfilePanel.IsAnimating, "the profile panel");
        }

        private IEnumerator OpenEditor()
        {
            yield return OpenProfile();
            ProfilePanel.EditButton.onClick.Invoke();
            yield return WaitUntil(() => Editor.IsOpen && !Editor.IsAnimating, "the edit panel");
        }

        [UnityTest]
        public IEnumerator TopBar_StaysVisibleOnHomeShopAndLeaderboard_WithLiveCoinsAndLives()
        {
            yield return LoadMenu();
            foreach (MenuNavigation.Section section in new[] { MenuNavigation.Section.Shop, MenuNavigation.Section.Leaderboard, MenuNavigation.Section.Home })
            {
                Assert.IsTrue(Pages.Show(section, animate: false));
                yield return null;
                Assert.IsTrue(Bar.gameObject.activeInHierarchy, $"Visible on {section}.");
                Assert.Greater(Bar.transform.GetSiblingIndex(), Pages.RootOf(section).GetSiblingIndex(), $"Drawn above the {section} page.");
                Assert.AreEqual(1, Object.FindObjectsByType<CurrencyBarView>(FindObjectsSortMode.None).Length, "One shared bar, no page copies.");
                Assert.IsTrue(Bar.ProfileButton.interactable && Bar.SettingsButton.interactable);
            }

            PlayerEconomy economy = Economy.Current;
            Assert.AreEqual(UiKit.FormatNumber(economy.Coins), Bar.Currency.CoinsLabel.text);
            economy.AddCoins(250);
            Assert.AreEqual(UiKit.FormatNumber(economy.Coins), Bar.Currency.CoinsLabel.text, "Coins follow the economy.");
            economy.LoseLife();
            StringAssert.StartsWith(economy.Lives.ToString(), Bar.Currency.LivesLabel.text, "Lives follow the lives system.");
            var presenter = Bar.Currency.GetComponent<EconomyBarPresenter>();
            StringAssert.IsMatch(@"^\d+:\d\d$", presenter.TimerText, "The regeneration countdown is kept.");

            // Every text on every page, including the ones the Shop and Leaderboard build in code, uses Lilita One.
            Text[] texts = Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.Greater(texts.Length, 20);
            CollectionAssert.IsEmpty(texts.Where(t => !t.font.name.StartsWith("LilitaOne")).Select(t => t.name + ": " + t.font.name));
        }

        [UnityTest]
        public IEnumerator SettingsButton_OpensTheSettingsPanel_OnAnyPage()
        {
            yield return LoadMenu();
            Pages.Show(MenuNavigation.Section.Shop, animate: false);
            yield return null;
            var settings = Object.FindObjectsByType<SettingsPanelView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            Bar.SettingsButton.onClick.Invoke();
            Assert.IsTrue(settings.IsShown, "Settings keeps its function from the shared bar.");
            Assert.IsTrue(settings.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator AvatarTap_OpensTheProfile_WithTheSavedProfileAndTheProgressionLevel()
        {
            yield return LoadMenu();
            Assert.AreSame(Catalog.Avatar(Catalog.DefaultAvatarId), Bar.Avatar.AvatarSprite, "Default avatar in the bar.");
            Assert.AreSame(Catalog.Frame(Catalog.DefaultFrameId), Bar.Avatar.FrameSprite, "Default frame around it.");
            yield return OpenProfile();
            Assert.AreEqual("Player", ProfilePanel.HeaderText);
            Assert.AreEqual("Player", ProfilePanel.NameText);
            Assert.AreEqual("24", ProfilePanel.LevelText, "The level comes from progression.");
            Assert.AreSame(Catalog.Avatar(Catalog.DefaultAvatarId), ProfilePanel.Avatar.AvatarSprite);
            Assert.AreSame(Catalog.Frame(Catalog.DefaultFrameId), ProfilePanel.Avatar.FrameSprite);
            Assert.IsTrue(ProfilePanel.GetComponentsInChildren<Text>().All(t => t.font.name.StartsWith("LilitaOne")));

            ProfilePanel.CloseButton.onClick.Invoke();
            yield return WaitUntil(() => !ProfilePanel.IsOpen && !ProfilePanel.IsAnimating, "the panel to close");
            Assert.AreEqual(MenuNavigation.Section.Home, Pages.Current, "Back on the same page.");

            new LevelProgress(store).SetCurrentLevel(31);
            yield return OpenProfile();
            Assert.AreEqual("31", ProfilePanel.LevelText, "Never a stale copy of the level.");
        }

        [UnityTest]
        public IEnumerator PencilAvatarAndFrame_AllOpenTheEditor()
        {
            yield return LoadMenu();
            yield return OpenProfile();
            ProfilePanel.AvatarButton.onClick.Invoke();
            Assert.IsTrue(Editor.IsOpen, "The avatar (and its frame) opens Edit Profile.");
            Assert.IsFalse(ProfilePanel.IsOpen, "Edit Profile replaces the small panel.");
            Editor.CloseButton.onClick.Invoke();
            yield return WaitUntil(() => ProfilePanel.IsOpen && !Editor.IsOpen, "the profile panel to come back");
            yield return Wait(0.4f);
            ProfilePanel.EditButton.onClick.Invoke();
            Assert.IsTrue(Editor.IsOpen, "The pencil opens Edit Profile.");
        }

        [UnityTest]
        public IEnumerator Editing_UpdatesThePreview_AndSaveRefreshesEverything_AndPersists()
        {
            yield return LoadMenu();
            yield return OpenEditor();
            string avatar = Editor.AvatarIds.First(id => id != Catalog.DefaultAvatarId);
            string frame = Editor.FrameIds.First(id => id != Catalog.DefaultFrameId);
            Assert.AreEqual(Catalog.Avatars.Count, Editor.AvatarIds.Count, "Every catalog avatar is offered.");
            Assert.AreEqual(Catalog.Frames.Count, Editor.FrameIds.Count, "Every catalog frame is offered.");

            Editor.SelectAvatar(avatar);
            Assert.AreSame(Catalog.Avatar(avatar), Editor.Preview.AvatarSprite, "The preview follows the avatar at once.");
            Assert.AreSame(Catalog.Frame(Catalog.DefaultFrameId), Editor.Preview.FrameSprite);
            Editor.SelectFrame(frame);
            Assert.AreSame(Catalog.Frame(frame), Editor.Preview.FrameSprite, "...and the frame, around the same avatar.");
            Assert.AreSame(Catalog.Avatar(avatar), Editor.Preview.AvatarSprite);

            Assert.IsFalse(Editor.NameField.interactable, "The name is edited through the pencil.");
            Editor.PencilButton.onClick.Invoke();
            Assert.IsTrue(Editor.NameField.interactable);
            Editor.NameField.text = "Çağla Işık";
            Assert.AreEqual("Player", Profile.Current.Name, "Nothing is saved before Save.");

            Editor.SaveButton.onClick.Invoke();
            PlayerProfile saved = Profile.Current;
            Assert.AreEqual("Çağla Işık", saved.Name);
            Assert.AreEqual(avatar, saved.AvatarId);
            Assert.AreEqual(frame, saved.FrameId);
            Assert.IsFalse(Editor.IsOpen, "Save closes the editor.");
            Assert.AreSame(Catalog.Avatar(avatar), Bar.Avatar.AvatarSprite, "The top bar refreshes.");
            Assert.AreSame(Catalog.Frame(frame), Bar.Avatar.FrameSprite);
            yield return WaitUntil(() => ProfilePanel.IsOpen, "the profile panel to come back");
            Assert.AreEqual("Çağla Işık", ProfilePanel.HeaderText, "The profile panel refreshes.");
            Assert.AreSame(Catalog.Avatar(avatar), ProfilePanel.Avatar.AvatarSprite);

            // A new launch: the scene is loaded again from the same save.
            yield return LoadMenu();
            Assert.AreSame(Catalog.Avatar(avatar), Bar.Avatar.AvatarSprite, "Restored after a restart.");
            Assert.AreSame(Catalog.Frame(frame), Bar.Avatar.FrameSprite);
            yield return OpenProfile();
            Assert.AreEqual("Çağla Işık", ProfilePanel.NameText);
        }

        [UnityTest]
        public IEnumerator Cancel_DiscardsTheDraft_AndKeepsTheSavedProfile()
        {
            Assert.IsTrue(Profile.Current.TrySave("Deniz", Catalog.DefaultAvatarId, Catalog.DefaultFrameId, out _));
            yield return LoadMenu();
            yield return OpenEditor();
            Editor.SelectAvatar(Editor.AvatarIds.Last());
            Editor.SelectFrame(Editor.FrameIds.Last());
            Editor.PencilButton.onClick.Invoke();
            Editor.NameField.text = "Someone Else";
            Editor.CloseButton.onClick.Invoke();
            yield return WaitUntil(() => ProfilePanel.IsOpen && !Editor.IsOpen, "the profile panel");

            PlayerProfile profile = Profile.Current;
            Assert.AreEqual("Deniz", profile.Name, "Nothing saved.");
            Assert.AreEqual(Catalog.DefaultAvatarId, profile.AvatarId);
            Assert.AreEqual(Catalog.DefaultFrameId, profile.FrameId);
            Assert.AreEqual("Deniz", ProfilePanel.NameText);
            Assert.AreSame(Catalog.Avatar(Catalog.DefaultAvatarId), Bar.Avatar.AvatarSprite);

            yield return Wait(0.4f);
            ProfilePanel.EditButton.onClick.Invoke();
            Assert.AreEqual("Deniz", Editor.NameText, "A fresh draft from the saved profile.");
            Assert.AreEqual(Catalog.DefaultAvatarId, Editor.DraftAvatarId);
        }

        [UnityTest]
        public IEnumerator InvalidName_IsRefused_WithAMessage_AndThePanelStaysOpen()
        {
            yield return LoadMenu();
            yield return OpenEditor();
            Editor.PencilButton.onClick.Invoke();
            Editor.NameField.text = "    ";
            Editor.SelectAvatar(Editor.AvatarIds.Last());
            Editor.SaveButton.onClick.Invoke();
            Assert.IsTrue(Editor.IsOpen);
            Assert.IsNotNull(Editor.ErrorText, "The player is told why.");
            Assert.IsFalse(store.HasKey(PlayerProfile.NameKey), "Nothing saved.");
            Assert.AreEqual(PlayerProfile.MaxNameLength, Editor.NameField.characterLimit, "The field enforces the length limit.");
        }
    }
}
