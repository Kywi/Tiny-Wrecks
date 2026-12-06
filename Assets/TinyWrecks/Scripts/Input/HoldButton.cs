using System.Collections.Generic;
using TinyWrecks.Config;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TinyWrecks.Input
{
    /// <summary>
    /// Multi-touch safe UI hold button that tracks active pointer IDs so two players
    /// can press left/right controls simultaneously on the same touch screen.
    /// </summary>
    public class HoldButton : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerExitHandler,
        ICancelHandler
    {
        [SerializeField] private UnityEngine.UI.Image backgroundImage;
        [SerializeField] private Color idleColor = new Color(0.137f, 0.173f, 0.278f, 0.8f);
        [SerializeField] private Color pressedColor = new Color(0.29f, 0.36f, 0.56f, 0.92f);

        private readonly HashSet<int> _activePointers = new HashSet<int>();
        private RectTransform _rectTransform;
        private bool _lastVisualActive;

        /// <summary>
        /// True while at least one touch or pointer is holding this button down.
        /// </summary>
        public bool IsPressed => _activePointers.Count > 0;

        private void Awake()
        {
            _rectTransform = transform as RectTransform;
            if (backgroundImage == null)
            {
                backgroundImage = GetComponent<UnityEngine.UI.Image>();
            }

            if (idleColor.a <= 0f)
            {
                idleColor = Palette.UiButtonBg;
            }

            ApplyVisual(false);
        }

        private void OnDisable()
        {
            _activePointers.Clear();
            ApplyVisual(false);
        }

        public void ConfigureColors(Color idle, Color pressed)
        {
            idleColor = idle;
            pressedColor = pressed;
            ApplyVisual(_lastVisualActive);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _activePointers.Add(eventData.pointerId);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _activePointers.Remove(eventData.pointerId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _activePointers.Remove(eventData.pointerId);
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (eventData is PointerEventData pointerData)
            {
                _activePointers.Remove(pointerData.pointerId);
            }
            else
            {
                _activePointers.Clear();
            }
        }

        /// <summary>
        /// Updates the button's pressed scale and color from either touch or keyboard input.
        /// </summary>
        public void SetVisualActive(bool active)
        {
            if (active == _lastVisualActive)
            {
                return;
            }

            _lastVisualActive = active;
            ApplyVisual(active);
        }

        private void ApplyVisual(bool active)
        {
            if (backgroundImage != null)
            {
                backgroundImage.color = active ? pressedColor : idleColor;
            }

            if (_rectTransform != null)
            {
                _rectTransform.localScale = active ? new Vector3(0.93f, 0.93f, 1f) : Vector3.one;
            }
        }
    }
}
