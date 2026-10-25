using System.Collections;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Worlzz.Network;
using Worlzz.SceneManagement;

namespace Worlzz.UI
{
    /// <summary>
    /// Giao diện chính Main Menu (uGUI Canvas) cho Game Worlzz:
    /// - Hiển thị đồ hoạ xe đua Showroom, tiêu đề game cyberpunk rực rỡ.
    /// - Các nút bấm tương tác: Chơi đơn (Quick Race), Tạo phòng (Host), Vào phòng (Join), Bật/Tắt Bot, Cài đặt (Settings), Thoát.
    /// - Bảng phòng chờ (Lobby Panel) đầy đủ các nút: Bắt đầu đua, Đổi bản đồ, Bật/Tắt Bot, Rời phòng.
    /// - Tự động liên kết (Auto-wire) và tự sinh các nút nếu thiếu trong Scene.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        public static MainMenuUI Instance { get; private set; }

        [Header("Menu Panels")]
        [SerializeField] private GameObject mainButtonsPanel;
        [SerializeField] private GameObject joinRoomPanel;
        [SerializeField] private GameObject trackSelectPanel;
        [SerializeField] private GameObject lobbyPanel;

        [Header("Network Input Fields")]
        [SerializeField] private TMP_InputField ipInputField;
        [SerializeField] private TMP_InputField portInputField;

        [Header("Status & Info")]
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private UnityEngine.UI.Text statusLegacyText;
        [SerializeField] private TextMeshProUGUI trackTitleText;
        [SerializeField] private UnityEngine.UI.Text trackTitleLegacyText;

        [Header("Action Buttons (Main Menu)")]
        [SerializeField] private Button quickRaceButton;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button trackButton;
        [SerializeField] private Button botToggleButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Lobby Buttons (Room Waiting)")]
        [SerializeField] private Button startMatchButton;
        [SerializeField] private Button lobbyTrackButton;
        [SerializeField] private Button lobbyBotsButton;
        [SerializeField] private Button leaveLobbyButton;

        [Header("Showcase Car")]
        [SerializeField] private Transform showroomCarTransform;
        [SerializeField] private float carSpinSpeed = 15f;

        private int selectedTrack = 0; // 0: City Circuit, 1: Industrial
        private bool isBotsEnabled = true;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            AutoWirePanels();
            AutoWireButtons();
            EnsureBotButtonsExist();
        }

        private void Start()
        {
            BindAllButtonListeners();

            if (LobbyManager.Instance != null)
            {
                isBotsEnabled = LobbyManager.Instance.fillEmptyWithBots;
                selectedTrack = LobbyManager.Instance.selectedTrackIndex;
            }

            UpdateTrackDisplay();
            UpdateBotsDisplay();
            SetStatus("Chào mừng đến với Worlzz! Chọn chế độ để bắt đầu.");

            if (ipInputField != null) ipInputField.text = "127.0.0.1";
            if (portInputField != null) portInputField.text = "7777";
        }

        private void Update()
        {
            // Hiệu ứng xe xoay nhẹ tại phòng trưng bày (Showroom)
            if (showroomCarTransform != null)
            {
                showroomCarTransform.Rotate(Vector3.forward, -carSpinSpeed * Time.deltaTime);
            }
        }

        #region Setup & Auto-Wire Helpers
        private void AutoWirePanels()
        {
            if (mainButtonsPanel == null)
            {
                Transform t = transform.Find("ButtonsPanel");
                if (t != null) mainButtonsPanel = t.gameObject;
            }
            if (lobbyPanel == null)
            {
                Transform t = transform.Find("LobbyPanel");
                if (t != null) lobbyPanel = t.gameObject;
            }
        }

        private void AutoWireButtons()
        {
            Button[] allButtons = GetComponentsInChildren<Button>(true);
            foreach (var btn in allButtons)
            {
                string bName = btn.name.ToLower();
                if (quickRaceButton == null && bName.Contains("quick")) quickRaceButton = btn;
                else if (hostButton == null && bName.Contains("host")) hostButton = btn;
                else if (joinButton == null && bName.Contains("join")) joinButton = btn;
                else if (trackButton == null && (bName == "trackbtn" || bName.Contains("trackbtn"))) trackButton = btn;
                else if (settingsButton == null && bName.Contains("setting")) settingsButton = btn;
                else if (quitButton == null && bName.Contains("quit")) quitButton = btn;
                else if (startMatchButton == null && bName.Contains("startmatch")) startMatchButton = btn;
                else if (lobbyTrackButton == null && bName.Contains("lobbytrack")) lobbyTrackButton = btn;
                else if (leaveLobbyButton == null && (bName.Contains("leave") || bName.Contains("disconnect"))) leaveLobbyButton = btn;
                else if (bName.Contains("bot"))
                {
                    if (bName.Contains("lobby") && lobbyBotsButton == null) lobbyBotsButton = btn;
                    else if (botToggleButton == null) botToggleButton = btn;
                }
            }
        }

        private void EnsureBotButtonsExist()
        {
            // 1. Tạo nút Bật/Tắt Bot trong ButtonsPanel của Main Menu nếu chưa có
            if (mainButtonsPanel != null && botToggleButton == null)
            {
                Transform existing = mainButtonsPanel.transform.Find("BotToggleBtn");
                if (existing != null)
                {
                    botToggleButton = existing.GetComponent<Button>();
                }
                else
                {
                    botToggleButton = CreateRuntimeButton(
                        mainButtonsPanel.transform,
                        "BotToggleBtn",
                        "AI BOTS: BẬT (ĐIỀN ĐỦ 8 XE)",
                        new Vector2(0, -65),
                        new Vector2(450, 50),
                        new Color(0.18f, 0.75f, 0.95f)
                    );
                }
            }

            // 2. Tạo nút Bật/Tắt Bot trong LobbyPanel nếu chưa có
            if (lobbyPanel != null && lobbyBotsButton == null)
            {
                Transform existing = lobbyPanel.transform.Find("LobbyBotsBtn");
                if (existing != null)
                {
                    lobbyBotsButton = existing.GetComponent<Button>();
                }
                else
                {
                    lobbyBotsButton = CreateRuntimeButton(
                        lobbyPanel.transform,
                        "LobbyBotsBtn",
                        "AI BOTS: BẬT (TỰ ĐIỀN ĐỦ 8 XE)",
                        new Vector2(0, -30),
                        new Vector2(440, 50),
                        new Color(0.18f, 0.75f, 0.95f)
                    );
                }
            }
        }

        private void BindAllButtonListeners()
        {
            if (quickRaceButton != null)
            {
                quickRaceButton.onClick.RemoveAllListeners();
                quickRaceButton.onClick.AddListener(OnQuickRaceClicked);
            }
            if (hostButton != null)
            {
                hostButton.onClick.RemoveAllListeners();
                hostButton.onClick.AddListener(OnHostGameClicked);
            }
            if (joinButton != null)
            {
                joinButton.onClick.RemoveAllListeners();
                joinButton.onClick.AddListener(OnJoinGameClicked);
            }
            if (trackButton != null)
            {
                trackButton.onClick.RemoveAllListeners();
                trackButton.onClick.AddListener(OnToggleTrackClicked);
            }
            if (botToggleButton != null)
            {
                botToggleButton.onClick.RemoveAllListeners();
                botToggleButton.onClick.AddListener(OnToggleBotsClicked);
            }
            if (settingsButton != null)
            {
                settingsButton.onClick.RemoveAllListeners();
                settingsButton.onClick.AddListener(OnSettingsClicked);
            }
            if (quitButton != null)
            {
                quitButton.onClick.RemoveAllListeners();
                quitButton.onClick.AddListener(OnQuitClicked);
            }

            // Lobby Buttons
            if (startMatchButton != null)
            {
                startMatchButton.onClick.RemoveAllListeners();
                startMatchButton.onClick.AddListener(OnStartMatchClicked);
            }
            if (lobbyTrackButton != null)
            {
                lobbyTrackButton.onClick.RemoveAllListeners();
                lobbyTrackButton.onClick.AddListener(OnToggleTrackClicked);
            }
            if (lobbyBotsButton != null)
            {
                lobbyBotsButton.onClick.RemoveAllListeners();
                lobbyBotsButton.onClick.AddListener(OnToggleBotsClicked);
            }
            if (leaveLobbyButton != null)
            {
                leaveLobbyButton.onClick.RemoveAllListeners();
                leaveLobbyButton.onClick.AddListener(OnDisconnectClicked);
            }
        }

        private Button CreateRuntimeButton(Transform parent, string name, string labelText, Vector2 pos, Vector2 size, Color btnColor)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = btnObj.GetComponent<Image>();
            img.color = btnColor;

            Button btn = btnObj.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = btnColor;
            cb.highlightedColor = btnColor * 1.25f;
            cb.pressedColor = btnColor * 0.8f;
            btn.colors = cb;

            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Text));
            textObj.transform.SetParent(btnObj.transform, false);
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;

            UnityEngine.UI.Text txt = textObj.GetComponent<UnityEngine.UI.Text>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.font = font;
            txt.text = labelText;
            txt.fontSize = 19;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.fontStyle = FontStyle.Bold;

            return btn;
        }
        #endregion

        #region Button Handlers
        /// <summary>
        /// Chơi đơn ngay với AI Bots.
        /// </summary>
        public void OnQuickRaceClicked()
        {
            SetStatus("Đang khởi tạo trận đấu đơn với AI Bots...");
            ApplyTransportSettings();

            isBotsEnabled = true;
            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.fillEmptyWithBots = true;
            }
            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.FillEmptySlotsWithBots = true;
            }

            if (NetworkManager.Singleton != null)
            {
                if (NetworkManager.Singleton.IsListening)
                {
                    SetStatus("Đang nạp đường đua...");
                    StartCoroutine(StartMatchRoutine(true));
                    return;
                }

                if (NetworkManager.Singleton.StartHost())
                {
                    SetStatus("Đã tạo phòng! Đang nạp đường đua...");
                    StartCoroutine(StartMatchRoutine(true));
                }
                else
                {
                    SetStatus("<color=yellow>Khởi chạy chế độ Offline Singleplayer...</color>");
                    StartCoroutine(StartMatchRoutine(true));
                }
            }
            else
            {
                StartCoroutine(StartMatchRoutine(true));
            }
        }

        /// <summary>
        /// Tạo phòng Multiplayer (Host) cho tối đa 8 người chơi.
        /// </summary>
        public void OnHostGameClicked()
        {
            SetStatus("Đang khởi tạo phòng Multiplayer (Host)...");
            ApplyTransportSettings();

            if (NetworkManager.Singleton != null)
            {
                if (NetworkManager.Singleton.IsListening)
                {
                    SetStatus("Phòng Host đã sẵn sàng! Chờ người chơi tham gia...");
                    ShowLobbyView(true);
                    return;
                }

                if (NetworkManager.Singleton.StartHost())
                {
                    SetStatus("Đã tạo phòng! Chờ người chơi tham gia...");
                    ShowLobbyView(true);
                }
                else
                {
                    SetStatus("<color=red>Không thể khởi tạo Host!</color>");
                }
            }
            else
            {
                ShowLobbyView(true);
            }
        }

        /// <summary>
        /// Mở hộp thoại nhập IP để kết nối vào phòng (Client).
        /// </summary>
        public void OnJoinGameClicked()
        {
            SetStatus("Đang kết nối tới máy chủ...");
            ApplyTransportSettings();

            if (NetworkManager.Singleton != null)
            {
                if (NetworkManager.Singleton.IsListening)
                {
                    SetStatus("Đã kết nối vào phòng...");
                    ShowLobbyView(true);
                    return;
                }

                if (NetworkManager.Singleton.StartClient())
                {
                    SetStatus("Đang vào phòng...");
                    ShowLobbyView(true);
                }
                else
                {
                    SetStatus("<color=red>Không thể kết nối Client!</color>");
                }
            }
            else
            {
                ShowLobbyView(true);
            }
        }

        /// <summary>
        /// Bật / Tắt chế độ AI Bots (lấp đầy các vị trí còn trống tới 8 xe).
        /// </summary>
        public void OnToggleBotsClicked()
        {
            isBotsEnabled = !isBotsEnabled;

            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.fillEmptyWithBots = isBotsEnabled;
            }
            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.FillEmptySlotsWithBots = isBotsEnabled;
            }

            UpdateBotsDisplay();
            string msg = isBotsEnabled
                ? "<color=cyan>Đã BẬT AI Bots</color> (Tự động điền đủ 8 xe)."
                : "<color=yellow>Đã TẮT AI Bots</color> (Chỉ người chơi tham gia).";
            SetStatus(msg);
        }

        /// <summary>
        /// Bật/Tắt bảng Cài đặt (Audio, Đồ họa, Phím điều khiển).
        /// </summary>
        public void OnSettingsClicked()
        {
            if (SettingsMenuUI.Instance != null)
            {
                SettingsMenuUI.Instance.Toggle();
            }
            else
            {
                Debug.LogWarning("[MainMenuUI] SettingsMenuUI chưa được khởi tạo!");
            }
        }

        /// <summary>
        /// Đổi bản đồ thi đấu.
        /// </summary>
        public void OnToggleTrackClicked()
        {
            selectedTrack = (selectedTrack == 0) ? 1 : 0;
            UpdateTrackDisplay();

            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.SelectTrack(selectedTrack);
            }
        }

        /// <summary>
        /// Thoát ứng dụng.
        /// </summary>
        public void OnQuitClicked()
        {
            Debug.Log("[MainMenuUI] Thoát game.");
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        /// <summary>
        /// Rời phòng hiện tại về Menu chính.
        /// </summary>
        public void OnDisconnectClicked()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }

            ShowLobbyView(false);
            SetStatus("Đã rời phòng về Menu chính.");
        }

        /// <summary>
        /// Bắt đầu trận đấu từ phòng chờ (Host kích hoạt).
        /// </summary>
        public void OnStartMatchClicked()
        {
            SetStatus("Bắt đầu trận đấu! Đang nạp đường đua...");
            StartCoroutine(StartMatchRoutine(isBotsEnabled));
        }
        #endregion

        #region UI Updates
        private void ShowLobbyView(bool showLobby)
        {
            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(!showLobby);
            if (lobbyPanel != null)
            {
                lobbyPanel.SetActive(showLobby);
                if (showLobby)
                {
                    AutoWireButtons();
                    EnsureBotButtonsExist();
                    BindAllButtonListeners();
                    UpdateBotsDisplay();
                }
            }
        }

        private void UpdateTrackDisplay()
        {
            string trackName = (selectedTrack == 0)
                ? "BẢN ĐỒ 1: CITY CIRCUIT (ĐƯỜNG PHỐ)"
                : "BẢN ĐỒ 2: INDUSTRIAL (NHÀ MÁY & XE LỬA)";

            if (trackTitleText != null) trackTitleText.text = trackName;
            if (trackTitleLegacyText != null) trackTitleLegacyText.text = trackName;

            string btnLabel = (selectedTrack == 0)
                ? "ĐỔI BẢN ĐỒ (HIỆN TẠI: TRACK 1)"
                : "ĐỔI BẢN ĐỒ (HIỆN TẠI: TRACK 2)";

            UpdateButtonLabel(trackButton, btnLabel);
            UpdateButtonLabel(lobbyTrackButton, btnLabel);
        }

        private void UpdateBotsDisplay()
        {
            string botText = isBotsEnabled
                ? "AI BOTS: BẬT (TỰ ĐIỀN ĐỦ 8 XE)"
                : "AI BOTS: TẮT (CHỈ NGƯỜI CHƠI)";

            Color botColor = isBotsEnabled
                ? new Color(0.18f, 0.75f, 0.95f)
                : new Color(0.45f, 0.48f, 0.55f);

            UpdateButtonFull(botToggleButton, botText, botColor);
            UpdateButtonFull(lobbyBotsButton, botText, botColor);
        }

        private void UpdateButtonLabel(Button btn, string label)
        {
            if (btn == null) return;
            var txt = btn.GetComponentInChildren<UnityEngine.UI.Text>();
            if (txt != null) txt.text = label;
            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.text = label;
        }

        private void UpdateButtonFull(Button btn, string label, Color color)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = color;

            var txt = btn.GetComponentInChildren<UnityEngine.UI.Text>();
            if (txt != null) txt.text = label;
            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.text = label;
        }

        private void ApplyTransportSettings()
        {
            string ip = (ipInputField != null && !string.IsNullOrEmpty(ipInputField.text)) ? ipInputField.text : "127.0.0.1";
            ushort port = 7777;
            if (portInputField != null && ushort.TryParse(portInputField.text, out ushort parsedPort))
            {
                port = parsedPort;
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
            {
                utp.SetConnectionData(ip, port);
            }
        }

        private void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message;
            if (statusLegacyText != null) statusLegacyText.text = message;
            Debug.Log($"[MainMenuUI] {message}");
        }

        private IEnumerator StartMatchRoutine(bool fillBots)
        {
            SetStatus("Đang chuẩn bị nạp đường đua...");

            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.fillEmptyWithBots = fillBots;
                LobbyManager.Instance.selectedTrackIndex = selectedTrack;
            }
            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.FillEmptySlotsWithBots = fillBots;
            }

            // Chờ tối đa 2 giây cho Server khởi động hoàn tất nếu đang bật NGO
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                float timeout = 2.0f;
                while (!(NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsHost) && timeout > 0f)
                {
                    yield return new WaitForSeconds(0.1f);
                    timeout -= 0.1f;
                }
            }

            string trackScene = (selectedTrack == 0)
                ? GameSceneLoader.SCENE_CITY_CIRCUIT
                : GameSceneLoader.SCENE_INDUSTRIAL;

            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.LoadRaceTrack(trackScene);
            }
            else if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null && NetworkManager.Singleton.IsServer)
            {
                NetworkManager.Singleton.SceneManager.LoadScene(trackScene, LoadSceneMode.Single);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(trackScene);
            }
        }
        #endregion
    }
}
