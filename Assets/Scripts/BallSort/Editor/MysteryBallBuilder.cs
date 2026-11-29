using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Sets up Mystery Ball visuals: the reveal settings asset, the centre sparkle / glow prefab (reusing the completion
    /// VFX's sparkle material and glow sprite), and the Ball prefab's "MysterySprite" renderer showing the
    /// "Mystery ball f" sprite from Assets/Sprites.
    ///
    /// Runs automatically once after scripts compile if anything is missing, and on demand from
    /// Tools ▸ Ball Sort ▸ Rebuild Mystery Ball (rebuilding keeps the settings asset's values).
    /// </summary>
    [InitializeOnLoad]
    public static class MysteryBallBuilder
    {
        public const string SettingsPath = "Assets/Data/MysteryRevealSettings.asset";
        public const string VfxPrefabPath = "Assets/Prefabs/VFX/MysteryRevealVFX.prefab";
        public const string BallPrefabPath = "Assets/Prefabs/Ball.prefab";
        public const string MysterySpritePath = "Assets/Sprites/Mystery ball f.png";

        private const string SparkleMaterialPath = "Assets/VFX/Materials/VFX_AdditiveSparkle.mat";
        private const string GlowSpritePath = "Assets/VFX/Textures/VFX_SoftGlow.png";
        private const string MysteryChildName = "MysterySprite";

        static MysteryBallBuilder()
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

            if (AssetDatabase.LoadAssetAtPath<MysteryRevealVFX>(VfxPrefabPath) == null || !IsBallWired()) Build();
        }

        [MenuItem("Tools/Ball Sort/Rebuild Mystery Ball")]
        public static void Build()
        {
            Sprite mysterySprite = LoadMysterySprite();
            if (mysterySprite == null)
            {
                Debug.LogError($"[Mystery Ball] No sprite found in {MysterySpritePath}. Import it as a Sprite.");
                return;
            }

            var sparkleMaterial = AssetDatabase.LoadAssetAtPath<Material>(SparkleMaterialPath);
            if (sparkleMaterial == null)
            {
                CompletionVfxBuilder.Build();
                sparkleMaterial = AssetDatabase.LoadAssetAtPath<Material>(SparkleMaterialPath);
            }
            var glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GlowSpritePath);
            if (sparkleMaterial == null || glowSprite == null)
            {
                Debug.LogError($"[Mystery Ball] Missing {SparkleMaterialPath} or {GlowSpritePath}; run Tools ▸ Ball Sort ▸ Rebuild Completion VFX.");
                return;
            }

            EnsureFolder("Assets/Prefabs/VFX");
            EnsureFolder("Assets/Data");
            MysteryRevealSettings settings = AssetDatabase.LoadAssetAtPath<MysteryRevealSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<MysteryRevealSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            GameObject vfxPrefab = SaveVfxPrefab(sparkleMaterial, glowSprite);
            if (vfxPrefab == null) return;

            var serializedSettings = new SerializedObject(settings);
            serializedSettings.FindProperty("vfxPrefab").objectReferenceValue = vfxPrefab.GetComponent<MysteryRevealVFX>();
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);

            WireBallPrefab(mysterySprite, settings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Mystery Ball] Generated {VfxPrefabPath} and {SettingsPath}, and set up {BallPrefabPath} with '{mysterySprite.name}'.");
        }

        public static Sprite LoadMysterySprite() =>
            AssetDatabase.LoadAllAssetsAtPath(MysterySpritePath).OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();

        // ---------------------------------------------------------------- Ball prefab

        private static bool IsBallWired()
        {
            var ball = AssetDatabase.LoadAssetAtPath<BallView>(BallPrefabPath);
            if (ball == null) return true; // nothing to wire
            var serialized = new SerializedObject(ball);
            return serialized.FindProperty("mysteryRenderer").objectReferenceValue != null &&
                   serialized.FindProperty("revealSettings").objectReferenceValue != null;
        }

        private static void WireBallPrefab(Sprite mysterySprite, MysteryRevealSettings settings)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(BallPrefabPath);
            try
            {
                var ball = root.GetComponent<BallView>();
                var serialized = new SerializedObject(ball);
                var deformPivot = (Transform)serialized.FindProperty("deformPivot").objectReferenceValue;
                var realRenderer = (SpriteRenderer)serialized.FindProperty("spriteRenderer").objectReferenceValue;
                if (deformPivot == null || realRenderer == null)
                {
                    Debug.LogError($"[Mystery Ball] {BallPrefabPath} needs DeformPivot and Sprite assigned on its BallView.");
                    return;
                }

                Transform child = deformPivot.Find(MysteryChildName);
                if (child == null)
                {
                    child = new GameObject(MysteryChildName).transform;
                    child.SetParent(deformPivot, false);
                }
                var renderer = child.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = child.gameObject.AddComponent<SpriteRenderer>();
                renderer.sprite = mysterySprite;
                renderer.color = Color.white;
                renderer.sortingLayerID = realRenderer.sortingLayerID;
                renderer.sortingOrder = realRenderer.sortingOrder;
                renderer.sharedMaterial = realRenderer.sharedMaterial;
                renderer.enabled = false;

                serialized.FindProperty("mysteryRenderer").objectReferenceValue = renderer;
                serialized.FindProperty("revealSettings").objectReferenceValue = settings;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, BallPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ---------------------------------------------------------------- reveal VFX

        private static GameObject SaveVfxPrefab(Material sparkleMaterial, Sprite glowSprite)
        {
            var root = new GameObject("MysteryRevealVFX");
            try
            {
                var vfx = root.AddComponent<MysteryRevealVFX>();

                var glowObject = new GameObject("Glow");
                glowObject.transform.SetParent(root.transform, false);
                var glow = glowObject.AddComponent<SpriteRenderer>();
                glow.sprite = glowSprite;
                glow.sortingOrder = 2;
                glow.enabled = false;

                ParticleSystem sparkles = CreateSparkles(root.transform, sparkleMaterial);

                var serialized = new SerializedObject(vfx);
                serialized.FindProperty("sparkles").objectReferenceValue = sparkles;
                serialized.FindProperty("glow").objectReferenceValue = glow;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, VfxPrefabPath, out bool success);
                if (success && prefab != null) return prefab;
                Debug.LogError($"[Mystery Ball] Could not save {VfxPrefabPath}.");
                return null;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Static structure only; count, lifetime, size, speed and colors come from the settings at play time.
        private static ParticleSystem CreateSparkles(Transform parent, Material material)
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
            main.maxParticles = 32;
            main.gravityModifier = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radiusThickness = 0.35f;
            shape.arc = 360f;

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = system.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));

            ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 100f;
            drag.drag = 1.5f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sortingOrder = 3;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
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
