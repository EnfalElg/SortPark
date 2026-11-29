using System.Collections.Generic;
using System.IO;
using System.Linq;
using BallSort.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// The shipped onboarding content against the real project data: level catalog, tutorial settings (every guided move
    /// must be legal on its real level), introduction mapping, scene wiring and the developer reset tools.
    /// </summary>
    public class OnboardingContentTests
    {
        private static LevelCatalog Catalog => AssetDatabase.LoadAssetAtPath<LevelCatalog>(OnboardingSetup.CatalogPath);
        private static TutorialSettings Tutorials => AssetDatabase.LoadAssetAtPath<TutorialSettings>(OnboardingSetup.TutorialPath);
        private static ProgressionSettings Progression => AssetDatabase.LoadAssetAtPath<ProgressionSettings>(OnboardingSetup.ProgressionPath);

        private static LevelData Load(int number)
        {
            Assert.IsTrue(Catalog.TryGet(number, out TextAsset json), $"Level {number} is not in the catalog.");
            Assert.IsTrue(LevelJsonLoader.TryParse(json.text, out LevelData level, out string error), error);
            return level;
        }

        private static LevelValidationContext RealContext()
        {
            var colors = AssetDatabase.LoadAssetAtPath<ColorCatalog>("Assets/Data/ColorCatalog.asset");
            var sprites = AssetDatabase.LoadAssetAtPath<BottleSpriteSet>("Assets/Data/BottleSprites.asset");
            return new LevelValidationContext(colors.CreateIdSet(), TestLevels.MagazineContext.BottleTypes, sprites.CreateCapacitySet());
        }

        [Test]
        public void Assets_ExistAndAreWired()
        {
            Assert.IsNotNull(Catalog, "Run Tools ▸ Ball Sort ▸ Set Up Onboarding and Tutorials.");
            Assert.IsNotNull(Tutorials);
            Assert.IsNotNull(Progression);
            Assert.AreSame(Catalog, Progression.Catalog);
            Assert.AreEqual(9, Progression.LastOnboardingLevel);
        }

        [Test]
        public void Catalog_ListsExactlyTheLevelFiles_ByNumber()
        {
            var files = Directory.GetFiles(LevelCatalog.LevelsFolder, "*.json")
                .Select(Path.GetFileName)
                .Where(f => LevelCatalog.TryParseNumber(f, out _))
                .ToList();
            Assert.AreEqual(files.Count, Catalog.Entries.Count, "Every sp_level file is in the catalog (re-run Rebuild Level Catalog).");
            foreach (LevelCatalog.Entry entry in Catalog.Entries)
            {
                Assert.AreEqual(LevelCatalog.FileNameFor(entry.number), Path.GetFileName(AssetDatabase.GetAssetPath(entry.json)),
                    "Each number points at its own file.");
            }
            for (int n = 1; n <= 9; n++) Assert.IsTrue(Catalog.Contains(n), $"Onboarding level {n} must exist.");
            Assert.IsFalse(Catalog.Contains(Catalog.HighestNumber + 1), "Missing levels are absent, not substituted.");
        }

        [Test]
        public void CatalogLevels_AreValid()
        {
            LevelValidationContext context = RealContext();
            foreach (LevelCatalog.Entry entry in Catalog.Entries)
            {
                Assert.IsTrue(LevelJsonLoader.TryParse(entry.json.text, out LevelData level, out string error), $"{entry.number}: {error}");
                CollectionAssert.IsEmpty(LevelValidator.Validate(level, context), $"Level {entry.number}");
            }
        }

        [Test]
        public void FileNameConvention_IsParsed()
        {
            Assert.IsTrue(LevelCatalog.TryParseNumber("sp_level_021.json", out int n));
            Assert.AreEqual(21, n);
            Assert.IsFalse(LevelCatalog.TryParseNumber("level_1.json", out _));
            Assert.AreEqual("sp_level_007.json", LevelCatalog.FileNameFor(7));
        }

        [Test]
        public void MissingLevels_ExplainWhy_BrokenReferenceVersusAbsent()
        {
            var json = new TextAsset("{}");
            LevelCatalog catalog = LevelCatalog.Create(new[]
            {
                new LevelCatalog.Entry { number = 1, json = json },
                new LevelCatalog.Entry { number = 2, json = null }, // a replaced file whose GUID changed
            });
            try
            {
                Assert.IsEmpty(catalog.DescribeMissing(1));
                StringAssert.Contains("reference is broken", catalog.DescribeMissing(2));
                StringAssert.Contains("Rebuild Level Catalog", catalog.DescribeMissing(2));
                StringAssert.Contains("not in the level catalog", catalog.DescribeMissing(3));
                StringAssert.Contains("sp_level_003.json", catalog.DescribeMissing(3));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(json);
            }
        }

        [Test]
        public void GuidedMoves_AreLegalOnTheirRealLevels_InOrder()
        {
            foreach (TutorialSettings.LevelGuide guide in Tutorials.LevelGuides)
            {
                LevelData level = Load(guide.level);
                Board board = BoardFactory.Create(level);
                var session = new GameSession(board, BoardFactory.CreateTransferRule(level, board));
                foreach (TutorialSettings.GuidedMove move in guide.guidedMoves)
                {
                    Assert.IsTrue(board.TryGetBottle(move.sourceBottleId, out Bottle source), $"L{guide.level}: no '{move.sourceBottleId}'.");
                    Assert.IsTrue(board.TryGetBottle(move.destinationBottleId, out Bottle destination), $"L{guide.level}: no '{move.destinationBottleId}'.");
                    Assert.IsTrue(session.CanSelect(source), $"L{guide.level}: '{source.Id}' can't be picked up.");
                    Assert.IsTrue(session.Preview(source, destination).IsAllowed, $"L{guide.level}: {source.Id} -> {destination.Id} is not legal.");
                    Assert.IsTrue(session.Execute(source, destination).Succeeded);
                }
                Assert.IsTrue(MoveAvailability.HasAnyLegalMove(board, new MovePlanner(BoardFactory.CreateTransferRule(level, board))) ||
                              session.State == GameSessionState.Won,
                    $"L{guide.level}: the guided moves must never leave the level stuck.");
            }
        }

        [Test]
        public void BasicGuidance_CoversLevels1To4_AndStopsAtLevel5()
        {
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4 }, Tutorials.BasicTutorialLevels());
            for (int level = 5; level <= 11; level++)
                Assert.IsFalse(Tutorials.TryGetLevelGuide(level, out _), $"Level {level} plays without basic guidance.");
            Assert.IsTrue(Tutorials.TryGetLevelGuide(1, out TutorialSettings.LevelGuide first));
            Assert.IsFalse(first.showDestinationHints, "Level 1 teaches picking up only.");
            for (int level = 2; level <= 4; level++)
            {
                Assert.IsTrue(Tutorials.TryGetLevelGuide(level, out TutorialSettings.LevelGuide guide));
                Assert.IsTrue(guide.showDestinationHints, $"Level {level} shows the check / X hints.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(guide.hintMessage));
            }
        }

        [Test]
        public void Introductions_AreMappedToTheirLevels()
        {
            var expected = new Dictionary<int, Mechanic>
            {
                { 11, Mechanic.MysteryBall }, { 21, Mechanic.Curtain }, { 31, Mechanic.LockedCabinet },
                { 51, Mechanic.ColorReader }, { 71, Mechanic.MagazineBottle }, { 91, Mechanic.PressureButton }
            };
            Assert.AreEqual(expected.Count, Tutorials.BlockerIntros.Count);
            Assert.AreEqual(Tutorials.IntroIds().Count, Tutorials.IntroIds().Distinct().Count(), "Introduction ids are unique.");
            foreach (KeyValuePair<int, Mechanic> pair in expected)
            {
                List<TutorialSettings.BlockerIntro> intros = Tutorials.IntrosForLevel(pair.Key);
                Assert.AreEqual(1, intros.Count, $"Level {pair.Key}");
                Assert.AreEqual(pair.Value, intros[0].mechanic);
                Assert.IsFalse(string.IsNullOrWhiteSpace(intros[0].title));
                Assert.IsFalse(string.IsNullOrWhiteSpace(intros[0].description));
            }
            foreach (int other in new[] { 1, 2, 5, 7, 8, 22, 50 })
                CollectionAssert.IsEmpty(Tutorials.IntrosForLevel(other), $"No introduction on level {other}.");
        }

        [Test]
        public void IntroductionLevels_ContainTheirMechanic()
        {
            foreach (TutorialSettings.BlockerIntro intro in Tutorials.BlockerIntros)
                Assert.IsTrue(MechanicDetector.LevelUses(Load(intro.level), intro.mechanic),
                    $"Level {intro.level} must contain {intro.mechanic} for its introduction.");
        }

        [Test]
        public void MysteryIntroduction_IsOnLevel11_NotLevel7()
        {
            Assert.IsTrue(Tutorials.TryGetIntro("mystery_ball", out TutorialSettings.BlockerIntro mystery));
            Assert.AreEqual(11, mystery.level);
            CollectionAssert.IsEmpty(Tutorials.IntrosForLevel(7));
        }

        [Test]
        public void TransitionAssets_UseTheProjectArt()
        {
            var levelTransitions = AssetDatabase.LoadAssetAtPath<LevelTransitionSettings>(OnboardingSetup.LevelTransitionsPath);
            Assert.IsNotNull(levelTransitions);
            Assert.AreEqual(Vector3.right, levelTransitions.EntranceDirection, "Bottles enter from the right by default.");
            Assert.AreEqual(Vector3.left, levelTransitions.ExitDirection, "...and leave to the left.");

            var sceneTransition = Resources.Load<SceneTransitionSettings>(SceneTransitionSettings.ResourceName);
            Assert.IsNotNull(sceneTransition, "Resources/SceneTransitionSettings");
            Assert.IsNotNull(sceneTransition.IrisMaterial);
            Assert.AreEqual(OnboardingSetup.IrisShaderName, sceneTransition.IrisMaterial.shader.name);
            Assert.IsNotNull(sceneTransition.LoadingSprite);
            Assert.AreEqual(OnboardingSetup.LoadingArtPath, AssetDatabase.GetAssetPath(sceneTransition.LoadingSprite));
            Assert.AreEqual(3375f / 6000f, sceneTransition.LoadingSprite.rect.width / sceneTransition.LoadingSprite.rect.height, 0.01f);
        }

        [Test]
        public void DevTools_ResetOnlyWhatTheySay()
        {
            var store = new MemoryKeyValueStore();
            store.SetInt("BallSort.Audio.MusicOn", 0);
            store.SetInt("Coins", 750);
            new LevelProgress(store).SetCurrentLevel(31);
            var tutorials = new TutorialProgress(store);
            foreach (int level in Tutorials.BasicTutorialLevels()) tutorials.MarkBasicLevelDone(level);
            foreach (string id in Tutorials.IntroIds()) tutorials.MarkIntroSeen(id);

            TutorialDevTools.ResetAllTutorials(store, Tutorials);
            Assert.IsTrue(Tutorials.BasicTutorialLevels().All(l => !tutorials.IsBasicLevelDone(l)));
            Assert.IsTrue(Tutorials.IntroIds().All(id => !tutorials.IsIntroSeen(id)));
            Assert.AreEqual(31, new LevelProgress(store).CurrentLevel, "Tutorial reset keeps level progress.");
            Assert.AreEqual(0, store.GetInt("BallSort.Audio.MusicOn", 1));
            Assert.AreEqual(750, store.GetInt("Coins", 0));

            TutorialDevTools.SetSavedLevel(store, 5);
            Assert.AreEqual(5, new LevelProgress(store).CurrentLevel, "The explicit saved-progress tool changes the save.");
        }

        [Test]
        public void LevelSelector_NeverTouchesTheSave()
        {
            var real = new PlayerPrefsStore();
            int savedBefore = new LevelProgress(real).HighestCompletedLevel;
            try
            {
                TutorialDevTools.SelectLevel(51, forceTutorialReplay: true);
                Assert.IsTrue(DeveloperLevelOverride.IsActive);
                Assert.AreEqual(51, DeveloperLevelOverride.Level);
                Assert.IsTrue(DeveloperLevelOverride.ForceTutorialReplay);
                Assert.AreEqual(savedBefore, new LevelProgress(real).HighestCompletedLevel, "Selecting a level never changes saved progress.");
            }
            finally
            {
                TutorialDevTools.ReturnToNormalProgression();
            }
            Assert.IsFalse(DeveloperLevelOverride.IsActive, "Back to normal progression.");
            Assert.AreEqual(savedBefore, new LevelProgress(real).HighestCompletedLevel);
        }

        [Test]
        public void BottomNavigation_IsReverted()
        {
            string menu = File.ReadAllText("Assets/Scenes/MainMenu.unity");
            StringAssert.DoesNotContain("Tab_", menu);
            foreach (string original in new[] { "m_Name: BottomNavigator", "m_Name: Shop", "m_Name: Playground", "m_Name: Leadership", "m_Name: PlayButton" })
                StringAssert.Contains(original, menu, "The original Main Menu objects are back.");
            Assert.IsFalse(File.Exists("Assets/Scripts/BallSort/UI/BottomNavigationBar.cs"));
            StringAssert.DoesNotContain("m_Name: StartupRouter", menu, "Launch routing moved to LoadingScene.");
            StringAssert.Contains("playLabel: {fileID:", menu, "The level label on Play is kept.");
            StringAssert.DoesNotContain("playLabel: {fileID: 0}", menu);
        }

        [Test]
        public void Scenes_AreWired()
        {
            string game = File.ReadAllText("Assets/Scenes/SampleScene.unity");
            string menu = File.ReadAllText("Assets/Scenes/MainMenu.unity");
            string progressionGuid = AssetDatabase.AssetPathToGUID(OnboardingSetup.ProgressionPath);
            string tutorialGuid = AssetDatabase.AssetPathToGUID(OnboardingSetup.TutorialPath);
            StringAssert.Contains("m_Name: LevelFlow", game);
            StringAssert.Contains(progressionGuid, game);
            StringAssert.Contains(tutorialGuid, game);
            string loading = File.ReadAllText(OnboardingSetup.LoadingScenePath);
            StringAssert.DoesNotContain("m_Name: StartupRouter", menu, "The menu never redirects.");
            StringAssert.Contains("m_Name: StartupRouter", loading);
            StringAssert.Contains(progressionGuid, loading);
            Assert.AreEqual(OnboardingSetup.LoadingScenePath, EditorBuildSettings.scenes.First(s => s.enabled).path,
                "LoadingScene is the launch scene: its router decides where the player goes.");
        }
    }
}
