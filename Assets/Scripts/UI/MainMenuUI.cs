using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Worlzz.Network;
using Worlzz.SceneManagement;
using Worlzz.Sprites;

namespace Worlzz.UI
{
    [System.Serializable]
    public class LobbySlotUIElements
    {
        public GameObject slotRoot;
        public Image slotBackground;
        public TextMeshProUGUI titleText;
        public TextMeshProUGUI readyBadgeText;
        public Image carImage;
        public TextMeshProUGUI carNameText;
        public TextMeshProUGUI driverNameText;
        public GameObject waitingGroup;
        public GameObject localControlsGroup;
        public Button prevCarButton;
        public Button nextCarButton;
    }

    /// <summary>
    /// Giao diện chính Main Menu (uGUI Canvas) hoàn chỉnh cho Game Worlzz 2D:
    /// - Quản lý hiển thị các Panel: Main Buttons, Showroom Car Selector, Join Room Modal, Two-Way Lobby Modal (hỗ trợ tối đa 8 người chơi).
    /// - Hiển thị xe đua Showroom, hiệu ứng xoay, chuyển đổi xe và tài xế trong thời gian thực.
    /// - Phòng chờ (Lobby Modal) đồng bộ hai chiều trực quan cho cả 8 vị trí (Host + 7 Khách),
    ///   xem được xe và trạng thái Sẵn sàng của nhau trong thời gian thực, Host quản lý bản đồ và bắt đầu trận đấu.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        public static MainMenuUI Instance { get; private set; }

        [Header("Menu Panels")]
        [SerializeField] private GameObject mainButtonsPanel;
        [SerializeField] private GameObject showroomCarPanel;
        [SerializeField] private GameObject joinRoomPanel;
        [SerializeField] private GameObject trackSelectPanel;
        [SerializeField] private GameObject lobbyPanel;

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
        [SerializeField] private Button garageButton;
        [SerializeField] private Button modeSelectButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Showroom Car Selector (uGUI)")]
        [SerializeField] private Transform showroomCarTransform;
        [SerializeField] private float carSpinSpeed = 15f;
        [SerializeField] private Button prevCarButton;
        [SerializeField] private Button nextCarButton;
        [SerializeField] private TextMeshProUGUI showroomCarNameText;
        [SerializeField] private TextMeshProUGUI showroomDriverNameText;

        [Header("Join Code Modal (uGUI)")]
        [SerializeField] private TMP_InputField joinCodeInputField;
        [SerializeField] private Button pasteCodeButton;
        [SerializeField] private Button enterCodeButton;
        [SerializeField] private Button closeJoinButton;
        [SerializeField] private Button refreshWifiButton;
        [SerializeField] private TextMeshProUGUI joinCodeErrorText;
        [SerializeField] private TextMeshProUGUI wifiStatusText;

        [Header("Two-Way Cyberpunk Lobby Modal (uGUI)")]
        [SerializeField] private TextMeshProUGUI lobbyRoomCodeText;
        [SerializeField] private Button lobbyCopyCodeButton;
        [SerializeField] private TextMeshProUGUI lobbyPlayerCountText;
        [SerializeField] private TextMeshProUGUI lobbyTrackTitleText;
        [SerializeField] private Button lobbyTrackButton;
        [SerializeField] private TextMeshProUGUI lobbyBotsTitleText;
        [SerializeField] private Button lobbyBotsButton;

        // 8-Player Lobby Slots
        [Header("Lobby - 8 Player Slots (uGUI)")]
        [SerializeField] private LobbySlotUIElements[] lobbySlots = new LobbySlotUIElements[8];
        [SerializeField] private Button lobbyMyPrevCarButton;
        [SerializeField] private Button lobbyMyNextCarButton;
        [SerializeField] private TextMeshProUGUI lobbyMyCarText;

        // Host Card (Legacy / Slot 0 reference)
        [Header("Lobby - Host Card (Slot 0)")]
        [SerializeField] private TextMeshProUGUI hostCardTitleText;
        [SerializeField] private TextMeshProUGUI hostReadyBadgeText;
        [SerializeField] private Image hostCarImage;
        [SerializeField] private TextMeshProUGUI hostCarNameText;
        [SerializeField] private TextMeshProUGUI hostDriverNameText;
        [SerializeField] private Button hostPrevCarButton;
        [SerializeField] private Button hostNextCarButton;

        // Client Card
        [Header("Lobby - Client Card")]
        [SerializeField] private TextMeshProUGUI clientCardTitleText;
        [SerializeField] private TextMeshProUGUI clientReadyBadgeText;
        [SerializeField] private Image clientCarImage;
        [SerializeField] private TextMeshProUGUI clientCarNameText;
        [SerializeField] private TextMeshProUGUI clientDriverNameText;
        [SerializeField] private Button clientPrevCarButton;
        [SerializeField] private Button clientNextCarButton;
        [SerializeField] private GameObject clientWaitingGroup;
        [SerializeField] private Button clientReadyButton;
        [SerializeField] private TextMeshProUGUI clientStatusHintText;

        // Footer Actions
        [Header("Lobby - Footer Actions")]
        [SerializeField] private Button disbandRoomButton;
        [SerializeField] private Button leaveRoomButton;
        [SerializeField] private Button startMatchButton;

        [Header("State")]
        private SpriteRenderer showroomCarRenderer;
        private Sprite[] allCarSprites;
        private int selectedCarVariant = 0;
        private int selectedTrack = 0;
        private bool isBotsEnabled = true;

        private bool isInLobby = false;
        private bool isLocalClientReady = false;
        private float copiedFeedbackTimer = 0f;

        public bool IsInLobby => isInLobby;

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
            EnsureShowroomCar();
            BindAllButtonListeners();

            if (LobbyManager.Instance != null)
            {
                isBotsEnabled = LobbyManager.Instance.fillEmptyWithBots;
                selectedTrack = LobbyManager.Instance.selectedTrackIndex;
                LobbyManager.Instance.OnLobbyStateChanged -= UpdateAllLobbyUIElements;
                LobbyManager.Instance.OnLobbyStateChanged += UpdateAllLobbyUIElements;
            }

            selectedCarVariant = PlayerPrefs.GetInt("SelectedCarVariant", 0);
            UpdateShowroomCarUI();
            UpdateTrackDisplay();
            UpdateBotsDisplay();
            SetStatus("Chào mừng đến với Worlzz! Chọn chế độ để bắt đầu.");

            if (RoomCodeManager.Instance == null)
            {
                gameObject.AddComponent<RoomCodeManager>();
            }

            UpdateButtonLabel(hostButton, "1. TẠO PHÒNG (MÃ JOIN CODE)");
            UpdateButtonLabel(joinButton, "2. NHẬP MÃ PHÒNG (JOIN CODE)");
            UpdateButtonLabel(quickRaceButton, "3. CHƠI ĐƠN VỚI BOT (QUICK RACE)");
            UpdateButtonLabel(modeSelectButton, "4. CHỌN CHẾ ĐỘ & GIẢI CÚP (MODES)");
            UpdateButtonLabel(garageButton, "5. XƯỞNG & NÂNG CẤP XE (GARAGE)");
            UpdateButtonLabel(settingsButton, "8. CÀI ĐẶT (SETTINGS)");
            UpdateButtonLabel(quitButton, "9. THOÁT GAME");

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleNetworkClientConnected;
                NetworkManager.Singleton.OnClientConnectedCallback += HandleNetworkClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleNetworkClientDisconnected;
                NetworkManager.Singleton.OnClientDisconnectCallback += HandleNetworkClientDisconnected;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.OnLobbyStateChanged -= UpdateAllLobbyUIElements;
            }

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleNetworkClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleNetworkClientDisconnected;
            }
        }

        private void Update()
        {
            if (showroomCarTransform != null && !isInLobby)
            {
                showroomCarTransform.Rotate(Vector3.forward, -carSpinSpeed * Time.deltaTime);
            }

            if (copiedFeedbackTimer > 0f && Time.unscaledTime > copiedFeedbackTimer)
            {
                copiedFeedbackTimer = 0f;
                if (lobbyCopyCodeButton != null)
                {
                    UpdateButtonLabel(lobbyCopyCodeButton, "SAO CHÉP MÃ");
                }
            }
        }

        #region Auto-Wire Setup
        private void AutoWirePanels()
        {
            if (mainButtonsPanel == null)
            {
                Transform t = transform.Find("ButtonsPanel");
                if (t != null) mainButtonsPanel = t.gameObject;
            }
            if (showroomCarPanel == null)
            {
                Transform t = transform.Find("ShowroomCarPanel");
                if (t != null) showroomCarPanel = t.gameObject;
            }
            if (joinRoomPanel == null)
            {
                Transform t = transform.Find("JoinRoomPanel");
                if (t != null) joinRoomPanel = t.gameObject;
            }
            if (lobbyPanel == null)
            {
                Transform t = transform.Find("LobbyPanel");
                if (t != null) lobbyPanel = t.gameObject;
            }
        }

        private void AutoWireButtons()
        {
            // Main buttons
            Button[] allButtons = GetComponentsInChildren<Button>(true);
            foreach (var btn in allButtons)
            {
                string bName = btn.name.ToLower();
                if (quickRaceButton == null && bName.Contains("quick")) quickRaceButton = btn;
                else if (hostButton == null && bName.Contains("host") && !bName.Contains("prev") && !bName.Contains("next")) hostButton = btn;
                else if (joinButton == null && bName.Contains("join") && !bName.Contains("close") && !bName.Contains("enter") && !bName.Contains("code")) joinButton = btn;
                else if (trackButton == null && bName == "trackbtn") trackButton = btn;
                else if (botToggleButton == null && bName == "bottogglebtn") botToggleButton = btn;
                else if (garageButton == null && bName.Contains("garage")) garageButton = btn;
                else if (modeSelectButton == null && (bName.Contains("mode") || bName.Contains("cup") || bName.Contains("championship"))) modeSelectButton = btn;
                else if (settingsButton == null && bName.Contains("setting")) settingsButton = btn;
                else if (quitButton == null && bName.Contains("quit")) quitButton = btn;
            }

            // Showroom buttons & text
            if (showroomCarPanel != null)
            {
                if (prevCarButton == null)
                {
                    Transform t = showroomCarPanel.transform.Find("PrevCarBtn");
                    if (t != null) prevCarButton = t.GetComponent<Button>();
                }
                if (nextCarButton == null)
                {
                    Transform t = showroomCarPanel.transform.Find("NextCarBtn");
                    if (t != null) nextCarButton = t.GetComponent<Button>();
                }
                if (showroomCarNameText == null)
                {
                    Transform t = showroomCarPanel.transform.Find("CarNameText");
                    if (t != null) showroomCarNameText = t.GetComponent<TextMeshProUGUI>();
                }
                if (showroomDriverNameText == null)
                {
                    Transform t = showroomCarPanel.transform.Find("DriverNameText");
                    if (t != null) showroomDriverNameText = t.GetComponent<TextMeshProUGUI>();
                }
            }

            // Join Room Modal
            if (joinRoomPanel != null)
            {
                if (joinCodeInputField == null) joinCodeInputField = joinRoomPanel.GetComponentInChildren<TMP_InputField>(true);
                if (pasteCodeButton == null)
                {
                    Transform t = joinRoomPanel.transform.Find("PasteCodeBtn");
                    if (t != null) pasteCodeButton = t.GetComponent<Button>();
                }
                if (enterCodeButton == null)
                {
                    Transform t = joinRoomPanel.transform.Find("EnterCodeBtn");
                    if (t != null) enterCodeButton = t.GetComponent<Button>();
                }
                if (closeJoinButton == null)
                {
                    Transform t = joinRoomPanel.transform.Find("CloseJoinBtn");
                    if (t != null) closeJoinButton = t.GetComponent<Button>();
                }
                if (refreshWifiButton == null)
                {
                    Transform t = joinRoomPanel.transform.Find("RefreshWifiBtn");
                    if (t != null) refreshWifiButton = t.GetComponent<Button>();
                }
                if (joinCodeErrorText == null)
                {
                    Transform t = joinRoomPanel.transform.Find("JoinCodeErrorText");
                    if (t != null) joinCodeErrorText = t.GetComponent<TextMeshProUGUI>();
                }
                if (wifiStatusText == null)
                {
                    Transform t = joinRoomPanel.transform.Find("WifiStatusText");
                    if (t != null) wifiStatusText = t.GetComponent<TextMeshProUGUI>();
                }
            }

            // Lobby Modal
            if (lobbyPanel != null)
            {
                if (lobbyRoomCodeText == null)
                {
                    Transform t = lobbyPanel.transform.Find("LobbyRoomCode");
                    if (t != null) lobbyRoomCodeText = t.GetComponent<TextMeshProUGUI>();
                }
                if (lobbyCopyCodeButton == null)
                {
                    Transform t = lobbyPanel.transform.Find("LobbyCopyCodeBtn");
                    if (t != null) lobbyCopyCodeButton = t.GetComponent<Button>();
                }
                if (lobbyPlayerCountText == null)
                {
                    Transform t = lobbyPanel.transform.Find("LobbyPlayerCount");
                    if (t != null) lobbyPlayerCountText = t.GetComponent<TextMeshProUGUI>();
                }
                if (lobbyTrackTitleText == null)
                {
                    Transform t = lobbyPanel.transform.Find("LobbyTrackTitle");
                    if (t != null) lobbyTrackTitleText = t.GetComponent<TextMeshProUGUI>();
                }
                if (lobbyTrackButton == null)
                {
                    Transform t = lobbyPanel.transform.Find("LobbyTrackBtn");
                    if (t != null) lobbyTrackButton = t.GetComponent<Button>();
                }
                if (lobbyBotsTitleText == null)
                {
                    Transform t = lobbyPanel.transform.Find("LobbyBotsTitle");
                    if (t != null) lobbyBotsTitleText = t.GetComponent<TextMeshProUGUI>();
                }
                if (lobbyBotsButton == null)
                {
                    Transform t = lobbyPanel.transform.Find("LobbyBotsBtn");
                    if (t != null) lobbyBotsButton = t.GetComponent<Button>();
                }

                EnsureLobby8SlotsRuntime();

                // 8-Player Lobby Slots Auto-wire
                if (lobbySlots == null || lobbySlots.Length != 8)
                {
                    lobbySlots = new LobbySlotUIElements[8];
                }

                for (int i = 0; i < 8; i++)
                {
                    Transform slotT = lobbyPanel.transform.Find($"Slot_{i}") ?? lobbyPanel.transform.Find($"PlayerCard_{i}");
                    if (slotT != null)
                    {
                        if (lobbySlots[i] == null) lobbySlots[i] = new LobbySlotUIElements();
                        lobbySlots[i].slotRoot = slotT.gameObject;
                        lobbySlots[i].slotBackground = slotT.GetComponent<Image>();
                        lobbySlots[i].titleText = slotT.Find("SlotTitle")?.GetComponent<TextMeshProUGUI>();
                        lobbySlots[i].readyBadgeText = slotT.Find("SlotReadyBadge")?.GetComponent<TextMeshProUGUI>();
                        lobbySlots[i].carImage = slotT.Find("SlotCarImage")?.GetComponent<Image>();
                        lobbySlots[i].carNameText = slotT.Find("SlotCarName")?.GetComponent<TextMeshProUGUI>();
                        lobbySlots[i].driverNameText = slotT.Find("SlotDriverName")?.GetComponent<TextMeshProUGUI>();
                        lobbySlots[i].waitingGroup = slotT.Find("SlotWaitingGroup")?.gameObject;
                        lobbySlots[i].localControlsGroup = slotT.Find("SlotControlsGroup")?.gameObject;
                        lobbySlots[i].prevCarButton = slotT.Find("SlotPrevBtn")?.GetComponent<Button>() ?? slotT.Find("SlotControlsGroup/SlotPrevBtn")?.GetComponent<Button>();
                        lobbySlots[i].nextCarButton = slotT.Find("SlotNextBtn")?.GetComponent<Button>() ?? slotT.Find("SlotControlsGroup/SlotNextBtn")?.GetComponent<Button>();
                    }
                }

                if (lobbyMyPrevCarButton == null) lobbyMyPrevCarButton = lobbyPanel.transform.Find("LobbyMyPrevCarBtn")?.GetComponent<Button>();
                if (lobbyMyNextCarButton == null) lobbyMyNextCarButton = lobbyPanel.transform.Find("LobbyMyNextCarBtn")?.GetComponent<Button>();
                if (lobbyMyCarText == null) lobbyMyCarText = lobbyPanel.transform.Find("LobbyMyCarText")?.GetComponent<TextMeshProUGUI>();

                // Host Card (Legacy)
                Transform hostCard = lobbyPanel.transform.Find("HostCard");
                if (hostCard != null)
                {
                    if (hostCardTitleText == null) hostCardTitleText = hostCard.Find("HostCardTitle")?.GetComponent<TextMeshProUGUI>();
                    if (hostReadyBadgeText == null) hostReadyBadgeText = hostCard.Find("HostReadyBadge")?.GetComponent<TextMeshProUGUI>();
                    if (hostCarImage == null) hostCarImage = hostCard.Find("HostCarImage")?.GetComponent<Image>();
                    if (hostCarNameText == null) hostCarNameText = hostCard.Find("HostCarName")?.GetComponent<TextMeshProUGUI>();
                    if (hostDriverNameText == null) hostDriverNameText = hostCard.Find("HostDriverName")?.GetComponent<TextMeshProUGUI>();
                    if (hostPrevCarButton == null) hostPrevCarButton = hostCard.Find("HostPrevCarBtn")?.GetComponent<Button>();
                    if (hostNextCarButton == null) hostNextCarButton = hostCard.Find("HostNextCarBtn")?.GetComponent<Button>();
                }

                // Client Card
                Transform clientCard = lobbyPanel.transform.Find("ClientCard");
                if (clientCard != null)
                {
                    if (clientCardTitleText == null) clientCardTitleText = clientCard.Find("ClientCardTitle")?.GetComponent<TextMeshProUGUI>();
                    if (clientReadyBadgeText == null) clientReadyBadgeText = clientCard.Find("ClientReadyBadge")?.GetComponent<TextMeshProUGUI>();
                    if (clientCarImage == null) clientCarImage = clientCard.Find("ClientCarImage")?.GetComponent<Image>();
                    if (clientCarNameText == null) clientCarNameText = clientCard.Find("ClientCarName")?.GetComponent<TextMeshProUGUI>();
                    if (clientDriverNameText == null) clientDriverNameText = clientCard.Find("ClientDriverName")?.GetComponent<TextMeshProUGUI>();
                    if (clientPrevCarButton == null) clientPrevCarButton = clientCard.Find("ClientPrevCarBtn")?.GetComponent<Button>();
                    if (clientNextCarButton == null) clientNextCarButton = clientCard.Find("ClientNextCarBtn")?.GetComponent<Button>();
                    if (clientWaitingGroup == null) clientWaitingGroup = clientCard.Find("ClientWaitingText")?.gameObject;
                }

                // Footer Buttons
                if (disbandRoomButton == null) disbandRoomButton = lobbyPanel.transform.Find("DisbandRoomBtn")?.GetComponent<Button>();
                if (leaveRoomButton == null) leaveRoomButton = lobbyPanel.transform.Find("LeaveRoomBtn")?.GetComponent<Button>();
                if (startMatchButton == null) startMatchButton = lobbyPanel.transform.Find("StartMatchBtn")?.GetComponent<Button>();
                if (clientReadyButton == null) clientReadyButton = lobbyPanel.transform.Find("ClientReadyBtn")?.GetComponent<Button>();
                if (clientStatusHintText == null) clientStatusHintText = lobbyPanel.transform.Find("ClientStatusHint")?.GetComponent<TextMeshProUGUI>();
            }
        }

        private void EnsureBotButtonsExist()
        {
            if (mainButtonsPanel != null && botToggleButton == null)
            {
                Transform existing = mainButtonsPanel.transform.Find("BotToggleBtn");
                if (existing != null) botToggleButton = existing.GetComponent<Button>();
            }
        }

        private void EnsureLobby8SlotsRuntime()
        {
            if (lobbyPanel == null) return;

            // Luôn ẩn 2 thẻ cũ (HostCard và ClientCard) nếu đang tồn tại để không đè lên lưới 8 vị trí
            Transform oldHost = lobbyPanel.transform.Find("HostCard");
            if (oldHost != null) oldHost.gameObject.SetActive(false);
            Transform oldClient = lobbyPanel.transform.Find("ClientCard");
            if (oldClient != null) oldClient.gameObject.SetActive(false);

            // Nếu đã có Slot_0 từ scene setup thì bỏ qua bước khởi tạo mới
            if (lobbyPanel.transform.Find("Slot_0") != null) return;

            // Mở rộng kích thước LobbyPanel vừa cho 8 thẻ (1360 x 750)
            RectTransform lmRt = lobbyPanel.GetComponent<RectTransform>();
            if (lmRt != null)
            {
                lmRt.sizeDelta = new Vector2(1360, 750);
            }

            TMP_FontAsset font = statusText != null ? statusText.font : (trackTitleText != null ? trackTitleText.font : null);

            // Lưới 8 người chơi: 2 hàng x 4 cột
            float[] colX = new float[] { -480f, -160f, 160f, 480f };
            float[] rowY = new float[] { 95f, -115f };

            if (lobbySlots == null || lobbySlots.Length != 8)
            {
                lobbySlots = new LobbySlotUIElements[8];
            }

            for (int i = 0; i < 8; i++)
            {
                int r = i / 4;
                int c = i % 4;
                Vector2 cardPos = new Vector2(colX[c], rowY[r]);

                GameObject slotObj = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                slotObj.transform.SetParent(lobbyPanel.transform, false);
                RectTransform sRt = slotObj.GetComponent<RectTransform>();
                sRt.anchoredPosition = cardPos;
                sRt.sizeDelta = new Vector2(300, 190);
                slotObj.GetComponent<Image>().color = (i == 0)
                    ? new Color(0.08f, 0.16f, 0.28f, 0.98f)
                    : new Color(0.05f, 0.08f, 0.16f, 0.95f);

                LobbySlotUIElements slotUI = new LobbySlotUIElements();
                slotUI.slotRoot = slotObj;
                slotUI.slotBackground = slotObj.GetComponent<Image>();

                string defaultTitle = (i == 0) ? "[HOST] CHỦ PHÒNG [BẠN]" : $"TAY ĐUA #{i + 1}";
                Color titleColor = (i == 0) ? new Color(1f, 0.85f, 0.2f) : new Color(0.2f, 0.85f, 1f);
                slotUI.titleText = CreateRuntimeTMPText(slotObj.transform, "SlotTitle", defaultTitle, new Vector2(280, 28), 16, titleColor, font);
                slotUI.titleText.rectTransform.anchoredPosition = new Vector2(0, 72);

                string defaultBadge = (i == 0) ? "[ HOST - SẴN SÀNG ]" : "[ - CHỜ NGƯỜI CHƠI - ]";
                Color badgeColor = (i == 0) ? Color.green : Color.gray;
                slotUI.readyBadgeText = CreateRuntimeTMPText(slotObj.transform, "SlotReadyBadge", defaultBadge, new Vector2(280, 22), 13, badgeColor, font);
                slotUI.readyBadgeText.rectTransform.anchoredPosition = new Vector2(0, 48);

                Image sImg = CreateRuntimeImage(slotObj.transform, "SlotCarImage", new Vector2(0, 8), new Vector2(110, 55), Color.white);
                if (i > 0) sImg.gameObject.SetActive(false);
                slotUI.carImage = sImg;

                TextMeshProUGUI sCar = CreateRuntimeTMPText(slotObj.transform, "SlotCarName", "RED TURBO", new Vector2(280, 22), 15, new Color(1f, 0.85f, 0.2f), font);
                sCar.rectTransform.anchoredPosition = new Vector2(0, -32);
                if (i > 0) sCar.gameObject.SetActive(false);
                slotUI.carNameText = sCar;

                TextMeshProUGUI sDriver = CreateRuntimeTMPText(slotObj.transform, "SlotDriverName", "Tài xế: Brian", new Vector2(280, 20), 13, Color.yellow, font);
                sDriver.rectTransform.anchoredPosition = new Vector2(0, -52);
                if (i > 0) sDriver.gameObject.SetActive(false);
                slotUI.driverNameText = sDriver;

                // Waiting group
                GameObject waitGrp = new GameObject("SlotWaitingGroup", typeof(RectTransform));
                waitGrp.transform.SetParent(slotObj.transform, false);
                RectTransform wgRt = waitGrp.GetComponent<RectTransform>();
                wgRt.anchoredPosition = new Vector2(0, -10);
                wgRt.sizeDelta = new Vector2(280, 50);
                CreateRuntimeTMPText(waitGrp.transform, "WaitText", "Đang chờ người chơi...", new Vector2(280, 40), 13, new Color(0.6f, 0.8f, 1f), font);
                waitGrp.SetActive(i > 0);
                slotUI.waitingGroup = waitGrp;

                // Controls group
                GameObject ctrlGrp = new GameObject("SlotControlsGroup", typeof(RectTransform));
                ctrlGrp.transform.SetParent(slotObj.transform, false);
                RectTransform cgRt = ctrlGrp.GetComponent<RectTransform>();
                cgRt.anchoredPosition = new Vector2(0, -74);
                cgRt.sizeDelta = new Vector2(280, 28);

                GameObject btnPrev = CreateRuntimeButton(ctrlGrp.transform, "SlotPrevBtn", "< ĐỔI XE", new Vector2(-65, 0), new Vector2(95, 26), new Color(0.12f, 0.35f, 0.55f), font);
                GameObject btnNext = CreateRuntimeButton(ctrlGrp.transform, "SlotNextBtn", "ĐỔI XE >", new Vector2(65, 0), new Vector2(95, 26), new Color(0.12f, 0.35f, 0.55f), font);
                ctrlGrp.SetActive(i == 0);
                slotUI.localControlsGroup = ctrlGrp;
                slotUI.prevCarButton = btnPrev.GetComponent<Button>();
                slotUI.nextCarButton = btnNext.GetComponent<Button>();

                lobbySlots[i] = slotUI;
            }

            // Thanh Footer: Cụm đổi xe nhanh ở giữa
            if (lobbyMyPrevCarButton == null)
            {
                Transform t = lobbyPanel.transform.Find("LobbyMyPrevCarBtn");
                if (t != null)
                {
                    lobbyMyPrevCarButton = t.GetComponent<Button>();
                }
                else
                {
                    GameObject btnMyPrev = CreateRuntimeButton(lobbyPanel.transform, "LobbyMyPrevCarBtn", "<", new Vector2(-140, -305), new Vector2(50, 46), new Color(0.15f, 0.45f, 0.65f), font);
                    lobbyMyPrevCarButton = btnMyPrev.GetComponent<Button>();
                }
            }
            if (lobbyMyCarText == null)
            {
                Transform t = lobbyPanel.transform.Find("LobbyMyCarText");
                if (t != null)
                {
                    lobbyMyCarText = t.GetComponent<TextMeshProUGUI>();
                }
                else
                {
                    lobbyMyCarText = CreateRuntimeTMPText(lobbyPanel.transform, "LobbyMyCarText", "RED TURBO", new Vector2(210, 46), 18, new Color(1f, 0.9f, 0.2f), font);
                    lobbyMyCarText.rectTransform.anchoredPosition = new Vector2(0, -305);
                }
            }
            if (lobbyMyNextCarButton == null)
            {
                Transform t = lobbyPanel.transform.Find("LobbyMyNextCarBtn");
                if (t != null)
                {
                    lobbyMyNextCarButton = t.GetComponent<Button>();
                }
                else
                {
                    GameObject btnMyNext = CreateRuntimeButton(lobbyPanel.transform, "LobbyMyNextCarBtn", ">", new Vector2(140, -305), new Vector2(50, 46), new Color(0.15f, 0.45f, 0.65f), font);
                    lobbyMyNextCarButton = btnMyNext.GetComponent<Button>();
                }
            }

            // Điều chỉnh lại vị trí các nút Footer chuẩn vị trí Y = -305
            RepositionElement(lobbyPanel.transform.Find("DisbandRoomBtn"), new Vector2(-480, -305), new Vector2(230, 48));
            RepositionElement(lobbyPanel.transform.Find("LeaveRoomBtn"), new Vector2(-480, -305), new Vector2(230, 48));
            RepositionElement(lobbyPanel.transform.Find("StartMatchBtn"), new Vector2(460, -305), new Vector2(340, 48));
            RepositionElement(lobbyPanel.transform.Find("ClientReadyBtn"), new Vector2(460, -305), new Vector2(320, 48));
            RepositionElement(lobbyPanel.transform.Find("ClientStatusHint"), new Vector2(460, -342), new Vector2(340, 22));
        }

        private static void RepositionElement(Transform t, Vector2 pos, Vector2 size)
        {
            if (t == null) return;
            RectTransform rt = t.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
        }

        private static TextMeshProUGUI CreateRuntimeTMPText(Transform parent, string name, string text, Vector2 size, float fontSize, Color color, TMP_FontAsset font, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static GameObject CreateRuntimeButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, TMP_FontAsset font)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = btnObj.GetComponent<Image>();
            img.color = bgColor;

            Button btn = btnObj.GetComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = bgColor * 1.25f;
            colors.pressedColor = bgColor * 0.8f;
            btn.colors = colors;

            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(btnObj.transform, false);
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;

            TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = label;
            tmp.fontSize = Mathf.Clamp(size.y * 0.42f, 11f, 18f);
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;

            return btnObj;
        }

        private static Image CreateRuntimeImage(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.color = color;
            img.preserveAspect = true;
            return img;
        }

        private void BindAllButtonListeners()
        {
            // Main menu
            if (quickRaceButton != null) { quickRaceButton.onClick.RemoveAllListeners(); quickRaceButton.onClick.AddListener(OnQuickRaceClicked); }
            if (hostButton != null) { hostButton.onClick.RemoveAllListeners(); hostButton.onClick.AddListener(OnHostGameClicked); }
            if (joinButton != null) { joinButton.onClick.RemoveAllListeners(); joinButton.onClick.AddListener(OnJoinGameClicked); }
            if (trackButton != null) { trackButton.onClick.RemoveAllListeners(); trackButton.onClick.AddListener(OnToggleTrackClicked); }
            if (botToggleButton != null) { botToggleButton.onClick.RemoveAllListeners(); botToggleButton.onClick.AddListener(OnToggleBotsClicked); }
            if (garageButton != null) { garageButton.onClick.RemoveAllListeners(); garageButton.onClick.AddListener(OnGarageClicked); }
            if (modeSelectButton != null) { modeSelectButton.onClick.RemoveAllListeners(); modeSelectButton.onClick.AddListener(OnModeSelectClicked); }
            if (settingsButton != null) { settingsButton.onClick.RemoveAllListeners(); settingsButton.onClick.AddListener(OnSettingsClicked); }
            if (quitButton != null) { quitButton.onClick.RemoveAllListeners(); quitButton.onClick.AddListener(OnQuitClicked); }

            // Showroom
            if (prevCarButton != null) { prevCarButton.onClick.RemoveAllListeners(); prevCarButton.onClick.AddListener(PrevCar); }
            if (nextCarButton != null) { nextCarButton.onClick.RemoveAllListeners(); nextCarButton.onClick.AddListener(NextCar); }

            // Join Room Modal
            if (pasteCodeButton != null) { pasteCodeButton.onClick.RemoveAllListeners(); pasteCodeButton.onClick.AddListener(OnPasteCodeClicked); }
            if (enterCodeButton != null) { enterCodeButton.onClick.RemoveAllListeners(); enterCodeButton.onClick.AddListener(OnEnterCodeClicked); }
            if (closeJoinButton != null) { closeJoinButton.onClick.RemoveAllListeners(); closeJoinButton.onClick.AddListener(OnCloseJoinClicked); }
            if (refreshWifiButton != null) { refreshWifiButton.onClick.RemoveAllListeners(); refreshWifiButton.onClick.AddListener(OnRefreshWifiClicked); }

            // Lobby Modal
            if (lobbyCopyCodeButton != null) { lobbyCopyCodeButton.onClick.RemoveAllListeners(); lobbyCopyCodeButton.onClick.AddListener(OnCopyCodeClicked); }
            if (lobbyTrackButton != null) { lobbyTrackButton.onClick.RemoveAllListeners(); lobbyTrackButton.onClick.AddListener(OnToggleTrackClicked); }
            if (lobbyBotsButton != null) { lobbyBotsButton.onClick.RemoveAllListeners(); lobbyBotsButton.onClick.AddListener(OnToggleBotsClicked); }

            if (lobbyMyPrevCarButton != null) { lobbyMyPrevCarButton.onClick.RemoveAllListeners(); lobbyMyPrevCarButton.onClick.AddListener(PrevCar); }
            if (lobbyMyNextCarButton != null) { lobbyMyNextCarButton.onClick.RemoveAllListeners(); lobbyMyNextCarButton.onClick.AddListener(NextCar); }

            if (lobbySlots != null)
            {
                foreach (var s in lobbySlots)
                {
                    if (s == null) continue;
                    if (s.prevCarButton != null) { s.prevCarButton.onClick.RemoveAllListeners(); s.prevCarButton.onClick.AddListener(PrevCar); }
                    if (s.nextCarButton != null) { s.nextCarButton.onClick.RemoveAllListeners(); s.nextCarButton.onClick.AddListener(NextCar); }
                }
            }

            if (hostPrevCarButton != null) { hostPrevCarButton.onClick.RemoveAllListeners(); hostPrevCarButton.onClick.AddListener(PrevCar); }
            if (hostNextCarButton != null) { hostNextCarButton.onClick.RemoveAllListeners(); hostNextCarButton.onClick.AddListener(NextCar); }
            if (clientPrevCarButton != null) { clientPrevCarButton.onClick.RemoveAllListeners(); clientPrevCarButton.onClick.AddListener(PrevCar); }
            if (clientNextCarButton != null) { clientNextCarButton.onClick.RemoveAllListeners(); clientNextCarButton.onClick.AddListener(NextCar); }

            if (clientReadyButton != null) { clientReadyButton.onClick.RemoveAllListeners(); clientReadyButton.onClick.AddListener(ToggleClientReady); }
            if (disbandRoomButton != null) { disbandRoomButton.onClick.RemoveAllListeners(); disbandRoomButton.onClick.AddListener(OnDisconnectClicked); }
            if (leaveRoomButton != null) { leaveRoomButton.onClick.RemoveAllListeners(); leaveRoomButton.onClick.AddListener(OnDisconnectClicked); }
            if (startMatchButton != null) { startMatchButton.onClick.RemoveAllListeners(); startMatchButton.onClick.AddListener(OnStartMatchClicked); }
        }
        #endregion

        #region Showroom & Car Management
        private void EnsureShowroomCar()
        {
            if (showroomCarTransform == null)
            {
                GameObject sc = GameObject.Find("Showcase_Car");
                if (sc != null) showroomCarTransform = sc.transform;
            }
            if (showroomCarTransform != null && showroomCarRenderer == null)
            {
                showroomCarRenderer = showroomCarTransform.GetComponent<SpriteRenderer>();
            }

            if (allCarSprites == null || allCarSprites.Length == 0)
            {
                SpriteDatabase.EnsureLoaded();
                List<Sprite> list = new List<Sprite>();
                for (int i = 0; i < SpriteDatabase.CarCount; i++)
                {
                    Sprite s = SpriteDatabase.GetCarSprite(i);
                    if (s != null) list.Add(s);
                }

                if (list.Count == 0)
                {
                    var loaded = Resources.LoadAll<Sprite>("Cars_SpriteSheet");
                    if (loaded != null && loaded.Length > 0)
                    {
                        foreach (var s in loaded) if (s.name != "Car_Trailer") list.Add(s);
                    }
                }
                allCarSprites = list.ToArray();
            }
        }

        private void UpdateShowroomCar()
        {
            EnsureShowroomCar();
            if (allCarSprites == null || allCarSprites.Length == 0) return;

            selectedCarVariant = Mathf.Clamp(selectedCarVariant, 0, allCarSprites.Length - 1);
            if (showroomCarRenderer != null)
            {
                showroomCarRenderer.sprite = allCarSprites[selectedCarVariant];
            }
        }

        public void UpdateShowroomCarUI()
        {
            UpdateShowroomCar();
            string carName = GetCarDisplayName(selectedCarVariant);
            string driverName = GetDriverDisplayName(selectedCarVariant);

            string statSummary = selectedCarVariant switch
            {
                0 => "DÒNG: SUPERCAR | TỐC ĐỘ: 95% | GIA TỐC: 85% | CUA: 80% | HP: 100",
                1 => "DÒNG: SPORTS | TỐC ĐỘ: 88% | GIA TỐC: 88% | CUA: 85% | HP: 100",
                2 => "DÒNG: AGILE BUGGY | TỐC ĐỘ: 80% | GIA TỐC: 82% | CUA: 98% | HP: 90",
                3 => "DÒNG: MUSCLE CAR | TỐC ĐỘ: 78% | GIA TỐC: 96% | CUA: 75% | HP: 110",
                4 => "DÒNG: DRIFTER | TỐC ĐỘ: 85% | GIA TỐC: 85% | CUA: 92% | HP: 95",
                5 => "DÒNG: COMET | TỐC ĐỘ: 84% | GIA TỐC: 92% | CUA: 88% | HP: 85",
                6 => "DÒNG: INTERCEPTOR | TỐC ĐỘ: 90% | GIA TỐC: 86% | CUA: 84% | HP: 105",
                7 => "DÒNG: HEAVY TANK | TỐC ĐỘ: 74% | GIA TỐC: 80% | CUA: 70% | HP: 140",
                _ => "CÂN BẰNG TOÀN DIỆN | TỐC ĐỘ: 85% | GIA TỐC: 85% | CUA: 85%"
            };

            if (showroomCarNameText != null) showroomCarNameText.text = carName.ToUpper();
            if (showroomDriverNameText != null) showroomDriverNameText.text = $"Tài xế: {driverName}\n<color=#66DDFF><size=11>{statSummary}</size></color>";
        }

        public void SetSelectedCarFromGarage(int carVariant)
        {
            EnsureShowroomCar();
            if (allCarSprites != null && allCarSprites.Length > 0)
            {
                selectedCarVariant = Mathf.Clamp(carVariant, 0, allCarSprites.Length - 1);
            }
            else
            {
                selectedCarVariant = Mathf.Max(0, carVariant);
            }
            PlayerPrefs.SetInt("SelectedCarVariant", selectedCarVariant);
            PlayerPrefs.Save();
            UpdateShowroomCarUI();
        }

        public void NextCar()
        {
            EnsureShowroomCar();
            if (allCarSprites == null || allCarSprites.Length == 0) return;

            selectedCarVariant = (selectedCarVariant + 1) % allCarSprites.Length;
            PlayerPrefs.SetInt("SelectedCarVariant", selectedCarVariant);
            PlayerPrefs.Save();
            UpdateShowroomCarUI();

            if (isInLobby)
            {
                bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
                if (isHost)
                {
                    LobbyManager.Instance?.SetHostCarVariant(selectedCarVariant);
                }
                else
                {
                    LobbyManager.Instance?.SendClientUpdate(selectedCarVariant, isLocalClientReady, "Bạn");
                }
                UpdateAllLobbyUIElements();
            }
        }

        public void PrevCar()
        {
            EnsureShowroomCar();
            if (allCarSprites == null || allCarSprites.Length == 0) return;

            selectedCarVariant = (selectedCarVariant - 1 + allCarSprites.Length) % allCarSprites.Length;
            PlayerPrefs.SetInt("SelectedCarVariant", selectedCarVariant);
            PlayerPrefs.Save();
            UpdateShowroomCarUI();

            if (isInLobby)
            {
                bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
                if (isHost)
                {
                    LobbyManager.Instance?.SetHostCarVariant(selectedCarVariant);
                }
                else
                {
                    LobbyManager.Instance?.SendClientUpdate(selectedCarVariant, isLocalClientReady, "Bạn");
                }
                UpdateAllLobbyUIElements();
            }
        }

        public string GetCarDisplayName(int variant)
        {
            if (SpriteDatabase.CarNames != null && variant >= 0 && variant < SpriteDatabase.CarNames.Length)
            {
                return SpriteDatabase.CarNames[variant];
            }
            EnsureShowroomCar();
            if (allCarSprites != null && variant >= 0 && variant < allCarSprites.Length)
            {
                return allCarSprites[variant].name.Replace("Car_", "").Replace("_", " ");
            }
            return $"Xe #{variant + 1}";
        }

        public string GetDriverDisplayName(int variant)
        {
            if (SpriteDatabase.AvatarNames != null && SpriteDatabase.AvatarNames.Length > 0)
            {
                int idx = Mathf.Abs(variant) % SpriteDatabase.AvatarNames.Length;
                return SpriteDatabase.AvatarNames[idx];
            }
            return "Tay đua";
        }

        public Sprite GetCarSpriteByIndex(int variant)
        {
            EnsureShowroomCar();
            if (allCarSprites == null || allCarSprites.Length == 0) return null;
            int idx = Mathf.Clamp(variant, 0, allCarSprites.Length - 1);
            return allCarSprites[idx];
        }
        #endregion

        #region Two-Way Lobby UI Synchronization
        public void UpdateAllLobbyUIElements()
        {
            if (lobbyPanel == null || !lobbyPanel.activeSelf) return;

            string code = LobbyManager.Instance != null && !string.IsNullOrEmpty(LobbyManager.Instance.currentRoomCode)
                ? LobbyManager.Instance.currentRoomCode
                : (RoomCodeManager.Instance != null && !string.IsNullOrEmpty(RoomCodeManager.Instance.InternetRoomCode)
                    ? RoomCodeManager.Instance.InternetRoomCode
                    : RoomCodeManager.EncodeRoomCode(WifiNetworkHelper.GetLocalIPAddress(), 7777));

            bool isHost = NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsServer;
            int pCount = LobbyManager.Instance != null ? Mathf.Max(1, LobbyManager.Instance.playerSlots.Count) : 1;

            if (lobbyRoomCodeText != null)
            {
                lobbyRoomCodeText.text = isHost
                    ? $"MÃ PHÒNG (JOIN CODE): <color=#FFFF00>{code}</color>"
                    : $"MÃ PHÒNG: <color=#FFFF00>{code}</color> | <color=#50FF50>[V] ĐÃ KẾT NỐI VỚI CHỦ PHÒNG</color>";
            }

            if (lobbyPlayerCountText != null)
            {
                lobbyPlayerCountText.richText = true;
                lobbyPlayerCountText.textWrappingMode = TextWrappingModes.NoWrap;
                lobbyPlayerCountText.overflowMode = TextOverflowModes.Overflow;
                lobbyPlayerCountText.text = $"Sĩ số: {pCount} / 8 Tay đua";
            }

            // Bản đồ
            int trk = LobbyManager.Instance != null ? LobbyManager.Instance.selectedTrackIndex : selectedTrack;
            var trkMeta = GetTrackMetadataByMenuIndex(trk);
            string trkTitle = $"{trkMeta.displayName} ({trkMeta.themeName})";
            string trkNote = isHost ? "" : " <color=#A0E0FF>(Chủ phòng chọn)</color>";
            if (lobbyTrackTitleText != null) lobbyTrackTitleText.text = $"Đường đua: <color=yellow>{trkTitle}</color>{trkNote}";
            if (lobbyTrackButton != null) lobbyTrackButton.gameObject.SetActive(isHost);

            // AI Bots
            bool bots = LobbyManager.Instance != null ? LobbyManager.Instance.fillEmptyWithBots : isBotsEnabled;
            string botStatus = bots ? "BẬT (Điền đủ 8 xe)" : "TẮT (Chỉ người chơi)";
            string botNote = isHost ? "" : " (Chủ phòng)";
            if (lobbyBotsTitleText != null)
            {
                lobbyBotsTitleText.richText = true;
                lobbyBotsTitleText.textWrappingMode = TextWrappingModes.NoWrap;
                lobbyBotsTitleText.overflowMode = TextOverflowModes.Overflow;
                lobbyBotsTitleText.text = $"AI Bots: {botStatus}{botNote}";
            }
            if (lobbyBotsButton != null)
            {
                lobbyBotsButton.gameObject.SetActive(isHost);
                UpdateButtonLabel(lobbyBotsButton, bots ? "AI BOTS: BẬT" : "AI BOTS: TẮT");
            }

            var slots = LobbyManager.Instance != null ? LobbyManager.Instance.playerSlots : null;
            ulong myClientId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;

            // 1. CẬP NHẬT TOÀN BỘ 8 Ô NGƯỜI CHƠI (8 SLOTS GRID)
            for (int i = 0; i < 8; i++)
            {
                if (lobbySlots != null && i < lobbySlots.Length && lobbySlots[i] != null && lobbySlots[i].slotRoot != null)
                {
                    var sUI = lobbySlots[i];
                    bool hasSlotData = slots != null && i < slots.Count;
                    LobbyManager.PlayerSlotData pData = default;
                    if (hasSlotData)
                    {
                        pData = slots[i];
                    }
                    else if (i == 0 && isHost)
                    {
                        hasSlotData = true;
                        pData = new LobbyManager.PlayerSlotData
                        {
                            ClientId = myClientId,
                            IsHost = true,
                            IsReady = true,
                            SelectedCarVariant = selectedCarVariant,
                            PlayerName = "Chủ phòng (Host)"
                        };
                    }

                    if (hasSlotData)
                    {
                        bool isMe = (pData.ClientId == myClientId);
                        int carVar = pData.SelectedCarVariant;

                        if (sUI.waitingGroup != null) sUI.waitingGroup.SetActive(false);
                        if (sUI.carImage != null)
                        {
                            sUI.carImage.gameObject.SetActive(true);
                            sUI.carImage.sprite = GetCarSpriteByIndex(carVar);
                            sUI.carImage.preserveAspect = true;
                        }
                        if (sUI.carNameText != null)
                        {
                            sUI.carNameText.gameObject.SetActive(true);
                            sUI.carNameText.text = GetCarDisplayName(carVar).ToUpper();
                        }
                        if (sUI.driverNameText != null)
                        {
                            sUI.driverNameText.gameObject.SetActive(true);
                            sUI.driverNameText.text = $"Tài xế: {GetDriverDisplayName(carVar)}";
                        }

                        if (sUI.titleText != null)
                        {
                            sUI.titleText.text = pData.IsHost
                                ? (isMe ? "[HOST] CHỦ PHÒNG <color=yellow>[BẠN]</color>" : "[HOST] CHỦ PHÒNG")
                                : (isMe ? $"TAY ĐUA #{i + 1} <color=yellow>[BẠN]</color>" : $"TAY ĐUA #{i + 1}");
                        }

                        if (sUI.readyBadgeText != null)
                        {
                            if (pData.IsHost)
                            {
                                sUI.readyBadgeText.text = "[ HOST - SẴN SÀNG ]";
                                sUI.readyBadgeText.color = Color.green;
                            }
                            else if (pData.IsReady)
                            {
                                sUI.readyBadgeText.text = "[ V - ĐÃ SẴN SÀNG ]";
                                sUI.readyBadgeText.color = Color.green;
                            }
                            else
                            {
                                sUI.readyBadgeText.text = "[ ... ĐANG CHỌN XE ]";
                                sUI.readyBadgeText.color = new Color(1f, 0.72f, 0.2f);
                            }
                        }

                        if (sUI.localControlsGroup != null) sUI.localControlsGroup.SetActive(isMe);
                        if (sUI.prevCarButton != null) sUI.prevCarButton.gameObject.SetActive(isMe);
                        if (sUI.nextCarButton != null) sUI.nextCarButton.gameObject.SetActive(isMe);

                        if (sUI.slotBackground != null)
                        {
                            sUI.slotBackground.color = isMe
                                ? new Color(0.1f, 0.22f, 0.38f, 0.98f)
                                : new Color(0.05f, 0.08f, 0.16f, 0.95f);
                        }
                    }
                    else
                    {
                        // Ô còn trống
                        if (sUI.carImage != null) sUI.carImage.gameObject.SetActive(false);
                        if (sUI.carNameText != null) sUI.carNameText.gameObject.SetActive(false);
                        if (sUI.driverNameText != null) sUI.driverNameText.gameObject.SetActive(false);
                        if (sUI.localControlsGroup != null) sUI.localControlsGroup.SetActive(false);
                        if (sUI.prevCarButton != null) sUI.prevCarButton.gameObject.SetActive(false);
                        if (sUI.nextCarButton != null) sUI.nextCarButton.gameObject.SetActive(false);
                        if (sUI.waitingGroup != null) sUI.waitingGroup.SetActive(true);

                        if (sUI.titleText != null) sUI.titleText.text = $"VỊ TRÍ #{i + 1} (TRỐNG)";

                        if (sUI.readyBadgeText != null)
                        {
                            sUI.readyBadgeText.text = bots ? "[ BOT - TỰ ĐỘNG ĐIỀN ]" : "[ - CHỜ NGƯỜI CHƠI - ]";
                            sUI.readyBadgeText.color = bots ? new Color(0.2f, 0.8f, 0.9f) : Color.gray;
                        }

                        if (sUI.slotBackground != null)
                        {
                            sUI.slotBackground.color = new Color(0.04f, 0.06f, 0.12f, 0.85f);
                        }
                    }
                }
            }

            // Cập nhật bộ chọn xe nhanh ở thanh Footer
            if (lobbyMyCarText != null)
            {
                lobbyMyCarText.text = GetCarDisplayName(selectedCarVariant).ToUpper();
            }

            // 2. HOST CARD (Legacy)
            int hostCar = (slots != null && slots.Count > 0) ? slots[0].SelectedCarVariant : selectedCarVariant;
            if (hostCarNameText != null) hostCarNameText.text = GetCarDisplayName(hostCar).ToUpper();
            if (hostDriverNameText != null) hostDriverNameText.text = $"Tài xế: {GetDriverDisplayName(hostCar)}";
            if (hostCarImage != null)
            {
                hostCarImage.sprite = GetCarSpriteByIndex(hostCar);
                hostCarImage.preserveAspect = true;
            }
            if (hostReadyBadgeText != null) hostReadyBadgeText.text = "[ HOST - SẴN SÀNG ]";
            if (hostCardTitleText != null) hostCardTitleText.text = isHost ? "[HOST] CHỦ PHÒNG <color=yellow>[BẠN]</color>" : "[HOST] CHỦ PHÒNG";
            if (hostPrevCarButton != null) hostPrevCarButton.gameObject.SetActive(isHost);
            if (hostNextCarButton != null) hostNextCarButton.gameObject.SetActive(isHost);

            // 3. CLIENT CARD (Legacy)
            bool hasClient = (slots != null && slots.Count > 1);
            if (hasClient)
            {
                var clientSlot = slots[1];
                int clientCar = clientSlot.SelectedCarVariant;

                if (clientCarImage != null)
                {
                    clientCarImage.gameObject.SetActive(true);
                    clientCarImage.sprite = GetCarSpriteByIndex(clientCar);
                    clientCarImage.preserveAspect = true;
                }
                if (clientCarNameText != null)
                {
                    clientCarNameText.gameObject.SetActive(true);
                    clientCarNameText.text = GetCarDisplayName(clientCar).ToUpper();
                }
                if (clientDriverNameText != null)
                {
                    clientDriverNameText.gameObject.SetActive(true);
                    clientDriverNameText.text = $"Tài xế: {GetDriverDisplayName(clientCar)}";
                }
                if (clientWaitingGroup != null) clientWaitingGroup.SetActive(false);

                if (clientReadyBadgeText != null)
                {
                    if (clientSlot.IsReady)
                    {
                        clientReadyBadgeText.text = "[ V - ĐÃ SẴN SÀNG ]";
                        clientReadyBadgeText.color = Color.green;
                    }
                    else
                    {
                        clientReadyBadgeText.text = "[ ... ĐANG CHỌN XE / CHƯA SẴN SÀNG ]";
                        clientReadyBadgeText.color = new Color(1f, 0.65f, 0.2f);
                    }
                }

                if (clientCardTitleText != null) clientCardTitleText.text = isHost ? "TAY ĐUA 2" : "TAY ĐUA 2 <color=yellow>[BẠN]</color>";
                if (clientPrevCarButton != null) clientPrevCarButton.gameObject.SetActive(!isHost);
                if (clientNextCarButton != null) clientNextCarButton.gameObject.SetActive(!isHost);
            }
            else
            {
                if (clientCarImage != null) clientCarImage.gameObject.SetActive(false);
                if (clientCarNameText != null) clientCarNameText.gameObject.SetActive(false);
                if (clientDriverNameText != null) clientDriverNameText.gameObject.SetActive(false);
                if (clientWaitingGroup != null) clientWaitingGroup.SetActive(true);

                if (clientReadyBadgeText != null)
                {
                    clientReadyBadgeText.text = "[ - CHỜ NGƯỜI CHƠI THAM GIA... - ]";
                    clientReadyBadgeText.color = Color.gray;
                }
                if (clientCardTitleText != null) clientCardTitleText.text = "TAY ĐUA 2 (ĐANG TRỐNG)";
                if (clientPrevCarButton != null) clientPrevCarButton.gameObject.SetActive(false);
                if (clientNextCarButton != null) clientNextCarButton.gameObject.SetActive(false);
            }

            // 4. FOOTER ACTIONS
            if (disbandRoomButton != null) disbandRoomButton.gameObject.SetActive(isHost);
            if (leaveRoomButton != null) leaveRoomButton.gameObject.SetActive(!isHost);

            if (startMatchButton != null)
            {
                startMatchButton.gameObject.SetActive(isHost);
                bool allReady = LobbyManager.Instance != null && LobbyManager.Instance.AreAllClientsReady();
                var txt = startMatchButton.GetComponentInChildren<TextMeshProUGUI>();
                var img = startMatchButton.GetComponent<Image>();

                if (pCount > 1)
                {
                    if (allReady)
                    {
                        if (txt != null) txt.text = $"BẮT ĐẦU ĐUA ({pCount}/8 TAY ĐUA ĐÃ SẴN SÀNG)!";
                        if (img != null) img.color = new Color(0.18f, 0.85f, 0.35f);
                    }
                    else
                    {
                        if (txt != null) txt.text = "ĐANG CHỜ CÁC TAY ĐUA SẴN SÀNG... (BẤM ĐỂ ÉP VÀO)";
                        if (img != null) img.color = new Color(1f, 0.75f, 0.2f);
                    }
                }
                else
                {
                    if (txt != null) txt.text = "BẮT ĐẦU VỚI AI BOTS (ĐIỀN ĐỦ 8 XE)";
                    if (img != null) img.color = new Color(0.18f, 0.85f, 0.95f);
                }
            }

            if (clientReadyButton != null)
            {
                clientReadyButton.gameObject.SetActive(!isHost);
                var txt = clientReadyButton.GetComponentInChildren<TextMeshProUGUI>();
                var img = clientReadyButton.GetComponent<Image>();

                if (!isLocalClientReady)
                {
                    if (txt != null) txt.text = "BẤM ĐỂ SẴN SÀNG (READY)";
                    if (img != null) img.color = new Color(0.18f, 0.85f, 0.35f);
                }
                else
                {
                    if (txt != null) txt.text = "HỦY SẴN SÀNG (CHỌN LẠI XE)";
                    if (img != null) img.color = new Color(1f, 0.5f, 0.2f);
                }
            }

            if (clientStatusHintText != null)
            {
                clientStatusHintText.gameObject.SetActive(!isHost);
                clientStatusHintText.text = isLocalClientReady
                    ? "[V] Bạn đã sẵn sàng! Đang đợi Chủ phòng nhấn Bắt đầu trận đấu..."
                    : "[!] Hãy chọn xe ưng ý rồi bấm BẤM ĐỂ SẴN SÀNG.";
            }
        }
        #endregion

        #region Navigation & Screen Views
        public void ShowLobbyView(bool showLobby)
        {
            isInLobby = showLobby;
            if (lobbyPanel == null || mainButtonsPanel == null || showroomCarPanel == null)
            {
                AutoWirePanels();
            }

            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(!showLobby);
            if (showroomCarPanel != null) showroomCarPanel.SetActive(!showLobby);
            if (showroomCarTransform != null) showroomCarTransform.gameObject.SetActive(!showLobby);
            if (trackTitleText != null) trackTitleText.gameObject.SetActive(!showLobby);
            if (trackTitleLegacyText != null) trackTitleLegacyText.gameObject.SetActive(!showLobby);
            if (statusText != null) statusText.gameObject.SetActive(!showLobby);
            if (statusLegacyText != null) statusLegacyText.gameObject.SetActive(!showLobby);
            if (joinRoomPanel != null) joinRoomPanel.SetActive(false);

            if (lobbyPanel != null)
            {
                lobbyPanel.SetActive(showLobby);
                if (showLobby)
                {
                    AutoWirePanels();
                    AutoWireButtons();
                    BindAllButtonListeners();

                    bool isHost = NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsServer;
                    if (isHost)
                    {
                        LobbyManager.Instance?.SetHostCarVariant(selectedCarVariant);
                    }
                    else
                    {
                        isLocalClientReady = false;
                        LobbyManager.Instance?.SendClientUpdate(selectedCarVariant, false, "Bạn");
                    }

                    UpdateAllLobbyUIElements();
                }
            }
        }

        public void ShowJoinRoomView(bool showJoin)
        {
            if (joinRoomPanel == null || mainButtonsPanel == null)
            {
                AutoWirePanels();
            }
            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(!showJoin);
            if (showroomCarPanel != null) showroomCarPanel.SetActive(!showJoin);
            if (showroomCarTransform != null) showroomCarTransform.gameObject.SetActive(!showJoin);
            if (trackTitleText != null) trackTitleText.gameObject.SetActive(!showJoin);
            if (trackTitleLegacyText != null) trackTitleLegacyText.gameObject.SetActive(!showJoin);
            if (statusText != null) statusText.gameObject.SetActive(!showJoin);
            if (statusLegacyText != null) statusLegacyText.gameObject.SetActive(!showJoin);
            if (lobbyPanel != null) lobbyPanel.SetActive(false);

            if (joinRoomPanel != null)
            {
                joinRoomPanel.SetActive(showJoin);
                if (showJoin)
                {
                    if (joinCodeInputField != null) joinCodeInputField.text = string.Empty;
                    if (joinCodeErrorText != null) joinCodeErrorText.text = string.Empty;
                    if (wifiStatusText != null) wifiStatusText.text = "🔍 Đang quét phòng tự động trên Wi-Fi / LAN...";
                    WifiNetworkDiscovery.Instance?.StartListening();
                }
            }
        }
        #endregion

        #region Button Handlers
        private bool TryStartHostSafe(out ushort boundPort)
        {
            boundPort = 7777;
            if (!Application.isPlaying) return false;

            string localIp = WifiNetworkHelper.GetLocalIPAddress();
            LobbyManager.Instance?.EnsureCallbacksRegistered();

            if (GameNetworkManager.Instance != null)
            {
                return GameNetworkManager.Instance.TryStartHostWithFallback(localIp, out boundPort);
            }

            if (NetworkManager.Singleton == null) return false;
            if (NetworkManager.Singleton.IsHost || NetworkManager.Singleton.IsServer) return true;

            if (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsClient || NetworkManager.Singleton.ShutdownInProgress)
            {
                try
                {
                    NetworkManager.Singleton.Shutdown(true);
                    NetworkManager.Singleton.NetworkConfig?.NetworkTransport?.Shutdown();
                }
                catch (System.Exception) { }
            }

            if (NetworkManager.Singleton.NetworkConfig != null && NetworkManager.Singleton.ConnectionApprovalCallback == null)
            {
                NetworkManager.Singleton.NetworkConfig.ConnectionApproval = false;
            }

            if (NetworkManager.Singleton.NetworkConfig?.NetworkTransport is UnityTransport utp)
            {
                ushort[] ports = new ushort[] { 7777, 7778, 7779, 7780, 7781, 0 };
                foreach (ushort candidate in ports)
                {
                    try
                    {
                        utp.Shutdown();
                        utp.SetConnectionData(localIp, candidate, "0.0.0.0");
                        if (NetworkManager.Singleton.StartHost())
                        {
                            boundPort = candidate == 0 ? (ushort)7777 : candidate;
                            return true;
                        }
                    }
                    catch (System.Exception) { }
                }
            }

            return NetworkManager.Singleton.StartHost();
        }

        public void OnQuickRaceClicked()
        {
            SetStatus("Đang khởi tạo trận đấu đơn với AI Bots...");
            Worlzz.GameModes.BattleArenaManager.Instance?.StopArena();
            Worlzz.GameModes.TimeTrialManager.Instance?.EndTimeTrial();
            Worlzz.GameModes.ChampionshipManager.Instance?.AbandonChampionship();
            ApplyTransportSettings();

            isBotsEnabled = true;
            if (LobbyManager.Instance != null) LobbyManager.Instance.fillEmptyWithBots = true;
            if (GameSceneLoader.Instance != null) GameSceneLoader.Instance.FillEmptySlotsWithBots = true;

            TryStartHostSafe(out _);
            StartCoroutine(StartMatchRoutine(true));
        }

        public void OnHostGameClicked()
        {
            RoomCodeManager roomCodeMgr = RoomCodeManager.Instance;
            if (roomCodeMgr == null)
            {
                roomCodeMgr = GetComponent<RoomCodeManager>();
                if (roomCodeMgr == null) roomCodeMgr = gameObject.AddComponent<RoomCodeManager>();
            }

            Worlzz.GameModes.BattleArenaManager.Instance?.StopArena();
            Worlzz.GameModes.TimeTrialManager.Instance?.EndTimeTrial();
            Worlzz.GameModes.ChampionshipManager.Instance?.AbandonChampionship();
            string localIp = WifiNetworkHelper.GetLocalIPAddress();
            SetStatus("Đang khởi tạo phòng đua và tạo Mã phòng Join Code...");

            bool hostStarted = TryStartHostSafe(out ushort activePort);
            var trkMeta = GetTrackMetadataByMenuIndex(selectedTrack);
            string trackName = trkMeta.displayName;

            bool isCoop = LobbyManager.Instance != null ? LobbyManager.Instance.isCoopMode : true;
            if (Application.isPlaying)
            {
                WifiNetworkDiscovery.Instance?.StartBroadcasting($"Phòng Co-op {localIp}", activePort, trackName, isCoop, 1, 8);
                if (roomCodeMgr != null && hostStarted)
                {
                    _ = roomCodeMgr.SetupHostCodesAsync(activePort);
                }
            }
            LobbyManager.Instance?.SetHostCarVariant(selectedCarVariant);

            SetStatus(hostStarted
                ? "<color=green>Đã tạo phòng thành công!</color> Đang lấy mã phòng Internet..."
                : "<color=red>Không thể khởi tạo Host!</color> Vui lòng thử lại hoặc kiểm tra cổng UDP.");
            ShowLobbyView(true);
        }

        public void OnJoinGameClicked()
        {
            ShowJoinRoomView(true);
        }

        public void OnCloseJoinClicked()
        {
            WifiNetworkDiscovery.Instance?.StopListening();
            ShowJoinRoomView(false);
            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(true);
            if (showroomCarPanel != null) showroomCarPanel.SetActive(true);
        }

        public void OnPasteCodeClicked()
        {
            string clip = RoomCodeManager.GetFromClipboard();
            if (!string.IsNullOrEmpty(clip) && joinCodeInputField != null)
            {
                joinCodeInputField.text = clip.ToUpper().Trim();
                if (joinCodeErrorText != null) joinCodeErrorText.text = string.Empty;
            }
        }

        public void OnEnterCodeClicked()
        {
            string code = (joinCodeInputField != null) ? joinCodeInputField.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(code))
            {
                if (joinCodeErrorText != null) joinCodeErrorText.text = "Vui lòng nhập hoặc dán mã phòng!";
                return;
            }

            JoinWithRoomCode(code);
        }

        public void OnRefreshWifiClicked()
        {
            if (wifiStatusText != null) wifiStatusText.text = "🔄 Đang quét lại mạng Wi-Fi...";
            WifiNetworkDiscovery.Instance?.StartListening();
        }

        public void JoinWithRoomCode(string code)
        {
            if (RoomCodeManager.TryDecodeRoomCode(code, out string ip, out ushort port, out string error))
            {
                if (joinCodeErrorText != null) joinCodeErrorText.text = string.Empty;
                SetStatus($"<color=green>Mã phòng hợp lệ!</color> Đang kết nối tới ({ip}:{port})...");
                ConnectToRoom(ip, port);
            }
            else if (!string.IsNullOrEmpty(code) && code.Trim().Length == 6 && Worlzz.Network.Online.OnlineRelayManager.Instance != null)
            {
                if (joinCodeErrorText != null) joinCodeErrorText.text = string.Empty;
                SetStatus("<color=cyan>Mã Unity Relay hợp lệ!</color> Đang kết nối qua Internet Relay...");
                _ = Worlzz.Network.Online.OnlineRelayManager.Instance.JoinOnlineGameAsync(code);
            }
            else
            {
                if (joinCodeErrorText != null) joinCodeErrorText.text = error;
                SetStatus($"<color=red>Lỗi mã phòng:</color> {error}");
            }
        }

        public void ConnectToRoom(string targetIp, ushort targetPort = 7777)
        {
            WifiNetworkDiscovery.Instance?.StopListening();
            SetStatus($"Đang kết nối tới máy chủ {targetIp}:{targetPort}...");

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig.NetworkTransport is UnityTransport utp)
            {
                utp.SetConnectionData(targetIp, targetPort);
            }

            if (NetworkManager.Singleton != null)
            {
                if (NetworkManager.Singleton.StartClient())
                {
                    SetStatus($"Đang vào phòng {targetIp}...");
                    ShowLobbyView(true);
                }
                else
                {
                    SetStatus($"<color=red>Không thể kết nối tới {targetIp}:{targetPort}!</color>");
                }
            }
        }

        public void OnCopyCodeClicked()
        {
            string code = LobbyManager.Instance != null && !string.IsNullOrEmpty(LobbyManager.Instance.currentRoomCode)
                ? LobbyManager.Instance.currentRoomCode
                : (RoomCodeManager.Instance != null && !string.IsNullOrEmpty(RoomCodeManager.Instance.InternetRoomCode)
                    ? RoomCodeManager.Instance.InternetRoomCode
                    : RoomCodeManager.EncodeRoomCode(WifiNetworkHelper.GetLocalIPAddress(), 7777));

            RoomCodeManager.CopyToClipboard(code);
            copiedFeedbackTimer = Time.unscaledTime + 2.5f;
            if (lobbyCopyCodeButton != null)
            {
                UpdateButtonLabel(lobbyCopyCodeButton, "✅ ĐÃ SAO CHÉP!");
            }
        }

        public void ToggleClientReady()
        {
            isLocalClientReady = !isLocalClientReady;
            LobbyManager.Instance?.ToggleReady();
            UpdateAllLobbyUIElements();
        }

        public void OnToggleBotsClicked()
        {
            isBotsEnabled = !isBotsEnabled;

            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.fillEmptyWithBots = isBotsEnabled;
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                {
                    LobbyManager.Instance.ToggleBots();
                }
            }
            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.FillEmptySlotsWithBots = isBotsEnabled;
            }

            UpdateBotsDisplay();
            UpdateAllLobbyUIElements();
        }

        public static Worlzz.GameModes.TrackMetadata GetTrackMetadataByMenuIndex(int menuIndex)
        {
            string id = (Mathf.Abs(menuIndex) % 10) switch
            {
                0 => "track_03_grand_prix",
                1 => "track_02_industrial",
                2 => "track_01_city",
                3 => "track_04_sunset_bay",
                4 => "track_05_neon_express",
                5 => "track_06_desert_canyon",
                6 => "track_07_arctic_glacier",
                7 => "track_08_cyber_highway",
                8 => "track_09_volcano_ring",
                _ => "arena_01_colosseum"
            };
            return Worlzz.GameModes.TrackDatabase.GetTrackById(id);
        }

        public void OnToggleTrackClicked()
        {
            selectedTrack = (selectedTrack + 1) % 10;
            var meta = GetTrackMetadataByMenuIndex(selectedTrack);
            Worlzz.GameModes.TrackDatabase.ActiveTrackId = meta.trackId;
            UpdateTrackDisplay();

            if (LobbyManager.Instance != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                LobbyManager.Instance.SelectTrack(selectedTrack);
            }
            UpdateAllLobbyUIElements();
        }

        public void OnGarageClicked()
        {
            GarageUI garage = GarageUI.Instance != null ? GarageUI.Instance : GetComponent<GarageUI>();
            if (garage == null)
            {
                garage = gameObject.AddComponent<GarageUI>();
            }
            if (garage != null)
            {
                garage.OpenGarage();
                SetStatus("Đã mở Xưởng độ xe & Nâng cấp phụ tùng (Garage).");
            }
        }

        public void OnModeSelectClicked()
        {
            GameModeSelectUI modeUI = GameModeSelectUI.Instance != null ? GameModeSelectUI.Instance : GetComponent<GameModeSelectUI>();
            if (modeUI == null)
            {
                modeUI = gameObject.AddComponent<GameModeSelectUI>();
            }
            if (modeUI != null)
            {
                modeUI.OpenModal();
                SetStatus("Đã mở Bảng chọn Chế độ chơi & Giải Cúp (Modes).");
            }
        }

        public void StartCustomModeMatch(string targetSceneName, bool fillBots)
        {
            SetStatus($"Đang khởi tạo chế độ thi đấu trên đường đua {targetSceneName}...");
            ApplyTransportSettings();

            isBotsEnabled = fillBots;
            if (LobbyManager.Instance != null) LobbyManager.Instance.fillEmptyWithBots = fillBots;
            if (GameSceneLoader.Instance != null) GameSceneLoader.Instance.FillEmptySlotsWithBots = fillBots;

            TryStartHostSafe(out _);

            StartCoroutine(StartCustomSceneRoutine(targetSceneName, fillBots));
        }

        private IEnumerator StartCustomSceneRoutine(string targetSceneName, bool fillBots)
        {
            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.fillEmptyWithBots = fillBots;
            }
            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.FillEmptySlotsWithBots = fillBots;
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                float timeout = 2.0f;
                while (!(NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsHost) && timeout > 0f)
                {
                    yield return new WaitForSeconds(0.1f);
                    timeout -= 0.1f;
                }
            }

            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.LoadRaceTrack(targetSceneName);
            }
            else if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null && NetworkManager.Singleton.IsServer)
            {
                NetworkManager.Singleton.SceneManager.LoadScene(targetSceneName, LoadSceneMode.Single);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(targetSceneName);
            }
        }

        public void OnSettingsClicked()
        {
            if (SettingsMenuUI.Instance != null)
            {
                SettingsMenuUI.Instance.Toggle();
            }
        }

        public void OnQuitClicked()
        {
            Debug.Log("[MainMenuUI] Thoát game.");
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        public void OnDisconnectClicked()
        {
            isInLobby = false;
            WifiNetworkDiscovery.Instance?.StopAllDiscovery();
            LobbyManager.Instance?.UnregisterNetworkMessages();

            if (NetworkManager.Singleton != null)
            {
                try
                {
                    if (NetworkManager.Singleton.IsListening)
                    {
                        NetworkManager.Singleton.Shutdown(true);
                    }
                    NetworkManager.Singleton.NetworkConfig?.NetworkTransport?.Shutdown();
                }
                catch (System.Exception) { }
            }

            ShowLobbyView(false);
            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(true);
            if (showroomCarPanel != null) showroomCarPanel.SetActive(true);
            SetStatus("Đã rời phòng về Menu chính.");
        }

        public void OnStartMatchClicked()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !NetworkManager.Singleton.IsServer)
            {
                Debug.LogWarning("[MainMenuUI] Chỉ Chủ phòng mới được bấm Bắt đầu trận đấu!");
                return;
            }

            SetStatus("Bắt đầu trận đấu! Đang nạp đường đua...");
            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.StartMatch();
            }
            else
            {
                StartCoroutine(StartMatchRoutine(isBotsEnabled));
            }
        }
        #endregion

        #region Netcode Callbacks
        private void HandleNetworkClientConnected(ulong clientId)
        {
            if (NetworkManager.Singleton == null) return;

            if (NetworkManager.Singleton.IsServer)
            {
                SetStatus($"<color=cyan>Tay đua [{clientId}] đã kết nối vào phòng!</color>");
            }
            else
            {
                SetStatus("<color=green>Đã vào phòng chờ thành công!</color>");
                ShowLobbyView(true);
                isLocalClientReady = false;
                LobbyManager.Instance?.SendClientUpdate(selectedCarVariant, false, "Bạn");
            }
            UpdateAllLobbyUIElements();
        }

        private void HandleNetworkClientDisconnected(ulong clientId)
        {
            if (NetworkManager.Singleton == null) return;

            if (NetworkManager.Singleton.IsServer)
            {
                SetStatus("<color=yellow>Một tay đua đã rời khỏi phòng.</color>");
            }
            else
            {
                ShowLobbyView(false);
                if (mainButtonsPanel != null) mainButtonsPanel.SetActive(true);
                if (showroomCarPanel != null) showroomCarPanel.SetActive(true);
                SetStatus("<color=yellow>Đã ngắt kết nối khỏi phòng (Chủ phòng đã đóng phòng).</color>");
            }
            UpdateAllLobbyUIElements();
        }
        #endregion

        #region Display Helpers
        private void UpdateTrackDisplay()
        {
            var meta = GetTrackMetadataByMenuIndex(selectedTrack);
            Worlzz.GameModes.TrackDatabase.ActiveTrackId = meta.trackId;

            string trackName = $"BẢN ĐỒ {selectedTrack + 1}/10: {meta.displayName.ToUpper()} [{meta.themeName.ToUpper()}]";

            if (trackTitleText != null) trackTitleText.text = trackName;
            if (trackTitleLegacyText != null) trackTitleLegacyText.text = trackName;

            string btnLabel = $"6. ĐỔI BẢN ĐỒ ({selectedTrack + 1}/10: {meta.displayName.ToUpper()})";

            UpdateButtonLabel(trackButton, btnLabel);
        }

        private void UpdateBotsDisplay()
        {
            string botText = isBotsEnabled
                ? "7. AI BOTS: BẬT (TỰ ĐIỀN ĐỦ 8 XE)"
                : "7. AI BOTS: TẮT (CHỈ NGƯỜI CHƠI)";

            Color botColor = isBotsEnabled
                ? new Color(0.15f, 0.82f, 0.85f)
                : new Color(0.45f, 0.48f, 0.55f);

            UpdateButtonFull(botToggleButton, botText, botColor);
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
            string ip = "127.0.0.1";
            ushort port = 7777;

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

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                float timeout = 2.0f;
                while (!(NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsHost) && timeout > 0f)
                {
                    yield return new WaitForSeconds(0.1f);
                    timeout -= 0.1f;
                }
            }

            var meta = GetTrackMetadataByMenuIndex(selectedTrack);
            Worlzz.GameModes.TrackDatabase.ActiveTrackId = meta.trackId;
            string trackScene = meta.targetSceneName;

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
