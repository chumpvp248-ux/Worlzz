using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using Worlzz.AI;
using Worlzz.Progression;
using Worlzz.Sprites;
using Worlzz.UI;

namespace Worlzz.Car
{
    /// <summary>
    /// Quản lý hình ảnh xe đua pixel art Mini Pixel Pack 2:
    /// - Hỗ trợ 9 mẫu xe đặc sắc (Red Turbo, Blue Streak, Green Viper, Yellow Hornet, Police, NPC Cars)
    /// - Hỗ trợ hệ thống Sprite đa hướng (8 hướng cho Player/Police, 4 hướng cho NPC)
    /// - Tự động đồng bộ biến thể xe qua mạng bằng NetworkVariable
    /// - Tự động co giãn BoxCollider2D vừa khít theo từng thân xe
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class CarVisuals : NetworkBehaviour
    {
        [Header("Components")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private BoxCollider2D boxCollider;

        [Header("Car Dimensions & Scaling")]
        [Tooltip("Tỷ lệ phóng to xe pixel art (2.4x phù hợp hoàn hảo với đường đua rộng 14m và vạch xuất phát).")]
        [SerializeField] private float carScale = 2.4f;

        [Header("Sprite Variants")]
        [Tooltip("Danh sách các Sprite xe có thể chọn (tự động nạp từ SpriteDatabase nếu để trống).")]
        [SerializeField] private Sprite[] carVariants;

        [Header("Retro 8-Directional Sprite Rendering")]
        [Tooltip("Bật chế độ đổi Sprite theo 8 góc xoay cổ điển (retro pixel art) thay vì xoay mượt.")]
        [SerializeField] private bool useDirectionalSprites = false;

        [Header("Network State")]
        public NetworkVariable<int> currentVariantIndex = new NetworkVariable<int>(
            -1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private int offlineVariantIndex = 0;
        private Sprite[] currentDirectionalSprites;
        private SpriteRenderer underglowRenderer;
        private Transform underglowTransform;
        private Worlzz.Network.CarHealthAndCombat cachedHealth;
        private int cachedUnderglowId = 1;
        private bool isHumanPlayerCar = false;

        public float CarScale => carScale;

        public int CurrentVariantIndex => (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            ? currentVariantIndex.Value
            : offlineVariantIndex;

        public Sprite CurrentSprite => (spriteRenderer != null) ? spriteRenderer.sprite : null;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (boxCollider == null) boxCollider = GetComponent<BoxCollider2D>();
            cachedHealth = GetComponent<Worlzz.Network.CarHealthAndCombat>();

            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
            }

            EnsureSpritesLoaded();

            // Nếu Sprite hiện tại trên SpriteRenderer bị ngược (hướng _Down), sửa ngay sang hướng _Up
            if (spriteRenderer != null && spriteRenderer.sprite != null && spriteRenderer.sprite.name.EndsWith("_Down"))
            {
                if (carVariants != null && carVariants.Length > 0 && carVariants[0] != null)
                {
                    spriteRenderer.sprite = carVariants[0];
                }
            }

            // Áp dụng ngay tỷ lệ kích thước thế giới chuẩn hóa cho xe
            NormalizeCarScale(spriteRenderer != null ? spriteRenderer.sprite : null);
            AlignVfxPositions();
        }

        private void EnsureSpritesLoaded()
        {
            SpriteDatabase.EnsureLoaded();

            if (carVariants == null || carVariants.Length == 0)
            {
                List<Sprite> list = new List<Sprite>();
                for (int i = 0; i < SpriteDatabase.CarCount; i++)
                {
                    Sprite s = SpriteDatabase.GetCarSprite(i);
                    if (s != null) list.Add(s);
                }

                // Nếu không có trong SpriteDatabase, fallback thử Resources
                if (list.Count == 0)
                {
                    Sprite[] loaded = Resources.LoadAll<Sprite>("Cars_SpriteSheet");
                    if (loaded != null && loaded.Length > 0)
                    {
                        foreach (var s in loaded) if (s.name != "Car_Trailer") list.Add(s);
                    }
                }

                carVariants = list.ToArray();
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            currentVariantIndex.OnValueChanged += OnVariantChanged;
            ProgressionManager.OnUnderglowChanged -= HandleUnderglowChanged;
            ProgressionManager.OnUnderglowChanged += HandleUnderglowChanged;
            cachedUnderglowId = ProgressionManager.Instance != null ? ProgressionManager.Instance.SelectedUnderglowId : PlayerPrefs.GetInt("SelectedUnderglowId", 1);

            if (IsServer)
            {
                DetermineInitialVariant();
            }
            else
            {
                isHumanPlayerCar = !gameObject.name.Contains("Bot") && IsOwner;
                if (currentVariantIndex.Value >= 0)
                {
                    ApplyVariant(currentVariantIndex.Value);
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            currentVariantIndex.OnValueChanged -= OnVariantChanged;
            ProgressionManager.OnUnderglowChanged -= HandleUnderglowChanged;
        }

        public override void OnDestroy()
        {
            ProgressionManager.OnUnderglowChanged -= HandleUnderglowChanged;
            base.OnDestroy();
        }

        private void Start()
        {
            ProgressionManager.OnUnderglowChanged -= HandleUnderglowChanged;
            ProgressionManager.OnUnderglowChanged += HandleUnderglowChanged;
            cachedUnderglowId = ProgressionManager.Instance != null ? ProgressionManager.Instance.SelectedUnderglowId : PlayerPrefs.GetInt("SelectedUnderglowId", 1);

            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                DetermineInitialVariant();
            }
        }

        private void LateUpdate()
        {
            // Nếu bật chế độ Sprite đa hướng, cập nhật Sprite theo góc quay Z của xe
            if (useDirectionalSprites && currentDirectionalSprites != null && currentDirectionalSprites.Length > 0)
            {
                UpdateDirectionalSprite();
            }

            UpdateUnderglowAnimation();
        }

        private void UpdateDirectionalSprite()
        {
            if (spriteRenderer == null || currentDirectionalSprites == null || currentDirectionalSprites.Length == 0) return;

            float currentAngle = (transform.eulerAngles.z % 360f + 360f) % 360f;

            if (currentDirectionalSprites.Length >= 8)
            {
                // 8 hướng: 0=Up, 1=UpRight, 2=Right, 3=DownRight, 4=Down, 5=DownLeft, 6=Left, 7=UpLeft
                int dirIndex = Mathf.RoundToInt(((360f - currentAngle) % 360f) / 45f) % 8;
                spriteRenderer.sprite = currentDirectionalSprites[dirIndex];
            }
            else if (currentDirectionalSprites.Length >= 4)
            {
                // 4 hướng: 0=Up, 1=Right, 2=Down, 3=Left
                int dirIndex = Mathf.RoundToInt(((360f - currentAngle) % 360f) / 90f) % 4;
                spriteRenderer.sprite = currentDirectionalSprites[dirIndex];
            }
        }

        private void OnVariantChanged(int oldVal, int newVal)
        {
            ApplyVariant(newVal);
        }

        /// <summary>
        /// Xác định biến thể ban đầu cho xe (Player vs Bot 1..7).
        /// </summary>
        private void DetermineInitialVariant()
        {
            int chosenIndex = 0;
            string objName = gameObject.name;

            EnsureSpritesLoaded();
            int total = (carVariants != null && carVariants.Length > 0) ? carVariants.Length : 9;

            bool looksLikeBot = objName.Contains("Bot") || (TryGetComponent<CarAIController>(out var ai) && ai.enabled);
            if (looksLikeBot)
            {
                isHumanPlayerCar = false;
                int botNum = 1;
                string[] parts = objName.Split('_');
                if (parts.Length > 0 && int.TryParse(parts[parts.Length - 1], out int parsedNum))
                {
                    botNum = parsedNum;
                }
                chosenIndex = botNum % total;
            }
            else
            {
                if (Worlzz.Network.LobbyManager.Instance != null && NetworkManager != null && NetworkManager.IsListening)
                {
                    isHumanPlayerCar = !IsSpawned || IsOwner;
                    chosenIndex = Worlzz.Network.LobbyManager.Instance.GetPlayerCarVariant(OwnerClientId) % total;
                }
                else
                {
                    isHumanPlayerCar = true;
                    chosenIndex = PlayerPrefs.GetInt("SelectedCarVariant", 0) % total;
                }
            }

            SetVariant(chosenIndex);
        }

        /// <summary>
        /// Yêu cầu đổi kiểu xe (Chỉ Server hoặc Offline được ghi).
        /// </summary>
        public void SetVariant(int index)
        {
            EnsureSpritesLoaded();
            if (carVariants == null || carVariants.Length == 0) return;

            int clamped = Mathf.Clamp(index, 0, carVariants.Length - 1);
            offlineVariantIndex = clamped;

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                if (IsServer)
                {
                    currentVariantIndex.Value = clamped;
                }
            }

            // Luôn áp dụng cập nhật hình ảnh trực tiếp ngay lập tức
            ApplyVariant(clamped);
        }

        /// <summary>
        /// Chuẩn hóa tỷ lệ transform.localScale để mọi mẫu xe (dù từ bất kỳ sprite pack nào)
        /// đều có đúng chiều dài thế giới mong muốn (carScale = 2.4 đơn vị).
        /// </summary>
        public void NormalizeCarScale(Sprite sprite)
        {
            if (sprite != null && sprite.pixelsPerUnit > 0f)
            {
                float spriteUnitLength = sprite.rect.height / sprite.pixelsPerUnit;
                float uniformScale = carScale / Mathf.Max(0.2f, spriteUnitLength);
                transform.localScale = new Vector3(uniformScale, uniformScale, 1f);

                if (boxCollider == null) boxCollider = GetComponent<BoxCollider2D>();
                if (boxCollider != null)
                {
                    Vector2 spriteUnits = sprite.rect.size / sprite.pixelsPerUnit;
                    // Co giãn collider 0.72x bề ngang và 0.82x chiều dài ôm khít thân xe
                    boxCollider.size = new Vector2(spriteUnits.x * 0.72f, spriteUnits.y * 0.82f);
                }
            }
            else
            {
                transform.localScale = new Vector3(carScale, carScale, 1f);
            }
        }

        /// <summary>
        /// Áp dụng trực tiếp Sprite và co giãn Collider vừa khít theo kích thước pixel của xe.
        /// </summary>
        public void ApplyVariant(int index)
        {
            EnsureSpritesLoaded();
            if (carVariants == null || carVariants.Length == 0) return;

            int clamped = Mathf.Clamp(index, 0, carVariants.Length - 1);
            Sprite selectedSprite = carVariants[clamped];

            currentDirectionalSprites = SpriteDatabase.GetCarDirectionalSprites(clamped);

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && selectedSprite != null)
            {
                spriteRenderer.sprite = selectedSprite;
                spriteRenderer.color = Color.white; // Luôn giữ nguyên màu sắc nguyên bản của Sprite
            }

            // Áp dụng đặc tính vật lý cân bằng cho dòng xe này (Car Archetype)
            if (TryGetComponent<TopDownCarController>(out var carController))
            {
                carController.ApplyCarArchetype(clamped);
            }

            // Chuẩn hóa kích thước xe thế giới đồng đều 100%
            NormalizeCarScale(selectedSprite);

            AlignVfxPositions();
            RefreshUnderglowVisual();
        }

        private void HandleUnderglowChanged(int underglowId)
        {
            cachedUnderglowId = underglowId;
            RefreshUnderglowVisual();
        }

        private void RefreshUnderglowVisual()
        {
            if (underglowTransform == null)
            {
                Transform existing = transform.Find("Underglow_Aura");
                if (existing != null)
                {
                    underglowTransform = existing;
                    underglowRenderer = existing.GetComponent<SpriteRenderer>();
                }
                else
                {
                    GameObject glowObj = new GameObject("Underglow_Aura");
                    glowObj.transform.SetParent(transform, false);
                    glowObj.transform.localPosition = Vector3.zero;
                    underglowTransform = glowObj.transform;
                    underglowRenderer = glowObj.AddComponent<SpriteRenderer>();
                    underglowRenderer.sprite = ModernUITheme.SoftGlowSprite;
                    underglowRenderer.sortingOrder = 2;
                }
            }

            if (underglowRenderer == null) return;

            if (!isHumanPlayerCar)
            {
                underglowRenderer.enabled = false;
                return;
            }

            int id = ProgressionManager.Instance != null ? ProgressionManager.Instance.SelectedUnderglowId : cachedUnderglowId;
            cachedUnderglowId = id;

            if (id <= 0 || id >= ProgressionManager.UnderglowColors.Length)
            {
                underglowRenderer.enabled = false;
                return;
            }

            underglowRenderer.enabled = true;
            float localW = (spriteRenderer != null && spriteRenderer.sprite != null && spriteRenderer.sprite.pixelsPerUnit > 0f)
                ? (spriteRenderer.sprite.rect.width / spriteRenderer.sprite.pixelsPerUnit) : 0.35f;
            float localH = (spriteRenderer != null && spriteRenderer.sprite != null && spriteRenderer.sprite.pixelsPerUnit > 0f)
                ? (spriteRenderer.sprite.rect.height / spriteRenderer.sprite.pixelsPerUnit) : 0.55f;

            Sprite glowSp = ModernUITheme.SoftGlowSprite;
            float glowBaseW = (glowSp != null && glowSp.pixelsPerUnit > 0f) ? (glowSp.rect.width / glowSp.pixelsPerUnit) : 1.28f;
            underglowTransform.localScale = new Vector3(
                (localW * 2.0f) / Mathf.Max(0.1f, glowBaseW),
                (localH * 1.75f) / Mathf.Max(0.1f, glowBaseW),
                1f);

            UpdateUnderglowAnimation();
        }

        private void UpdateUnderglowAnimation()
        {
            if (underglowRenderer == null) return;
            if (cachedHealth == null) cachedHealth = GetComponent<Worlzz.Network.CarHealthAndCombat>();

            bool shouldShow = isHumanPlayerCar && cachedUnderglowId > 0 && cachedUnderglowId < ProgressionManager.UnderglowColors.Length
                              && (cachedHealth == null || !cachedHealth.IsDead);
            if (!shouldShow)
            {
                if (underglowRenderer.enabled) underglowRenderer.enabled = false;
                return;
            }
            if (!underglowRenderer.enabled) underglowRenderer.enabled = true;

            Color c;
            if (cachedUnderglowId == 6) // Rainbow Prism
            {
                c = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.45f, 1f), 0.9f, 1f);
            }
            else
            {
                c = ProgressionManager.UnderglowColors[cachedUnderglowId];
            }

            c.a = 0.68f + 0.14f * Mathf.Sin(Time.time * 4.5f);
            underglowRenderer.color = c;
        }

        /// <summary>
        /// Đồng bộ vị trí vệt lốp và ống xả khói theo kích thước pixel của xe.
        /// </summary>
        private void AlignVfxPositions()
        {
            var skidmarks = GetComponent<Worlzz.VFX.WheelSkidmarks>();
            if (skidmarks != null)
            {
                skidmarks.AlignWheelPositions(0.31f, 0.22f, -0.25f);
            }

            var exhaust = GetComponent<Worlzz.VFX.CarExhaustVFX>();
            if (exhaust != null)
            {
                exhaust.SetExhaustOffset(new Vector3(0f, -0.38f, 0f));
            }
        }

        /// <summary>
        /// Lọc lấy SpriteRenderer thân/bánh xe, loại bỏ các lớp hào quang hiệu ứng (Underglow_Aura, Shield_Halo)
        /// để tránh bị nhấp nháy hồi sinh hay hiệu ứng Starman ghi đè màu/alpha.
        /// </summary>
        public static SpriteRenderer[] GetCarBodyRenderers(GameObject root)
        {
            if (root == null) return Array.Empty<SpriteRenderer>();
            var all = root.GetComponentsInChildren<SpriteRenderer>(true);
            var filtered = new List<SpriteRenderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                if (r == null) continue;
                string n = r.gameObject.name;
                if (n == "Underglow_Aura" || n == "Shield_Halo") continue;
                filtered.Add(r);
            }
            return filtered.ToArray();
        }

        /// <summary>
        /// Danh sách tên các mẫu xe có sẵn để hiển thị Menu chọn xe.
        /// </summary>
        public static string[] GetVariantNames()
        {
            SpriteDatabase.EnsureLoaded();
            if (SpriteDatabase.CarNames != null && SpriteDatabase.CarNames.Length > 0)
            {
                return SpriteDatabase.CarNames;
            }
            return new string[] { "Red Turbo", "Blue Streak", "Green Viper", "Yellow Hornet", "Police Cruiser" };
        }
    }
}
