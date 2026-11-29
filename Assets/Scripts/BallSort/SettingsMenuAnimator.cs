
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class SettingsMenuAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Button settingsButton;
    [SerializeField] private RectTransform[] menuButtons;
    [SerializeField] private CanvasGroup darkOverlay;

    [Header("Slide Animation")]
    [SerializeField] private float slideDistance = 250f;
    [SerializeField] private float slideDuration = 0.25f;
    [SerializeField] private float staggerDelay = 0.06f;

    [SerializeField] private Ease openEase = Ease.OutBack;
    [SerializeField] private Ease closeEase = Ease.InCubic;

    [Header("Background Dimming")]
    [Range(0f, 1f)]
    [SerializeField] private float dimAlpha = 0.65f;

    [SerializeField] private float dimDuration = 0.25f;

    private Vector2[] openPositions;
    private Button[] actionButtons;

    private Sequence currentSequence;
    private bool isOpen;

    private void Awake()
    {
        int count = menuButtons.Length;

        openPositions = new Vector2[count];
        actionButtons = new Button[count];

        // Save the final positions of all menu buttons.
        for (int i = 0; i < count; i++)
        {
            RectTransform button = menuButtons[i];

            openPositions[i] = button.anchoredPosition;

            // Move buttons to the right before opening.
            button.anchoredPosition =
                openPositions[i] + Vector2.right * slideDistance;

            actionButtons[i] = button.GetComponent<Button>();

            if (actionButtons[i] != null)
                actionButtons[i].interactable = false;

            button.gameObject.SetActive(false);
        }

        // Initially, the background is not darkened.
        darkOverlay.alpha = 0f;
        darkOverlay.interactable = false;
        darkOverlay.blocksRaycasts = false;

        isOpen = false;

        settingsButton.onClick.AddListener(ToggleMenu);
    }

    /// <summary>The slide menu is open (or opening).</summary>
    public bool IsOpen => isOpen;

    /// <summary>Slides the menu closed (e.g. when a dialog opened from it takes over). Nothing happens if it is closed.</summary>
    public void Close()
    {
        if (isOpen) ToggleMenu();
    }

    private void ToggleMenu()
    {
        // Stop any unfinished animation.
        currentSequence?.Kill();

        isOpen = !isOpen;

        currentSequence = DOTween.Sequence();

        if (isOpen)
            OpenMenu();
        else
            CloseMenu();
    }

    private void OpenMenu()
    {
        // Prevent interaction with gameplay UI.
        darkOverlay.blocksRaycasts = true;

        // Fade in the dark overlay.
        currentSequence.Insert(
            0f,
            DOTween.To(
                () => darkOverlay.alpha,
                value => darkOverlay.alpha = value,
                dimAlpha,
                dimDuration
            )
        );

        // Slide buttons in one by one.
        for (int i = 0; i < menuButtons.Length; i++)
        {
            RectTransform button = menuButtons[i];

            button.gameObject.SetActive(true);

            if (actionButtons[i] != null)
                actionButtons[i].interactable = true;

            float delay = i * staggerDelay;

            Vector2 targetPosition = openPositions[i];

            Tween slideTween = DOTween.To(
                () => button.anchoredPosition,
                value => button.anchoredPosition = value,
                targetPosition,
                slideDuration
            ).SetEase(openEase);

            currentSequence.Insert(delay, slideTween);
        }
    }

    private void CloseMenu()
    {
        // Disable menu buttons during the closing animation.
        for (int i = 0; i < actionButtons.Length; i++)
        {
            if (actionButtons[i] != null)
                actionButtons[i].interactable = false;
        }

        // Fade out the background.
        currentSequence.Insert(
            0f,
            DOTween.To(
                () => darkOverlay.alpha,
                value => darkOverlay.alpha = value,
                0f,
                dimDuration
            )
        );

        int count = menuButtons.Length;

        // Close buttons in reverse order.
        for (int i = 0; i < count; i++)
        {
            RectTransform button = menuButtons[i];

            float delay = (count - 1 - i) * staggerDelay;

            Vector2 closedPosition =
                openPositions[i] + Vector2.right * slideDistance;

            Tween slideTween = DOTween.To(
                () => button.anchoredPosition,
                value => button.anchoredPosition = value,
                closedPosition,
                slideDuration
            ).SetEase(closeEase);

            currentSequence.Insert(delay, slideTween);
        }

        // Hide buttons only after the closing animation finishes.
        currentSequence.OnComplete(() =>
        {
            for (int i = 0; i < menuButtons.Length; i++)
            {
                menuButtons[i].gameObject.SetActive(false);
            }

            // Allow interaction with gameplay again.
            darkOverlay.blocksRaycasts = false;
        });
    }

    private void OnDestroy()
    {
        currentSequence?.Kill();

        if (settingsButton != null)
            settingsButton.onClick.RemoveListener(ToggleMenu);
    }
}
