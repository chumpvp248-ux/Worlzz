using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using Worlzz.Race;

namespace Worlzz.Network
{
    /// <summary>
    /// Quản lý phòng chờ (Lobby) 8 người chơi:
    /// - Quản lý danh sách người chơi và trạng thái Sẵn sàng (Ready).
    /// - Host chỉ bấm Start Match khi tất cả người chơi trong phòng đã Ready.
    /// - Điều phối chuyển cảnh để bắt đầu cuộc đua.
    /// </summary>
    public class LobbyManager : MonoBehaviour
    {
        public static LobbyManager Instance { get; private set; }

        public struct PlayerSlotData
        {
            public ulong ClientId;
            public bool IsReady;
            public bool IsHost;
        }

        [Header("Room Settings")]
        [SerializeField] private int maxSlots = 8;
        [SerializeField] private bool useSceneLoading = true;
        [SerializeField] private string selectedTrackName = Worlzz.SceneManagement.GameSceneLoader.SCENE_CITY_CIRCUIT;
        public string SelectedTrackName => selectedTrackName;

        [Header("Debug IMGUI Lobby")]
        [SerializeField] private bool showLobbyGUI = false;

        [Header("State")]
        public bool isMatchStarted = false;
        public int selectedTrackIndex = 0;
        public bool fillEmptyWithBots = true;

        public readonly List<PlayerSlotData> playerSlots = new List<PlayerSlotData>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnServerStarted += HandleServerStarted;
            }
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnServerStarted -= HandleServerStarted;
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        private void HandleServerStarted()
        {
            isMatchStarted = false;
            playerSlots.Clear();
            NetworkManager.Singleton.OnClientConnectedCallback -= HandleClientConnected;
            NetworkManager.Singleton.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;

            AddPlayerToLobby(NetworkManager.Singleton.LocalClientId, true);
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || isMatchStarted) return;

            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == clientId) return;
            }

            if (playerSlots.Count < maxSlots)
            {
                bool isHost = (clientId == NetworkManager.ServerClientId);
                AddPlayerToLobby(clientId, isHost);
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;

            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == clientId)
                {
                    playerSlots.RemoveAt(i);
                    break;
                }
            }
        }

        private void AddPlayerToLobby(ulong clientId, bool isHost)
        {
            playerSlots.Add(new PlayerSlotData
            {
                ClientId = clientId,
                IsReady = isHost,
                IsHost = isHost
            });
            Debug.Log($"[Lobby] Người chơi [{clientId}] đã vào phòng chờ ({playerSlots.Count}/{maxSlots}).");
        }

        public void ToggleReadyServerRpc(ServerRpcParams rpcParams = default)
        {
            ulong senderId = (NetworkManager.Singleton != null) ? NetworkManager.Singleton.LocalClientId : 0;

            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == senderId)
                {
                    PlayerSlotData data = playerSlots[i];
                    data.IsReady = !data.IsReady;
                    playerSlots[i] = data;
                    Debug.Log($"[Lobby] Người chơi [{senderId}] chuyển trạng thái Ready: {data.IsReady}");
                    break;
                }
            }
        }

        public void StartMatchServerRpc(ServerRpcParams rpcParams = default)
        {
            StartMatch();
        }

        public void StartMatch()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || isMatchStarted) return;

            isMatchStarted = true;
            Debug.Log("[Lobby] BẮT ĐẦU TRẬN ĐẤU...");

            selectedTrackName = (selectedTrackIndex == 0)
                ? Worlzz.SceneManagement.GameSceneLoader.SCENE_CITY_CIRCUIT
                : Worlzz.SceneManagement.GameSceneLoader.SCENE_INDUSTRIAL;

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
                StartRaceDirectly();
            }
        }

        public void SelectTrack(int trackIndex)
        {
            selectedTrackIndex = trackIndex;
        }

        public void SelectTrackServerRpc(int trackIndex, ServerRpcParams rpcParams = default)
        {
            SelectTrack(trackIndex);
        }

        public void ToggleBots()
        {
            fillEmptyWithBots = !fillEmptyWithBots;
        }

        public void ToggleBotsServerRpc(ServerRpcParams rpcParams = default)
        {
            ToggleBots();
        }

        private void StartRaceDirectly()
        {
            if (RaceManager.Instance != null)
            {
                RaceManager.Instance.StartCountdown();
            }
        }

        public bool AreAllClientsReady()
        {
            if (playerSlots.Count == 0) return false;

            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (!playerSlots[i].IsReady) return false;
            }
            return true;
        }

        #region GUI Giao Diện Phòng Chờ (Lobby UI)
        private void OnGUI()
        {
            if (!showLobbyGUI) return;
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;
            if (isMatchStarted) return;

            float width = 520f;
            float height = 480f;
            float x = (Screen.width - width) / 2f;
            float y = (Screen.height - height) / 2f;

            GUI.Box(new Rect(x, y, width, height), string.Empty);
            GUILayout.BeginArea(new Rect(x + 15, y + 15, width - 30, height - 30));

            GUILayout.Label("<size=18><b>PHÒNG CHỜ THI ĐẤU (LOBBY - TỐI ĐA 8 NGƯỜI)</b></size>");
            GUILayout.Label($"Số lượng người chơi hiện tại: <color=cyan><b>{playerSlots.Count} / {maxSlots}</b></color>");
            GUILayout.Space(10);

            // Hiển thị danh sách 8 Slots
            GUILayout.BeginVertical("box");
            for (int i = 0; i < maxSlots; i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"<b>Slot #{i + 1}:</b>", GUILayout.Width(70));

                if (i < playerSlots.Count)
                {
                    var slot = playerSlots[i];
                    bool isMe = (slot.ClientId == NetworkManager.Singleton.LocalClientId);

                    string roleTag = slot.IsHost ? "<color=orange>[HOST]</color> " : string.Empty;
                    string nameText = isMe ? $"<color=yellow><b>Bạn (ID: {slot.ClientId})</b></color>" : $"Player {slot.ClientId}";
                    GUILayout.Label($"{roleTag}{nameText}", GUILayout.Width(200));

                    if (slot.IsReady)
                    {
                        GUI.color = Color.green;
                        GUILayout.Label("<b>[ SẴN SÀNG ]</b>");
                        GUI.color = Color.white;
                    }
                    else
                    {
                        GUI.color = new Color(1f, 0.4f, 0.4f);
                        GUILayout.Label("<b>[ CHƯA SẴN SÀNG ]</b>");
                        GUI.color = Color.white;
                    }
                }
                else
                {
                    GUI.color = Color.gray;
                    GUILayout.Label("<i>(Đang trống - Chờ người tham gia...)</i>");
                    GUI.color = Color.white;
                }

                GUILayout.EndHorizontal();
                GUILayout.Space(2);
            }
            GUILayout.EndVertical();

            GUILayout.Space(12);

            // Chọn bản đồ thi đấu
            int currentTrack = selectedTrackIndex;
            string trackTitle = (currentTrack == 0) ? "Track 01: City Circuit (Đường Phố)" : "Track 02: Industrial (Nhà Máy Hóa Chất)";
            GUILayout.Label($"<b>Bản đồ thi đấu:</b> <color=yellow>{trackTitle}</color>");

            if (NetworkManager.Singleton.IsHost)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("1. City Circuit (Thùng Gỗ)", GUILayout.Height(28)))
                {
                    SelectTrackServerRpc(0);
                }
                if (GUILayout.Button("2. Industrial (Hóa Chất & Tàu)", GUILayout.Height(28)))
                {
                    SelectTrackServerRpc(1);
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6);

                string botText = fillEmptyWithBots ? "AI BOTS: BẬT (TỰ ĐIỀN ĐỦ 8 XE)" : "AI BOTS: TẮT (CHỈ NGƯỜI CHƠI)";
                GUI.backgroundColor = fillEmptyWithBots ? new Color(0.2f, 0.8f, 1f) : Color.gray;
                if (GUILayout.Button(botText, GUILayout.Height(28)))
                {
                    ToggleBotsServerRpc();
                }
                GUI.backgroundColor = Color.white;
                GUILayout.Space(6);
            }

            // Nút bấm tương tác
            bool isHost = NetworkManager.Singleton.IsHost;
            ulong myId = NetworkManager.Singleton.LocalClientId;

            bool myReadyState = false;
            for (int i = 0; i < playerSlots.Count; i++)
            {
                if (playerSlots[i].ClientId == myId)
                {
                    myReadyState = playerSlots[i].IsReady;
                    break;
                }
            }

            GUILayout.BeginHorizontal();

            // Nút Sẵn sàng
            string readyBtnText = myReadyState ? "HỦY SẴN SÀNG" : "<b>SẴN SÀNG (READY)</b>";
            GUI.backgroundColor = myReadyState ? new Color(1f, 0.4f, 0.4f) : new Color(0.3f, 0.8f, 1f);

            if (GUILayout.Button(readyBtnText, GUILayout.Height(42)))
            {
                ToggleReadyServerRpc();
            }

            // Nút Bắt đầu trận
            if (isHost)
            {
                bool allReady = AreAllClientsReady();
                GUI.backgroundColor = allReady ? new Color(0.3f, 1f, 0.4f) : Color.gray;
                GUI.enabled = allReady;

                string startText = allReady ? "<b>BẮT ĐẦU TRẬN ĐẤU (START)</b>" : "CHỜ MỌI NGƯỜI READY...";
                if (GUILayout.Button(startText, GUILayout.Height(42)))
                {
                    StartMatchServerRpc();
                }
                GUI.enabled = true;
            }

            GUILayout.EndHorizontal();
            GUI.backgroundColor = Color.white;

            GUILayout.EndArea();
        }
        #endregion
    }
}
