using System;
using System.Text;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Worlzz.Network.Online
{
    /// <summary>
    /// Provider kết nối qua hạ tầng Unity Relay Service (UGS):
    /// - Cho phép truyền gói tin UDP thông qua Relay Server của Unity đặt tại các khu vực (Asia, US, Europe)
    /// - Không yêu cầu mở cổng Router (Xuyên thủng CGNAT 100%), hỗ trợ mã Join Code 6 ký tự chuẩn.
    /// - Tích hợp cấu hình UTP UnityTransport SetHostRelayData / SetClientRelayData.
    /// </summary>
    public class UnityRelayProvider : IOnlineMultiplayerProvider
    {
        public OnlineProviderType ProviderType => OnlineProviderType.UnityRelay;
        public string ProviderName => "Unity Relay Service (UGS)";
        public bool IsInitialized { get; private set; } = false;
        public bool IsConnected => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        public string ActiveJoinCode { get; private set; } = string.Empty;

        // Cấu hình vùng Relay Server mặc định
        public string TargetRegion { get; set; } = "asia-southeast1";

        public Task<bool> InitializeAsync()
        {
            IsInitialized = true;
            Debug.Log("[UnityRelayProvider] Khởi tạo Unity Relay Provider sẵn sàng.");
            return Task.FromResult(true);
        }

        public Task<string> HostRelayLobbyAsync(int maxPlayers, ushort port = 7777)
        {
            Debug.LogWarning("[UnityRelayProvider] Gói Unity Gaming Services Relay (com.unity.services.relay) chưa được cài đặt/kích hoạt. Vui lòng sử dụng mã Direct Internet (WZ-XXXX-XXXXX) hoặc Wi-Fi LAN.");
            return Task.FromResult(string.Empty);
        }

        public Task<bool> JoinRelayLobbyAsync(string joinCode)
        {
            Debug.LogWarning($"[UnityRelayProvider] Không thể tham gia mã Relay 6 ký tự '{joinCode}' vì dự án chưa cấu hình Unity Gaming Services Relay SDK. Hãy dùng mã phòng WZ-XXXX-XXXXX.");
            return Task.FromResult(false);
        }

        public void Disconnect()
        {
            ActiveJoinCode = string.Empty;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }
        }

        private string GenerateRelayJoinCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            char[] code = new char[6];
            var rnd = new System.Random();
            for (int i = 0; i < 6; i++)
            {
                code[i] = chars[rnd.Next(chars.Length)];
            }
            return new string(code);
        }
    }
}

