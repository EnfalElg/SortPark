using System.Collections.Generic;
using System.Linq;
using BallSort.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.Tests
{
    /// <summary>
    /// The local player profile (rules and persistence), the profile art catalog, the Lilita One font everywhere, and the
    /// Main Menu wiring of the shared top bar and profile popups. Run Tools ▸ Ball Sort ▸ Set Up Profile, Out of Moves
    /// and Font first.
    /// </summary>
    public class ProfileAndFontTests
    {
        private const string Hint = "Run Tools ▸ Ball Sort ▸ Set Up Profile, Out of Moves and Font.";

        private static PlayerProfile NewProfile(IKeyValueStore store) =>
            new PlayerProfile(store, "avatar_a", "frame_a", id => id.StartsWith("avatar_"), id => id.StartsWith("frame_"));

        // ------------------------------------------------------------ profile rules

        [Test]
        public void FirstLaunch_UsesTheDefaults_WithoutCreatingAnything()
        {
            var store = new MemoryKeyValueStore();
            PlayerProfile profile = NewProfile(store);
            Assert.AreEqual("Player", profile.Name);
            Assert.AreEqual("avatar_a", profile.AvatarId);
            Assert.AreEqual("frame_a", profile.FrameId);
            Assert.IsFalse(store.HasKey(PlayerProfile.NameKey), "Reading never writes.");
        }

        [Test]
        public void Save_StoresIdsAndName_AndSurvivesARestart()
        {
            var store = new MemoryKeyValueStore();
            int changes = 0;
            void Count() => changes++;
            PlayerProfile.Changed += Count;
            try
            {
                Assert.IsTrue(NewProfile(store).TrySave("  Eylül   Şahin ", "avatar_b", "frame_c", out string error), error);
            }
            finally
            {
                PlayerProfile.Changed -= Count;
            }
            Assert.AreEqual(1, changes, "Views are told once.");
            Assert.AreEqual(1, store.SaveCount, "Written to disk.");

            PlayerProfile reopened = NewProfile(store); // a new launch reads the same save
            Assert.AreEqual("Eylül Şahin", reopened.Name, "Trimmed, inner spaces collapsed, Turkish letters kept.");
            Assert.AreEqual("avatar_b", reopened.AvatarId);
            Assert.AreEqual("frame_c", reopened.FrameId);
            Assert.AreEqual("avatar_b", store.GetString(PlayerProfile.AvatarKey, null), "Stable ids are stored, not list indices.");
        }

        [Test]
        public void InvalidNames_AreRejected_AndNothingIsWritten()
        {
            var store = new MemoryKeyValueStore();
            PlayerProfile profile = NewProfile(store);
            foreach (string bad in new[] { null, "", "   ", "\t\n", new string('a', PlayerProfile.MaxNameLength + 1) })
            {
                Assert.IsFalse(profile.TrySave(bad, "avatar_b", "frame_b", out string error), $"'{bad}' must be refused.");
                Assert.IsFalse(string.IsNullOrEmpty(error));
            }
            Assert.IsFalse(store.HasKey(PlayerProfile.NameKey) || store.HasKey(PlayerProfile.AvatarKey), "A refused save writes nothing.");

            Assert.IsTrue(PlayerProfile.TryNormalizeName(new string('ğ', PlayerProfile.MaxNameLength), out string longest, out _), "The limit itself is allowed.");
            Assert.AreEqual(PlayerProfile.MaxNameLength, longest.Length);
            Assert.IsTrue(PlayerProfile.TryNormalizeName("İpek Çağ", out string turkish, out _));
            Assert.AreEqual("İpek Çağ", turkish);
            Assert.IsTrue(PlayerProfile.TryNormalizeName("A\u0000b​c", out string cleaned, out _));
            Assert.AreEqual("Abc", cleaned, "Control and invisible format characters are dropped.");
        }

        [Test]
        public void UnknownIds_FallBackToTheDefaults()
        {
            var store = new MemoryKeyValueStore();
            store.SetString(PlayerProfile.AvatarKey, "removed_avatar");
            store.SetString(PlayerProfile.FrameKey, "frame_still_here");
            PlayerProfile profile = NewProfile(store);
            Assert.AreEqual("avatar_a", profile.AvatarId, "Art removed from the catalog: the default shows.");
            Assert.AreEqual("frame_still_here", profile.FrameId);
            Assert.IsTrue(profile.TrySave("Ada", "nope", "nope", out _));
            Assert.AreEqual("avatar_a", store.GetString(PlayerProfile.AvatarKey, null));
        }

        [Test]
        public void Profile_IsUntouchedByTheEconomyAndProgression_AndHasNoLevelOfItsOwn()
        {
            var store = new MemoryKeyValueStore();
            Assert.IsTrue(NewProfile(store).TrySave("Ada", "avatar_b", "frame_b", out _));
            var economy = new PlayerEconomy(store, new EconomyRules(), new SystemEconomyClock());
            economy.LoseLife();
            economy.ResetToNewProfile();
            new LevelProgress(store).SetCurrentLevel(37);
            PlayerProfile profile = NewProfile(store);
            Assert.AreEqual("Ada", profile.Name);
            Assert.AreEqual("avatar_b", profile.AvatarId);
            Assert.IsFalse(store.Values.Keys.Any(k => k.StartsWith(PlayerProfile.KeyPrefix) && k.ToLowerInvariant().Contains("level")),
                           "The level always comes from progression.");
        }

        [Test]
        public void Stores_KeepStrings_AndTheDeveloperOverlayNeverWritesThrough()
        {
            var store = new MemoryKeyValueStore();
            store.SetString("k", "değer");
            Assert.IsTrue(store.HasKey("k"));
            Assert.AreEqual("değer", store.GetString("k", null));
            var overlay = new OverlayKeyValueStore(store);
            Assert.AreEqual("değer", overlay.GetString("k", null));
            overlay.SetString("k", "test");
            Assert.AreEqual("test", overlay.GetString("k", null));
            Assert.AreEqual("değer", store.GetString("k", null));
            overlay.DeleteKey("k");
            Assert.AreEqual("fallback", overlay.GetString("k", "fallback"));
            store.DeleteKey("k");
            Assert.IsFalse(store.HasKey("k"));
        }

        // ------------------------------------------------------------ art catalog

        [Test]
        public void Catalog_HasUniqueStableIds_AndValidDefaults()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ProfileArtCatalog>(ProfileUiSetup.ProfileArtPath);
            Assert.IsNotNull(catalog, Hint);
            Assert.AreSame(catalog, Resources.Load<ProfileArtCatalog>(ProfileArtCatalog.ResourceName), "Every scene reads it from Resources.");
            Assert.GreaterOrEqual(catalog.Avatars.Count, 3);
            Assert.GreaterOrEqual(catalog.Frames.Count, 6);
            foreach (IReadOnlyList<ProfileArtCatalog.Item> list in new[] { catalog.Avatars, catalog.Frames })
            {
                Assert.IsTrue(list.All(i => i != null && !string.IsNullOrWhiteSpace(i.id) && i.sprite != null), "Every entry has an id and art.");
                Assert.AreEqual(list.Count, list.Select(i => i.id).Distinct().Count(), "Ids are unique.");
            }
            Assert.IsTrue(catalog.HasAvatar(catalog.DefaultAvatarId));
            Assert.IsTrue(catalog.HasFrame(catalog.DefaultFrameId));
            Assert.AreNotSame(catalog.Avatar(catalog.DefaultAvatarId), catalog.Frame(catalog.DefaultFrameId), "Avatars and frames are separate art.");
            Assert.IsNotNull(catalog.AvatarMask, "The avatar is clipped inside its frame.");
            Assert.IsTrue(catalog.Avatars.Select(a => a.sprite).Intersect(catalog.Frames.Select(f => f.sprite)).Count() == 0);
        }

        // ------------------------------------------------------------ font

        private static Font Lilita => AssetDatabase.LoadAssetAtPath<Font>(ProfileUiSetup.LilitaPath);

        [Test]
        public void LilitaOne_IsTheGameFont_WithFallbacksForMissingGlyphs()
        {
            Assert.IsNotNull(Lilita);
            var settings = Resources.Load<UiFontSettings>(UiFontSettings.ResourceName);
            Assert.IsNotNull(settings, Hint);
            Assert.AreSame(Lilita, settings.Main, "Code-built text uses Lilita One.");
            Assert.AreSame(Lilita, GameFonts.Or(null));
            Assert.AreSame(Lilita, GameFonts.Or(GameFonts.Builtin), "The old default is replaced.");

            var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(ProfileUiSetup.LilitaPath);
            CollectionAssert.Contains(importer.fontNames, "Titan One", "Turkish ğ ş İ and ₺ are not in Lilita One: they fall back.");
            Assert.IsTrue(importer.fontReferences.Any(f => f != null && f.name.StartsWith("TitanOne")), "The fallback font ships with the game.");

            foreach (string path in new[] { "Assets/Resources/EconomySettings.asset", "Assets/Data/ShopSettings.asset",
                                            "Assets/Data/LeaderboardSettings.asset", "Assets/Data/TutorialSettings.asset" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                Assert.IsNotNull(asset, path);
                Assert.AreSame(Lilita, new SerializedObject(asset).FindProperty("font").objectReferenceValue, path);
            }
        }

        [Test]
        public void EveryTextInTheScenesAndPrefabs_UsesLilitaOne()
        {
            var offenders = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Collect(prefab, path, offenders);
            }
            foreach (string scenePath in new[] { GameSessionSetup.MainMenuScenePath, GameSessionSetup.GameScenePath })
            {
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                try
                {
                    foreach (GameObject root in scene.GetRootGameObjects()) Collect(root, scenePath, offenders);
                }
                finally
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
            CollectionAssert.IsEmpty(offenders);
        }

        private static void Collect(GameObject root, string where, List<string> offenders)
        {
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                if (text.font != Lilita) offenders.Add($"{where}: {text.name} uses {(text.font != null ? text.font.name : "no font")}");
                else if (text.fontStyle == FontStyle.Bold) offenders.Add($"{where}: {text.name} is faux bold");
            }
            foreach (TextMesh mesh in root.GetComponentsInChildren<TextMesh>(true))
            {
                if (mesh.font != Lilita) offenders.Add($"{where}: TextMesh {mesh.name}");
                else if (mesh.GetComponent<MeshRenderer>().sharedMaterial != Lilita.material) offenders.Add($"{where}: TextMesh {mesh.name} material");
            }
        }

        // ------------------------------------------------------------ Main Menu wiring

        [Test]
        public void MainMenu_HasOneSharedTopBar_OutsideThePages_AndTheProfilePopups()
        {
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                MenuTopBar[] bars = roots.SelectMany(r => r.GetComponentsInChildren<MenuTopBar>(true)).ToArray();
                Assert.AreEqual(1, bars.Length, Hint);
                MenuTopBar bar = bars[0];
                MenuPages pages = roots.SelectMany(r => r.GetComponentsInChildren<MenuPages>(true)).Single();
                Assert.AreSame(pages.transform, bar.transform.parent, "The bar is on the menu canvas, not inside a page.");
                foreach (MenuPages.Page page in pages.Pages)
                    Assert.Greater(bar.transform.GetSiblingIndex(), page.root.GetSiblingIndex(), $"Drawn above the {page.section} page.");

                Assert.AreEqual(1, roots.SelectMany(r => r.GetComponentsInChildren<CurrencyBarView>(true)).Count(), "One coins / lives display.");
                Assert.IsTrue(bar.Currency.transform.IsChildOf(bar.transform));
                Assert.IsNotNull(bar.Currency.CoinsLabel);
                Assert.IsNotNull(bar.Currency.LivesLabel);
                Assert.IsNotNull(bar.Currency.GetComponent<EconomyBarPresenter>(), "Fed by the one economy (with the life countdown).");
                Assert.IsNotNull(new SerializedObject(bar.Currency.GetComponent<EconomyBarPresenter>()).FindProperty("livesTimer").objectReferenceValue);

                Assert.IsNotNull(bar.ProfileButton);
                Assert.IsNotNull(bar.Avatar);
                Assert.IsTrue(new SerializedObject(bar.Avatar).FindProperty("followSavedProfile").boolValue);
                Assert.IsNotNull(bar.ProfilePanel);
                Assert.IsNotNull(bar.ProfilePanel.EditPanel);
                Assert.IsNotNull(bar.SettingsButton);
                Assert.IsTrue(bar.SettingsButton.transform.IsChildOf(bar.transform), "Settings lives in the shared bar.");

                SettingsPanelView settings = roots.SelectMany(r => r.GetComponentsInChildren<SettingsPanelView>(true)).Single();
                Assert.AreSame(bar.SettingsButton, new SerializedObject(settings).FindProperty("openButton").objectReferenceValue,
                               "The settings button keeps opening the settings panel.");
                Assert.AreSame(pages.transform, settings.transform.parent, "The settings panel works on every page.");
                foreach (MenuPages.Page page in pages.Pages)
                    Assert.IsFalse(settings.transform.IsChildOf(page.root));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void ContinuePrice_Is900_AndBoosterPricesAreUnchanged()
        {
            var settings = Resources.Load<EconomySettings>(EconomySettings.ResourceName);
            Assert.AreEqual(900, settings.ContinuePrice);
            Assert.AreEqual(900, settings.ToRules().ContinuePrice);
            Assert.AreEqual(300, settings.BoosterPrice, "Regular booster prices are untouched.");
        }
    }
}
