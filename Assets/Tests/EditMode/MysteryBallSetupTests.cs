using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    // Checks the generated Mystery Ball setup inside the Unity Editor (Test Runner ▸ EditMode). Runs after the
    // automatic build (or Tools ▸ Ball Sort ▸ Rebuild Mystery Ball).
    public class MysteryBallSetupTests
    {
        private const string Hint = "Run Tools ▸ Ball Sort ▸ Rebuild Mystery Ball.";

        private static BallView LoadBall()
        {
            var ball = AssetDatabase.LoadAssetAtPath<BallView>("Assets/Prefabs/Ball.prefab");
            Assert.IsNotNull(ball);
            return ball;
        }

        [Test]
        public void BallPrefab_HasTheMysterySprite()
        {
            var serialized = new SerializedObject(LoadBall());
            var mystery = (SpriteRenderer)serialized.FindProperty("mysteryRenderer").objectReferenceValue;
            var real = (SpriteRenderer)serialized.FindProperty("spriteRenderer").objectReferenceValue;
            var pivot = (Transform)serialized.FindProperty("deformPivot").objectReferenceValue;

            Assert.IsNotNull(mystery, Hint);
            Assert.AreEqual("MysterySprite", mystery.name);
            Assert.AreEqual(pivot, mystery.transform.parent, "Same deform pivot as the real sprite, so squash and stretch apply.");
            Assert.IsNotNull(mystery.sprite);
            Assert.AreEqual("Assets/Sprites/Mystery ball f.png", AssetDatabase.GetAssetPath(mystery.sprite));
            Assert.AreEqual(real.sortingOrder, mystery.sortingOrder, "Same layer as the balls (behind the glass).");
            Assert.AreEqual(real.sortingLayerID, mystery.sortingLayerID);
            Assert.IsFalse(mystery.enabled, "Only shown for hidden balls.");
        }

        [Test]
        public void RevealSettings_AreAssignedWithTheVfx()
        {
            var settings = (MysteryRevealSettings)new SerializedObject(LoadBall()).FindProperty("revealSettings").objectReferenceValue;
            Assert.IsNotNull(settings, Hint);
            Assert.IsNotNull(settings.VfxPrefab, Hint);

            Assert.LessOrEqual(settings.TotalDuration, 0.6f, "Short reveal (about 0.4-0.5 s).");
            Assert.GreaterOrEqual(settings.TotalDuration, 0.3f);
            Assert.LessOrEqual(settings.StartScale, 0.1f, "Grows from a tiny ball.");

            foreach (ParticleSystem system in settings.VfxPrefab.GetComponentsInChildren<ParticleSystem>(true))
            {
                Assert.IsFalse(system.main.playOnAwake);
                Assert.IsFalse(system.main.loop);
                Assert.IsNotNull(system.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            }
        }
    }
}
