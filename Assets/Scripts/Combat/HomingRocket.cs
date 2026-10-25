using Unity.Netcode;
using UnityEngine;
using Worlzz.Network;

namespace Worlzz.Combat
{
    /// <summary>
    /// Tên lửa tầm nhiệt đơn giản (Homing Rocket).
    /// - Tìm xe đối thủ gần nhất phía trước trong góc quét nón.
    /// - Đuổi theo mục tiêu và phát nổ khi va chạm hoặc hết thời gian sống.
    /// - Gây sát thương nổ (Damage) lên CarHealthAndCombat trên Server.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class HomingRocket : NetworkBehaviour
    {
        [Header("Flight Settings")]
        [SerializeField] private float speed = 26f;
        [Tooltip("Tốc độ bẻ lái đuổi theo mục tiêu (độ/giây).")]
        [SerializeField] private float turnRate = 140f;
        [Tooltip("Thời gian sống tối đa trước khi tự nổ (giây).")]
        [SerializeField] private float lifeTime = 5.0f;

        [Header("Targeting")]
        [Tooltip("Khoảng cách tối đa để radar tìm thấy xe đối thủ.")]
        [SerializeField] private float detectionRange = 25f;
        [Tooltip("Góc quét hình nón phía trước mũi tên lửa (độ).")]
        [SerializeField] private float maxTargetAngle = 60f;

        [Header("Combat & Damage")]
        [SerializeField] private int directDamage = 45;
        [SerializeField] private float explosionRadius = 2.5f;
        [SerializeField] private int splashDamage = 20;

        [Header("VFX")]
        [SerializeField] private GameObject explosionVfxPrefab;

        private ulong launcherClientId = ulong.MaxValue;
        private Transform currentTarget;
        private float aliveTimer;
        private bool hasExploded;

        public void Initialize(ulong launcherId)
        {
            launcherClientId = launcherId;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            aliveTimer = 0f;
            hasExploded = false;
        }

        private void Update()
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || hasExploded) return;

            aliveTimer += Time.deltaTime;
            if (aliveTimer >= lifeTime)
            {
                Explode();
                return;
            }

            // Tìm mục tiêu nếu chưa có hoặc mục tiêu đã bị tiêu diệt
            if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
            {
                currentTarget = FindBestTarget();
            }

            // Điều hướng tên lửa
            SteerTowardsTarget();

            // Tiến thẳng về phía trước theo trục transform.up
            transform.position += transform.up * (speed * Time.deltaTime);
        }

        private Transform FindBestTarget()
        {
            CarHealthAndCombat[] allCars = FindObjectsByType<CarHealthAndCombat>();
            Transform best = null;
            float closestDist = float.MaxValue;

            for (int i = 0; i < allCars.Length; i++)
            {
                CarHealthAndCombat car = allCars[i];
                if (car == null || car.IsDead) continue;

                // Bỏ qua người bắn
                if (car.OwnerClientId == launcherClientId) continue;

                Vector2 toCar = (Vector2)car.transform.position - (Vector2)transform.position;
                float dist = toCar.magnitude;

                if (dist <= detectionRange && dist < closestDist)
                {
                    // Kiểm tra xem mục tiêu có nằm trong góc quét phía trước không
                    float angle = Vector2.Angle(transform.up, toCar.normalized);
                    if (angle <= maxTargetAngle)
                    {
                        closestDist = dist;
                        best = car.transform;
                    }
                }
            }

            return best;
        }

        private void SteerTowardsTarget()
        {
            if (currentTarget == null) return;

            Vector2 direction = ((Vector2)currentTarget.position - (Vector2)transform.position).normalized;
            float targetAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f; // Đầu xe/tên lửa hướng +Y

            Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetAngle);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnRate * Time.deltaTime);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || hasExploded) return;

            // Bỏ qua người bắn trong 0.4s đầu để đạn bay ra khỏi mũi xe an toàn
            if (aliveTimer < 0.4f && other.TryGetComponent<NetworkObject>(out var netObj) && netObj.OwnerClientId == launcherClientId)
            {
                return;
            }

            Explode(other);
        }

        private void Explode(Collider2D directHitCollider = null)
        {
            if (hasExploded) return;
            hasExploded = true;

            // Gây sát thương trực tiếp lên mục tiêu bị trúng
            if (directHitCollider != null && directHitCollider.TryGetComponent<CarHealthAndCombat>(out var directHitCar))
            {
                directHitCar.TakeDamage(directDamage, launcherClientId);
            }

            // Gây sát thương nổ lan (Splash Damage)
            Collider2D[] splashHits = Physics2D.OverlapCircleAll(transform.position, explosionRadius);
            for (int i = 0; i < splashHits.Length; i++)
            {
                Collider2D hit = splashHits[i];
                if (hit != directHitCollider && hit.TryGetComponent<CarHealthAndCombat>(out var splashCar))
                {
                    splashCar.TakeDamage(splashDamage, launcherClientId);
                }
            }

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                ExplodeClientRpc(transform.position);

                // Thu hồi đạn trên mạng
                if (NetworkObject != null && NetworkObject.IsSpawned)
                {
                    NetworkObject.Despawn(true);
                }
            }
            else
            {
                if (explosionVfxPrefab != null)
                {
                    Instantiate(explosionVfxPrefab, transform.position, Quaternion.identity);
                }
                Worlzz.Audio.AudioManager.Instance?.PlayExplosion(transform.position);
                Destroy(gameObject);
            }
        }

        [ClientRpc]
        private void ExplodeClientRpc(Vector3 pos)
        {
            if (explosionVfxPrefab != null)
            {
                Instantiate(explosionVfxPrefab, pos, Quaternion.identity);
            }

            Worlzz.Audio.AudioManager.Instance?.PlayExplosion(pos);
        }
    }
}
