using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// The generated Pressure Button prefabs (Tools ▸ Ball Sort ▸ Rebuild Pressure Button): one fixed assembly built from
    /// the supplied artwork at its original canvas placement (nothing moved, scaled or stretched on its own), the layers
    /// that put the balls between the back and the front artwork, the existing SlidingLid as an unmodified nested prefab
    /// on the long tube's mouth, the glassless controlled bottle, and scene assignment.
    /// </summary>
    public class PressureButtonPrefabTests
    {
        private const string AssemblyPath = "Assets/Prefabs/PressureButtonAssembly.prefab";
        private const string ControlledPath = "Assets/Prefabs/PressureControlledBottle.prefab";

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"{path} is missing. Run Tools ▸ Ball Sort ▸ Rebuild Pressure Button.");
            return asset;
        }

        private static PressureButtonView Assembly => Load<PressureButtonView>(AssemblyPath);

        private static SpriteRenderer Part(string path)
        {
            Transform part = Assembly.VisualRoot.Find(path);
            Assert.IsNotNull(part, $"VisualRoot/{path} is missing.");
            return part.GetComponent<SpriteRenderer>();
        }

        private static readonly string[] ArtParts =
            { "BackAssembly/ButtonCupBack", "BackAssembly/ControlledCupBack", "ButtonSpring", "ButtonPlatform", "ButtonTube", "ControlledTube", "FrontAssembly" };

        [Test]
        public void Assembly_IsOnePrefab_WithEveryPartFromTheSuppliedArtwork()
        {
            PressureButtonView view = Assembly;
            Assert.IsNotNull(view.GetComponent<BottleView>(), "The assembly is the button bottle's view.");
            Assert.IsNotNull(view.Settings);
            Assert.IsNotNull(view.ControlledLid);
            Assert.IsNotNull(view.Connection);
            string[] textures = ArtParts.Select(p => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(Part(p).sprite.texture))).ToArray();
            CollectionAssert.AreEqual(new[] { "Untitled_Artwork-3", "Untitled_Artwork-1", "Untitled_Artwork-5", "Untitled_Artwork-5",
                                              "Untitled_Artwork-4", "Untitled_Artwork-2", "Untitled_Artwork-6" }, textures);
            Assert.AreEqual("PressureButton_Base", Part("FrontAssembly").sprite.name, "The whole base in one piece: the bridge is never cut out to stretch.");
            Assert.IsFalse(AssetDatabase.LoadMainAssetAtPath("Assets/Prefabs/PressureConnection.prefab"), "No separately positioned connection.");
        }

        [Test]
        public void EveryPart_SitsAtItsOriginalCanvasPlacement_Unscaled()
        {
            // The six PNGs share one canvas: each part's canvas origin (its texture's bottom-left corner) must land on the
            // same point, i.e. the parts are where the artist drew them relative to each other.
            Vector2? origin = null;
            foreach (string path in ArtParts)
            {
                SpriteRenderer renderer = Part(path);
                Sprite sprite = renderer.sprite;
                Transform t = renderer.transform;
                Assert.AreEqual(Vector3.one, t.localScale, $"{path}: never scaled or stretched on its own.");
                Assert.AreEqual(Quaternion.identity, t.localRotation, path);
                Vector3 local = Assembly.VisualRoot.InverseTransformPoint(t.position);
                Vector2 partOrigin = (Vector2)local - (sprite.rect.position + sprite.pivot) / sprite.pixelsPerUnit;
                if (origin == null) origin = partOrigin;
                else Assert.Less(Vector2.Distance(origin.Value, partOrigin), 0.02f, $"{path} is off its place in the artwork.");
            }
        }

        [Test]
        public void Sorting_PutsTheBallsBetweenTheBackAndTheFrontArtwork()
        {
            int Order(string path) => Part(path).sortingOrder;
            const int ball = 0;
            Assert.Less(Order("BackAssembly/ButtonCupBack"), ball, "Cup backs and floors behind the balls.");
            Assert.Less(Order("BackAssembly/ControlledCupBack"), ball);
            Assert.Less(Order("ButtonSpring"), Order("ButtonPlatform"), "The platform covers the spring's top.");
            Assert.Less(Order("ButtonPlatform"), ball, "The ball sits in front of the platform.");
            Assert.Greater(Order("ButtonTube"), ball, "Glass in front of the balls.");
            Assert.Greater(Order("ControlledTube"), ball);
            Assert.Greater(Order("FrontAssembly"), Order("ControlledTube"), "The base hides both tubes' bottoms and the balls' feet.");
            var lidGroup = Assembly.ControlledLid.Lid.GetComponent<UnityEngine.Rendering.SortingGroup>();
            Assert.IsNotNull(lidGroup);
            Assert.Greater(lidGroup.sortingOrder, Order("ControlledTube"), "The lid over the tube's mouth.");
            Assert.Greater(Assembly.Connection.Glow.sortingOrder, Order("FrontAssembly"), "The light on the bridge.");
            Assert.IsFalse(Assembly.Connection.Glow.enabled, "Dark until a button is pressed.");
        }

        [Test]
        public void NoMasks_OutsideTheLid_TheBallsStayOrdinarySprites()
        {
            Transform lid = Assembly.ControlledLid.Lid.transform;
            foreach (SpriteRenderer r in Assembly.GetComponentsInChildren<SpriteRenderer>(true).Where(r => !r.transform.IsChildOf(lid)))
                Assert.AreEqual(SpriteMaskInteraction.None, r.maskInteraction, r.name);
            Assert.IsTrue(Assembly.GetComponentsInChildren<SpriteMask>(true).All(m => m.transform.IsChildOf(lid)), "Only the lid's own mask.");
        }

        [Test]
        public void Lid_IsTheExistingSlidingLid_Unmodified_OnTheLongTubesMouth()
        {
            PressureLidController controller = Assembly.ControlledLid;
            GameObject lid = controller.Lid.gameObject;
            Assert.AreEqual(Load<GameObject>("Assets/Prefabs/SlidingLid.prefab"), PrefabUtility.GetCorrespondingObjectFromSource(lid), "The SlidingLid prefab itself, nested.");
            // Every nested instance records its root's name and placement; nothing else may differ from the SlidingLid prefab.
            Assert.IsFalse(PrefabUtility.GetObjectOverrides(lid, true).Any(o => !(o.instanceObject is Transform) && o.instanceObject != lid),
                           "No overrides on the lid besides its name and placement.");
            Assert.IsEmpty(PrefabUtility.GetAddedComponents(lid));
            Assert.IsEmpty(PrefabUtility.GetAddedGameObjects(lid));
            Assert.AreEqual(1, Assembly.GetComponentsInChildren<SlidingLidAnimator>(true).Length, "No second lid implementation.");

            Vector3 mouth = Assembly.VisualRoot.InverseTransformPoint(Assembly.ControlledMouthPosition);
            Vector3 mount = Assembly.VisualRoot.InverseTransformPoint(controller.transform.position);
            Assert.Less(Vector3.Distance(mouth, mount), 1e-4f, "Mounted on the long tube's mouth.");
            Vector3 lidScale = lid.transform.localScale;
            Assert.AreEqual(lidScale.x, lidScale.y, 1e-6f, "Uniform: the lid keeps its proportions.");
            float rim = lid.GetComponent<SlidingLidMount>().RimWidth * lidScale.x;
            float tube = Part("ControlledTube").sprite.bounds.size.x;
            Assert.AreEqual(1f, rim / tube, 0.12f, "As wide as the long tube's rim.");
        }

        [Test]
        public void ControlledBottle_IsAnOrdinaryBottle_WithoutGlassOfItsOwn()
        {
            var bottle = Load<BottleView>(ControlledPath);
            Assert.IsNotNull(bottle.GetComponent<PressureControlledBottleView>());
            Assert.IsNull(bottle.transform.Find("Sprite"), "The assembly draws its glass.");
            Assert.IsNotNull(bottle.GetComponentInChildren<BottleCompletionView>(true), "The completion light still plays.");
            Assert.IsNull(bottle.GetComponent<PressureLidController>(), "Its lid is the assembly's.");
        }

        [Test]
        public void GameScene_UsesThePrefabs()
        {
            string scene = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
            StringAssert.Contains(AssetDatabase.AssetPathToGUID(AssemblyPath), scene);
            StringAssert.Contains(AssetDatabase.AssetPathToGUID(ControlledPath), scene);
            StringAssert.Contains(AssetDatabase.AssetPathToGUID("Assets/Prefabs/PressureButtons.prefab"), scene);
        }
    }
}
