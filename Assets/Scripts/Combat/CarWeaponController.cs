using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using Worlzz.Car;
using Worlzz.Network;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Worlzz.Combat
{
    /// <summary>
    /// Hệ thống quản lý và kích hoạt vũ khí chiến đấu phong cách Mario Kart:
    /// - Cơ chế quay thưởng Roulette vật phẩm sống động khi cán vỡ hộp quà ItemBox.
    /// - Cho phép bấm [SPACE] dừng sớm vòng quay (Stop Roulette) như Mario Kart nguyên bản.
    /// - Cung cấp 4 loại vật phẩm chiến lược:
    ///   1. Rocket: Tên lửa tầm nhiệt tự động lock-on đối thủ phía trước, gây nổ và xoay mất lái 360°.
    ///   2. OilSlick: Vũng dầu bẫy - Thả sau đuôi hoặc Ném về phía trước (Giữ W + Space).
    ///   3. Nitro: Cú phóng tốc độ cực mạnh kèm âm thanh turbo rực lửa.
    ///   4. Star: Ngôi sao bất tử Mario Kart - Xe phát sáng cầu vồng, tăng tốc, bất tử và húc văng đối thủ.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(TopDownCarController))]
    public class CarWeaponController : NetworkBehaviour
    {
        [Header("Weapon Prefabs (NetworkObject)")]
        [Tooltip("Prefab của Rocket (phải có NetworkObject và HomingRocket).")]
        [SerializeField] private GameObject rocketPrefab;

        [Tooltip("Prefab của bẫy dầu (phải có NetworkObject và OilSlick).")]
        [SerializeField] private GameObject oilSlickPrefab;

        [Header("Nitro Settings")]
        [SerializeField] private float nitroImpulse = 24f;
        [SerializeField] private float nitroSpeedMultiplier = 1.45f;
        [SerializeField] private float nitroDuration = 2.8f;

        [Header("Starman (Mario Kart Super Star) Settings")]
        [SerializeField] private float starDuration = 5.5f;
        [SerializeField] private float starSpeedMultiplier = 1.38f;

        [Header("VFX (Optional)")]
        [SerializeField] private GameObject nitroVfxPrefab;

        [Header("State (Network Synchronized)")]
        [Tooltip("Item hiện tại xe đang giữ, đồng bộ từ Server cho tất cả Client.")]
        public NetworkVariable<ItemType> currentItem = new NetworkVariable<ItemType>(
            ItemType.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private ItemType offlineItem = ItemType.None;
        private TopDownCarController carController;
        private CarHealthAndCombat carHealth;
        private SpriteRenderer[] carRenderers;
        private Color[] originalRendererColors;

        // Trạng thái Roulette phong cách Mario Kart
        public bool IsRollingRoulette { get; private set; } = false;
        public ItemType RoulettePreviewItem { get; private set; } = ItemType.None;
        public bool IsStarmanActive { get; private set; } = false;

        private Coroutine rouletteCoroutine;
        private Coroutine starmanCoroutine;

        // Static events cho PlayerHUDController kết nối mượt mà
        public static event Action<ItemType> OnLocalPlayerItemChanged;
        public static event Action OnLocalPlayerRouletteStarted;
        public static event Action<ItemType> OnLocalPlayerRouletteTick;

        public ItemType CurrentItem => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? currentItem.Value : offlineItem;

        public void EnsureComponents()
        {
            if (carController == null) carController = GetComponent<TopDownCarController>();
            if (carHealth == null) carHealth = GetComponent<CarHealthAndCombat>();
            if (carRenderers == null || carRenderers.Length == 0)
            {
                carRenderers = GetComponentsInChildren<SpriteRenderer>();
                if (carRenderers != null && carRenderers.Length > 0)
                {
                    originalRendererColors = new Color[carRenderers.Length];
                    for (int i = 0; i < carRenderers.Length; i++)
                    {
                        originalRendererColors[i] = carRenderers[i].color;
                    }
                }
            }
        }

        private void Awake()
        {
            EnsureComponents();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            currentItem.OnValueChanged += HandleNetworkItemChanged;
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            currentItem.OnValueChanged -= HandleNetworkItemChanged;
        }

        private void HandleNetworkItemChanged(ItemType previous, ItemType current)
        {
            bool isLocalCar = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsOwner : true;
            if (isLocalCar)
            {
                OnLocalPlayerItemChanged?.Invoke(current);
            }
        }

        private void Update()
        {
            // Chỉ người lái xe cục bộ mới nhận input điều khiển sử dụng vũ khí
            bool isLocalCar = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsOwner : true;
            if (!isLocalCar) return;

            // Bỏ qua nếu là xe AI Bot (AI Bot kích hoạt qua CarAIController)
            if (TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) return;

            // Nếu xe đang bị nổ chờ hồi sinh thì không thể dùng item
            if (carHealth != null && carHealth.IsDead) return;

            // Kiểm tra phím bấm Space / Enter / E / Click chuột
            if (IsActivateItemPressed())
            {
                // Nếu đang quay Roulette, bấm Space sẽ chốt dừng Roulette ngay lập tức (Mario Kart Style)
                if (IsRollingRoulette)
                {
                    StopRouletteEarly();
                    return;
                }

                // Nếu đang có item thì kích hoạt sử dụng
                if (CurrentItem != ItemType.None)
                {
                    bool throwForward = carController != null && carController.ThrottleInput > 0.25f;
                    TriggerUseItem(throwForward);
                }
            }
        }

        public bool IsActivateItemPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                // Chỉ dùng phím Space / Enter cho Vũ khí & Roulette để không xung đột với E/F (N2O & Double Jet) hoặc click chuột UI
                if (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame
                    || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
                    return true;
            }

            if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)
                return true;

            return false;
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        }

        /// <summary>
        /// Kiểm tra xe có thể nhặt ItemBox mới hay không (khi chưa có item và không đang quay roulette).
        /// </summary>
        public bool CanCollectItem()
        {
            return CurrentItem == ItemType.None && !IsRollingRoulette;
        }

        #region Cơ chế 2 chiều nhận diện va chạm hộp quà (ItemBox Trigger Redundancy)
        private void OnTriggerEnter2D(Collider2D other) => CheckItemBoxHit(other);
        private void OnTriggerStay2D(Collider2D other) => CheckItemBoxHit(other);

        private void CheckItemBoxHit(Collider2D other)
        {
            if (!CanCollectItem()) return;

            ItemBoxSpawner box = other.GetComponentInParent<ItemBoxSpawner>();
            if (box != null && box.IsAvailable)
            {
                box.CollectByCar(this);
            }
        }
        #endregion

        #region Vòng quay Roulette vật phẩm (Mario Kart Item Roulette)
        /// <summary>
        /// Kích hoạt chuỗi quay Roulette Mario Kart khi xe đâm vỡ hộp quà.
        /// </summary>
        public void CollectFromItemBox(ItemType fixedItem = ItemType.None)
        {
            if (!CanCollectItem()) return;

            if (rouletteCoroutine != null) StopCoroutine(rouletteCoroutine);
            rouletteCoroutine = StartCoroutine(ItemRouletteRoutine(fixedItem));
        }

        private IEnumerator ItemRouletteRoutine(ItemType fixedItem)
        {
            IsRollingRoulette = true;
            RoulettePreviewItem = ItemType.Rocket;

            bool isLocalCar = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsOwner : true;
            if (isLocalCar)
            {
                OnLocalPlayerRouletteStarted?.Invoke();
            }

            // Mảng các vật phẩm xoay vòng
            ItemType[] rollPool = new ItemType[] { ItemType.Rocket, ItemType.OilSlick, ItemType.Nitro, ItemType.Star };

            float duration = 1.35f;
            float elapsed = 0f;
            float tickInterval = 0.075f;
            int rollIndex = UnityEngine.Random.Range(0, rollPool.Length);

            while (elapsed < duration)
            {
                RoulettePreviewItem = rollPool[rollIndex % rollPool.Length];
                rollIndex++;

                if (isLocalCar)
                {
                    OnLocalPlayerRouletteTick?.Invoke(RoulettePreviewItem);
                    Worlzz.Audio.AudioManager.Instance?.PlayRouletteTick();
                }

                yield return new WaitForSeconds(tickInterval);
                elapsed += tickInterval;
            }

            // Kết thúc vòng quay và trao vật phẩm chính thức
            ItemType finalItem = (fixedItem != ItemType.None) ? fixedItem : CalculateWeightedRandomItem();
            FinishRoulette(finalItem);
        }

        private void StopRouletteEarly()
        {
            if (!IsRollingRoulette) return;

            if (rouletteCoroutine != null) StopCoroutine(rouletteCoroutine);

            // Nhận ngay vật phẩm đang hiển thị ở frame hiện tại
            ItemType chosen = RoulettePreviewItem != ItemType.None ? RoulettePreviewItem : CalculateWeightedRandomItem();
            FinishRoulette(chosen);
        }

        private void FinishRoulette(ItemType finalItem)
        {
            IsRollingRoulette = false;
            RoulettePreviewItem = finalItem;

            GiveItem(finalItem);

            bool isNetworked = (IsSpawned && NetworkManager != null && NetworkManager.IsListening);
            if (isNetworked && !IsServer && IsOwner)
            {
                SetItemServerRpc(finalItem);
            }

            bool isLocalCar = isNetworked ? IsOwner : true;
            if (isLocalCar)
            {
                Worlzz.Audio.AudioManager.Instance?.PlayItemFanfare();
                OnLocalPlayerItemChanged?.Invoke(finalItem);
            }
        }

        [ServerRpc]
        private void SetItemServerRpc(ItemType item)
        {
            if (!IsServer) return;
            currentItem.Value = item;
            Debug.Log($"[Combat] (ServerRpc) Xe [{OwnerClientId}] đã nhận vật phẩm: {item}");
        }

        /// <summary>
        /// Tính toán tỉ lệ rơi vật phẩm thông minh chuẩn Arcade Mario Kart (Rubber-banding Rank Distribution):
        /// - Top 1 (Dẫn đầu): Tuyệt đối KHÔNG ra Rocket vì không có ai phía trước. Nhận Bẫy dầu (Oil Slick) và Nitro phòng thủ.
        /// - Top 2-3 (Bám đuổi gần): Cần Rocket để soán ngôi và Nitro bứt phá.
        /// - Top 4-5 (Giữa đoàn): Chiến trường hỗn chiến cân bằng (Rocket, Nitro, Star).
        /// - Top 6-8 (Đội sổ): Nhận nhiều Super Star và Super Nitro để tạo màn lội ngược dòng ngoạn mục!
        /// </summary>
        private ItemType CalculateWeightedRandomItem()
        {
            int currentRank = 1;
            if (TryGetComponent<Worlzz.Race.RaceProgressTracker>(out var tracker))
            {
                currentRank = tracker.CurrentRank;
            }

            float roll = UnityEngine.Random.value;

            // 1. TOP 1 (Dẫn đầu): 60% Bẫy dầu, 35% Nitro, 5% Ngôi sao, 0% Rocket!
            if (currentRank == 1)
            {
                if (roll < 0.60f) return ItemType.OilSlick;
                if (roll < 0.95f) return ItemType.Nitro;
                return ItemType.Star;
            }
            // 2. TOP 2 - 3 (Bám đuổi xe dẫn đầu): 50% Rocket, 30% Nitro, 15% Bẫy dầu, 5% Star
            else if (currentRank <= 3)
            {
                if (roll < 0.50f) return ItemType.Rocket;
                if (roll < 0.80f) return ItemType.Nitro;
                if (roll < 0.95f) return ItemType.OilSlick;
                return ItemType.Star;
            }
            // 3. TOP 4 - 5 (Giữa đoàn): 35% Rocket, 35% Nitro, 20% Star, 10% Bẫy dầu
            else if (currentRank <= 5)
            {
                if (roll < 0.35f) return ItemType.Rocket;
                if (roll < 0.70f) return ItemType.Nitro;
                if (roll < 0.90f) return ItemType.Star;
                return ItemType.OilSlick;
            }
            // 4. TOP 6 - 8 (Đội sổ): 40% Super Star, 35% Nitro, 25% Rocket, 0% Bẫy dầu
            else
            {
                if (roll < 0.40f) return ItemType.Star;
                if (roll < 0.75f) return ItemType.Nitro;
                return ItemType.Rocket;
            }
        }
        #endregion

        /// <summary>
        /// Cấp vật phẩm trực tiếp cho xe.
        /// </summary>
        public void GiveItem(ItemType item)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                offlineItem = item;
                OnLocalPlayerItemChanged?.Invoke(item);
                Debug.Log($"[Combat] (Offline) Xe đã nhận vật phẩm: {item}");
                return;
            }

            if (!IsServer) return;
            currentItem.Value = item;
            Debug.Log($"[Combat] Xe [{OwnerClientId}] đã nhận vật phẩm: {item}");
        }

        /// <summary>
        /// Kích hoạt sử dụng vật phẩm hiện có.
        /// </summary>
        public void TriggerUseItem(bool? throwForwardOverride = null)
        {
            if (CurrentItem == ItemType.None) return;
            if (carHealth != null && carHealth.IsDead) return;

            bool isBot = TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled;
            bool throwForward = throwForwardOverride.HasValue
                ? throwForwardOverride.Value
                : (!isBot && carController != null && carController.ThrottleInput > 0.25f);

            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                ExecuteUseItem(throwForward);
                return;
            }

            if (IsServer)
            {
                ExecuteUseItem(throwForward);
            }
            else if (IsOwner)
            {
                UseItemServerRpc(throwForward);
            }
        }

        [ServerRpc]
        private void UseItemServerRpc(bool throwForward)
        {
            if (!IsServer || CurrentItem == ItemType.None) return;
            if (carHealth != null && carHealth.IsDead) return;

            ExecuteUseItem(throwForward);
        }

        private void ExecuteUseItem(bool throwForward)
        {
            EnsureComponents();
            ItemType itemToUse = CurrentItem;

            switch (itemToUse)
            {
                case ItemType.Rocket:
                    SpawnRocket();
                    break;

                case ItemType.OilSlick:
                    SpawnOilSlick(throwForward);
                    break;

                case ItemType.Nitro:
                    ActivateNitro();
                    break;

                case ItemType.Star:
                    ActivateStarman();
                    break;
            }

            // Tiêu thụ vật phẩm sau khi sử dụng
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                currentItem.Value = ItemType.None;
            }
            else
            {
                offlineItem = ItemType.None;
                OnLocalPlayerItemChanged?.Invoke(ItemType.None);
            }
        }

        #region Kỹ năng 1: Tên lửa tầm nhiệt (Homing Rocket)
        private void SpawnRocket()
        {
            if (rocketPrefab == null)
            {
                Debug.LogWarning("[CarWeaponController] Chưa gán rocketPrefab trong Inspector!");
                return;
            }

            Vector3 spawnPos = transform.position + (transform.up * 1.8f);
            GameObject rocket = Instantiate(rocketPrefab, spawnPos, transform.rotation);

            ulong launcherId = (carHealth != null)
                ? carHealth.EffectiveRacerId
                : ((IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0UL);

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                NetworkObject netObj = rocket.GetComponent<NetworkObject>();
                if (netObj != null)
                {
                    netObj.Spawn(true);
                }
                PlayRocketLaunchClientRpc(spawnPos);
            }
            else
            {
                Worlzz.Audio.AudioManager.Instance?.PlayRocketLaunch(spawnPos);
            }

            if (rocket.TryGetComponent<HomingRocket>(out var homingRocket))
            {
                homingRocket.Initialize(launcherId, gameObject);
            }
        }

        [ClientRpc]
        private void PlayRocketLaunchClientRpc(Vector3 pos)
        {
            Worlzz.Audio.AudioManager.Instance?.PlayRocketLaunch(pos);
        }
        #endregion

        #region Kỹ năng 2: Vũng dầu bẫy (Oil Slick / Banana Peel)
        private void SpawnOilSlick(bool throwForward)
        {
            if (oilSlickPrefab == null)
            {
                Debug.LogWarning("[CarWeaponController] Chưa gán oilSlickPrefab trong Inspector!");
                return;
            }

            Vector3 spawnPos = throwForward
                ? transform.position + (transform.up * 3.5f)
                : transform.position - (transform.up * 1.8f);

            GameObject oil = Instantiate(oilSlickPrefab, spawnPos, transform.rotation);

            ulong dropperId = (carHealth != null)
                ? carHealth.EffectiveRacerId
                : ((IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0UL);

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                NetworkObject netObj = oil.GetComponent<NetworkObject>();
                if (netObj != null)
                {
                    netObj.Spawn(true);
                }
            }

            if (oil.TryGetComponent<OilSlick>(out var slick))
            {
                slick.Initialize(dropperId);
            }
        }
        #endregion

        #region Kỹ năng 3: Nitro tăng tốc (Mushroom Boost)
        private void ActivateNitro()
        {
            if (carController != null)
            {
                carController.ApplyNitro(nitroImpulse, nitroSpeedMultiplier, nitroDuration);
            }

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                PlayNitroClientRpc(transform.position);
            }
            else
            {
                Worlzz.Audio.AudioManager.Instance?.PlayNitro(transform.position);
            }
        }

        [ClientRpc]
        private void PlayNitroClientRpc(Vector3 pos)
        {
            if (nitroVfxPrefab != null)
            {
                Instantiate(nitroVfxPrefab, pos, transform.rotation, transform);
            }

            Worlzz.Audio.AudioManager.Instance?.PlayNitro(pos);

            // Trên Client: kích hoạt trạng thái Nitro để hiển thị HUD Banner và hiệu ứng tốc độ
            if (!IsServer && carController != null)
            {
                carController.ApplyNitro(nitroImpulse, nitroSpeedMultiplier, nitroDuration);
            }
        }
        #endregion

        #region Kỹ năng 4: Ngôi sao bất tử Mario Kart (Super Star / Starman Power)
        private void ActivateStarman()
        {
            if (starmanCoroutine != null) StopCoroutine(starmanCoroutine);
            starmanCoroutine = StartCoroutine(StarmanRoutine(starDuration));

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                PlayStarmanClientRpc(transform.position);
            }
            else
            {
                Worlzz.Audio.AudioManager.Instance?.PlayStarman(transform.position);
            }
        }

        [ClientRpc]
        private void PlayStarmanClientRpc(Vector3 pos)
        {
            Worlzz.Audio.AudioManager.Instance?.PlayStarman(pos);

            // Trên Client: kích hoạt hiệu ứng cầu vồng và âm thanh Starman
            if (!IsServer)
            {
                if (starmanCoroutine != null) StopCoroutine(starmanCoroutine);
                starmanCoroutine = StartCoroutine(StarmanRoutine(starDuration));
            }
        }

        private IEnumerator StarmanRoutine(float duration)
        {
            IsStarmanActive = true;
            EnsureComponents();

            // 1. Tăng tốc độ tối đa và độ nhạy bứt tốc
            if (carController != null)
            {
                carController.ApplyNitro(8f, starSpeedMultiplier, duration);
            }

            // 2. Kích hoạt bất tử toàn diện (không mất máu khi va chạm/dính tên lửa/vũng dầu)
            if (carHealth != null)
            {
                carHealth.StartInvulnerability(duration);
            }

            // 3. Hiệu ứng đổi màu cầu vồng (Rainbow Flash) rực rỡ như Mario Kart Starman
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float hue = Mathf.Repeat(elapsed * 4.5f, 1f);
                Color rainbowColor = Color.HSVToRGB(hue, 0.9f, 1f);

                if (carRenderers != null)
                {
                    for (int i = 0; i < carRenderers.Length; i++)
                    {
                        if (carRenderers[i] != null) carRenderers[i].color = rainbowColor;
                    }
                }
                yield return null;
            }

            // Khôi phục màu xe ban đầu
            if (carRenderers != null && originalRendererColors != null)
            {
                for (int i = 0; i < carRenderers.Length && i < originalRendererColors.Length; i++)
                {
                    if (carRenderers[i] != null) carRenderers[i].color = originalRendererColors[i];
                }
            }

            IsStarmanActive = false;
        }

        /// <summary>
        /// Cơ chế húc xe đối thủ khi đang dùng Ngôi Sao Bất Tử (Starman Ramming):
        /// Bất kỳ xe nào va chạm sẽ bị hất văng và xoay tít 360 độ!
        /// </summary>
        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!IsStarmanActive) return;

            TopDownCarController rivalCar = collision.collider.GetComponentInParent<TopDownCarController>();
            if (rivalCar != null && rivalCar != carController)
            {
                rivalCar.ApplySpinOut(1.6f);

                if (rivalCar.TryGetComponent<CarHealthAndCombat>(out var rivalHealth))
                {
                    ulong myId = (carHealth != null)
                        ? carHealth.EffectiveRacerId
                        : ((IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0UL);
                    rivalHealth.TakeDamage(35, myId);
                }

                Worlzz.Audio.AudioManager.Instance?.PlayCrash(collision.contacts[0].point, 15f);
            }
        }
        #endregion
    }
}
