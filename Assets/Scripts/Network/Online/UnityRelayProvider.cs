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

        public string LastErrorReason { get; private set; } = string.Empty;

        public async Task<bool> InitializeAsync()
        {
#if WORLZZ_UGS_RELAY
            try
            {
                await Unity.Services.Core.UnityServices.InitializeAsync();
                if (!Unity.Services.Authentication.AuthenticationService.Instance.IsSignedIn)
                {
                    await Unity.Services.Authentication.AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
                IsInitialized = true;
                LastErrorReason = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LastErrorReason = $"Lỗi khởi tạo UGS Relay: {ex.Message}";
                Debug.LogWarning($"[UnityRelayProvider] {LastErrorReason}");
                return false;
            }
#else
            IsInitialized = true;
            LastErrorReason = "Chế độ Unity Relay (mã 6 ký tự) cần cài gói Unity Services Relay; hiện đang hỗ trợ mã WZ-XXXX-XXXXX, Wi-Fi LAN và IP:Port trực tiếp.";
            await Task.CompletedTask;
            return true;
#endif
        }

        public async Task<string> HostRelayLobbyAsync(int maxPlayers, ushort port = 7777)
        {
#if WORLZZ_UGS_RELAY
            try
            {
                if (!IsInitialized) await InitializeAsync();
                var alloc = await Unity.Services.Relay.RelayService.Instance.CreateAllocationAsync(Mathf.Max(1, maxPlayers - 1));
                string joinCode = await Unity.Services.Relay.RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
                {
                    var relayData = new Unity.Networking.Transport.Relay.RelayServerData(alloc, "dtls");
                    utp.SetRelayServerData(relayData);
                }
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.StartHost())
                {
                    ActiveJoinCode = joinCode;
                    LastErrorReason = string.Empty;
                    return joinCode;
                }
                LastErrorReason = "Không thể khởi động Network Host trên Unity Relay.";
                return string.Empty;
            }
            catch (Exception ex)
            {
                LastErrorReason = $"Tạo phòng Relay thất bại: {ex.Message}";
                return string.Empty;
            }
#else
            LastErrorReason = "Dự án chưa bật UGS Relay SDK (WORLZZ_UGS_RELAY). Hãy dùng mã phòng WZ-XXXX-XXXXX, Wi-Fi LAN hoặc nhập IP:Port.";
            Debug.LogWarning($"[UnityRelayProvider] {LastErrorReason}");
            await Task.CompletedTask;
            return string.Empty;
#endif
        }

        public async Task<bool> JoinRelayLobbyAsync(string joinCode)
        {
#if WORLZZ_UGS_RELAY
            try
            {
                if (!IsInitialized) await InitializeAsync();
                var joinAlloc = await Unity.Services.Relay.RelayService.Instance.JoinAllocationAsync(joinCode.Trim().ToUpperInvariant());
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
                {
                    var relayData = new Unity.Networking.Transport.Relay.RelayServerData(joinAlloc, "dtls");
                    utp.SetRelayServerData(relayData);
                }
                ActiveJoinCode = joinCode;
                bool ok = NetworkManager.Singleton != null && NetworkManager.Singleton.StartClient();
                if (!ok) LastErrorReason = "Không thể kết nối Client tới Unity Relay.";
                return ok;
            }
            catch (Exception ex)
            {
                LastErrorReason = $"Mã Relay không hợp lệ hoặc đã hết hạn: {ex.Message}";
                return false;
            }
#else
            LastErrorReason = $"Không thể dùng mã 6 ký tự '{joinCode}' khi chưa cài UGS Relay SDK. Hãy nhập mã WZ-XXXX-XXXXX hoặc IP:Port (ví dụ 192.168.1.5:7777).";
            Debug.LogWarning($"[UnityRelayProvider] {LastErrorReason}");
            await Task.CompletedTask;
            return false;
#endif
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

