using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.Settings;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Worlzz.UI
{
    /// <summary>
    /// Giao diện Menu Cài đặt (Settings UI) dùng chung cho cả Main Menu và In-game Pause Menu:
    /// - Tab 1 (Audio): Điều chỉnh Sliders Master, Music, SFX với nhãn hiển thị % trực quan.
    /// - Tab 2 (Display): Dropdown độ phân giải, Toggle Toàn màn hình, Toggle V-Sync, Chất lượng đồ hoạ.
    /// - Tab 3 (Controls): Bảng hướng dẫn phím chi tiết (Bàn phím & Tay cầm Gamepad), hiển thị trạng thái kết nối Gamepad thời gian thực.
    /// - Nút Áp dụng (Apply/Save), Mặc định (Reset Defaults), Đóng (Close).
    /// </summary>
    public class SettingsMenuUI : MonoBehaviour
    {
        public static SettingsMenuUI Instance { get; private set; }

        [Header("Root Panel")]
        [Tooltip("Panel cha chứa toàn bộ UI Cài đặt để bật/tắt.")]
        [SerializeField] private GameObject settingsPanel;

        [Header("Tab Buttons")]
        [SerializeField] private Button audioTabBtn;
        [SerializeField] private Button displayTabBtn;
        [SerializeField] private Button controlsTabBtn;

        [Header("Tab Panels")]
        [SerializeField] private GameObject audioPanel;
        [SerializeField] private GameObject displayPanel;
        [SerializeField] private GameObject controlsPanel;

        [Header("Tab Visual Indicator Colors")]
        [SerializeField] private Color activeTabColor = new Color(0.2f, 0.8f, 1f, 1f);
        [SerializeField] private Color inactiveTabColor = new Color(0.6f, 0.6f, 0.6f, 0.8f);

        [Header("1. Audio Controls")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private TextMeshProUGUI masterValueText;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private TextMeshProUGUI musicValueText;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private TextMeshProUGUI sfxValueText;

        [Header("2. Display Controls")]
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Toggle vSyncToggle;
        [SerializeField] private TMP_Dropdown qualityDropdown;

        [Header("3. Gamepad & Controls Status")]
        [Tooltip("Nhãn hiển thị trạng thái kết nối tay cầm theo thời gian thực.")]
        [SerializeField] private TextMeshProUGUI gamepadStatusText;
        [SerializeField] private Image gamepadStatusIcon;
        [SerializeField] private Color gamepadConnectedColor = new Color(0.2f, 1f, 0.4f, 1f);
        [SerializeField] private Color keyboardActiveColor = new Color(0.9f, 0.9f, 0.3f, 1f);

        [Header("Action Buttons")]
        [SerializeField] private Button applyButton;
        [SerializeField] private Button resetDefaultsButton;
        [SerializeField] private Button closeButton;

        [Header("Feedback Toast (Optional)")]
        [SerializeField] private TextMeshProUGUI feedbackToastText;

        private Button touchModeButton;
        private TextMeshProUGUI touchModeLabel;
        private float feedbackTimer = 0f;
        private float lastGamepadCheckTime = 0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            InitializeUIEvents();
        }

        private void Start()
        {
            // Đồng bộ UI với giá trị đã lưu
            RefreshUIFromSettings();
            SwitchToTab(0); // Mặc định mở Tab Audio

            if (feedbackToastText != null)
            {
                feedbackToastText.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            // Cho phép đóng/mở nhanh bằng phím Escape
            if (IsEscapePressed())
            {
                Toggle();
            }

            // Kiểm tra trạng thái cắm/rút tay cầm định kỳ mỗi 0.5s
            if (IsOpen() && Time.unscaledTime >= lastGamepadCheckTime + 0.5f)
            {
                lastGamepadCheckTime = Time.unscaledTime;
                UpdateGamepadStatus();
            }

            // Xử lý thông báo lưu thành công biến mất sau 2s
            if (feedbackTimer > 0f)
            {
                feedbackTimer -= Time.unscaledDeltaTime;
                if (feedbackTimer <= 0f && feedbackToastText != null)
                {
                    feedbackToastText.gameObject.SetActive(false);
                }
            }
        }

        private bool IsEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        #region UI Event Binding
        private void InitializeUIEvents()
        {
            // 1. Tab Navigation
            if (audioTabBtn != null) audioTabBtn.onClick.AddListener(() => SwitchToTab(0));
            if (displayTabBtn != null) displayTabBtn.onClick.AddListener(() => SwitchToTab(1));
            if (controlsTabBtn != null) controlsTabBtn.onClick.AddListener(() => SwitchToTab(2));

            // 2. Audio Sliders
            if (masterSlider != null)
            {
                masterSlider.onValueChanged.AddListener(OnMasterSliderChanged);
            }
            if (musicSlider != null)
            {
                musicSlider.onValueChanged.AddListener(OnMusicSliderChanged);
            }
            if (sfxSlider != null)
            {
                sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
            }

            // 3. Display Elements
            if (resolutionDropdown != null)
            {
                resolutionDropdown.onValueChanged.AddListener(OnResolutionDropdownChanged);
            }
            if (fullscreenToggle != null)
            {
                fullscreenToggle.onValueChanged.AddListener(OnFullscreenToggleChanged);
            }
            if (vSyncToggle != null)
            {
                vSyncToggle.onValueChanged.AddListener(OnVSyncToggleChanged);
            }
            if (qualityDropdown != null)
            {
                qualityDropdown.onValueChanged.AddListener(OnQualityDropdownChanged);
            }

            // 4. Action Buttons
            if (applyButton != null) applyButton.onClick.AddListener(OnApplyClicked);
            if (resetDefaultsButton != null) resetDefaultsButton.onClick.AddListener(OnResetDefaultsClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);

            EnsureTouchControlToggleUI();
        }

        private void EnsureTouchControlToggleUI()
        {
            if (controlsPanel == null || touchModeButton != null) return;
            Transform deviceCard = controlsPanel.transform.Find("GamepadStatusCard");
            if (deviceCard == null) return;

            Transform existingBtn = deviceCard.Find("TouchModeToggleBtn");
            if (existingBtn != null)
            {
                touchModeButton = existingBtn.GetComponent<Button>();
                touchModeLabel = touchModeButton != null ? touchModeButton.GetComponentInChildren<TextMeshProUGUI>() : null;
            }
            else
            {
                if (gamepadStatusText != null)
                {
                    var grt = gamepadStatusText.rectTransform;
                    grt.anchoredPosition = new Vector2(-110f, 0f);
                    grt.sizeDelta = new Vector2(465f, 48f);
                }
                TMP_FontAsset font = gamepadStatusText != null ? gamepadStatusText.font : ModernUITheme.ResolveFont(controlsPanel.transform);
                touchModeButton = ModernUITheme.CreateModernButton(deviceCard, "TouchModeToggleBtn",
                    "CẢM ỨNG: TỰ ĐỘNG", new Vector2(268f, 0f), new Vector2(252f, 42f), ModernUITheme.AccentCyan, font, 13f, false, true);
                touchModeLabel = touchModeButton.GetComponentInChildren<TextMeshProUGUI>();
            }

            if (touchModeButton != null)
            {
                touchModeButton.onClick.RemoveAllListeners();
                touchModeButton.onClick.AddListener(OnCycleTouchModeClicked);
            }
            UpdateTouchModeButtonLabel();
        }

        private void OnCycleTouchModeClicked()
        {
            var mgr = GameSettingsManager.Instance;
            if (mgr == null) return;
            TouchControlMode next = (TouchControlMode)(((int)mgr.TouchMode + 1) % 3);
            mgr.SetTouchControlMode(next);
            UpdateTouchModeButtonLabel();
            ShowFeedbackToast($"Điều khiển cảm ứng: {GetTouchModeLabel(next)}");
        }

        private void UpdateTouchModeButtonLabel()
        {
            if (touchModeLabel == null) return;
            TouchControlMode mode = GameSettingsManager.Instance != null ? GameSettingsManager.Instance.TouchMode : TouchControlMode.Auto;
            touchModeLabel.text = $"CẢM ỨNG: {GetTouchModeLabel(mode)}";
        }

        private static string GetTouchModeLabel(TouchControlMode mode) => mode switch
        {
            TouchControlMode.AlwaysOn => "LUÔN BẬT",
            TouchControlMode.Off => "TẮT",
            _ => "TỰ ĐỘNG"
        };

        /// <summary>
        /// Chuyển đổi giữa 3 Tab: 0 = Audio, 1 = Display, 2 = Controls.
        /// </summary>
        public void SwitchToTab(int tabIndex)
        {
            if (audioPanel != null) audioPanel.SetActive(tabIndex == 0);
            if (displayPanel != null) displayPanel.SetActive(tabIndex == 1);
            if (controlsPanel != null) controlsPanel.SetActive(tabIndex == 2);

            // Cập nhật màu nút Tab
            SetTabButtonVisual(audioTabBtn, tabIndex == 0);
            SetTabButtonVisual(displayTabBtn, tabIndex == 1);
            SetTabButtonVisual(controlsTabBtn, tabIndex == 2);

            if (tabIndex == 2)
            {
                UpdateGamepadStatus();
            }
        }

        private void SetTabButtonVisual(Button btn, bool isActive)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = isActive
                    ? new Color(0.08f, 0.42f, 0.62f, 0.98f)
                    : new Color(0.07f, 0.10f, 0.18f, 0.45f);
            }

            ModernUITheme.SetGlassBorderColor(btn.gameObject, isActive
                ? ModernUITheme.AccentCyan
                : new Color(0f, 0f, 0f, 0f));

            TextMeshProUGUI txt = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (txt != null)
            {
                txt.color = isActive ? Color.white : ModernUITheme.TextSecondary;
            }
        }
        #endregion

        #region Refresh UI Values
        /// <summary>
        /// Đọc các thông số hiện tại từ GameSettingsManager và hiển thị lên UI.
        /// </summary>
        public void RefreshUIFromSettings()
        {
            var mgr = GameSettingsManager.Instance;
            if (mgr == null)
            {
                if (resolutionDropdown != null && resolutionDropdown.options.Count == 0)
                {
                    resolutionDropdown.AddOptions(new List<string> { "1920 x 1080", "1600 x 900", "1280 x 720" });
                    resolutionDropdown.SetValueWithoutNotify(0);
                    resolutionDropdown.RefreshShownValue();
                }
                if (qualityDropdown != null)
                {
                    qualityDropdown.ClearOptions();
                    qualityDropdown.AddOptions(new List<string>(QualitySettings.names));
                    qualityDropdown.SetValueWithoutNotify(Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Mathf.Max(0, QualitySettings.names.Length - 1)));
                    qualityDropdown.RefreshShownValue();
                }
                UpdateGamepadStatus();
                return;
            }

            // 1. Audio Sliders
            if (masterSlider != null)
            {
                masterSlider.SetValueWithoutNotify(mgr.MasterVolume);
                UpdateVolumeLabel(masterValueText, mgr.MasterVolume);
            }
            if (musicSlider != null)
            {
                musicSlider.SetValueWithoutNotify(mgr.MusicVolume);
                UpdateVolumeLabel(musicValueText, mgr.MusicVolume);
            }
            if (sfxSlider != null)
            {
                sfxSlider.SetValueWithoutNotify(mgr.SFXVolume);
                UpdateVolumeLabel(sfxValueText, mgr.SFXVolume);
            }

            // 2. Resolutions Dropdown
            if (resolutionDropdown != null)
            {
                resolutionDropdown.ClearOptions();
                List<string> options = new List<string>();

                for (int i = 0; i < mgr.FilteredResolutions.Count; i++)
                {
                    Resolution r = mgr.FilteredResolutions[i];
                    string option = $"{r.width} x {r.height}";
                    options.Add(option);
                }

                resolutionDropdown.AddOptions(options);
                resolutionDropdown.SetValueWithoutNotify(mgr.CurrentResolutionIndex);
                resolutionDropdown.RefreshShownValue();
            }

            // 3. Toggles & Quality
            if (fullscreenToggle != null)
            {
                fullscreenToggle.SetIsOnWithoutNotify(mgr.IsFullscreen);
            }

            if (vSyncToggle != null)
            {
                vSyncToggle.SetIsOnWithoutNotify(mgr.IsVSync);
            }

            if (qualityDropdown != null)
            {
                qualityDropdown.ClearOptions();
                List<string> qNames = new List<string>(QualitySettings.names);
                qualityDropdown.AddOptions(qNames);
                qualityDropdown.SetValueWithoutNotify(mgr.QualityLevel);
                qualityDropdown.RefreshShownValue();
            }

            UpdateGamepadStatus();
            UpdateTouchModeButtonLabel();
        }

        private void UpdateVolumeLabel(TextMeshProUGUI text, float linearVolume)
        {
            if (text != null)
            {
                int percentage = Mathf.RoundToInt(linearVolume * 100f);
                text.text = $"{percentage}%";
            }
        }
        #endregion

        #region UI Event Handlers
        private void OnMasterSliderChanged(float val)
        {
            UpdateVolumeLabel(masterValueText, val);
            GameSettingsManager.Instance?.SetMasterVolume(val);
        }

        private void OnMusicSliderChanged(float val)
        {
            UpdateVolumeLabel(musicValueText, val);
            GameSettingsManager.Instance?.SetMusicVolume(val);
        }

        private void OnSfxSliderChanged(float val)
        {
            UpdateVolumeLabel(sfxValueText, val);
            GameSettingsManager.Instance?.SetSFXVolume(val);
        }

        private void OnResolutionDropdownChanged(int index)
        {
            GameSettingsManager.Instance?.SetResolutionIndex(index);
        }

        private void OnFullscreenToggleChanged(bool isFs)
        {
            GameSettingsManager.Instance?.SetFullscreen(isFs);
        }

        private void OnVSyncToggleChanged(bool vsync)
        {
            GameSettingsManager.Instance?.SetVSync(vsync);
        }

        private void OnQualityDropdownChanged(int quality)
        {
            GameSettingsManager.Instance?.SetQuality(quality);
        }

        private void OnApplyClicked()
        {
            GameSettingsManager.Instance?.SaveSettings();
            ShowFeedbackToast("Đã lưu cài đặt thành công!");
        }

        private void OnResetDefaultsClicked()
        {
            GameSettingsManager.Instance?.ResetToDefaults();
            RefreshUIFromSettings();
            ShowFeedbackToast("Đã khôi phục cài đặt mặc định!");
        }

        private void ShowFeedbackToast(string message)
        {
            if (feedbackToastText != null)
            {
                feedbackToastText.text = message;
                feedbackToastText.gameObject.SetActive(true);
                feedbackTimer = 2.0f;
            }
        }
        #endregion

        #region Controls Information Display
        /// <summary>
        /// Hiển thị thông tin điều khiển bàn phím (Keyboard) & trạng thái Tay cầm Gamepad thời gian thực.
        /// </summary>
        private void UpdateGamepadStatus()
        {
            if (gamepadStatusText == null) return;

#if ENABLE_INPUT_SYSTEM
            bool hasGamepad = Gamepad.current != null;
            string gpName = hasGamepad ? Gamepad.current.displayName : string.Empty;
#else
            bool hasGamepad = false;
            string gpName = string.Empty;
#endif
            string deviceLine = hasGamepad
                ? $"<color=#33FF77><b>[TAY CẦM GAMEPAD ĐÃ KẾT NỐI]:</b></color> {gpName} + Bàn phím"
                : "<color=#1EDBFF><b>[THIẾT BỊ ĐIỀU KHIỂN]:</b></color> Bàn phím máy tính & Chuột (Sẵn sàng)";

            gamepadStatusText.text = $"{deviceLine}";
            if (gamepadStatusIcon != null) gamepadStatusIcon.color = hasGamepad ? gamepadConnectedColor : keyboardActiveColor;
        }
        #endregion

        #region Open / Close Methods
        public bool IsOpen()
        {
            return settingsPanel != null && settingsPanel.activeSelf;
        }

        public void Open()
        {
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(true);
                settingsPanel.transform.SetAsLastSibling();
            }
            RefreshUIFromSettings();
        }

        public void Close()
        {
            // Tự động lưu khi đóng cửa sổ
            GameSettingsManager.Instance?.SaveSettings();

            if (settingsPanel != null)
            {
                settingsPanel.SetActive(false);
            }
        }

        public void Toggle()
        {
            if (IsOpen()) Close();
            else Open();
        }
        #endregion
    }
}
