using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class ResponsivePlayButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform bottomNavigator;

    [Header("Settings")]
    [SerializeField] private float referenceAspectRatio = 9f / 16f;

    private RectTransform playButton;
    private Vector2 originalPosition;

    private readonly Vector3[] playCorners = new Vector3[4];
    private readonly Vector3[] navigatorCorners = new Vector3[4];

    private void Awake()
    {
        playButton = GetComponent<RectTransform>();
        originalPosition = playButton.anchoredPosition;
    }

    private void LateUpdate()
    {
        UpdatePosition();
    }

    private void UpdatePosition()
    {
        if (bottomNavigator == null)
            return;

        // Always start from the original design position.
        playButton.anchoredPosition = originalPosition;

        float aspectRatio = (float)Screen.width / Screen.height;


        playButton.GetWorldCorners(playCorners);
        bottomNavigator.GetWorldCorners(navigatorCorners);

        Transform parent = playButton.parent;

        // Convert both rectangles to the PlayButton parent's coordinates.
        Vector3 playBottomLeft =
            parent.InverseTransformPoint(playCorners[0]);

        Vector3 playTopRight =
            parent.InverseTransformPoint(playCorners[2]);

        Vector3 navBottomLeft =
            parent.InverseTransformPoint(navigatorCorners[0]);

        Vector3 navTopRight =
            parent.InverseTransformPoint(navigatorCorners[2]);

        bool horizontalOverlap =
            playBottomLeft.x < navTopRight.x &&
            playTopRight.x > navBottomLeft.x;

        bool verticalOverlap =
            playBottomLeft.y < navTopRight.y &&
            playTopRight.y > navBottomLeft.y;

        if (!horizontalOverlap || !verticalOverlap)
            return;

        // Move the Play button up by exactly the overlapping amount.
        float overlap = navTopRight.y - playBottomLeft.y;

        playButton.anchoredPosition =
            originalPosition + new Vector2(0f, overlap);
    }
}