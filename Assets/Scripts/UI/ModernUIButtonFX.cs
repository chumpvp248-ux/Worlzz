using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Worlzz.Audio;

namespace Worlzz.UI
{
    /// <summary>
    /// Hiệu ứng tương tác mượt mà cho nút bấm hiện đại (Hover Scale, Rim Glow & Click Feedback).
    /// Hoạt động độc lập với Time.timeScale để vẫn mượt khi đang Pause.
    /// </summary>
    [DisallowMultipleComponent]
    public class ModernUIButtonFX : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float hoverScale = 1.028f;
        [SerializeField] private float pressedScale = 0.965f;
        [SerializeField] private float transitionSpeed = 16f;
        [SerializeField] private Graphic glowTarget;
        [SerializeField] private Color normalGlowColor = new Color(1f, 1f, 1f, 0.22f);
        [SerializeField] private Color hoverGlowColor = new Color(1f, 1f, 1f, 0.85f);
        [SerializeField] private bool playSoundOnHover = false;

        private Button cachedButton;
        private Vector3 baseScale = Vector3.one;
        private bool baseScaleCaptured = false;
        private bool isHovered = false;
        private bool isPressed = false;

        public void Configure(Graphic borderOrGlow, Color accentColor, float customHoverScale = 1.028f)
        {
            glowTarget = borderOrGlow;
            hoverScale = customHoverScale;
            normalGlowColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.42f);
            hoverGlowColor = new Color(
                Mathf.Clamp01(accentColor.r + 0.18f),
                Mathf.Clamp01(accentColor.g + 0.18f),
                Mathf.Clamp01(accentColor.b + 0.18f),
                0.98f);

            if (glowTarget != null)
            {
                glowTarget.color = normalGlowColor;
            }
        }

        private void Awake()
        {
            cachedButton = GetComponent<Button>();
            if (!baseScaleCaptured)
            {
                baseScale = transform.localScale;
                baseScaleCaptured = true;
            }
        }

        private void OnEnable()
        {
            if (!baseScaleCaptured)
            {
                baseScale = transform.localScale;
                baseScaleCaptured = true;
            }
            isHovered = false;
            isPressed = false;
            transform.localScale = baseScale;
            if (glowTarget != null)
            {
                glowTarget.color = normalGlowColor;
            }
        }

        private void OnDisable()
        {
            isHovered = false;
            isPressed = false;
            if (baseScaleCaptured)
            {
                transform.localScale = baseScale;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            bool interactable = cachedButton == null || cachedButton.interactable;
            float targetMul = 1f;
            if (interactable)
            {
                if (isPressed) targetMul = pressedScale;
                else if (isHovered) targetMul = hoverScale;
            }

            Vector3 targetScale = baseScale * targetMul;
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * transitionSpeed);

            if (glowTarget != null)
            {
                Color targetGlow = (!interactable)
                    ? new Color(normalGlowColor.r, normalGlowColor.g, normalGlowColor.b, 0.14f)
                    : (isHovered || isPressed ? hoverGlowColor : normalGlowColor);
                glowTarget.color = Color.Lerp(glowTarget.color, targetGlow, Time.unscaledDeltaTime * transitionSpeed);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            if (playSoundOnHover && Application.isPlaying && (cachedButton == null || cachedButton.interactable))
            {
                AudioManager.Instance?.PlayRouletteTick();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            isPressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            isPressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            isPressed = false;
        }
    }
}
