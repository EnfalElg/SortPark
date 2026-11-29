using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BallSort.Tests
{
    /// <summary>
    /// The Curtain Bottle setup (Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle): all six colors' frame sequences from
    /// Assets/Sprites/PERDELER in numeric order, frames aligned on the bottle's bottom-center, a closed curtain that covers
    /// a capacity-4 bottle completely, the prefabs and the scene assignment.
    /// </summary>
    public class CurtainBottlePrefabTests
    {
        private const string ArtFolder = "Assets/Sprites/PERDELER";
        private const string SettingsPath = "Assets/Data/CurtainSettings.asset";
        private const string CurtainPrefabPath = "Assets/Prefabs/CurtainBottle.prefab";
        private const string ViewPrefabPath = "Assets/Prefabs/Curtains.prefab";
        private const int CanvasWidth = 2480, CanvasHeight = 3508;

        private static readonly (string folder, string colorId)[] Colors =
        {
            ("Kırmızı perde", "red"), ("Mavi perde", "darkblue"), ("Mavi perde", "blue"), ("Yeşil perde", "green"),
            ("Sarı perde", "yellow"), ("Turuncu perde", "orange"), ("Mor perde", "purple")
        };
        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"{path} is missing. Run Tools ▸ Ball Sort ▸ Rebuild Curtain Bottle.");
            return asset;
        }

        private static CurtainSettings Settings => Load<CurtainSettings>(SettingsPath);

        private static Sprite[] Frames(string colorId)
        {
            Assert.IsTrue(Settings.TryGetFrames(colorId, out Sprite[] frames), colorId);
            return frames;
        }

        [Test]
        public void AllSixColors_HaveTheirFramesInNumericOrder()
        {
            // Six artworks; the blue one serves "darkblue" (the levels' curtain colour) and "blue" (older content).
            CollectionAssert.AreEquivalent(new[] { "red", "darkblue", "blue", "green", "yellow", "orange", "purple" },
                                           Settings.Sequences.Select(s => s.colorId).ToArray());
            CollectionAssert.AreEqual(Frames("blue"), Frames("darkblue"), "Dark blue reuses the blue curtain artwork, frame for frame.");
            foreach ((string folder, string colorId) in Colors)
            {
                Assert.IsTrue(Settings.TryGetFrames(colorId, out Sprite[] frames), colorId);
                Assert.AreEqual(9, frames.Length, $"{colorId}: the folder's nine frames.");
                for (int i = 0; i < frames.Length; i++)
                {
                    string path = AssetDatabase.GetAssetPath(frames[i]);
                    Assert.AreEqual($"{ArtFolder}/{folder}/Untitled_Artwork-{i + 1}.png".Normalize(), path.Normalize(), $"{colorId} frame {i}.");
                }
            }
        }

        [Test]
        public void EveryFrame_SharesTheBottlePivot_SoTheSequenceLinesUp()
        {
            Vector2? pivot = null;
            foreach (CurtainSettings.ColorSequence sequence in Settings.Sequences)
            {
                foreach (Sprite frame in sequence.frames)
                {
                    Vector2 normalized = new Vector2(frame.pivot.x / frame.rect.width, frame.pivot.y / frame.rect.height);
                    Assert.AreEqual(frame.texture.width, frame.rect.width, 0.5f, $"{frame.name}: the whole canvas.");
                    if (pivot == null) pivot = normalized;
                    else Assert.Less(Vector2.Distance(pivot.Value, normalized), 1e-4f, $"{frame.name} pivot.");
                }
            }
            Assert.AreEqual(0.5246f, pivot.Value.x, 1e-3f, "On the curtain's middle column (1301 of 2480).");
        }

        [Test]
        public void TheClosedCurtain_IsOpaqueOverTheWholeHiddenBottle_InEveryColor()
        {
            // The capacity-4 bottle at its place on the canvas (the frames' pivot, the configured width): full width up to
            // its rim, rounded at the bottom.
            Settings.TryGetFrames("red", out Sprite[] red);
            float centerColumn = red[0].pivot.x / red[0].rect.width * CanvasWidth;
            float bottomRow = (1f - red[0].pivot.y / red[0].rect.height) * CanvasHeight;
            float width = Settings.BottleWidthPixels;
            float height = width * 3.55f / 1.166f; // a standard capacity-4 bottle's proportions
            float radius = width * 0.5f;
            foreach ((string folder, string colorId) in Colors)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    Assert.IsTrue(Settings.TryGetFrames(colorId, out Sprite[] frames), colorId);
                    Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(frames[0]))));
                    Color32[] pixels = texture.GetPixels32();
                    int w = texture.width, h = texture.height;
                    for (float up = 0f; up <= height; up += 6f)
                    {
                        float half = up >= radius ? radius : Mathf.Sqrt(radius * radius - (radius - up) * (radius - up));
                        int row = Mathf.RoundToInt(bottomRow - up);
                        for (float dx = -half; dx <= half; dx += 6f)
                        {
                            int x = Mathf.RoundToInt(centerColumn + dx);
                            byte alpha = pixels[(h - 1 - row) * w + x].a;
                            Assert.GreaterOrEqual(alpha, (byte)250, $"{colorId}: the curtain shows through at column {x}, row {row}.");
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(texture);
                }
            }
        }

        [Test]
        public void Prefabs_AreBuilt_InFrontOfTheBottle_AndAssignedToTheScene()
        {
            var curtain = Load<CurtainBottleView>(CurtainPrefabPath);
            Assert.IsNotNull(curtain.Curtain);
            Assert.AreSame(Settings, curtain.Settings);
            Assert.Greater(curtain.Curtain.sortingOrder, 2, "In front of the glass (1), the lid (2) and the balls (0).");
            var view = Load<CurtainsView>(ViewPrefabPath);
            Assert.AreSame(Settings, view.Settings);

            string scene = File.ReadAllText("Assets/Scenes/SampleScene.unity");
            StringAssert.Contains(AssetDatabase.AssetPathToGUID(ViewPrefabPath), scene);
        }

        [Test]
        public void TheOpening_FadesOnlyDuringTheFinalRise()
        {
            Assert.LessOrEqual(Settings.FadeDuration, Settings.RiseDuration, "The fade is part of the rise.");
            Assert.Greater(Settings.RiseDistance, 0f);
            Assert.Greater(Settings.FrameDuration, 0f);
        }
    }
}
