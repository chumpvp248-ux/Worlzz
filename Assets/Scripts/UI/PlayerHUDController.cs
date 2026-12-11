using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.AI;
using Worlzz.Car;
using Worlzz.Combat;
using Worlzz.Gameplay;
using Worlzz.Network;
using Worlzz.Race;
using Worlzz.SceneManagement;

namespace Worlzz.UI
{
    /// <summary>
    /// Điều khiển toàn bộ giao diện In-Game HUD cho người chơi cục bộ:
    /// - Tự động liên kết với xe của người chơi sở hữu (IsOwner == true).
    /// - Thanh máu (HP Bar) mượt mà kèm cảnh báo nhấp nháy đỏ khi nguy cấp (< 25%).
    /// - Đồng hồ tốc độ (Speedometer) tính ra km/h và thanh đo ga.
    /// - Huy hiệu vị trí thứ hạng to (1ST, 2ND... 8TH) & đếm vòng đua (Lap Counter).
    /// - Ô chứa vật phẩm (Item Slot) hiển thị vũ khí đang giữ hoặc làm mờ khi trống.
    /// - Hiệu ứng đếm ngược xuất phát (3 - 2 - 1 - GO!) và hệ thống Kill Feed góc phải.
    /// </summary>
    public class PlayerHUDController : MonoBehaviour
    {
        public static PlayerHUDController Instance { get; private set; }

        [Header("1. Legacy Canvas References (Kept Muted for Scene Compatibility)")]
        [SerializeField] private Slider hpSlider;
        [SerializeField] private Image hpFillImage;
        [SerializeField] private TextMeshProUGUI hpText;
        [SerializeField] private Image hpWarningGlow;

        [Header("2. Speedometer")]
        [SerializeField] private TextMeshProUGUI speedKmhText;
        [SerializeField] private Image speedGaugeFill;

        [Header("3. Position Badge & Lap Counter")]
        [SerializeField] private TextMeshProUGUI rankBadgeText;
        [SerializeField] private Image rankBadgeBackground;
        [SerializeField] private TextMeshProUGUI lapCounterText;

        [Header("4. Item Weapon Slot")]
        [SerializeField] private Image itemIconImage;
        [SerializeField] private CanvasGroup itemSlotCanvasGroup;
        [SerializeField] private TextMeshProUGUI itemInstructionText;
        [SerializeField] private Sprite rocketIcon;
        [SerializeField] private Sprite oilSlickIcon;
        [SerializeField] private Sprite nitroIcon;

        [Header("5. Center Big Announcements")]
        [SerializeField] private GameObject announcementPanel;
        [SerializeField] private TextMeshProUGUI announcementText;

        [Header("6. Kill Feed (Góc trên bên phải)")]
        [SerializeField] private Transform killFeedContainer;
        [SerializeField] private GameObject killFeedItemPrefab;

        // Caching các component của xe cục bộ
        private TopDownCarController localCarController;
        private CarHealthAndCombat localCarHealth;
        private CarWeaponController localCarWeapon;
        private RaceProgressTracker localRaceTracker;
        public RaceProgressTracker LocalRaceTracker => localRaceTracker;

        private int lastReportedCountdown = -1;
        private float nextFindCarTime = 0f;
        private float goBannerTimer = 0f;

        [Header("7. In-Game Pause & Settings Menu")]
        public bool IsPaused { get; private set; } = false;
        private bool showInGameSettings = false;

        // Mario Kart Arcade UI tracking & animations
        private float lastRankChangeTime = -10f;
        private int lastObservedRank = -1;
        private float lastItemChangeTime = -10f;
        private ItemType lastObservedItem = ItemType.None;
        private float finalLapBannerTimer = 0f;
        private bool finalLapBannerShown = false;
        private float lastMissileBeepTime = -10f;
        private float newRecordBannerTimer = 0f;

        // Cache GUIStyle để triệt tiêu rác bộ nhớ (GC Allocation) mỗi frame trong OnGUI
        private readonly Dictionary<int, GUIStyle> cachedLabelStyles = new Dictionary<int, GUIStyle>();

        private GUIStyle GetLabelStyle(int fontSize, TextAnchor alignment = TextAnchor.MiddleCenter, FontStyle fontStyle = FontStyle.Bold, bool wordWrap = false)
        {
            int key = fontSize * 1000 + ((int)alignment * 10) + ((int)fontStyle * 2) + (wordWrap ? 1 : 0);
            if (cachedLabelStyles.TryGetValue(key, out GUIStyle cached))
            {
                return cached;
            }
            GUIStyle style = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = alignment,
                wordWrap = wordWrap
            };
            cachedLabelStyles[key] = style;
            return style;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            // Đảm bảo trạng thái thời gian và Pause luôn chuẩn xác khi vào Scene đua
            IsPaused = false;
            showInGameSettings = false;
            Time.timeScale = 1.0f;
            lastReportedCountdown = -1;
            goBannerTimer = 0f;

            // Quét tìm xe và ẩn khung HUD uGUI cũ ngay từ Awake để tránh lộ viền khung trống
            MuteLegacyCanvasElements();
            FindLocalPlayerCar();
        }

        private void Start()
        {
            // Lắng nghe sự kiện hạ gục để hiển thị Kill Feed
            CarHealthAndCombat.OnPlayerKilledPlayer += HandlePlayerKilled;
            RaceManager.OnFinalLapTriggered += HandleFinalLapAlert;
            RaceProgressTracker.OnNewPersonalBestLap += HandleNewRecordAlert;

            MuteLegacyCanvasElements();
            FindLocalPlayerCar();
        }

        private void HandleFinalLapAlert() => finalLapBannerTimer = Time.unscaledTime + 3.2f;
        private void HandleNewRecordAlert(float newBestTime) => newRecordBannerTimer = Time.unscaledTime + 3.5f;

        private void OnEnable()
        {
            FindLocalPlayerCar();
        }

        /// <summary>
        /// Tự động ẩn toàn bộ các khung panel uGUI cũ (cùng thành phần con) để nhường chỗ cho Arcade HUD sắc nét
        /// </summary>
        private void MuteLegacyCanvasElements()
        {
            HideLegacyContainerFor(hpSlider);
            HideLegacyContainerFor(hpFillImage);
            HideLegacyContainerFor(hpText);
            HideLegacyContainerFor(hpWarningGlow);
            HideLegacyContainerFor(speedKmhText);
            HideLegacyContainerFor(speedGaugeFill);
            HideLegacyContainerFor(rankBadgeText);
            HideLegacyContainerFor(rankBadgeBackground);
            HideLegacyContainerFor(lapCounterText);
            HideLegacyContainerFor(itemIconImage);
            HideLegacyContainerFor(itemInstructionText);

            if (hpSlider != null) hpSlider.gameObject.SetActive(false);
            if (hpFillImage != null) hpFillImage.gameObject.SetActive(false);
            if (hpText != null) hpText.gameObject.SetActive(false);
            if (hpWarningGlow != null) hpWarningGlow.gameObject.SetActive(false);
            if (speedKmhText != null) speedKmhText.gameObject.SetActive(false);
            if (speedGaugeFill != null) speedGaugeFill.gameObject.SetActive(false);
            if (rankBadgeText != null) rankBadgeText.gameObject.SetActive(false);
            if (rankBadgeBackground != null) rankBadgeBackground.gameObject.SetActive(false);
            if (lapCounterText != null) lapCounterText.gameObject.SetActive(false);
            if (itemIconImage != null) itemIconImage.gameObject.SetActive(false);
            if (itemInstructionText != null) itemInstructionText.gameObject.SetActive(false);
            if (itemSlotCanvasGroup != null) itemSlotCanvasGroup.gameObject.SetActive(false);
            if (announcementPanel != null) announcementPanel.SetActive(false);

            Canvas hudCanvas = ResolveLegacyHudCanvas();
            if (hudCanvas != null)
            {
                string[] legacyGroupNames = { "HP_Group", "Speed_Group", "Rank_Group", "ItemSlot_Group", "AnnouncementPanel" };
                for (int i = 0; i < legacyGroupNames.Length; i++)
                {
                    Transform grp = hudCanvas.transform.Find(legacyGroupNames[i]);
                    if (grp != null) grp.gameObject.SetActive(false);
                }
            }
        }

        private static void HideLegacyContainerFor(Component child)
        {
            if (child == null) return;
            Transform t = child.transform;
            while (t.parent != null && t.parent.GetComponent<Canvas>() == null)
            {
                t = t.parent;
            }
            if (t.GetComponent<Canvas>() == null)
            {
                t.gameObject.SetActive(false);
            }
        }

        private Canvas ResolveLegacyHudCanvas()
        {
            Component[] probe = { hpSlider, speedKmhText, rankBadgeBackground, lapCounterText, itemSlotCanvasGroup };
            for (int i = 0; i < probe.Length; i++)
            {
                if (probe[i] != null)
                {
                    Canvas c = probe[i].GetComponentInParent<Canvas>(true);
                    if (c != null) return c;
                }
            }
            GameObject canvasGo = GameObject.Find("InGameHUD_Canvas");
            return canvasGo != null ? canvasGo.GetComponent<Canvas>() : null;
        }

        private void OnDestroy()
        {
            CarHealthAndCombat.OnPlayerKilledPlayer -= HandlePlayerKilled;
            RaceManager.OnFinalLapTriggered -= HandleFinalLapAlert;
            RaceProgressTracker.OnNewPersonalBestLap -= HandleNewRecordAlert;

            if (Instance == this) Instance = null;
            // Đảm bảo Time.timeScale luôn được phục hồi về 1.0f khi chuyển cảnh hoặc hủy HUD
            Time.timeScale = 1.0f;
        }

        private void Update()
        {
            // 0. Bắt phím Escape hoặc P để đóng/mở In-Game Pause Menu
            HandlePauseInput();

            // 1. Quét tìm xe người chơi nếu chưa liên kết (tiết lưu 0.25s tránh quét lặp mỗi frame)
            if (localCarController == null)
            {
                if (Time.unscaledTime >= nextFindCarTime)
                {
                    nextFindCarTime = Time.unscaledTime + 0.25f;
                    FindLocalPlayerCar();
                }
                if (localCarController == null) return;
            }

            // 2. Kiểm tra kích hoạt âm thanh & banner thông báo Final Lap kiểu Mario Kart
            if (localRaceTracker != null && !finalLapBannerShown)
            {
                if (!localRaceTracker.IsFinished && localRaceTracker.CurrentLap >= localRaceTracker.MaxLaps)
                {
                    finalLapBannerShown = true;
                    finalLapBannerTimer = Time.unscaledTime + 3.2f;
                    Worlzz.Audio.AudioManager.Instance?.PlayItemFanfare();
                }
            }
        }

        private void HandlePauseInput()
        {
            bool pauseKeyPressed = false;
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null)
            {
                if (UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame ||
                    UnityEngine.InputSystem.Keyboard.current.pKey.wasPressedThisFrame)
                {
                    pauseKeyPressed = true;
                }
            }
#else
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                pauseKeyPressed = true;
            }
#endif

            if (pauseKeyPressed)
            {
                TogglePause();
            }
        }

        public void TogglePause()
        {
            // Không mở Pause khi kết quả ván đấu đã hiển thị
            if (PostRaceUI.Instance != null && PostRaceUI.Instance.IsResultsShown)
            {
                return;
            }

            IsPaused = !IsPaused;
            showInGameSettings = false;

            // Kiểm tra xem đang chơi đơn hay chơi mạng
            bool isMultiplayer = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && NetworkManager.Singleton.ConnectedClientsIds.Count > 1;

            if (!isMultiplayer)
            {
                Time.timeScale = IsPaused ? 0f : 1f;
            }
            else
            {
                // Khi chơi mạng nhiều người, không dừng Time.timeScale để tránh desync
                Time.timeScale = 1.0f;
            }

            Debug.Log($"[HUD] Trạng thái Pause: {IsPaused} (timeScale = {Time.timeScale})");
        }

        public void ResumeRace()
        {
            IsPaused = false;
            showInGameSettings = false;
            Time.timeScale = 1.0f;
        }

        public void RestartRace()
        {
            IsPaused = false;
            Time.timeScale = 1.0f;

            if (Worlzz.GameModes.BattleArenaManager.Instance != null && Worlzz.GameModes.BattleArenaManager.Instance.IsArenaActive)
            {
                Worlzz.GameModes.BattleArenaManager.Instance.StartArenaMatch();
            }

            string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            Debug.Log($"[HUD] Đua lại chặng [{currentScene}]...");

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                if (NetworkManager.Singleton.IsHost && NetworkManager.Singleton.SceneManager != null)
                {
                    NetworkManager.Singleton.SceneManager.LoadScene(currentScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
                    return;
                }
            }

            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.LoadRaceTrack(currentScene);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(currentScene);
            }
        }

        public void QuitToMainMenu()
        {
            IsPaused = false;
            Time.timeScale = 1.0f;

            Worlzz.GameModes.BattleArenaManager.Instance?.StopArena();
            Worlzz.GameModes.TimeTrialManager.Instance?.EndTimeTrial();
            Worlzz.GameModes.ChampionshipManager.Instance?.AbandonChampionship();
            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.isMatchStarted = false;
            }

            Debug.Log("[HUD] Rời chặng đua và quay về Main Menu...");
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }

            UnityEngine.SceneManagement.SceneManager.LoadScene(GameSceneLoader.SCENE_MAIN_MENU);
        }

        /// <summary>
        /// Liên kết HUD với xe thuộc quyền sở hữu của người chơi cục bộ (dùng chung bộ tìm kiếm tối ưu từ TopDownCarController).
        /// </summary>
        public void FindLocalPlayerCar()
        {
            if (localCarController != null) return;

            TopDownCarController foundCar = TopDownCarController.FindLocalPlayerCar();
            if (foundCar != null)
            {
                BindLocalCar(foundCar.gameObject);
            }
        }

        private void BindLocalCar(GameObject carGo)
        {
            if (carGo == null) return;
            localCarController = carGo.GetComponent<TopDownCarController>();
            localCarHealth = carGo.GetComponent<CarHealthAndCombat>();
            localCarWeapon = carGo.GetComponent<CarWeaponController>();
            localRaceTracker = carGo.GetComponent<RaceProgressTracker>();
        }

        #region 6. Kill Feed Popup
        private void HandlePlayerKilled(ulong victimId, ulong killerId)
        {
            if (killFeedContainer == null) return;

            ulong myId = localRaceTracker != null
                ? localRaceTracker.EffectiveRacerId
                : ((NetworkManager.Singleton != null) ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue);

            string killerName = (killerId == myId) ? "<color=yellow><b>Bạn</b></color>" :
                (killerId >= 100UL ? $"<color=#00D8FF>AI Bot #{killerId - 100UL}</color>" : $"<color=#00D8FF>Player {killerId}</color>");
            string victimName = (victimId == myId) ? "<color=red><b>Bạn</b></color>" :
                (victimId >= 100UL ? $"AI Bot #{victimId - 100UL}" : $"Player {victimId}");

            string killMessage = $"{killerName} đã hạ gục {victimName}";

            // Tạo đối tượng KillFeedItem
            if (killFeedItemPrefab != null)
            {
                GameObject itemObj = Instantiate(killFeedItemPrefab, killFeedContainer);
                KillFeedItem item = itemObj.GetComponent<KillFeedItem>();
                if (item != null)
                {
                    item.SetMessage(killMessage, 3.5f);
                }
            }
            else
            {
                // Fallback tự sinh GameObject nếu chưa tạo Prefab
                CreateFallbackKillFeedItem(killMessage);
            }
        }

        private void CreateFallbackKillFeedItem(string message)
        {
            GameObject go = new GameObject("KillFeed_Item", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(killFeedContainer, false);

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = message;
            tmp.fontSize = 16;
            tmp.alignment = TextAlignmentOptions.Right;

            KillFeedItem item = go.AddComponent<KillFeedItem>();
            item.SetMessage(message, 3.5f);
        }
        #endregion

        #region Mario Kart Arcade HUD Implementation
        private void OnGUI()
        {
            if (localCarController == null && Time.unscaledTime >= nextFindCarTime)
            {
                nextFindCarTime = Time.unscaledTime + 0.25f;
                FindLocalPlayerCar();
            }

            // 1. Ô chứa vật phẩm Mario Kart Roulette rực rỡ ở chính giữa đỉnh màn hình
            DrawMarioKartItemSlotGUI();

            // 2. Mũi tên chỉ hướng uốn lượn / góc cua ngay bên dưới ô vật phẩm
            DrawTurnNavigatorGUI();

            // 3. Chân dung tay đua, Đếm vòng đua (Lap Counter) & Thanh thể lực/máu kiểu Mario Kart ở góc trái trên
            DrawMarioKartLapAndHealthGUI();

            // 4. Huy hiệu thứ hạng khổng lồ (Giant Rank Badge) ở góc trái dưới
            DrawMarioKartRankBadgeGUI();

            // 5. Đồng hồ tốc độ kỹ thuật số & Thanh Turbo LED phân khúc ở góc phải dưới
            DrawMarioKartSpeedometerGUI();

            // 6. Đèn đếm ngược 3 bóng semaphore (3-2-1-GO!) & Cảnh báo Lakitu ngược chiều ở giữa màn hình
            DrawMarioKartCountdownAndAlertsGUI();

            // 7. Kỹ năng chuyên sâu: Drift Mini-Turbo, Núp gió (Drafting) & Cảnh báo Tên lửa bám đuôi (Missile Alert)
            DrawAdvancedDrivingFeedbackGUI();

            // 7b. Điểm Phong Cách, Chuỗi Combo, Số Xu & Khiên Năng Lượng
            DrawStyleComboAndCoinsGUI();

            // 7c. Pop-up kỹ năng & tiền thưởng trực tiếp trên không gian đường đua
            DrawFloatingWorldPopupsGUI();

            // 7d. Phím cảm ứng / điều khiển trên màn hình (Touch Arcade Controls)
            DrawTouchControlsGUI();

            // 8. Menu Tạm Dừng & Hướng dẫn điều khiển (Pause Menu)
            DrawPauseMenuGUI();
        }

        #region 1. Top-Center Item Slot (Ô Chứa Vật Phẩm Mario Kart)
        private void DrawMarioKartItemSlotGUI()
        {
            float slotW = 270f;
            float slotH = 100f;
            float slotX = (Screen.width - slotW) / 2f;
            float slotY = 12f;

            bool isRolling = (localCarWeapon != null) && localCarWeapon.IsRollingRoulette;
            ItemType current = (localCarWeapon != null) ? localCarWeapon.CurrentItem : ItemType.None;

            // Hiệu ứng Pop-in nảy nẩy lò xo khi vừa nhặt được vật phẩm
            if (current != lastObservedItem)
            {
                if (current != ItemType.None)
                {
                    lastItemChangeTime = Time.unscaledTime;
                }
                lastObservedItem = current;
            }

            float itemBounce = (Time.unscaledTime - lastItemChangeTime < 0.35f) ?
                Mathf.Lerp(1.22f, 1.0f, (Time.unscaledTime - lastItemChangeTime) / 0.35f) : 1.0f;

            float drawW = slotW * itemBounce;
            float drawH = slotH * itemBounce;
            float drawX = slotX - (drawW - slotW) * 0.5f;
            float drawY = slotY - (drawH - slotH) * 0.5f;

            // Màu viền phát sáng Mario Kart theo trạng thái
            Color borderColor;
            if (isRolling)
            {
                borderColor = (Mathf.PingPong(Time.time * 16f, 1f) > 0.5f) ? new Color(1f, 0.95f, 0.2f, 1f) : Color.white;
            }
            else if (current != ItemType.None)
            {
                borderColor = current switch
                {
                    ItemType.Rocket => new Color(1f, 0.3f, 0.2f, 1f),
                    ItemType.OilSlick => new Color(1f, 0.85f, 0.1f, 1f),
                    ItemType.Nitro => new Color(0f, 1f, 1f, 1f),
                    ItemType.Star => Color.HSVToRGB(Mathf.PingPong(Time.time * 2f, 1f), 0.9f, 1f),
                    ItemType.Shield => new Color(0.22f, 0.92f, 1f, 1f),
                    ItemType.EmpShockwave => new Color(0.75f, 0.35f, 1f, 1f),
                    _ => new Color(0f, 1f, 0.8f, 1f)
                };
            }
            else
            {
                borderColor = new Color(0.25f, 0.32f, 0.45f, 0.75f);
            }

            // Khung viền mạ vàng / viền neon nổi khối 3D
            DrawBeveledBox(new Rect(drawX, drawY, drawW, drawH), new Color(0.05f, 0.08f, 0.15f, 0.95f), borderColor, 3);

            Rect contentRect = new Rect(drawX + 8f, drawY + 6f, drawW - 16f, drawH - 12f);

            if (isRolling)
            {
                ItemType preview = localCarWeapon.RoulettePreviewItem;
                string previewTitle = preview switch
                {
                    ItemType.Rocket => "🚀 TÊN LỬA TẦM NHIỆT",
                    ItemType.OilSlick => "🛢️ VŨNG DẦU BẪY",
                    ItemType.Nitro => "⚡ NITRO TĂNG TỐC",
                    ItemType.Star => "⭐ NGÔI SAO BẤT TỬ",
                    ItemType.Shield => "KHIÊN NĂNG LƯỢNG",
                    ItemType.EmpShockwave => "SÓNG XUNG KÍCH EMP",
                    _ => "🎁 ĐANG QUAY..."
                };

                GUIStyle rollHeaderStyle = GetLabelStyle(13, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y, contentRect.width, 22f), "🎲 VÒNG QUAY VẬT PHẨM", rollHeaderStyle, Color.yellow, Color.black);

                GUIStyle itemStyle = GetLabelStyle(16, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 26f, contentRect.width, 30f), previewTitle, itemStyle, Color.white, Color.black);

                Color promptCol = (Mathf.PingPong(Time.time * 12f, 1f) > 0.5f) ? Color.yellow : Color.cyan;
                GUIStyle promptStyle = GetLabelStyle(12, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 60f, contentRect.width, 22f), "👉 BẤM [SPACE] DỪNG NGAY! 👈", promptStyle, promptCol, Color.black);
            }
            else if (current != ItemType.None)
            {
                string iconTitle = current switch
                {
                    ItemType.Rocket => "🚀 TÊN LỬA TẦM NHIỆT",
                    ItemType.OilSlick => "🛢️ VŨNG DẦU BẪY TRƠN",
                    ItemType.Nitro => "⚡ NITRO SIÊU TỐC",
                    ItemType.Star => "⭐ NGÔI SAO BẤT TỬ",
                    ItemType.Shield => "KHIÊN NĂNG LƯỢNG",
                    ItemType.EmpShockwave => "SÓNG XUNG KÍCH EMP",
                    _ => current.ToString()
                };

                string desc = current switch
                {
                    ItemType.Rocket => "Tự khóa xe dẫn đầu | Quay xe 360°",
                    ItemType.OilSlick => "Thả sau | [W+Space] ném trước",
                    ItemType.Nitro => "Phóng xé gió bứt tốc 145%",
                    ItemType.Star => "Bất tử 5.5s + Húc văng mọi đối thủ!",
                    ItemType.Shield => "Chặn 100% sát thương & tên lửa trong 8s!",
                    ItemType.EmpShockwave => "Làm chậm đối thủ 15m & phá tên lửa đuổi!",
                    _ => "Sử dụng vật phẩm"
                };

                GUIStyle titleStyle = GetLabelStyle(15, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 2f, contentRect.width, 26f), iconTitle, titleStyle, borderColor, Color.black);

                Color useCol = (Mathf.PingPong(Time.time * 6f, 1f) > 0.5f) ? Color.white : new Color(1f, 0.9f, 0.2f, 1f);
                GUIStyle useStyle = GetLabelStyle(13, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 30f, contentRect.width, 24f), "👉 BẤM [SPACE] SỬ DỤNG 👈", useStyle, useCol, Color.black);

                GUIStyle descStyle = GetLabelStyle(10, TextAnchor.MiddleCenter, FontStyle.Italic);
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 56f, contentRect.width, 22f), desc, descStyle, new Color(0.85f, 0.9f, 0.95f, 0.9f), Color.black);
            }
            else
            {
                GUIStyle emptyHeader = GetLabelStyle(13, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 12f, contentRect.width, 24f), "📦 Ô VẬT PHẨM: TRỐNG", emptyHeader, new Color(0.6f, 0.7f, 0.85f, 0.85f), Color.black);

                GUIStyle emptyDesc = GetLabelStyle(11, TextAnchor.MiddleCenter, FontStyle.Italic, true);
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 40f, contentRect.width, 36f), "Cán qua Hộp Quà [?] trên đường đua\nđể nhận vật phẩm ngẫu nhiên!", emptyDesc, new Color(0.7f, 0.75f, 0.85f, 0.75f), Color.black);
            }
        }
        #endregion

        #region 2. Top-Center-Low Turn Navigator Guidance
        private struct TurnGuidanceInfo
        {
            public string ArrowIcon;
            public string Title;
            public string ActionHint;
            public Color ThemeColor;
        }

        private TurnGuidanceInfo GetCurrentTurnGuidance()
        {
            TurnGuidanceInfo info = new TurnGuidanceInfo
            {
                ArrowIcon = "▲",
                Title = "ĐOẠN THẲNG - TĂNG TỐC",
                ActionHint = "Đạp hết ga duy trì tốc độ tối đa",
                ThemeColor = new Color(0.2f, 0.9f, 0.4f, 1f)
            };

            if (localRaceTracker != null && localRaceTracker.IsFinished)
            {
                info.ArrowIcon = "WIN";
                info.Title = "HOÀN THÀNH CUỘC ĐUA!";
                info.ActionHint = "Chúc mừng bạn đã cán đích thành công!";
                info.ThemeColor = new Color(1f, 0.85f, 0.1f, 1f);
                return info;
            }

            if (localRaceTracker != null && localRaceTracker.IsWrongWay)
            {
                info.ArrowIcon = "!!";
                info.Title = "ĐI NGƯỢC CHIỀU! QUAY ĐẦU!";
                info.ActionHint = "Lập tức quay đầu xe lại 180 độ!";
                info.ThemeColor = new Color(1f, 0.2f, 0.2f, 1f);
                return info;
            }

            if (RaceManager.Instance != null && (RaceManager.Instance.CurrentState == MatchState.Countdown || RaceManager.Instance.CurrentState == MatchState.Waiting))
            {
                info.ArrowIcon = "GO";
                info.Title = "CHUẨN BỊ XUẤT PHÁT!";
                info.ActionHint = "Nhấn giữ ga sẵn sàng bứt tốc!";
                info.ThemeColor = new Color(1f, 0.9f, 0.2f, 1f);
                return info;
            }

            var waypoints = TrackWaypoints.Instance;
            if (waypoints == null) waypoints = FindAnyObjectByType<TrackWaypoints>();

            if (localCarController != null && waypoints != null && waypoints.WaypointCount >= 4)
            {
                int totalWp = waypoints.WaypointCount;
                int curIdx = waypoints.GetClosestWaypointIndex(localCarController.transform.position);

                float accumulatedDist = 0f;
                Vector3 lastPos = localCarController.transform.position;
                Vector2 curTangent = ((Vector2)waypoints.GetWaypointPosition((curIdx + 1) % totalWp) - (Vector2)waypoints.GetWaypointPosition(curIdx)).normalized;

                for (int step = 2; step <= 12; step++)
                {
                    int aheadIdx = (curIdx + step) % totalWp;
                    Vector3 wpPos = waypoints.GetWaypointPosition(aheadIdx);
                    accumulatedDist += Vector2.Distance(lastPos, wpPos);
                    lastPos = wpPos;

                    Vector2 aheadTangent = ((Vector2)waypoints.GetWaypointPosition((aheadIdx + 1) % totalWp) - (Vector2)waypoints.GetWaypointPosition(aheadIdx)).normalized;
                    float signedAngle = Vector2.SignedAngle(curTangent, aheadTangent);

                    if (Mathf.Abs(signedAngle) >= 24f)
                    {
                        int distMeters = Mathf.Max(5, Mathf.RoundToInt(accumulatedDist));

                        if (signedAngle > 70f)
                        {
                            info.ArrowIcon = "◀◀";
                            info.Title = $"CUA GẮT TRÁI (HAIRPIN) - {distMeters}M";
                            info.ActionHint = "Rà phanh gấp & ép sát cua trong!";
                            info.ThemeColor = new Color(1f, 0.35f, 0.15f, 1f);
                        }
                        else if (signedAngle > 24f)
                        {
                            info.ArrowIcon = "◀";
                            info.Title = $"CUA TRÁI - {distMeters}M";
                            info.ActionHint = "Hạ ga và chuẩn bị bẻ lái trái";
                            info.ThemeColor = new Color(1f, 0.85f, 0.2f, 1f);
                        }
                        else if (signedAngle < -70f)
                        {
                            info.ArrowIcon = "▶▶";
                            info.Title = $"CUA GẮT PHẢI (HAIRPIN) - {distMeters}M";
                            info.ActionHint = "Rà phanh gấp & ép sát cua trong!";
                            info.ThemeColor = new Color(1f, 0.35f, 0.15f, 1f);
                        }
                        else if (signedAngle < -24f)
                        {
                            info.ArrowIcon = "▶";
                            info.Title = $"CUA PHẢI - {distMeters}M";
                            info.ActionHint = "Hạ ga và chuẩn bị bẻ lái phải";
                            info.ThemeColor = new Color(1f, 0.85f, 0.2f, 1f);
                        }

                        return info;
                    }
                }

                if (RaceManager.Instance != null && localRaceTracker != null)
                {
                    int totalCp = RaceManager.Instance.TotalCheckpoints;
                    int lastCp = localRaceTracker.LastCheckpointIndex;
                    if (totalCp > 0 && lastCp >= totalCp - 2)
                    {
                        info.ArrowIcon = "▲▲";
                        info.Title = "VẠCH ĐÍCH TRƯỚC MẶT!";
                        info.ActionHint = "Tăng tốc rút đích hoàn thành vòng đua!";
                        info.ThemeColor = new Color(1f, 0.88f, 0.2f, 1f);
                        return info;
                    }
                }
            }

            return info;
        }

        private void DrawTurnNavigatorGUI()
        {
            TurnGuidanceInfo info = GetCurrentTurnGuidance();

            float boxW = 340f;
            float boxH = 46f;
            float boxX = (Screen.width - boxW) / 2f;
            float boxY = 118f;

            DrawBeveledBox(new Rect(boxX, boxY, boxW, boxH), new Color(0.04f, 0.07f, 0.12f, 0.92f), info.ThemeColor, 2);

            GUIStyle arrowStyle = GetLabelStyle(24, TextAnchor.MiddleCenter);
            DrawShadowedLabel(new Rect(boxX + 6f, boxY + 2f, 48f, 42f), info.ArrowIcon, arrowStyle, info.ThemeColor, Color.black);

            GUIStyle navTitleStyle = GetLabelStyle(12, TextAnchor.MiddleLeft);
            DrawShadowedLabel(new Rect(boxX + 58f, boxY + 4f, boxW - 64f, 20f), info.Title, navTitleStyle, Color.white, Color.black);

            GUIStyle hintStyle = GetLabelStyle(10, TextAnchor.MiddleLeft, FontStyle.Italic);
            DrawShadowedLabel(new Rect(boxX + 58f, boxY + 24f, boxW - 64f, 18f), info.ActionHint, hintStyle, new Color(0.85f, 0.9f, 0.95f, 0.9f), Color.black);
        }
        #endregion

        #region 3. Top-Left Driver Avatar, Lap Counter & Health Bar
        private void DrawMarioKartLapAndHealthGUI()
        {
            float panelX = 20f;
            float panelY = 14f;
            float panelW = 320f;
            float panelH = 150f;

            // Khung ngoài mạ kim loại arcade
            DrawBeveledBox(new Rect(panelX, panelY, panelW, panelH), new Color(0.05f, 0.07f, 0.13f, 0.93f), new Color(0.25f, 0.35f, 0.5f, 0.85f), 2);

            // 1. Chân dung tay đua (Avatar Portrait)
            int chosenVariant = PlayerPrefs.GetInt("SelectedCarVariant", 0);
            int maxAvatars = Mathf.Max(1, Worlzz.Sprites.SpriteDatabase.AvatarCount);
            int avatarIdx = Mathf.Abs(chosenVariant) % maxAvatars;
            string avatarName = (Worlzz.Sprites.SpriteDatabase.AvatarNames != null && avatarIdx < Worlzz.Sprites.SpriteDatabase.AvatarNames.Length)
                ? Worlzz.Sprites.SpriteDatabase.AvatarNames[avatarIdx]
                : "RACER";

            Worlzz.Sprites.DriverMood mood = Worlzz.Sprites.DriverMood.Idle;
            if (localRaceTracker != null && localRaceTracker.IsFinished && localRaceTracker.CurrentRank <= 3)
            {
                mood = Worlzz.Sprites.DriverMood.Win;
            }
            else if (localCarHealth != null && localCarHealth.CurrentHealth <= 30)
            {
                mood = Worlzz.Sprites.DriverMood.Hurt;
            }

            float avBoxX = panelX + 8f;
            float avBoxY = panelY + 8f;
            float avBoxW = 86f;
            float avBoxH = panelH - 16f;

            DrawBeveledBox(new Rect(avBoxX, avBoxY, avBoxW, avBoxH), new Color(0.08f, 0.11f, 0.18f, 0.95f), new Color(0.3f, 0.45f, 0.65f, 0.8f), 2);

            Sprite avatarSprite = Worlzz.Sprites.SpriteDatabase.GetAvatarSprite(avatarIdx, mood);
            if (avatarSprite != null && avatarSprite.texture != null)
            {
                Rect tr = avatarSprite.rect;
                Texture2D tex = avatarSprite.texture;
                Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
                GUI.DrawTextureWithTexCoords(new Rect(avBoxX + 11f, avBoxY + 8f, 64f, 64f), tex, uv);
            }

            GUIStyle avNameStyle = GetLabelStyle(11, TextAnchor.MiddleCenter);
            DrawShadowedLabel(new Rect(avBoxX + 2, avBoxY + 76f, avBoxW - 4, 22), avatarName.ToUpper(), avNameStyle, Color.white, Color.black);

            // 2. Bộ đếm vòng đua / Đấu Trường / Time Trial
            float rightX = avBoxX + avBoxW + 8f;
            float rightW = panelW - avBoxW - 24f;

            var arenaMgr = Worlzz.GameModes.BattleArenaManager.Instance;
            var ttMgr = Worlzz.GameModes.TimeTrialManager.Instance;
            bool isArena = arenaMgr != null && arenaMgr.IsArenaActive;
            bool isTimeTrial = ttMgr != null && ttMgr.IsTimeTrialActive;

            int currentLap = localRaceTracker != null ? localRaceTracker.CurrentLap : 1;
            int maxLaps = localRaceTracker != null ? localRaceTracker.MaxLaps : 3;
            bool isFinished = localRaceTracker != null && localRaceTracker.IsFinished;
            bool isFinalLap = !isArena && !isFinished && (currentLap >= maxLaps);

            Rect lapBoxRect = new Rect(rightX, panelY + 10f, rightW, 44f);
            Color lapBorderColor = isArena ? new Color(1f, 0.35f, 0.25f, 1f) :
                (isFinished ? new Color(0f, 1f, 0.4f, 1f) : (isFinalLap ? Color.red : new Color(0.2f, 0.5f, 0.85f, 0.85f)));

            if (isFinalLap && Mathf.PingPong(Time.time * 8f, 1f) > 0.5f)
            {
                lapBorderColor = new Color(1f, 0.9f, 0.1f, 1f);
            }

            DrawBeveledBox(lapBoxRect, new Color(0.07f, 0.09f, 0.16f, 0.95f), lapBorderColor, 2);

            GUIStyle lapStyle = GetLabelStyle(isFinalLap ? 18 : 19, TextAnchor.MiddleCenter);

            if (isArena)
            {
                ulong myRacerId = localRaceTracker != null ? localRaceTracker.EffectiveRacerId : 0UL;
                var meArena = arenaMgr.GetCombatant(myRacerId);
                int lives = meArena != null ? meArena.livesLeft : 3;
                int kills = meArena != null ? meArena.kills : 0;
                int secLeft = Mathf.CeilToInt(arenaMgr.TimeRemaining);
                DrawShadowedLabel(lapBoxRect, $"MẠNG: {lives}/3 | KILLS: {kills} ({secLeft / 60:00}:{secLeft % 60:00})", GetLabelStyle(13, TextAnchor.MiddleCenter), Color.yellow, Color.black);
            }
            else if (isFinished)
            {
                DrawShadowedLabel(lapBoxRect, "VỀ ĐÍCH! (FINISH)", lapStyle, new Color(0.1f, 1f, 0.4f, 1f), Color.black);
            }
            else if (isFinalLap)
            {
                Color flashCol = (Mathf.PingPong(Time.time * 8f, 1f) > 0.5f) ? Color.yellow : new Color(1f, 0.3f, 0.3f, 1f);
                DrawShadowedLabel(lapBoxRect, $"FINAL LAP! ({currentLap}/{maxLaps})", lapStyle, flashCol, Color.black);
            }
            else
            {
                DrawShadowedLabel(lapBoxRect, $"VÒNG {currentLap} / {maxLaps}", lapStyle, new Color(1f, 0.95f, 0.8f, 1f), Color.black);
            }

            // 3. Thanh Thể Lực / Máu Mario Kart (Heart & Stamina Bar)
            int hp = localCarHealth != null ? localCarHealth.CurrentHealth : 100;
            int maxHp = localCarHealth != null ? localCarHealth.MaxHealth : 100;
            float hpRatio = Mathf.Clamp01((float)hp / maxHp);

            Rect hpBoxRect = new Rect(rightX, panelY + 60f, rightW, 48f);
            DrawBeveledBox(hpBoxRect, new Color(0.07f, 0.09f, 0.16f, 0.95f), new Color(0.2f, 0.35f, 0.5f, 0.85f), 1);

            Rect barRect = new Rect(rightX + 6f, panelY + 66f, rightW - 12f, 16f);
            ModernUITheme.DrawRoundedRectGUI(barRect, new Color(0.03f, 0.05f, 0.10f, 0.92f), 8f);

            bool isInvuln = localCarHealth != null && localCarHealth.IsInvulnerable;
            Color barCol;
            if (isInvuln)
            {
                barCol = new Color(0.1f, 0.95f, 1f, 1f);
            }
            else if (hpRatio > 0.5f)
            {
                barCol = Color.Lerp(new Color(1f, 0.85f, 0.1f), new Color(0.15f, 0.95f, 0.3f), (hpRatio - 0.5f) * 2f);
            }
            else
            {
                barCol = Color.Lerp(new Color(1f, 0.2f, 0.2f), new Color(1f, 0.85f, 0.1f), hpRatio * 2f);
            }

            if (hp <= 25 && !isInvuln && Mathf.PingPong(Time.time * 6f, 1f) > 0.5f)
            {
                barCol = Color.white;
            }

            ModernUITheme.DrawRoundedRectGUI(new Rect(barRect.x + 1f, barRect.y + 1f, Mathf.Max(0f, (barRect.width - 2f) * hpRatio), barRect.height - 2f), barCol, 7f);

            GUIStyle hpLabelStyle = GetLabelStyle(11, TextAnchor.MiddleCenter);

            if (isInvuln)
            {
                DrawShadowedLabel(new Rect(rightX, panelY + 85f, rightW, 20f), "[SHIELD] BẤT TỬ", hpLabelStyle, new Color(0.3f, 1f, 1f, 1f), Color.black);
            }
            else if (hp <= 25)
            {
                DrawShadowedLabel(new Rect(rightX, panelY + 85f, rightW, 20f), $"[!] NGUY CẤP: {hp}/{maxHp} HP", hpLabelStyle, Color.red, Color.black);
            }
            else
            {
                DrawShadowedLabel(new Rect(rightX, panelY + 85f, rightW, 20f), $"ĐỘ BỀN: {hp} / {maxHp} HP", hpLabelStyle, new Color(0.9f, 0.9f, 0.95f, 0.9f), Color.black);
            }

            // 4. Kỷ lục thời gian vòng chạy (Best Lap & Current Lap Time)
            float curLapSec = localRaceTracker != null ? localRaceTracker.CurrentLapTime : 0f;
            float bestLapSec = localRaceTracker != null ? localRaceTracker.BestLapTime : float.MaxValue;

            string curLapStr = FormatTimeSpan(curLapSec);
            string bestLapStr = (bestLapSec < 900f) ? FormatTimeSpan(bestLapSec) : "--:--.--";

            Rect lapTimeBoxRect = new Rect(panelX + 6f, panelY + 112f, panelW - 12f, 30f);
            DrawBeveledBox(lapTimeBoxRect, new Color(0.04f, 0.06f, 0.12f, 0.95f), new Color(0.2f, 0.4f, 0.65f, 0.85f), 1);

            GUIStyle timeStyle = GetLabelStyle(11, TextAnchor.MiddleCenter);

            string recordText;
            if (isTimeTrial)
            {
                string ttCur = Worlzz.GameModes.TimeTrialManager.FormatTime(ttMgr.CurrentLapTime);
                string ttBest = Worlzz.GameModes.TimeTrialManager.FormatTime(ttMgr.BestLapTime);
                float delta = ttMgr.LastSplitDelta;
                string splitStr = Mathf.Abs(delta) > 0.001f
                    ? (delta < 0f ? $" <color=#33FF66>({delta:F2}s)</color>" : $" <color=#FF5555>(+{delta:F2}s)</color>")
                    : string.Empty;
                recordText = $"<color=#66DDFF>BEST: {ttBest}</color> | {ttCur}{splitStr}";
            }
            else
            {
                recordText = (localRaceTracker != null && localRaceTracker.HasNewBestLap)
                    ? $"<color=yellow>KỶ LỤC MỚI: {bestLapStr}</color> | VÒNG: {curLapStr}"
                    : $"<color=#66DDFF>BEST: {bestLapStr}</color> | <color=white>LAP: {curLapStr}</color>";
            }

            DrawShadowedLabel(lapTimeBoxRect, recordText, timeStyle, Color.white, Color.black, 1);
        }

        private string FormatTimeSpan(float seconds)
        {
            if (seconds < 0f || seconds >= 3600f) return "--:--.--";
            int min = Mathf.FloorToInt(seconds / 60f);
            float sec = seconds % 60f;
            return $"{min:00}:{sec:00.00}";
        }
        #endregion

        #region 4. Bottom-Left Giant Mario Kart Position / Rank Badge
        private void DrawMarioKartRankBadgeGUI()
        {
            int rank = localRaceTracker != null ? localRaceTracker.CurrentRank : 1;
            int totalRacers = RaceManager.Instance != null ? RaceManager.Instance.ActiveRacerCount : 8;
            if (totalRacers < 1) totalRacers = 8;

            if (rank != lastObservedRank)
            {
                if (lastObservedRank != -1)
                {
                    lastRankChangeTime = Time.unscaledTime;
                }
                lastObservedRank = rank;
            }

            // Hiệu ứng phóng to punch scale khi thay đổi thứ hạng
            float punchTime = Time.unscaledTime - lastRankChangeTime;
            float scale = (punchTime < 0.35f) ? Mathf.Lerp(1.22f, 1.0f, punchTime / 0.35f) : 1.0f;

            float baseW = 195f;
            float baseH = 120f;
            float w = baseW * scale;
            float h = baseH * scale;
            float x = 24f - (w - baseW) * 0.5f;
            float y = Screen.height - 140f - (h - baseH) * 0.5f;

            Color rankColor;
            Color borderColor;
            string crownIcon;
            string suffix = (rank == 1) ? "ST" : (rank == 2) ? "ND" : (rank == 3) ? "RD" : "TH";

            switch (rank)
            {
                case 1:
                    rankColor = new Color(1f, 0.88f, 0.05f, 1f); // Vàng kim vô địch
                    borderColor = new Color(1f, 0.95f, 0.5f, 1f);
                    crownIcon = "👑 ";
                    break;
                case 2:
                    rankColor = new Color(0.88f, 0.92f, 0.98f, 1f); // Bạc sáng
                    borderColor = new Color(0.7f, 0.8f, 0.9f, 1f);
                    crownIcon = "🥈 ";
                    break;
                case 3:
                    rankColor = new Color(1f, 0.65f, 0.25f, 1f); // Đồng ánh kim
                    borderColor = new Color(0.9f, 0.5f, 0.2f, 1f);
                    crownIcon = "🥉 ";
                    break;
                default:
                    rankColor = new Color(0.95f, 0.98f, 1f, 1f); // Trắng Cyan
                    borderColor = new Color(0.2f, 0.6f, 0.9f, 0.8f);
                    crownIcon = string.Empty;
                    break;
            }

            DrawBeveledBox(new Rect(x, y, w, h), new Color(0.05f, 0.07f, 0.12f, 0.92f), borderColor, 3);

            GUIStyle headerStyle = GetLabelStyle(Mathf.RoundToInt(11 * scale), TextAnchor.MiddleCenter);
            DrawShadowedLabel(new Rect(x, y + 6 * scale, w, 18 * scale), "VỊ TRÍ HIỆN TẠI", headerStyle, new Color(0.75f, 0.85f, 0.95f, 0.9f), Color.black);

            GUIStyle rankStyle = GetLabelStyle(Mathf.RoundToInt(48 * scale), TextAnchor.MiddleCenter);
            DrawShadowedLabel(new Rect(x, y + 22 * scale, w, 62 * scale), $"{crownIcon}{rank}{suffix}", rankStyle, rankColor, Color.black, 3);

            GUIStyle footStyle = GetLabelStyle(Mathf.RoundToInt(12 * scale), TextAnchor.MiddleCenter);
            DrawShadowedLabel(new Rect(x, y + 88 * scale, w, 22 * scale), $"TỔNG SỐ {totalRacers} TAY ĐUA", footStyle, borderColor, Color.black);
        }
        #endregion

        #region 5. Bottom-Right Digital Speedometer & LED Turbo Gauge
        private void DrawMarioKartSpeedometerGUI()
        {
            float speedKmh = localCarController != null ? localCarController.CurrentSpeed * 3.6f : 0f;
            float maxSpeedKmh = 140f;
            float speedRatio = Mathf.Clamp01(speedKmh / maxSpeedKmh);

            // Bố trí đồng hồ tốc độ và banner Turbo sang bên trái của Minimap (tránh che khuất bản đồ radar)
            float minimapReservedWidth = 210f; // 190px Minimap + 20px lề phải
            float spacing = 16f;
            float boxW = 195f;
            float boxH = 118f;
            float boxX = Screen.width - minimapReservedWidth - boxW - spacing;
            float boxY = Screen.height - boxH - 20f;

            Color borderColor = new Color(0.2f, 0.4f, 0.65f, 0.85f);
            if (localCarController != null && localCarController.IsNitroActive)
            {
                borderColor = new Color(0f, 1f, 1f, 1f);
            }
            else if (localCarWeapon != null && localCarWeapon.IsStarmanActive)
            {
                borderColor = Color.HSVToRGB(Mathf.PingPong(Time.time * 2f, 1f), 0.9f, 1f);
            }
            else if (speedRatio > 0.8f)
            {
                borderColor = new Color(1f, 0.4f, 0.1f, 1f);
            }

            DrawBeveledBox(new Rect(boxX, boxY, boxW, boxH), new Color(0.05f, 0.07f, 0.13f, 0.93f), borderColor, 2);

            // Chữ số tốc độ cực lớn 42pt
            GUIStyle speedStyle = GetLabelStyle(42, TextAnchor.MiddleCenter);
            DrawShadowedLabel(new Rect(boxX, boxY + 6f, boxW, 52f), $"{Mathf.RoundToInt(speedKmh)}", speedStyle, Color.white, Color.black, 3);

            GUIStyle unitStyle = GetLabelStyle(12, TextAnchor.MiddleCenter);
            DrawShadowedLabel(new Rect(boxX, boxY + 54f, boxW, 18f), "KM / H", unitStyle, new Color(0f, 0.9f, 1f, 1f), Color.black);

            // Thanh Turbo LED 10 phân khúc
            DrawSegmentedBar(new Rect(boxX + 12f, boxY + 76f, boxW - 24f, 14f), speedRatio, 10);

            // Nhãn trạng thái
            string statusText = "CHẠY BÌNH THƯỜNG";
            Color statusCol = new Color(0.6f, 0.7f, 0.85f, 0.8f);

            if (localCarWeapon != null && localCarWeapon.IsStarmanActive)
            {
                statusText = "⭐ SIÊU SAO BẤT TỬ!";
                statusCol = Color.yellow;
            }
            else if (localCarController != null && localCarController.IsNitroActive)
            {
                statusText = "⚡ NITRO TĂNG TỐC!";
                statusCol = Color.cyan;
            }
            else if (localCarController != null && localCarController.IsSkidding)
            {
                statusText = "💨 DRIFTING ÔM CUA!";
                statusCol = new Color(1f, 0.85f, 0.1f, 1f);
            }
            else if (speedKmh > 100f)
            {
                statusText = "🔥 TỐC ĐỘ TỐI ĐA!";
                statusCol = new Color(1f, 0.4f, 0.2f, 1f);
            }

            GUIStyle subStatusStyle = GetLabelStyle(10, TextAnchor.MiddleCenter);
            DrawShadowedLabel(new Rect(boxX, boxY + 94f, boxW, 18f), statusText, subStatusStyle, statusCol, Color.black);

            // Banner trạng thái nổi phía trên đồng hồ nếu đang Nitro / Drift / Bất tử (nằm ngay trên đồng hồ, cách xa minimap)
            if ((localCarWeapon != null && localCarWeapon.IsStarmanActive) ||
                (localCarController != null && (localCarController.IsNitroActive || localCarController.IsSkidding)))
            {
                float pillW = boxW;
                float pillH = 30f;
                float pillX = boxX;
                float pillY = boxY - 36f;

                Color pillBg = (localCarWeapon != null && localCarWeapon.IsStarmanActive) ?
                    Color.HSVToRGB(Mathf.PingPong(Time.time * 2f, 1f), 0.8f, 0.9f) :
                    (localCarController.IsNitroActive ? new Color(0f, 0.7f, 0.9f, 0.95f) : new Color(0.9f, 0.7f, 0f, 0.95f));

                DrawBeveledBox(new Rect(pillX, pillY, pillW, pillH), pillBg, Color.white, 2);

                string pillText = (localCarWeapon != null && localCarWeapon.IsStarmanActive) ? "⭐ BẤT TỬ CÀN QUÉT ⭐" :
                    (localCarController.IsNitroActive ? "⚡ NITRO BOOST 145% ⚡" : "💨 DRIFTING +TURBO 💨");

                GUIStyle pillStyle = GetLabelStyle(12, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(pillX, pillY, pillW, pillH), pillText, pillStyle, Color.black, Color.clear, 0);
            }
        }
        #endregion

        #region 6. Center Mario Kart Countdown & Alerts
        private void DrawMarioKartCountdownAndAlertsGUI()
        {
            // 1. Đèn đếm ngược 3 bóng semaphore Mario Kart
            bool isWaiting = (RaceManager.Instance != null && RaceManager.Instance.CurrentState == MatchState.Waiting);
            bool isCountdown = (RaceManager.Instance != null && RaceManager.Instance.CurrentState == MatchState.Countdown);
            bool isGoBanner = (Time.unscaledTime < goBannerTimer);

            if (isWaiting || isCountdown || isGoBanner)
            {
                float timer = RaceManager.Instance != null ? RaceManager.Instance.CountdownTimer : 3f;
                int count = isGoBanner ? 0 : (isWaiting ? 4 : Mathf.CeilToInt(timer));

                if (count != lastReportedCountdown)
                {
                    lastReportedCountdown = count;
                    if (count > 0 && count <= 3)
                    {
                        Worlzz.Audio.AudioManager.Instance?.PlayCountdownBeep();
                    }
                    else if (count <= 0)
                    {
                        goBannerTimer = Time.unscaledTime + 1.5f;
                        Worlzz.Audio.AudioManager.Instance?.PlayCountdownGo();
                    }
                }

                float semW = 420f;
                float semH = 130f;
                float semX = (Screen.width - semW) / 2f;
                float semY = Screen.height * 0.24f;

                Color borderCol = (count <= 0) ? new Color(0.1f, 1f, 0.4f, 1f) : (count >= 4 ? new Color(0.2f, 0.6f, 1f, 1f) : Color.yellow);
                DrawBeveledBox(new Rect(semX, semY, semW, semH), new Color(0.04f, 0.06f, 0.12f, 0.96f), borderCol, 3);

                string semMain;
                string semSub;
                Color semColor;

                if (count >= 4)
                {
                    semMain = "SẴN SÀNG";
                    semSub = "CHUẨN BỊ VÀO VỊ TRÍ XUẤT PHÁT...";
                    semColor = new Color(0.2f, 0.85f, 1f, 1f);
                }
                else if (count == 3)
                {
                    semMain = "3";
                    semSub = "CHUẨN BỊ VÀO VỊ TRÍ...";
                    semColor = new Color(1f, 0.25f, 0.25f, 1f);
                }
                else if (count == 2)
                {
                    semMain = "2";
                    semSub = "CHUẨN BỊ ĐỂ NHẤN GIỮ GA...";
                    semColor = new Color(1f, 0.85f, 0.15f, 1f);
                }
                else if (count == 1)
                {
                    semMain = "1";
                    semSub = "<color=#00FF88><b>NHẤN GIỮ [W] NGAY ĐỂ BỨT TỐC ROCKET START!</b></color>";
                    semColor = new Color(1f, 0.95f, 0.2f, 1f);
                }
                else
                {
                    semMain = "GO! GO! GO!";
                    semSub = (localCarController != null && localCarController.IsStalled)
                        ? "<color=orange><b>⚠️ XE BỊ NGHẸT GA (CHÁY MÁY DO ĐẠP GA QUÁ SỚM)!</b></color>"
                        : "🏁 XUẤT PHÁT BỨT PHÁ! 🏁";
                    semColor = new Color(0.1f, 1f, 0.4f, 1f);
                }

                Color litRed = new Color(1f, 0.22f, 0.24f, 1f);
                Color litYellow = new Color(1f, 0.86f, 0.15f, 1f);
                Color litGreen = new Color(0.15f, 1f, 0.45f, 1f);
                Color dimBulb = new Color(0.14f, 0.18f, 0.26f, 0.9f);
                Color bulbRim = new Color(0.45f, 0.55f, 0.7f, 0.7f);

                Color c1 = count <= 0 ? litGreen : litRed;
                Color c2 = count <= 0 ? litGreen : (count <= 2 ? litYellow : dimBulb);
                Color c3 = count <= 0 ? litGreen : (count == 1 ? litYellow : dimBulb);

                float bulbY = semY + 22f;
                float cx = semX + semW * 0.5f;
                ModernUITheme.DrawCircleGUI(new Vector2(cx - 42f, bulbY), 22f, c1, bulbRim, 1.5f);
                ModernUITheme.DrawCircleGUI(new Vector2(cx, bulbY), 22f, c2, bulbRim, 1.5f);
                ModernUITheme.DrawCircleGUI(new Vector2(cx + 42f, bulbY), 22f, c3, bulbRim, 1.5f);

                GUIStyle mainStyle = GetLabelStyle(count > 0 && count <= 3 ? 50 : (count >= 4 ? 34 : 44), TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(semX, semY + 38f, semW, 56f), semMain, mainStyle, semColor, Color.black, 3);

                GUIStyle subStyle = GetLabelStyle(13, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(semX, semY + 96f, semW, 24f), semSub, subStyle, Color.white, Color.black);

                return;
            }

            // 2. New Best Lap Record Notification
            if (Time.unscaledTime < newRecordBannerTimer)
            {
                float nrW = 440f;
                float nrH = 68f;
                float nrX = (Screen.width - nrW) / 2f;
                float nrY = Screen.height * 0.17f;

                Color nrBorder = (Mathf.PingPong(Time.time * 8f, 1f) > 0.5f) ? Color.yellow : Color.white;
                DrawBeveledBox(new Rect(nrX, nrY, nrW, nrH), new Color(0.15f, 0.1f, 0.02f, 0.96f), nrBorder, 2);

                GUIStyle nrStyle = GetLabelStyle(20, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(nrX, nrY + 6f, nrW, 30f), "🏆 KỶ LỤC VÒNG ĐUA MỚI! 🏆", nrStyle, Color.yellow, Color.black, 2);

                GUIStyle nrSubStyle = GetLabelStyle(12, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(nrX, nrY + 36f, nrW, 24f), "Thành tích vòng đua xuất sắc nhất của bạn đã được ghi nhận!", nrSubStyle, Color.white, Color.black);
            }

            // 2.0. Banner Nổ Xe & Đang Hồi Sinh Về Đoạn Đường Cũ
            if (localCarHealth != null && localCarHealth.IsDead)
            {
                float deadW = Mathf.Min(650f, Screen.width - 40f);
                float deadH = 88f;
                float deadX = (Screen.width - deadW) / 2f;
                float deadY = Screen.height * 0.25f;

                Color borderFlash = (Mathf.PingPong(Time.time * 12f, 1f) > 0.5f) ? Color.red : Color.yellow;
                DrawBeveledBox(new Rect(deadX, deadY, deadW, deadH), new Color(0.20f, 0.03f, 0.03f, 0.96f), borderFlash, 3);

                var arena = Worlzz.GameModes.BattleArenaManager.Instance;
                bool eliminatedInArena = arena != null && arena.IsArenaActive && arena.IsCombatantEliminated(localCarHealth.EffectiveRacerId);
                GUIStyle deadStyle = GetLabelStyle(18, TextAnchor.MiddleCenter);
                GUIStyle subDeadStyle = GetLabelStyle(12, TextAnchor.MiddleCenter);

                if (eliminatedInArena)
                {
                    DrawShadowedLabel(new Rect(deadX + 12f, deadY + 10f, deadW - 24f, 34f), "[!] BẠN ĐÃ BỊ LOẠI KHỎI ĐẤU TRƯỜNG (0/3 MẠNG) [!]", deadStyle, Color.red, Color.black, 2);
                    DrawShadowedLabel(new Rect(deadX + 12f, deadY + 48f, deadW - 24f, 28f), "HẾT LƯỢT HỒI SINH — ĐANG CHỜ TỔNG KẾT TRẬN ĐẤU!", subDeadStyle, Color.yellow, Color.black);
                }
                else
                {
                    DrawShadowedLabel(new Rect(deadX + 12f, deadY + 10f, deadW - 24f, 34f), $"[!] XE ĐÃ PHÁ HỦY! ĐANG HỒI SINH ({localCarHealth.RespawnTimerRemaining:F1}s) [!]", deadStyle, Color.red, Color.black, 2);
                    DrawShadowedLabel(new Rect(deadX + 12f, deadY + 48f, deadW - 24f, 28f), "TỰ ĐỘNG PHỤC HỒI 100% HP TẠI ĐOẠN ĐƯỜNG HỢP LỆ TRƯỚC ĐÓ!", subDeadStyle, Color.yellow, Color.black);
                }
                return;
            }

            // 2a. Cảnh báo Lệch Khỏi Đường Đua & Đếm Ngược Nổ Xe Hồi Sinh Về Đoạn Cũ (Off-Track Warning)
            if (localRaceTracker != null && localRaceTracker.IsOffTrackWarning && !localRaceTracker.IsFinished)
            {
                float warnW = Mathf.Min(650f, Screen.width - 40f);
                float warnH = 88f;
                float warnX = (Screen.width - warnW) / 2f;
                float warnY = Screen.height * 0.25f;

                Color borderFlash = (Mathf.PingPong(Time.time * 12f, 1f) > 0.5f) ? Color.red : Color.yellow;
                DrawBeveledBox(new Rect(warnX, warnY, warnW, warnH), new Color(0.18f, 0.03f, 0.03f, 0.96f), borderFlash, 3);

                GUIStyle warnStyle = GetLabelStyle(18, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(warnX + 12f, warnY + 10f, warnW - 24f, 34f), $"[!] CẢNH BÁO: RA KHỎI ĐƯỜNG ĐUA! ({localRaceTracker.OffTrackCountdownRemaining:F1}s) [!]", warnStyle, Color.red, Color.black, 2);

                GUIStyle subWarnStyle = GetLabelStyle(12, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(warnX + 12f, warnY + 48f, warnW - 24f, 28f), "QUAY LẠI ĐƯỜNG NGAY TRƯỚC KHI PHÁ XE VỀ ĐOẠN CŨ!", subWarnStyle, Color.yellow, Color.black);
                return;
            }

            // 2b. Lakitu Wrong Way Warning
            if (localRaceTracker != null && localRaceTracker.IsWrongWay && !localRaceTracker.IsFinished)
            {
                float warnW = 460f;
                float warnH = 90f;
                float warnX = (Screen.width - warnW) / 2f;
                float warnY = Screen.height * 0.26f;

                Color borderFlash = (Mathf.PingPong(Time.time * 8f, 1f) > 0.5f) ? Color.yellow : Color.red;
                DrawBeveledBox(new Rect(warnX, warnY, warnW, warnH), new Color(0.12f, 0.02f, 0.02f, 0.95f), borderFlash, 3);

                GUIStyle warnStyle = GetLabelStyle(24, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(warnX, warnY + 12f, warnW, 36f), "[!] ĐI NGƯỢC CHIỀU! [!]", warnStyle, Color.red, Color.black, 2);

                GUIStyle subWarnStyle = GetLabelStyle(16, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(warnX, warnY + 48f, warnW, 30f), "<< LẬP TỨC QUAY ĐẦU XE LẠI! >>", subWarnStyle, Color.yellow, Color.black);
                return;
            }

            // 3. Final Lap Flash Banner
            if (Time.unscaledTime < finalLapBannerTimer)
            {
                float fW = 480f;
                float fH = 80f;
                float fX = (Screen.width - fW) / 2f;
                float fY = Screen.height * 0.22f;

                Color bannerBorder = (Mathf.PingPong(Time.time * 10f, 1f) > 0.5f) ? Color.yellow : Color.red;
                DrawBeveledBox(new Rect(fX, fY, fW, fH), new Color(0.15f, 0.08f, 0.02f, 0.96f), bannerBorder, 3);

                GUIStyle flStyle = GetLabelStyle(26, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(fX, fY + 10f, fW, 36f), "🔥 FINAL LAP! VÒNG CUỐI! 🔥", flStyle, Color.yellow, Color.black, 2);

                GUIStyle flSubStyle = GetLabelStyle(14, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(fX, fY + 46f, fW, 26f), "DỐC TOÀN LỰC ĐỂ RÚT ĐÍCH VỀ NHẤT!", flSubStyle, Color.white, Color.black);
                return;
            }

            // 4. Final Countdown 30 seconds
            if (RaceManager.Instance != null && RaceManager.Instance.CurrentState == MatchState.FinalCountdown)
            {
                float countW = 380f;
                float countH = 68f;
                float countX = (Screen.width - countW) / 2f;
                float countY = Screen.height * 0.24f;

                int sec = Mathf.CeilToInt(RaceManager.Instance.FinalCountdownTimer);
                DrawBeveledBox(new Rect(countX, countY, countW, countH), new Color(0.12f, 0.06f, 0.02f, 0.95f), new Color(1f, 0.45f, 0.15f, 1f), 2);

                GUIStyle fcStyle = GetLabelStyle(22, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(countX, countY + 8f, countW, 32f), $"⏱️ CÒN {sec} GIÂY ĐỂ VỀ ĐÍCH! ⏱️", fcStyle, new Color(1f, 0.5f, 0.2f, 1f), Color.black);

                GUIStyle fcSubStyle = GetLabelStyle(12, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(countX, countY + 40f, countW, 22f), "Xe đầu tiên đã cán đích thành công", fcSubStyle, Color.white, Color.black);
            }
        }
        #endregion

        #region Kỹ năng chuyên sâu: Drift Mini-Turbo, Núp gió (Drafting) & Cảnh báo Tên lửa bám đuôi
        private void DrawAdvancedDrivingFeedbackGUI()
        {
            if (localCarController == null) return;

            // 1. Cảnh báo tên lửa tầm nhiệt bám đuôi (Incoming Missile Warning)
            ulong myId = localRaceTracker != null
                ? localRaceTracker.EffectiveRacerId
                : ((Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
                    ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0UL);
            Transform myTransform = localCarController.transform;

            Worlzz.Combat.HomingRocket threateningRocket = null;
            float closestMissileDist = float.MaxValue;

            var activeRockets = Worlzz.Combat.HomingRocket.ActiveRockets;
            for (int i = 0; i < activeRockets.Count; i++)
            {
                var r = activeRockets[i];
                if (r == null) continue;

                bool targetsMe = (r.TargetOwnerClientId == myId) || (myTransform != null && r.CurrentTarget == myTransform);
                if (targetsMe)
                {
                    float d = myTransform != null ? Vector2.Distance(r.transform.position, myTransform.position) : 99f;
                    if (d < closestMissileDist && d < 36f)
                    {
                        closestMissileDist = d;
                        threateningRocket = r;
                    }
                }
            }

            if (threateningRocket != null && closestMissileDist < 36f)
            {
                float beepInterval = closestMissileDist < 12f ? 0.18f : 0.42f;
                if (Time.unscaledTime - lastMissileBeepTime >= beepInterval)
                {
                    lastMissileBeepTime = Time.unscaledTime;
                    Worlzz.Audio.AudioManager.Instance?.PlayMissileWarning();
                }

                float alertW = 480f;
                float alertH = 52f;
                float alertX = (Screen.width - alertW) / 2f;
                float alertY = Screen.height * 0.73f;

                Color alertBg = (Mathf.PingPong(Time.unscaledTime * 14f, 1f) > 0.5f)
                    ? new Color(0.85f, 0.12f, 0.12f, 0.95f) : new Color(0.25f, 0.04f, 0.04f, 0.92f);
                DrawBeveledBox(new Rect(alertX, alertY, alertW, alertH), alertBg, Color.yellow, 2);

                GUIStyle mStyle = GetLabelStyle(15, TextAnchor.MiddleCenter);
                string mText = $"⚠️ BÁO ĐỘNG TÊN LỬA ĐANG ĐUỔI SAU LƯNG! ({closestMissileDist:F0}M) ⚠️\n<size=11>Thả Bẫy Dầu chặn đạn hoặc dùng Nitro / Sao để né!</size>";
                DrawShadowedLabel(new Rect(alertX, alertY + 2f, alertW, alertH - 4f), mText, mStyle, Color.white, Color.black);
            }

            // 2. Huy hiệu nạp Drift Mini-Turbo (Mario Kart Drift Sparks)
            if (localCarController.CurrentDriftTier > 0)
            {
                int tier = localCarController.CurrentDriftTier;
                float badgeW = 300f;
                float badgeH = 36f;
                float badgeX = Screen.width - badgeW - 24f;
                float badgeY = Screen.height - 235f;

                Color tierBg = tier switch
                {
                    1 => new Color(0.05f, 0.45f, 0.95f, 0.92f), // Cyan Blue
                    2 => new Color(0.95f, 0.5f, 0.05f, 0.95f),  // Orange
                    _ => new Color(0.85f, 0.15f, 0.95f, 0.95f)  // Purple
                };

                string tierName = tier switch
                {
                    1 => "⚡ MINI-TURBO SẴN SÀNG! [NHẢ SHIFT] ⚡",
                    2 => "🔥 SUPER MINI-TURBO! [NHẢ SHIFT] 🔥",
                    _ => "💥 ULTRA MINI-TURBO MAX! [NHẢ SHIFT] 💥"
                };

                DrawBeveledBox(new Rect(badgeX, badgeY, badgeW, badgeH), tierBg, Color.white, 2);

                GUIStyle dStyle = GetLabelStyle(12, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(badgeX, badgeY, badgeW, badgeH), tierName, dStyle, Color.white, Color.black);
            }

            // 3. Thanh tiến độ núp gió (Slipstream / Drafting)
            if (localCarController.IsDrafting)
            {
                float dW = 270f;
                float dH = 32f;
                float dX = Screen.width - dW - 24f;
                float dY = Screen.height - 275f;

                DrawBeveledBox(new Rect(dX, dY, dW, dH), new Color(0.06f, 0.28f, 0.42f, 0.92f), Color.cyan, 2);

                float prog = localCarController.DraftingProgress;
                Rect fillRect = new Rect(dX + 4f, dY + 4f, (dW - 8f) * prog, dH - 8f);
                ModernUITheme.DrawRoundedRectGUI(fillRect, new Color(0f, 0.9f, 1f, 0.45f), 6f);

                GUIStyle dfStyle = GetLabelStyle(11, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(dX, dY, dW, dH), $"💨 NÚP GIÓ (DRAFTING)... {prog * 100f:F0}%", dfStyle, Color.white, Color.black);
            }

            // 4. Bảng Thanh Nạp Khí N2O & Bình Khí N2O Dự Trữ Chuẩn Zing Speed
            DrawZingSpeedN2OPanelGUI();
        }

        private void DrawZingSpeedN2OPanelGUI()
        {
            if (localCarController == null) return;

            float minimapReservedWidth = 210f;
            float spacing = 16f;
            float panelW = 195f;
            float panelH = 66f;
            float panelX = Screen.width - minimapReservedWidth - panelW - spacing;
            float panelY = Screen.height - 118f - 20f - panelH - 8f;

            // Nếu đang có pill trạng thái nổi trên đồng hồ tốc độ thì đẩy bảng N2O lên 36px để không đè nhau
            if ((localCarWeapon != null && localCarWeapon.IsStarmanActive) ||
                localCarController.IsNitroActive || localCarController.IsSkidding)
            {
                panelY -= 38f;
            }

            float n2oPct = Mathf.Clamp(localCarController.N2OGauge, 0f, 100f);
            int tanks = localCarController.StoredN2OTanks;
            int maxTanks = localCarController.MaxN2OTanks;

            Color borderCol = tanks > 0 ? new Color(1f, 0.35f, 0.25f, 0.95f) : new Color(0.15f, 0.65f, 0.95f, 0.85f);
            if (localCarController.IsCWWBoostActive)
            {
                borderCol = Color.HSVToRGB(Mathf.PingPong(Time.unscaledTime * 3f, 1f), 0.9f, 1f);
            }

            DrawBeveledBox(new Rect(panelX, panelY, panelW, panelH), new Color(0.05f, 0.08f, 0.15f, 0.94f), borderCol, 2);

            // Thanh nạp N2O (0% -> 100%)
            Rect barBg = new Rect(panelX + 8f, panelY + 8f, panelW - 16f, 18f);
            ModernUITheme.DrawRoundedRectGUI(barBg, new Color(0.06f, 0.09f, 0.16f, 0.96f), 7f);

            Color fillCol = n2oPct > 80f ? new Color(1f, 0.3f, 0.2f, 0.95f) :
                            (n2oPct > 45f ? new Color(1f, 0.82f, 0.15f, 0.95f) : new Color(0.05f, 0.88f, 1f, 0.95f));
            ModernUITheme.DrawRoundedRectGUI(new Rect(barBg.x + 2f, barBg.y + 2f, Mathf.Max(0f, (barBg.width - 4f) * (n2oPct / 100f)), barBg.height - 4f), fillCol, 5f);

            GUIStyle barLabelStyle = GetLabelStyle(10, TextAnchor.MiddleCenter);
            DrawShadowedLabel(barBg, $"⚡ TÍCH KHÍ N2O: {n2oPct:F0}%", barLabelStyle, Color.white, Color.black, 1);

            // 2 Ô Bình N2O Đỏ Dự Trữ
            float slotW = (panelW - 22f) * 0.5f;
            float slotH = 28f;
            float slotY = panelY + 31f;

            for (int i = 0; i < maxTanks; i++)
            {
                bool hasTank = i < tanks;
                Rect slotRect = new Rect(panelX + 8f + i * (slotW + 6f), slotY, slotW, slotH);
                Color slotBg = hasTank ? new Color(0.78f, 0.12f, 0.18f, 0.95f) : new Color(0.10f, 0.14f, 0.22f, 0.8f);
                Color slotBorder = hasTank ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0.25f, 0.32f, 0.45f, 0.7f);

                DrawBeveledBox(slotRect, slotBg, slotBorder, 1);

                string tankLabel = hasTank ? $"🔥 N2O #{i + 1} [E]" : $"TRỐNG #{i + 1}";
                DrawShadowedLabel(slotRect, tankLabel, barLabelStyle, hasTank ? Color.yellow : new Color(0.6f, 0.7f, 0.8f, 0.7f), Color.black, 1);
            }

            // 5. Cửa sổ Nhắc Nhịp Phun Khí Đôi (Double Jet [W] Timing Prompt) ở chính giữa màn hình dưới
            if (localCarController.IsDoubleJetWindowOpen)
            {
                float jetW = 390f;
                float jetH = 40f;
                float jetX = (Screen.width - jetW) * 0.5f;
                float jetY = Screen.height - 135f;

                int step = localCarController.CurrentJetComboStep;
                Color jetBg = (step == 0) ? new Color(0.95f, 0.45f, 0.05f, 0.95f) : new Color(0.75f, 0.12f, 0.92f, 0.95f);
                string jetMsg = (step == 0)
                    ? "🔥 NHẤP [W] NGAY -> TIỂU PHUN / WCW BOOST! 🔥"
                    : "🌈 NHẤP [W] LẦN 2 -> DOUBLE JET / CWW OVERDRIVE! 🌈";

                DrawBeveledBox(new Rect(jetX, jetY, jetW, jetH), jetBg, Color.yellow, 2);

                GUIStyle jetStyle = GetLabelStyle(13, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(jetX, jetY, jetW, jetH), jetMsg, jetStyle, Color.white, Color.black, 2);
            }

            // 6. Popup Kỹ Thuật Zing Speed (SINGLE JET / DOUBLE JET / WCW / CWW / SNAP DRIFT)
            string techName = localCarController.ActiveZingTechniqueName;
            if (!string.IsNullOrEmpty(techName))
            {
                float popW = 430f;
                float popH = 36f;
                float popX = (Screen.width - popW) * 0.5f;
                float popY = Screen.height - 182f;

                Color popBorder = localCarController.IsCWWBoostActive ? Color.magenta : Color.cyan;
                DrawBeveledBox(new Rect(popX, popY, popW, popH), new Color(0.06f, 0.10f, 0.22f, 0.95f), popBorder, 2);

                GUIStyle popStyle = GetLabelStyle(14, TextAnchor.MiddleCenter);
                DrawShadowedLabel(new Rect(popX, popY, popW, popH), techName, popStyle, Color.yellow, Color.black, 2);
            }

            // 7. Nhãn Tên Bản Đồ & Chế Độ Góc Nhìn Camera (Đặt tách biệt bên dưới khung Lap/HP tại Y=168..227 để không bao giờ đè chữ)
            if (Worlzz.Environment.TrackEnvironmentManager.Instance != null &&
                Worlzz.Environment.TrackEnvironmentManager.Instance.CurrentAppliedTrack != null)
            {
                var trk = Worlzz.Environment.TrackEnvironmentManager.Instance.CurrentAppliedTrack;
                Rect mapBadgeRect = new Rect(20f, 168f, 320f, 32f);
                DrawBeveledBox(mapBadgeRect, new Color(0.05f, 0.08f, 0.14f, 0.92f), trk.themeColor, 1);

                GUIStyle mapStyle = GetLabelStyle(10, TextAnchor.MiddleCenter, FontStyle.Bold, true);
                DrawShadowedLabel(mapBadgeRect, $"BẢN ĐỒ: {trk.displayName.ToUpper()}", mapStyle, Color.white, Color.black, 1);
            }

            if (Worlzz.Camera.SmoothFollowCamera2D.Instance != null)
            {
                var camFollow = Worlzz.Camera.SmoothFollowCamera2D.Instance;
                Rect camBadgeRect = new Rect(20f, 203f, 320f, 24f);
                DrawBeveledBox(camBadgeRect, new Color(0.05f, 0.10f, 0.18f, 0.92f), new Color(0.2f, 0.75f, 1f, 0.85f), 1);

                GUIStyle camStyle = GetLabelStyle(10, TextAnchor.MiddleCenter);
                DrawShadowedLabel(camBadgeRect, $"GÓC NHÌN [PHÍM C]: {camFollow.GetRotationModeDisplayName()}", camStyle, new Color(0.45f, 0.92f, 1f, 1f), Color.black, 1);
            }
        }

        private void DrawStyleComboAndCoinsGUI()
        {
            if (IsPaused) return;

            float panelX = 20f;
            float curY = 232f;
            float panelW = 320f;

            var styleSys = RaceStyleAndComboSystem.Instance;
            if (styleSys != null)
            {
                bool hasCombo = styleSys.ComboCount > 0;
                float cardH = hasCombo ? 58f : 34f;
                int mult = Mathf.Clamp(1 + (styleSys.ComboCount - 1) / 2, 1, 5);
                Color border = hasCombo
                    ? (mult >= 4 ? new Color(1f, 0.45f, 0.95f, 0.95f) : new Color(0.18f, 0.92f, 1f, 0.95f))
                    : new Color(1f, 0.80f, 0.18f, 0.65f);

                Rect cardRect = new Rect(panelX, curY, panelW, cardH);
                DrawBeveledBox(cardRect, new Color(0.05f, 0.08f, 0.15f, 0.92f), border, hasCombo ? 2 : 1);

                GUIStyle leftStyle = GetLabelStyle(11, TextAnchor.MiddleLeft);
                GUIStyle rightStyle = GetLabelStyle(11, TextAnchor.MiddleRight);

                int stacks = styleSys.CoinSpeedStacks;
                DrawShadowedLabel(new Rect(panelX + 10f, curY + 5f, 185f, 22f),
                    $"XU: {stacks}/10 (+{stacks}% TỐC ĐỘ)", leftStyle, ModernUITheme.AccentGold, Color.black, 1);

                DrawShadowedLabel(new Rect(panelX + 170f, curY + 5f, panelW - 180f, 22f),
                    $"STYLE: {styleSys.StyleScore:N0}", rightStyle, ModernUITheme.AccentCyan, Color.black, 1);

                if (hasCombo)
                {
                    Rect barBg = new Rect(panelX + 10f, curY + 30f, panelW - 20f, 20f);
                    ModernUITheme.DrawRoundedRectGUI(barBg, new Color(0.08f, 0.12f, 0.22f, 0.95f), 6f);
                    Color barFill = mult >= 4 ? new Color(1f, 0.35f, 0.9f, 0.95f) : new Color(0.16f, 0.92f, 1f, 0.95f);
                    float fillW = Mathf.Max(0f, (barBg.width - 4f) * styleSys.ComboProgressNormalized);
                    ModernUITheme.DrawRoundedRectGUI(new Rect(barBg.x + 2f, barBg.y + 2f, fillW, barBg.height - 4f), barFill, 4f);

                    GUIStyle comboTxt = GetLabelStyle(11, TextAnchor.MiddleCenter);
                    DrawShadowedLabel(barBg, $"COMBO x{mult}  ({styleSys.ComboCount} CHUỖI KỸ NĂNG)", comboTxt, Color.white, Color.black, 1);
                }

                curY += cardH + 6f;
            }

            if (localCarHealth != null && localCarHealth.IsShieldActive)
            {
                Rect shieldRect = new Rect(panelX, curY, panelW, 28f);
                DrawBeveledBox(shieldRect, new Color(0.05f, 0.18f, 0.26f, 0.94f), new Color(0.25f, 0.95f, 1f, 0.98f), 2);
                GUIStyle shStyle = GetLabelStyle(11, TextAnchor.MiddleCenter);
                DrawShadowedLabel(shieldRect, $"KHIÊN NĂNG LƯỢNG ĐANG BẬT: {localCarHealth.ShieldTimeRemaining:F1}s", shStyle, new Color(0.75f, 0.98f, 1f), Color.black, 1);
                curY += 34f;
            }

            var ttMgr = Worlzz.GameModes.TimeTrialManager.Instance;
            if (ttMgr != null && ttMgr.IsTimeTrialActive && ttMgr.HasGhostRecording)
            {
                Rect ghostRect = new Rect(panelX, curY, panelW, 24f);
                DrawBeveledBox(ghostRect, new Color(0.04f, 0.12f, 0.22f, 0.90f), new Color(0.22f, 0.94f, 1f, 0.78f), 1);
                GUIStyle gStyle = GetLabelStyle(10, TextAnchor.MiddleCenter);
                DrawShadowedLabel(ghostRect, $"XE MA KỶ LỤC: {Worlzz.GameModes.TimeTrialManager.FormatTime(ttMgr.BestLapTime)}", gStyle, new Color(0.45f, 0.95f, 1f), Color.black, 1);
            }
        }

        private void DrawFloatingWorldPopupsGUI()
        {
            if (IsPaused) return;
            var styleSys = RaceStyleAndComboSystem.Instance;
            if (styleSys == null) return;

            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) return;

            var popups = styleSys.Popups;
            for (int i = 0; i < popups.Length; i++)
            {
                var p = popups[i];
                if (!p.active || string.IsNullOrEmpty(p.text)) continue;

                float t = Mathf.Clamp01(p.elapsed / Mathf.Max(0.1f, p.duration));
                Vector3 sp = cam.WorldToScreenPoint(p.worldPos + Vector3.up * (0.45f + t * 1.25f));
                if (sp.z <= 0f) continue;

                float guiY = Screen.height - sp.y;
                float alpha = t < 0.18f ? (t / 0.18f) : Mathf.Clamp01(1f - Mathf.Pow((t - 0.18f) / 0.82f, 1.4f));
                if (alpha <= 0.02f) continue;

                int fontSize = Mathf.Clamp(Mathf.RoundToInt(14f * p.scale), 12, 20);
                GUIStyle popStyle = GetLabelStyle(fontSize, TextAnchor.MiddleCenter);

                Color txtCol = p.color;
                txtCol.a = alpha;
                Color shadowCol = new Color(0f, 0f, 0f, alpha * 0.92f);

                DrawShadowedLabel(new Rect(sp.x - 140f, guiY - 16f, 280f, 32f), p.text, popStyle, txtCol, shadowCol, 2);
            }
        }

        private void DrawTouchControlsGUI()
        {
            var settings = Worlzz.Settings.GameSettingsManager.Instance;
            bool showTouch = settings != null && settings.ShouldShowTouchControls();
            bool raceOver = PostRaceUI.Instance != null && PostRaceUI.Instance.IsResultsShown;

            if (!showTouch || IsPaused || raceOver)
            {
                Worlzz.Car.CarInputHandler.ResetVirtualInputs();
                return;
            }

            float btnW = 78f;
            float btnH = 58f;
            float y = Screen.height - btnH - 22f;
            float steerLeftX = 215f;
            float steerRightX = steerLeftX + btnW + 10f;

            float steer = 0f;
            if (DrawTouchHoldButton(new Rect(steerLeftX, y, btnW, btnH), "< TRÁI", ModernUITheme.AccentCyan)) steer -= 1f;
            if (DrawTouchHoldButton(new Rect(steerRightX, y, btnW, btnH), "PHẢI >", ModernUITheme.AccentCyan)) steer += 1f;
            Worlzz.Car.CarInputHandler.VirtualSteerX = steer;

            float rightAnchor = Screen.width - 435f; // Bên trái vùng Speedometer + Minimap
            float actW = 74f;
            float xWeapon = rightAnchor - actW;
            float xNitro = xWeapon - actW - 8f;
            float xDrift = xNitro - actW - 8f;
            float xGas = xDrift - actW - 8f;
            float xBrake = xGas - actW - 8f;

            float throttle = 0f;
            if (DrawTouchHoldButton(new Rect(xGas, y, actW, btnH), "GA ▲", ModernUITheme.AccentEmerald)) throttle += 1f;
            if (DrawTouchHoldButton(new Rect(xBrake, y, actW, btnH), "LÙI ▼", ModernUITheme.AccentCoral)) throttle -= 1f;
            Worlzz.Car.CarInputHandler.VirtualThrottleY = throttle;
            Worlzz.Car.CarInputHandler.VirtualHandbrake = DrawTouchHoldButton(new Rect(xDrift, y, actW, btnH), "DRIFT", ModernUITheme.AccentGold);

            if (DrawTouchTapButton(new Rect(xNitro, y, actW, btnH), "N2O", ModernUITheme.AccentOrange))
            {
                Worlzz.Car.CarInputHandler.QueueVirtualN2O();
                if (localCarController != null && localCarController.IsDoubleJetWindowOpen)
                {
                    Worlzz.Car.CarInputHandler.QueueVirtualJetTap();
                }
            }
            if (DrawTouchTapButton(new Rect(xWeapon, y, actW, btnH), "VŨ KHÍ", ModernUITheme.AccentPurple))
            {
                Worlzz.Car.CarInputHandler.QueueVirtualWeaponUse();
            }
        }

        private bool DrawTouchHoldButton(Rect rect, string label, Color accent)
        {
            Color fill = new Color(0.05f, 0.09f, 0.16f, 0.78f);
            Color border = new Color(accent.r, accent.g, accent.b, 0.85f);
            DrawBeveledBox(rect, fill, border, 1);
            GUIStyle st = GetLabelStyle(12, TextAnchor.MiddleCenter);
            DrawShadowedLabel(rect, label, st, accent, Color.black, 1);
            if (GUI.RepeatButton(rect, GUIContent.none, GUIStyle.none)) return true;
#if ENABLE_INPUT_SYSTEM
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null)
            {
                var touches = ts.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (!touches[i].press.isPressed) continue;
                    Vector2 p = touches[i].position.ReadValue();
                    Vector2 guiPos = new Vector2(p.x, Screen.height - p.y);
                    if (rect.Contains(guiPos)) return true;
                }
            }
#else
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                Vector2 guiPos = new Vector2(touch.position.x, Screen.height - touch.position.y);
                if (rect.Contains(guiPos)) return true;
            }
#endif
            return false;
        }

        private bool DrawTouchTapButton(Rect rect, string label, Color accent)
        {
            Color fill = new Color(0.08f, 0.12f, 0.22f, 0.84f);
            Color border = new Color(accent.r, accent.g, accent.b, 0.92f);
            DrawBeveledBox(rect, fill, border, 1);
            GUIStyle st = GetLabelStyle(12, TextAnchor.MiddleCenter);
            DrawShadowedLabel(rect, label, st, Color.white, Color.black, 1);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) return true;
#if ENABLE_INPUT_SYSTEM
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null)
            {
                var touches = ts.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (!touches[i].press.wasPressedThisFrame) continue;
                    Vector2 p = touches[i].position.ReadValue();
                    Vector2 guiPos = new Vector2(p.x, Screen.height - p.y);
                    if (rect.Contains(guiPos)) return true;
                }
            }
#else
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began)
                {
                    Vector2 guiPos = new Vector2(touch.position.x, Screen.height - touch.position.y);
                    if (rect.Contains(guiPos)) return true;
                }
            }
#endif
            return false;
        }
        #endregion

        #region 7. In-Game Pause Menu & Settings
        private GUIStyle pauseButtonStyle;
        private GUIStyle pauseHeaderStyle;
        private GUIStyle pauseBodyStyle;

        private void EnsurePauseGuiStyles()
        {
            if (pauseHeaderStyle == null)
            {
                pauseHeaderStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 24,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
            }
            if (pauseBodyStyle == null)
            {
                pauseBodyStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    alignment = TextAnchor.MiddleLeft,
                    richText = true,
                    wordWrap = true
                };
            }
            if (pauseButtonStyle == null)
            {
                pauseButtonStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
                pauseButtonStyle.normal.background = null;
                pauseButtonStyle.hover.background = null;
                pauseButtonStyle.active.background = null;
                pauseButtonStyle.normal.textColor = Color.white;
                pauseButtonStyle.hover.textColor = new Color(1f, 0.92f, 0.4f, 1f);
                pauseButtonStyle.active.textColor = Color.white;
            }
        }

        private bool DrawModernPauseButton(Rect rect, string label, Color accentColor, bool isPrimary = false)
        {
            EnsurePauseGuiStyles();
            bool hover = rect.Contains(Event.current.mousePosition);
            Color bg = isPrimary
                ? new Color(accentColor.r * 0.55f + 0.04f, accentColor.g * 0.55f + 0.06f, accentColor.b * 0.55f + 0.08f, hover ? 0.98f : 0.92f)
                : (hover ? new Color(0.13f, 0.19f, 0.32f, 0.96f) : new Color(0.08f, 0.12f, 0.21f, 0.94f));
            Color border = hover
                ? new Color(Mathf.Clamp01(accentColor.r + 0.2f), Mathf.Clamp01(accentColor.g + 0.2f), Mathf.Clamp01(accentColor.b + 0.2f), 0.98f)
                : new Color(accentColor.r, accentColor.g, accentColor.b, 0.65f);

            ModernUITheme.DrawGlassCardGUI(rect, bg, border, 12f, hover ? 2.2f : 1.6f, null);
            return GUI.Button(rect, label, pauseButtonStyle);
        }

        private void DrawPauseMenuGUI()
        {
            if (!IsPaused) return;
            EnsurePauseGuiStyles();

            // 1. Phủ mờ màn hình bằng lớp overlay đen mờ hiện đại
            GUI.color = ModernUITheme.BackdropScrim;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // 2. Khung hộp thoại trung tâm bo góc kính mờ
            float boxW = 580f;
            float boxH = showInGameSettings ? 520f : 520f;
            float boxX = (Screen.width - boxW) / 2f;
            float boxY = (Screen.height - boxH) / 2f;

            ModernUITheme.DrawGlassCardGUI(
                new Rect(boxX, boxY, boxW, boxH),
                ModernUITheme.GlassPanelBg,
                new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.68f),
                18f, 2.2f, ModernUITheme.AccentCyan);

            DrawShadowedLabel(new Rect(boxX, boxY + 18f, boxW, 38f), "TẠM DỪNG  •  PAUSED", pauseHeaderStyle, ModernUITheme.AccentGold, Color.black, 2);
            ModernUITheme.DrawRoundedRectGUI(new Rect(boxX + 30f, boxY + 62f, boxW - 60f, 2f), ModernUITheme.BorderSubtle, 1f);

            // Card Hướng dẫn điều khiển
            Rect guideRect = new Rect(boxX + 26f, boxY + 76f, boxW - 52f, 152f);
            ModernUITheme.DrawGlassCardGUI(guideRect, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, 12f, 1.4f, null);

            GUI.Label(new Rect(guideRect.x + 16f, guideRect.y + 10f, guideRect.width - 32f, 22f),
                "<color=#1EDBFF><b>ĐIỀU KHIỂN & KỸ NĂNG ĐUA XE</b></color>", pauseBodyStyle);
            GUI.Label(new Rect(guideRect.x + 16f, guideRect.y + 34f, guideRect.width - 32f, 110f),
                "• <color=#FFCE2E><b>WASD / Mũi Tên / Tay cầm</b></color>: Lái xe  •  <color=#FFCE2E><b>Shift</b></color>: Kéo Drift & Tích N2O\n" +
                "• <color=#FFCE2E><b>Nhấp W+W (hoặc F) sau Drift</b></color>: Phun Khí Đôi (Double Jet)\n" +
                "• <color=#FFCE2E><b>E / Ctrl + W-W</b></color>: Bung Bình N2O Đỏ (CWW / WCW Boost)\n" +
                "• <color=#FFCE2E><b>Space / Enter</b></color>: Vũ khí  •  <color=#FFCE2E><b>C / M / Esc</b></color>: Camera / Minimap / Tạm dừng",
                pauseBodyStyle);

            float contentX = boxX + 40f;
            float contentW = boxW - 80f;
            float curY = boxY + 246f;

            if (!showInGameSettings)
            {
                if (DrawModernPauseButton(new Rect(contentX, curY, contentW, 52f), "TIẾP TỤC ĐUA (RESUME)", ModernUITheme.AccentEmerald, true))
                {
                    ResumeRace();
                }
                curY += 64f;

                if (DrawModernPauseButton(new Rect(contentX, curY, contentW, 52f), "ĐUA LẠI CHẶNG NÀY (RESTART)", ModernUITheme.AccentCyan))
                {
                    RestartRace();
                }
                curY += 64f;

                if (DrawModernPauseButton(new Rect(contentX, curY, contentW, 52f), "CÀI ĐẶT ÂM THANH (SETTINGS)", ModernUITheme.AccentGold))
                {
                    showInGameSettings = true;
                }
                curY += 64f;

                if (DrawModernPauseButton(new Rect(contentX, curY, contentW, 52f), "VỀ MENU CHÍNH (QUIT)", ModernUITheme.AccentCoral))
                {
                    QuitToMainMenu();
                }
            }
            else
            {
                GUILayout.BeginArea(new Rect(contentX, curY, contentW, 250f));
                GUILayout.Label("<color=#1EDBFF><b>CÀI ĐẶT ÂM THANH</b></color>", pauseBodyStyle);
                GUILayout.Space(8);

                if (Worlzz.Settings.GameSettingsManager.Instance != null)
                {
                    var settings = Worlzz.Settings.GameSettingsManager.Instance;
                    GUILayout.Label($"Âm lượng Tổng (Master): <b>{Mathf.RoundToInt(settings.MasterVolume * 100)}%</b>", pauseBodyStyle);
                    float newMaster = GUILayout.HorizontalSlider(settings.MasterVolume, 0.0001f, 1f);
                    if (Mathf.Abs(newMaster - settings.MasterVolume) > 0.01f) settings.SetMasterVolume(newMaster);

                    GUILayout.Space(6);
                    GUILayout.Label($"Nhạc nền (Music): <b>{Mathf.RoundToInt(settings.MusicVolume * 100)}%</b>", pauseBodyStyle);
                    float newMusic = GUILayout.HorizontalSlider(settings.MusicVolume, 0.0001f, 1f);
                    if (Mathf.Abs(newMusic - settings.MusicVolume) > 0.01f) settings.SetMusicVolume(newMusic);

                    GUILayout.Space(6);
                    GUILayout.Label($"Hiệu ứng (SFX): <b>{Mathf.RoundToInt(settings.SFXVolume * 100)}%</b>", pauseBodyStyle);
                    float newSfx = GUILayout.HorizontalSlider(settings.SFXVolume, 0.0001f, 1f);
                    if (Mathf.Abs(newSfx - settings.SFXVolume) > 0.01f) settings.SetSFXVolume(newSfx);
                }
                else if (Worlzz.Audio.AudioManager.Instance != null)
                {
                    var audio = Worlzz.Audio.AudioManager.Instance;
                    GUILayout.Label($"Nhạc nền (BGM): <b>{Mathf.RoundToInt(audio.BGMVolume * 100)}%</b>", pauseBodyStyle);
                    audio.BGMVolume = GUILayout.HorizontalSlider(audio.BGMVolume, 0f, 1f);

                    GUILayout.Space(6);
                    GUILayout.Label($"Hiệu ứng (SFX): <b>{Mathf.RoundToInt(audio.SFXMasterVolume * 100)}%</b>", pauseBodyStyle);
                    audio.SFXMasterVolume = GUILayout.HorizontalSlider(audio.SFXMasterVolume, 0f, 1f);
                }
                GUILayout.EndArea();

                if (DrawModernPauseButton(new Rect(contentX, boxY + boxH - 72f, contentW, 48f), "<< QUAY LẠI MENU TẠM DỪNG", ModernUITheme.AccentCyan))
                {
                    showInGameSettings = false;
                }
            }
        }
        #endregion

        #region 8. High-Contrast Text & Box Drawing Helpers
        private static string SanitizeHudText(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            System.Text.StringBuilder sb = new System.Text.StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                // Loại bỏ các ký tự Emoji Surrogate Pair hoặc Dingbats gây lỗi hiển thị ô vuông '□' trong font mặc định
                if (char.IsSurrogate(c)) continue;
                if (c == 0xFE0F || c == 0x200D) continue;
                if (c >= 0x2600 && c <= 0x27BF) continue;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private static string StripRichColorTags(string input)
        {
            if (string.IsNullOrEmpty(input) || !input.Contains("<color")) return input;
            return System.Text.RegularExpressions.Regex.Replace(input, @"</?color[^>]*>", string.Empty);
        }

        private void DrawShadowedLabel(Rect rect, string text, GUIStyle style, Color textColor, Color shadowColor, int offset = 2)
        {
            string cleanText = SanitizeHudText(text);
            Color oldCol = GUI.color;
            if (offset > 0 && shadowColor.a > 0.01f)
            {
                // Bóc bỏ thẻ <color=...> ở lớp bóng đổ để bóng luôn là màu đen thuần, không bị nhân đôi chữ vàng chồng lên nhau
                string shadowText = StripRichColorTags(cleanText);
                GUI.color = shadowColor;
                Rect shadowRect = new Rect(rect.x + offset, rect.y + offset, rect.width, rect.height);
                GUI.Label(shadowRect, shadowText, style);
            }
            GUI.color = textColor;
            GUI.Label(rect, cleanText, style);
            GUI.color = oldCol;
        }

        private void DrawBeveledBox(Rect rect, Color bgColor, Color borderColor, int borderWidth = 2)
        {
            ModernUITheme.DrawGlassCardGUI(rect, bgColor, borderColor, 12f, Mathf.Max(1.4f, borderWidth * 0.9f),
                new Color(borderColor.r, borderColor.g, borderColor.b, 0.38f));
        }

        private void DrawSegmentedBar(Rect rect, float fillRatio, int segmentCount = 10)
        {
            float totalW = rect.width;
            float gap = 3.5f;
            float segW = (totalW - (segmentCount - 1) * gap) / segmentCount;
            float segH = rect.height;

            int activeSegments = Mathf.RoundToInt(fillRatio * segmentCount);

            for (int i = 0; i < segmentCount; i++)
            {
                Rect segRect = new Rect(rect.x + i * (segW + gap), rect.y, segW, segH);
                bool isActive = i < activeSegments;

                Color segCol;
                if (isActive)
                {
                    float t = (float)i / Mathf.Max(1, segmentCount - 1);
                    if (t < 0.35f) segCol = new Color(0.12f, 0.92f, 1f, 1f);
                    else if (t < 0.65f) segCol = new Color(0.18f, 0.94f, 0.48f, 1f);
                    else if (t < 0.85f) segCol = new Color(1f, 0.82f, 0.15f, 1f);
                    else segCol = new Color(1f, 0.28f, 0.24f, 1f);
                }
                else
                {
                    segCol = new Color(0.10f, 0.14f, 0.22f, 0.78f);
                }

                ModernUITheme.DrawRoundedRectGUI(segRect, segCol, 4f);
            }
        }
        #endregion
        #endregion
    }
}
