using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Tools ▸ Ball Sort ▸ Set Up Win Panel, Refill Lives and Level Badge. Idempotent; safe to run again. Run after
    /// Set Up Profile, Out of Moves and Font (it reuses that tool's top bar and helpers).
    ///
    /// - Win panel prefab: the "You Won!" popup's art (its content is built in code).
    /// - Main Menu: the Refill Lives popup (offered by Play with no lives), the top bar's lives layout (count on the
    ///   heart, countdown in the pill) and the Play button's difficulty sprites by colour (Normal green, Hard navy,
    ///   Super Hard red).
    /// - Game scene: the difficulty-coloured "Level X" badge at the top of GameUI.
    /// </summary>
    public static class WinLivesSetup
    {
        public const string RefillPanelName = "RefillLivesPanel";
        public const string BadgeName = "LevelBadge";
        public const string WinPrefabPath = "Assets/Prefabs/UI/WinResultPanel.prefab";

        private const string ProfileFolder = "Assets/profil";
        private const string LastPanelsFolder = "Assets/Sprites/LastPanels";
        private const string NoMovesFolder = "Assets/no avaliable moves";
        private const string FrameFolder = "Assets/Sprites/ShopAndLeaderBoard/Level içi çerceveler "; // (the folder name ends with a space)
        private const string GlowPath = "Assets/VFX/Textures/VFX_SoftGlow.png";
        private const string SparklePath = "Assets/VFX/Textures/VFX_Sparkle.png";

        [MenuItem("Tools/Ball Sort/Set Up Win Panel, Refill Lives and Level Badge")]
        public static void SetUp()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Font font = ProfileUiSetup.UiFont();
            bool win = SetUpWinPrefab(font);
            bool badge = SetUpBadge(font);
            bool menu = SetUpMainMenu(font);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Win & Lives] win panel: {Ok(win)}, level badge: {Ok(badge)}, main menu (refill, lives, play sprites): {Ok(menu)}.");
        }

        /// <summary>Batch mode entry point.</summary>
        public static void SetUpBatch() => SetUp();

        private static string Ok(bool value) => value ? "ok" : "FAILED";

        private static bool SetUpWinPrefab(Font font)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(WinPrefabPath);
            if (root == null) return false;
            try
            {
                if (!root.TryGetComponent(out WinResultView view)) return false;
                for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                if (root.TryGetComponent(out CanvasGroup group))
                {
                    group.alpha = 1f;
                    group.interactable = true;
                    group.blocksRaycasts = true;
                }
                view.SetArt(ProfileUiSetup.ArtOf(ProfileFolder, "Empty cream panel with satin purple rim"),
                            ProfileUiSetup.ArtOf(ProfileFolder, "Blank purple level pill badge-9"),
                            ProfileUiSetup.ArtOf(LastPanelsFolder, "leaderb icon"),
                            ProfileUiSetup.ArtOf(LastPanelsFolder, "Golden Star Coin Icon"),
                            ProfileUiSetup.ArtOf(NoMovesFolder, "Parlak altın sarısı yuvarlak oyun düğmesi"),
                            MenuPolishSetup.MainSprite(GlowPath), MenuPolishSetup.MainSprite(SparklePath), font);
                ProfileUiSetup.Dim(view);
                EditorUtility.SetDirty(view);
                PrefabUtility.SaveAsPrefabAsset(root, WinPrefabPath, out bool success);
                return success;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // "Level X" in the difficulty frame, top centre of GameUI (under the popups, above the board; never a raycast target).
        private static bool SetUpBadge(Font font)
        {
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.GameScenePath, OpenSceneMode.Single);
            GameHudView hud = ProfileUiSetup.FindIn<GameHudView>(scene);
            LevelFlow flow = ProfileUiSetup.FindIn<LevelFlow>(scene);
            if (hud == null || flow == null) return false;
            Transform canvas = hud.transform.parent;

            Transform existing = canvas.Find(BadgeName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(BadgeName, typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, -200f);
            rect.sizeDelta = new Vector2(470f, 140f);
            rect.localScale = Vector3.one;
            rect.SetSiblingIndex(hud.transform.GetSiblingIndex() + 1);

            for (int i = rect.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rect.GetChild(i).gameObject);
            Sprite normal = ProfileUiSetup.SpriteOf(FrameFolder, "Normal");
            Sprite hard = ProfileUiSetup.SpriteOf(FrameFolder, "IMG_5865 2");       // navy
            Sprite superHard = ProfileUiSetup.SpriteOf(FrameFolder, "IMG_5865 1");  // red
            Image frame = UiKit.Image("Frame", rect, normal);
            frame.preserveAspect = false;
            frame.raycastTarget = false;
            UiKit.Stretch(frame.rectTransform);
            Text label = UiKit.Text("Label", frame.transform, font, "Level 1", 72, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            UiKit.Stretch(label.rectTransform, 40f, 14f, 40f, 14f);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 36;
            label.resizeTextMaxSize = 72;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            UiKit.Outline(label, new Color(0.1f, 0.05f, 0.2f, 0.85f), 3f);

            if (!go.TryGetComponent(out LevelBadgeView view)) view = go.AddComponent<LevelBadgeView>();
            view.SetUp(flow, frame, label, normal, hard, superHard);
            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return normal != null && hard != null && superHard != null;
        }

        private static bool SetUpMainMenu(Font font)
        {
            Scene scene = EditorSceneManager.OpenScene(GameSessionSetup.MainMenuScenePath, OpenSceneMode.Single);
            MenuPages pages = ProfileUiSetup.FindIn<MenuPages>(scene);
            MainMenuController controller = ProfileUiSetup.FindIn<MainMenuController>(scene);
            if (pages == null || controller == null) return false;
            var canvas = (RectTransform)pages.transform;

            Transform existing = canvas.Find(RefillPanelName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(RefillPanelName, typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.SetAsLastSibling();
            if (!go.TryGetComponent(out RefillLivesPanel refill)) refill = go.AddComponent<RefillLivesPanel>();
            refill.SetArt(ProfileUiSetup.ArtOf(ProfileFolder, "Empty cream panel with satin purple rim"),
                          ProfileUiSetup.ArtOf(ProfileFolder, "Blank purple level pill badge-9"),
                          ProfileUiSetup.ArtOf(ProfileFolder, "Satin Purple Close Button-8"), // no red X exists in the project
                          ProfileUiSetup.ArtOf(LastPanelsFolder, "Softly lit dimensional red heart"),
                          ProfileUiSetup.ArtOf(NoMovesFolder, "Parlak altın sarısı yuvarlak oyun düğmesi"),
                          ProfileUiSetup.ArtOf(LastPanelsFolder, "Golden Star Coin Icon"),
                          font);
            ProfileUiSetup.Dim(refill);
            EditorUtility.SetDirty(refill);

            var keep = new SerializedObject(pages).FindProperty("keepAbovePages");
            var above = new List<RectTransform>();
            for (int i = 0; i < keep.arraySize; i++)
                if (keep.GetArrayElementAtIndex(i).objectReferenceValue is RectTransform r && r != rect) above.Add(r);
            above.Add(rect);
            pages.SetKeepAbovePages(above);
            EditorUtility.SetDirty(pages);

            var so = new SerializedObject(controller);
            so.FindProperty("refillLives").objectReferenceValue = refill;
            so.FindProperty("normalSprite").objectReferenceValue = MenuPolishSetup.MainSprite(MenuPolishSetup.NormalPlayPath);
            so.FindProperty("hardSprite").objectReferenceValue = MenuPolishSetup.MainSprite(MenuPolishSetup.HardPlayPath);
            so.FindProperty("superHardSprite").objectReferenceValue = MenuPolishSetup.MainSprite(MenuPolishSetup.SuperHardPlayPath);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return true;
        }
    }
}
