using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Generates the bottle completion VFX: textures, additive materials, the settings asset and the fully
    /// configured <c>BottleCompletionVFX</c> prefab, then assigns it to the Bottle prefab.
    ///
    /// Runs automatically once after scripts compile if the prefab doesn't exist yet, and on demand from
    /// Tools ▸ Ball Sort ▸ Rebuild Completion VFX (rebuilding keeps the settings asset's values).
    /// </summary>
    [InitializeOnLoad]
    public static class CompletionVfxBuilder
    {
        public const string PrefabPath = "Assets/Prefabs/VFX/BottleCompletionVFX.prefab";
        public const string SettingsPath = "Assets/Data/CompletionVfxSettings.asset";
        public const string BottlePrefabPath = "Assets/Prefabs/Bottle.prefab";

        private const string TexturesFolder = "Assets/VFX/Textures";
        private const string MaterialsFolder = "Assets/VFX/Materials";
        private const string GlowTexturePath = TexturesFolder + "/VFX_SoftGlow.png";
        private const string SparkleTexturePath = TexturesFolder + "/VFX_Sparkle.png";
        private const string GlowMaterialPath = MaterialsFolder + "/VFX_AdditiveGlow.mat";
        private const string SparkleMaterialPath = MaterialsFolder + "/VFX_AdditiveSparkle.mat";
        private const int TextureSize = 64;

        static CompletionVfxBuilder()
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

            var prefab = AssetDatabase.LoadAssetAtPath<BottleCompletionVFX>(PrefabPath);
            if (prefab == null)
            {
                Build();
                return;
            }

            if (!IsBottleWired()) WireBottlePrefab(prefab, overwrite: false);
        }

        [MenuItem("Tools/Ball Sort/Rebuild Completion VFX")]
        public static void Build()
        {
            EnsureFolder("Assets/VFX");
            EnsureFolder(TexturesFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder("Assets/Prefabs/VFX");
            EnsureFolder("Assets/Data");

            Texture2D glowTexture = WriteTexture(GlowTexturePath, GlowAlpha);
            Texture2D sparkleTexture = WriteTexture(SparkleTexturePath, SparkleAlpha);
            Sprite glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GlowTexturePath);
            Material glowMaterial = GetOrCreateAdditiveMaterial(GlowMaterialPath, glowTexture);
            Material sparkleMaterial = GetOrCreateAdditiveMaterial(SparkleMaterialPath, sparkleTexture);
            CompletionVfxSettings settings = GetOrCreateSettings();

            GameObject root = BuildHierarchy(settings, glowSprite, glowMaterial, sparkleMaterial);
            GameObject prefabAsset;
            try
            {
                prefabAsset = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success || prefabAsset == null)
                {
                    Debug.LogError($"[Completion VFX] Could not save {PrefabPath}.");
                    return;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            WireBottlePrefab(prefabAsset.GetComponent<BottleCompletionVFX>(), overwrite: true);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Completion VFX] Generated {PrefabPath} (settings: {SettingsPath}) and assigned it to {BottlePrefabPath}.", prefabAsset);
        }

        // ---------------------------------------------------------------- hierarchy

        private static GameObject BuildHierarchy(CompletionVfxSettings settings, Sprite glowSprite, Material glowMaterial, Material sparkleMaterial)
        {
            var root = new GameObject("BottleCompletionVFX");
            var vfx = root.AddComponent<BottleCompletionVFX>();

            var light = new GameObject("Light");
            light.transform.SetParent(root.transform, false);
            var lightRenderer = light.AddComponent<SpriteRenderer>();
            lightRenderer.sprite = glowSprite;
            lightRenderer.color = settings.LightColor;
            lightRenderer.sortingOrder = settings.FrontSortingOrder;
            lightRenderer.enabled = false;

            var trail = light.AddComponent<TrailRenderer>();
            trail.sharedMaterial = glowMaterial;
            trail.time = settings.TrailFadeDuration;
            trail.minVertexDistance = 0.02f;
            trail.widthMultiplier = settings.TrailWidth;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            Color tail = settings.TrailColor;
            tail.a = 0f;
            trail.startColor = settings.TrailColor;
            trail.endColor = tail;
            trail.numCapVertices = 4;
            trail.numCornerVertices = 2;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.sortingOrder = settings.FrontSortingOrder;

            ParticleSystem sparkles = CreateParticleSystem("Sparkles", light.transform, sparkleMaterial, settings.FrontSortingOrder,
                                                           maxParticles: 48, shapeRadius: 0.04f);
            ParticleSystem burst = CreateParticleSystem("MouthBurst", root.transform, sparkleMaterial, settings.FrontSortingOrder,
                                                        maxParticles: 64, shapeRadius: 0.18f);

            var flash = new GameObject("Flash");
            flash.transform.SetParent(root.transform, false);
            var flashRenderer = flash.AddComponent<SpriteRenderer>();
            flashRenderer.sprite = glowSprite;
            flashRenderer.color = settings.FlashColor;
            flashRenderer.sortingOrder = settings.FrontSortingOrder;
            flashRenderer.enabled = false;

            var serialized = new SerializedObject(vfx);
            serialized.FindProperty("settings").objectReferenceValue = settings;
            serialized.FindProperty("lightTransform").objectReferenceValue = light.transform;
            serialized.FindProperty("lightRenderer").objectReferenceValue = lightRenderer;
            serialized.FindProperty("trail").objectReferenceValue = trail;
            serialized.FindProperty("sparkles").objectReferenceValue = sparkles;
            serialized.FindProperty("mouthBurst").objectReferenceValue = burst;
            serialized.FindProperty("flash").objectReferenceValue = flashRenderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        // Static structure only; lifetimes, sizes, speeds, rates and colors are applied at runtime from the settings.
        private static ParticleSystem CreateParticleSystem(string name, Transform parent, Material material, int sortingOrder,
                                                           int maxParticles, float shapeRadius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = maxParticles;
            main.gravityModifier = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = shapeRadius;
            shape.radiusThickness = 1f;
            shape.arc = 360f;

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = system.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f)));

            ParticleSystem.LimitVelocityOverLifetimeModule limitVelocity = system.limitVelocityOverLifetime;
            limitVelocity.enabled = true;
            limitVelocity.limit = 100f;
            limitVelocity.drag = 3f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            return system;
        }

        // ---------------------------------------------------------------- bottle prefab

        private static bool IsBottleWired()
        {
            var bottle = AssetDatabase.LoadAssetAtPath<GameObject>(BottlePrefabPath);
            BottleCompletionView view = bottle != null ? bottle.GetComponentInChildren<BottleCompletionView>(true) : null;
            if (view == null) return true; // nothing to wire; reported when building
            return new SerializedObject(view).FindProperty("vfxPrefab").objectReferenceValue != null;
        }

        private static void WireBottlePrefab(BottleCompletionVFX vfxPrefab, bool overwrite)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BottlePrefabPath) == null)
            {
                Debug.LogWarning($"[Completion VFX] {BottlePrefabPath} not found; assign the VFX prefab to BottleCompletionView manually.");
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(BottlePrefabPath);
            try
            {
                var view = contents.GetComponentInChildren<BottleCompletionView>(true);
                if (view == null)
                {
                    Debug.LogWarning($"[Completion VFX] {BottlePrefabPath} has no BottleCompletionView; the VFX prefab was not assigned.");
                    return;
                }

                var serialized = new SerializedObject(view);
                SerializedProperty property = serialized.FindProperty("vfxPrefab");
                if (property.objectReferenceValue == vfxPrefab) return;
                if (!overwrite && property.objectReferenceValue != null) return;

                property.objectReferenceValue = vfxPrefab;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, BottlePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------------------------------------------------------- assets

        private static CompletionVfxSettings GetOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CompletionVfxSettings>(SettingsPath);
            if (settings != null) return settings;

            settings = ScriptableObject.CreateInstance<CompletionVfxSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        // Additive URP particle material; falls back to Sprites/Default (alpha blended) if URP isn't available.
        private static Material GetOrCreateAdditiveMaterial(string path, Texture2D texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            bool urp = shader != null;
            if (!urp) shader = Shader.Find("Sprites/Default");

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            if (urp)
            {
                SetFloatIfPresent(material, "_Surface", 1f);           // Transparent
                SetFloatIfPresent(material, "_Blend", 2f);             // Additive
                SetFloatIfPresent(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
                SetFloatIfPresent(material, "_DstBlend", (float)BlendMode.One);
                SetFloatIfPresent(material, "_SrcBlendAlpha", (float)BlendMode.One);
                SetFloatIfPresent(material, "_DstBlendAlpha", (float)BlendMode.One);
                SetFloatIfPresent(material, "_ZWrite", 0f);
                SetFloatIfPresent(material, "_Cull", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.DisableKeyword("_ALPHAMODULATE_ON");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            }
            else
            {
                material.mainTexture = texture;
                Debug.LogWarning("[Completion VFX] URP particle shader not found; using Sprites/Default (alpha blended).");
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetFloatIfPresent(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        private static Texture2D WriteTexture(string assetPath, Func<float, float, float> alpha)
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
            var pixels = new Color32[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float nx = (x + 0.5f) / TextureSize * 2f - 1f;
                    float ny = (y + 0.5f) / TextureSize * 2f - 1f;
                    pixels[y * TextureSize + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(nx, ny)) * 255f));
                }
            }
            texture.SetPixels32(pixels);
            byte[] png = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);

            string fullPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            File.WriteAllBytes(fullPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = TextureSize;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        // Soft round glow with a brighter core.
        private static float GlowAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f);
            float core = Mathf.Exp(-r * r * 30f);
            return halo * 0.85f + core * 0.4f;
        }

        // Four-point star sparkle with a small round core.
        private static float SparkleAlpha(float x, float y)
        {
            float r2 = x * x + y * y;
            float core = Mathf.Exp(-r2 * 14f);
            float horizontal = Mathf.Exp(-y * y * 110f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(x)), 1.5f);
            float vertical = Mathf.Exp(-x * x * 110f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(y)), 1.5f);
            return core + 0.9f * (horizontal + vertical);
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
