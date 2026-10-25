using Unity.Netcode;
using UnityEngine;
using Worlzz.Network;

namespace Worlzz.Minimap
{
    /// <summary>
    /// Marker đánh dấu vị trí xe trên bản đồ thu nhỏ (Minimap):
    /// - Xe của mình (IsOwner == true): Hiển thị màu Xanh Lá (Green) kèm mũi tên chỉ hướng.
    /// - 7 Xe đối thủ còn lại: Hiển thị chấm màu Đỏ (Red).
    /// - Tự động ẩn khi xe bị nổ và hiện lại khi hồi sinh.
    /// </summary>
    public class MinimapMarker : NetworkBehaviour
    {
        [Header("Marker Visuals")]
        [SerializeField] private SpriteRenderer markerRenderer;
        [SerializeField] private Color localPlayerColor = new Color(0.1f, 1f, 0.2f, 1f); // Xanh lá
        [SerializeField] private Color opponentColor = new Color(1f, 0.2f, 0.2f, 1f);    // Đỏ

        [Tooltip("Phóng to kích thước marker của xe mình để dễ nhận diện.")]
        [SerializeField] private float localPlayerScaleMultiplier = 1.35f;

        private CarHealthAndCombat carHealth;

        private void Awake()
        {
            carHealth = GetComponent<CarHealthAndCombat>();
            if (markerRenderer == null)
            {
                markerRenderer = GetComponentInChildren<SpriteRenderer>();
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
        /// Phân loại màu sắc Marker dựa trên quyền sở hữu IsOwner.
        /// </summary>
        private void SetupMarkerAppearance()
        {
            if (markerRenderer == null)
            {
                // Tự động tạo một Sprite marker tròn nếu chưa gán trong Inspector
                CreateDefaultMarker();
            }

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
                markerRenderer.transform.localScale *= localPlayerScaleMultiplier;
                markerRenderer.sortingOrder = 50; // Xe mình luôn hiển thị đè lên trên xe khác
            }
            else
            {
                markerRenderer.color = opponentColor;
                markerRenderer.sortingOrder = 40;
            }
        }

        private void CreateDefaultMarker()
        {
            GameObject markerObj = new GameObject("Minimap_Icon");
            markerObj.transform.SetParent(transform, false);
            markerObj.transform.localPosition = new Vector3(0f, 0f, -0.5f);

            markerRenderer = markerObj.AddComponent<SpriteRenderer>();

            // Tạo texture hình tròn chấm nhỏ làm icon
            Texture2D circleTex = Texture2D.whiteTexture;
            markerRenderer.sprite = Sprite.Create(circleTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            markerRenderer.transform.localScale = new Vector3(1.6f, 2.2f, 1f); // Hình thoi/tam giác hướng lên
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
