using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    // Checks the generated prefab inside the Unity Editor (Test Runner ▸ EditMode). Runs after the
    // automatic VFX build (or Tools ▸ Ball Sort ▸ Rebuild Completion VFX).
    public class CompletionVfxPrefabTests
    {
        private const string PrefabPath = "Assets/Prefabs/VFX/BottleCompletionVFX.prefab";
        private const string BottlePrefabPath = "Assets/Prefabs/Bottle.prefab";

        private static BottleCompletionVFX LoadPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<BottleCompletionVFX>(PrefabPath);
            Assert.IsNotNull(prefab, $"{PrefabPath} was not generated. Run Tools ▸ Ball Sort ▸ Rebuild Completion VFX.");
            return prefab;
        }

        [Test]
        public void Prefab_IsGeneratedWithAllReferences()
        {
            var serialized = new SerializedObject(LoadPrefab());
            foreach (string field in new[] { "settings", "lightTransform", "lightRenderer", "trail", "sparkles", "mouthBurst", "flash" })
                Assert.IsNotNull(serialized.FindProperty(field).objectReferenceValue, $"'{field}' is not assigned.");
        }

        [Test]
        public void ParticlesAndTrail_AreIdleUntilPlayed()
        {
            BottleCompletionVFX prefab = LoadPrefab();

            foreach (ParticleSystem system in prefab.GetComponentsInChildren<ParticleSystem>(true))
            {
                Assert.IsFalse(system.main.playOnAwake, $"{system.name} must not play on awake.");
                Assert.IsFalse(system.main.loop, $"{system.name} must not loop.");
                Assert.AreEqual(ParticleSystemSimulationSpace.World, system.main.simulationSpace);
                Assert.IsNotNull(system.GetComponent<ParticleSystemRenderer>().sharedMaterial, $"{system.name} has no material.");
            }

            TrailRenderer trail = prefab.GetComponentInChildren<TrailRenderer>(true);
            Assert.IsNotNull(trail);
            Assert.IsFalse(trail.emitting);
            Assert.IsNotNull(trail.sharedMaterial);
        }

        [Test]
        public void BottlePrefab_UsesTheVfx()
        {
            var bottle = AssetDatabase.LoadAssetAtPath<GameObject>(BottlePrefabPath);
            Assert.IsNotNull(bottle);
            var view = bottle.GetComponentInChildren<BottleCompletionView>(true);
            Assert.IsNotNull(view, "Bottle prefab needs a BottleCompletionView.");
            Assert.AreSame(LoadPrefab(), new SerializedObject(view).FindProperty("vfxPrefab").objectReferenceValue);
        }

        [Test]
        public void StopAndReset_LeavesNoParticlesTrailOrVisibleLight()
        {
            BottleCompletionVFX instance = Object.Instantiate(LoadPrefab());
            try
            {
                instance.Configure(new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f), 0.026f, 3.55f);
                foreach (ParticleSystem system in instance.GetComponentsInChildren<ParticleSystem>(true))
                    system.Emit(5);
                TrailRenderer trail = instance.GetComponentInChildren<TrailRenderer>(true);
                trail.AddPosition(Vector3.zero);
                trail.AddPosition(Vector3.up);

                instance.StopAndReset();

                foreach (ParticleSystem system in instance.GetComponentsInChildren<ParticleSystem>(true))
                    Assert.AreEqual(0, system.particleCount, $"{system.name} still has particles.");
                Assert.AreEqual(0, trail.positionCount);
                Assert.IsFalse(trail.emitting);
                foreach (SpriteRenderer renderer in instance.GetComponentsInChildren<SpriteRenderer>(true))
                    Assert.IsFalse(renderer.enabled, $"{renderer.name} is still visible.");
                Assert.IsFalse(instance.IsPlaying);
            }
            finally
            {
                Object.DestroyImmediate(instance.gameObject);
            }
        }
    }
}
