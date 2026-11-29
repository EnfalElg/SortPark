using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// The SlidingLid prefab's light beam (<see cref="SlidingLidLight"/>) following the real lid animation: no light
    /// when closed, emergence during the opening, retraction during the closing, instant states, reversal, rapid
    /// toggling, pooling, color and idle breathing.
    /// </summary>
    public class SlidingLidLightPlayModeTests
    {
        private const string PrefabPath = "Assets/Prefabs/SlidingLid.prefab";
        private const float Timeout = 3f;

        private Transform root;
        private SlidingLidAnimator lid;
        private SlidingLidLight light;
        private SpriteRenderer[] layers;

        [SetUp]
        public void SetUp()
        {
            SlidingLidAnimator prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<SlidingLidAnimator>(PrefabPath);
#endif
            Assert.IsNotNull(prefab, $"{PrefabPath} is missing. Run Tools ▸ Ball Sort ▸ Rebuild Sliding Lid.");
            root = new GameObject("LidParent").transform;
            root.localScale = new Vector3(0.12f, 0.12f, 1f);
            lid = Object.Instantiate(prefab, root);
            light = lid.GetComponentInChildren<SlidingLidLight>();
            Assert.IsNotNull(light, "The SlidingLid prefab has no SlidingLidLight.");
            layers = light.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.AreEqual(3, layers.Length, "Glow, BeamHaze and BeamCore.");
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.Destroy(root.gameObject);
        }

        private SpriteRenderer Layer(string name) => light.transform.Find(name).GetComponent<SpriteRenderer>();

        private void AssertDark()
        {
            Assert.IsFalse(light.IsVisible);
            Assert.AreEqual(0f, light.BeamAmount);
            Assert.AreEqual(0f, light.GlowAmount);
            foreach (SpriteRenderer layer in layers)
                Assert.IsFalse(layer.enabled && layer.color.a > 0f, $"{layer.name} is visible.");
        }

        private void AssertFullyLit()
        {
            Assert.AreEqual(1f, light.BeamAmount, 1e-5f);
            Assert.AreEqual(1f, light.GlowAmount, 1e-5f);
            foreach (SpriteRenderer layer in layers)
            {
                Assert.IsTrue(layer.enabled, $"{layer.name} is hidden.");
                Assert.IsNotNull(layer.sprite, $"{layer.name} has no sprite.");
                Assert.Greater(layer.color.a, 0f);
            }
        }

        private IEnumerator WaitUntilIdle()
        {
            float end = Time.time + Timeout;
            while (lid.IsAnimating && Time.time < end) yield return null;
            Assert.IsFalse(lid.IsAnimating);
        }

        [UnityTest]
        public IEnumerator ClosedLid_ShowsNoLight()
        {
            yield return null;
            AssertDark();
        }

        [UnityTest]
        public IEnumerator Opening_TheLightEmergesDuringTheSlide_AndIsFullWhenOpen()
        {
            yield return null;
            bool glowWhileOpening = false, beamWhileOpening = false;
            float previous = 0f;
            lid.Open();
            float end = Time.time + Timeout;
            while (lid.IsAnimating && Time.time < end)
            {
                if (lid.Openness > 0f && lid.Openness < 1f)
                {
                    glowWhileOpening |= light.GlowAmount > 0f;
                    beamWhileOpening |= light.BeamAmount > 0f;
                }
                Assert.GreaterOrEqual(light.BeamAmount, previous - 1e-5f, "The beam only grows while opening.");
                previous = light.BeamAmount;
                yield return null;
            }

            Assert.IsTrue(glowWhileOpening, "The glow appears while the halves part.");
            Assert.IsTrue(beamWhileOpening, "The beam emerges before the slide ends.");
            AssertFullyLit();
            float hazeHeight = Layer("BeamHaze").bounds.size.y;
            Assert.Greater(hazeHeight, Layer("Glow").bounds.size.y, "The beam rises above the mouth.");
        }

        [UnityTest]
        public IEnumerator Closing_TheLightRetracts_AndIsGoneWhenClosed()
        {
            lid.SetOpenInstant();
            yield return null;
            float previous = 1f;
            lid.Close();
            float end = Time.time + Timeout;
            while (lid.IsAnimating && Time.time < end)
            {
                Assert.LessOrEqual(light.BeamAmount, previous + 1e-5f, "The beam only shrinks while closing.");
                previous = light.BeamAmount;
                if (lid.Openness <= 0f) Assert.IsFalse(light.IsVisible, "Light left at openness 0.");
                yield return null;
            }
            AssertDark();
        }

        [UnityTest]
        public IEnumerator InstantStates_UpdateTheLightImmediately()
        {
            yield return null;
            lid.SetOpenInstant();
            AssertFullyLit();
            lid.SetClosedInstant();
            AssertDark();

            lid.Open();
            yield return new WaitForSeconds(0.2f);
            lid.SetOpenInstant();
            AssertFullyLit();
        }

        [UnityTest]
        public IEnumerator ReversalMidSlide_ChangesSmoothly()
        {
            yield return null;
            lid.Open();
            yield return new WaitForSeconds(0.24f);
            Assert.Greater(light.BeamAmount, 0f);
            float previous = light.BeamAmount;

            lid.Close();
            float end = Time.time + Timeout;
            while (lid.IsAnimating && Time.time < end)
            {
                Assert.Less(Mathf.Abs(light.BeamAmount - previous), 0.35f, "No visible jump when the lid reverses.");
                previous = light.BeamAmount;
                yield return null;
            }
            AssertDark();
        }

        [UnityTest]
        public IEnumerator RapidToggling_EndsOnTheLastRequest()
        {
            yield return null;
            for (int i = 0; i < 8; i++)
            {
                if (i % 2 == 0) lid.Open();
                else lid.Close();
                yield return new WaitForSeconds(0.04f + 0.025f * i);
            }
            lid.Open();
            yield return WaitUntilIdle();
            AssertFullyLit();
            lid.Close();
            yield return WaitUntilIdle();
            AssertDark();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SetColor_TintsTheWholeLight_DefaultWhite()
        {
            yield return null;
            Assert.AreEqual(Color.white, light.Color);
            lid.SetOpenInstant();
            foreach (SpriteRenderer layer in layers)
                Assert.IsTrue(layer.color.r == 1f && layer.color.g == 1f && layer.color.b == 1f, $"{layer.name} is not white.");

            foreach (Color color in new[] { Color.red, Color.blue, Color.green })
            {
                light.SetColor(color);
                foreach (SpriteRenderer layer in layers)
                {
                    Assert.AreEqual(color.r, layer.color.r, 1e-5f, $"{layer.name} red");
                    Assert.AreEqual(color.g, layer.color.g, 1e-5f, $"{layer.name} green");
                    Assert.AreEqual(color.b, layer.color.b, 1e-5f, $"{layer.name} blue");
                    Assert.Greater(layer.color.a, 0f);
                }
            }

            light.SetColor(Color.yellow, 0.2f);
            yield return new WaitForSeconds(0.35f);
            Assert.AreEqual(Color.yellow, light.Color);
            Assert.AreEqual(Color.yellow.g, Layer("BeamCore").color.g, 1e-4f);
        }

        [UnityTest]
        public IEnumerator DisabledMidOpening_ReenablesInSyncWithTheLid()
        {
            yield return null;
            lid.Open();
            yield return new WaitForSeconds(0.15f);
            lid.gameObject.SetActive(false);
            lid.gameObject.SetActive(true);
            Assert.IsTrue(lid.IsOpen);
            AssertFullyLit();

            lid.SetClosedInstant();
            AssertDark();
        }

        [UnityTest]
        public IEnumerator IdleBreathing_IsGentle_AndCanBeSwitchedOff()
        {
            lid.SetOpenInstant();
            light.IdlePulse = true;
            float min = float.MaxValue, max = float.MinValue;
            float end = Time.time + 3f;
            while (Time.time < end)
            {
                float alpha = Layer("BeamHaze").color.a;
                min = Mathf.Min(min, alpha);
                max = Mathf.Max(max, alpha);
                yield return null;
            }
            Assert.Greater(max - min, 0.005f, "The open beam breathes.");
            Assert.Less((max - min) / max, 0.3f, "Gently.");

            light.IdlePulse = false;
            float steady = Layer("BeamHaze").color.a;
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(steady, Layer("BeamHaze").color.a, 1e-6f, "No breathing when switched off.");
            AssertFullyLit();
        }

        [UnityTest]
        public IEnumerator DestroyedWhileBreathing_StopsCleanly()
        {
            lid.SetOpenInstant();
            yield return new WaitForSeconds(0.3f);
            Object.Destroy(lid.gameObject);
            yield return new WaitForSeconds(0.3f);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
