using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Worlzz.Network.Online
{
    /// <summary>
    /// Provider kết nối trực tuyến qua Internet thông qua STUN Public IP và UPnP IGD NAT Traversal.
    /// Hoàn toàn miễn phí, không yêu cầu thiết lập máy chủ đám mây, tự sinh mã phòng ngắn gọn WZ-XXXX-XXXXX.
    /// </summary>
    public class DirectInternetRelayProvider : IOnlineMultiplayerProvider
    {
        public OnlineProviderType ProviderType => OnlineProviderType.DirectInternet;
        public string ProviderName => "Direct Internet + UPnP (STUN)";
        public bool IsInitialized { get; private set; } = false;
        public bool IsConnected => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        public string ActiveJoinCode { get; private set; } = string.Empty;

        public Task<bool> InitializeAsync()
        {
            IsInitialized = true;
            return Task.FromResult(true);
        }

        public async Task<string> HostRelayLobbyAsync(int maxPlayers, ushort port = 7777)
        {
            if (RoomCodeManager.Instance == null)
            {
                var go = new GameObject("RoomCodeManager");
                go.AddComponent<RoomCodeManager>();
            }

            // 1. Quét Public IP và kích hoạt UPnP mở cổng Router
            await RoomCodeManager.Instance.SetupHostCodesAsync(port);

            // 2. Cấu hình UnityTransport lắng nghe trên cổng port
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
            {
                utp.SetConnectionData("0.0.0.0", port);
            }

            // 3. Khởi động Host
            bool success = NetworkManager.Singleton != null && NetworkManager.Singleton.StartHost();
            if (success)
            {
                ActiveJoinCode = RoomCodeManager.Instance.InternetRoomCode;
                Debug.Log($"[DirectInternetRelayProvider] ✅ Tạo phòng Internet Host thành công! Mã phòng: {ActiveJoinCode}");
                return ActiveJoinCode;
            }

            return string.Empty;
        }

        public Task<bool> JoinRelayLobbyAsync(string joinCode)
        {
            if (!RoomCodeManager.TryDecodeRoomCode(joinCode, out string ip, out ushort port, out string err))
            {
                Debug.LogError($"[DirectInternetRelayProvider] Mã phòng không hợp lệ: {err}");
                return Task.FromResult(false);
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
            {
                utp.SetConnectionData(ip, port);
            }

            bool success = NetworkManager.Singleton != null && NetworkManager.Singleton.StartClient();
            if (success)
            {
                ActiveJoinCode = joinCode;
                Debug.Log($"[DirectInternetRelayProvider] 🚀 Đang kết nối tới Host {ip}:{port} qua Internet...");
            }

            return Task.FromResult(success);
        }

        public void Disconnect()
        {
            ActiveJoinCode = string.Empty;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }
        }
    }
}

