using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BallSort.EditorTools
{
    /// <summary>
    /// Tools ▸ Ball Sort ▸ Haptics Tester: switch haptics on/off, fire a tap or a bottle completion pattern, and watch every
    /// haptic event the game sends (in Play Mode). The editor itself never vibrates: on a device the same calls drive the
    /// Taptic Engine (iOS) or the Vibrator (Android), so the feel must be checked on a phone.
    /// </summary>
    public sealed class HapticsTesterWindow : EditorWindow
    {
        private const int MaxLog = 40;
        private readonly List<string> log = new List<string>();
        private Vector2 scroll;
        private static readonly object TestOwner = new object();

        [MenuItem("Tools/Ball Sort/Haptics Tester")]
        public static void Open() => GetWindow<HapticsTesterWindow>("Haptics");

        private void OnEnable()
        {
            Haptics.Played += Record;
            Haptics.LogInEditor = true;
        }

        private void OnDisable()
        {
            Haptics.Played -= Record;
            Haptics.LogInEditor = false;
        }

        private void Record(HapticKind kind, float intensity)
        {
            log.Insert(0, $"{Time.realtimeSinceStartup:0.000}s  {kind}  {intensity:0.00}");
            if (log.Count > MaxLog) log.RemoveAt(log.Count - 1);
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("The editor never vibrates. Use this to check which events the game sends; feel them on an " +
                                    "iOS or Android device. Events are only sent in Play Mode.", MessageType.Info);
            bool enabled = EditorGUILayout.Toggle("Haptics enabled", Haptics.Enabled);
            if (enabled != Haptics.Enabled) Haptics.SetEnabled(enabled);
            EditorGUILayout.LabelField("Device support", Haptics.IsSupported ? "yes" : "no (editor / desktop: silent)");

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Tap")) Haptics.Tap();
                if (GUILayout.Button("Bottle completion (1.2 s)")) Haptics.PlayCompletion(TestOwner, 1.2f, 0.8f);
                if (GUILayout.Button("Stop")) Haptics.StopAll();
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.LabelField("Completion playing", Haptics.IsCompletionPlaying ? "yes" : "no");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Events (newest first)", EditorStyles.boldLabel);
            if (GUILayout.Button("Clear", GUILayout.Width(60))) log.Clear();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (string line in log) EditorGUILayout.LabelField(line);
            EditorGUILayout.EndScrollView();
        }
    }
}
