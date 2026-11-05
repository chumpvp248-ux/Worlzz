using Unity.Netcode;
using UnityEngine;
using Worlzz.Network;

namespace Worlzz.Minimap
{
    /// <summary>
    /// Marker đánh dấu vị trí xe trên bản đồ thu nhỏ (Minimap):
    /// - Xe của mình (IsOwner == true / Local Human): Hiển thị chấm màu Xanh Lá Neon (Green) to hơn.
    /// - Xe đối thủ (AI Bots / Other Players): Hiển thị chấm màu Đỏ Neon (Red).
    /// - Tạo GameObject con 'Minimap_Icon' riêng biệt trên layer 'Minimap' để không ảnh hưởng
    ///   đến màu sắc và tỷ lệ kích thước thân xe thật của người chơi trên đường đua!
    /// - Tự động ẩn khi xe bị nổ và hiện lại khi hồi sinh.
    /// </summary>
    public class MinimapMarker : NetworkBehaviour
    {
        [Header("Marker Visuals")]
        [SerializeField] private SpriteRenderer markerRenderer;
        [SerializeField] private Color localPlayerColor = new Color(0.1f, 1f, 0.25f, 1f); // Xanh lá Neon
        [SerializeField] private Color opponentColor = new Color(1f, 0.22f, 0.22f, 1f);   // Đỏ Neon

        [Tooltip("Kích thước marker cho xe mình trên minimap.")]
        [SerializeField] private float localPlayerMarkerScale = 2.4f;

        [Tooltip("Kích thước marker cho đối thủ trên minimap.")]
        [SerializeField] private float opponentMarkerScale = 1.6f;

        private CarHealthAndCombat carHealth;
        private static Sprite cachedCircleSprite;

        private void Awake()
        {
            carHealth = GetComponent<CarHealthAndCombat>();
            EnsureMarkerObject();
        }

        private void Start()
        {
            // Fallback thiết lập khi test Solo / Offline (khi OnNetworkSpawn không kích hoạt)
            if (NetworkManager == null || !NetworkManager.IsListening)
            {
                SetupMarkerAppearance();
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            SetupMarkerAppearance();

            if (carHealth != null)
            {
                carHealth.OnDied += HandleCarDied;
                carHealth.OnRespawned += HandleCarRespawned;
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();

            if (carHealth != null)
            {
                carHealth.OnDied -= HandleCarDied;
                carHealth.OnRespawned -= HandleCarRespawned;
            }
        }

        /// <summary>
        /// Đảm bảo luôn có một GameObject con riêng biệt 'Minimap_Icon' và không bao giờ
        /// dùng nhầm SpriteRenderer thân xe thật!
        /// </summary>
        private void EnsureMarkerObject()
        {
            if (markerRenderer != null && markerRenderer.gameObject != gameObject)
            {
                return;
            }

            Transform child = transform.Find("Minimap_Icon");
            if (child != null)
            {
                markerRenderer = child.GetComponent<SpriteRenderer>();
            }

            if (markerRenderer == null)
            {
                CreateDefaultMarker();
            }
        }

        private void CreateDefaultMarker()
        {
            GameObject markerObj = new GameObject("Minimap_Icon");
            markerObj.transform.SetParent(transform, false);
            markerObj.transform.localPosition = new Vector3(0f, 0f, -0.5f);

            int minimapLayer = LayerMask.NameToLayer("Minimap");
            if (minimapLayer != -1)
            {
                markerObj.layer = minimapLayer;
            }

            markerRenderer = markerObj.AddComponent<SpriteRenderer>();
            markerRenderer.sprite = GetOrCreateCircleSprite();
            markerRenderer.sortingOrder = 50;
        }

        private static Sprite GetOrCreateCircleSprite()
        {
            if (cachedCircleSprite != null) return cachedCircleSprite;

            int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Vector2 center = new Vector2(size / 2f, size / 2f);
            float radius = size / 2f - 1f;
            Color[] colors = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                    if (dist <= radius - 1f)
                    {
                        colors[y * size + x] = Color.white;
                    }
                    else if (dist <= radius)
                    {
                        float alpha = 1f - (dist - (radius - 1f));
                        colors[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
                    }
                    else
                    {
                        colors[y * size + x] = Color.clear;
                    }
                }
            }

            tex.SetPixels(colors);
            tex.Apply();

            cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return cachedCircleSprite;
        }

        /// <summary>
        /// Phân loại màu sắc Marker dựa trên người chơi cục bộ vs đối thủ/AI Bot.
        /// Tuyệt đối KHÔNG can thiệp vào thân xe thật hay scale của CarPrefab!
        /// </summary>
        public void SetupMarkerAppearance()
        {
            EnsureMarkerObject();
            if (markerRenderer == null) return;

            bool isBot = (TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) ||
                         (TryGetComponent<Worlzz.Car.CarInputHandler>(out var input) && !input.enabled);

            bool isLocalHuman = false;
            if (NetworkManager != null && NetworkManager.IsListening)
            {
                isLocalHuman = IsOwner && !isBot;
            }
            else
            {
                isLocalHuman = !isBot;
            }

            if (isLocalHuman)
            {
                markerRenderer.color = localPlayerColor;
                markerRenderer.transform.localScale = Vector3.one * localPlayerMarkerScale;
                markerRenderer.sortingOrder = 55; // Xe mình nổi bật trên minimap
            }
            else
            {
                markerRenderer.color = opponentColor;
                markerRenderer.transform.localScale = Vector3.one * opponentMarkerScale;
                markerRenderer.sortingOrder = 50;
            }
        }

        private void HandleCarDied(ulong killerId)
        {
            if (markerRenderer != null)
            {
                markerRenderer.enabled = false;
            }
        }

        private void HandleCarRespawned()
        {
            if (markerRenderer != null)
            {
                markerRenderer.enabled = true;
            }
        }
    }
}
