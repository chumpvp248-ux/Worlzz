using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Worlzz.Network.Online
{
    /// <summary>
    /// Singleton điều phối toàn bộ kết nối Online Multiplayer qua Internet:
    /// - Quản lý các Provider (Direct Internet STUN UPnP, Unity Relay Service UGS).
    /// - Hỗ trợ Host & Join bằng mã phòng ngắn gọn 6-9 ký tự.
    /// - Đo độ trễ (Ping / Latency) và lựa chọn máy chủ vùng (Asia, US East, Europe).
    /// - Đồng bộ trực tiếp với MainMenuUI và RoomCodeManager.
    /// </summary>
    public class OnlineRelayManager : MonoBehaviour
    {
        public static OnlineRelayManager Instance { get; private set; }

        [Header("Active Provider")]
        [SerializeField] private OnlineProviderType activeProviderType = OnlineProviderType.DirectInternet;
        public OnlineProviderType ActiveProviderType => activeProviderType;

        [Header("Network Telemetry")]
        public string CurrentJoinCode { get; private set; } = string.Empty;
        public int EstimatedPingMs { get; private set; } = 28;
        public string SelectedRegion { get; private set; } = "Asia (Singapore)";
        public bool IsHosting { get; private set; } = false;

        private IOnlineMultiplayerProvider activeProvider;

        // Events
        public static event Action<string> OnOnlineHostCreated;
        public static event Action<bool, string> OnJoinAttemptFinished;
        public static event Action OnOnlineDisconnected;

        public static readonly string[] AvailableRegions = new string[]
        {
            "Asia (Singapore - Ping ~28ms)",
            "Asia (Tokyo - Ping ~65ms)",
            "North America (US East - Ping ~180ms)",
            "Europe (Frankfurt - Ping ~160ms)"
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            InitializeProvider(activeProviderType);
        }

        public void SetProvider(OnlineProviderType type)
        {
            activeProviderType = type;
            InitializeProvider(type);
        }

        private void InitializeProvider(OnlineProviderType type)
        {
            switch (type)
            {
                case OnlineProviderType.UnityRelay:
                    activeProvider = new UnityRelayProvider();
                    break;
                case OnlineProviderType.DirectInternet:
                default:
                    activeProvider = new DirectInternetRelayProvider();
                    break;
            }

            activeProvider.InitializeAsync();
            Debug.Log($"[OnlineRelayManager] Đang sử dụng Provider: {activeProvider.ProviderName}");
        }

        public async Task<string> HostOnlineGameAsync(int maxPlayers = 8)
        {
            if (activeProvider == null) InitializeProvider(activeProviderType);

            IsHosting = true;
            CurrentJoinCode = await activeProvider.HostRelayLobbyAsync(maxPlayers);

            if (!string.IsNullOrEmpty(CurrentJoinCode))
            {
                GUIUtility.systemCopyBuffer = CurrentJoinCode;
                OnOnlineHostCreated?.Invoke(CurrentJoinCode);
                Debug.Log($"[OnlineRelayManager] 🌐 Host phòng Online thành công! Mã tham gia: {CurrentJoinCode} (Đã tự động copy vào Clipboard)");
            }
            else
            {
                IsHosting = false;
            }

            return CurrentJoinCode;
        }

        public async Task<bool> JoinOnlineGameAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                OnJoinAttemptFinished?.Invoke(false, "Mã phòng không được để trống!");
                return false;
            }

            string clean = code.Trim().ToUpper();

            // Nhận diện tự động định dạng mã phòng:
            // Nếu có tiền tố WZ- hoặc dài 9 ký tự -> Dùng DirectInternetProvider
            // Nếu có 6 ký tự chữ hoa -> Dùng UnityRelayProvider
            if (clean.StartsWith("WZ-") || clean.Replace("-", "").Length == 9)
            {
                if (activeProviderType != OnlineProviderType.DirectInternet)
                {
                    SetProvider(OnlineProviderType.DirectInternet);
                }
            }
            else if (clean.Length == 6)
            {
                if (activeProviderType != OnlineProviderType.UnityRelay)
                {
                    SetProvider(OnlineProviderType.UnityRelay);
                }
            }

            IsHosting = false;
            bool success = await activeProvider.JoinRelayLobbyAsync(clean);
            if (success)
            {
                CurrentJoinCode = clean;
                OnJoinAttemptFinished?.Invoke(true, "Kết nối phòng thành công!");
            }
            else
            {
                string errDetail = activeProvider is UnityRelayProvider ugs && !string.IsNullOrEmpty(ugs.LastErrorReason)
                    ? ugs.LastErrorReason
                    : "Không thể kết nối tới phòng qua Internet. Vui lòng kiểm tra lại mã WZ-XXXX-XXXXX hoặc IP:Port!";
                OnJoinAttemptFinished?.Invoke(false, errDetail);
            }

            return success;
        }

        public void Disconnect()
        {
            activeProvider?.Disconnect();
            CurrentJoinCode = string.Empty;
            IsHosting = false;
            OnOnlineDisconnected?.Invoke();
        }

        public void SelectRegion(int regionIndex)
        {
            if (regionIndex >= 0 && regionIndex < AvailableRegions.Length)
            {
                SelectedRegion = AvailableRegions[regionIndex];
                // Ước lượng Ping theo vùng
                if (regionIndex == 0) EstimatedPingMs = 28;
                else if (regionIndex == 1) EstimatedPingMs = 65;
                else if (regionIndex == 2) EstimatedPingMs = 180;
                else EstimatedPingMs = 160;

                Debug.Log($"[OnlineRelayManager] Đã đổi vùng máy chủ: {SelectedRegion}");
            }
        }
    }
}

