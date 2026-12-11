using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Worlzz.Car
{
    /// <summary>
    /// Component thu thập input từ người chơi cục bộ (Bàn phím + Tay cầm Gamepad + Cảm ứng Touch UI) và chuyển cho TopDownCarController.
    /// Khi chạy trong Multiplayer NGO, tự động phối hợp với NetworkCarController để tránh đè input và đồng bộ kỹ năng lên Server.
    /// </summary>
    [RequireComponent(typeof(TopDownCarController))]
    public class CarInputHandler : MonoBehaviour
    {
        private TopDownCarController carController;
        private Unity.Netcode.NetworkObject netObject;
        private Worlzz.Network.CarHealthAndCombat carHealth;
        private Worlzz.Network.NetworkCarController networkCar;

        private bool prevGamepadThrottleHeld = false;

        // Virtual Touch / On-Screen Arcade Controls (cập nhật bởi PlayerHUDController mỗi frame nếu Touch Mode bật)
        public static float VirtualSteerX { get; set; }
        public static float VirtualThrottleY { get; set; }
        public static bool VirtualHandbrake { get; set; }
        private static bool pendingVirtualJetTap = false;
        private static bool pendingVirtualN2O = false;
        private static bool pendingVirtualWeapon = false;

        public static void QueueVirtualJetTap() => pendingVirtualJetTap = true;
        public static void QueueVirtualN2O() => pendingVirtualN2O = true;
        public static void QueueVirtualWeaponUse() => pendingVirtualWeapon = true;
        public static bool ConsumeVirtualWeaponUse()
        {
            if (!pendingVirtualWeapon) return false;
            pendingVirtualWeapon = false;
            return true;
        }
        public static void ResetVirtualInputs()
        {
            VirtualSteerX = 0f;
            VirtualThrottleY = 0f;
            VirtualHandbrake = false;
            pendingVirtualJetTap = false;
            pendingVirtualN2O = false;
            pendingVirtualWeapon = false;
        }

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            netObject = GetComponent<Unity.Netcode.NetworkObject>();
            carHealth = GetComponent<Worlzz.Network.CarHealthAndCombat>();
            networkCar = GetComponent<Worlzz.Network.NetworkCarController>();
        }

        private void Update()
        {
            bool isNetworked = netObject != null && netObject.IsSpawned && Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
            // Nếu có Netcode và là xe của người khác thì không nhận input cục bộ
            if (isNetworked && !netObject.IsOwner) return;

            // Nếu xe này là AI bot thì không nhận input bàn phím/tay cầm
            if (TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) return;

            // Nếu xe đang bị tiêu diệt thì khóa input
            if (carHealth != null && carHealth.IsDead)
            {
                if (!isNetworked) carController.SetInput(Vector2.zero, false);
                return;
            }

            // Khóa điều khiển khi đang mở Menu Tạm Dừng (Pause)
            if (Worlzz.UI.PlayerHUDController.Instance != null && Worlzz.UI.PlayerHUDController.Instance.IsPaused)
            {
                if (!isNetworked) carController.SetInput(Vector2.zero, false);
                return;
            }

            bool isCountdown = Worlzz.Race.RaceManager.Instance != null && Worlzz.Race.RaceManager.Instance.CurrentState == Worlzz.Race.MatchState.Countdown;
            bool cannotDrive = Worlzz.Race.RaceManager.Instance != null && !Worlzz.Race.RaceManager.Instance.CanDrive;

            // Khóa hoàn toàn khi chưa vào Countdown (Waiting / Results), nhưng trong Countdown vẫn cho đọc chân ga để kích hoạt Rocket Start!
            if (cannotDrive && !isCountdown)
            {
                if (!isNetworked) carController.SetInput(Vector2.zero, false);
                return;
            }

            ReadCombinedControls(out Vector2 input, out bool handbrake, out bool jetTapPressed, out bool n2oActivatePressed);

            // Trong lúc đếm ngược 3-2-1: Chỉ giữ lại tín hiệu chân ga (Y) cho Rocket Start / Stall, khóa đánh lái và Drift
            if (isCountdown)
            {
                if (!isNetworked)
                {
                    carController.SetInput(new Vector2(0f, Mathf.Max(0f, input.y)), false);
                }
                return;
            }

            // Nếu đang trong môi trường Netcode, NetworkCarController đảm nhận gửi SetInput + SubmitInputServerRpc
            if (!isNetworked)
            {
                carController.SetInput(input, handbrake);
            }

            // Nhấp W / F / Trigger để kích hoạt Tiểu Phun & Double Jet (W-W)
            if (jetTapPressed && carController.IsDoubleJetWindowOpen)
            {
                if (isNetworked && networkCar != null)
                {
                    networkCar.TriggerJetBoostOverNetwork();
                }
                else
                {
                    carController.TriggerJetBoostTap();
                }
            }

            // Bấm E / Ctrl / N / Gamepad Y/RB để bung Bình Khí N2O Đỏ
            if (n2oActivatePressed)
            {
                if (isNetworked && networkCar != null)
                {
                    networkCar.ActivateN2OOverNetwork();
                }
                else
                {
                    carController.ActivateStoredN2O();
                }
            }
        }

        public void ReadCombinedControls(out Vector2 input, out bool handbrake, out bool jetTapPressed, out bool n2oActivatePressed)
        {
            SampleCombinedControls(out input, out handbrake, out jetTapPressed, out n2oActivatePressed, ref prevGamepadThrottleHeld);
        }

        /// <summary>
        /// Thu thập input Bàn phím + Tay cầm + Cảm ứng dùng chung cho Offline và Multiplayer (NetworkCarController).
        /// </summary>
        public static void SampleCombinedControls(out Vector2 input, out bool handbrake, out bool jetTapPressed, out bool n2oActivatePressed, ref bool prevGamepadThrottleHeld, bool consumeTransientTriggers = true)
        {
            input = Vector2.zero;
            handbrake = false;
            jetTapPressed = false;
            n2oActivatePressed = false;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) input.y += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) input.y -= 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) input.x -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) input.x += 1f;

                // Phím Shift dành riêng cho Phanh tay / Drift
                if (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)
                {
                    handbrake = true;
                }

                // Zing Speed: Nhấp W / Mũi tên Lên / F sau khi thoát cua để kích hoạt Tiểu Phun & Double Jet (W-W)
                if (Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame)
                {
                    jetTapPressed = true;
                }

                // Zing Speed: Bấm E / Ctrl / N để bung Bình Khí N2O Đỏ (kết hợp W-W thành CWW / WCW Boost!)
                if (Keyboard.current.leftCtrlKey.wasPressedThisFrame || Keyboard.current.rightCtrlKey.wasPressedThisFrame
                    || Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.nKey.wasPressedThisFrame)
                {
                    n2oActivatePressed = true;
                }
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
                if (Gamepad.current.buttonSouth.isPressed) input.y = 1f; // A/Cross cũng hỗ trợ ga

                if (Gamepad.current.buttonWest.isPressed || Gamepad.current.leftShoulder.isPressed)
                {
                    handbrake = true;
                }

                bool throttleHeldNow = rt > 0.45f || Gamepad.current.buttonSouth.isPressed;
                if (throttleHeldNow && !prevGamepadThrottleHeld)
                {
                    jetTapPressed = true;
                }
                prevGamepadThrottleHeld = throttleHeldNow;

                if (Gamepad.current.buttonNorth.wasPressedThisFrame || Gamepad.current.rightShoulder.wasPressedThisFrame)
                {
                    n2oActivatePressed = true;
                }
            }
            else
            {
                prevGamepadThrottleHeld = false;
            }
#endif
#if !ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
            // Fallback đọc Legacy Input chỉ khi Legacy Input Manager được bật trong Player Settings
            if (input == Vector2.zero && !handbrake && !jetTapPressed && !n2oActivatePressed)
            {
                try
                {
                    float h = Input.GetAxisRaw("Horizontal");
                    float v = Input.GetAxisRaw("Vertical");
                    if (Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f)
                    {
                        input = new Vector2(h, v);
                    }
                    if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    {
                        handbrake = true;
                    }
                    if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.F))
                    {
                        jetTapPressed = true;
                    }
                    if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl)
                        || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.N))
                    {
                        n2oActivatePressed = true;
                    }
                }
                catch { }
            }
#endif
            if (Mathf.Abs(VirtualSteerX) > 0.01f) input.x = Mathf.Clamp(input.x + VirtualSteerX, -1f, 1f);
            if (Mathf.Abs(VirtualThrottleY) > 0.01f) input.y = Mathf.Clamp(input.y + VirtualThrottleY, -1f, 1f);
            if (VirtualHandbrake) handbrake = true;
            if (pendingVirtualJetTap)
            {
                jetTapPressed = true;
                if (consumeTransientTriggers) pendingVirtualJetTap = false;
            }
            if (pendingVirtualN2O)
            {
                n2oActivatePressed = true;
                if (consumeTransientTriggers) pendingVirtualN2O = false;
            }
        }
    }
}
