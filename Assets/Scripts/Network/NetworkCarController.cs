using Unity.Netcode;
using UnityEngine;
using Worlzz.Car;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Worlzz.Network
{
    /// <summary>
    /// Điều khiển xe trong môi trường Multiplayer Netcode for GameObjects (NGO).
    /// - Client (Owner): Nhận input bàn phím/tay cầm và gửi lên Server qua ServerRpc.
    /// - Server: Nhận input, thực thi vật lý trên Rigidbody2D (Server-Authoritative).
    /// - Vị trí & góc xoay được NetworkTransform đồng bộ mượt mà tới tất cả người chơi.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(TopDownCarController))]
    [RequireComponent(typeof(Rigidbody2D))]
    public class NetworkCarController : NetworkBehaviour
    {
        [Header("References")]
        [SerializeField] private TopDownCarController carController;
        [SerializeField] private Rigidbody2D rb;

        [Header("Network Input Settings")]
        [Tooltip("Tần suất gửi input định kỳ lên Server (giây). 0.033s = ~30Hz")]
        [SerializeField] private float inputSendRate = 0.033f;

        // Trạng thái input nội bộ
        private Vector2 lastSentInput;
        private bool lastSentHandbrake;
        private float lastSendTime;

        private void Awake()
        {
            if (carController == null) carController = GetComponent<TopDownCarController>();
            if (rb == null) rb = GetComponent<Rigidbody2D>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            // Cơ chế Server-Authoritative Physics:
            // Chỉ Server mới tính toán mô phỏng vật lý và di chuyển xe bằng Rigidbody2D.
            // Các Client khác sẽ nhận toạ độ được đồng bộ từ NetworkTransform.
            if (IsServer)
            {
                carController.enabled = true;
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.simulated = true;
            }
            else
            {
                // Trên Client: Giữ carController.enabled = true để tính observedVelocity và xoay bánh xe trực quan,
                // nhưng tắt mô phỏng vật lý để NetworkTransform nội suy toạ độ mượt mà từ Server
                carController.enabled = true;
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.simulated = false;
            }
        }

        private void Update()
        {
            // Chỉ người chơi sở hữu xe (Owner) mới được đọc input cục bộ để lái
            if (!IsSpawned || !IsOwner) return;

            // Nếu xe này là AI Bot thì không nhận input người chơi
            if (TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) return;
            if (TryGetComponent<CarInputHandler>(out var inputHandler) && !inputHandler.enabled) return;

            // Nếu xe đang bị nổ/chết chờ hồi sinh thì không nhận input
            if (TryGetComponent<CarHealthAndCombat>(out var health) && health.IsDead)
            {
                return;
            }

            // Khóa điều khiển xe khi trận đấu kết thúc hoặc chờ; trong Countdown cho phép giữ chân ga (Rocket Start)
            bool isCountdown = Worlzz.Race.RaceManager.Instance != null && Worlzz.Race.RaceManager.Instance.CurrentState == Worlzz.Race.MatchState.Countdown;
            bool cannotDrive = Worlzz.Race.RaceManager.Instance != null && !Worlzz.Race.RaceManager.Instance.CanDrive;
            if (cannotDrive && !isCountdown)
            {
                return;
            }

            Vector2 input = ReadLocalInput();
            bool handbrake = ReadLocalHandbrake();

            if (isCountdown)
            {
                input = new Vector2(0f, Mathf.Max(0f, input.y));
                handbrake = false;
            }

            // Kiểm tra xem input có thay đổi hoặc đã đến kỳ heartbeat gửi định kỳ
            bool inputChanged = Vector2.Distance(input, lastSentInput) > 0.01f || (handbrake != lastSentHandbrake);
            bool timeToHeartbeat = (Time.time - lastSendTime) >= inputSendRate;

            if (inputChanged || timeToHeartbeat)
            {
                lastSentInput = input;
                lastSentHandbrake = handbrake;
                lastSendTime = Time.time;

                // Áp dụng ngay trên máy cục bộ để góc bánh xe và hiệu ứng phản hồi tức thì với 0ms độ trễ
                if (carController != null)
                {
                    carController.SetInput(input, handbrake);
                }

                // Nếu là Client: gửi input lên Server qua RPC không tin cậy (Unreliable) để giảm lag
                if (!IsServer)
                {
                    SubmitInputServerRpc(input, handbrake);
                }
            }
        }

        public void TriggerJetBoostOverNetwork()
        {
            if (IsServer)
            {
                if (carController != null && carController.TriggerJetBoostTap())
                {
                    NotifyJetBoostClientRpc(carController.ActiveZingTechniqueName);
                }
            }
            else if (IsOwner)
            {
                TriggerJetBoostServerRpc();
            }
        }

        public void ActivateN2OOverNetwork()
        {
            if (IsServer)
            {
                if (carController != null && carController.ActivateStoredN2O())
                {
                    NotifyN2OActivatedClientRpc(carController.ActiveZingTechniqueName);
                }
            }
            else if (IsOwner)
            {
                ActivateN2OServerRpc();
            }
        }

        [ServerRpc]
        private void TriggerJetBoostServerRpc()
        {
            if (!IsServer || carController == null) return;
            if (carController.TriggerJetBoostTap())
            {
                NotifyJetBoostClientRpc(carController.ActiveZingTechniqueName);
            }
        }

        [ClientRpc]
        private void NotifyJetBoostClientRpc(string techniqueName)
        {
            if (IsServer) return;
            if (carController != null)
            {
                if (!carController.TriggerJetBoostTap() && !string.IsNullOrEmpty(techniqueName))
                {
                    carController.ShowZingTechniquePopup(techniqueName, 1.8f);
                }
            }
        }

        [ServerRpc]
        private void ActivateN2OServerRpc()
        {
            if (!IsServer || carController == null) return;
            if (carController.ActivateStoredN2O())
            {
                NotifyN2OActivatedClientRpc(carController.ActiveZingTechniqueName);
            }
        }

        [ClientRpc]
        private void NotifyN2OActivatedClientRpc(string techniqueName)
        {
            if (IsServer) return;
            if (carController != null)
            {
                if (!carController.ActivateStoredN2O() && !string.IsNullOrEmpty(techniqueName))
                {
                    carController.ShowZingTechniquePopup(techniqueName, 1.8f);
                }
            }
        }

        /// <summary>
        /// ServerRpc nhận input từ Client sở hữu xe và áp dụng lên Server Physics.
        /// Sử dụng RpcDelivery.Unreliable để tránh nghẽn hàng đợi TCP khi đường truyền chập chờn.
        /// </summary>
        [ServerRpc(Delivery = RpcDelivery.Unreliable)]
        private void SubmitInputServerRpc(Vector2 input, bool handbrake)
        {
            if (carController != null)
            {
                carController.SetInput(input, handbrake);
            }
        }

        private Vector2 ReadLocalInput()
        {
            Vector2 input = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) input.y += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) input.y -= 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) input.x -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) input.x += 1f;
            }

            if (Gamepad.current != null)
            {
                Vector2 stick = Gamepad.current.leftStick.ReadValue();
                if (Mathf.Abs(stick.x) > 0.12f) input.x = Mathf.Clamp(input.x + stick.x, -1f, 1f);
                if (Mathf.Abs(stick.y) > 0.12f) input.y = Mathf.Clamp(input.y + stick.y, -1f, 1f);

                float rt = Gamepad.current.rightTrigger.ReadValue();
                float lt = Gamepad.current.leftTrigger.ReadValue();
                if (rt > 0.1f) input.y = Mathf.Clamp(input.y + rt, -1f, 1f);
                if (lt > 0.1f) input.y = Mathf.Clamp(input.y - lt, -1f, 1f);
                if (Gamepad.current.buttonSouth.isPressed) input.y = 1f;
            }
#endif
            if (input == Vector2.zero)
            {
                try
                {
                    float h = Input.GetAxisRaw("Horizontal");
                    float v = Input.GetAxisRaw("Vertical");
                    if (Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f)
                    {
                        input = new Vector2(h, v);
                    }
                }
                catch { }
            }

            return input;
        }

        private bool ReadLocalHandbrake()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                // Dành riêng phím Shift cho Phanh tay / Drift; phím Ctrl & E cho N2O; phím Space cho Vũ khí
                if (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)
                    return true;
            }

            if (Gamepad.current != null)
            {
                if (Gamepad.current.buttonWest.isPressed || Gamepad.current.leftShoulder.isPressed)
                    return true;
            }
#endif
            try
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    return true;
            }
            catch { }

            return false;
        }
    }
}
