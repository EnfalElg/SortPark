using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Development preview for the sliding lid (scene: Assets/Scenes/SlidingLidPreview.unity, created by
    /// Tools ▸ Ball Sort ▸ Create Sliding Lid Preview Scene). Spawns real bottles of different capacities, attaches
    /// the SlidingLid prefab to all but one (to compare with a plain bottle), and offers on-screen buttons for
    /// opening, closing, interruption, instant states, slow motion, the light color and its idle breathing.
    /// Not used by the game.
    /// </summary>
    public sealed class SlidingLidPreview : MonoBehaviour
    {
        [SerializeField] private BottleView bottlePrefab;
        [SerializeField] private SlidingLidAnimator lidPrefab;
        [SerializeField] private BoardLayoutSettings layout;
        [Tooltip("One bottle per entry; the last one has no lid.")]
        [SerializeField] private int[] capacities = { 2, 4, 5, 3 };
        [Min(0.1f)] [SerializeField] private float boardScale = 0.8f;
        [Min(0.5f)] [SerializeField] private float spacing = 2f;

        private const float LoopPause = 0.6f;

        private static readonly (string Name, Color Color)[] LightColors =
        {
            ("White", Color.white), ("Red", new Color(1f, 0.25f, 0.25f)), ("Blue", new Color(0.3f, 0.55f, 1f)),
            ("Green", new Color(0.3f, 1f, 0.4f)), ("Yellow", new Color(1f, 0.9f, 0.3f))
        };

        private readonly List<SlidingLidAnimator> lids = new List<SlidingLidAnimator>();
        private float nextLoop = -1f;
        private bool autoLoop;
        private bool slowMotion;
        private bool idlePulse = true;
        private string status = "";

        private void Start()
        {
            if (bottlePrefab == null || lidPrefab == null || layout == null)
            {
                Debug.LogError($"{name}: assign the bottle prefab, the lid prefab and the layout settings.", this);
                return;
            }

            BoardMetrics metrics = layout.BaseMetrics.Scaled(boardScale);
            float startX = -(capacities.Length - 1) * spacing * 0.5f;
            for (int i = 0; i < capacities.Length; i++)
            {
                BottleView view = Instantiate(bottlePrefab, new Vector3(startX + i * spacing, -3.5f, 0f), Quaternion.identity, transform);
                view.name = $"Bottle_c{capacities[i]}";
                view.Configure(new Bottle(view.name, capacities[i]), metrics);
                if (i == capacities.Length - 1) continue;

                SlidingLidAnimator lid = Instantiate(lidPrefab);
                lid.name = lidPrefab.name;
                lid.GetComponent<SlidingLidMount>().Attach(view.transform, view.transform.InverseTransformPoint(view.MouthPosition), metrics.BottleWidth);
                lid.Opened += () => status = $"{Time.time:0.00}s opened";
                lid.Closed += () => status = $"{Time.time:0.00}s closed";
                lids.Add(lid);
            }
        }

        private void OnDisable() => Time.timeScale = 1f;

        private void OnGUI()
        {
            const float width = 230f, height = 44f;
            GUI.skin.button.fontSize = 20;
            GUI.skin.label.fontSize = 20;
            GUILayout.BeginArea(new Rect(10f, 10f, width, Screen.height - 20f));
            if (GUILayout.Button("Open", GUILayout.Height(height))) ForEach(l => l.Open());
            if (GUILayout.Button("Close", GUILayout.Height(height))) ForEach(l => l.Close());
            if (GUILayout.Button("Toggle", GUILayout.Height(height))) ForEach(l => { if (l.State == SlidingLidAnimator.LidState.Open || l.State == SlidingLidAnimator.LidState.Opening) l.Close(); else l.Open(); });
            if (GUILayout.Button("Open, close mid-way", GUILayout.Height(height))) StartCoroutine(Interrupt());
            if (GUILayout.Button("Open instant", GUILayout.Height(height))) ForEach(l => l.SetOpenInstant());
            if (GUILayout.Button("Close instant", GUILayout.Height(height))) ForEach(l => l.SetClosedInstant());
            autoLoop = GUILayout.Toggle(autoLoop, " Auto loop");
            bool slow = GUILayout.Toggle(slowMotion, " Slow motion (x0.2)");
            if (slow != slowMotion)
            {
                slowMotion = slow;
                Time.timeScale = slow ? 0.2f : 1f;
            }
            bool pulse = GUILayout.Toggle(idlePulse, " Light breathing");
            if (pulse != idlePulse)
            {
                idlePulse = pulse;
                ForEachLight(l => l.IdlePulse = pulse);
            }
            GUILayout.Label("Light color");
            foreach ((string colorName, Color color) in LightColors)
                if (GUILayout.Button(colorName, GUILayout.Height(height * 0.8f))) ForEachLight(l => l.SetColor(color, 0.25f));
            if (lids.Count > 0) GUILayout.Label($"{lids[0].State}  {lids[0].Openness:0.000}\n{status}");
            GUILayout.EndArea();
        }

        private void Update()
        {
            if (!autoLoop || lids.Count == 0 || lids[0].IsAnimating) return;
            if (nextLoop < 0f)
            {
                nextLoop = Time.time + LoopPause;
                return;
            }
            if (Time.time < nextLoop) return;
            nextLoop = -1f;
            ForEach(l => { if (l.IsOpen) l.Close(); else l.Open(); });
        }

        private IEnumerator Interrupt()
        {
            ForEach(l => l.SetClosedInstant());
            ForEach(l => l.Open());
            yield return new WaitForSeconds(0.2f);
            ForEach(l => l.Close());
        }

        private void ForEachLight(System.Action<SlidingLidLight> action)
        {
            foreach (SlidingLidAnimator lid in lids)
            {
                SlidingLidLight light = lid.GetComponentInChildren<SlidingLidLight>();
                if (light != null) action(light);
            }
        }

        private void ForEach(System.Action<SlidingLidAnimator> action)
        {
            foreach (SlidingLidAnimator lid in lids) action(lid);
        }
    }
}
