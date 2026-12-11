using Unity.Netcode;
using UnityEngine;
using Worlzz.AI;
using Worlzz.Car;
using Worlzz.Gameplay;

namespace Worlzz.Environment
{
    /// <summary>
    /// Thùng gỗ chướng ngại vật có thể phá hủy (Dành cho Track01_CityCircuit).
    /// Khi xe tông ở tốc độ cao hoặc trúng tên lửa, thùng gỗ sẽ vỡ vụn.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(Collider2D))]
    public class DestructibleCrate : NetworkBehaviour
    {
        [Header("Break Settings")]
        [Tooltip("Vận tốc tối thiểu của xe để đâm vỡ thùng.")]
        [SerializeField] private float minBreakSpeed = 6.0f;

        [Tooltip("Lượng máu của thùng nếu bị bắn bởi tên lửa/vũ khí.")]
        [SerializeField] private int health = 30;

        [Header("VFX")]
        [SerializeField] private GameObject splinterVfxPrefab;

        private Collider2D crateCollider;
        private SpriteRenderer crateRenderer;
        private bool isBroken = false;

        private void Awake()
        {
            crateCollider = GetComponent<Collider2D>();
            crateRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || isBroken) return;

            // Kiểm tra xem đối tượng tông vào có phải là xe đang chạy nhanh không
            if (collision.gameObject.TryGetComponent<TopDownCarController>(out var car))
            {
                float impactSpeed = collision.relativeVelocity.magnitude;
                if (impactSpeed >= minBreakSpeed)
                {
                    bool byLocalPlayer = RaceStyleAndComboSystem.Instance != null
                        ? RaceStyleAndComboSystem.Instance.IsLocalPlayerCar(car)
                        : (!car.TryGetComponent<CarAIController>(out var ai) || !ai.enabled);
                    BreakCrate(byLocalPlayer);
                }
            }
        }

        public void TakeDamage(int damage, bool byLocalPlayer = false)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || isBroken) return;

            health -= damage;
            if (health <= 0)
            {
                BreakCrate(byLocalPlayer);
            }
        }

        private void BreakCrate(bool notifyLocalPlayer = false)
        {
            if (isBroken) return;
            isBroken = true;

            RaceStyleAndComboSystem.SpawnBurstCoins(transform.position, 2);
            if (notifyLocalPlayer)
            {
                RaceStyleAndComboSystem.EnsureInstance()?.NotifyCrateSmashed(transform.position, true);
            }

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                BreakClientRpc(transform.position);

                if (NetworkObject != null && NetworkObject.IsSpawned)
                {
                    NetworkObject.Despawn(true);
                }
            }
            else
            {
                if (splinterVfxPrefab != null)
                {
                    Instantiate(splinterVfxPrefab, transform.position, Quaternion.identity);
                }
                Worlzz.Audio.AudioManager.Instance?.PlayCrateBreak(transform.position);
                Destroy(gameObject);
            }
        }

        [ClientRpc]
        private void BreakClientRpc(Vector3 pos)
        {
            if (splinterVfxPrefab != null)
            {
                Instantiate(splinterVfxPrefab, pos, Quaternion.identity);
            }

            Worlzz.Audio.AudioManager.Instance?.PlayCrateBreak(pos);
        }
    }
}
