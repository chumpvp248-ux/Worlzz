using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using Worlzz.Network;

namespace Worlzz.Race
{
    public enum MatchState : byte
    {
        Waiting = 0,        // Đang chờ trong phòng hoặc xếp hàng
        Countdown = 1,      // Đang đếm ngược 3 - 2 - 1 - GO!
        Racing = 2,         // Cuộc đua đang diễn ra kịch tính
        FinalCountdown = 3, // Người đầu tiên đã về đích, 30s cho các xe còn lại
        Results = 4         // Hiển thị bảng tổng kết kết quả ván đấu
    }

    /// <summary>
    /// Singleton quản lý toàn bộ vòng đời cuộc đua trên Server:
    /// - Quản lý Checkpoints, thứ tự xếp hạng (0.2s).
    /// - Khóa điều khiển đếm ngược 3-2-1-GO xuất phát.
    /// - Kích hoạt 30s đếm ngược khi có xe đầu tiên về đích.
    /// - Theo dõi số Kills và hiển thị bảng tổng kết kết quả thi đấu.
    /// </summary>
    public class RaceManager : NetworkBehaviour
    {
        public static RaceManager Instance { get; private set; }

        [Header("Track Configuration")]
        [SerializeField] private TrackCheckpoint[] checkpoints;

        [Header("Match Settings")]
        [SerializeField] private float rankingUpdateInterval = 0.2f;
        [SerializeField] private float postWinnerTimeout = 30f; // 30 giây cho các xe còn lại
        [SerializeField] private int maxRacers = 8;
        public int MaxRacers => maxRacers;
        public int ActiveRacerCount => activeRacers.Count > 0 ? activeRacers.Count : maxRacers;

        [Header("Synchronized Match State")]
        public NetworkVariable<MatchState> currentMatchState = new NetworkVariable<MatchState>(
            MatchState.Waiting,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public NetworkVariable<float> countdownTimer = new NetworkVariable<float>(
            3f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public NetworkVariable<float> finalCountdownTimer = new NetworkVariable<float>(
            30f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        // State trên Server
        private readonly List<RaceProgressTracker> activeRacers = new List<RaceProgressTracker>();
        private readonly Dictionary<ulong, int> playerKills = new Dictionary<ulong, int>();
        private float lastSortTime;
        private float raceStartTime;
        private ulong firstFinisherClientId = ulong.MaxValue;

        // Dữ liệu Leaderboard thời gian thực
        public struct LeaderboardEntry
        {
            public ulong ClientId;
            public int Rank;
            public int Lap;
            public bool IsFinished;
        }
        private readonly List<LeaderboardEntry> clientLeaderboard = new List<LeaderboardEntry>();

        // Dữ liệu Bảng tổng kết kết quả ván đấu
        public struct FinalResultEntry
        {
            public ulong ClientId;
            public int FinalRank;
            public int Kills;
            public float FinishTime;
            public bool IsFinished;
        }
        private readonly List<FinalResultEntry> finalResults = new List<FinalResultEntry>();

        public static event Action<List<FinalResultEntry>> OnMatchResultsReceived;
        public IReadOnlyList<FinalResultEntry> FinalResults => finalResults;

        private MatchState offlineMatchState = MatchState.Waiting;
        private float offlineCountdownTimer = 3f;
        private float offlineFinalCountdownTimer = 30f;

        public int TotalCheckpoints => checkpoints != null ? checkpoints.Length : 0;
        public bool CanDrive => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) 
            ? (currentMatchState.Value == MatchState.Racing || currentMatchState.Value == MatchState.FinalCountdown) 
            : (offlineMatchState == MatchState.Racing || offlineMatchState == MatchState.FinalCountdown);
        public MatchState CurrentState => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) 
            ? currentMatchState.Value 
            : offlineMatchState;
        public float CountdownTimer => (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            ? countdownTimer.Value
            : offlineCountdownTimer;
        public float FinalCountdownTimer => (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            ? finalCountdownTimer.Value
            : offlineFinalCountdownTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            InitializeCheckpoints();
            CarHealthAndCombat.OnPlayerKilledPlayer += HandlePlayerKilled;
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            CarHealthAndCombat.OnPlayerKilledPlayer -= HandlePlayerKilled;
            Worlzz.Audio.AudioManager.Instance?.ResetBgmPitch();
            if (Instance == this) Instance = null;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer)
            {
                currentMatchState.Value = MatchState.Waiting;
                playerKills.Clear();
                firstFinisherClientId = ulong.MaxValue;
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
        }

        private void InitializeCheckpoints()
        {
            if (checkpoints == null || checkpoints.Length == 0)
            {
                TrackCheckpoint[] found = FindObjectsByType<TrackCheckpoint>();
                Array.Sort(found, (a, b) => a.CheckpointIndex.CompareTo(b.CheckpointIndex));
                checkpoints = found;
            }
        }

        public TrackCheckpoint GetCheckpoint(int index)
        {
            if (checkpoints == null || checkpoints.Length == 0) return null;
            if (index >= 0 && index < checkpoints.Length) return checkpoints[index];
            return checkpoints[0];
        }

        public void RegisterRacer(RaceProgressTracker racer)
        {
            if (racer == null) return;
            if (!activeRacers.Contains(racer))
            {
                activeRacers.Add(racer);
                ulong racerId = racer.EffectiveRacerId;
                if (!playerKills.ContainsKey(racerId))
                {
                    playerKills[racerId] = 0;
                }
            }
        }

        public void UnregisterRacer(RaceProgressTracker racer)
        {
            activeRacers.Remove(racer);
        }

        private void HandlePlayerKilled(ulong victimId, ulong killerId)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;

            if (playerKills.ContainsKey(killerId))
            {
                playerKills[killerId]++;
            }
            else
            {
                playerKills[killerId] = 1;
            }

            Debug.Log($"[Combat Kill] Tay đua [{killerId}] đã tiêu diệt xe của [{victimId}]! (Tổng Kills: {playerKills[killerId]})");
        }

        #region Match Flow Control (Countdown & Ending)
        /// <summary>
        /// Bắt đầu đếm ngược 3 giây (3-2-1-GO) để khóa điều khiển xuất phát.
        /// </summary>
        public void StartCountdown()
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;
            StartCoroutine(CountdownRoutine());
        }

        private IEnumerator CountdownRoutine()
        {
            bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            if (isNet)
            {
                currentMatchState.Value = MatchState.Countdown;
                countdownTimer.Value = 3f;
            }
            else
            {
                offlineMatchState = MatchState.Countdown;
                offlineCountdownTimer = 3f;
            }

            while ((isNet ? countdownTimer.Value : offlineCountdownTimer) > 0f)
            {
                yield return new WaitForSeconds(1f);
                if (isNet) countdownTimer.Value -= 1f;
                else offlineCountdownTimer -= 1f;
            }

            // Kích hoạt xuất phát: Mở khóa điều khiển
            if (isNet) currentMatchState.Value = MatchState.Racing;
            else offlineMatchState = MatchState.Racing;

            raceStartTime = Time.time;
            Worlzz.GameModes.TimeTrialManager.Instance?.OnCountdownGo();
            Debug.Log("[Race] GO! CUỘC ĐUA CHÍNH THỨC BẮT ĐẦU!");
        }

        private void Update()
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;

            // Cập nhật thứ hạng trong mọi trạng thái trận đấu (Waiting, Countdown, Racing, FinalCountdown)
            // Trong lúc Countdown: Giúp xếp đúng thứ hạng trên lưới xuất phát cho người chơi ngay frame đầu
            bool isNet = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening);
            float interval = isNet ? Mathf.Max(0.06f, rankingUpdateInterval) : Mathf.Min(0.03f, rankingUpdateInterval);

            if (Time.time - lastSortTime >= interval)
            {
                lastSortTime = Time.time;
                UpdateRankings();
            }

            bool isArenaMode = Worlzz.GameModes.BattleArenaManager.Instance != null && Worlzz.GameModes.BattleArenaManager.Instance.IsArenaActive;
            if (CanDrive && !isArenaMode)
            {
                CheckFinalLap();
                CheckFirstFinisher();
            }
        }

        private bool hasTriggeredFinalLap = false;
        public static event Action OnFinalLapTriggered;

        private void CheckFinalLap()
        {
            if (hasTriggeredFinalLap || activeRacers.Count == 0) return;

            // Kiểm tra xe dẫn đầu hoặc bất kỳ xe nào đã bước vào vòng cuối
            for (int i = 0; i < activeRacers.Count; i++)
            {
                var racer = activeRacers[i];
                if (racer != null && racer.CurrentLap >= racer.MaxLaps)
                {
                    hasTriggeredFinalLap = true;
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                    {
                        TriggerFinalLapClientRpc();
                    }
                    else
                    {
                        ExecuteFinalLapEffects();
                    }
                    break;
                }
            }
        }

        [ClientRpc]
        private void TriggerFinalLapClientRpc()
        {
            ExecuteFinalLapEffects();
        }

        private void ExecuteFinalLapEffects()
        {
            Worlzz.Audio.AudioManager.Instance?.PlayFinalLapFanfare();
            Worlzz.Audio.AudioManager.Instance?.SetBgmPitch(1.16f);
            OnFinalLapTriggered?.Invoke();
            Debug.Log("[RaceManager] FINAL LAP! Đẩy nhịp BGM lên 1.16x");
        }

        private void UpdateRankings()
        {
            if (activeRacers.Count == 0) return;

            // Loại bỏ các xe null nếu có
            activeRacers.RemoveAll(r => r == null);
            if (activeRacers.Count == 0) return;

            // Sắp xếp thứ hạng với cơ chế Hysteresis chống rung giật
            SortRacersWithHysteresis();

            ulong[] clientIds = new ulong[activeRacers.Count];
            int[] ranks = new int[activeRacers.Count];
            int[] laps = new int[activeRacers.Count];
            bool[] finished = new bool[activeRacers.Count];

            for (int i = 0; i < activeRacers.Count; i++)
            {
                int rank = i + 1;
                activeRacers[i].SetRank(rank);

                clientIds[i] = activeRacers[i].EffectiveRacerId;
                ranks[i] = rank;
                laps[i] = activeRacers[i].CurrentLap;
                finished[i] = activeRacers[i].IsFinished;
            }

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                SyncLeaderboardClientRpc(clientIds, ranks, laps, finished);
            }
            else
            {
                clientLeaderboard.Clear();
                for (int i = 0; i < clientIds.Length; i++)
                {
                    clientLeaderboard.Add(new LeaderboardEntry
                    {
                        ClientId = clientIds[i],
                        Rank = ranks[i],
                        Lap = laps[i],
                        IsFinished = finished[i]
                    });
                }
            }
        }

        /// <summary>
        /// Sắp xếp danh sách xe với bộ lọc Hysteresis (ngưỡng trễ 0.35m) chống tình trạng
        /// nhảy thứ hạng loạn xạ hoặc rung lắc huy hiệu khi 2 xe chạy song song.
        /// </summary>
        private void SortRacersWithHysteresis()
        {
            if (activeRacers.Count <= 1) return;

            // Nếu đang trong trạng thái chờ hoặc đếm ngược, sắp xếp trực tiếp theo điểm tiến độ lưới xuất phát
            if (CurrentState == MatchState.Waiting || CurrentState == MatchState.Countdown)
            {
                activeRacers.Sort((a, b) => b.ProgressScore.CompareTo(a.ProgressScore));
                return;
            }

            // Hysteresis margin (mét): Để vượt xe phía trước thì điểm tiến độ phải lớn hơn ít nhất 0.35m
            const float overtakeMargin = 0.35f;

            for (int i = 0; i < activeRacers.Count - 1; i++)
            {
                for (int j = 0; j < activeRacers.Count - i - 1; j++)
                {
                    var higher = activeRacers[j];
                    var lower = activeRacers[j + 1];

                    if (higher == null || lower == null) continue;

                    bool shouldSwap = false;

                    // 1. Xe sau đã về đích nhưng xe trước chưa -> Hoán đổi ngay lập tức
                    if (lower.IsFinished && !higher.IsFinished)
                    {
                        shouldSwap = true;
                    }
                    // 2. Cả hai cùng về đích: so sánh điểm hoàn thành (finishTime)
                    else if (lower.IsFinished && higher.IsFinished)
                    {
                        shouldSwap = lower.ProgressScore > higher.ProgressScore;
                    }
                    // 3. Xe trước đã về đích nhưng xe sau chưa -> Không hoán đổi
                    else if (higher.IsFinished && !lower.IsFinished)
                    {
                        shouldSwap = false;
                    }
                    // 4. Cả hai đang đua: xe sau phải vượt qua ngưỡng overtakeMargin để chiếm vị trí
                    else
                    {
                        shouldSwap = lower.ProgressScore > (higher.ProgressScore + overtakeMargin);
                    }

                    if (shouldSwap)
                    {
                        activeRacers[j] = lower;
                        activeRacers[j + 1] = higher;
                    }
                }
            }
        }

        private void CheckFirstFinisher()
        {
            if (firstFinisherClientId != ulong.MaxValue) return;

            for (int i = 0; i < activeRacers.Count; i++)
            {
                if (activeRacers[i].IsFinished)
                {
                    firstFinisherClientId = activeRacers[i].OwnerClientId;
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                    {
                        currentMatchState.Value = MatchState.FinalCountdown;
                    }
                    else
                    {
                        offlineMatchState = MatchState.FinalCountdown;
                    }

                    Debug.Log($"[Race] Xe [{firstFinisherClientId}] ĐÃ VỀ ĐÍCH ĐẦU TIÊN! Kích hoạt 30 giây đếm ngược...");
                    StartCoroutine(FinalCountdownRoutine());
                    break;
                }
            }
        }

        private IEnumerator FinalCountdownRoutine()
        {
            bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            if (isNet) finalCountdownTimer.Value = postWinnerTimeout;
            else offlineFinalCountdownTimer = postWinnerTimeout;

            while ((isNet ? finalCountdownTimer.Value : offlineFinalCountdownTimer) > 0f)
            {
                yield return new WaitForSeconds(1f);
                if (isNet) finalCountdownTimer.Value -= 1f;
                else offlineFinalCountdownTimer -= 1f;

                // Nếu tất cả xe đã về đích trước 30s thì kết thúc sớm
                bool allDone = true;
                for (int i = 0; i < activeRacers.Count; i++)
                {
                    if (!activeRacers[i].IsFinished)
                    {
                        allDone = false;
                        break;
                    }
                }
                if (allDone) break;
            }

            EndMatchAndShowResults();
        }

        private void EndMatchAndShowResults()
        {
            bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            if (isNet) currentMatchState.Value = MatchState.Results;
            else offlineMatchState = MatchState.Results;

            // Sắp xếp thứ hạng chung cuộc lần cuối chuẩn xác
            SortRacersWithHysteresis();

            ulong[] clientIds = new ulong[activeRacers.Count];
            int[] ranks = new int[activeRacers.Count];
            int[] kills = new int[activeRacers.Count];
            float[] times = new float[activeRacers.Count];
            bool[] finished = new bool[activeRacers.Count];

            for (int i = 0; i < activeRacers.Count; i++)
            {
                ulong cId = activeRacers[i].EffectiveRacerId;
                clientIds[i] = cId;
                ranks[i] = i + 1;
                kills[i] = playerKills.GetValueOrDefault(cId, 0);
                times[i] = activeRacers[i].IsFinished ? Mathf.Max(0f, activeRacers[i].FinishTime - raceStartTime) : 0f;
                finished[i] = activeRacers[i].IsFinished;
            }

            if (isNet)
            {
                ShowResultsClientRpc(clientIds, ranks, kills, times, finished);
            }
            else
            {
                finalResults.Clear();
                for (int i = 0; i < clientIds.Length; i++)
                {
                    finalResults.Add(new FinalResultEntry
                    {
                        ClientId = clientIds[i],
                        FinalRank = ranks[i],
                        Kills = kills[i],
                        FinishTime = times[i],
                        IsFinished = finished[i]
                    });
                }

                OnMatchResultsReceived?.Invoke(finalResults);
                if (Worlzz.UI.PostRaceUI.Instance != null)
                {
                    Worlzz.UI.PostRaceUI.Instance.ShowResultsOffline(finalResults);
                }
            }
        }

        public void ShowExternalMatchResults(List<FinalResultEntry> externalResults)
        {
            if (externalResults == null) return;
            bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            if (isNet) currentMatchState.Value = MatchState.Results;
            else offlineMatchState = MatchState.Results;

            finalResults.Clear();
            finalResults.AddRange(externalResults);

            if (isNet && IsServer)
            {
                int count = finalResults.Count;
                ulong[] clientIds = new ulong[count];
                int[] ranks = new int[count];
                int[] kills = new int[count];
                float[] times = new float[count];
                bool[] finished = new bool[count];
                for (int i = 0; i < count; i++)
                {
                    clientIds[i] = finalResults[i].ClientId;
                    ranks[i] = finalResults[i].FinalRank;
                    kills[i] = finalResults[i].Kills;
                    times[i] = finalResults[i].FinishTime;
                    finished[i] = finalResults[i].IsFinished;
                }
                ShowResultsClientRpc(clientIds, ranks, kills, times, finished);
            }
            else
            {
                OnMatchResultsReceived?.Invoke(finalResults);
                if (Worlzz.UI.PostRaceUI.Instance != null)
                {
                    Worlzz.UI.PostRaceUI.Instance.ShowResultsOffline(finalResults);
                }
            }
        }

        [ClientRpc]
        private void SyncLeaderboardClientRpc(ulong[] clientIds, int[] ranks, int[] laps, bool[] finished)
        {
            clientLeaderboard.Clear();
            for (int i = 0; i < clientIds.Length; i++)
            {
                clientLeaderboard.Add(new LeaderboardEntry
                {
                    ClientId = clientIds[i],
                    Rank = ranks[i],
                    Lap = laps[i],
                    IsFinished = finished[i]
                });
            }
        }

        [ClientRpc]
        private void ShowResultsClientRpc(ulong[] clientIds, int[] ranks, int[] kills, float[] times, bool[] finished)
        {
            finalResults.Clear();
            for (int i = 0; i < clientIds.Length; i++)
            {
                finalResults.Add(new FinalResultEntry
                {
                    ClientId = clientIds[i],
                    FinalRank = ranks[i],
                    Kills = kills[i],
                    FinishTime = times[i],
                    IsFinished = finished[i]
                });
            }

            OnMatchResultsReceived?.Invoke(finalResults);
        }
        #endregion

        #region HUD & Results UI
        [Header("Debug IMGUI HUD")]
        [SerializeField] private bool showDebugHUD = false;

        private void OnGUI()
        {
            if (!showDebugHUD) return;
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

            // 1. Hiển thị đếm ngược xuất phát (3 - 2 - 1 - GO!)
            if (currentMatchState.Value == MatchState.Countdown)
            {
                DrawStartCountdownHUD();
            }

            // 2. Hiển thị đồng hồ đếm ngược 30 giây khi người đầu tiên về đích
            if (currentMatchState.Value == MatchState.FinalCountdown)
            {
                DrawFinal30sHUD();
            }

            // 3. Hiển thị BẢNG TỔNG KẾT KẾT QUẢ VÁN ĐẤU
            if (currentMatchState.Value == MatchState.Results)
            {
                DrawResultsScreen();
            }
        }

        private void DrawStartCountdownHUD()
        {
            float width = 300f;
            float height = 90f;
            float x = (Screen.width - width) / 2f;
            float y = (Screen.height - height) / 2f;

            int count = Mathf.CeilToInt(countdownTimer.Value);
            string countText = count > 0 ? count.ToString() : "GO!";
            Color countColor = count > 0 ? Color.yellow : Color.green;

            GUI.color = countColor;
            GUI.Box(new Rect(x, y, width, height), string.Empty);
            GUI.Label(new Rect(x, y + 15, width, 60), $"<size=48><b>{countText}</b></size>",
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            GUI.color = Color.white;
        }

        private void DrawFinal30sHUD()
        {
            float width = 450f;
            float height = 50f;
            float x = (Screen.width - width) / 2f;
            float y = 70f;

            int secondsLeft = Mathf.CeilToInt(finalCountdownTimer.Value);

            GUI.color = new Color(1f, 0.3f, 0.3f);
            GUI.Box(new Rect(x, y, width, height), string.Empty);
            GUI.Label(new Rect(x, y + 10, width, 30),
                $"<size=16><b>⏱️ NGƯỜI DẪN ĐẦU ĐÃ VỀ ĐÍCH! CÒN LẠI: {secondsLeft}s</b></size>",
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            GUI.color = Color.white;
        }

        private void DrawResultsScreen()
        {
            float width = 640f;
            float height = 480f;
            float x = (Screen.width - width) / 2f;
            float y = (Screen.height - height) / 2f;

            GUI.Box(new Rect(x, y, width, height), string.Empty);
            GUILayout.BeginArea(new Rect(x + 20, y + 20, width - 40, height - 40));

            GUILayout.Label("<size=22><b>🏆 BẢNG TỔNG KẾT KẾT QUẢ VÁN ĐẤU</b></size>",
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            GUILayout.Space(12);

            // Header bảng
            GUILayout.BeginHorizontal("box");
            GUILayout.Label("<b>HẠNG</b>", GUILayout.Width(75));
            GUILayout.Label("<b>NGƯỜI CHƠI</b>", GUILayout.Width(220));
            GUILayout.Label("<b>HẠ GỤC (KILLS)</b>", GUILayout.Width(120));
            GUILayout.Label("<b>THỜI GIAN ĐÍCH</b>", GUILayout.Width(140));
            GUILayout.EndHorizontal();

            // Danh sách kết quả từng người chơi
            for (int i = 0; i < finalResults.Count; i++)
            {
                var res = finalResults[i];
                bool isMe = (res.ClientId == NetworkManager.Singleton.LocalClientId);

                string rankStr = res.FinalRank switch
                {
                    1 => "🥇 1st",
                    2 => "🥈 2nd",
                    3 => "🥉 3rd",
                    _ => $"   {res.FinalRank}th"
                };

                string nameStr = isMe ? $"<color=yellow><b>Bạn (ID: {res.ClientId})</b></color>" : $"Player {res.ClientId}";
                string timeStr = res.IsFinished ? FormatTime(res.FinishTime) : "<color=red>DNF (Chưa đích)</color>";

                GUILayout.BeginHorizontal("box");
                GUILayout.Label($"<b>{rankStr}</b>", GUILayout.Width(75));
                GUILayout.Label(nameStr, GUILayout.Width(220));
                GUILayout.Label($"⚔️ {res.Kills} Kills", GUILayout.Width(120));
                GUILayout.Label(timeStr, GUILayout.Width(140));
                GUILayout.EndHorizontal();
            }

            GUILayout.FlexibleSpace();

            // Nút bấm cho Host và người chơi
            GUILayout.BeginHorizontal();
            if (NetworkManager.Singleton.IsHost)
            {
                GUI.backgroundColor = new Color(0.3f, 0.9f, 0.4f);
                if (GUILayout.Button("<b>CHƠI LẠI VÁN MỚI (RESTART)</b>", GUILayout.Height(42)))
                {
                    RestartMatchServerRpc();
                }
            }

            GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
            if (GUILayout.Button("<b>RỜI PHÒNG (LEAVE)</b>", GUILayout.Height(42)))
            {
                NetworkManager.Singleton.Shutdown();
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private string FormatTime(float timeInSeconds)
        {
            int minutes = Mathf.FloorToInt(timeInSeconds / 60f);
            float seconds = timeInSeconds % 60f;
            return $"{minutes:00}:{seconds:00.00}";
        }

        [ServerRpc(RequireOwnership = false)]
        private void RestartMatchServerRpc()
        {
            if (!IsServer) return;

            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.isMatchStarted = false;
            }
            currentMatchState.Value = MatchState.Waiting;
            firstFinisherClientId = ulong.MaxValue;
            playerKills.Clear();

            // Đặt lại các xe
            for (int i = 0; i < activeRacers.Count; i++)
            {
                if (activeRacers[i] != null)
                {
                    activeRacers[i].currentLap.Value = 1;
                    activeRacers[i].isFinished.Value = false;
                    activeRacers[i].isWrongWay.Value = false;
                }
            }
        }

        /// <summary>
        /// Host yêu cầu đua lại bản đồ hiện tại (Rematch).
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestRematchServerRpc(ServerRpcParams rpcParams = default)
        {
            if (!IsServer) return;
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;

            if (Worlzz.SceneManagement.GameSceneLoader.Instance != null)
            {
                Worlzz.SceneManagement.GameSceneLoader.Instance.LoadRaceTrack(Worlzz.SceneManagement.GameSceneLoader.Instance.CurrentLoadedScene);
            }
            else
            {
                RestartMatchServerRpc();
            }
        }

        /// <summary>
        /// Host yêu cầu đổi sang bản đồ khác.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestChangeTrackServerRpc(string targetSceneName, ServerRpcParams rpcParams = default)
        {
            if (!IsServer) return;
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;

            if (Worlzz.SceneManagement.GameSceneLoader.Instance != null)
            {
                Worlzz.SceneManagement.GameSceneLoader.Instance.LoadRaceTrack(targetSceneName);
            }
        }

        /// <summary>
        /// Quay về phòng chờ (Lobby / MainMenu).
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        public void RequestReturnToLobbyServerRpc(ServerRpcParams rpcParams = default)
        {
            if (!IsServer) return;
            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId) return;

            if (Worlzz.SceneManagement.GameSceneLoader.Instance != null)
            {
                Worlzz.SceneManagement.GameSceneLoader.Instance.LoadRaceTrack(Worlzz.SceneManagement.GameSceneLoader.SCENE_MAIN_MENU);
            }
        }
        #endregion
    }
}
