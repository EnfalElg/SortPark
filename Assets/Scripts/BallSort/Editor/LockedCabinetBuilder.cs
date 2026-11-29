using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Builds the Locked Cabinet / Key Ball feature from the artwork in Assets/Sprites/AnahtarVeKilitliKapi
    /// (Tools ▸ Ball Sort ▸ Rebuild Locked Cabinet):
    ///   - imports every piece as one sprite cut to its visible (alpha) bounds, measured from the PNG itself (pixels
    ///     untouched); the housing and the door get 9-slice borders and Full Rect meshes so only their plain middle
    ///     widens for 2-5 bottles;
    ///   - a small white sprite for the door's opening mask;
    ///   - the settings assets (kept as they are when they already exist) and the art catalog;
    ///   - the KeyBall prefab (a Ball with the transparent bubble and a key inside) and the LockedCabinet prefab;
    ///   - wires SampleScene: the BoardView's Key Ball prefab, a LockedCabinetsView on the board, and the
    ///     LevelBootstrapper's reference to it.
    /// Missing artwork is reported, never replaced.
    /// </summary>
    public static class LockedCabinetBuilder
    {
        private const string ArtFolder = "Assets/Sprites/AnahtarVeKilitliKapi";
        private const string KeysFolder = ArtFolder + "/Anahtarlar";
        private const string DoorFolder = ArtFolder + "/Kapı parçaları";
        private const string LocksFolder = ArtFolder + "/Kilit ve kırık kilitler";
        private const string FragmentsFolder = ArtFolder + "/Kırık kapı parçaları ";
        private const string BubblePath = ArtFolder + "/Seffaf.png";
        private const string HousingPath = DoorFolder + "/IMG_5765.PNG";
        private const string DoorPath = DoorFolder + "/IMG_5764.PNG";

        private const string GeneratedFolder = "Assets/Sprites/Generated";
        private const string MaskPath = GeneratedFolder + "/CabinetOpeningMask.png";

        public const string KeyBallPrefabPath = "Assets/Prefabs/KeyBall.prefab";
        public const string CabinetPrefabPath = "Assets/Prefabs/LockedCabinet.prefab";
        private const string BallPrefabPath = "Assets/Prefabs/Ball.prefab";
        private const string GameScenePath = "Assets/Scenes/SampleScene.unity";

        public const string LayoutPath = "Assets/Data/CabinetLayoutSettings.asset";
        public const string ArtPath = "Assets/Data/LockedCabinetArt.asset";
        private const string BurstPath = "Assets/Data/KeyBubbleBurstSettings.asset";
        private const string FlightPath = "Assets/Data/KeyFlightSettings.asset";
        private const string LockBreakPath = "Assets/Data/LockBreakSettings.asset";
        private const string DoorSettingsPath = "Assets/Data/CabinetDoorSettings.asset";
        private const string FragmentSettingsPath = "Assets/Data/CabinetFragmentSettings.asset";

        // Key / lock variants, from the artwork (one key PNG per color; full lock, then its broken pieces: the two
        // colored halves and the two purple rim halves, in file order).
        private static readonly (string id, string key, string fullLock, string[] pieces)[] Variants =
        {
            (LockVariants.Red, "Untitled_Artwork 1.png", "IMG_5731.PNG", new[] { "IMG_5743.PNG", "IMG_5744.PNG", "IMG_5742.PNG", "IMG_5740.PNG" }),
            (LockVariants.Blue, "Untitled_Artwork 2.png", "IMG_5729.PNG", new[] { "IMG_5732.PNG", "IMG_5733.PNG", "IMG_5734.PNG", "IMG_5735.PNG" }),
            (LockVariants.Green, "Untitled_Artwork.png", "IMG_5730.PNG", new[] { "IMG_5736.PNG", "IMG_5737.PNG", "IMG_5738.PNG", "IMG_5739.PNG" }),
        };

        // Where each broken lock piece sits on the intact lock (lock widths from its center): colored halves left /
        // right of the keyhole, purple rim halves (lower left, upper right) around them.
        private static readonly Vector2[] LockPieceOffsets =
        {
            new Vector2(-0.2f, 0f), new Vector2(0.21f, -0.01f), new Vector2(-0.11f, -0.06f), new Vector2(0.11f, 0.06f)
        };

        // Housing (IMG_5765) in its own pixels: the opening between the posts and below the top bar, measured from
        // the PNG's alpha (posts end at 178 / 179 px from the sides, the top bar at 281 px); the door (IMG_5764) is
        // inset 21 px left / right, 208 px from the top and 132 px from the bottom of the housing.
        private const float HousingLeftPost = 178f, HousingRightPost = 179f, HousingTopBar = 281f;
        private static readonly Vector4 DoorInsets = new Vector4(21f, 21f, 208f, 132f);
        // 9-slice borders (left, bottom, right, top): posts with the feet and the rounded top corners stay fixed.
        private static readonly Vector4 HousingBorder = new Vector4(192f, 0f, 192f, 640f);
        private static readonly Vector4 DoorBorder = new Vector4(120f, 0f, 120f, 0f);

        // Broken housing fragments: anchor, center in housing pixels (x inward from that edge, y from the bottom).
        private static readonly (string file, LockedCabinetArt.FragmentAnchor anchor, Vector2 position, float spacing)[] HousingFragments =
        {
            ("IMG_5754.PNG", LockedCabinetArt.FragmentAnchor.LeftEdge, new Vector2(201f, 3343f), 0f),   // top-left corner and post
            ("IMG_5752.PNG", LockedCabinetArt.FragmentAnchor.RightEdge, new Vector2(143f, 3363f), 0f),  // top-right corner and post
            ("IMG_5755.PNG", LockedCabinetArt.FragmentAnchor.LeftEdge, new Vector2(96f, 1148f), 0f),    // left post with foot
            ("IMG_5757.PNG", LockedCabinetArt.FragmentAnchor.RightEdge, new Vector2(95f, 558f), 0f),    // right foot
            ("IMG_5756.PNG", LockedCabinetArt.FragmentAnchor.RightEdge, new Vector2(66f, 1715f), 0f),   // right post
            ("IMG_5753.PNG", LockedCabinetArt.FragmentAnchor.AlongTop, new Vector2(0f, 4308f), 760f),   // top bar
        };
        private static readonly string[] DoorChunks = { "IMG_5746.PNG", "IMG_5747.PNG", "IMG_5748.PNG", "IMG_5749.PNG", "IMG_5750.PNG", "IMG_5751.PNG" };

        // Inside the cabinet's SortingGroup: the door behind the housing (masked), the lock and its flash in front.
        public const int DoorOrder = 0;
        public const int HousingOrder = 1;
        public const int LockOrder = 2;
        public const int FlashOrder = 3;
        // The cabinet as a whole: in front of the hidden bottles (glass 1) and balls (0).
        public const int CabinetGroupOrder = 2;
        private const int KeyInBubbleOrder = -1; // behind the bubble's highlights

        [MenuItem("Tools/Ball Sort/Rebuild Locked Cabinet")]
        public static void Build()
        {
            var missing = new List<string>();
            Sprite bubble = Slice(BubblePath, Vector4.zero, missing);
            Sprite housing = Slice(HousingPath, HousingBorder, missing);
            Sprite door = Slice(DoorPath, DoorBorder, missing);
            var variantArt = new List<LockedCabinetArt.Variant>();
            foreach ((string id, string key, string fullLock, string[] pieces) in Variants)
            {
                var variant = new LockedCabinetArt.Variant
                {
                    id = id,
                    key = Slice($"{KeysFolder}/{key}", Vector4.zero, missing),
                    lockSprite = Slice($"{LocksFolder}/{fullLock}", Vector4.zero, missing),
                    pieces = pieces.Select((p, i) => new LockedCabinetArt.LockPiece
                    {
                        sprite = Slice($"{LocksFolder}/{p}", Vector4.zero, missing), offset = LockPieceOffsets[i]
                    }).ToArray()
                };
                variantArt.Add(variant);
            }
            var fragments = HousingFragments.Select(f => new LockedCabinetArt.CabinetFragment
            {
                sprite = Slice($"{FragmentsFolder}/{f.file}", Vector4.zero, missing), anchor = f.anchor, position = f.position, spacing = f.spacing
            }).ToArray();
            Sprite[] chunks = DoorChunks.Select(f => Slice($"{FragmentsFolder}/{f}", Vector4.zero, missing)).ToArray();
            if (missing.Count > 0)
            {
                Debug.LogError($"[Locked Cabinet] Missing artwork, nothing built: {string.Join(", ", missing)}");
                return;
            }

            Sprite mask = EnsureMaskSprite();
            RectInt housingBounds = AlphaBounds(HousingPath);

            CabinetLayoutSettings layout = GetOrCreate<CabinetLayoutSettings>(LayoutPath);
            var layoutSo = new SerializedObject(layout);
            layoutSo.FindProperty("artWidth").floatValue = housingBounds.width;
            layoutSo.FindProperty("artHeight").floatValue = housingBounds.height;
            layoutSo.FindProperty("leftPost").floatValue = HousingLeftPost;
            layoutSo.FindProperty("rightPost").floatValue = HousingRightPost;
            layoutSo.FindProperty("topBar").floatValue = HousingTopBar;
            layoutSo.FindProperty("doorInsets").vector4Value = DoorInsets;
            layoutSo.ApplyModifiedPropertiesWithoutUndo();

            LockedCabinetArt art = GetOrCreate<LockedCabinetArt>(ArtPath);
            var artSo = new SerializedObject(art);
            SetArray(artSo.FindProperty("variants"), variantArt, (p, v) =>
            {
                p.FindPropertyRelative("id").stringValue = v.id;
                p.FindPropertyRelative("key").objectReferenceValue = v.key;
                p.FindPropertyRelative("lockSprite").objectReferenceValue = v.lockSprite;
                SetArray(p.FindPropertyRelative("pieces"), v.pieces, (pp, piece) =>
                {
                    pp.FindPropertyRelative("sprite").objectReferenceValue = piece.sprite;
                    pp.FindPropertyRelative("offset").vector2Value = piece.offset;
                });
            });
            SetArray(artSo.FindProperty("housingFragments"), fragments, (p, f) =>
            {
                p.FindPropertyRelative("sprite").objectReferenceValue = f.sprite;
                p.FindPropertyRelative("anchor").enumValueIndex = (int)f.anchor;
                p.FindPropertyRelative("position").vector2Value = f.position;
                p.FindPropertyRelative("spacing").floatValue = f.spacing;
            });
            SetArray(artSo.FindProperty("doorChunks"), chunks, (p, s) => p.objectReferenceValue = s);
            artSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(art);

            var burst = GetOrCreate<KeyBubbleBurstSettings>(BurstPath);
            var flight = GetOrCreate<KeyFlightSettings>(FlightPath);
            var lockBreak = GetOrCreate<LockBreakSettings>(LockBreakPath);
            var doorSettings = GetOrCreate<CabinetDoorSettings>(DoorSettingsPath);
            var fragmentSettings = GetOrCreate<CabinetFragmentSettings>(FragmentSettingsPath);
            AssetDatabase.SaveAssets();

            var ballPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BallPrefabPath);
            SpriteRenderer ballSprite = ballPrefab.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Sprite");
            Material lit = ballSprite.sharedMaterial;
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(SlidingLidBuilder.UnlitSpriteMaterialPath);

            BuildKeyBallPrefab(ballPrefab, bubble, lit);
            BuildCabinetPrefab(housing, door, mask, variantArt[0].lockSprite, lit, unlit);
            WireGameScene(art, layout, burst, flight, lockBreak, doorSettings, fragmentSettings, lit);
            Debug.Log($"[Locked Cabinet] Built {KeyBallPrefabPath}, {CabinetPrefabPath} and the settings in Assets/Data.");
        }

        // A Ball whose sprite is the transparent bubble, with the key inside it (KeyBallView picks the variant).
        private static void BuildKeyBallPrefab(GameObject ballPrefab, Sprite bubble, Material lit)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(ballPrefab);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "KeyBall";
            try
            {
                SpriteRenderer sprite = root.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.name == "Sprite");
                Transform mystery = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MysterySprite");
                if (mystery != null) Object.DestroyImmediate(mystery.gameObject);
                sprite.sprite = bubble;

                var ball = new SerializedObject(root.GetComponent<BallView>());
                ball.FindProperty("mysteryRenderer").objectReferenceValue = null;
                ball.FindProperty("revealSettings").objectReferenceValue = null;
                ball.FindProperty("visibleRect").rectValue = new Rect(0f, 0f, 1f, 1f); // the bubble slice is its visible bounds
                ball.ApplyModifiedPropertiesWithoutUndo();

                var keyGo = new GameObject("Key");
                keyGo.transform.SetParent(sprite.transform, false);
                var key = keyGo.AddComponent<SpriteRenderer>();
                key.sharedMaterial = lit;
                key.sortingOrder = KeyInBubbleOrder;

                var view = root.AddComponent<KeyBallView>();
                var viewSo = new SerializedObject(view);
                viewSo.FindProperty("bubble").objectReferenceValue = sprite;
                viewSo.FindProperty("key").objectReferenceValue = key;
                viewSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, KeyBallPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildCabinetPrefab(Sprite housing, Sprite door, Sprite mask, Sprite defaultLock, Material lit, Material unlit)
        {
            var root = new GameObject("LockedCabinet");
            try
            {
                var group = root.AddComponent<SortingGroup>();
                group.sortingOrder = CabinetGroupOrder;

                SpriteRenderer doorRenderer = CreateRenderer("Door", root.transform, door, DoorOrder, lit);
                doorRenderer.drawMode = SpriteDrawMode.Sliced;
                doorRenderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

                var maskGo = new GameObject("DoorMask");
                maskGo.transform.SetParent(root.transform, false);
                var spriteMask = maskGo.AddComponent<SpriteMask>();
                spriteMask.sprite = mask;
                spriteMask.isCustomRangeActive = true;
                spriteMask.backSortingOrder = DoorOrder - 1;
                spriteMask.frontSortingOrder = DoorOrder;

                SpriteRenderer housingRenderer = CreateRenderer("Housing", root.transform, housing, HousingOrder, lit);
                housingRenderer.drawMode = SpriteDrawMode.Sliced;
                SpriteRenderer lockRenderer = CreateRenderer("Lock", root.transform, defaultLock, LockOrder, lit);
                SpriteRenderer flash = CreateRenderer("Flash", root.transform, null, FlashOrder, unlit);
                flash.enabled = false;

                var view = root.AddComponent<LockedCabinetView>();
                var so = new SerializedObject(view);
                so.FindProperty("housing").objectReferenceValue = housingRenderer;
                so.FindProperty("door").objectReferenceValue = doorRenderer;
                so.FindProperty("doorMask").objectReferenceValue = spriteMask;
                so.FindProperty("lockRenderer").objectReferenceValue = lockRenderer;
                so.FindProperty("flash").objectReferenceValue = flash;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, CabinetPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Opens the game scene additively unless it is the open scene (left dirty for the user to save).
        private static void WireGameScene(LockedCabinetArt art, CabinetLayoutSettings layout, KeyBubbleBurstSettings burst,
                                          KeyFlightSettings flight, LockBreakSettings lockBreak, CabinetDoorSettings door,
                                          CabinetFragmentSettings fragments, Material lit)
        {
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);

            GameObject[] roots = scene.GetRootGameObjects();
            BoardView boardView = roots.SelectMany(r => r.GetComponentsInChildren<BoardView>(true)).FirstOrDefault();
            LevelBootstrapper bootstrapper = roots.SelectMany(r => r.GetComponentsInChildren<LevelBootstrapper>(true)).FirstOrDefault();
            if (boardView == null || bootstrapper == null)
            {
                Debug.LogError($"[Locked Cabinet] {GameScenePath} has no BoardView or LevelBootstrapper; wire the Key Ball prefab and a LockedCabinetsView manually.");
            }
            else
            {
                var boardSo = new SerializedObject(boardView);
                boardSo.FindProperty("keyBallPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<BallView>(KeyBallPrefabPath);
                boardSo.ApplyModifiedPropertiesWithoutUndo();

                LockedCabinetsView cabinets = boardView.GetComponent<LockedCabinetsView>();
                if (cabinets == null) cabinets = boardView.gameObject.AddComponent<LockedCabinetsView>();
                var so = new SerializedObject(cabinets);
                so.FindProperty("cabinetPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<LockedCabinetView>(CabinetPrefabPath);
                so.FindProperty("art").objectReferenceValue = art;
                so.FindProperty("layout").objectReferenceValue = layout;
                so.FindProperty("spriteMaterial").objectReferenceValue = lit;
                so.FindProperty("bubbleBurst").objectReferenceValue = burst;
                so.FindProperty("keyFlight").objectReferenceValue = flight;
                so.FindProperty("lockBreak").objectReferenceValue = lockBreak;
                so.FindProperty("door").objectReferenceValue = door;
                so.FindProperty("fragments").objectReferenceValue = fragments;
                so.ApplyModifiedPropertiesWithoutUndo();

                var bootSo = new SerializedObject(bootstrapper);
                bootSo.FindProperty("cabinets").objectReferenceValue = cabinets;
                bootSo.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                if (!wasOpen) EditorSceneManager.SaveScene(scene);
            }

            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        // ------------------------------------------------------------------ artwork import

        // Imports the PNG as a single sprite cut to its alpha bounds (pivot centered). Borders > 0 make it 9-sliceable
        // (Full Rect mesh). Only the slicing changes; the pixels never do.
        private static Sprite Slice(string path, Vector4 border, List<string> missing)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                missing.Add(path);
                return null;
            }

            string name = Path.GetFileNameWithoutExtension(path);
            Sprite existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(s => s.name == name);
            bool sliced = existing != null && existing.border == border &&
                          (border == Vector4.zero || importer.spriteImportMode == SpriteImportMode.Multiple);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool meshOk = border == Vector4.zero || settings.spriteMeshType == SpriteMeshType.FullRect;
            if (sliced && meshOk) return existing;

            RectInt bounds = AlphaBounds(path);
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            provider.SetSpriteRects(new[]
            {
                new SpriteRect
                {
                    name = name,
                    rect = new Rect(bounds.x, bounds.y, bounds.width, bounds.height),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    border = border,
                    spriteID = GUID.Generate()
                }
            });
            provider.Apply();

            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.ReadTextureSettings(settings);
            if (border != Vector4.zero) settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(s => s.name == name);
            if (sprite == null) missing.Add(path + " (slicing failed)");
            return sprite;
        }

        // Visible bounds (alpha > 8) in source pixels, origin bottom-left (Unity's sprite rect convention).
        private static RectInt AlphaBounds(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(path));
                Color32[] pixels = texture.GetPixels32();
                int width = texture.width, height = texture.height;
                int minX = width, minY = height, maxX = -1, maxY = -1;
                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[row + x].a <= 8) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
                return maxX < 0 ? new RectInt(0, 0, width, height) : new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static Sprite EnsureMaskSprite()
        {
            if (!AssetDatabase.IsValidFolder(GeneratedFolder)) AssetDatabase.CreateFolder("Assets/Sprites", "Generated");
            if (AssetDatabase.LoadAssetAtPath<Sprite>(MaskPath) == null)
            {
                var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
                texture.SetPixels32(Enumerable.Repeat(new Color32(255, 255, 255, 255), 64).ToArray());
                File.WriteAllBytes(MaskPath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(MaskPath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(MaskPath);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 8f;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(MaskPath);
        }

        // ------------------------------------------------------------------ helpers

        private static SpriteRenderer CreateRenderer(string name, Transform parent, Sprite sprite, int order, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (material != null) renderer.sharedMaterial = material;
            return renderer;
        }

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void SetArray<T>(SerializedProperty array, IList<T> items, System.Action<SerializedProperty, T> write)
        {
            array.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) write(array.GetArrayElementAtIndex(i), items[i]);
        }
    }
}
