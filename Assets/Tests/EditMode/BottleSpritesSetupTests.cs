using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// The bottle artwork per capacity (Tools ▸ Ball Sort ▸ Set Up Bottle Sprites): the five sprites of
    /// Assets/Sprites/Bottles mapped to capacities 1, 2, 4, 8 and 10 with their measured outlines, room for a full stack
    /// under every rim, the mapping assigned to the layout settings and the Bottle prefab, and every level of the game
    /// using only supported capacities.
    /// </summary>
    public class BottleSpritesSetupTests
    {
        private static BottleSpriteSet Set
        {
            get
            {
                var set = AssetDatabase.LoadAssetAtPath<BottleSpriteSet>("Assets/Data/BottleSprites.asset");
                Assert.IsNotNull(set, "Run Tools ▸ Ball Sort ▸ Set Up Bottle Sprites.");
                return set;
            }
        }

        [Test]
        public void EachCapacity_HasItsOwnSprite_FromTheBottlesFolder()
        {
            CollectionAssert.AreEquivalent(new[] { 1, 2, 4, 8, 10 }, Set.CreateCapacitySet().ToArray());
            var files = new Dictionary<int, string> { { 1, "1BallBottle" }, { 2, "2BallBottle" }, { 4, "4BallBottle" }, { 8, "TallBottles" }, { 10, "TallBottles" } };
            foreach (KeyValuePair<int, string> file in files)
            {
                Assert.IsTrue(Set.TryGet(file.Key, out BottleSpriteSet.Entry entry));
                Assert.AreEqual($"Assets/Sprites/Bottles/{file.Value}.png", AssetDatabase.GetAssetPath(entry.sprite), $"capacity {file.Key}");
            }
            Set.TryGet(8, out BottleSpriteSet.Entry eight);
            Set.TryGet(10, out BottleSpriteSet.Entry ten);
            Assert.AreNotSame(eight.sprite, ten.sprite);
            Assert.Less(eight.sprite.rect.height, ten.sprite.rect.height, "The shorter tall bottle is 8, the taller 10.");
        }

        [Test]
        public void MeasuredOutlines_HaveOneWidth_GrowingHeights_AndRoomForAFullStack()
        {
            var layout = AssetDatabase.LoadAssetAtPath<BoardLayoutSettings>("Assets/Data/Level_Prototype.asset");
            Assert.AreSame(Set, layout.BottleSprites, "The layout measures bottles from the same artwork.");
            BoardMetrics unit = layout.BaseMetrics;
            float previous = 0f;
            foreach (int capacity in new[] { 1, 2, 4, 8, 10 })
            {
                Set.TryGet(capacity, out BottleSpriteSet.Entry entry);
                // In world units (the sheets are downscaled differently on import; pixels per unit follow).
                Set.TryGet(4, out BottleSpriteSet.Entry four);
                float visibleWidth = entry.sprite.bounds.size.x * entry.visibleRect.width;
                Assert.AreEqual(1f, visibleWidth / (four.sprite.bounds.size.x * four.visibleRect.width), 0.02f,
                                $"capacity {capacity}: drawn as wide as the others, so balls are one size everywhere.");
                float height = Set.BodyHeights[capacity];
                Assert.Greater(height, previous, "Taller for more balls.");
                previous = height;

                Assert.IsTrue(unit.HasArtworkFor(capacity));
                float stackTop = unit.BottleBottomPadding + capacity * unit.BallDiameter + (capacity - 1) * unit.BallSpacing;
                float rim = 0.15f * unit.BottleWidth; // the rim band below the mouth
                Assert.Less(stackTop, unit.BottleBodyHeight(capacity) - rim, $"capacity {capacity}: the top ball stays below the opening.");
            }
        }

        [Test]
        public void ThePrefab_UsesTheSet()
        {
            var bottle = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Bottle.prefab");
            var so = new SerializedObject(bottle.GetComponent<BottleView>());
            Assert.AreSame(Set, so.FindProperty("sprites").objectReferenceValue);
        }

        [Test]
        public void EveryLevel_UsesOnlySupportedCapacities()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ColorCatalog>("Assets/Data/ColorCatalog.asset");
            var context = new LevelValidationContext(catalog.CreateIdSet(), TestLevels.MagazineContext.BottleTypes, Set.CreateCapacitySet());
            foreach (string path in Directory.GetFiles("Assets/Levels", "*.json"))
            {
                Assert.IsTrue(LevelJsonLoader.TryParse(File.ReadAllText(path), out LevelData level, out string error), $"{path}: {error}");
                CollectionAssert.IsEmpty(LevelValidator.Validate(level, context), path);
            }
        }
    }
}
