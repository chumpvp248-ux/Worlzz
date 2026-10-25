using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Worlzz.Combat
{
    /// <summary>
    /// Hộp vật phẩm (Item Box) đặt dọc đường đua.
    /// - Chỉ Server phát hiện va chạm qua OnTriggerEnter2D.
    /// - Random ra Item (Rocket, OilSlick, Nitro) và cấp cho xe nhặt được.
    /// - Tự động ẩn đi và hồi sinh lại sau 5 giây.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(Collider2D))]
    public class ItemBoxSpawner : NetworkBehaviour
    {
        [Header("Respawn Settings")]
        [Tooltip("Thời gian chờ hộp quà xuất hiện lại (giây).")]
        [SerializeField] private float respawnDuration = 5.0f;

        [Header("Animation Settings")]
        [Tooltip("Tốc độ tự xoay góc hộp quà tạo hiệu ứng sinh động.")]
        [SerializeField] private float rotationSpeed = 90f;

        [Header("VFX (Optional)")]
        [SerializeField] private GameObject pickupVfxPrefab;

        private Collider2D boxCollider;
        private SpriteRenderer[] boxRenderers;
        private bool isAvailable = true;

        private void Awake()
        {
            boxCollider = GetComponent<Collider2D>();
            boxRenderers = GetComponentsInChildren<SpriteRenderer>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            isAvailable = true;
            SetVisualAndCollider(true);
        }

        private void Update()
        {
            // Hiệu ứng xoay tròn nhẹ hộp quà ở phía Client/Host
            if (isAvailable)
            {
                transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            // Kiểm tra quyền Server (hoặc local khi chơi offline)
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || !isAvailable) return;

            CarWeaponController weapon = other.GetComponentInParent<CarWeaponController>();
            if (weapon != null)
            {
                // Nếu xe chưa có item thì random cấp item mới
                if (weapon.CurrentItem == ItemType.None)
                {
                    ItemType randomItem = GetRandomItem();
                    weapon.GiveItem(randomItem);

                    // Tạm ẩn hộp quà và đếm ngược hồi sinh
                    isAvailable = false;
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                    {
                        SetBoxActiveClientRpc(false, transform.position);
                    }
                    else
                    {
                        SetVisualAndCollider(false);
                        Worlzz.Audio.AudioManager.Instance?.PlayPickup(transform.position);
                    }

                    StartCoroutine(RespawnRoutine());
                }
            }
        }

        private ItemType GetRandomItem()
        {
            // Tỉ lệ: Rocket 35%, OilSlick 35%, Nitro 30%
            float roll = Random.value;
            if (roll < 0.35f) return ItemType.Rocket;
            if (roll < 0.70f) return ItemType.OilSlick;
            return ItemType.Nitro;
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnDuration);

            isAvailable = true;
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                SetBoxActiveClientRpc(true, transform.position);
            }
            else
            {
                SetVisualAndCollider(true);
            }
        }

        [ClientRpc]
        private void SetBoxActiveClientRpc(bool active, Vector3 pos)
        {
            isAvailable = active;
            SetVisualAndCollider(active);

            if (!active)
            {
                if (pickupVfxPrefab != null)
                {
                    Instantiate(pickupVfxPrefab, pos, Quaternion.identity);
                }

                Worlzz.Audio.AudioManager.Instance?.PlayPickup(pos);
            }
        }

        private void SetVisualAndCollider(bool active)
        {
            if (boxCollider != null) boxCollider.enabled = active;

            if (boxRenderers != null)
            {
                for (int i = 0; i < boxRenderers.Length; i++)
                {
                    if (boxRenderers[i] != null) boxRenderers[i].enabled = active;
                }
            }
        }
    }
}
