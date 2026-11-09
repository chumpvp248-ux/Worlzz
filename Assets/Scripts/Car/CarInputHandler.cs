using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Worlzz.Car
{
    /// <summary>
    /// Component thu thập input từ người chơi cục bộ và chuyển cho TopDownCarController.
    /// Hỗ trợ cả New Input System và Legacy Input Manager để test nhanh độc lập.
    /// Khi tích hợp Netcode, script này sẽ chỉ gửi input cho Local Player (IsOwner).
    /// </summary>
    [RequireComponent(typeof(TopDownCarController))]
    public class CarInputHandler : MonoBehaviour
    {
        private TopDownCarController carController;
        private Unity.Netcode.NetworkObject netObject;
        private Worlzz.Network.CarHealthAndCombat carHealth;

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            netObject = GetComponent<Unity.Netcode.NetworkObject>();
            carHealth = GetComponent<Worlzz.Network.CarHealthAndCombat>();
        }

        private void Update()
        {
            // Nếu có Netcode và là xe của người khác thì không nhận input cục bộ
            if (netObject != null && netObject.IsSpawned && !netObject.IsOwner) return;

            // Nếu xe này là AI bot thì không nhận input bàn phím/tay cầm
            if (TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) return;

            // Nếu xe đang bị tiêu diệt thì khóa input
            if (carHealth != null && carHealth.IsDead)
            {
                carController.SetInput(Vector2.zero, false);
                return;
            }

            // Khóa điều khiển khi đang mở Menu Tạm Dừng (Pause)
            if (Worlzz.UI.PlayerHUDController.Instance != null && Worlzz.UI.PlayerHUDController.Instance.IsPaused)
            {
                carController.SetInput(Vector2.zero, false);
                return;
            }

            // Khóa điều khiển khi đang đếm ngược 3-2-1 hoặc kết thúc trận
            if (Worlzz.Race.RaceManager.Instance != null && !Worlzz.Race.RaceManager.Instance.CanDrive)
            {
                carController.SetInput(Vector2.zero, false);
                return;
            }

            Vector2 input = Vector2.zero;
            bool handbrake = false;
            bool jetTapPressed = false;
            bool n2oActivatePressed = false;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) input.y += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) input.y -= 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) input.x -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) input.x += 1f;

                // Phím Shift dành cho Phanh tay / Drift
                if (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)
                {
                    handbrake = true;
                }

                // Zing Speed: Nhấp W / Mũi tên Lên / F sau khi thoát cua để kích hoạt Tiểu Phun & Double Jet (W-W)
                if (Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame)
                {
                    jetTapPressed = true;
                }

                // Zing Speed: Bấm Ctrl / E / N để bung Bình Khí N2O Đỏ (kết hợp W-W thành CWW / WCW Boost!)
                if (Keyboard.current.leftCtrlKey.wasPressedThisFrame || Keyboard.current.rightCtrlKey.wasPressedThisFrame
                    || Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.nKey.wasPressedThisFrame)
                {
                    n2oActivatePressed = true;
                }
            }
#endif
            // Fallback đọc Legacy Input nếu InputSystem chưa nhận phím (khi Game View chưa bấm lấy focus)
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

            carController.SetInput(input, handbrake);

            if (jetTapPressed && carController.IsDoubleJetWindowOpen)
            {
                carController.TriggerJetBoostTap();
            }

            if (n2oActivatePressed)
            {
                carController.ActivateStoredN2O();
            }
        }
    }
}
