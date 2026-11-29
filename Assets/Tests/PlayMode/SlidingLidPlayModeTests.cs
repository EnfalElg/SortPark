using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BallSort.Tests
{
    /// <summary>
    /// The SlidingLid prefab animated for real (DOTween, default settings): symmetric slides, exact end positions,
    /// interruption, repeated cycles, callbacks, instant states, pooling and destruction mid-slide.
    /// </summary>
    public class SlidingLidPlayModeTests
    {
        private const string PrefabPath = "Assets/Prefabs/SlidingLid.prefab";
        private const float Timeout = 3f;
        private const float Tolerance = 1e-5f;

        private Transform root;
        private SlidingLidAnimator lid;
        private Transform left;
        private Transform right;
        private Vector3 leftClosed;
        private Vector3 rightClosed;

        [SetUp]
        public void SetUp()
        {
            SlidingLidAnimator prefab = null;
#if UNITY_EDITOR
            prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<SlidingLidAnimator>(PrefabPath);
#endif
            Assert.IsNotNull(prefab, $"{PrefabPath} is missing. Run Tools ▸ Ball Sort ▸ Rebuild Sliding Lid.");

            // Any parent scale: the slide works in the lid's local units.
            root = new GameObject("LidParent").transform;
            root.localScale = new Vector3(0.137f, 0.137f, 1f);
            lid = Object.Instantiate(prefab, root);
            left = lid.transform.Find("LeftLid");
            right = lid.transform.Find("RightLid");
            leftClosed = left.localPosition;
            rightClosed = right.localPosition;
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.Destroy(root.gameObject);
        }

        private float LeftOffset => leftClosed.x - left.localPosition.x;
        private float RightOffset => right.localPosition.x - rightClosed.x;

        private void AssertSymmetricOnX()
        {
            Assert.AreEqual(LeftOffset, RightOffset, Tolerance, "Both halves slide the same distance.");
            Assert.AreEqual(leftClosed.y, left.localPosition.y, Tolerance, "Horizontal only.");
            Assert.AreEqual(rightClosed.y, right.localPosition.y, Tolerance, "Horizontal only.");
        }

        private void AssertExactlyClosed()
        {
            Assert.AreEqual(leftClosed, left.localPosition, "Left half not exactly closed.");
            Assert.AreEqual(rightClosed, right.localPosition, "Right half not exactly closed.");
            Assert.AreEqual(0f, lid.Openness);
            Assert.AreEqual(SlidingLidAnimator.LidState.Closed, lid.State);
        }

        private void AssertExactlyOpen()
        {
            Assert.AreEqual(lid.Travel, LeftOffset, Tolerance);
            Assert.AreEqual(lid.Travel, RightOffset, Tolerance);
            Assert.AreEqual(1f, lid.Openness);
            Assert.AreEqual(SlidingLidAnimator.LidState.Open, lid.State);
        }

        private IEnumerator WaitUntilIdle()
        {
            float end = Time.time + Timeout;
            while (lid.IsAnimating && Time.time < end)
            {
                AssertSymmetricOnX();
                yield return null;
            }
            Assert.IsFalse(lid.IsAnimating, "The slide did not finish.");
        }

        [UnityTest]
        public IEnumerator Open_SlidesBothHalvesOutSymmetrically_AndEndsExactlyOpen()
        {
            int callbacks = 0, events = 0;
            lid.Opened += () => events++;
            float minimum = 0f, maximum = 0f;

            lid.Open(() => callbacks++);
            Assert.AreEqual(SlidingLidAnimator.LidState.Opening, lid.State);
            float end = Time.time + Timeout;
            while (lid.IsAnimating && Time.time < end)
            {
                AssertSymmetricOnX();
                minimum = Mathf.Min(minimum, lid.Openness);
                maximum = Mathf.Max(maximum, lid.Openness);
                yield return null;
            }

            AssertExactlyOpen();
            Assert.AreEqual(1, callbacks);
            Assert.AreEqual(1, events);
            Assert.Less(minimum, 0f, "Subtle anticipation toward the center.");
            Assert.Greater(minimum, -0.03f, "The anticipation stays tiny (no visible overlap at the seam).");
            Assert.Less(maximum, 1.1f, "No exaggerated overshoot.");
        }

        [UnityTest]
        public IEnumerator Close_MeetsExactlyAtTheCenter()
        {
            lid.SetOpenInstant();
            int callbacks = 0, events = 0;
            lid.Closed += () => events++;
            float minimum = 1f;

            lid.Close(() => callbacks++);
            Assert.AreEqual(SlidingLidAnimator.LidState.Closing, lid.State);
            float end = Time.time + Timeout;
            while (lid.IsAnimating && Time.time < end)
            {
                AssertSymmetricOnX();
                minimum = Mathf.Min(minimum, lid.Openness);
                yield return null;
            }

            AssertExactlyClosed();
            Assert.AreEqual(1, callbacks);
            Assert.AreEqual(1, events);
            Assert.GreaterOrEqual(minimum, 0f, "The halves never cross the center.");
        }

        [UnityTest]
        public IEnumerator RepeatedCycles_DoNotDrift()
        {
            for (int i = 0; i < 4; i++)
            {
                lid.Open();
                yield return WaitUntilIdle();
                AssertExactlyOpen();
                lid.Close();
                yield return WaitUntilIdle();
                AssertExactlyClosed();
            }
        }

        [UnityTest]
        public IEnumerator CloseDuringOpen_ReversesSmoothlyFromTheCurrentPosition()
        {
            bool opened = false, closed = false;
            lid.Open(() => opened = true);
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(lid.IsAnimating);
            float before = lid.Openness;
            Assert.Greater(before, 0.05f);
            Assert.Less(before, 1f);

            lid.Close(() => closed = true);
            Assert.AreEqual(SlidingLidAnimator.LidState.Closing, lid.State);
            Assert.AreEqual(before, lid.Openness, Tolerance, "No jump when reversing.");
            yield return null;
            Assert.Less(Mathf.Abs(lid.Openness - before), 0.1f, "Continues from where the halves were.");

            yield return WaitUntilIdle();
            AssertExactlyClosed();
            Assert.IsTrue(closed);
            Assert.IsFalse(opened, "The interrupted open never reports completion.");
        }

        [UnityTest]
        public IEnumerator OpenDuringClose_ReversesSmoothlyFromTheCurrentPosition()
        {
            lid.SetOpenInstant();
            bool opened = false, closed = false;
            lid.Close(() => closed = true);
            yield return new WaitForSeconds(0.12f);
            float before = lid.Openness;
            Assert.Greater(before, 0f);
            Assert.Less(before, 0.95f);

            lid.Open(() => opened = true);
            Assert.AreEqual(SlidingLidAnimator.LidState.Opening, lid.State);
            Assert.AreEqual(before, lid.Openness, Tolerance, "No jump when reversing.");
            yield return null;
            Assert.Less(Mathf.Abs(lid.Openness - before), 0.1f);

            yield return WaitUntilIdle();
            AssertExactlyOpen();
            Assert.IsTrue(opened);
            Assert.IsFalse(closed);
        }

        [UnityTest]
        public IEnumerator RapidToggling_EndsExactlyOnTheLastRequest()
        {
            for (int i = 0; i < 7; i++)
            {
                if (i % 2 == 0) lid.Open();
                else lid.Close();
                yield return new WaitForSeconds(0.05f + 0.03f * i);
            }
            lid.Close();
            yield return WaitUntilIdle();
            AssertExactlyClosed();
        }

        [UnityTest]
        public IEnumerator OpenWhileOpening_KeepsTheSlide_AndNotifiesEveryCaller()
        {
            int first = 0, second = 0;
            lid.Open(() => first++);
            yield return new WaitForSeconds(0.1f);
            float before = lid.Openness;
            lid.Open(() => second++);
            yield return null;
            Assert.GreaterOrEqual(lid.Openness, before - 0.02f, "The running slide is not restarted.");

            yield return WaitUntilIdle();
            AssertExactlyOpen();
            Assert.AreEqual(1, first);
            Assert.AreEqual(1, second);

            int third = 0;
            lid.Open(() => third++);
            Assert.AreEqual(1, third, "Already open: completes immediately.");
            Assert.IsFalse(lid.IsAnimating);
        }

        [UnityTest]
        public IEnumerator InstantStates_CancelARunningSlide()
        {
            bool opened = false;
            lid.Open(() => opened = true);
            yield return new WaitForSeconds(0.15f);

            lid.SetClosedInstant();
            AssertExactlyClosed();
            Assert.IsFalse(lid.IsAnimating);
            yield return new WaitForSeconds(0.5f);
            AssertExactlyClosed();
            Assert.IsFalse(opened, "The cancelled slide's callback is dropped.");

            lid.SetOpenInstant();
            AssertExactlyOpen();
        }

        [UnityTest]
        public IEnumerator DisabledMidSlide_ForPooling_RestsAtItsTarget_AndCanBeReused()
        {
            lid.Open();
            yield return new WaitForSeconds(0.15f);
            lid.gameObject.SetActive(false);
            Assert.IsFalse(lid.IsAnimating);
            AssertExactlyOpen();

            lid.gameObject.SetActive(true);
            lid.SetClosedInstant();
            AssertExactlyClosed();
            lid.Open();
            yield return WaitUntilIdle();
            AssertExactlyOpen();
        }

        [UnityTest]
        public IEnumerator DestroyedMidSlide_StopsCleanly()
        {
            bool opened = false;
            lid.Open(() => opened = true);
            yield return new WaitForSeconds(0.1f);
            Object.Destroy(lid.gameObject);
            yield return new WaitForSeconds(0.6f);

            Assert.IsTrue(lid == null);
            Assert.IsFalse(opened);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Mount_ScalesUniformlyFromTheOpeningWidth_AndOffsetsByIt()
        {
            SlidingLidMount mount = lid.GetComponent<SlidingLidMount>();
            var bottle = new GameObject("Bottle").transform;
            bottle.SetParent(root, false);
            try
            {
                foreach (float width in new[] { 0.6f, 1.166f, 2f })
                {
                    mount.Attach(bottle, new Vector3(0.2f, 3f, 0f), width);
                    Assert.AreSame(bottle, lid.transform.parent);
                    Vector3 scale = lid.transform.localScale;
                    Assert.AreEqual(scale.x, scale.y, Tolerance, "Uniform: the artwork keeps its proportions.");

                    var serialized = new SerializedFields(mount);
                    Assert.AreEqual(width * serialized.WidthRatio, mount.RimWidth * scale.x, 1e-4f, "Rim width follows the opening.");
                    Vector3 expected = new Vector3(0.2f, 3f, 0f) + (Vector3)(serialized.Offset * width);
                    Assert.Less(Vector3.Distance(expected, lid.transform.localPosition), 1e-4f);
                }
            }
            finally
            {
                lid.transform.SetParent(root, false);
                Object.Destroy(bottle.gameObject);
            }
        }

        // Reads the mount's tuning without exposing setters on the component.
        private readonly struct SerializedFields
        {
            public float WidthRatio { get; }
            public Vector2 Offset { get; }

            public SerializedFields(SlidingLidMount mount)
            {
                var type = typeof(SlidingLidMount);
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                WidthRatio = (float)type.GetField("widthRatio", flags).GetValue(mount);
                Offset = (Vector2)type.GetField("offset", flags).GetValue(mount);
            }
        }
    }
}
