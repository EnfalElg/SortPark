using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    // Checks the generated spawn effect inside the Unity Editor (Test Runner ▸ EditMode). Runs after the
    // automatic build (or Tools ▸ Ball Sort ▸ Rebuild Extra Bottle Spawn VFX).
    public class ExtraBottleSpawnVfxPrefabTests
    {
        private const string PrefabPath = "Assets/Prefabs/VFX/ExtraBottleSpawnVFX.prefab";

        private static ExtraBottleSpawnVFX LoadPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<ExtraBottleSpawnVFX>(PrefabPath);
            Assert.IsNotNull(prefab, $"{PrefabPath} was not generated. Run Tools ▸ Ball Sort ▸ Rebuild Extra Bottle Spawn VFX.");
            return prefab;
        }

        [Test]
        public void Prefab_IsGeneratedWithAllReferences()
        {
            var serialized = new SerializedObject(LoadPrefab());
            foreach (string field in new[] { "settings", "sparkles", "glow" })
                Assert.IsNotNull(serialized.FindProperty(field).objectReferenceValue, $"'{field}' is not assigned.");
        }

        [Test]
        public void ReusesTheCompletionVfxLook()
        {
            ExtraBottleSpawnVFX prefab = LoadPrefab();
            ParticleSystem sparkles = prefab.GetComponentInChildren<ParticleSystem>(true);
            SpriteRenderer glow = prefab.GetComponentInChildren<SpriteRenderer>(true);

            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Material>("Assets/VFX/Materials/VFX_AdditiveSparkle.mat"),
                            sparkles.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/VFX/Textures/VFX_SoftGlow.png"), glow.sprite);

            // Same sorting as the completion sparkles (in front of the glass); the glow is a halo behind it.
            var completion = AssetDatabase.LoadAssetAtPath<CompletionVfxSettings>("Assets/Data/CompletionVfxSettings.asset");
            Assert.AreEqual(completion.FrontSortingOrder, sparkles.GetComponent<ParticleSystemRenderer>().sortingOrder);
            Assert.Less(glow.sortingOrder, 1, "Glow behind the glass (sorting order 1).");
        }

        [Test]
        public void IsIdleUntilPlayed_AndShort()
        {
            ExtraBottleSpawnVFX prefab = LoadPrefab();

            foreach (ParticleSystem system in prefab.GetComponentsInChildren<ParticleSystem>(true))
            {
                Assert.IsFalse(system.main.playOnAwake, $"{system.name} must not play on awake.");
                Assert.IsFalse(system.main.loop, $"{system.name} must not loop.");
                Assert.AreEqual(ParticleSystemSimulationSpace.World, system.main.simulationSpace, "Sparkles stay where they were emitted.");
            }
            Assert.IsFalse(prefab.GetComponentInChildren<SpriteRenderer>(true).enabled, "Glow hidden until played.");

            ExtraBottleSpawnVfxSettings settings = prefab.Settings;
            Assert.LessOrEqual(settings.Duration, 0.7f);
            Assert.LessOrEqual(settings.Duration * settings.SecondBurstAt + settings.SparkleLifetime.y, 0.8f, "Short, synchronized with the entrance.");
        }

        [Test]
        public void IsConnectedToTheExtraBottleBooster()
        {
            var extraBottle = AssetDatabase.LoadAssetAtPath<ExtraBottleSettings>("Assets/Data/ExtraBottleSettings.asset");
            Assert.IsNotNull(extraBottle);
            Assert.AreEqual(LoadPrefab(), extraBottle.SpawnVfx);
        }
    }
}
