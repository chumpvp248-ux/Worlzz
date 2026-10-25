using Unity.Netcode;
using UnityEngine;
using Worlzz.Car;

namespace Worlzz.Environment
{
    /// <summary>
    /// Vật thể có thể phá hủy (Thùng gỗ, rào chắn tạm thời, cọc tiêu):
    /// - Khi xe tông với tốc độ cao: Thùng vỡ vụn, xe chỉ bị giảm nhẹ tốc độ (xuyên qua chướng ngại vật).
    /// - Đồng bộ trạng thái vỡ vụn qua mạng cho toàn bộ người chơi.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(Collider2D))]
    public class DestructibleProp : NetworkBehaviour
    {
        [Header("Break Thresholds")]
        [Tooltip("Vận tốc tối thiểu của xe để đâm vỡ vật thể (m/s).")]
        [SerializeField] private float minBreakSpeed = 5.5f;

        [Tooltip("Hệ số giữ lại tốc độ của xe sau cú đâm (0.85 = xe chỉ mất 15% tốc độ, đâm xuyên qua).")]
        [SerializeField] private float carSpeedRetentionRatio = 0.85f;

        [Tooltip("Độ bền của vật thể nếu bị bắn bởi tên lửa/vũ khí.")]
        [SerializeField] private int propHealth = 25;

        [Header("VFX & Audio")]
        [SerializeField] private GameObject shatterVfxPrefab;

        private Collider2D propCollider;
        private SpriteRenderer propRenderer;
        private bool isDestroyed = false;

        private void Awake()
        {
            propCollider = GetComponent<Collider2D>();
            propRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!IsServer || isDestroyed) return;

            TopDownCarController car = collision.gameObject.GetComponentInParent<TopDownCarController>();
            if (car != null)
            {
                float impactSpeed = collision.relativeVelocity.magnitude;

                // Nếu xe chạy đủ nhanh -> Đâm vỡ tung chướng ngại vật và phóng xuyên qua
                if (impactSpeed >= minBreakSpeed)
                {
                    // Xe chỉ bị giảm nhẹ một chút tốc độ chứ không bị dừng khựng lại
                    car.Velocity *= carSpeedRetentionRatio;

                    Shatter();
                }
            }
        }

        public void TakeDamage(int damage)
        {
            if (!IsServer || isDestroyed) return;

            propHealth -= damage;
            if (propHealth <= 0)
            {
                Shatter();
            }
        }

        private void Shatter()
        {
            if (isDestroyed) return;
            isDestroyed = true;

            // Phát hiệu ứng vỡ vụn trên toàn bộ Client
            ShatterClientRpc(transform.position);

            // Thu hồi đối tượng trên mạng
            if (NetworkObject != null && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        [ClientRpc]
        private void ShatterClientRpc(Vector3 pos)
        {
            if (shatterVfxPrefab != null)
            {
                Instantiate(shatterVfxPrefab, pos, Quaternion.identity);
            }
        }
    }
}
