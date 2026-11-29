using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BallSort
{
    /// <summary>
    /// Converts a pointer press (mouse or primary touch, New Input System) into a tap report: the
    /// <see cref="BottleView"/> under the pointer (null for empty space) and whether a UI element is under it.
    /// Knows nothing about gameplay rules or selection state (see <see cref="TapRules"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BottleInput : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private LayerMask bottleLayers = ~0;

        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private PointerEventData pointerData;
        private EventSystem pointerDataOwner;

        /// <summary>Args: bottle under the pointer (null = empty space), pointer is over UI.</summary>
        public event Action<BottleView, bool> Tapped;

        private void Awake()
        {
            if (worldCamera == null) worldCamera = Camera.main;
        }

        private void Update()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;

            Vector2 screenPosition = pointer.position.ReadValue();
            bool overUI = IsOverUI(screenPosition);

            Vector2 worldPosition = worldCamera.ScreenToWorldPoint(screenPosition);
            Collider2D hit = Physics2D.OverlapPoint(worldPosition, bottleLayers);
            BottleView bottleView = hit != null && hit.TryGetComponent(out BottleView view) ? view : null;

            Tapped?.Invoke(bottleView, overUI);
        }

        // Raycasts the UI directly (reliable when polled from Update, unlike IsPointerOverGameObject).
        private bool IsOverUI(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            if (pointerData == null || pointerDataOwner != eventSystem)
            {
                pointerData = new PointerEventData(eventSystem);
                pointerDataOwner = eventSystem;
            }

            pointerData.position = screenPosition;
            uiHits.Clear();
            eventSystem.RaycastAll(pointerData, uiHits);
            return uiHits.Count > 0;
        }
    }
}
