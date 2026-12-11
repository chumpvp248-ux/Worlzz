using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using Worlzz.Audio;

namespace Worlzz.Settings
{
    public enum TouchControlMode
    {
        Auto = 0,
        AlwaysOn = 1,
        Off = 2
    }

    /// <summary>
    /// Singleton quản lý toàn bộ cấu hình Cài đặt (Settings) của trò chơi:
    /// 1. Âm thanh (Audio): Master, Music (BGM), SFX liên kết với Unity AudioMixer & AudioManager.
    /// 2. Hiển thị (Display): Độ phân giải (Resolution), Toàn màn hình (Fullscreen), Đồng bộ khung hình (V-Sync), Đồ hoạ (Graphics Quality).
    /// 3. Lưu trữ (Persistence): Tự động lưu và tải cấu hình từ PlayerPrefs để duy trì cài đặt qua các phiên chơi.
    /// </summary>
    public class GameSettingsManager : MonoBehaviour
    {
        public static GameSettingsManager Instance { get; private set; }

        [Header("Audio Mixer Configuration")]
        [Tooltip("AudioMixer chính của dự án. Nếu để trống, hệ thống tự động fallback sang AudioManager và AudioListener.")]
        [SerializeField] private AudioMixer audioMixer;

        [Tooltip("Tên exposed parameter cho Master Volume trong AudioMixer.")]
        [SerializeField] private string masterParam = "MasterVolume";

        [Tooltip("Tên exposed parameter cho Music/BGM Volume trong AudioMixer.")]
        [SerializeField] private string musicParam = "MusicVolume";

        [Tooltip("Tên exposed parameter cho SFX Volume trong AudioMixer.")]
        [SerializeField] private string sfxParam = "SFXVolume";

        [Header("Default Values")]
        [Range(0.0001f, 1f)] [SerializeField] private float defaultMasterVolume = 1.0f;
        [Range(0.0001f, 1f)] [SerializeField] private float defaultMusicVolume = 0.8f;
        [Range(0.0001f, 1f)] [SerializeField] private float defaultSfxVolume = 1.0f;
        [SerializeField] private bool defaultFullscreen = true;
        [SerializeField] private bool defaultVSync = true;
        [SerializeField] private int defaultQualityLevel = 2; // Medium/High

        // PlayerPrefs Keys
        private const string PREF_KEY_MASTER = "Worlzz_Settings_MasterVol";
        private const string PREF_KEY_MUSIC = "Worlzz_Settings_MusicVol";
        private const string PREF_KEY_SFX = "Worlzz_Settings_SFXVol";
        private const string PREF_KEY_RES_WIDTH = "Worlzz_Settings_ResWidth";
        private const string PREF_KEY_RES_HEIGHT = "Worlzz_Settings_ResHeight";
        private const string PREF_KEY_RES_REFRESH = "Worlzz_Settings_ResRefresh";
        private const string PREF_KEY_FULLSCREEN = "Worlzz_Settings_Fullscreen";
        private const string PREF_KEY_VSYNC = "Worlzz_Settings_VSync";
        private const string PREF_KEY_QUALITY = "Worlzz_Settings_Quality";
        private const string PREF_KEY_TOUCH = "Worlzz_Settings_TouchMode";

        // Current Active Settings
        public float MasterVolume { get; private set; }
        public float MusicVolume { get; private set; }
        public float SFXVolume { get; private set; }
        public bool IsFullscreen { get; private set; }
        public bool IsVSync { get; private set; }
        public int QualityLevel { get; private set; }
        public TouchControlMode TouchMode { get; private set; } = TouchControlMode.Auto;
        public Resolution CurrentResolution { get; private set; }

        // Danh sách độ phân giải đã lọc trùng lặp
        public List<Resolution> FilteredResolutions { get; private set; } = new List<Resolution>();
        public int CurrentResolutionIndex { get; private set; } = 0;

        public event Action OnSettingsChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            InitializeResolutions();
            LoadSettings();
        }

        private void Start()
        {
            // Đảm bảo các cài đặt âm thanh và hiển thị đã được apply lên engine
            ApplyAudioSettings();
            ApplyDisplaySettings();
        }

        /// <summary>
        /// Thu thập và lọc danh sách độ phân giải màn hình được hệ thống hỗ trợ.
        /// Loại bỏ các độ phân giải trùng lặp để danh sách Dropdown hiển thị gọn gàng.
        /// </summary>
        private void InitializeResolutions()
        {
            FilteredResolutions.Clear();
            Resolution[] systemResolutions = Screen.resolutions;

            if (systemResolutions == null || systemResolutions.Length == 0)
            {
                Resolution current = Screen.currentResolution;
                FilteredResolutions.Add(current);
                return;
            }

            // Dùng hash để lọc trùng lặp độ phân giải theo Width x Height
            HashSet<string> seen = new HashSet<string>();

            for (int i = 0; i < systemResolutions.Length; i++)
            {
                Resolution res = systemResolutions[i];
                string key = $"{res.width}x{res.height}";

                // Chỉ giữ lại độ phân giải có refresh rate cao nhất
                if (!seen.Contains(key))
                {
                    seen.Add(key);
                    FilteredResolutions.Add(res);
                }
            }

            // Sắp xếp tăng dần theo độ phân giải
            FilteredResolutions.Sort((a, b) => (a.width * a.height).CompareTo(b.width * b.height));
        }

        #region Audio Settings
        /// <summary>
        /// Điều chỉnh âm lượng tổng Master (giá trị linear từ 0.0001f đến 1f).
        /// </summary>
        public void SetMasterVolume(float linearVolume)
        {
            MasterVolume = Mathf.Clamp(linearVolume, 0.0001f, 1f);
            ApplyAudioSettings();
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// Điều chỉnh âm lượng nhạc nền Music (giá trị linear từ 0.0001f đến 1f).
        /// </summary>
        public void SetMusicVolume(float linearVolume)
        {
            MusicVolume = Mathf.Clamp(linearVolume, 0.0001f, 1f);
            ApplyAudioSettings();
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// Điều chỉnh âm lượng hiệu ứng âm thanh SFX (giá trị linear từ 0.0001f đến 1f).
        /// </summary>
        public void SetSFXVolume(float linearVolume)
        {
            SFXVolume = Mathf.Clamp(linearVolume, 0.0001f, 1f);
            ApplyAudioSettings();
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// Áp dụng các giá trị âm lượng vào AudioMixer hoặc AudioManager/AudioListener.
        /// Chuyển đổi từ thang tuyến tính 0..1 sang Decibel (-80dB..0dB).
        /// </summary>
        public void ApplyAudioSettings()
        {
            // 1. Áp dụng lên AudioMixer nếu có
            if (audioMixer != null)
            {
                audioMixer.SetFloat(masterParam, LinearToDecibel(MasterVolume));
                audioMixer.SetFloat(musicParam, LinearToDecibel(MusicVolume));
                audioMixer.SetFloat(sfxParam, LinearToDecibel(SFXVolume));
            }

            // 2. Fallback trực tiếp để đảm bảo luôn có tác dụng
            AudioListener.volume = MasterVolume;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.BGMVolume = MusicVolume;
                AudioManager.Instance.SFXMasterVolume = SFXVolume;
            }
        }

        /// <summary>
        /// Hàm toán học chuyển đổi giá trị tuyến tính 0..1 sang Decibel (-80dB đến 0dB).
        /// </summary>
        public static float LinearToDecibel(float linear)
        {
            if (linear <= 0.0001f) return -80f;
            return Mathf.Log10(linear) * 20f;
        }

        public static float DecibelToLinear(float dB)
        {
            if (dB <= -80f) return 0f;
            return Mathf.Pow(10f, dB / 20f);
        }
        #endregion

        #region Display Settings
        /// <summary>
        /// Chọn độ phân giải màn hình theo chỉ số index trong FilteredResolutions.
        /// </summary>
        public void SetResolutionIndex(int index)
        {
            if (index < 0 || index >= FilteredResolutions.Count) return;

            CurrentResolutionIndex = index;
            CurrentResolution = FilteredResolutions[index];
            ApplyDisplaySettings();
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// Bật / tắt chế độ toàn màn hình (Fullscreen / Windowed).
        /// </summary>
        public void SetFullscreen(bool isFullscreen)
        {
            IsFullscreen = isFullscreen;
            ApplyDisplaySettings();
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// Bật / tắt tính năng đồng bộ khung hình V-Sync (tránh xé hình).
        /// </summary>
        public void SetVSync(bool isEnabled)
        {
            IsVSync = isEnabled;
            QualitySettings.vSyncCount = isEnabled ? 1 : 0;
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// Điều chỉnh cấp độ chất lượng đồ hoạ (0 = Low, 1 = Medium, 2 = High, ...).
        /// </summary>
        public void SetQuality(int level)
        {
            QualityLevel = Mathf.Clamp(level, 0, QualitySettings.names.Length - 1);
            QualitySettings.SetQualityLevel(QualityLevel, true);
            // Re-apply vSync sau khi đổi Quality level vì Quality level có thể override vSync
            QualitySettings.vSyncCount = IsVSync ? 1 : 0;
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// Áp dụng độ phân giải và chế độ toàn màn hình lên hệ thống.
        /// </summary>
        public void ApplyDisplaySettings()
        {
            if (CurrentResolution.width > 0 && CurrentResolution.height > 0)
            {
                FullScreenMode mode = IsFullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                Screen.SetResolution(CurrentResolution.width, CurrentResolution.height, mode);
            }

            QualitySettings.vSyncCount = IsVSync ? 1 : 0;
        }

        public void SetTouchControlMode(TouchControlMode mode)
        {
            TouchMode = mode;
            OnSettingsChanged?.Invoke();
        }

        public bool ShouldShowTouchControls()
        {
            if (TouchMode == TouchControlMode.AlwaysOn) return true;
            if (TouchMode == TouchControlMode.Off) return false;
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Touchscreen.current != null && Application.isMobilePlatform;
#else
            return Input.touchSupported && Application.isMobilePlatform;
#endif
        }
        #endregion

        #region PlayerPrefs Persistence
        /// <summary>
        /// Lưu toàn bộ thông số cài đặt hiện tại vào PlayerPrefs trên máy tính người chơi.
        /// </summary>
        public void SaveSettings()
        {
            PlayerPrefs.SetFloat(PREF_KEY_MASTER, MasterVolume);
            PlayerPrefs.SetFloat(PREF_KEY_MUSIC, MusicVolume);
            PlayerPrefs.SetFloat(PREF_KEY_SFX, SFXVolume);

            if (CurrentResolution.width > 0)
            {
                PlayerPrefs.SetInt(PREF_KEY_RES_WIDTH, CurrentResolution.width);
                PlayerPrefs.SetInt(PREF_KEY_RES_HEIGHT, CurrentResolution.height);
            }

            PlayerPrefs.SetInt(PREF_KEY_FULLSCREEN, IsFullscreen ? 1 : 0);
            PlayerPrefs.SetInt(PREF_KEY_VSYNC, IsVSync ? 1 : 0);
            PlayerPrefs.SetInt(PREF_KEY_QUALITY, QualityLevel);
            PlayerPrefs.SetInt(PREF_KEY_TOUCH, (int)TouchMode);

            PlayerPrefs.Save();
            Debug.Log("[GameSettingsManager] Đã lưu cấu hình cài đặt vào PlayerPrefs thành công!");
        }

        /// <summary>
        /// Đọc các thiết lập từ PlayerPrefs, nếu chưa từng lưu sẽ lấy giá trị mặc định.
        /// </summary>
        public void LoadSettings()
        {
            // 1. Tải Audio
            MasterVolume = PlayerPrefs.GetFloat(PREF_KEY_MASTER, defaultMasterVolume);
            MusicVolume = PlayerPrefs.GetFloat(PREF_KEY_MUSIC, defaultMusicVolume);
            SFXVolume = PlayerPrefs.GetFloat(PREF_KEY_SFX, defaultSfxVolume);

            // 2. Tải Display
            IsFullscreen = PlayerPrefs.GetInt(PREF_KEY_FULLSCREEN, defaultFullscreen ? 1 : 0) == 1;
            IsVSync = PlayerPrefs.GetInt(PREF_KEY_VSYNC, defaultVSync ? 1 : 0) == 1;
            QualityLevel = PlayerPrefs.GetInt(PREF_KEY_QUALITY, defaultQualityLevel);
            int savedTouch = PlayerPrefs.GetInt(PREF_KEY_TOUCH, (int)TouchControlMode.Auto);
            TouchMode = (TouchControlMode)Mathf.Clamp(savedTouch, 0, 2);

            // 3. Tải Độ phân giải
            int savedWidth = PlayerPrefs.GetInt(PREF_KEY_RES_WIDTH, Screen.currentResolution.width);
            int savedHeight = PlayerPrefs.GetInt(PREF_KEY_RES_HEIGHT, Screen.currentResolution.height);

            CurrentResolutionIndex = FindResolutionIndex(savedWidth, savedHeight);
            if (CurrentResolutionIndex >= 0 && CurrentResolutionIndex < FilteredResolutions.Count)
            {
                CurrentResolution = FilteredResolutions[CurrentResolutionIndex];
            }
            else
            {
                CurrentResolution = Screen.currentResolution;
                CurrentResolutionIndex = FilteredResolutions.Count - 1;
            }

            ApplyAudioSettings();
            ApplyDisplaySettings();
            QualitySettings.SetQualityLevel(QualityLevel, true);
            QualitySettings.vSyncCount = IsVSync ? 1 : 0;
        }

        private int FindResolutionIndex(int width, int height)
        {
            for (int i = 0; i < FilteredResolutions.Count; i++)
            {
                if (FilteredResolutions[i].width == width && FilteredResolutions[i].height == height)
                {
                    return i;
                }
            }
            // Nếu không tìm thấy kích thước chính xác, lấy độ phân giải lớn nhất
            return FilteredResolutions.Count > 0 ? FilteredResolutions.Count - 1 : 0;
        }

        /// <summary>
        /// Khôi phục toàn bộ cài đặt về trạng thái ban đầu mặc định.
        /// </summary>
        public void ResetToDefaults()
        {
            MasterVolume = defaultMasterVolume;
            MusicVolume = defaultMusicVolume;
            SFXVolume = defaultSfxVolume;
            IsFullscreen = defaultFullscreen;
            IsVSync = defaultVSync;
            QualityLevel = defaultQualityLevel;
            TouchMode = TouchControlMode.Auto;

            CurrentResolutionIndex = FilteredResolutions.Count > 0 ? FilteredResolutions.Count - 1 : 0;
            if (CurrentResolutionIndex < FilteredResolutions.Count)
            {
                CurrentResolution = FilteredResolutions[CurrentResolutionIndex];
            }

            ApplyAudioSettings();
            ApplyDisplaySettings();
            QualitySettings.SetQualityLevel(QualityLevel, true);
            QualitySettings.vSyncCount = IsVSync ? 1 : 0;

            SaveSettings();
            OnSettingsChanged?.Invoke();
        }
        #endregion
    }
}
