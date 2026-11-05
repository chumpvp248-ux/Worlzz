using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace Worlzz.Network
{
    /// <summary>
    /// Hệ thống tự động phát hiện phòng chơi (LAN / Wi-Fi Room Discovery) qua UDP Broadcast.
    /// - Host phát tín hiệu định kỳ mỗi 1.0 giây tới địa chỉ broadcast 255.255.255.255:7778.
    /// - Client trên cùng mạng Wi-Fi lắng nghe và tự động hiển thị danh sách phòng chờ.
    /// - Cho phép người chơi kết nối vào phòng chỉ với 1 click mà không cần gõ địa chỉ IP thủ công.
    /// </summary>
    public class WifiNetworkDiscovery : MonoBehaviour
    {
        public const ushort BROADCAST_PORT = 7778;
        private const string BEACON_HEADER = "WORLZZ_BEACON";
        private const float ROOM_TIMEOUT_SECONDS = 3.5f;

        [System.Serializable]
        public class DiscoveredRoom
        {
            public string RoomName;
            public string HostIP;
            public ushort Port;
            public string TrackName;
            public int CurrentPlayers;
            public int MaxPlayers;
            public bool IsCoop;
            public float LastSeenTime;

            public string DisplayKey => $"{HostIP}:{Port}";
        }

        private static WifiNetworkDiscovery instance;
        private static bool isApplicationQuitting = false;

        public static bool HasInstance => instance != null;

        public static WifiNetworkDiscovery Instance
        {
            get
            {
                if (isApplicationQuitting) return null;
                if (instance == null)
                {
                    instance = UnityEngine.Object.FindAnyObjectByType<WifiNetworkDiscovery>();
                    if (instance == null && Application.isPlaying)
                    {
                        GameObject go = new GameObject("WifiNetworkDiscovery");
                        instance = go.AddComponent<WifiNetworkDiscovery>();
                        DontDestroyOnLoad(go);
                    }
                }
                return instance;
            }
            private set => instance = value;
        }

        public event Action<List<DiscoveredRoom>> OnRoomsUpdated;
        public IReadOnlyList<DiscoveredRoom> DiscoveredRooms => discoveredRoomsList;

        private readonly Dictionary<string, DiscoveredRoom> discoveredRoomsMap = new Dictionary<string, DiscoveredRoom>();
        private readonly List<DiscoveredRoom> discoveredRoomsList = new List<DiscoveredRoom>();
        private readonly Queue<DiscoveredRoom> incomingRoomsQueue = new Queue<DiscoveredRoom>();
        private readonly object queueLock = new object();

        // Broadcast State (Host)
        private UdpClient broadcastSender;
        private Coroutine broadcastCoroutine;
        private string currentRoomName = "Phòng Đua Worlzz";
        private ushort currentGamePort = 7777;
        private string currentTrackName = "Grand Prix Circuit";
        private int currentPlayers = 1;
        private int maxPlayers = 8;
        private bool isCoopMode = true;
        private bool isBroadcasting = false;

        // Listener State (Client)
        private UdpClient broadcastListener;
        private bool isListening = false;
        private float lastPruneTime = 0f;

        public bool IsBroadcasting => isBroadcasting;
        public bool IsListening => isListening;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnApplicationQuit()
        {
            isApplicationQuitting = true;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            StopAllDiscovery();
        }

        private void Update()
        {
            // Xử lý các gói tin nhận từ background thread trên main thread của Unity
            bool hasNewRooms = false;
            lock (queueLock)
            {
                while (incomingRoomsQueue.Count > 0)
                {
                    DiscoveredRoom room = incomingRoomsQueue.Dequeue();
                    discoveredRoomsMap[room.DisplayKey] = room;
                    hasNewRooms = true;
                }
            }

            // Dọn dẹp phòng đã offline (quá 3.5 giây không nhận được beacon)
            if (isListening && Time.time - lastPruneTime > 1.0f)
            {
                lastPruneTime = Time.time;
                List<string> expiredKeys = new List<string>();

                foreach (var kvp in discoveredRoomsMap)
                {
                    if (Time.time - kvp.Value.LastSeenTime > ROOM_TIMEOUT_SECONDS)
                    {
                        expiredKeys.Add(kvp.Key);
                    }
                }

                if (expiredKeys.Count > 0)
                {
                    for (int i = 0; i < expiredKeys.Count; i++)
                    {
                        discoveredRoomsMap.Remove(expiredKeys[i]);
                    }
                    hasNewRooms = true;
                }
            }

            if (hasNewRooms)
            {
                discoveredRoomsList.Clear();
                discoveredRoomsList.AddRange(discoveredRoomsMap.Values);
                OnRoomsUpdated?.Invoke(discoveredRoomsList);
            }
        }

        #region 1. Host Broadcaster
        /// <summary>
        /// Host bắt đầu phát tín hiệu UDP Broadcast quảng bá phòng trên mạng Wi-Fi.
        /// </summary>
        public void StartBroadcasting(string roomName, ushort gamePort, string trackName, bool isCoop, int initialPlayers = 1, int maxSlots = 8)
        {
            StopBroadcasting();

            currentRoomName = roomName;
            currentGamePort = gamePort;
            currentTrackName = trackName;
            isCoopMode = isCoop;
            currentPlayers = initialPlayers;
            maxPlayers = maxSlots;

            try
            {
                broadcastSender = new UdpClient();
                broadcastSender.EnableBroadcast = true;
                isBroadcasting = true;

                broadcastCoroutine = StartCoroutine(BroadcastRoutine());
                Debug.Log($"[WifiDiscovery] Bắt đầu Broadcast phòng '{currentRoomName}' trên cổng UDP {BROADCAST_PORT} (Co-op: {isCoopMode}).");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WifiDiscovery] Không thể khởi tạo UDP Broadcast: {ex.Message}");
                isBroadcasting = false;
            }
        }

        public void UpdateBeaconData(int players, string trackName, bool isCoop)
        {
            currentPlayers = players;
            currentTrackName = trackName;
            isCoopMode = isCoop;
        }

        public void StopBroadcasting()
        {
            isBroadcasting = false;
            if (broadcastCoroutine != null)
            {
                StopCoroutine(broadcastCoroutine);
                broadcastCoroutine = null;
            }

            if (broadcastSender != null)
            {
                try { broadcastSender.Close(); } catch { }
                broadcastSender = null;
            }
        }

        private IEnumerator BroadcastRoutine()
        {
            IPEndPoint endPoint = new IPEndPoint(IPAddress.Broadcast, BROADCAST_PORT);

            while (isBroadcasting && broadcastSender != null)
            {
                try
                {
                    string localIp = WifiNetworkHelper.GetLocalIPAddress();
                    // Định dạng gói tin: BEACON|RoomName|HostIP|Port|TrackName|CurrentPlayers|MaxPlayers|IsCoop
                    string beaconMessage = $"{BEACON_HEADER}|{currentRoomName}|{localIp}|{currentGamePort}|{currentTrackName}|{currentPlayers}|{maxPlayers}|{(isCoopMode ? 1 : 0)}";
                    byte[] bytes = Encoding.UTF8.GetBytes(beaconMessage);
                    broadcastSender.Send(bytes, bytes.Length, endPoint);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[WifiDiscovery] Lỗi gửi Beacon UDP: {ex.Message}");
                }

                yield return new WaitForSeconds(1.0f);
            }
        }
        #endregion

        #region 2. Client Listener / Scanner
        /// <summary>
        /// Client bắt đầu quét và lắng nghe các phòng chơi đang mở trên mạng Wi-Fi.
        /// </summary>
        public void StartListening()
        {
            StopListening();

            lock (queueLock)
            {
                incomingRoomsQueue.Clear();
            }
            discoveredRoomsMap.Clear();
            discoveredRoomsList.Clear();

            try
            {
                broadcastListener = new UdpClient();
                broadcastListener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                broadcastListener.Client.Bind(new IPEndPoint(IPAddress.Any, BROADCAST_PORT));

                isListening = true;
                broadcastListener.BeginReceive(OnUdpPacketReceived, null);
                Debug.Log($"[WifiDiscovery] Bắt đầu quét phòng Wi-Fi trên cổng UDP {BROADCAST_PORT}...");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WifiDiscovery] Không thể mở cổng nghe UDP {BROADCAST_PORT}: {ex.Message}");
                isListening = false;
            }
        }

        public void StopListening()
        {
            isListening = false;
            if (broadcastListener != null)
            {
                try { broadcastListener.Close(); } catch { }
                broadcastListener = null;
            }
        }

        private void OnUdpPacketReceived(IAsyncResult ar)
        {
            if (!isListening || broadcastListener == null) return;

            try
            {
                IPEndPoint remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
                byte[] bytes = broadcastListener.EndReceive(ar, ref remoteEndPoint);

                if (bytes != null && bytes.Length > 0)
                {
                    string message = Encoding.UTF8.GetString(bytes);
                    ParseBeaconMessage(message, remoteEndPoint.Address.ToString());
                }

                // Tiếp tục nhận gói tin tiếp theo
                if (isListening && broadcastListener != null)
                {
                    broadcastListener.BeginReceive(OnUdpPacketReceived, null);
                }
            }
            catch (ObjectDisposedException) { }
            catch (Exception ex)
            {
                if (isListening)
                {
                    Debug.LogWarning($"[WifiDiscovery] Lỗi nhận gói tin UDP: {ex.Message}");
                }
            }
        }

        private void ParseBeaconMessage(string message, string senderIp)
        {
            if (string.IsNullOrEmpty(message) || !message.StartsWith(BEACON_HEADER)) return;

            string[] tokens = message.Split('|');
            if (tokens.Length < 8) return;

            // tokens[0] = WORLZZ_BEACON
            // tokens[1] = RoomName
            // tokens[2] = HostIP
            // tokens[3] = Port
            // tokens[4] = TrackName
            // tokens[5] = CurrentPlayers
            // tokens[6] = MaxPlayers
            // tokens[7] = IsCoop

            string roomName = tokens[1];
            string hostIp = !string.IsNullOrEmpty(tokens[2]) ? tokens[2] : senderIp;
            if (!ushort.TryParse(tokens[3], out ushort port)) port = 7777;
            string track = tokens[4];
            if (!int.TryParse(tokens[5], out int curPlayers)) curPlayers = 1;
            if (!int.TryParse(tokens[6], out int maxSlots)) maxSlots = 8;
            bool isCoop = tokens[7] == "1";

            DiscoveredRoom room = new DiscoveredRoom
            {
                RoomName = roomName,
                HostIP = hostIp,
                Port = port,
                TrackName = track,
                CurrentPlayers = curPlayers,
                MaxPlayers = maxSlots,
                IsCoop = isCoop,
                LastSeenTime = Time.time
            };

            lock (queueLock)
            {
                incomingRoomsQueue.Enqueue(room);
            }
        }
        #endregion

        public void StopAllDiscovery()
        {
            StopBroadcasting();
            StopListening();
        }
    }
}
