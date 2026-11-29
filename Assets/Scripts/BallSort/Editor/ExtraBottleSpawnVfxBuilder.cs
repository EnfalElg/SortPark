using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Generates the Extra Bottle spawn effect: the settings asset and the configured <c>ExtraBottleSpawnVFX</c> prefab
    /// (glow sprite + glitter particle system), reusing the completion VFX's sparkle material and glow sprite, then
    /// assigns it to the ExtraBottleSettings asset.
    ///
    /// Runs automatically once after scripts compile if the prefab doesn't exist yet, and on demand from
    /// Tools ▸ Ball Sort ▸ Rebuild Extra Bottle Spawn VFX (rebuilding keeps the settings asset's values).
    /// </summary>
    [InitializeOnLoad]
    public static class ExtraBottleSpawnVfxBuilder
    {
        public const string PrefabPath = "Assets/Prefabs/VFX/ExtraBottleSpawnVFX.prefab";
        public const string SettingsPath = "Assets/Data/ExtraBottleSpawnVfxSettings.asset";
        public const string ExtraBottleSettingsPath = "Assets/Data/ExtraBottleSettings.asset";

        private const string SparkleMaterialPath = "Assets/VFX/Materials/VFX_AdditiveSparkle.mat";
        private const string GlowSpritePath = "Assets/VFX/Textures/VFX_SoftGlow.png";

        static ExtraBottleSpawnVfxBuilder()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        private static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoSetup;
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<ExtraBottleSpawnVFX>(PrefabPath);
            if (prefab == null)
            {
                Build();
                return;
            }

            var extraBottle = AssetDatabase.LoadAssetAtPath<ExtraBottleSettings>(ExtraBottleSettingsPath);
            if (extraBottle != null && extraBottle.SpawnVfx == null) Assign(extraBottle, prefab);
        }

        [MenuItem("Tools/Ball Sort/Rebuild Extra Bottle Spawn VFX")]
        public static void Build()
        {
            // Shared look: the completion VFX's additive sparkle material and soft glow sprite.
            var sparkleMaterial = AssetDatabase.LoadAssetAtPath<Material>(SparkleMaterialPath);
            if (sparkleMaterial == null)
            {
                CompletionVfxBuilder.Build();
                sparkleMaterial = AssetDatabase.LoadAssetAtPath<Material>(SparkleMaterialPath);
            }
            var glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GlowSpritePath);
            if (sparkleMaterial == null || glowSprite == null)
            {
                Debug.LogError($"[Extra Bottle VFX] Missing {SparkleMaterialPath} or {GlowSpritePath}; run Tools ▸ Ball Sort ▸ Rebuild Completion VFX.");
                return;
            }

            EnsureFolder("Assets/Prefabs/VFX");
            EnsureFolder("Assets/Data");
            ExtraBottleSpawnVfxSettings settings = GetOrCreate<ExtraBottleSpawnVfxSettings>(SettingsPath);

            GameObject root = BuildHierarchy(settings, sparkleMaterial, glowSprite);
            GameObject prefabAsset;
            try
            {
                prefabAsset = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success || prefabAsset == null)
                {
                    Debug.LogError($"[Extra Bottle VFX] Could not save {PrefabPath}.");
                    return;
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            ExtraBottleSettings extraBottle = GetOrCreate<ExtraBottleSettings>(ExtraBottleSettingsPath);
            Assign(extraBottle, prefabAsset.GetComponent<ExtraBottleSpawnVFX>());
            AssetDatabase.SaveAssets();
            Debug.Log($"[Extra Bottle VFX] Generated {PrefabPath} (settings: {SettingsPath}) and assigned it to {ExtraBottleSettingsPath}.", prefabAsset);
        }

        private static GameObject BuildHierarchy(ExtraBottleSpawnVfxSettings settings, Material sparkleMaterial, Sprite glowSprite)
        {
            var root = new GameObject("ExtraBottleSpawnVFX");
            var vfx = root.AddComponent<ExtraBottleSpawnVFX>();

            var glowObject = new GameObject("Glow");
            glowObject.transform.SetParent(root.transform, false);
            var glow = glowObject.AddComponent<SpriteRenderer>();
            glow.sprite = glowSprite;
            glow.color = settings.GlowColor;
            glow.sortingOrder = settings.GlowSortingOrder;
            glow.enabled = false;

            ParticleSystem sparkles = CreateSparkles(root.transform, sparkleMaterial, settings.SparkleSortingOrder);

            var serialized = new SerializedObject(vfx);
            serialized.FindProperty("settings").objectReferenceValue = settings;
            serialized.FindProperty("sparkles").objectReferenceValue = sparkles;
            serialized.FindProperty("glow").objectReferenceValue = glow;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        // Static structure only; counts, lifetimes, sizes, speeds, colors and the spawn area come from the settings
        // at play time (scaled to the board).
        private static ParticleSystem CreateSparkles(Transform parent, Material material, int sortingOrder)
        {
            var go = new GameObject("Sparkles");
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape; // the spawn area follows the bottle's entrance scale
            main.maxParticles = 64;
            main.gravityModifier = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.boxThickness = Vector3.zero;
            shape.randomDirectionAmount = 1f;

            ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

            // Quick fade-in, soft fade-out.
            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = system.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

            // Twinkle: swell a little, then shrink away.
            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.2f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return system;
        }

        private static void Assign(ExtraBottleSettings extraBottle, ExtraBottleSpawnVFX prefab)
        {
            var serialized = new SerializedObject(extraBottle);
            serialized.FindProperty("spawnVfx").objectReferenceValue = prefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(extraBottle);
            AssetDatabase.SaveAssets();
        }

        // Existing assets keep their values.
        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
