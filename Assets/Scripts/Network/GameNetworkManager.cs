using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Worlzz.Network
{
    /// <summary>
    /// Quản lý vòng đời mạng (Host, Client, Server), giới hạn phòng 8 người chơi
    /// và spawn xe tại các ô xuất phát (Starting Grid) tương ứng.
    /// </summary>
    public class GameNetworkManager : MonoBehaviour
    {
        [Header("Car Prefab & Spawning")]
        [Tooltip("Prefab của xe đua (phải có NetworkObject, NetworkTransform, TopDownCarController, NetworkCarController).")]
        [SerializeField] private GameObject carPrefab;

        [Tooltip("Danh sách tối đa 8 vị trí xuất phát trên vạch xuất phát.")]
        [SerializeField] private Transform[] spawnPoints;

        [Tooltip("Số người chơi tối đa được phép vào phòng.")]
        [SerializeField] private int maxPlayers = 8;

        [Header("Connection Defaults")]
        [SerializeField] private string ipAddress = "127.0.0.1";
        [SerializeField] private ushort port = 7777;

        [Header("Netcode Performance")]
        [Tooltip("Tần số cập nhật đồng bộ mạng (Tick Rate). Đề xuất 50 hoặc 60 ticks/giây cho game đua xe vật lý mượt mà.")]
        [SerializeField] private uint networkTickRate = 60;

        public static GameNetworkManager Instance { get; private set; }
        public GameObject CarPrefab { get => carPrefab; set => carPrefab = value; }

        // Lưu danh sách xe đã spawn tương ứng với từng ClientId
        private readonly Dictionary<ulong, GameObject> spawnedCars = new Dictionary<ulong, GameObject>();
        private bool isDuplicateDestroyed = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                isDuplicateDestroyed = true;
                if (TryGetComponent<NetworkManager>(out var dupNet))
                {
                    dupNet.enabled = false;
                }
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            // Tự động nhận diện IP Wi-Fi cục bộ
            ipAddress = WifiNetworkHelper.GetLocalIPAddress();

            if (NetworkManager.Singleton == null)
            {
                Debug.LogError("[GameNetworkManager] Không tìm thấy NetworkManager trong Scene! Hãy thêm component NetworkManager.");
                return;
            }

            EnsureCallbacksRegistered();
        }

        public void EnsureCallbacksRegistered()
        {
            if (NetworkManager.Singleton == null) return;

            if (networkTickRate > 0 && NetworkManager.Singleton.NetworkConfig != null)
            {
                NetworkManager.Singleton.NetworkConfig.TickRate = networkTickRate;
            }

            if (NetworkManager.Singleton.NetworkConfig != null)
            {
                NetworkManager.Singleton.NetworkConfig.ConnectionApproval = true;
            }

            NetworkManager.Singleton.ConnectionApprovalCallback -= ApprovalCheck;
            NetworkManager.Singleton.ConnectionApprovalCallback += ApprovalCheck;

            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;

            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }

        /// <summary>
        /// Khởi tạo Host an toàn với cơ chế tự động dọn dẹp phiên cũ và tự động chuyển đổi cổng UDP dự phòng (7777..7785)
        /// nếu cổng 7777 đang bị chiếm dụng bởi tiến trình khác hoặc Editor.
        /// </summary>
        public bool TryStartHostWithFallback(string preferredIp, out ushort activePort)
        {
            activePort = port > 0 ? port : (ushort)7777;
            if (NetworkManager.Singleton == null) return false;

            EnsureCallbacksRegistered();

            if (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer)
            {
                return true;
            }

            if (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsClient || NetworkManager.Singleton.ShutdownInProgress)
            {
                try
                {
                    NetworkManager.Singleton.Shutdown(true);
                    NetworkManager.Singleton.NetworkConfig?.NetworkTransport?.Shutdown();
                }
                catch (System.Exception) { }
            }

            string safeIp = string.IsNullOrWhiteSpace(preferredIp) ? WifiNetworkHelper.GetLocalIPAddress() : preferredIp.Trim();
            if (string.IsNullOrWhiteSpace(safeIp)) safeIp = "127.0.0.1";

            UnityTransport utp = NetworkManager.Singleton.NetworkConfig?.NetworkTransport as UnityTransport;
            ushort[] candidatePorts = new ushort[] { 7777, 7778, 7779, 7780, 7781, 7782, 7783, 7784, 7785, 0 };

            if (utp != null)
            {
                foreach (ushort candidate in candidatePorts)
                {
                    try
                    {
                        utp.Shutdown();
                        utp.SetConnectionData(safeIp, candidate, "0.0.0.0");
                        if (NetworkManager.Singleton.StartHost())
                        {
                            activePort = candidate == 0 ? (ushort)7777 : candidate;
                            port = activePort;
                            ipAddress = safeIp;
                            Debug.Log($"[GameNetworkManager] Khởi tạo Host thành công tại {safeIp}:{activePort} (Listen: 0.0.0.0)");
                            return true;
                        }
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogWarning($"[GameNetworkManager] Thử cổng {candidate} thất bại: {ex.Message}");
                    }
                }

                // Fallback cuối cùng: bind loopback 127.0.0.1
                foreach (ushort candidate in new ushort[] { 7777, 7778, 0 })
                {
                    try
                    {
                        utp.Shutdown();
                        utp.SetConnectionData("127.0.0.1", candidate, "127.0.0.1");
                        if (NetworkManager.Singleton.StartHost())
                        {
                            activePort = candidate == 0 ? (ushort)7777 : candidate;
                            port = activePort;
                            ipAddress = safeIp;
                            Debug.Log($"[GameNetworkManager] Khởi tạo Host (Loopback Fallback) thành công tại 127.0.0.1:{activePort}");
                            return true;
                        }
                    }
                    catch (System.Exception) { }
                }
            }
            else
            {
                if (NetworkManager.Singleton.StartHost())
                {
                    return true;
                }
            }

            return false;
        }

        private void OnDestroy()
        {
            if (isDuplicateDestroyed) return;
            if (Instance == this) Instance = null;

            if (WifiNetworkDiscovery.HasInstance)
            {
                WifiNetworkDiscovery.Instance.StopAllDiscovery();
            }

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.ConnectionApprovalCallback -= ApprovalCheck;
                NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            }
        }

        /// <summary>
        /// Duyệt quyền kết nối: Từ chối nếu phòng đã đủ 8 người và tắt cơ chế tự sinh Player mặc định của NGO
        /// để chúng ta chủ động sinh xe tại đúng ô xuất phát.
        /// </summary>
        private void ApprovalCheck(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            // Kiểm tra sĩ số phòng
            if (NetworkManager.Singleton.ConnectedClientsIds.Count >= maxPlayers)
            {
                response.Approved = false;
                response.Reason = $"Phòng thi đấu đã đầy ({maxPlayers}/{maxPlayers} người chơi)!";
                response.Pending = false;
                return;
            }

            response.Approved = true;
            response.CreatePlayerObject = false; // Tắt auto-spawn mặc định để tự quản lý
            response.Pending = false;
        }

        /// <summary>
        /// Chạy trên Server/Host khi một Client kết nối thành công vào phòng.
        /// </summary>
        private void OnClientConnected(ulong clientId)
        {
            // Chỉ Server mới có quyền Instantiate và Spawn NetworkObject
            if (!NetworkManager.Singleton.IsServer) return;

            // Nếu có LobbyManager hoặc GameSceneLoader quản lý vòng đời chuyển cảnh, xe sẽ được spawn khi vào đường đua
            if (LobbyManager.Instance != null || Worlzz.SceneManagement.GameSceneLoader.Instance != null)
            {
                return;
            }

            if (carPrefab == null)
            {
                Debug.LogError("[GameNetworkManager] Chưa gán Car Prefab trong Inspector!");
                return;
            }

            int slotIndex = spawnedCars.Count;
            GetSpawnPose(slotIndex, out Vector3 spawnPos, out Quaternion spawnRot);

            // Sinh xe tại vị trí xuất phát
            GameObject carInstance = Instantiate(carPrefab, spawnPos, spawnRot);
            NetworkObject netObj = carInstance.GetComponent<NetworkObject>();

            if (netObj != null)
            {
                // Cấp quyền sở hữu xe cho clientId này
                netObj.SpawnAsPlayerObject(clientId, true);
                spawnedCars[clientId] = carInstance;
                Debug.Log($"[GameNetworkManager] Đã spawn xe cho Client [{clientId}] tại ô {slotIndex + 1} ({spawnPos}).");
            }
            else
            {
                Debug.LogError("[GameNetworkManager] Car Prefab thiếu component NetworkObject!");
            }
        }

        /// <summary>
        /// Thu dọn xe khi người chơi rời khỏi phòng.
        /// </summary>
        private void OnClientDisconnected(ulong clientId)
        {
            if (!NetworkManager.Singleton.IsServer) return;

            if (spawnedCars.TryGetValue(clientId, out GameObject car))
            {
                if (car != null && car.TryGetComponent<NetworkObject>(out var netObj))
                {
                    netObj.Despawn(true);
                }
                spawnedCars.Remove(clientId);
                Debug.Log($"[GameNetworkManager] Đã thu hồi xe của Client [{clientId}].");
            }
        }

        /// <summary>
        /// Tính toán vị trí và góc quay xuất phát theo thứ tự vào phòng hoặc hồi sinh.
        /// Ưu tiên lấy từ mảng spawnPoints; nếu chưa gán thì tự tính toán lưới xuất phát 2 hàng sole (F1 grid).
        /// </summary>
        public void GetSpawnPose(int slotIndex, out Vector3 position, out Quaternion rotation)
        {
            if (spawnPoints != null && spawnPoints.Length > 0 && slotIndex < spawnPoints.Length)
            {
                Transform point = spawnPoints[slotIndex];
                if (point != null)
                {
                    position = point.position;
                    rotation = point.rotation;
                    return;
                }
            }

            // Lưới xuất phát sole tự động (2 cột: Trái x=-2, Phải x=2; khoảng cách hàng y=-3.5)
            int col = slotIndex % 2;
            int row = slotIndex / 2;
            float xOffset = (col == 0) ? -2f : 2f;
            float yOffset = -(row * 3.5f) - (col * 1.5f); // Sole so le giữa 2 cột

            position = new Vector3(xOffset, yOffset, 0f);
            rotation = Quaternion.identity; // Hướng lên trên (Vector3.up)
        }

        /// <summary>
        /// Cấu hình Transport cho Host: Lắng nghe trên 0.0.0.0 để chấp nhận kết nối từ mọi máy trên cùng mạng Wi-Fi.
        /// </summary>
        public void ConfigureHostTransport(ushort hostPort = 7777)
        {
            port = hostPort;
            ipAddress = WifiNetworkHelper.GetLocalIPAddress();
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
            {
                utp.SetConnectionData(ipAddress, port, "0.0.0.0");
                Debug.Log($"[GameNetworkManager] Cấu hình Host Wi-Fi: IP={ipAddress}, Port={port}, ListenAddress=0.0.0.0");
            }
        }

        /// <summary>
        /// Cấu hình Transport cho Client kết nối tới máy chủ Wi-Fi.
        /// </summary>
        public void ConfigureClientTransport(string targetIp, ushort targetPort = 7777)
        {
            ipAddress = string.IsNullOrEmpty(targetIp) ? "127.0.0.1" : targetIp.Trim();
            port = targetPort;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
            {
                utp.SetConnectionData(ipAddress, port);
                Debug.Log($"[GameNetworkManager] Cấu hình Client Wi-Fi: Kết nối tới {ipAddress}:{port}");
            }
        }

        private void SetTransportConnectionData()
        {
            if (NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
            {
                utp.SetConnectionData(ipAddress, port, "0.0.0.0");
            }
        }

        #region GUI Menu Điều khiển
        [Header("Debug IMGUI Overlay")]
        [SerializeField] private bool showDebugGUI = false;

        private void OnGUI()
        {
            if (!showDebugGUI) return;
            if (NetworkManager.Singleton == null) return;

            GUILayout.BeginArea(new Rect(15, 15, 340, 390));
            GUI.Box(new Rect(0, 0, 340, 390), string.Empty);

            GUILayout.BeginVertical("box");
            GUILayout.Label("<size=16><b>🏎️ WORLZZ CAR COMBAT (WI-FI)</b></size>");
            GUILayout.Label($"IP Wi-Fi của máy: <color=yellow><b>{WifiNetworkHelper.GetLocalIPAddress()}</b></color>");
            GUILayout.Label($"Hỗ trợ tối đa: {maxPlayers} người chơi (2D Top-Down)");
            GUILayout.Space(6);

            // Khi chưa kết nối vào phòng nào
            if (!NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsServer)
            {
                GUILayout.Label("<b>Cấu hình mạng Wi-Fi:</b>");
                GUILayout.BeginHorizontal();
                GUILayout.Label("Host IP:", GUILayout.Width(60));
                ipAddress = GUILayout.TextField(ipAddress);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Port:", GUILayout.Width(60));
                string portStr = GUILayout.TextField(port.ToString());
                if (ushort.TryParse(portStr, out ushort parsedPort)) port = parsedPort;
                GUILayout.EndHorizontal();

                GUILayout.Space(8);

                // Nút CHƠI ĐƠN VỚI BOT
                GUI.backgroundColor = new Color(1f, 0.85f, 0.2f);
                if (GUILayout.Button("<b>🏎️ CHƠI ĐƠN VỚI BOT (QUICK RACE)</b>", GUILayout.Height(36)))
                {
                    ConfigureHostTransport(port);
                    NetworkManager.Singleton.StartHost();
                }

                // Nút TẠO PHÒNG CO-OP QUA WI-FI
                GUI.backgroundColor = new Color(0.3f, 0.9f, 0.4f);
                if (GUILayout.Button("<b>1. TẠO PHÒNG CO-OP (HOST WI-FI)</b>", GUILayout.Height(34)))
                {
                    ConfigureHostTransport(port);
                    if (NetworkManager.Singleton.StartHost())
                    {
                        WifiNetworkDiscovery.Instance?.StartBroadcasting($"Phòng Co-op {ipAddress}", port, "Grand Prix", true);
                    }
                }

                // Nút THAM GIA PHÒNG WI-FI
                GUI.backgroundColor = new Color(0.3f, 0.7f, 1f);
                if (GUILayout.Button("<b>2. THAM GIA QUA WI-FI (START CLIENT)</b>", GUILayout.Height(34)))
                {
                    ConfigureClientTransport(ipAddress, port);
                    NetworkManager.Singleton.StartClient();
                }

                // Nút CÀI ĐẶT
                GUI.backgroundColor = Color.white;
                if (GUILayout.Button("⚙️ Cài đặt (Settings)", GUILayout.Height(26)))
                {
                    Worlzz.UI.SettingsMenuUI.Instance?.Toggle();
                }
            }
            // Khi đã kết nối (Đang là Host hoặc Client)
            else
            {
                string role = NetworkManager.Singleton.IsHost ? "HOST (Máy chủ Wi-Fi)" :
                              NetworkManager.Singleton.IsServer ? "DEDICATED SERVER" : "CLIENT (Khách Wi-Fi)";

                int currentCount = NetworkManager.Singleton.ConnectedClientsIds.Count;
                ulong myId = NetworkManager.Singleton.LocalClientId;

                GUILayout.Label($"<b>Trạng thái:</b> <color=yellow>{role}</color>");
                GUILayout.Label($"<b>ID Cục bộ:</b> Client [{myId}]");
                GUILayout.Label($"<b>Số người trong phòng:</b> <color=cyan>{currentCount}/{maxPlayers}</color>");

                GUILayout.Space(12);

                GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
                if (GUILayout.Button("<b>RỜI PHÒNG (DISCONNECT)</b>", GUILayout.Height(36)))
                {
                    WifiNetworkDiscovery.Instance?.StopAllDiscovery();
                    NetworkManager.Singleton.Shutdown();
                }
            }

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }
        #endregion
    }
}
