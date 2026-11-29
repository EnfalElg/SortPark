
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class BackgroundScaler : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;

    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();

        if (targetCamera == null)
            targetCamera = Camera.main;

        FitBackground();
    }

    private void FitBackground()
    {
        if (targetCamera == null || spriteRenderer.sprite == null)
            return;

        float screenHeight =
            targetCamera.orthographicSize * 2f;

        float screenWidth =
            screenHeight * targetCamera.aspect;

        Vector2 spriteSize =
            spriteRenderer.sprite.bounds.size;

        float scaleX = screenWidth / spriteSize.x;
        float scaleY = screenHeight / spriteSize.y;

        // Cover the entire screen without distorting the sprite.
        float scale = Mathf.Max(scaleX, scaleY);

        transform.localScale =
            new Vector3(scale, scale, 1f);

        Vector3 cameraPosition = targetCamera.transform.position;

        transform.position = new Vector3(
            cameraPosition.x,
            cameraPosition.y,
            0f
        );
    }
}
