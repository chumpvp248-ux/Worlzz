using System.Collections.Generic;
using UnityEngine;
using Worlzz.Car;

namespace Worlzz.Environment
{
    /// <summary>
    /// Dải Tăng Tốc Điện Quang (Speed Boost Pad - Phong cách Zing Speed & Mario Kart):
    /// - Đặt tại các đoạn thẳng bứt tốc, lối thoát cua Hairpin và đường tắt (Shortcut).
    /// - Khi xe cán qua: Phóng vọt tốc độ tức thời (+40% Max Speed) và nạp ngay +25% Thanh Khí N2O!
    /// - Hiệu ứng mũi tên Chevron phát sáng nhấp nháy nhịp nhàng trên mặt đường.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class SpeedBoostPad : MonoBehaviour
    {
        [Header("Boost Pad Parameters")]
        [SerializeField] private float boostImpulse = 22f;
        [SerializeField] private float speedMultiplier = 1.40f;
        [SerializeField] private float boostDuration = 1.45f;
        [SerializeField] private float n2oBonus = 25f;
        [SerializeField] private float cooldownPerCar = 0.85f;

        [Header("Visual Pulse")]
        [SerializeField] private Color primaryGlowColor = new Color(0.05f, 0.95f, 1f, 0.95f);
        [SerializeField] private Color secondaryGlowColor = new Color(1f, 0.90f, 0.15f, 0.95f);

        private BoxCollider2D padCollider;
        private SpriteRenderer spriteRenderer;
        private float triggerFlashTimer;
        private readonly Dictionary<TopDownCarController, float> lastTriggeredByCar = new Dictionary<TopDownCarController, float>();
        private static Sprite cachedProceduralPadSprite;

        public float BoostImpulse => boostImpulse;
        public float SpeedMultiplier => speedMultiplier;
        public float N2OBonus => n2oBonus;

        private void Awake()
        {
            padCollider = GetComponent<BoxCollider2D>();
            if (padCollider != null)
            {
                padCollider.isTrigger = true;
            }

            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
            {
                spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
                spriteRenderer.sortingOrder = -7;
            }

            if (spriteRenderer.sprite == null)
            {
                spriteRenderer.sprite = GetOrCreateProceduralPadSprite();
            }
        }

        private void Update()
        {
            if (spriteRenderer == null) return;

            if (triggerFlashTimer > 0f)
            {
                triggerFlashTimer -= Time.deltaTime;
                spriteRenderer.color = Color.Lerp(primaryGlowColor, Color.white, triggerFlashTimer / 0.35f);
            }
            else
            {
                float t = Mathf.PingPong(Time.time * 3.2f, 1f);
                spriteRenderer.color = Color.Lerp(primaryGlowColor, secondaryGlowColor, t);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryBoostCollider(other);
        }

        public bool TryBoostCollider(Collider2D other)
        {
            if (other == null) return false;

            TopDownCarController car = other.GetComponentInParent<TopDownCarController>();
            if (car == null) return false;

            float now = Time.time;
            if (lastTriggeredByCar.TryGetValue(car, out float lastTime) && (now - lastTime) < cooldownPerCar)
            {
                return false;
            }

            lastTriggeredByCar[car] = now;
            triggerFlashTimer = 0.35f;

            car.TriggerBoostPad(boostImpulse, speedMultiplier, boostDuration, n2oBonus);
            if (car.TryGetComponent<Unity.Netcode.NetworkObject>(out var netObj) ? netObj.IsOwner : true)
            {
                Worlzz.Camera.SmoothFollowCamera2D.TriggerBoostPunch(0.9f);
            }
            return true;
        }

        public static Sprite GetOrCreateProceduralPadSprite()
        {
            if (cachedProceduralPadSprite != null) return cachedProceduralPadSprite;

            int w = 64;
            int h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color darkFrame = new Color(0.08f, 0.12f, 0.20f, 0.92f);
            Color railCol = new Color(0.20f, 0.85f, 1f, 0.95f);
            Color chevronCol = new Color(1f, 1f, 1f, 1f);
            Color chevronCore = new Color(1f, 0.95f, 0.35f, 1f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (y < 2 || y >= h - 2)
                    {
                        tex.SetPixel(x, y, railCol);
                        continue;
                    }

                    float dy = Mathf.Abs(y - (h * 0.5f - 0.5f));
                    bool isChevron = false;
                    bool isCore = false;

                    // 3 mũi tên Chevron >>> chạy dọc tấm Pad
                    for (int c = 0; c < 3; c++)
                    {
                        float peakX = 16f + c * 18f - dy * 0.75f;
                        if (x >= peakX - 5f && x <= peakX)
                        {
                            isChevron = true;
                            if (x >= peakX - 3f && x <= peakX - 1f) isCore = true;
                        }
                    }

                    if (isCore) tex.SetPixel(x, y, chevronCore);
                    else if (isChevron) tex.SetPixel(x, y, chevronCol);
                    else tex.SetPixel(x, y, darkFrame);
                }
            }

            tex.Apply();
            cachedProceduralPadSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
            return cachedProceduralPadSprite;
        }
    }
}
