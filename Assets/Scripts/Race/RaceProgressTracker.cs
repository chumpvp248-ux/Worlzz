using System;
using Unity.Netcode;
using UnityEngine;

namespace Worlzz.Race
{
    /// <summary>
    /// Gắn trên mỗi xe để theo dõi tiến độ đua, số vòng (Lap), thứ hạng (Rank)
    /// và ngăn ngừa hành vi gian lận đi tắt hoặc đi lùi chiều.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class RaceProgressTracker : NetworkBehaviour
    {
        [Header("Race Rules")]
        [Tooltip("Số vòng đua tối đa cần hoàn thành để về đích.")]
        [SerializeField] private int maxLaps = 3;

        [Header("Network Synchronized State")]
        public NetworkVariable<int> currentLap = new NetworkVariable<int>(
            1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public NetworkVariable<int> currentRank = new NetworkVariable<int>(
            1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public NetworkVariable<bool> isFinished = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public NetworkVariable<bool> isWrongWay = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private int offlineLap = 1;
        private int offlineRank = 1;
        private bool offlineFinished = false;
        private bool offlineWrongWay = false;

        // State trên Server
        private int lastCheckpointIndex = -1;
        private float distanceToNext;
        private float finishTime;

        // Events
        public event Action<int> OnLapCompleted;
        public event Action<int> OnRaceFinished; // (finalRank)

        public int CurrentLap => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? currentLap.Value : offlineLap;
        public int CurrentRank => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? currentRank.Value : offlineRank;
        public int MaxLaps => maxLaps;
        public bool IsFinished => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? isFinished.Value : offlineFinished;
        public bool IsWrongWay => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? isWrongWay.Value : offlineWrongWay;
        public float DistanceToNext => distanceToNext;
        public float FinishTime => finishTime;

        /// <summary>
        /// Điểm số tiến độ tổng hợp dùng để sắp xếp thứ hạng theo thời gian thực:
        /// - Vòng cao hơn luôn đứng trước.
        /// - Cùng vòng: Checkpoint cao hơn đứng trước.
        /// - Cùng Checkpoint: Xe nào gần Checkpoint tiếp theo hơn đứng trước (-khoảng cách).
        /// </summary>
        public float ProgressScore { get; private set; }

        private void Start()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                offlineLap = 1;
                offlineRank = 1;
                offlineFinished = false;
                offlineWrongWay = false;
                lastCheckpointIndex = -1;

                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.RegisterRacer(this);
                }
            }
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.UnregisterRacer(this);
                }
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer)
            {
                currentLap.Value = 1;
                currentRank.Value = 1;
                isFinished.Value = false;
                isWrongWay.Value = false;
                lastCheckpointIndex = -1;

                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.RegisterRacer(this);
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();

            if (IsServer && RaceManager.Instance != null)
            {
                RaceManager.Instance.UnregisterRacer(this);
            }
        }

        private void Update()
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;

            UpdateProgressScore();
        }

        /// <summary>
        /// Tính toán khoảng cách đến Checkpoint tiếp theo và tổng điểm tiến độ.
        /// </summary>
        private void UpdateProgressScore()
        {
            if (RaceManager.Instance == null || RaceManager.Instance.TotalCheckpoints == 0) return;

            int totalCheckpoints = RaceManager.Instance.TotalCheckpoints;
            int nextIndex = (lastCheckpointIndex + 1) % totalCheckpoints;

            TrackCheckpoint nextCp = RaceManager.Instance.GetCheckpoint(nextIndex);
            if (nextCp != null)
            {
                distanceToNext = Vector2.Distance(transform.position, nextCp.transform.position);

                // Kiểm tra xem mũi xe có đang quay ngược với hướng đường đua không
                Vector2 forwardToCheckpoint = ((Vector2)nextCp.transform.position - (Vector2)transform.position).normalized;
                float alignment = Vector2.Dot(transform.up, forwardToCheckpoint);
                if (alignment < -0.4f && lastCheckpointIndex != -1 && !IsFinished)
                {
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening) isWrongWay.Value = true;
                    else offlineWrongWay = true;
                }
                else if (alignment > 0.1f && IsWrongWay)
                {
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening) isWrongWay.Value = false;
                    else offlineWrongWay = false;
                }
            }

            if (IsFinished)
            {
                // Người đã về đích giữ nguyên điểm số cao nhất theo thứ tự về đích
                ProgressScore = 100_000_000f - finishTime;
            }
            else
            {
                int effectiveLap = CurrentLap;
                int effectiveCp = Mathf.Max(0, lastCheckpointIndex);
                ProgressScore = (effectiveLap * 1_000_000f) + (effectiveCp * 10_000f) - distanceToNext;
            }
        }

        /// <summary>
        /// Xử lý khi xe đi qua một Checkpoint.
        /// Ngăn ngừa gian lận bỏ bước hoặc đi lùi.
        /// </summary>
        public void OnPassCheckpoint(TrackCheckpoint checkpoint)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || IsFinished) return;

            int cpIndex = checkpoint.CheckpointIndex;
            int totalCheckpoints = RaceManager.Instance != null ? RaceManager.Instance.TotalCheckpoints : 1;

            // Nếu xe mới bắt đầu xuất phát và đi qua vạch số 0
            if (lastCheckpointIndex == -1)
            {
                if (cpIndex == 0)
                {
                    lastCheckpointIndex = 0;
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening) isWrongWay.Value = false;
                    else offlineWrongWay = false;
                }
                return;
            }

            int expectedIndex = (lastCheckpointIndex + 1) % totalCheckpoints;

            // Đúng trình tự: Đi qua Checkpoint tiếp theo hợp lệ
            if (cpIndex == expectedIndex)
            {
                // Nếu hoàn thành đủ 1 vòng (đi qua lại vạch đích 0)
                if (cpIndex == 0)
                {
                    int nextLap = CurrentLap + 1;
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                    {
                        currentLap.Value = nextLap;
                    }
                    else
                    {
                        offlineLap = nextLap;
                    }

                    OnLapCompleted?.Invoke(nextLap);

                    // Đã chạy đủ số vòng quy định -> Hoàn thành cuộc đua!
                    if (nextLap > maxLaps)
                    {
                        if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                        {
                            currentLap.Value = maxLaps;
                            isFinished.Value = true;
                        }
                        else
                        {
                            offlineLap = maxLaps;
                            offlineFinished = true;
                        }

                        finishTime = Time.time;
                        OnRaceFinished?.Invoke(CurrentRank);
                        ulong myId = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0;
                        Debug.Log($"[Race] Xe [{myId}] đã HOÀN THÀNH CUỘC ĐUA ở vị trí #{CurrentRank}!");
                    }
                }

                lastCheckpointIndex = cpIndex;
                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening) isWrongWay.Value = false;
                else offlineWrongWay = false;
            }
            // Đi lùi: Cán vào Checkpoint ngay phía sau
            else if (cpIndex == (lastCheckpointIndex - 1 + totalCheckpoints) % totalCheckpoints)
            {
                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening) isWrongWay.Value = true;
                else offlineWrongWay = true;
                ulong myId = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0;
                Debug.LogWarning($"[Race] Xe [{myId}] đang ĐI NGƯỢC CHIỀU!");
            }
            // Đi tắt / gian lận: Nhảy cóc checkpoint -> Bỏ qua không công nhận
        }

        /// <summary>
        /// Gán thứ hạng do RaceManager tính toán từ Server.
        /// </summary>
        public void SetRank(int rank)
        {
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                if (IsServer) currentRank.Value = rank;
            }
            else
            {
                offlineRank = rank;
            }
        }

        #region HUD Hiển Thị Thứ Hạng & Vòng Đua
        [Header("Debug IMGUI Overlay")]
        [SerializeField] private bool showDebugGUI = false;

        private void OnGUI()
        {
            if (!showDebugGUI) return;

            // Chỉ vẽ HUD trên màn hình của người sở hữu xe này
            bool isLocal = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsOwner : true;
            if (!isLocal) return;

            // Bảng thứ hạng góc trên bên trái
            float x = 20f;
            float y = 20f;
            float width = 230f;
            float height = 95f;

            GUI.Box(new Rect(x, y, width, height), string.Empty);
            GUILayout.BeginArea(new Rect(x + 10, y + 8, width - 20, height - 16));

            int rank = currentRank.Value;
            string rankSuffix = (rank == 1) ? "st" : (rank == 2) ? "nd" : (rank == 3) ? "rd" : "th";

            // Đổi màu thứ hạng: Hạng 1 (Vàng), Hạng 2-3 (Xanh sáng), Hạng khác (Trắng)
            Color rankColor = (rank == 1) ? new Color(1f, 0.85f, 0.2f) :
                              (rank <= 3) ? new Color(0.3f, 0.9f, 1f) : Color.white;

            GUI.color = rankColor;
            GUILayout.Label($"<size=22><b>🏆 HẠNG: {rank}{rankSuffix} / 8</b></size>");
            GUI.color = Color.white;

            string lapText = isFinished.Value ? "<color=green>ĐÃ HOÀN THÀNH!</color>" : $"{currentLap.Value} / {maxLaps}";
            GUILayout.Label($"<size=14><b>🏁 VÒNG ĐUA: {lapText}</b></size>");

            GUILayout.EndArea();

            // Cảnh báo ĐI NGƯỢC CHIỀU nhấp nháy giữa màn hình
            if (isWrongWay.Value && !isFinished.Value)
            {
                if (Mathf.PingPong(Time.time * 4f, 1f) > 0.4f)
                {
                    float warnWidth = 400f;
                    float warnHeight = 50f;
                    float warnX = (Screen.width - warnWidth) / 2f;
                    float warnY = 120f;

                    GUI.color = Color.red;
                    GUI.Box(new Rect(warnX, warnY, warnWidth, warnHeight), string.Empty);
                    GUI.Label(new Rect(warnX, warnY + 10, warnWidth, 30),
                        "<size=18><b>⚠️ CẢNH BÁO: ĐI NGƯỢC CHIỀU! QUAY LẠI! ⚠️</b></size>",
                        new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                    GUI.color = Color.white;
                }
            }

            // Banner chúc mừng về đích
            if (isFinished.Value)
            {
                float winWidth = 460f;
                float winHeight = 70f;
                float winX = (Screen.width - winWidth) / 2f;
                float winY = 110f;

                GUI.color = new Color(0.2f, 1f, 0.3f);
                GUI.Box(new Rect(winX, winY, winWidth, winHeight), string.Empty);
                GUI.Label(new Rect(winX, winY + 12, winWidth, 45),
                    $"<size=20><b>🏁 BẠN ĐÃ CÁN ĐÍCH Ở VỊ TRÍ HẠNG {rank}! 🏁</b></size>",
                    new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                GUI.color = Color.white;
            }
        }
        #endregion
    }
}
