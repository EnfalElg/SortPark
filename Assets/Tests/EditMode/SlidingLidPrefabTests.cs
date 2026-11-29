using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BallSort.Tests
{
    // Checks the generated SlidingLid prefab inside the Unity Editor (Test Runner ▸ EditMode). Runs after the
    // automatic build (or Tools ▸ Ball Sort ▸ Rebuild Sliding Lid).
    public class SlidingLidPrefabTests
    {
        private const string PrefabPath = "Assets/Prefabs/SlidingLid.prefab";
        private const string ArtFolder = "Assets/Sprites/AcilirKapanirKapak";
        private const string ReferencePath = ArtFolder + "/IMG_5726.PNG";
        private const string Hint = "Run Tools ▸ Ball Sort ▸ Rebuild Sliding Lid.";

        private static GameObject LoadPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, $"{PrefabPath} was not generated. {Hint}");
            return prefab;
        }

        private static SpriteRenderer Part(GameObject prefab, string name)
        {
            Transform child = prefab.transform.Find(name);
            Assert.IsNotNull(child, $"Missing child '{name}'. {Hint}");
            var renderer = child.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(renderer, $"'{name}' has no SpriteRenderer.");
            Assert.IsNotNull(renderer.sprite, $"'{name}' has no sprite.");
            return renderer;
        }

        [Test]
        public void Prefab_HasAllPartsAndReferences()
        {
            GameObject prefab = LoadPrefab();
            CollectionAssert.AreEqual(new[] { "BackRim", "LeftLid", "RightLid", "FrontRim", "LidMask" },
                                      new[] { Child(prefab, 0), Child(prefab, 1), Child(prefab, 2), Child(prefab, 3), Child(prefab, 4) });

            var animator = new SerializedObject(prefab.GetComponent<SlidingLidAnimator>());
            Assert.IsNotNull(animator.FindProperty("settings").objectReferenceValue, "No SlidingLidSettings assigned.");
            Assert.AreSame(prefab.transform.Find("LeftLid"), animator.FindProperty("leftLid").objectReferenceValue);
            Assert.AreSame(prefab.transform.Find("RightLid"), animator.FindProperty("rightLid").objectReferenceValue);
            Assert.Greater(animator.FindProperty("hiddenTravel").floatValue, 0f);
            Assert.IsFalse(animator.FindProperty("startOpen").boolValue, "Lids start closed.");
            Assert.IsNotNull(prefab.GetComponent<SlidingLidMount>());

            foreach (string name in new[] { "BackRim", "LeftLid", "RightLid", "FrontRim" })
                StringAssert.StartsWith(ArtFolder + "/", AssetDatabase.GetAssetPath(Part(prefab, name).sprite), "Uses the artist's lid sprites.");
        }

        [Test]
        public void Prefab_IsClosed_AtTheSerializedClosedPositions()
        {
            GameObject prefab = LoadPrefab();
            var animator = new SerializedObject(prefab.GetComponent<SlidingLidAnimator>());
            Assert.AreEqual(animator.FindProperty("leftClosedPosition").vector3Value, prefab.transform.Find("LeftLid").localPosition);
            Assert.AreEqual(animator.FindProperty("rightClosedPosition").vector3Value, prefab.transform.Find("RightLid").localPosition);
        }

        [Test]
        public void Sorting_RimsFrameTheLids_AndTheMaskOnlyAffectsTheLids()
        {
            GameObject prefab = LoadPrefab();
            SpriteRenderer back = Part(prefab, "BackRim"), left = Part(prefab, "LeftLid"), right = Part(prefab, "RightLid"), front = Part(prefab, "FrontRim");

            Assert.IsNotNull(prefab.GetComponent<SortingGroup>(), "A SortingGroup keeps each lid's mask from affecting other lids.");
            Assert.Less(back.sortingOrder, Mathf.Min(left.sortingOrder, right.sortingOrder), "BackRim renders behind the lids.");
            Assert.Greater(front.sortingOrder, Mathf.Max(left.sortingOrder, right.sortingOrder), "FrontRim renders in front of the lids.");
            Assert.Less(left.sortingOrder, right.sortingOrder, "Same stacking as the assembled artwork (right half over the seam).");

            Assert.AreEqual(SpriteMaskInteraction.VisibleInsideMask, left.maskInteraction);
            Assert.AreEqual(SpriteMaskInteraction.VisibleInsideMask, right.maskInteraction);
            Assert.AreEqual(SpriteMaskInteraction.None, back.maskInteraction, "The rim is never masked.");
            Assert.AreEqual(SpriteMaskInteraction.None, front.maskInteraction, "The rim is never masked.");

            SpriteMask mask = prefab.transform.Find("LidMask").GetComponent<SpriteMask>();
            Assert.IsNotNull(mask);
            Assert.IsNotNull(mask.sprite);
            Assert.AreNotSame(back.sprite, mask.sprite, "The hollow rim sprite must not be the mask.");
            Assert.AreNotSame(front.sprite, mask.sprite, "The hollow rim sprite must not be the mask.");
            Assert.IsTrue(mask.isCustomRangeActive);
            foreach (SpriteRenderer lid in new[] { left, right })
                Assert.IsTrue(lid.sortingOrder > mask.backSortingOrder && lid.sortingOrder <= mask.frontSortingOrder, $"{lid.name} is inside the mask range.");
            foreach (SpriteRenderer rim in new[] { back, front })
                Assert.IsFalse(rim.sortingOrder > mask.backSortingOrder && rim.sortingOrder <= mask.frontSortingOrder, $"{rim.name} is outside the mask range.");
        }

        [Test]
        public void Light_SortsBetweenTheBackRimAndTheLids_AndIsNeverMasked()
        {
            GameObject prefab = LoadPrefab();
            var light = prefab.GetComponentInChildren<SlidingLidLight>(true);
            Assert.IsNotNull(light, $"The prefab has no SlidingLidLight. {Hint}");
            var serialized = new SerializedObject(light);
            Assert.IsNotNull(serialized.FindProperty("settings").objectReferenceValue, "No SlidingLidLightSettings assigned.");
            Assert.AreSame(prefab.GetComponent<SlidingLidAnimator>(), serialized.FindProperty("lid").objectReferenceValue);
            Assert.Greater(serialized.FindProperty("openingWidth").floatValue, 0f);

            SpriteRenderer back = Part(prefab, "BackRim"), left = Part(prefab, "LeftLid"), front = Part(prefab, "FrontRim");
            SpriteMask mask = prefab.transform.Find("LidMask").GetComponent<SpriteMask>();
            foreach (string field in new[] { "glow", "beamHaze", "beamCore" })
            {
                var layer = (SpriteRenderer)serialized.FindProperty(field).objectReferenceValue;
                Assert.IsNotNull(layer, $"'{field}' is not assigned.");
                Assert.AreEqual(SpriteMaskInteraction.None, layer.maskInteraction, $"{layer.name} must not be clipped by the lid mask.");
                Assert.IsFalse(layer.sortingOrder > mask.backSortingOrder && layer.sortingOrder <= mask.frontSortingOrder, $"{layer.name} is inside the mask range.");
                Assert.Greater(layer.sortingOrder, back.sortingOrder, $"{layer.name} rises in front of the back rim.");
                Assert.Less(layer.sortingOrder, left.sortingOrder, $"{layer.name} shows only through the gap between the halves.");
                Assert.Less(layer.sortingOrder, front.sortingOrder, $"{layer.name}'s base stays behind the front rim.");
                Assert.IsFalse(layer.enabled, "Hidden until the lid opens.");
            }
        }

        [Test]
        public void Mask_IsFilled_InsideTheOpening()
        {
            SpriteMask mask = LoadPrefab().transform.Find("LidMask").GetComponent<SpriteMask>();
            string path = AssetDatabase.GetAssetPath(mask.sprite);
            Texture2D texture = LoadSource(path);
            try
            {
                // The center of the opening (where the halves meet) is covered, unlike the rims' transparent centers.
                Assert.AreEqual(255, texture.GetPixel(texture.width / 2, texture.height / 2).a * 255f, 0.5f);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void FullyOpen_LidsLeaveTheMaskCompletely()
        {
            GameObject prefab = LoadPrefab();
            var animator = new SerializedObject(prefab.GetComponent<SlidingLidAnimator>());
            float travel = animator.FindProperty("hiddenTravel").floatValue;
            SpriteMask mask = prefab.transform.Find("LidMask").GetComponent<SpriteMask>();
            Bounds maskBounds = LocalBounds(mask.transform, mask.sprite);

            // Whole sprite rects (padding included): nothing of either half can be left inside the opening.
            Bounds left = LocalBounds(prefab.transform.Find("LeftLid"), Part(prefab, "LeftLid").sprite);
            Bounds right = LocalBounds(prefab.transform.Find("RightLid"), Part(prefab, "RightLid").sprite);
            Assert.LessOrEqual(left.max.x - travel, maskBounds.min.x, "Left half still overlaps the opening when open.");
            Assert.GreaterOrEqual(right.min.x + travel, maskBounds.max.x, "Right half still overlaps the opening when open.");
        }

        // The parts share one canvas with the assembled reference image: placed by their canvas coordinates and
        // stacked BackRim < LeftLid < RightLid < FrontRim, the closed lid must reproduce that image.
        [Test]
        public void ClosedLid_ReproducesTheAssembledReference()
        {
            GameObject prefab = LoadPrefab();
            string[] order = { "BackRim", "LeftLid", "RightLid", "FrontRim" };
            Texture2D reference = LoadSource(ReferencePath);
            var parts = new Texture2D[order.Length];
            var shifts = new Vector2Int[order.Length];
            try
            {
                // Where each part's canvas would have to sit for its prefab position; all must agree.
                Vector2? origin = null;
                for (int i = 0; i < order.Length; i++)
                {
                    SpriteRenderer renderer = Part(prefab, order[i]);
                    parts[i] = LoadSource(AssetDatabase.GetAssetPath(renderer.sprite));
                    Vector2 partOrigin = CanvasOrigin(renderer, parts[i]);
                    origin ??= partOrigin;
                    Vector2 offset = partOrigin - origin.Value;
                    Assert.Less(offset.magnitude, 1f, $"{order[i]} is {offset} source px off the shared canvas alignment.");
                    shifts[i] = Vector2Int.RoundToInt(offset);
                }

                Color32[] expected = reference.GetPixels32();
                var layers = new Color32[order.Length][];
                for (int i = 0; i < order.Length; i++) layers[i] = parts[i].GetPixels32();

                int width = reference.width, height = reference.height, wrong = 0, covered = 0;
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        Color result = Color.clear;
                        for (int i = 0; i < order.Length; i++)
                        {
                            int sx = x + shifts[i].x, sy = y + shifts[i].y;
                            if (sx < 0 || sy < 0 || sx >= width || sy >= height) continue;
                            Color top = layers[i][sy * width + sx];
                            if (top.a <= 0f) continue;
                            float a = top.a + result.a * (1f - top.a);
                            result = new Color((top.r * top.a + result.r * result.a * (1f - top.a)) / a,
                                               (top.g * top.a + result.g * result.a * (1f - top.a)) / a,
                                               (top.b * top.a + result.b * result.a * (1f - top.a)) / a, a);
                        }
                        Color target = expected[y * width + x];
                        if (target.a > 0.5f) covered++;
                        float error = Mathf.Max(Mathf.Abs(result.a - target.a),
                                                target.a > 0.1f ? Mathf.Max(Mathf.Abs(result.r - target.r), Mathf.Abs(result.g - target.g), Mathf.Abs(result.b - target.b)) : 0f);
                        if (error > 0.04f) wrong++;
                    }
                }

                Assert.Greater(covered, 100000, "Reference image is empty?");
                Assert.AreEqual(0, wrong, "Pixels that differ from the assembled reference by more than 4%.");
            }
            finally
            {
                Object.DestroyImmediate(reference);
                foreach (Texture2D part in parts)
                    if (part != null) Object.DestroyImmediate(part);
            }
        }

        // Canvas pixel (source resolution) that sits on the lid root's origin, given the part's prefab position.
        private static Vector2 CanvasOrigin(SpriteRenderer renderer, Texture2D source)
        {
            Sprite sprite = renderer.sprite;
            var toSource = new Vector2((float)source.width / sprite.texture.width, (float)source.height / sprite.texture.height);
            Vector2 pivot = Vector2.Scale(sprite.rect.position + sprite.pivot, toSource);
            float sourcePpu = sprite.pixelsPerUnit * toSource.x;
            return pivot - (Vector2)renderer.transform.localPosition * sourcePpu;
        }

        private static Bounds LocalBounds(Transform transform, Sprite sprite)
        {
            Bounds bounds = sprite.bounds;
            bounds.center += transform.localPosition;
            return bounds;
        }

        private static Texture2D LoadSource(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(path)), $"Could not read {path}.");
            return texture;
        }

        private static string Child(GameObject prefab, int index) =>
            index < prefab.transform.childCount ? prefab.transform.GetChild(index).name : "(missing)";
    }
}
