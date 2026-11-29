using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BallSort
{
    /// <summary>
    /// "Out of lives!" message with the live countdown to the next life, built in code from the existing panel and button
    /// art (<see cref="EconomySettings"/>). Blocks the screen behind it until closed; closes itself when a life is back.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OutOfLivesPopup : MonoBehaviour
    {
        private Text message;
        private Coroutine ticker;

        public static OutOfLivesPopup Current { get; private set; }

        public string MessageText => message != null ? message.text : null;

        /// <summary>Shows the message on <paramref name="canvas"/> (one at a time).</summary>
        public static OutOfLivesPopup Show(Canvas canvas)
        {
            if (Current != null) return Current;
            if (canvas == null) return null;
            EconomySettings settings = Economy.Settings;
            Font font = settings != null ? settings.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            RectTransform root = UiKit.Stretch(UiKit.Rect("OutOfLivesPopup", canvas.rootCanvas.transform));
            root.SetAsLastSibling();
            var popup = root.gameObject.AddComponent<OutOfLivesPopup>();
            UiKit.Image("Dim", root, null, new Color(0f, 0f, 0f, 0.6f), raycast: true).preserveAspect = false;
            UiKit.Stretch(root.GetChild(0) as RectTransform);

            Image panel = UiKit.SlicedImage("Panel", root, settings != null ? settings.MessagePanel : null, 120f, 2.2f,
                                            settings != null && settings.MessagePanel != null ? Color.white : new Color(1f, 0.95f, 0.88f));
            UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 560f));

            Color ink = new Color(0.24f, 0.11f, 0.47f);
            Text title = UiKit.Text("Title", panel.transform, font, settings != null ? settings.OutOfLivesTitle : "Out of lives!", 72, ink);
            UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(760f, 100f));
            popup.message = UiKit.Text("Message", panel.transform, font, string.Empty, 52, ink);
            UiKit.Place(popup.message.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(760f, 120f));

            Image button = UiKit.SlicedImage("OkButton", panel.transform, settings != null ? settings.MessageButton : null, 140f, 2.4f,
                                             settings != null && settings.MessageButton != null ? Color.white : new Color(0.3f, 0.75f, 0.3f));
            UiKit.Place(button.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(360f, 130f));
            UiKit.Button(button, popup.Close);
            UiKit.Stretch(UiKit.Outline(UiKit.Text("Label", button.transform, font, settings != null ? settings.OkText : "OK", 56, Color.white),
                                        new Color(0.1f, 0.35f, 0.1f, 1f), 3f).rectTransform);

            Current = popup;
            popup.UpdateMessage(); // filled from the first frame
            return popup;
        }

        public void Close()
        {
            if (Current == this) Current = null;
            Destroy(gameObject);
        }

        private void Start() => ticker = StartCoroutine(Tick());

        private void OnDisable()
        {
            if (ticker != null) StopCoroutine(ticker);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private IEnumerator Tick()
        {
            var wait = new WaitForSecondsRealtime(1f);
            while (true)
            {
                if (!UpdateMessage())
                {
                    Close();
                    yield break;
                }
                yield return wait;
            }
        }

        // False once a life is back (nothing to wait for).
        private bool UpdateMessage()
        {
            PlayerEconomy economy = Economy.Current;
            if (economy.Lives > 0) return false;
            EconomySettings settings = Economy.Settings;
            string format = settings != null ? settings.OutOfLivesMessage : "Next life in {0}";
            if (message != null) message.text = string.Format(format, Economy.FormatTime(economy.SecondsUntilNextLife));
            return true;
        }
    }
}
