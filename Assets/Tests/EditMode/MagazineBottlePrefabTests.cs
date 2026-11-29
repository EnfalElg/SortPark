using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// The generated MagazineBottle prefab (Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle): parts, sorting and masking
    /// that keep the visible ball between the cup and the front rim, undistorted artwork, and the scene assignment.
    /// </summary>
    public class MagazineBottlePrefabTests
    {
        private const string PrefabPath = "Assets/Prefabs/MagazineBottle.prefab";
        private const string BallPrefabPath = "Assets/Prefabs/Ball.prefab";

        private static SpriteRenderer BallSprite() =>
            AssetDatabase.LoadAssetAtPath<BallView>(BallPrefabPath).GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Sprite");

        private static MagazineBottleView Load()
        {
            var view = AssetDatabase.LoadAssetAtPath<MagazineBottleView>(PrefabPath);
            Assert.IsNotNull(view, $"{PrefabPath} is missing. Run Tools ▸ Ball Sort ▸ Rebuild Magazine Bottle.");
            return view;
        }

        [Test]
        public void Prefab_HasEveryPart()
        {
            MagazineBottleView view = Load();
            Assert.IsNotNull(view.GetComponent<BottleView>());
            Assert.IsNotNull(view.GetComponent<BoxCollider2D>());
            Assert.IsNotNull(view.Settings, "Settings asset assigned.");
            foreach (string part in new[] { "Art/Mechanism/BackSupport", "Art/Mechanism/Tube", "Art/Mechanism/MagazineBody",
                                            "Art/Mechanism/EmergenceMask", "Art/Mechanism/Counter" })
                Assert.IsNotNull(view.transform.Find(part), part);
            Assert.AreEqual("IMG_5777_0", view.Support.sprite.name);
            Assert.AreEqual("IMG_5779_0", view.Body.sprite.name);
            Assert.AreEqual("MagazineTube", view.Tube.sprite.name);
        }

        [Test]
        public void Sorting_PutsTheBallBetweenTheCupAndTheFrontRim_InsideTheGlass()
        {
            MagazineBottleView view = Load();
            SpriteRenderer ball = BallSprite();
            int ballOrder = ball.sortingOrder;

            Assert.Less(view.Support.sortingOrder, ballOrder, "In front of the cup (IMG_5777).");
            Assert.Greater(view.Tube.sortingOrder, ballOrder, "Inside the glass, like every bottle.");
            Assert.Greater(view.Body.sortingOrder, view.Tube.sortingOrder, "Behind the front rim (IMG_5779), which also hides the tube's foot.");
            Assert.Greater(view.CounterRenderer.sortingOrder, view.Body.sortingOrder, "The number is on the reservoir.");
            foreach (Renderer r in new Renderer[] { view.Support, view.Tube, view.Body, view.CounterRenderer })
                Assert.AreEqual(ball.sortingLayerID, r.sortingLayerID, r.name);
        }

        [Test]
        public void Mask_AffectsOnlyTheBallsOrder()
        {
            SpriteMask mask = Load().EmergenceMask;
            Assert.IsNotNull(mask.sprite);
            Assert.IsTrue(mask.isCustomRangeActive);
            Assert.AreEqual(-1, mask.backSortingOrder, "Exclusive: the cup is not masked.");
            Assert.AreEqual(0, mask.frontSortingOrder, "Inclusive: balls.");
            Assert.AreEqual(SpriteMaskInteraction.None, BallSprite().maskInteraction, "Balls ignore masks unless they belong to a magazine.");
        }

        [Test]
        public void Artwork_IsNeverStretched()
        {
            MagazineBottleView view = Load();
            foreach (Transform t in view.transform.Find("Art").GetComponentsInChildren<Transform>(true))
                Assert.AreEqual(t.localScale.x, t.localScale.y, 1e-6f, $"{t.name} keeps the artwork's proportions.");

            // The short tube is the original tube's pixels: its width is untouched, and it is about one ball tall.
            Sprite tube = view.Tube.sprite;
            var source = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/SarjorluTup/IMG_5778.PNG").OfType<Sprite>().First();
            Assert.AreEqual(source.bounds.size.x, tube.bounds.size.x, source.bounds.size.x * 0.06f, "Same width as the long tube.");
            Assert.Less(tube.bounds.size.y, source.bounds.size.y * 0.5f, "Much shorter than the long tube.");
            Assert.AreEqual(SpriteImportMode.Single, ((TextureImporter)AssetImporter.GetAtPath("Assets/Sprites/SarjorluTup/MagazineTube.png")).spriteImportMode);
        }

        [Test]
        public void Footprint_IsTheWholeArtwork_WiderThanABottle()
        {
            var unit = new BoardMetrics(1f, 0.8f, 0.02f, 1.166f, 0.026f, 0.264f);
            MagazineFootprint footprint = Load().Footprint(unit);
            Assert.Greater(footprint.Width, unit.BottleWidth * 1.8f, "The reservoir is much wider than the tube.");
            Assert.Greater(footprint.Height, unit.BallDiameter * 3f);
        }

        [Test]
        public void Counter_IsWhite_AndCentredInTheWindow()
        {
            MagazineBottleView view = Load();
            var text = view.transform.Find("Art/Mechanism/Counter").GetComponent<TextMesh>();
            Assert.AreEqual(Color.white, text.color);
            Assert.AreEqual(TextAnchor.MiddleCenter, text.anchor);

            Rect window = view.Settings.CounterWindow;
            Bounds body = view.Body.sprite.bounds; // the counter sits inside the reservoir's artwork
            Vector3 local = view.Body.transform.InverseTransformPoint(text.transform.position);
            Assert.IsTrue(body.Contains(new Vector3(local.x, local.y, body.center.z)), "Inside the reservoir.");
            Assert.Greater(window.width, 0f);
        }

        [Test]
        public void GameScene_UsesThePrefab()
        {
            string scene = System.IO.File.ReadAllText("Assets/Scenes/SampleScene.unity");
            string guid = AssetDatabase.AssetPathToGUID(PrefabPath);
            StringAssert.Contains($"magazineBottlePrefab: {{fileID: ", scene);
            StringAssert.Contains(guid, scene, "The scene's BoardView references the MagazineBottle prefab.");
        }
    }
}
