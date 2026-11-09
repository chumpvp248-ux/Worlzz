using System.Threading.Tasks;

namespace Worlzz.Network.Online
{
    public enum OnlineProviderType
    {
        DirectInternet = 0,   // Public IP + UPnP NAT Traversal (Zero configuration, Free)
        UnityRelay = 1,       // Unity Relay Service (UGS Cloud Server)
        CustomCloudRelay = 2  // Dedicated / Custom VPS Relay Broker
    }

    /// <summary>
    /// Giao diện chuẩn hoá cho các nhà cung cấp kết nối mạng trực tuyến (Online Multiplayer Providers).
    /// Giúp game chuyển đổi linh hoạt giữa Direct UPnP, Unity Relay, Steamworks hoặc Cloud VPS Broker.
    /// </summary>
    public interface IOnlineMultiplayerProvider
    {
        OnlineProviderType ProviderType { get; }
        string ProviderName { get; }
        bool IsInitialized { get; }
        bool IsConnected { get; }
        string ActiveJoinCode { get; }

        Task<bool> InitializeAsync();
        Task<string> HostRelayLobbyAsync(int maxPlayers, ushort port = 7777);
        Task<bool> JoinRelayLobbyAsync(string joinCode);
        void Disconnect();
    }
}

