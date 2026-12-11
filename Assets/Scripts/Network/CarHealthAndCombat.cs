using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using Worlzz.AI;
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
        [SerializeField] private float minImpactVelocity = 6.0f;

        [Tooltip("Lượng sát thương gây ra trên mỗi đơn vị vận tốc vượt ngưỡng.")]
        [SerializeField] private float damagePerVelocityUnit = 3.0f;

        [Tooltip("Hệ số giảm sát thương khi đâm bằng mũi xe (đầu xe bọc thép tấn công).")]
        [Range(0f, 1f)]
        [SerializeField] private float frontRammerDamageRatio = 0.25f;

        [Tooltip("Hệ số tăng sát thương khi bị đâm ngang hông (T-bone) hoặc đâm từ phía sau.")]
        [SerializeField] private float flankVictimDamageRatio = 1.6f;

        [Tooltip("Hệ số sát thương khi tự đâm vào tường / vật cản tĩnh.")]
        [SerializeField] private float obstacleDamageRatio = 0.75f;

        [Header("Respawn & VFX")]
        [Tooltip("Thời gian chờ hồi sinh sau khi nổ xe (giây).")]
        [SerializeField] private float respawnDelay = 2.2f;

        [Tooltip("Prefab hiệu ứng nổ (tuỳ chọn - nếu để trống sẽ tự tạo hiệu ứng nổ tạm thời).")]
        [SerializeField] private GameObject explosionPrefab;

        [Header("Invulnerability (Bất Tử Sau Hồi Sinh)")]
        [Tooltip("Thời gian bất tử sau khi hồi sinh (giây).")]
        [SerializeField] private float invulnerabilityDuration = 2.5f;

        [Tooltip("Tần số nhấp nháy khi bất tử (lần/giây).")]
        [SerializeField] private float invulnerabilityBlinkRate = 10.0f;

        // References & State
        private TopDownCarController carController;
        private Rigidbody2D rb;
        private Collider2D[] carColliders;
        private SpriteRenderer[] carRenderers;

        private bool isDead;
        private float respawnTimer;
        private float clientRespawnFallbackElapsed = 0f;
        private bool isBattleArenaEliminated = false;
        private bool isInvulnerable = false;
        private Vector3 lastDeathPosition;
        private Coroutine invulnerabilityCoroutine;
        private bool hasOverrideRespawnPose = false;
        private Vector3 overrideRespawnPos;
        private Quaternion overrideRespawnRot;
        private int pendingTeleportFrames = 0;
        private Vector3 pendingTeleportPos;
        private Quaternion pendingTeleportRot;

        // Events để gắn UI / Âm thanh ngoài
        public static event Action<ulong, ulong> OnPlayerKilledPlayer; // (victimClientId, killerClientId)
        public event Action<int, int> OnHealthChanged; // (current, max)
        public event Action<ulong> OnDied;             // (killerClientId)
        public event Action OnRespawned;

        private int offlineHealth = 100;
        private ulong offlineRacerId = ulong.MaxValue;

        [Tooltip("Khiên năng lượng chặn 1 phát sát thương hoặc tên lửa.")]
        public NetworkVariable<bool> networkShieldActive = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );
        private bool offlineShieldActive = false;
        private float shieldTimer = 0f;
        private SpriteRenderer shieldHaloRenderer;
        private static Sprite s_SharedShieldHaloSprite;

        public bool IsShieldActive => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? networkShieldActive.Value : offlineShieldActive;
        public float ShieldTimeRemaining => IsShieldActive ? Mathf.Max(0f, shieldTimer) : 0f;

        [Tooltip("ID Tay đua đồng bộ mạng (0..99 cho Người chơi, 101+ cho AI Bots).")]
        public NetworkVariable<ulong> networkRacerId = new NetworkVariable<ulong>(
            ulong.MaxValue,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        // Danh sách toàn bộ xe đang hoạt động trong trận đấu (tối ưu hoá hiệu năng cho AI / Radar)
        public static readonly List<CarHealthAndCombat> AllCars = new List<CarHealthAndCombat>();

        public int MaxHealth => maxHealth;
        public int CurrentHealth => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? currentHealth.Value : offlineHealth;
        public bool IsDead => isDead;
        public bool IsInvulnerable => isInvulnerable;
        public float RespawnTimerRemaining => Mathf.Max(0f, respawnTimer);
        public bool IsOffTrackRespawnPending => isDead && hasOverrideRespawnPose;
        public bool IsAIBot => TryGetComponent<CarAIController>(out var ai) && ai.enabled;

        public ulong EffectiveRacerId
        {
            get
            {
                bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
                ulong assigned = isNet ? networkRacerId.Value : offlineRacerId;
                if (assigned != ulong.MaxValue) return assigned;

                if (IsAIBot)
                {
                    string objName = gameObject.name;
                    int idx = objName.LastIndexOf('_');
                    if (idx >= 0 && int.TryParse(objName.Substring(idx + 1), out int botNum))
                    {
                        return 100UL + (ulong)botNum;
                    }
                    return 101UL;
                }

                return isNet ? OwnerClientId : 0UL;
            }
        }

        public void SetAssignedRacerId(ulong id)
        {
            offlineRacerId = id;
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening && IsServer)
            {
                networkRacerId.Value = id;
            }
        }

        private void ClearAllTrailsSafe()
        {
            if (TryGetComponent<Worlzz.VFX.WheelSkidmarks>(out var skidmarks))
            {
                skidmarks.ClearAllTrails();
            }
            var trails = GetComponentsInChildren<TrailRenderer>(true);
            for (int i = 0; i < trails.Length; i++)
            {
                if (trails[i] != null) trails[i].Clear();
            }
        }

        /// <summary>
        /// Dịch chuyển tức thời cả Transform, Rigidbody2D (Box2D) và NetworkTransform về đoạn đường hợp lệ
        /// mà không bị nội suy vật lý kéo ngược lại vị trí chết cũ.
        /// </summary>
        public void TeleportToPose(Vector3 targetPos, Quaternion targetRot)
        {
            EnsureComponents();
            Vector3 cleanPos = new Vector3(targetPos.x, targetPos.y, 0f);

            ClearAllTrailsSafe();
            transform.SetPositionAndRotation(cleanPos, targetRot);

            if (rb != null)
            {
                bool shouldSimulate = !(IsSpawned && NetworkManager != null && NetworkManager.IsListening && !IsServer);
                rb.simulated = shouldSimulate;
                if (shouldSimulate)
                {
                    var prevInterp = rb.interpolation;
                    rb.interpolation = RigidbodyInterpolation2D.None;
                    rb.bodyType = RigidbodyType2D.Dynamic;
                    rb.position = new Vector2(cleanPos.x, cleanPos.y);
                    rb.rotation = targetRot.eulerAngles.z;
                    rb.linearVelocity = Vector2.zero;
                    rb.angularVelocity = 0f;
                    Physics2D.SyncTransforms();
                    rb.interpolation = prevInterp;
                }
                else
                {
                    rb.bodyType = RigidbodyType2D.Kinematic;
                    rb.position = new Vector2(cleanPos.x, cleanPos.y);
                    rb.rotation = targetRot.eulerAngles.z;
                }
            }

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening && IsServer)
            {
                if (TryGetComponent<Unity.Netcode.Components.NetworkTransform>(out var netTransform))
                {
                    try
                    {
                        netTransform.Teleport(cleanPos, targetRot, transform.localScale);
                    }
                    catch (Exception) { }
                }
            }

            pendingTeleportFrames = 3;
            pendingTeleportPos = cleanPos;
            pendingTeleportRot = targetRot;
            ClearAllTrailsSafe();
        }

        private void FixedUpdate()
        {
            if (pendingTeleportFrames > 0)
            {
                pendingTeleportFrames--;
                transform.SetPositionAndRotation(pendingTeleportPos, pendingTeleportRot);
                if (rb != null && rb.simulated)
                {
                    rb.position = new Vector2(pendingTeleportPos.x, pendingTeleportPos.y);
                    rb.rotation = pendingTeleportRot.eulerAngles.z;
                    rb.linearVelocity = Vector2.zero;
                    rb.angularVelocity = 0f;
                    Physics2D.SyncTransforms();
                }
                ClearAllTrailsSafe();
            }

            UpdateShieldVisualAndTimer(Time.fixedDeltaTime);
        }

        public void ActivateShield(float duration = 8.0f)
        {
            shieldTimer = Mathf.Max(shieldTimer, duration);
            bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            if (isNet)
            {
                if (IsServer) networkShieldActive.Value = true;
            }
            else
            {
                offlineShieldActive = true;
            }
            EnsureShieldHaloVisual();
            if (shieldHaloRenderer != null) shieldHaloRenderer.gameObject.SetActive(true);
            Worlzz.Audio.AudioManager.Instance?.PlayShieldActivate(transform.position);
        }

        private void ConsumeShield()
        {
            shieldTimer = 0f;
            bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            if (isNet)
            {
                if (IsServer) networkShieldActive.Value = false;
            }
            else
            {
                offlineShieldActive = false;
            }
            if (shieldHaloRenderer != null) shieldHaloRenderer.gameObject.SetActive(false);
            Worlzz.Audio.AudioManager.Instance?.PlayShieldBlock(transform.position);
            Worlzz.Gameplay.RaceStyleAndComboSystem.SpawnWorldPopup(transform.position + Vector3.up * 0.8f, "SHIELD CHẶN ĐÒN!", new Color(0.2f, 0.92f, 1f), 1.15f);
        }

        private void UpdateShieldVisualAndTimer(float dt)
        {
            bool active = IsShieldActive;
            if (active && shieldTimer > 0f)
            {
                bool isServerAuth = !(IsSpawned && NetworkManager != null && NetworkManager.IsListening) || IsServer;
                if (isServerAuth)
                {
                    shieldTimer -= dt;
                    if (shieldTimer <= 0f)
                    {
                        shieldTimer = 0f;
                        if (IsSpawned && NetworkManager != null && NetworkManager.IsListening) networkShieldActive.Value = false;
                        else offlineShieldActive = false;
                        active = false;
                    }
                }
            }

            if (active)
            {
                EnsureShieldHaloVisual();
                if (shieldHaloRenderer != null)
                {
                    if (!shieldHaloRenderer.gameObject.activeSelf) shieldHaloRenderer.gameObject.SetActive(true);
                    float pulse = 1.0f + Mathf.Sin(Time.time * 8f) * 0.08f;
                    shieldHaloRenderer.transform.localScale = new Vector3(pulse * 1.45f, pulse * 1.45f, 1f);
                    shieldHaloRenderer.color = new Color(0.15f, 0.90f, 1f, 0.45f + Mathf.Sin(Time.time * 10f) * 0.15f);
                }
            }
            else if (shieldHaloRenderer != null && shieldHaloRenderer.gameObject.activeSelf)
            {
                shieldHaloRenderer.gameObject.SetActive(false);
            }
        }

        private void EnsureShieldHaloVisual()
        {
            if (shieldHaloRenderer != null) return;
            GameObject halo = new GameObject("Shield_Halo");
            halo.transform.SetParent(transform, false);
            halo.transform.localPosition = Vector3.zero;
            shieldHaloRenderer = halo.AddComponent<SpriteRenderer>();
            shieldHaloRenderer.sprite = GetSharedShieldHaloSprite();
            shieldHaloRenderer.sortingOrder = 12;
            halo.SetActive(false);
        }

        private static Sprite GetSharedShieldHaloSprite()
        {
            if (s_SharedShieldHaloSprite != null) return s_SharedShieldHaloSprite;
            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.44f;
            Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), c);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(dist - r) / 4.5f);
                    float fill = dist < r ? 0.25f * (dist / r) : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(rim + fill)));
                }
            }
            tex.Apply(false, false);
            tex.hideFlags = HideFlags.DontSave;
            s_SharedShieldHaloSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            s_SharedShieldHaloSprite.hideFlags = HideFlags.DontSave;
            return s_SharedShieldHaloSprite;
        }

        public void EnsureComponents()
        {
            if (carController == null) carController = GetComponent<TopDownCarController>();
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (carColliders == null) carColliders = GetComponentsInChildren<Collider2D>();
            if (carRenderers == null) carRenderers = Worlzz.Car.CarVisuals.GetCarBodyRenderers(gameObject);
        }

        public void ResetHealthOffline()
        {
            EnsureComponents();
            if (!AllCars.Contains(this)) AllCars.Add(this);
            StopInvulnerability();
            offlineHealth = maxHealth;
            isDead = false;
            isBattleArenaEliminated = false;
            shieldTimer = 0f;
            offlineShieldActive = false;
            if (shieldHaloRenderer != null) shieldHaloRenderer.gameObject.SetActive(false);
            if (carController != null)
            {
                carController.ResetPhysics();
                carController.enabled = true;
            }
            if (rb != null)
            {
                rb.simulated = true;
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
            SetRenderersActive(true);
            RestoreRenderersAlpha();
            SetCollidersActive(true);
            OnHealthChanged?.Invoke(offlineHealth, maxHealth);
            OnRespawned?.Invoke();
        }

        private void Awake()
        {
            EnsureComponents();
            offlineHealth = maxHealth;
        }

        private void Start()
        {
            if (Worlzz.Progression.ProgressionManager.Instance != null && !IsAIBot && (IsOwner || !IsSpawned))
            {
                int carId = Worlzz.Progression.ProgressionManager.Instance.SelectedCarId;
                var upgrades = Worlzz.Progression.ProgressionManager.Instance.GetCarUpgrades(carId);
                ApplyArmorUpgrades(upgrades.armorLevel);
            }
        }

        private float damageResistanceMultiplier = 1.0f;

        /// <summary>
        /// Nâng cấp Giáp và Máu từ Xưởng Garage:
        /// - Armor Level 0 - 5: Tăng tối đa +50 HP (100 -> 150 HP)
        /// - Giảm sát thương nhận vào tối đa 20%
        /// </summary>
        public void ApplyArmorUpgrades(int armorLevel)
        {
            maxHealth = 100 + armorLevel * 10;
            damageResistanceMultiplier = Mathf.Clamp(1.0f - armorLevel * 0.04f, 0.8f, 1.0f);
            if (offlineHealth > 0) offlineHealth = maxHealth;
            if (IsServer && currentHealth != null) currentHealth.Value = maxHealth;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        private void OnEnable()
        {
            if (!AllCars.Contains(this)) AllCars.Add(this);
        }

        private void OnDisable()
        {
            AllCars.Remove(this);
            StopInvulnerability();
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
            StopInvulnerability();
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
            if (!isServer || isDead || isInvulnerable) return;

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
                attackerId = otherCar.EffectiveRacerId;

                // Trong chế độ Co-op Wi-Fi: Bỏ qua sát thương va chạm giữa 2 xe người chơi đồng đội
                if (LobbyManager.Instance != null && LobbyManager.Instance.isCoopMode)
                {
                    bool isMyCarHuman = !IsAIBot;
                    bool isOtherCarHuman = !otherCar.IsAIBot;

                    if (isMyCarHuman && isOtherCarHuman)
                    {
                        if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                        {
                            PlayCrashSoundClientRpc(contact.point, impactSpeed);
                        }
                        return;
                    }
                }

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
            // Va chạm với tường hoặc chướng ngại vật tĩnh (không tự gây sát thương khi tông vỡ thùng gỗ)
            else
            {
                if (collision.gameObject.GetComponentInParent<Worlzz.Environment.DestructibleCrate>() != null)
                {
                    return;
                }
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
            if (!isServer || isDead || isInvulnerable) return;

            ulong myRacerId = EffectiveRacerId;

            // Trong chế độ Co-op Wi-Fi: Miễn nhiễm sát thương gây ra từ đồng đội người chơi thật (< 100)
            if (attackerClientId != ulong.MaxValue && attackerClientId != myRacerId)
            {
                if (LobbyManager.Instance != null && LobbyManager.Instance.isCoopMode)
                {
                    bool isVictimHuman = !IsAIBot;
                    if (isVictimHuman && attackerClientId < 100UL)
                    {
                        return;
                    }
                }
            }

            // Nếu đang bật Khiên năng lượng (Shield): Chặn đứng 100% sát thương!
            if (IsShieldActive && damage > 0)
            {
                ConsumeShield();
                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                {
                    PlayDamageFeedbackClientRpc(10);
                }
                else
                {
                    Worlzz.Camera.SmoothFollowCamera2D.TriggerShake(0.35f);
                }
                return;
            }

            // Áp dụng giảm sát thương từ Giáp bọc thép
            int effectiveDamage = Mathf.Max(1, Mathf.RoundToInt(damage * damageResistanceMultiplier));

            int newHealth = Mathf.Max(0, CurrentHealth - effectiveDamage);
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                currentHealth.Value = newHealth;
            }
            else
            {
                offlineHealth = newHealth;
                OnHealthChanged?.Invoke(offlineHealth, maxHealth);
            }

            Debug.Log($"[Combat] Xe [{myRacerId}] bị mất {effectiveDamage} HP. Còn: {newHealth}/{maxHealth} HP (Kẻ tấn công: {attackerClientId})");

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

            lastDeathPosition = transform.position;
            respawnTimer = hasOverrideRespawnPose ? 1.25f : respawnDelay;
            clientRespawnFallbackElapsed = 0f;
            isBattleArenaEliminated = false;

            StopInvulnerability();

            bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            bool isServerAuth = isNet ? IsServer : true;

            // Tắt Khiên năng lượng khi xe phát nổ
            shieldTimer = 0f;
            if (isNet && isServerAuth) networkShieldActive.Value = false;
            else offlineShieldActive = false;
            if (shieldHaloRenderer != null) shieldHaloRenderer.gameObject.SetActive(false);

            EnsureComponents();
            ClearAllTrailsSafe();

            // Vô hiệu hóa điều khiển và vật lý
            if (carController != null)
            {
                carController.ResetPhysics();
                carController.enabled = false;
            }
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.simulated = false;
            }
            SetCollidersActive(false);
            SetRenderersActive(false);

            ulong victimRacerId = EffectiveRacerId;

            if (isServerAuth && Worlzz.GameModes.BattleArenaManager.Instance != null && Worlzz.GameModes.BattleArenaManager.Instance.IsArenaActive)
            {
                try
                {
                    Worlzz.GameModes.BattleArenaManager.Instance.OnCarDestroyed(victimRacerId, killerClientId);
                }
                catch (Exception ex) { Debug.LogWarning($"[Combat] Arena OnCarDestroyed error: {ex.Message}"); }
            }

            // Rớt 3 Đồng Xu thưởng trên đường đua tại vị trí nổ xe
            if (Application.isPlaying)
            {
                try
                {
                    Worlzz.Gameplay.RaceStyleAndComboSystem.SpawnBurstCoins(transform.position, 3);
                }
                catch (Exception ex) { Debug.LogWarning($"[Combat] SpawnBurstCoins error: {ex.Message}"); }
            }

            try
            {
                if (isNet)
                {
                    ExplodeClientRpc(transform.position, killerClientId);
                    if (killerClientId != ulong.MaxValue && killerClientId != victimRacerId)
                    {
                        OnPlayerKilledPlayer?.Invoke(victimRacerId, killerClientId);
                    }
                }
                else
                {
                    SpawnLocalExplosionVisual(transform.position);
                    OnDied?.Invoke(killerClientId);

                    if (killerClientId != ulong.MaxValue && killerClientId != victimRacerId)
                    {
                        OnPlayerKilledPlayer?.Invoke(victimRacerId, killerClientId);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Combat] Non-fatal VFX/Event error during Die: {ex.Message}");
            }
        }

        private void SpawnLocalExplosionVisual(Vector3 pos)
        {
            if (explosionPrefab != null)
            {
                Instantiate(explosionPrefab, pos, Quaternion.identity);
            }
            else if (Application.isPlaying)
            {
                GameObject defaultExplosion = new GameObject("VehicleExplosionVFX");
                defaultExplosion.transform.position = pos;
                defaultExplosion.AddComponent<Worlzz.VFX.VehicleExplosionVFX>();
            }
            Worlzz.Audio.AudioManager.Instance?.PlayExplosion(pos);
        }

        [ClientRpc]
        private void ExplodeClientRpc(Vector3 explosionPos, ulong killerClientId)
        {
            isDead = true;
            respawnTimer = hasOverrideRespawnPose ? 1.25f : respawnDelay;
            clientRespawnFallbackElapsed = 0f;
            ClearAllTrailsSafe();

            // Ẩn hiển thị thân xe
            SetRenderersActive(false);
            if (shieldHaloRenderer != null) shieldHaloRenderer.gameObject.SetActive(false);

            try
            {
                SpawnLocalExplosionVisual(explosionPos);
                OnDied?.Invoke(killerClientId);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Combat] ExplodeClientRpc error: {ex.Message}");
            }
        }

        /// <summary>
        /// Phá hủy xe tức thì khi chạy lệch khỏi đường đua quá xa và đặt sẵn vị trí hồi sinh tại đoạn đường cũ hợp lệ.
        /// </summary>
        public void ForceDestroyAndRespawnAtPose(Vector3 targetRespawnPos, Quaternion targetRespawnRot)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || isDead) return;

            hasOverrideRespawnPose = true;
            overrideRespawnPos = new Vector3(targetRespawnPos.x, targetRespawnPos.y, 0f);
            overrideRespawnRot = targetRespawnRot;

            StopInvulnerability();

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                currentHealth.Value = 0;
            }
            else
            {
                offlineHealth = 0;
                OnHealthChanged?.Invoke(0, maxHealth);
            }

            Worlzz.Camera.SmoothFollowCamera2D.TriggerShake(0.65f);
            Die(ulong.MaxValue);
        }

        public void CompleteCustomRespawnImmediate()
        {
            if (hasOverrideRespawnPose)
            {
                TeleportToPose(overrideRespawnPos, overrideRespawnRot);
                hasOverrideRespawnPose = false;
            }
            ResetHealthOffline();
        }

        private void CompleteRespawnInternal()
        {
            // Tìm vị trí hồi sinh: ưu tiên đoạn đường cũ hợp lệ (nếu bị nổ do đi ra khỏi đường đua)
            Vector3 respawnPos;
            Quaternion respawnRot;

            if (hasOverrideRespawnPose)
            {
                respawnPos = overrideRespawnPos;
                respawnRot = overrideRespawnRot;
                hasOverrideRespawnPose = false;
            }
            else if (TrackWaypoints.GetNearestTrackPose(lastDeathPosition, out var roadPos, out var roadRot))
            {
                respawnPos = new Vector3(roadPos.x, roadPos.y, 0f);
                respawnRot = roadRot;
            }
            else if (GameNetworkManager.Instance != null)
            {
                ulong myId = EffectiveRacerId;
                int slotIndex = (int)(myId % 8);
                GameNetworkManager.Instance.GetSpawnPose(slotIndex, out respawnPos, out respawnRot);
            }
            else
            {
                respawnPos = lastDeathPosition;
                respawnRot = transform.rotation;
            }

            // Đặt lại máu đầy và trạng thái sống trước khi teleport để tránh HUD kẹt 0.0s
            offlineHealth = maxHealth;
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening && IsServer)
            {
                currentHealth.Value = maxHealth;
            }
            isDead = false;
            respawnTimer = 0f;
            clientRespawnFallbackElapsed = 0f;
            OnHealthChanged?.Invoke(maxHealth, maxHealth);

            // Kích hoạt lại vật lý và dịch chuyển tức thời cả Transform + Rigidbody2D + NetworkTransform
            EnsureComponents();
            TeleportToPose(respawnPos, respawnRot);

            if (carController != null)
            {
                carController.ResetPhysics();
                carController.enabled = true;
            }
            SetCollidersActive(true);
            SetRenderersActive(true);
            RestoreRenderersAlpha();

            // Bắt đầu 2 giây nhấp nháy bất tử trên Server/Offline
            StartInvulnerability(invulnerabilityDuration);

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                RespawnClientRpc(respawnPos, respawnRot);
            }
            else
            {
                OnRespawned?.Invoke();
            }
        }

        [ClientRpc]
        private void RespawnClientRpc(Vector3 newPos, Quaternion newRot)
        {
            isDead = false;
            offlineHealth = maxHealth;
            TeleportToPose(newPos, newRot);

            // Hiện lại thân xe
            SetRenderersActive(true);
            RestoreRenderersAlpha();

            if (TryGetComponent<TopDownCarController>(out var controller))
            {
                controller.ResetPhysics();
                controller.enabled = true;
            }
            SetCollidersActive(true);

            // Bắt đầu 2 giây nhấp nháy bất tử trên Client
            StartInvulnerability(invulnerabilityDuration);

            OnHealthChanged?.Invoke(maxHealth, maxHealth);
            OnRespawned?.Invoke();
        }

        #region Invulnerability (Bất Tử Sau Hồi Sinh)
        /// <summary>
        /// Bắt đầu trạng thái bất tử và hiệu ứng nhấp nháy thân xe trong khoảng thời gian xác định.
        /// </summary>
        public void StartInvulnerability(float duration)
        {
            StopInvulnerability();
            if (Application.isPlaying && gameObject.activeInHierarchy)
            {
                invulnerabilityCoroutine = StartCoroutine(InvulnerabilityRoutine(duration));
            }
            else
            {
                isInvulnerable = false;
            }
        }

        /// <summary>
        /// Dừng trạng thái bất tử và khôi phục hiển thị rõ nét thân xe.
        /// </summary>
        public void StopInvulnerability()
        {
            if (invulnerabilityCoroutine != null)
            {
                StopCoroutine(invulnerabilityCoroutine);
                invulnerabilityCoroutine = null;
            }
            isInvulnerable = false;
            RestoreRenderersAlpha();
        }

        private IEnumerator InvulnerabilityRoutine(float duration)
        {
            isInvulnerable = true;
            EnsureComponents();

            float elapsed = 0f;
            float blinkInterval = 1f / Mathf.Max(1f, invulnerabilityBlinkRate);

            while (elapsed < duration)
            {
                // Nhấp nháy luân phiên giữa 0.25f (mờ) và 1.0f (rõ)
                bool dimmed = Mathf.FloorToInt(elapsed / blinkInterval) % 2 == 1;
                float currentAlpha = dimmed ? 0.25f : 1.0f;
                SetRenderersAlpha(currentAlpha);

                yield return new WaitForSeconds(0.04f);
                elapsed += 0.04f;
            }

            RestoreRenderersAlpha();
            isInvulnerable = false;
            invulnerabilityCoroutine = null;
        }

        private void SetRenderersAlpha(float alpha)
        {
            if (carRenderers == null) return;
            for (int i = 0; i < carRenderers.Length; i++)
            {
                if (carRenderers[i] != null)
                {
                    Color c = carRenderers[i].color;
                    c.a = alpha;
                    carRenderers[i].color = c;
                }
            }
        }

        private void RestoreRenderersAlpha()
        {
            SetRenderersAlpha(1.0f);
        }
        #endregion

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
            TickDeadRespawn(Time.deltaTime);
        }

        public void AdvanceRespawnTimerForTest(float deltaSeconds)
        {
            TickDeadRespawn(deltaSeconds);
        }

        private void TickDeadRespawn(float dt)
        {
            if (!isDead) return;

            if (respawnTimer > 0f)
            {
                respawnTimer = Mathf.Max(0f, respawnTimer - dt);
            }

            if (respawnTimer > 0f) return;

            bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            bool isServerAuth = isNet ? IsServer : true;

            if (isServerAuth)
            {
                if (isBattleArenaEliminated) return;

                if (Worlzz.GameModes.BattleArenaManager.Instance != null && Worlzz.GameModes.BattleArenaManager.Instance.IsArenaActive)
                {
                    if (Worlzz.GameModes.BattleArenaManager.Instance.IsCombatantEliminated(EffectiveRacerId) ||
                        Worlzz.GameModes.BattleArenaManager.Instance.IsMatchFinished)
                    {
                        isBattleArenaEliminated = true;
                        return;
                    }
                }

                CompleteRespawnInternal();
            }
            else
            {
                // Watchdog bảo vệ Client trong trường hợp gói RPC hồi sinh từ Host/Server bị trễ hoặc rớt kết nối
                clientRespawnFallbackElapsed += dt;
                if (clientRespawnFallbackElapsed >= 2.0f)
                {
                    clientRespawnFallbackElapsed = 0f;
                    isDead = false;
                    offlineHealth = maxHealth;
                    EnsureComponents();
                    SetCollidersActive(true);
                    SetRenderersActive(true);
                    RestoreRenderersAlpha();
                    if (carController != null)
                    {
                        carController.ResetPhysics();
                        carController.enabled = true;
                    }
                    OnRespawned?.Invoke();
                }
            }
        }
    }
}
