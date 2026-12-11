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
        public bool IsResultsShown => isResultsShown;
        private Worlzz.Progression.ProgressionManager.PostRaceRewardResult lastRewardResult;
        private int lastStyleBonusCoins = 0;
        private int lastStyleScore = 0;
        private int lastMaxCombo = 0;
        private bool hasRewardSummary = false;
        private TextMeshProUGUI canvasRewardBannerText;
        private Vector2 resultsScrollPos = Vector2.zero;
        private float resultsShownTime = -10f;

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

        private void Update()
        {
            if (!isResultsShown) return;

            if (Time.unscaledTime - resultsShownTime < 0.6f) return;

            bool escapePressed = false;
            bool continuePressed = false;
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                escapePressed = kb.escapeKey.wasPressedThisFrame;
                continuePressed = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            }
#else
            escapePressed = Input.GetKeyDown(KeyCode.Escape);
            continuePressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
            if (escapePressed)
            {
                OnBackToLobbyClicked();
                return;
            }

            bool isHost = (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) || NetworkManager.Singleton.IsHost;
            if (continuePressed && isHost)
            {
                OnRematchClicked();
            }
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
            hasRewardSummary = false;
            if (resultsPanel != null) resultsPanel.SetActive(false);
        }

        private void HandleResultsReceived(List<RaceManager.FinalResultEntry> results)
        {
            cachedResults.Clear();
            cachedResults.AddRange(results);
            isResultsShown = true;
            resultsShownTime = Time.unscaledTime;
            resultsScrollPos = Vector2.zero;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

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
                var styleSys = Worlzz.Gameplay.RaceStyleAndComboSystem.Instance;
                lastStyleScore = styleSys != null ? styleSys.StyleScore : 0;
                lastMaxCombo = styleSys != null ? styleSys.MaxComboReached : 0;
                lastStyleBonusCoins = styleSys != null ? styleSys.GrantPostRaceStyleBonus() : 0;
                lastRewardResult = rewards;
                hasRewardSummary = true;
                Debug.Log($"[PostRaceUI] 🎁 PHẦN THƯỞNG CUỘC ĐUA: +{rewards.totalCoins + lastStyleBonusCoins} Coins • +{rewards.xpGained} XP!");
            }

            // 1. Mở Panel kết quả
            if (resultsPanel != null)
            {
                resultsPanel.SetActive(true);
                UpdateCanvasRewardBanner();
            }

            // 2. Thiết lập quyền bấm nút cho Host và Client
            SetupNavigationButtons();

            // 3. Khởi tạo danh sách 8 hàng kết quả trên UI Canvas
            PopulateResultsTable();
        }

        private void UpdateCanvasRewardBanner()
        {
            if (resultsPanel == null || !hasRewardSummary) return;

            if (canvasRewardBannerText == null)
            {
                Transform existing = resultsPanel.transform.Find("RewardSummaryBanner");
                if (existing != null)
                {
                    canvasRewardBannerText = existing.GetComponentInChildren<TextMeshProUGUI>();
                }
                else
                {
                    GameObject banner = new GameObject("RewardSummaryBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    banner.transform.SetParent(resultsPanel.transform, false);
                    RectTransform rt = banner.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0f);
                    rt.anchorMax = new Vector2(0.5f, 0f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.anchoredPosition = new Vector2(0f, 74f);
                    rt.sizeDelta = new Vector2(820f, 34f);
                    ModernUITheme.ApplyGlassCard(banner, ModernUITheme.GlassInputBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.55f), true, false);
                    canvasRewardBannerText = ModernUITheme.CreateTMP(banner.transform, "RewardText", "", Vector2.zero, new Vector2(790f, 30f), 14, ModernUITheme.AccentGold, ModernUITheme.ResolveFont(resultsPanel.transform));
                }
            }

            if (canvasRewardBannerText != null)
            {
                int totalCoins = lastRewardResult.totalCoins + lastStyleBonusCoins;
                string lvlTag = lastRewardResult.isLevelUp ? $" • THĂNG CẤP {lastRewardResult.newLevel}!" : "";
                string styleTag = lastStyleScore > 0 ? $" • Style {lastStyleScore} (Combo x{Mathf.Max(1, lastMaxCombo)})" : "";
                int achDone = Worlzz.Progression.ProgressionManager.Instance != null && Worlzz.Progression.ProgressionManager.Instance.UnlockedAchievements != null
                    ? Worlzz.Progression.ProgressionManager.Instance.UnlockedAchievements.Count : 0;
                int achTotal = Worlzz.Progression.ProgressionManager.CareerMilestones.Length;
                canvasRewardBannerText.text = $"THƯỞNG: +{totalCoins} COINS  •  +{lastRewardResult.xpGained} XP{styleTag}{lvlTag}  •  Thành tựu {achDone}/{achTotal}";
            }
        }

        private void SetupNavigationButtons()
        {
            // Nếu chạy offline (Singleplayer) hoặc là Host mạng thì được phép chọn Tiếp tục / Đua lại / Đổi Map
            bool isHost = (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) || NetworkManager.Singleton.IsHost;
            var champ = Worlzz.GameModes.ChampionshipManager.Instance;
            bool hasNextRound = champ != null && champ.IsChampionshipActive && champ.CurrentRound < champ.TotalRounds;

            if (rematchButton != null)
            {
                rematchButton.interactable = isHost;
                rematchButton.gameObject.SetActive(isHost);
                var label = rematchButtonText != null ? rematchButtonText : rematchButton.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null)
                {
                    label.text = hasNextRound
                        ? $"CHẶNG TIẾP ({champ.CurrentRound + 1}/{champ.TotalRounds})"
                        : "CHƠI LẠI (TIẾP TỤC)";
                }
            }

            if (changeTrackButton != null)
            {
                bool showChange = isHost && !hasNextRound;
                changeTrackButton.interactable = showChange;
                changeTrackButton.gameObject.SetActive(showChange);
            }

            // Nút "Thoát ra Menu" luôn hiển thị rõ ràng cho tất cả mọi người
            if (backToLobbyButton != null)
            {
                backToLobbyButton.interactable = true;
                backToLobbyButton.gameObject.SetActive(true);
                var backLabel = backToLobbyButton.GetComponentInChildren<TextMeshProUGUI>();
                if (backLabel != null)
                {
                    backLabel.text = "THOÁT RA MENU";
                }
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
            if (isMe)
            {
                string nick = Worlzz.Progression.ProgressionManager.Instance != null
                    ? Worlzz.Progression.ProgressionManager.Instance.PlayerName
                    : "Bạn";
                return $"{nick} (Bạn)";
            }
            if (clientId >= 100UL) return $"AI Bot #{clientId - 100UL}";
            if (isOffline) return $"AI Bot #{rank}";
            if (Worlzz.Network.LobbyManager.Instance != null)
            {
                string lobbyName = Worlzz.Network.LobbyManager.Instance.GetPlayerName(clientId);
                if (!string.IsNullOrEmpty(lobbyName)) return lobbyName;
            }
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
            var champ = Worlzz.GameModes.ChampionshipManager.Instance;
            if (champ != null && champ.IsChampionshipActive && champ.CurrentRound < champ.TotalRounds)
            {
                HideResults();
                champ.ProceedToNextRound();
                return;
            }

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

            Worlzz.GameModes.TrackDatabase.ActiveTrackId = targetTrack switch
            {
                GameSceneLoader.SCENE_INDUSTRIAL => "track_02_industrial",
                GameSceneLoader.SCENE_GRAND_PRIX => "track_03_grand_prix",
                _ => "track_01_city"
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
            if (Worlzz.Network.LobbyManager.Instance != null)
            {
                Worlzz.Network.LobbyManager.Instance.isMatchStarted = false;
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                bool hasRemoteClients = NetworkManager.Singleton.ConnectedClientsIds != null && NetworkManager.Singleton.ConnectedClientsIds.Count > 1;
                if (NetworkManager.Singleton.IsHost && hasRemoteClients && RaceManager.Instance != null)
                {
                    Debug.Log("[PostRaceUI] Host đưa tất cả người chơi về lại Main Menu...");
                    RaceManager.Instance.RequestReturnToLobbyServerRpc();
                }
                else
                {
                    Debug.Log("[PostRaceUI] Đóng phiên kết nối và quay về Main Menu...");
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

            const float margin = 12f;
            float width = Mathf.Min(680f, Mathf.Max(360f, Screen.width - margin * 2f));
            float height = Mathf.Min(540f, Mathf.Max(260f, Screen.height - margin * 2f));
            float x = Mathf.Clamp((Screen.width - width) * 0.5f, margin, Mathf.Max(margin, Screen.width - width - margin));
            float y = Mathf.Clamp((Screen.height - height) * 0.5f, margin, Mathf.Max(margin, Screen.height - height - margin));

            GUI.color = ModernUITheme.BackdropScrim;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            ModernUITheme.DrawGlassCardGUI(
                new Rect(x, y, width, height),
                ModernUITheme.GlassPanelBg,
                new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.65f),
                16f, 2.0f, ModernUITheme.AccentGold);

            bool compact = height < 470f;
            float padX = 18f;
            float padY = compact ? 10f : 16f;
            GUILayout.BeginArea(new Rect(x + padX, y + padY, width - padX * 2f, height - padY * 2f));

            if (Worlzz.Network.LobbyManager.Instance != null && Worlzz.Network.LobbyManager.Instance.isCoopMode)
            {
                bool humanWon = cachedResults.Count > 0 && cachedResults[0].ClientId < 100 && cachedResults[0].IsFinished;
                if (humanWon)
                {
                    GUILayout.Label("<size=18><color=cyan><b>🎉 CHIẾN THẮNG ĐỒNG ĐỘI (CO-OP VICTORY)!</b></color></size>",
                        new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                }
                else
                {
                    GUILayout.Label("<size=18><color=orange><b>🤖 ĐỘI AI BOTS THẮNG - HÃY THỬ LẠI!</b></color></size>",
                        new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                }
            }
            else
            {
                string titleSize = compact ? "17" : "21";
                GUILayout.Label($"<size={titleSize}><b>KẾT QUẢ CHẶNG ĐUA</b></size>",
                    new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            }
            GUILayout.Space(compact ? 4f : 8f);

            // Vùng danh sách cuộn được ở giữa -> luôn giữ nguyên thanh nút bấm cố định phía dưới mọi độ phân giải
            float innerW = width - padX * 2f - 22f;
            float wRank = Mathf.Round(innerW * 0.13f);
            float wName = Mathf.Round(innerW * 0.40f);
            float wKills = Mathf.Round(innerW * 0.22f);
            float wTime = Mathf.Max(80f, innerW - wRank - wName - wKills - 24f);

            resultsScrollPos = GUILayout.BeginScrollView(resultsScrollPos, false, false, GUILayout.ExpandHeight(true));

            GUILayout.BeginHorizontal("box");
            GUILayout.Label("<b>HẠNG</b>", GUILayout.Width(wRank));
            GUILayout.Label("<b>NGƯỜI CHƠI</b>", GUILayout.Width(wName));
            GUILayout.Label("<b>HẠ GỤC</b>", GUILayout.Width(wKills));
            GUILayout.Label("<b>THỜI GIAN</b>", GUILayout.Width(wTime));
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

                string nameStr = isMe ? $"<color=yellow><b>{FormatRacerName(res.ClientId, res.FinalRank, true, isOfflineGUI)}</b></color>" : FormatRacerName(res.ClientId, res.FinalRank, false, isOfflineGUI);
                string timeStr = res.IsFinished ? FormatRaceTime(res.FinishTime) : "<color=red>DNF</color>";

                GUILayout.BeginHorizontal("box");
                GUILayout.Label($"<b>{rankStr}</b>", GUILayout.Width(wRank));
                GUILayout.Label(nameStr, GUILayout.Width(wName));
                GUILayout.Label($"{res.Kills} KILLS", GUILayout.Width(wKills));
                GUILayout.Label(timeStr, GUILayout.Width(wTime));
                GUILayout.EndHorizontal();
            }

            var champ = Worlzz.GameModes.ChampionshipManager.Instance;
            bool hasNextRound = champ != null && champ.IsChampionshipActive && champ.CurrentRound < champ.TotalRounds;
            if (hasNextRound)
            {
                GUILayout.Space(4f);
                var standings = champ.Standings;
                var me = System.Linq.Enumerable.FirstOrDefault(standings, s => s.isPlayer);
                int myPts = me != null ? me.totalPoints : 0;
                string cupDisplay = champ.CurrentCup switch
                {
                    Worlzz.GameModes.CupType.MushroomCup => "CÚP KHỞI ĐỘNG",
                    Worlzz.GameModes.CupType.FlowerCup => "CÚP THỬ THÁCH",
                    Worlzz.GameModes.CupType.StarCup => "CÚP VÔ ĐỊCH",
                    _ => "GIẢI ĐẤU"
                };
                GUILayout.Label($"<color=yellow><b>🏆 {cupDisplay}: Chặng {champ.CurrentRound}/{champ.TotalRounds} • Điểm: {myPts}đ</b></color>");
            }

            if (hasRewardSummary)
            {
                GUILayout.Space(4f);
                int totalCoins = lastRewardResult.totalCoins + lastStyleBonusCoins;
                string lvlStr = lastRewardResult.isLevelUp ? $" • <b>LÊN CẤP {lastRewardResult.newLevel}!</b>" : "";
                int achDone = Worlzz.Progression.ProgressionManager.Instance != null && Worlzz.Progression.ProgressionManager.Instance.UnlockedAchievements != null
                    ? Worlzz.Progression.ProgressionManager.Instance.UnlockedAchievements.Count : 0;
                GUILayout.Label($"<color=#FFD700><b>PHẦN THƯỞNG: +{totalCoins} COINS</b></color> (Đua: {lastRewardResult.totalCoins} + Style: {lastStyleBonusCoins}) • <color=#55EEFF>+{lastRewardResult.xpGained} XP</color> • Combo x{Mathf.Max(1, lastMaxCombo)}{lvlStr} • Thành tựu {achDone}/{Worlzz.Progression.ProgressionManager.CareerMilestones.Length}");
            }

            GUILayout.EndScrollView();
            GUILayout.Space(compact ? 4f : 8f);

            // Thanh nút điều hướng cố định dưới cùng (LUÔN hiển thị rõ ràng, không bao giờ bị đẩy ra khỏi màn hình)
            GUILayout.BeginHorizontal();
            float btnH = compact ? 34f : 42f;
            bool isHost = (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) || NetworkManager.Singleton.IsHost;

            if (hasNextRound && isHost)
            {
                GUI.backgroundColor = new Color(1f, 0.72f, 0.12f);
                if (GUILayout.Button($"<b>CHẶNG TIẾP THEO ({champ.CurrentRound + 1}/{champ.TotalRounds}) >> [Enter]</b>", GUILayout.Height(btnH)))
                {
                    HideResults();
                    champ.ProceedToNextRound();
                }
            }
            else if (isHost)
            {
                GUI.backgroundColor = new Color(0.28f, 0.88f, 0.44f);
                if (GUILayout.Button("<b>CHƠI LẠI / TIẾP TỤC [Enter]</b>", GUILayout.Height(btnH)))
                {
                    OnRematchClicked();
                }

                GUI.backgroundColor = new Color(0.2f, 0.7f, 1f);
                if (GUILayout.Button("<b>ĐỔI BẢN ĐỒ</b>", GUILayout.Height(btnH)))
                {
                    OnChangeTrackClicked();
                }
            }

            GUI.backgroundColor = new Color(1f, 0.38f, 0.42f);
            if (GUILayout.Button("<b>THOÁT RA MENU [Esc]</b>", GUILayout.Height(btnH)))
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
