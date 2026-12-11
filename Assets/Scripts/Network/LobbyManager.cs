using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using Worlzz.Race;

namespace Worlzz.Network
{
    /// <summary>
    /// Quản lý phòng chờ (Lobby) 8 người chơi:
    /// - Quản lý danh sách người chơi, xe đua đã chọn (SelectedCarVariant) và trạng thái Sẵn sàng (Ready).
    /// - Đồng bộ thời gian thực giữa Host và tất cả Client qua Netcode CustomMessagingManager.
    /// - Chỉ Chủ phòng (Host) có quyền Bắt đầu trận đấu (Start Match) khi tất cả Client đã Ready.
    /// - Điều phối chuyển cảnh để bắt đầu cuộc đua và đồng bộ xe đua thực tế vào vạch xuất phát.
    /// </summary>
    public class LobbyManager : MonoBehaviour
    {
        public static LobbyManager Instance { get; private set; }

        public const string MSG_CLIENT_UPDATE = "Worlzz_ClientLobbyUpdate";
        public const string MSG_SERVER_SYNC = "Worlzz_ServerLobbySync";
        public const string MSG_CHAT_CLIENT = "Worlzz_LobbyChatClient";
        public const string MSG_CHAT_BROADCAST = "Worlzz_LobbyChatBroadcast";

        [Serializable]
        public struct PlayerSlotData
        {
            public ulong ClientId;
            public bool IsReady;
            public bool IsHost;
            public int SelectedCarVariant;
            public string PlayerName;
        }

        [Serializable]
        public class LobbySyncMessage
        {
            public int trackIndex;
            public bool fillBots;
            public bool isCoop;
            public string roomCode;
            public List<PlayerSlotData> slots = new List<PlayerSlotData>();
        }

        [Serializable]
        public class ClientUpdateMessage
        {
            public int carVariant;
            public bool isReady;
            public string playerName;
        }

        [Serializable]
        public class LobbyChatMessage
        {
            public string senderName;
            public string message;
            public string timestamp;
        }

        [Header("Room Settings")]
        [SerializeField] private int maxSlots = 8;
        [SerializeField] private bool useSceneLoading = true;
        [SerializeField] private string selectedTrackName = Worlzz.SceneManagement.GameSceneLoader.SCENE_CITY_CIRCUIT;
        public string SelectedTrackName => selectedTrackName;

        [Header("State")]
        public bool isMatchStarted = false;
        public int selectedTrackIndex = 0;
        public bool fillEmptyWithBots = true;
        public bool isCoopMode = true; // Co-op: Người chơi đồng đội vs AI Bots
        public string currentRoomCode = string.Empty;

        public readonly List<PlayerSlotData> playerSlots = new List<PlayerSlotData>();
        public readonly List<LobbyChatMessage> chatHistory = new List<LobbyChatMessage>();

        public event Action OnLobbyStateChanged;
        public event Action<LobbyChatMessage> OnLobbyChatReceived;

        private bool isRegisteredMessages = false;

        private bool isDuplicateDestroyed = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                isDuplicateDestroyed = true;
                Destroy(this);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            EnsureCallbacksRegistered();
        }

        public void EnsureCallbacksRegistered()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnServerStarted -= HandleServerStarted;
                NetworkManager.Singleton.OnServerStarted += HandleServerStarted;

                NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;

                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
            }
        }

        private void OnDestroy()
        {
            if (isDuplicateDestroyed) return;
            if (Instance == this) Instance = null;

            UnregisterNetworkMessages();

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnServerStarted -= HandleServerStarted;
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        #region Netcode CustomMessaging Setup
        public void RegisterNetworkMessages()
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.CustomMessagingManager == null) return;
            if (isRegisteredMessages) return;

            if (NetworkManager.Singleton.IsServer)
            {
                NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(MSG_CLIENT_UPDATE, HandleClientUpdateOnServer);
                NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(MSG_CHAT_CLIENT, HandleChatFromClientOnServer);
                Debug.Log("[LobbyManager] Server đã đăng ký lắng nghe tin nhắn Client Lobby Update.");
            }
            else
            {
                NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(MSG_SERVER_SYNC, HandleServerSyncOnClient);
                NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(MSG_CHAT_BROADCAST, HandleChatBroadcastOnClient);
                Debug.Log("[LobbyManager] Client đã đăng ký lắng nghe tin nhắn Server Lobby Sync.");
            }

            isRegisteredMessages = true;
        }

        public void UnregisterNetworkMessages()
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.CustomMessagingManager == null) return;
            if (!isRegisteredMessages) return;

            try
            {
                if (NetworkManager.Singleton.IsServer)
                {
                    NetworkManager.Singleton.CustomMessagingManager.UnregisterNamedMessageHandler(MSG_CLIENT_UPDATE);
                    NetworkManager.Singleton.CustomMessagingManager.UnregisterNamedMessageHandler(MSG_CHAT_CLIENT);
                }
                else
                {
                    NetworkManager.Singleton.CustomMessagingManager.UnregisterNamedMessageHandler(MSG_SERVER_SYNC);
                    NetworkManager.Singleton.CustomMessagingManager.UnregisterNamedMessageHandler(MSG_CHAT_BROADCAST);
                }
            }
            catch (Exception)
            {
                // Bỏ qua ngoại lệ nếu Netcode đang shutdown
            }

            isRegisteredMessages = false;
        }
        #endregion

        #region Server Lifecycle & Client Connection
        private void HandleServerStarted()
        {
            isMatchStarted = false;
            playerSlots.Clear();

            RegisterNetworkMessages();

            int hostCarVariant = PlayerPrefs.GetInt("SelectedCarVariant", 0);
            AddPlayerToLobby(NetworkManager.Singleton.LocalClientId, true, hostCarVariant, "Chủ phòng (Bạn)");

            string hostIp = WifiNetworkHelper.GetLocalIPAddress();
            WifiNetworkDiscovery.Instance?.StartBroadcasting($"Phòng Co-op {hostIp}", 7777, SelectedTrackName, isCoopMode, 1, maxSlots);

            BroadcastLobbySync();
            OnLobbyStateChanged?.Invoke();
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (NetworkManager.Singleton == null) return;

            if (NetworkManager.Singleton.IsServer)
            {
                if (isMatchStarted) return;

                bool exists = false;
                for (int i = 0; i < playerSlots.Count; i++)
                {
                    if (playerSlots[i].ClientId == clientId)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists && playerSlots.Count < maxSlots)
                {
                    bool isHost = (clientId == NetworkManager.ServerClientId);
                    int defaultVariant = isHost ? PlayerPrefs.GetInt("SelectedCarVariant", 0) : (playerSlots.Count % 9);
                    string name = isHost ? GetLocalPlayerDisplayName() : $"Tay đua #{playerSlots.Count + 1}";
                    AddPlayerToLobby(clientId, isHost, defaultVariant, name);
                }

                WifiNetworkDiscovery.Instance?.UpdateBeaconData(playerSlots.Count, SelectedTrackName, isCoopMode);
                BroadcastLobbySync();
                OnLobbyStateChanged?.Invoke();
            }
            else
            {
                // Phía Client khi kết nối thành công: Đăng ký nhận Sync từ Server và gửi cấu hình xe của mình lên
                RegisterNetworkMessages();

                int myCarVariant = PlayerPrefs.GetInt("SelectedCarVariant", 0);
                SendClientUpdate(myCarVariant, false, GetLocalPlayerDisplayName());
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (NetworkManager.Singleton == null) return;

            if (NetworkManager.Singleton.IsServer)
            {
                RemovePlayerFromLobby(clientId);
                WifiNetworkDiscovery.Instance?.UpdateBeaconData(playerSlots.Count, SelectedTrackName, isCoopMode);
                BroadcastLobbySync();
                OnLobbyStateChanged?.Invoke();
            }
            else
            {
                // Nếu là Client bị ngắt kết nối
                playerSlots.Clear();
                isRegisteredMessages = false;
                OnLobbyStateChanged?.Invoke();
            }
        }

        private void AddPlayerToLobby(ulong clientId, bool isHost, int carVariant, string name)
        {
            playerSlots.Add(new PlayerSlotData
            {
                ClientId = clientId,
                IsReady = isHost, // Host luôn sẵn sàng
                IsHost = isHost,
                SelectedCarVariant = carVariant,
                PlayerName = name
            });
            Debug.Log($"[LobbyManager] Thêm người chơi [{clientId}] vào Lobby ({playerSlots.Count}/{maxSlots}). Xe #{carVariant}");
        }

        private void RemovePlayerFromLobby(ulong clientId)
        {
            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == clientId)
                {
                    playerSlots.RemoveAt(i);
                    Debug.Log($"[LobbyManager] Người chơi [{clientId}] đã rời Lobby ({playerSlots.Count}/{maxSlots}).");
                    break;
                }
            }
        }
        #endregion

        #region Messaging: Server & Client Handlers
        /// <summary>
        /// Xử lý tin nhắn từ Client gửi lên Server khi Client đổi xe hoặc bấm Sẵn sàng.
        /// </summary>
        private void HandleClientUpdateOnServer(ulong senderClientId, FastBufferReader reader)
        {
            string json = ReadJsonFromReader(reader);
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                ClientUpdateMessage msg = JsonUtility.FromJson<ClientUpdateMessage>(json);
                if (msg == null) return;

                bool found = false;
                for (int i = 0; i < playerSlots.Count; i++)
                {
                    if (playerSlots[i].ClientId == senderClientId)
                    {
                        var slot = playerSlots[i];
                        slot.SelectedCarVariant = msg.carVariant;
                        slot.IsReady = msg.isReady;
                        if (!string.IsNullOrEmpty(msg.playerName)) slot.PlayerName = msg.playerName;
                        playerSlots[i] = slot;
                        found = true;
                        Debug.Log($"[LobbyManager] Server cập nhật Client [{senderClientId}]: Xe #{msg.carVariant}, Sẵn sàng: {msg.isReady}");
                        break;
                    }
                }

                if (!found && playerSlots.Count < maxSlots)
                {
                    playerSlots.Add(new PlayerSlotData
                    {
                        ClientId = senderClientId,
                        IsReady = msg.isReady,
                        IsHost = false,
                        SelectedCarVariant = msg.carVariant,
                        PlayerName = !string.IsNullOrEmpty(msg.playerName) ? msg.playerName : $"Tay đua #{playerSlots.Count + 1}"
                    });
                }

                BroadcastLobbySync();
                OnLobbyStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LobbyManager] Lỗi xử lý ClientUpdate: {ex.Message}");
            }
        }

        /// <summary>
        /// Xử lý tin nhắn đồng bộ từ Server gửi về cho Client.
        /// </summary>
        private void HandleServerSyncOnClient(ulong senderClientId, FastBufferReader reader)
        {
            string json = ReadJsonFromReader(reader);
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                LobbySyncMessage msg = JsonUtility.FromJson<LobbySyncMessage>(json);
                if (msg == null) return;

                selectedTrackIndex = msg.trackIndex;
                var trkMeta = Worlzz.UI.MainMenuUI.GetTrackMetadataByMenuIndex(selectedTrackIndex);
                Worlzz.GameModes.TrackDatabase.ActiveTrackId = trkMeta.trackId;
                fillEmptyWithBots = msg.fillBots;
                isCoopMode = msg.isCoop;
                currentRoomCode = msg.roomCode;

                playerSlots.Clear();
                if (msg.slots != null)
                {
                    playerSlots.AddRange(msg.slots);
                }

                Debug.Log($"[LobbyManager] Client nhận đồng bộ Lobby từ Host: {playerSlots.Count} người chơi, Bản đồ #{selectedTrackIndex}");
                OnLobbyStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LobbyManager] Lỗi xử lý ServerSync: {ex.Message}");
            }
        }

        /// <summary>
        /// Server phát sóng toàn bộ trạng thái phòng hiện tại cho tất cả Client đang kết nối.
        /// </summary>
        public void BroadcastLobbySync()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
            if (NetworkManager.Singleton.CustomMessagingManager == null) return;

            string roomCode = RoomCodeManager.Instance != null && !string.IsNullOrEmpty(RoomCodeManager.Instance.InternetRoomCode)
                ? RoomCodeManager.Instance.InternetRoomCode
                : RoomCodeManager.EncodeRoomCode(WifiNetworkHelper.GetLocalIPAddress(), 7777);

            currentRoomCode = roomCode;

            LobbySyncMessage syncMsg = new LobbySyncMessage
            {
                trackIndex = selectedTrackIndex,
                fillBots = fillEmptyWithBots,
                isCoop = isCoopMode,
                roomCode = roomCode,
                slots = new List<PlayerSlotData>(playerSlots)
            };

            string json = JsonUtility.ToJson(syncMsg);
            SendJsonMessage(MSG_SERVER_SYNC, ulong.MaxValue, json);
        }

        /// <summary>
        /// Client gửi cấu hình của mình lên Server (Xe đã chọn, trạng thái Ready).
        /// </summary>
        public void SendClientUpdate(int carVariant, bool isReady, string playerName = "")
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

            // Nếu đang là Server/Host, cập nhật trực tiếp tại local
            if (NetworkManager.Singleton.IsServer)
            {
                SetHostCarVariant(carVariant);
                return;
            }

            ClientUpdateMessage msg = new ClientUpdateMessage
            {
                carVariant = carVariant,
                isReady = isReady,
                playerName = playerName
            };

            string json = JsonUtility.ToJson(msg);
            SendJsonMessage(MSG_CLIENT_UPDATE, NetworkManager.ServerClientId, json);
        }

        private void SendJsonMessage(string messageName, ulong targetClientId, string json)
        {
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.CustomMessagingManager == null) return;

            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);
            using var writer = new FastBufferWriter(bytes.Length + 4, Allocator.Temp);
            writer.WriteValueSafe(bytes.Length);
            for (int i = 0; i < bytes.Length; i++)
            {
                writer.WriteValueSafe(bytes[i]);
            }

            if (targetClientId == ulong.MaxValue)
            {
                NetworkManager.Singleton.CustomMessagingManager.SendNamedMessageToAll(messageName, writer);
            }
            else
            {
                NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(messageName, targetClientId, writer);
            }
        }

        private static string ReadJsonFromReader(FastBufferReader reader)
        {
            try
            {
                reader.ReadValueSafe(out int length);
                if (length <= 0 || length > 65536) return null;

                byte[] bytes = new byte[length];
                for (int i = 0; i < length; i++)
                {
                    reader.ReadValueSafe(out bytes[i]);
                }
                return System.Text.Encoding.UTF8.GetString(bytes);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LobbyManager] Lỗi đọc tin nhắn JSON: {ex.Message}");
                return null;
            }
        }
        #endregion

        #region Actions & Controls
        /// <summary>
        /// Host cập nhật mẫu xe của chính mình và phát sóng cho tất cả Client.
        /// </summary>
        public void SetHostCarVariant(int variant)
        {
            if (playerSlots.Count == 0)
            {
                ulong hostId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0UL;
                AddPlayerToLobby(hostId, true, variant, GetLocalPlayerDisplayName());
            }
            else if (playerSlots[0].IsHost)
            {
                var hostSlot = playerSlots[0];
                hostSlot.SelectedCarVariant = variant;
                hostSlot.PlayerName = GetLocalPlayerDisplayName();
                playerSlots[0] = hostSlot;
            }
            BroadcastLobbySync();
            OnLobbyStateChanged?.Invoke();
        }

        /// <summary>
        /// Client chuyển đổi trạng thái Sẵn sàng (Ready / Not Ready).
        /// </summary>
        public void ToggleReady()
        {
            if (NetworkManager.Singleton == null) return;

            ulong myId = NetworkManager.Singleton.LocalClientId;
            bool currentReady = false;
            int myVariant = PlayerPrefs.GetInt("SelectedCarVariant", 0);

            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == myId)
                {
                    currentReady = playerSlots[i].IsReady;
                    myVariant = playerSlots[i].SelectedCarVariant;
                    break;
                }
            }

            bool newReady = !currentReady;
            SendClientUpdate(myVariant, newReady, GetLocalPlayerDisplayName());

            // Cập nhật local ngay lập tức để UI mượt mà
            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == myId)
                {
                    var slot = playerSlots[i];
                    slot.IsReady = newReady;
                    playerSlots[i] = slot;
                    break;
                }
            }
            OnLobbyStateChanged?.Invoke();
        }

        /// <summary>
        /// Chỉ Chủ phòng (Host) được phép kích hoạt bắt đầu trận đấu.
        /// </summary>
        public void StartMatch()
        {
            bool isHostOrOffline = NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsServer;
            if (!isHostOrOffline || isMatchStarted)
            {
                Debug.LogWarning("[LobbyManager] Chỉ Chủ phòng mới có quyền bấm Bắt đầu trận đấu!");
                return;
            }

            isMatchStarted = true;
            Debug.Log("[LobbyManager] CHỦ PHÒNG BẮT ĐẦU TRẬN ĐẤU...");
            WifiNetworkDiscovery.Instance?.StopBroadcasting();

            var trkMeta = Worlzz.UI.MainMenuUI.GetTrackMetadataByMenuIndex(selectedTrackIndex);
            Worlzz.GameModes.TrackDatabase.ActiveTrackId = trkMeta.trackId;
            selectedTrackName = trkMeta.targetSceneName;

            string targetScene = selectedTrackName;

            if (Worlzz.SceneManagement.GameSceneLoader.Instance != null)
            {
                Worlzz.SceneManagement.GameSceneLoader.Instance.LoadRaceTrack(targetScene);
            }
            else if (useSceneLoading && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.LoadScene(targetScene, LoadSceneMode.Single);
            }
            else
            {
                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.StartCountdown();
                }
            }
        }

        public void SelectTrack(int trackIndex)
        {
            selectedTrackIndex = trackIndex;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                BroadcastLobbySync();
            }
            OnLobbyStateChanged?.Invoke();
        }

        public void ToggleBots()
        {
            fillEmptyWithBots = !fillEmptyWithBots;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                BroadcastLobbySync();
            }
            OnLobbyStateChanged?.Invoke();
        }

        public void ToggleCoopMode()
        {
            isCoopMode = !isCoopMode;
            if (isCoopMode)
            {
                fillEmptyWithBots = true;
            }
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                BroadcastLobbySync();
            }
            WifiNetworkDiscovery.Instance?.UpdateBeaconData(playerSlots.Count, SelectedTrackName, isCoopMode);
            OnLobbyStateChanged?.Invoke();
        }

        /// <summary>
        /// Kiểm tra xem tất cả các Client (không tính Host) đã bấm Sẵn sàng chưa.
        /// </summary>
        public bool AreAllClientsReady()
        {
            if (playerSlots.Count <= 1) return true; // Đang một mình Host

            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (!playerSlots[i].IsHost && !playerSlots[i].IsReady)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Trả về biến thể xe đua đã chọn trong Lobby cho từng ClientId cụ thể khi Spawn xe vào đường đua.
        /// </summary>
        public int GetPlayerCarVariant(ulong clientId)
        {
            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == clientId)
                {
                    return playerSlots[i].SelectedCarVariant;
                }
            }
            return (int)clientId % 9;
        }

        public static string GetLocalPlayerDisplayName()
        {
            if (Worlzz.Progression.ProgressionManager.Instance != null &&
                !string.IsNullOrWhiteSpace(Worlzz.Progression.ProgressionManager.Instance.PlayerName))
            {
                return Worlzz.Progression.ProgressionManager.Instance.PlayerName;
            }
            return "Tay đua Worlzz";
        }

        public string GetPlayerName(ulong clientId)
        {
            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == clientId && !string.IsNullOrWhiteSpace(playerSlots[i].PlayerName))
                {
                    return playerSlots[i].PlayerName;
                }
            }
            return string.Empty;
        }

        public void SendLobbyQuickChat(string messageText)
        {
            if (string.IsNullOrWhiteSpace(messageText)) return;
            string clean = messageText.Trim();
            if (clean.Length > 80) clean = clean.Substring(0, 80);

            LobbyChatMessage chat = new LobbyChatMessage
            {
                senderName = GetLocalPlayerDisplayName(),
                message = clean,
                timestamp = DateTime.Now.ToString("HH:mm")
            };

            bool isConnected = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            if (!isConnected || NetworkManager.Singleton.IsServer)
            {
                AppendAndNotifyChat(chat);
                if (isConnected && NetworkManager.Singleton.CustomMessagingManager != null)
                {
                    SendJsonMessage(MSG_CHAT_BROADCAST, ulong.MaxValue, JsonUtility.ToJson(chat));
                }
            }
            else if (NetworkManager.Singleton.CustomMessagingManager != null)
            {
                SendJsonMessage(MSG_CHAT_CLIENT, NetworkManager.ServerClientId, JsonUtility.ToJson(chat));
            }
        }

        private void HandleChatFromClientOnServer(ulong senderClientId, FastBufferReader reader)
        {
            string json = ReadJsonFromReader(reader);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                LobbyChatMessage msg = JsonUtility.FromJson<LobbyChatMessage>(json);
                if (msg == null || string.IsNullOrWhiteSpace(msg.message)) return;
                string slotName = GetPlayerName(senderClientId);
                if (!string.IsNullOrEmpty(slotName)) msg.senderName = slotName;
                if (string.IsNullOrWhiteSpace(msg.senderName)) msg.senderName = $"Tay đua [{senderClientId}]";
                if (string.IsNullOrWhiteSpace(msg.timestamp)) msg.timestamp = DateTime.Now.ToString("HH:mm");

                AppendAndNotifyChat(msg);
                SendJsonMessage(MSG_CHAT_BROADCAST, ulong.MaxValue, JsonUtility.ToJson(msg));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LobbyManager] Lỗi xử lý Chat Client: {ex.Message}");
            }
        }

        private void HandleChatBroadcastOnClient(ulong senderClientId, FastBufferReader reader)
        {
            string json = ReadJsonFromReader(reader);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                LobbyChatMessage msg = JsonUtility.FromJson<LobbyChatMessage>(json);
                if (msg != null && !string.IsNullOrWhiteSpace(msg.message))
                {
                    AppendAndNotifyChat(msg);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LobbyManager] Lỗi đọc Chat Broadcast: {ex.Message}");
            }
        }

        private void AppendAndNotifyChat(LobbyChatMessage chat)
        {
            chatHistory.Add(chat);
            if (chatHistory.Count > 20) chatHistory.RemoveAt(0);
            OnLobbyChatReceived?.Invoke(chat);
        }
        #endregion
    }
}
