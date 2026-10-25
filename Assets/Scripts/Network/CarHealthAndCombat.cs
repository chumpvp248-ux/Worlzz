using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using Worlzz.Car;

namespace Worlzz.Network
{
    /// <summary>
    /// Quản lý sinh mệnh (HP), va chạm đối kháng vật lý (Ramming / T-bone / Rear-end)
    /// và cơ chế hồi sinh xe cho chế độ nhiều người chơi (NGO).
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(TopDownCarController))]
    [RequireComponent(typeof(Rigidbody2D))]
    public class CarHealthAndCombat : NetworkBehaviour
    {
        [Header("Health Settings")]
        [SerializeField] private int maxHealth = 100;

        [Tooltip("Máu hiện tại được đồng bộ tự động từ Server tới tất cả Client.")]
        public NetworkVariable<int> currentHealth = new NetworkVariable<int>(
            100,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        [Header("Collision & Ramming Combat")]
        [Tooltip("Vận tốc va chạm tối thiểu (m/s) để bắt đầu tính sát thương (tránh quẹt nhẹ mất máu).")]
        [SerializeField] private float minImpactVelocity = 5.0f;

        [Tooltip("Lượng sát thương gây ra trên mỗi đơn vị vận tốc vượt ngưỡng.")]
        [SerializeField] private float damagePerVelocityUnit = 3.5f;

        [Tooltip("Hệ số giảm sát thương khi đâm bằng mũi xe (đầu xe bọc thép tấn công).")]
        [Range(0f, 1f)]
        [SerializeField] private float frontRammerDamageRatio = 0.25f;

        [Tooltip("Hệ số tăng sát thương khi bị đâm ngang hông (T-bone) hoặc đâm từ phía sau.")]
        [SerializeField] private float flankVictimDamageRatio = 1.6f;

        [Tooltip("Hệ số sát thương khi tự đâm vào tường / vật cản tĩnh.")]
        [SerializeField] private float obstacleDamageRatio = 0.8f;

        [Header("Respawn & VFX")]
        [Tooltip("Thời gian chờ hồi sinh sau khi nổ xe (giây).")]
        [SerializeField] private float respawnDelay = 3.0f;

        [Tooltip("Prefab hiệu ứng nổ (tuỳ chọn - nếu để trống sẽ tự tạo hiệu ứng nổ tạm thời).")]
        [SerializeField] private GameObject explosionPrefab;

        // References & State
        private TopDownCarController carController;
        private Rigidbody2D rb;
        private Collider2D[] carColliders;
        private SpriteRenderer[] carRenderers;

        private bool isDead;
        private float respawnTimer;

        // Events để gắn UI / Âm thanh ngoài
        public static event Action<ulong, ulong> OnPlayerKilledPlayer; // (victimClientId, killerClientId)
        public event Action<int, int> OnHealthChanged; // (current, max)
        public event Action<ulong> OnDied;             // (killerClientId)
        public event Action OnRespawned;

        private int offlineHealth = 100;
        public int MaxHealth => maxHealth;
        public int CurrentHealth => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? currentHealth.Value : offlineHealth;
        public bool IsDead => isDead;

        public void EnsureComponents()
        {
            if (carController == null) carController = GetComponent<TopDownCarController>();
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (carColliders == null) carColliders = GetComponentsInChildren<Collider2D>();
            if (carRenderers == null) carRenderers = GetComponentsInChildren<SpriteRenderer>();
        }

        public void ResetHealthOffline()
        {
            EnsureComponents();
            offlineHealth = maxHealth;
            isDead = false;
            if (carController != null)
            {
                carController.ResetPhysics();
                carController.enabled = true;
            }
            if (rb != null) rb.simulated = true;
            SetRenderersActive(true);
            SetCollidersActive(true);
            OnHealthChanged?.Invoke(offlineHealth, maxHealth);
            OnRespawned?.Invoke();
        }

        private void Awake()
        {
            EnsureComponents();
            offlineHealth = maxHealth;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            currentHealth.OnValueChanged += HandleHealthChanged;

            if (IsServer)
            {
                currentHealth.Value = maxHealth;
                isDead = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            currentHealth.OnValueChanged -= HandleHealthChanged;
        }

        private void HandleHealthChanged(int previousValue, int newValue)
        {
            OnHealthChanged?.Invoke(newValue, maxHealth);
        }

        /// <summary>
        /// Xử lý va chạm vật lý đối kháng giữa các xe hoặc với tường trên Server.
        /// </summary>
        private void OnCollisionEnter2D(Collision2D collision)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || isDead) return;

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < minImpactVelocity) return;

            float excessSpeed = impactSpeed - minImpactVelocity;
            float baseDamage = excessSpeed * damagePerVelocityUnit;

            // Xác định vị trí điểm tiếp xúc so với mũi xe (transform.up)
            ContactPoint2D contact = collision.GetContact(0);
            Vector2 toContact = (contact.point - (Vector2)transform.position).normalized;
            float frontAlignment = Vector2.Dot(transform.up, toContact);

            int finalDamage;
            ulong attackerId = ulong.MaxValue;

            // Kiểm tra xem đối tượng va chạm có phải là một xe khác hay không
            if (collision.gameObject.TryGetComponent<CarHealthAndCombat>(out var otherCar))
            {
                attackerId = otherCar.OwnerClientId;

                // TH1: Mũi xe mình húc vào đối phương (Ramming attack) -> Chịu ít sát thương
                if (frontAlignment > 0.55f)
                {
                    finalDamage = Mathf.RoundToInt(baseDamage * frontRammerDamageRatio);
                }
                // TH2: Bị húc vào sườn (T-bone) hoặc húc vào đuôi -> Xe bị tông chịu sát thương nặng
                else
                {
                    finalDamage = Mathf.RoundToInt(baseDamage * flankVictimDamageRatio);
                }
            }
            // Va chạm với tường hoặc chướng ngại vật tĩnh
            else
            {
                finalDamage = Mathf.RoundToInt(baseDamage * obstacleDamageRatio);
            }

            // Phát âm thanh va chạm đồng bộ tới các Client trong bán kính nghe thấy
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                PlayCrashSoundClientRpc(contact.point, impactSpeed);
            }
            else
            {
                Worlzz.Audio.AudioManager.Instance?.PlayCrash(contact.point, impactSpeed);
            }

            if (finalDamage > 0)
            {
                TakeDamage(finalDamage, attackerId);
            }
        }

        [ClientRpc]
        private void PlayCrashSoundClientRpc(Vector3 contactPos, float impactSpeed)
        {
            Worlzz.Audio.AudioManager.Instance?.PlayCrash(contactPos, impactSpeed);
        }

        /// <summary>
        /// Gây sát thương lên xe (gọi từ va chạm vật lý, đạn pháo hoặc tên lửa).
        /// </summary>
        public void TakeDamage(int damage, ulong attackerClientId = ulong.MaxValue)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || isDead) return;

            int newHealth = Mathf.Max(0, CurrentHealth - damage);
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                currentHealth.Value = newHealth;
            }
            else
            {
                offlineHealth = newHealth;
                OnHealthChanged?.Invoke(offlineHealth, maxHealth);
            }

            ulong logId = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0;
            Debug.Log($"[Combat] Xe [{logId}] bị mất {damage} HP. Còn: {newHealth}/{maxHealth} HP (Kẻ tấn công: {attackerClientId})");

            if (newHealth <= 0)
            {
                Die(attackerClientId);
            }
            else
            {
                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                {
                    PlayDamageFeedbackClientRpc(damage);
                }
                else
                {
                    float shakeIntensity = Mathf.Clamp(damage / 40f, 0.2f, 0.8f);
                    Worlzz.Camera.SmoothFollowCamera2D.TriggerShake(shakeIntensity);
                }
            }
        }

        [ClientRpc]
        private void PlayDamageFeedbackClientRpc(int damage)
        {
            if (IsOwner)
            {
                float shakeIntensity = Mathf.Clamp(damage / 40f, 0.2f, 0.8f);
                Worlzz.Camera.SmoothFollowCamera2D.TriggerShake(shakeIntensity);
            }
        }

        /// <summary>
        /// Xử lý nổ xe trên Server và đồng bộ tới toàn bộ Client.
        /// </summary>
        private void Die(ulong killerClientId)
        {
            if (isDead) return;
            isDead = true;

            EnsureComponents();

            // Vô hiệu hóa điều khiển và vật lý
            if (carController != null)
            {
                carController.ResetPhysics();
                carController.enabled = false;
            }
            if (rb != null) rb.simulated = false;
            SetCollidersActive(false);

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                // Thông báo Client phát hiệu ứng nổ và ẩn xe
                ExplodeClientRpc(transform.position, killerClientId);

                if (killerClientId != ulong.MaxValue && killerClientId != OwnerClientId)
                {
                    OnPlayerKilledPlayer?.Invoke(OwnerClientId, killerClientId);
                }
            }
            else
            {
                respawnTimer = respawnDelay;
                SetRenderersActive(false);

                if (explosionPrefab != null)
                {
                    Instantiate(explosionPrefab, transform.position, Quaternion.identity);
                }
                else
                {
                    GameObject defaultExplosion = new GameObject("VehicleExplosionVFX");
                    defaultExplosion.transform.position = transform.position;
                    defaultExplosion.AddComponent<Worlzz.VFX.VehicleExplosionVFX>();
                }

                Worlzz.Audio.AudioManager.Instance?.PlayExplosion(transform.position);
                OnDied?.Invoke(killerClientId);
            }

            // Bắt đầu đếm ngược 3 giây hồi sinh
            if (Application.isPlaying && isActiveAndEnabled)
            {
                StartCoroutine(RespawnRoutine());
            }
        }

        [ClientRpc]
        private void ExplodeClientRpc(Vector3 explosionPos, ulong killerClientId)
        {
            isDead = true;
            respawnTimer = respawnDelay;

            // Ẩn hiển thị thân xe
            SetRenderersActive(false);

            // Sinh hiệu ứng nổ và âm thanh vụn nổ
            if (explosionPrefab != null)
            {
                Instantiate(explosionPrefab, explosionPos, Quaternion.identity);
            }
            else
            {
                // Fallback: Tự động khởi tạo VehicleExplosionVFX nếu chưa kéo prefab trong Inspector
                GameObject defaultExplosion = new GameObject("VehicleExplosionVFX");
                defaultExplosion.transform.position = explosionPos;
                defaultExplosion.AddComponent<Worlzz.VFX.VehicleExplosionVFX>();
            }

            Worlzz.Audio.AudioManager.Instance?.PlayExplosion(explosionPos);

            OnDied?.Invoke(killerClientId);
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnDelay);

            // Lấy vị trí hồi sinh từ GameNetworkManager
            Vector3 respawnPos = transform.position;
            Quaternion respawnRot = Quaternion.identity;

            if (GameNetworkManager.Instance != null)
            {
                ulong myId = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0;
                int slotIndex = (int)(myId % 8);
                GameNetworkManager.Instance.GetSpawnPose(slotIndex, out respawnPos, out respawnRot);
            }

            // Đặt lại toạ độ
            transform.position = respawnPos;
            transform.rotation = respawnRot;

            // Đặt lại máu đầy
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                currentHealth.Value = maxHealth;
            }
            else
            {
                offlineHealth = maxHealth;
                OnHealthChanged?.Invoke(offlineHealth, maxHealth);
            }
            isDead = false;

            // Kích hoạt lại vật lý
            EnsureComponents();
            if (carController != null)
            {
                carController.ResetPhysics();
                carController.enabled = true;
            }
            if (rb != null) rb.simulated = true;
            SetCollidersActive(true);

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                // Đồng bộ phục hồi lại trên tất cả Client
                RespawnClientRpc(respawnPos, respawnRot);
            }
            else
            {
                SetRenderersActive(true);
                OnRespawned?.Invoke();
            }
        }

        [ClientRpc]
        private void RespawnClientRpc(Vector3 newPos, Quaternion newRot)
        {
            transform.position = newPos;
            transform.rotation = newRot;
            isDead = false;

            // Hiện lại thân xe
            SetRenderersActive(true);

            if (TryGetComponent<TopDownCarController>(out var controller))
            {
                controller.ResetPhysics();
            }

            OnRespawned?.Invoke();
        }

        private void SetCollidersActive(bool active)
        {
            if (carColliders == null) return;
            for (int i = 0; i < carColliders.Length; i++)
            {
                if (carColliders[i] != null) carColliders[i].enabled = active;
            }
        }

        private void SetRenderersActive(bool active)
        {
            if (carRenderers == null) return;
            for (int i = 0; i < carRenderers.Length; i++)
            {
                if (carRenderers[i] != null) carRenderers[i].enabled = active;
            }
        }

        private void Update()
        {
            if (isDead && respawnTimer > 0f)
            {
                respawnTimer -= Time.deltaTime;
            }
        }

        #region HUD Hiển Thị Máu Trực Quan
        [Header("Debug IMGUI Overlay")]
        [SerializeField] private bool showDebugGUI = false;

        private void OnGUI()
        {
            if (!showDebugGUI) return;

            // Chỉ vẽ thanh máu nổi trên màn hình của người sở hữu xe này
            if (!IsSpawned || !IsOwner) return;

            float width = 220f;
            float height = 24f;
            float x = (Screen.width - width) / 2f;
            float y = Screen.height - 70f;

            // Nền thanh máu
            GUI.Box(new Rect(x - 5, y - 25, width + 10, height + 40), string.Empty);

            if (!isDead)
            {
                float healthRatio = Mathf.Clamp01((float)currentHealth.Value / maxHealth);

                // Màu máu đổi từ Xanh lá -> Vàng -> Đỏ
                Color hpColor = Color.Lerp(Color.red, Color.green, healthRatio);
                GUI.color = hpColor;

                GUI.DrawTexture(new Rect(x, y, width * healthRatio, height), Texture2D.whiteTexture);
                GUI.color = Color.white;

                GUI.Label(new Rect(x, y - 22, width, 20), $"<b>GIÁP XE (HP): {currentHealth.Value} / {maxHealth}</b>");
            }
            else
            {
                GUI.color = Color.red;
                GUI.Label(new Rect(x, y - 10, width, 30), $"<size=15><b>XE ĐÃ BỊ HỦY! HỒI SINH TRONG {Mathf.CeilToInt(respawnTimer)}s...</b></size>");
                GUI.color = Color.white;
            }
        }
        #endregion
    }
}
