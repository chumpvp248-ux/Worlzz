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
        [SerializeField] private float speed = 28.5f;
        [Tooltip("Tốc độ bẻ lái đuổi theo mục tiêu (độ/giây).")]
        [SerializeField] private float turnRate = 165f;
        [Tooltip("Thời gian sống tối đa trước khi tự nổ (giây).")]
        [SerializeField] private float lifeTime = 6.0f;

        [Header("Targeting")]
        [Tooltip("Khoảng cách tối đa để radar tìm thấy xe đối thủ.")]
        [SerializeField] private float detectionRange = 35f;
        [Tooltip("Góc quét hình nón phía trước mũi tên lửa (độ).")]
        [SerializeField] private float maxTargetAngle = 60f;

        [Header("Combat & Damage")]
        [SerializeField] private int directDamage = 40;
        [SerializeField] private float explosionRadius = 2.5f;
        [SerializeField] private int splashDamage = 20;

        [Header("VFX")]
        [SerializeField] private GameObject explosionVfxPrefab;

        public static readonly System.Collections.Generic.List<HomingRocket> ActiveRockets = new System.Collections.Generic.List<HomingRocket>();

        [Header("Network Synchronized Target")]
        public NetworkVariable<ulong> targetOwnerClientId = new NetworkVariable<ulong>(
            ulong.MaxValue,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private ulong launcherClientId = ulong.MaxValue;
        private GameObject launcherGameObject;
        private ulong offlineTargetId = ulong.MaxValue;
        private Transform currentTarget;
        private float aliveTimer;
        private bool hasExploded;
        private TrailRenderer rocketTrail;

        public Transform CurrentTarget => currentTarget;
        public ulong TargetOwnerClientId => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? targetOwnerClientId.Value : offlineTargetId;

        public void Initialize(ulong launcherId, GameObject launcherObj = null)
        {
            launcherClientId = launcherId;
            launcherGameObject = launcherObj;
        }

        public void SetTargetForTest(ulong targetId, Transform targetTransform)
        {
            offlineTargetId = targetId;
            currentTarget = targetTransform;
        }

        public void EnsureComponents()
        {
            SetupRocketTrail();
        }

        private void Awake()
        {
            EnsureComponents();
        }

        private void SetupRocketTrail()
        {
            rocketTrail = GetComponent<TrailRenderer>();
            if (rocketTrail == null)
            {
                rocketTrail = gameObject.AddComponent<TrailRenderer>();
                rocketTrail.time = 0.35f;
                rocketTrail.startWidth = 0.32f;
                rocketTrail.endWidth = 0.06f;
                rocketTrail.sortingOrder = 8;
                rocketTrail.sharedMaterial = Worlzz.VFX.WheelSkidmarks.CreateSafe2DMaterial(this, true);

                Gradient grad = new Gradient();
                grad.SetKeys(
                    new GradientColorKey[]
                    {
                        new GradientColorKey(new Color(1f, 0.95f, 0.25f), 0f),
                        new GradientColorKey(new Color(1f, 0.35f, 0.05f), 0.5f),
                        new GradientColorKey(new Color(0.45f, 0.45f, 0.48f), 1f)
                    },
                    new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0.95f, 0f),
                        new GradientAlphaKey(0.7f, 0.5f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                rocketTrail.colorGradient = grad;
            }
        }

        private void OnEnable()
        {
            if (!ActiveRockets.Contains(this)) ActiveRockets.Add(this);
        }

        private void OnDisable()
        {
            ActiveRockets.Remove(this);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            aliveTimer = 0f;
            hasExploded = false;
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            ActiveRockets.Remove(this);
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
                if (currentTarget != null && currentTarget.TryGetComponent<CarHealthAndCombat>(out var targetHealth))
                {
                    ulong targetRacerId = targetHealth.EffectiveRacerId;
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                    {
                        targetOwnerClientId.Value = targetRacerId;
                    }
                    else
                    {
                        offlineTargetId = targetRacerId;
                    }
                }
            }

            // Điều hướng tên lửa
            SteerTowardsTarget();

            // Tiến thẳng về phía trước theo trục transform.up
            transform.position += transform.up * (speed * Time.deltaTime);
        }

        private Transform FindBestTarget()
        {
            var allCars = CarHealthAndCombat.AllCars;
            Transform best = null;
            float closestDist = float.MaxValue;
            bool launcherIsHuman = launcherClientId < 100UL;

            for (int i = 0; i < allCars.Count; i++)
            {
                CarHealthAndCombat car = allCars[i];
                if (car == null || car.IsDead || car.IsInvulnerable) continue;

                // Bỏ qua xe của người bắn
                if (launcherGameObject != null && car.gameObject == launcherGameObject) continue;
                if (car.EffectiveRacerId == launcherClientId) continue;

                // Trong chế độ Co-op: Tên lửa của người chơi chỉ khoá mục tiêu AI Bots, không bắn đồng đội người
                if (LobbyManager.Instance != null && LobbyManager.Instance.isCoopMode && launcherIsHuman)
                {
                    if (!car.IsAIBot)
                    {
                        continue;
                    }
                }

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
            if (aliveTimer < 0.4f)
            {
                if (launcherGameObject != null && other.transform.IsChildOf(launcherGameObject.transform)) return;
                var hitHealth = other.GetComponentInParent<CarHealthAndCombat>();
                if (hitHealth != null && hitHealth.EffectiveRacerId == launcherClientId) return;
            }

            // Cơ chế phòng thủ chiến lược (Mario Kart Defense):
            // Nếu đạn tên lửa chạm vào Bẫy Dầu (OilSlick) hoặc Thùng gỗ (Crate), đạn sẽ nổ chặn đứng không trúng xe!
            if (other.GetComponentInParent<OilSlick>() != null || other.GetComponentInParent<Worlzz.Environment.DestructibleCrate>() != null)
            {
                if (other.TryGetComponent<OilSlick>(out var oil))
                {
                    Destroy(oil.gameObject);
                }
                Explode(null);
                return;
            }

            Explode(other);
        }

        private void Explode(Collider2D directHitCollider = null)
        {
            if (hasExploded) return;
            hasExploded = true;

            // Rung chấn màn hình khi tên lửa phát nổ
            Worlzz.Camera.SmoothFollowCamera2D.Instance?.AddTrauma(0.55f);

            // Gây sát thương trực tiếp lên mục tiêu bị trúng và làm xoay mất lái (Mario Kart Spin-out)
            if (directHitCollider != null)
            {
                if (directHitCollider.TryGetComponent<CarHealthAndCombat>(out var directHitCar))
                {
                    directHitCar.TakeDamage(directDamage, launcherClientId);
                }
                if (directHitCollider.TryGetComponent<Worlzz.Car.TopDownCarController>(out var directCarCtrl))
                {
                    directCarCtrl.ApplySpinOut(1.2f);
                }
            }

            // Gây sát thương nổ lan (Splash Damage)
            Collider2D[] splashHits = Physics2D.OverlapCircleAll(transform.position, explosionRadius);
            for (int i = 0; i < splashHits.Length; i++)
            {
                Collider2D hit = splashHits[i];
                if (hit != directHitCollider)
                {
                    if (hit.TryGetComponent<CarHealthAndCombat>(out var splashCar))
                    {
                        splashCar.TakeDamage(splashDamage, launcherClientId);
                    }
                    if (hit.TryGetComponent<Worlzz.Car.TopDownCarController>(out var splashCtrl))
                    {
                        splashCtrl.ApplySpinOut(1.0f);
                    }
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
            Worlzz.Camera.SmoothFollowCamera2D.Instance?.AddTrauma(0.55f);
        }
    }
}
