using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>The generated ColorReader prefab: composition, artwork, sorting and scene wiring.</summary>
    public class ColorReaderPrefabTests
    {
        private const string PrefabPath = "Assets/Prefabs/ColorReader.prefab";
        private const string LidPrefabPath = "Assets/Prefabs/SlidingLid.prefab";
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";

        private static ColorReaderController LoadPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<ColorReaderController>(PrefabPath);
            Assert.IsNotNull(prefab, $"{PrefabPath} is missing. Run Tools ▸ Ball Sort ▸ Rebuild Color Reader.");
            return prefab;
        }

        [Test]
        public void Prefab_NestsTheSlidingLidPrefab_WithoutOverridingIt()
        {
            ColorReaderController prefab = LoadPrefab();
            Assert.IsNotNull(prefab.Lid, "Lid reference.");

            GameObject lid = prefab.Lid.gameObject;
            Assert.AreEqual(LidPrefabPath, AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(lid)),
                            "The lid is the SlidingLid prefab itself, not a copy.");
            Assert.IsNotNull(lid.GetComponentInChildren<SlidingLidLight>(true), "The lid brings its light.");

            // The mount tuning lives in SlidingLid.prefab only.
            PropertyModification[] modifications = PrefabUtility.GetPropertyModifications(lid) ?? new PropertyModification[0];
            Assert.IsFalse(modifications.Any(m => m.target is SlidingLidMount), "No SlidingLidMount overrides.");
            var mount = new SerializedObject(lid.GetComponent<SlidingLidMount>());
            Assert.AreEqual(1.05f, mount.FindProperty("widthRatio").floatValue, 1e-5f);
            Assert.AreEqual(-0.075f, mount.FindProperty("offset").vector2Value.y, 1e-5f);
        }

        [Test]
        public void Indicator_UsesTwoSlicesOfTheArtwork_InFrontOfTheBottleAndLid()
        {
            ColorReaderIndicator indicator = LoadPrefab().Indicator;
            Assert.IsNotNull(indicator, "Indicator reference.");
            foreach (SpriteRenderer slice in new[] { indicator.RingRenderer, indicator.FrameRenderer })
            {
                Assert.IsNotNull(slice.sprite, $"{slice.name} sprite.");
                Assert.AreEqual("Assets/Sprites/RenkOkuyucu/Top okuyucu.png", AssetDatabase.GetAssetPath(slice.sprite),
                                "The artist's PNG, sliced (never redrawn).");
            }
            Assert.AreNotSame(indicator.RingRenderer.sprite, indicator.FrameRenderer.sprite);
            Assert.IsNull(indicator.BallRenderer.sprite, "The ball sprite is chosen per level from the ColorCatalog.");

            // Bottle glass 1, lid sorting group 2: the strap wraps the outside of the glass; the frame covers the
            // band's end; glow, then ball, in the window.
            Assert.Greater(indicator.RingRenderer.sortingOrder, 2);
            Assert.Greater(indicator.FrameRenderer.sortingOrder, indicator.RingRenderer.sortingOrder);
            Assert.Greater(indicator.GlowRenderer.sortingOrder, indicator.FrameRenderer.sortingOrder);
            Assert.Greater(indicator.BallRenderer.sortingOrder, indicator.GlowRenderer.sortingOrder);
            Assert.AreEqual(Color.white, indicator.BallRenderer.color, "The ball artwork is never tinted.");
        }

        [Test]
        public void Indicator_HasNoBallScalingSettings()
        {
            var indicator = new SerializedObject(LoadPrefab().Indicator);

            Assert.IsNull(indicator.FindProperty("activeBallScale"), "The indicator ball never scales.");
            Assert.IsNull(indicator.FindProperty("ballPivot"));
        }

        [Test]
        public void GameScene_AssignsThePrefabToTheBootstrapper()
        {
            string yaml = System.IO.File.ReadAllText(GameScenePath);
            string guid = AssetDatabase.AssetPathToGUID(PrefabPath);

            StringAssert.Contains($"colorReaderPrefab: {{fileID: ", yaml);
            StringAssert.Contains(guid, yaml.Substring(yaml.IndexOf("colorReaderPrefab:", System.StringComparison.Ordinal)).Split('\n')[0],
                                  "SampleScene's LevelBootstrapper uses the ColorReader prefab.");
        }
    }
}
