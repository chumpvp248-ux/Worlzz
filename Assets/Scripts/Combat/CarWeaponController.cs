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
    /// Quản lý túi vũ khí của xe, kích hoạt item khi bấm Space
    /// và sinh (Spawn) tên lửa, bẫy dầu hoặc kích hoạt Nitro trên Server.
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
        [SerializeField] private float nitroImpulse = 20f;
        [SerializeField] private float nitroSpeedMultiplier = 1.35f;
        [SerializeField] private float nitroDuration = 2.5f;

        [Header("VFX (Optional)")]
        [SerializeField] private GameObject nitroVfxPrefab;

        [Header("State")]
        [Tooltip("Item hiện tại xe đang giữ, đồng bộ từ Server cho tất cả Client.")]
        public NetworkVariable<ItemType> currentItem = new NetworkVariable<ItemType>(
            ItemType.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private ItemType offlineItem = ItemType.None;
        private TopDownCarController carController;
        private CarHealthAndCombat carHealth;

        public ItemType CurrentItem => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? currentItem.Value : offlineItem;

        public void EnsureComponents()
        {
            if (carController == null) carController = GetComponent<TopDownCarController>();
            if (carHealth == null) carHealth = GetComponent<CarHealthAndCombat>();
        }

        private void Awake()
        {
            EnsureComponents();
        }

        private void Update()
        {
            // Chỉ người lái xe cục bộ mới nhận input kích hoạt vũ khí
            bool isLocalCar = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsOwner : true;
            if (!isLocalCar) return;

            // Bỏ qua nếu là xe AI Bot (AI Bot kích hoạt qua CarAIController)
            if (TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) return;

            // Nếu xe đang bị nổ chờ hồi sinh thì không thể dùng item
            if (carHealth != null && carHealth.IsDead) return;

            // Nếu đang có item và người chơi nhấn phím Space
            if (CurrentItem != ItemType.None && IsActivateItemPressed())
            {
                TriggerUseItem();
            }
        }

        private bool IsActivateItemPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame
                    || Keyboard.current.numpadEnterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame
                    || Keyboard.current.fKey.wasPressedThisFrame)
                    return true;
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return true;

            return false;
#else
            return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.F) || Input.GetMouseButtonDown(0);
#endif
        }

        /// <summary>
        /// Được gọi từ ItemBoxSpawner khi xe cán qua hộp quà.
        /// </summary>
        public void GiveItem(ItemType item)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                offlineItem = item;
                Debug.Log($"[Combat] (Offline) Xe đã nhận vật phẩm: {item}");
                return;
            }

            if (!IsServer) return;
            currentItem.Value = item;
            Debug.Log($"[Combat] Xe [{OwnerClientId}] đã nhận vật phẩm: {item}");
        }

        /// <summary>
        /// Cho phép AI Bot hoặc trigger bên ngoài kích hoạt sử dụng vật phẩm hiện có.
        /// </summary>
        public void TriggerUseItem()
        {
            if (CurrentItem == ItemType.None) return;
            if (carHealth != null && carHealth.IsDead) return;

            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                ExecuteUseItem();
                return;
            }

            if (IsServer)
            {
                ExecuteUseItem();
            }
            else if (IsOwner)
            {
                UseItemServerRpc();
            }
        }

        /// <summary>
        /// Client gửi yêu cầu kích hoạt vật phẩm lên Server qua ServerRpc.
        /// </summary>
        [ServerRpc]
        private void UseItemServerRpc()
        {
            if (!IsServer || CurrentItem == ItemType.None) return;
            if (carHealth != null && carHealth.IsDead) return;

            ExecuteUseItem();
        }

        private void ExecuteUseItem()
        {
            EnsureComponents();
            ItemType itemToUse = CurrentItem;

            switch (itemToUse)
            {
                case ItemType.Rocket:
                    SpawnRocket();
                    break;

                case ItemType.OilSlick:
                    SpawnOilSlick();
                    break;

                case ItemType.Nitro:
                    ActivateNitro();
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
            }
        }

        private void SpawnRocket()
        {
            if (rocketPrefab == null)
            {
                Debug.LogWarning("[CarWeaponController] Chưa gán rocketPrefab trong Inspector!");
                return;
            }

            // Sinh tên lửa phía trước mũi xe
            Vector3 spawnPos = transform.position + (transform.up * 1.6f);
            GameObject rocket = Instantiate(rocketPrefab, spawnPos, transform.rotation);

            ulong launcherId = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0;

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
                homingRocket.Initialize(launcherId);
            }
        }

        [ClientRpc]
        private void PlayRocketLaunchClientRpc(Vector3 pos)
        {
            Worlzz.Audio.AudioManager.Instance?.PlayRocketLaunch(pos);
        }

        private void SpawnOilSlick()
        {
            if (oilSlickPrefab == null)
            {
                Debug.LogWarning("[CarWeaponController] Chưa gán oilSlickPrefab trong Inspector!");
                return;
            }

            // Thả vũng dầu ngay sau đuôi xe
            Vector3 spawnPos = transform.position - (transform.up * 1.6f);
            GameObject oil = Instantiate(oilSlickPrefab, spawnPos, transform.rotation);

            ulong dropperId = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0;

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
        }

        #region HUD Hiển Thị Vật Phẩm Cầm Tay
        [Header("Debug IMGUI Overlay")]
        [SerializeField] private bool showDebugGUI = false;

        private void OnGUI()
        {
            if (!showDebugGUI) return;

            bool isLocalCar = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsOwner : true;
            if (!isLocalCar) return;

            if (carHealth != null && carHealth.IsDead) return;

            // Khung hiển thị HUD góc dưới bên phải
            float boxWidth = 230f;
            float boxHeight = 70f;
            float x = Screen.width - boxWidth - 25f;
            float y = Screen.height - boxHeight - 25f;

            GUI.Box(new Rect(x, y, boxWidth, boxHeight), string.Empty);
            GUILayout.BeginArea(new Rect(x + 10, y + 8, boxWidth - 20, boxHeight - 16));

            GUILayout.Label("<size=12><b>TÚI VŨ KHÍ:</b></size>");

            ItemType current = CurrentItem;
            if (current == ItemType.None)
            {
                GUI.color = Color.gray;
                GUILayout.Label("<i>(Trống - Hãy nhặt Hộp Quà)</i>");
                GUI.color = Color.white;
            }
            else
            {
                string itemName = current switch
                {
                    ItemType.Rocket => "🚀 TÊN LỬA TẦM NHIỆT",
                    ItemType.OilSlick => "🛢️ VŨNG DẦU BẪY",
                    ItemType.Nitro => "⚡ NITRO TĂNG TỐC",
                    _ => current.ToString()
                };

                GUI.color = Color.cyan;
                GUILayout.Label($"<b>{itemName}</b>");
                GUI.color = Color.yellow;
                GUILayout.Label("<size=11>Bấm [SPACE] để kích hoạt!</size>");
                GUI.color = Color.white;
            }

            GUILayout.EndArea();
        }
        #endregion
    }
}
