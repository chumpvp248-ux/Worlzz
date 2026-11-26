using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.Race;
using Worlzz.SceneManagement;

namespace Worlzz.UI
{
    /// <summary>
    /// Quản lý Màn hình Tổng kết khi kết thúc chặng đua (Post-Race Results UI):
    /// - Nhận dữ liệu thứ hạng, thời gian và số Kills từ RaceManager khi toàn bộ xe về đích hoặc hết 30s.
    /// - Hiển thị danh sách 8 người chơi (Hạng 1 đến 8) với podium vinh danh.
    /// - Cung cấp 3 nút điều hướng: Đua lại (Rematch), Đổi bản đồ (Change Track), Rời phòng (Back to Lobby).
    /// </summary>
    public class PostRaceUI : MonoBehaviour
    {
        public static PostRaceUI Instance { get; private set; }

        [Header("UI Panels & Containers")]
        [Tooltip("Panel cha chứa toàn bộ bảng tổng kết (mặc định ẩn đi cho tới khi kết thúc đua).")]
        [SerializeField] private GameObject resultsPanel;

        [Tooltip("Container chứa danh sách các hàng kết quả (Vertical Layout Group).")]
        [SerializeField] private Transform rowsContainer;

        [Tooltip("Prefab của từng dòng kết quả (chứa PostRaceRowUI).")]
        [SerializeField] private GameObject rowPrefab;

        [Header("Navigation Buttons")]
        [SerializeField] private Button rematchButton;
        [SerializeField] private Button changeTrackButton;
        [SerializeField] private Button backToLobbyButton;

        [Header("Button Text & Labels (Optional)")]
        [SerializeField] private TextMeshProUGUI rematchButtonText;
        [SerializeField] private TextMeshProUGUI changeTrackButtonText;

        // Caching kết quả nhận được
        private readonly List<RaceManager.FinalResultEntry> cachedResults = new List<RaceManager.FinalResultEntry>();
        private bool isResultsShown = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            if (resultsPanel != null)
            {
                resultsPanel.SetActive(false);
            }
        }

        private void Start()
        {
            // Lắng nghe sự kiện kết thúc trận từ RaceManager
            RaceManager.OnMatchResultsReceived += HandleResultsReceived;

            // Gán sự kiện click cho các nút điều hướng
            if (rematchButton != null) rematchButton.onClick.AddListener(OnRematchClicked);
            if (changeTrackButton != null) changeTrackButton.onClick.AddListener(OnChangeTrackClicked);
            if (backToLobbyButton != null) backToLobbyButton.onClick.AddListener(OnBackToLobbyClicked);
        }

        private void OnDestroy()
        {
            RaceManager.OnMatchResultsReceived -= HandleResultsReceived;
            if (Instance == this) Instance = null;

            if (rematchButton != null) rematchButton.onClick.RemoveListener(OnRematchClicked);
            if (changeTrackButton != null) changeTrackButton.onClick.RemoveListener(OnChangeTrackClicked);
            if (backToLobbyButton != null) backToLobbyButton.onClick.RemoveListener(OnBackToLobbyClicked);
        }

        /// <summary>
        /// Được gọi khi RaceManager gửi toàn bộ kết quả chặng đua về cho Client.
        /// </summary>
        public void ShowResultsOffline(List<RaceManager.FinalResultEntry> results)
        {
            HandleResultsReceived(results);
        }

        public void HideResults()
        {
            isResultsShown = false;
            if (resultsPanel != null) resultsPanel.SetActive(false);
        }

        private void HandleResultsReceived(List<RaceManager.FinalResultEntry> results)
        {
            cachedResults.Clear();
            cachedResults.AddRange(results);
            isResultsShown = true;

            // 0. Trao thưởng Tiền (Coins) & Kinh nghiệm (XP) cho người chơi
            if (Worlzz.Progression.ProgressionManager.Instance != null)
            {
                bool isOffline = (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening);
                ulong myClientId = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) ? NetworkManager.Singleton.LocalClientId : 0;
                int localRank = (PlayerHUDController.Instance != null && PlayerHUDController.Instance.LocalRaceTracker != null)
                    ? PlayerHUDController.Instance.LocalRaceTracker.CurrentRank : 1;

                RaceManager.FinalResultEntry myEntry = default;
                bool found = false;
                foreach (var r in results)
                {
                    if (isOffline ? (r.FinalRank == localRank) : (r.ClientId == myClientId))
                    {
                        myEntry = r;
                        found = true;
                        break;
                    }
                }

                int finalRank = found ? myEntry.FinalRank : localRank;
                int kills = found ? myEntry.Kills : 0;
                float time = found ? myEntry.FinishTime : 0f;
                bool clean = found ? myEntry.IsFinished : true;
                string trackName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

                var rewards = Worlzz.Progression.ProgressionManager.Instance.AwardPostRace(finalRank, kills, clean, time, trackName);
                Debug.Log($"[PostRaceUI] 🎁 PHẦN THƯỞNG CUỘC ĐUA: +{rewards.totalCoins} Coins • +{rewards.xpGained} XP!");
            }

            // 1. Mở Panel kết quả
            if (resultsPanel != null)
            {
                resultsPanel.SetActive(true);
            }

            // 2. Thiết lập quyền bấm nút cho Host và Client
            SetupNavigationButtons();

            // 3. Khởi tạo danh sách 8 hàng kết quả trên UI Canvas
            PopulateResultsTable();
        }

        private void SetupNavigationButtons()
        {
            // Nếu chạy offline (Singleplayer) hoặc là Host mạng thì được phép chọn Đua lại / Đổi Map
            bool isHost = (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) || NetworkManager.Singleton.IsHost;

            // Nút "Đua lại" và "Đổi map" dành cho Host hoặc người chơi đơn
            if (rematchButton != null)
            {
                rematchButton.interactable = isHost;
                rematchButton.gameObject.SetActive(isHost);
            }

            if (changeTrackButton != null)
            {
                changeTrackButton.interactable = isHost;
                changeTrackButton.gameObject.SetActive(isHost);
            }

            // Nút "Rời phòng" hiển thị cho tất cả mọi người
            if (backToLobbyButton != null)
            {
                backToLobbyButton.interactable = true;
                backToLobbyButton.gameObject.SetActive(true);
            }
        }

        private void PopulateResultsTable()
        {
            if (rowsContainer == null) return;

            // Xóa các hàng cũ nếu có
            foreach (Transform child in rowsContainer)
            {
                Destroy(child.gameObject);
            }

            bool isOffline = (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening);
            ulong myClientId = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) ? NetworkManager.Singleton.LocalClientId : 0;
            int localRank = (PlayerHUDController.Instance != null && PlayerHUDController.Instance.LocalRaceTracker != null)
                ? PlayerHUDController.Instance.LocalRaceTracker.CurrentRank : 1;

            for (int i = 0; i < cachedResults.Count; i++)
            {
                var entry = cachedResults[i];
                bool isMe = isOffline ? (entry.ClientId == 0UL || entry.FinalRank == localRank) && entry.ClientId < 100UL : (entry.ClientId == myClientId);

                string playerName = FormatRacerName(entry.ClientId, entry.FinalRank, isMe, isOffline);
                string timeString = entry.IsFinished ? FormatRaceTime(entry.FinishTime) : "<color=red>DNF</color>";

                if (rowPrefab != null)
                {
                    GameObject rowObj = Instantiate(rowPrefab, rowsContainer);
                    if (rowObj.TryGetComponent<PostRaceRowUI>(out var rowUI))
                    {
                        rowUI.BindData(entry.FinalRank, playerName, timeString, entry.Kills, isMe);
                    }
                }
            }
        }

        private static string FormatRacerName(ulong clientId, int rank, bool isMe, bool isOffline)
        {
            if (isMe) return "Bạn (Người chơi)";
            if (clientId >= 100UL) return $"AI Bot #{clientId - 100UL}";
            if (isOffline) return $"AI Bot #{rank}";
            return $"Player {clientId}";
        }

        private string FormatRaceTime(float seconds)
        {
            int min = Mathf.FloorToInt(seconds / 60f);
            float sec = seconds % 60f;
            return $"{min:00}:{sec:00.00}";
        }

        #region Button Click Handlers
        /// <summary>
        /// Nút "Đua lại / Rematch": Tải lại bản đồ hiện tại.
        /// </summary>
        public void OnRematchClicked()
        {
            if (Worlzz.GameModes.BattleArenaManager.Instance != null && Worlzz.GameModes.BattleArenaManager.Instance.IsArenaActive)
            {
                Worlzz.GameModes.BattleArenaManager.Instance.StartArenaMatch();
            }

            bool isNet = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            if (isNet)
            {
                if (!NetworkManager.Singleton.IsHost) return;
                Debug.Log("[PostRaceUI] Host yêu cầu ĐUA LẠI chặng đua hiện tại!");
                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.RequestRematchServerRpc();
                }
            }
            else
            {
                Debug.Log("[PostRaceUI] Đua lại bản đồ hiện tại (Offline)...");
                string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                if (GameSceneLoader.Instance != null)
                {
                    GameSceneLoader.Instance.LoadRaceTrack(activeScene);
                }
                else
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(activeScene);
                }
            }
        }

        /// <summary>
        /// Nút "Đổi map / Change Track": Host chuyển đổi qua lại giữa Track 01 và Track 02.
        /// </summary>
        public void OnChangeTrackClicked()
        {
            string currentScene = GameSceneLoader.Instance != null ? GameSceneLoader.Instance.CurrentLoadedScene : UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            string targetTrack = currentScene switch
            {
                GameSceneLoader.SCENE_CITY_CIRCUIT => GameSceneLoader.SCENE_INDUSTRIAL,
                GameSceneLoader.SCENE_INDUSTRIAL => GameSceneLoader.SCENE_GRAND_PRIX,
                _ => GameSceneLoader.SCENE_CITY_CIRCUIT
            };

            bool isNet = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            if (isNet)
            {
                if (!NetworkManager.Singleton.IsHost) return;
                Debug.Log($"[PostRaceUI] Host yêu cầu ĐỔI MAP sang: {targetTrack}");
                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.RequestChangeTrackServerRpc(targetTrack);
                }
            }
            else
            {
                Debug.Log($"[PostRaceUI] Đổi map sang {targetTrack} (Offline)...");
                if (GameSceneLoader.Instance != null)
                {
                    GameSceneLoader.Instance.LoadRaceTrack(targetTrack);
                }
                else
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(targetTrack);
                }
            }
        }

        /// <summary>
        /// Nút "Rời phòng / Back to Lobby": Quay về sảnh chờ chính.
        /// </summary>
        public void OnBackToLobbyClicked()
        {
            Worlzz.GameModes.BattleArenaManager.Instance?.StopArena();
            Worlzz.GameModes.TimeTrialManager.Instance?.EndTimeTrial();
            Worlzz.GameModes.ChampionshipManager.Instance?.AbandonChampionship();

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                if (NetworkManager.Singleton.IsHost)
                {
                    Debug.Log("[PostRaceUI] Host đưa tất cả người chơi về lại Main Menu...");
                    if (RaceManager.Instance != null)
                    {
                        RaceManager.Instance.RequestReturnToLobbyServerRpc();
                    }
                    else
                    {
                        NetworkManager.Singleton.Shutdown();
                        UnityEngine.SceneManagement.SceneManager.LoadScene(GameSceneLoader.SCENE_MAIN_MENU);
                    }
                }
                else
                {
                    Debug.Log("[PostRaceUI] Client rời phòng...");
                    NetworkManager.Singleton.Shutdown();
                    UnityEngine.SceneManagement.SceneManager.LoadScene(GameSceneLoader.SCENE_MAIN_MENU);
                }
            }
            else
            {
                Debug.Log("[PostRaceUI] Quay về Main Menu (Offline)...");
                UnityEngine.SceneManagement.SceneManager.LoadScene(GameSceneLoader.SCENE_MAIN_MENU);
            }
        }
        #endregion

        #region Fallback GUI (Hoạt động ngay cả khi chưa kịp kéo Prefab)
        private void OnGUI()
        {
            // Nếu chưa kết thúc chặng đua hoặc đã gắn đầy đủ Canvas UI hoàn chỉnh thì không cần vẽ OnGUI
            if (!isResultsShown) return;
            if (resultsPanel != null && rowsContainer != null && rowPrefab != null) return;

            float width = 640f;
            float height = 500f;
            float x = (Screen.width - width) / 2f;
            float y = (Screen.height - height) / 2f;

            GUI.Box(new Rect(x, y, width, height), string.Empty);
            GUILayout.BeginArea(new Rect(x + 20, y + 15, width - 40, height - 30));

            if (Worlzz.Network.LobbyManager.Instance != null && Worlzz.Network.LobbyManager.Instance.isCoopMode)
            {
                bool humanWon = cachedResults.Count > 0 && cachedResults[0].ClientId < 100 && cachedResults[0].IsFinished;
                if (humanWon)
                {
                    GUILayout.Label("<size=20><color=cyan><b>🎉 CHIẾN THẮNG ĐỒNG ĐỘI (CO-OP VICTORY)!</b></color></size>",
                        new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                }
                else
                {
                    GUILayout.Label("<size=20><color=orange><b>🤖 ĐỘI AI BOTS THẮNG - HÃY THỬ LẠI!</b></color></size>",
                        new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                }
            }
            else
            {
                GUILayout.Label("<size=22><b>BẢNG TỔNG KẾT KẾT QUẢ VÁN ĐẤU</b></size>",
                    new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            }
            GUILayout.Space(8);

            // Bảng cột
            GUILayout.BeginHorizontal("box");
            GUILayout.Label("<b>HẠNG</b>", GUILayout.Width(75));
            GUILayout.Label("<b>NGƯỜI CHƠI</b>", GUILayout.Width(220));
            GUILayout.Label("<b>HẠ GỤC (KILLS)</b>", GUILayout.Width(120));
            GUILayout.Label("<b>THỜI GIAN ĐÍCH</b>", GUILayout.Width(140));
            GUILayout.EndHorizontal();

            bool isOfflineGUI = (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening);
            ulong myId = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) ? NetworkManager.Singleton.LocalClientId : 0;
            int localRankGUI = (PlayerHUDController.Instance != null && PlayerHUDController.Instance.LocalRaceTracker != null)
                ? PlayerHUDController.Instance.LocalRaceTracker.CurrentRank : 1;

            for (int i = 0; i < cachedResults.Count; i++)
            {
                var res = cachedResults[i];
                bool isMe = isOfflineGUI ? (res.ClientId == 0UL || (res.FinalRank == localRankGUI && res.ClientId < 100UL)) : (res.ClientId == myId);

                string rankStr = res.FinalRank switch
                {
                    1 => "1ST",
                    2 => "2ND",
                    3 => "3RD",
                    _ => $"{res.FinalRank}TH"
                };

                string nameStr = isMe ? "<color=yellow><b>Bạn (Người chơi)</b></color>" : FormatRacerName(res.ClientId, res.FinalRank, false, isOfflineGUI);
                string timeStr = res.IsFinished ? FormatRaceTime(res.FinishTime) : "<color=red>DNF</color>";

                GUILayout.BeginHorizontal("box");
                GUILayout.Label($"<b>{rankStr}</b>", GUILayout.Width(75));
                GUILayout.Label(nameStr, GUILayout.Width(220));
                GUILayout.Label($"{res.Kills} KILLS", GUILayout.Width(120));
                GUILayout.Label(timeStr, GUILayout.Width(140));
                GUILayout.EndHorizontal();
            }

            var champ = Worlzz.GameModes.ChampionshipManager.Instance;
            bool hasNextRound = champ != null && champ.IsChampionshipActive && champ.CurrentRound < champ.TotalRounds;
            if (hasNextRound)
            {
                GUILayout.Space(6);
                var standings = champ.Standings;
                var me = System.Linq.Enumerable.FirstOrDefault(standings, s => s.isPlayer);
                int myPts = me != null ? me.totalPoints : 0;
                GUILayout.Label($"<color=yellow><b>🏆 GIẢI ĐẤU {champ.CurrentCup}: Đã xong chặng {champ.CurrentRound}/{champ.TotalRounds} • Tổng điểm của bạn: {myPts}đ</b></color>");
            }

            GUILayout.FlexibleSpace();

            // Nút điều hướng (Bao gồm Offline Singleplayer & Host mạng)
            GUILayout.BeginHorizontal();

            bool isHost = (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) || NetworkManager.Singleton.IsHost;

            if (hasNextRound && isHost)
            {
                GUI.backgroundColor = new Color(1f, 0.72f, 0.12f);
                if (GUILayout.Button($"<b>CHẶNG TIẾP THEO ({champ.CurrentRound + 1}/{champ.TotalRounds}) >></b>", GUILayout.Height(42)))
                {
                    HideResults();
                    champ.ProceedToNextRound();
                }
            }
            else if (isHost)
            {
                GUI.backgroundColor = new Color(0.3f, 0.9f, 0.4f);
                if (GUILayout.Button("<b>ĐUA LẠI (REMATCH)</b>", GUILayout.Height(42)))
                {
                    OnRematchClicked();
                }

                GUI.backgroundColor = new Color(0.2f, 0.7f, 1f);
                if (GUILayout.Button("<b>ĐỔI MAP (CHANGE TRACK)</b>", GUILayout.Height(42)))
                {
                    OnChangeTrackClicked();
                }
            }

            GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
            if (GUILayout.Button("<b>RỜI PHÒNG (LOBBY)</b>", GUILayout.Height(42)))
            {
                OnBackToLobbyClicked();
            }

            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }
        #endregion
    }
}
