using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.AI;
using Worlzz.Car;
using Worlzz.Combat;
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

        [Header("1. Health Bar (HP)")]
        [SerializeField] private Slider hpSlider;
        [SerializeField] private Image hpFillImage;
        [SerializeField] private TextMeshProUGUI hpText;
        [SerializeField] private Image hpWarningGlow;
        [SerializeField] private float hpLerpSpeed = 10f;
        [SerializeField] private int criticalHpThreshold = 25;

        [Header("2. Speedometer (Đồng hồ tốc độ)")]
        [SerializeField] private TextMeshProUGUI speedKmhText;
        [SerializeField] private Image speedGaugeFill;
        [SerializeField] private float maxGaugeSpeedKmh = 140f;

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
        private Rigidbody2D localCarRb;

        private float currentDisplayedHp = 100f;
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

            // Quét tìm xe ngay lập tức khi khởi tạo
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
        /// Tự động ẩn các UI Element uGUI cũ (nếu có) để nhường toàn bộ hiển thị cho HUD Mario Kart Arcade sắc nét
        /// </summary>
        private void MuteLegacyCanvasElements()
        {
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

            // 1. Quét tìm xe người chơi nếu chưa liên kết
            if (localCarController == null)
            {
                FindLocalPlayerCar();
                if (localCarController == null) return;
            }

            // 2. Cập nhật các module giao diện
            UpdateHealthBarUI();
            UpdateSpeedometerUI();
            UpdateRaceProgressUI();
            UpdateItemSlotUI();
            UpdateAnnouncementsUI();

            // 3. Kiểm tra kích hoạt âm thanh & banner thông báo Final Lap kiểu Mario Kart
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
#endif
            if (!pauseKeyPressed)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
                {
                    pauseKeyPressed = true;
                }
            }

            if (pauseKeyPressed)
            {
                TogglePause();
            }
        }

        public void TogglePause()
        {
            // Không mở Pause khi kết quả ván đấu đã hiển thị
            if (PostRaceUI.Instance != null && PostRaceUI.Instance.isActiveAndEnabled && PostRaceUI.Instance.GetComponentInChildren<CanvasGroup>() != null)
            {
                // Cho phép xem kết quả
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

            Debug.Log("[HUD] Rời chặng đua và quay về Main Menu...");
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }

            UnityEngine.SceneManagement.SceneManager.LoadScene(GameSceneLoader.SCENE_MAIN_MENU);
        }

        /// <summary>
        /// Tìm kiếm chiếc xe thuộc quyền sở hữu của người chơi cục bộ một cách toàn diện và nhanh chóng nhất.
        /// </summary>
        public void FindLocalPlayerCar()
        {
            if (localCarController != null) return;

            // TH1: Tìm trong mạng Netcode for GameObjects (NGO)
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                ulong localId = NetworkManager.Singleton.LocalClientId;
                NetworkCarController[] allCars = FindObjectsByType<NetworkCarController>(FindObjectsSortMode.None);
                for (int i = 0; i < allCars.Length; i++)
                {
                    NetworkCarController carNet = allCars[i];
                    if (carNet == null) continue;

                    // Chỉ nhận xe thuộc Client cục bộ (IsOwner hoặc OwnerClientId == localId)
                    if (!carNet.IsOwner && carNet.OwnerClientId != localId) continue;

                    // Bỏ qua xe Bot AI
                    if (carNet.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;

                    BindLocalCar(carNet.gameObject);
                    Debug.Log($"[HUD] Đã kết nối HUD thành công với xe Netcode cục bộ [ID: {carNet.OwnerClientId}]!");
                    return;
                }
            }

            // TH2: Tìm trong chế độ chơi đơn Offline / Solo hoặc khi chưa đồng bộ xong NGO
            TopDownCarController[] offlineCars = FindObjectsByType<TopDownCarController>(FindObjectsSortMode.None);
            for (int i = 0; i < offlineCars.Length; i++)
            {
                TopDownCarController offlineCar = offlineCars[i];
                if (offlineCar == null) continue;

                // Bỏ qua xe có AI bot đang bật
                if (offlineCar.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;

                // Nếu trong Netcode, đảm bảo không nhận nhầm xe của client khác
                if (offlineCar.TryGetComponent<Unity.Netcode.NetworkObject>(out var netObj) && netObj.IsSpawned)
                {
                    if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !netObj.IsOwner) continue;
                }

                BindLocalCar(offlineCar.gameObject);
                Debug.Log($"[HUD] Đã kết nối HUD thành công với xe cục bộ: {offlineCar.name}");
                return;
            }
        }

        private void BindLocalCar(GameObject carGo)
        {
            if (carGo == null) return;
            localCarController = carGo.GetComponent<TopDownCarController>();
            localCarHealth = carGo.GetComponent<CarHealthAndCombat>();
            localCarWeapon = carGo.GetComponent<CarWeaponController>();
            localRaceTracker = carGo.GetComponent<RaceProgressTracker>();
            localCarRb = carGo.GetComponent<Rigidbody2D>();

            if (localCarHealth != null)
            {
                currentDisplayedHp = localCarHealth.CurrentHealth;
            }
        }

        #region 1. Health Bar UI
        private void UpdateHealthBarUI()
        {
            if (localCarHealth == null) return;

            int targetHp = localCarHealth.CurrentHealth;
            int maxHp = localCarHealth.MaxHealth;

            // Nội suy số máu mượt mà
            currentDisplayedHp = Mathf.Lerp(currentDisplayedHp, targetHp, Time.deltaTime * hpLerpSpeed);
            float hpRatio = Mathf.Clamp01(currentDisplayedHp / maxHp);

            if (hpSlider != null) hpSlider.value = hpRatio;
            if (hpFillImage != null)
            {
                hpFillImage.fillAmount = hpRatio;
                if (localCarHealth.IsInvulnerable)
                {
                    hpFillImage.color = new Color(0.2f, 0.9f, 1f, 1f); // Neon Cyan Shield
                }
                else
                {
                    // Chuyển màu máu: Xanh lá (> 50%) -> Vàng (25 - 50%) -> Đỏ (< 25%)
                    hpFillImage.color = (hpRatio > 0.5f) ? Color.Lerp(Color.yellow, Color.green, (hpRatio - 0.5f) * 2f)
                                                         : Color.Lerp(Color.red, Color.yellow, hpRatio * 2f);
                }
            }

            if (hpText != null)
            {
                if (localCarHealth.IsInvulnerable)
                {
                    hpText.text = $"🛡️ BẤT TỬ | {Mathf.CeilToInt(currentDisplayedHp)} / {maxHp} HP";
                }
                else
                {
                    hpText.text = $"{Mathf.CeilToInt(currentDisplayedHp)} / {maxHp} HP";
                }
            }

            // Hiệu ứng nhấp nháy đỏ cảnh báo nguy cấp khi máu < 25%
            if (hpWarningGlow != null)
            {
                if (targetHp <= criticalHpThreshold && targetHp > 0)
                {
                    hpWarningGlow.gameObject.SetActive(true);
                    float pulse = Mathf.PingPong(Time.time * 5f, 1f);
                    hpWarningGlow.color = new Color(1f, 0f, 0f, pulse * 0.7f);
                }
                else
                {
                    hpWarningGlow.gameObject.SetActive(false);
                }
            }
        }
        #endregion

        #region 2. Speedometer UI
        private void UpdateSpeedometerUI()
        {
            if (localCarController == null) return;

            // Vận tốc vật lý quy đổi sang km/h (1 unit/s = 3.6 km/h)
            float speedKmh = localCarController.CurrentSpeed * 3.6f;

            if (speedKmhText != null)
            {
                speedKmhText.text = $"{Mathf.RoundToInt(speedKmh)}";
            }

            if (speedGaugeFill != null)
            {
                speedGaugeFill.fillAmount = Mathf.Clamp01(speedKmh / maxGaugeSpeedKmh);
            }
        }
        #endregion

        #region 3. Position Badge & Lap UI
        private void UpdateRaceProgressUI()
        {
            if (localRaceTracker == null) return;

            // Cập nhật huy hiệu vị trí thứ hạng
            int rank = localRaceTracker.CurrentRank;
            string suffix = (rank == 1) ? "ST" : (rank == 2) ? "ND" : (rank == 3) ? "RD" : "TH";

            if (rankBadgeText != null)
            {
                rankBadgeText.text = $"{rank}{suffix}";
            }

            if (rankBadgeBackground != null)
            {
                // Màu huy hiệu: Hạng 1 (Vàng kim), Hạng 2 (Bạc), Hạng 3 (Đồng), Hạng khác (Xanh đậm)
                rankBadgeBackground.color = rank switch
                {
                    1 => new Color(1f, 0.84f, 0.0f),
                    2 => new Color(0.85f, 0.85f, 0.9f),
                    3 => new Color(0.8f, 0.5f, 0.2f),
                    _ => new Color(0.15f, 0.45f, 0.75f, 0.8f)
                };
            }

            // Cập nhật số vòng đua
            if (lapCounterText != null)
            {
                if (localRaceTracker.IsFinished)
                {
                    lapCounterText.text = "<color=#00FF66>FINISH!</color>";
                }
                else
                {
                    lapCounterText.text = $"LAP {localRaceTracker.CurrentLap}/{localRaceTracker.MaxLaps}";
                }
            }
        }
        #endregion

        #region 4. Item Slot UI
        private void UpdateItemSlotUI()
        {
            if (localCarWeapon == null) return;

            ItemType item = localCarWeapon.CurrentItem;
            bool isRolling = localCarWeapon.IsRollingRoulette;

            if (isRolling)
            {
                if (itemSlotCanvasGroup != null) itemSlotCanvasGroup.alpha = 1.0f;
                if (itemInstructionText != null) itemInstructionText.text = "🎲 [SPACE] DỪNG";
            }
            else if (item == ItemType.None)
            {
                if (itemSlotCanvasGroup != null) itemSlotCanvasGroup.alpha = 0.35f;
                if (itemIconImage != null) itemIconImage.enabled = false;
                if (itemInstructionText != null) itemInstructionText.text = "TRỐNG";
            }
            else
            {
                if (itemSlotCanvasGroup != null) itemSlotCanvasGroup.alpha = 1.0f;
                if (itemIconImage != null)
                {
                    itemIconImage.enabled = true;
                    itemIconImage.sprite = item switch
                    {
                        ItemType.Rocket => rocketIcon,
                        ItemType.OilSlick => oilSlickIcon,
                        ItemType.Nitro => nitroIcon,
                        ItemType.Star => nitroIcon, // fallback to nitroIcon if starIcon not yet linked in inspector
                        _ => null
                    };
                }

                if (itemInstructionText != null)
                {
                    itemInstructionText.text = "BẤM [SPACE]";
                }
            }
        }
        #endregion

        #region 5. Announcements (Countdown & Warnings)
        private void UpdateAnnouncementsUI()
        {
            if (announcementPanel == null || announcementText == null) return;

            // TH1: Đang trong giai đoạn đếm ngược xuất phát (3 - 2 - 1 - GO!)
            if (RaceManager.Instance != null && RaceManager.Instance.CurrentState == MatchState.Countdown)
            {
                announcementPanel.SetActive(true);
                int count = Mathf.CeilToInt(RaceManager.Instance.CountdownTimer);

                if (count != lastReportedCountdown)
                {
                    lastReportedCountdown = count;
                    StartCoroutine(PunchScaleAnnouncement());

                    if (count > 0)
                    {
                        Worlzz.Audio.AudioManager.Instance?.PlayCountdownBeep();
                    }
                    else
                    {
                        Worlzz.Audio.AudioManager.Instance?.PlayCountdownGo();
                    }
                }

                if (count > 0)
                {
                    announcementText.color = Color.yellow;
                    announcementText.text = count.ToString();
                }
                else
                {
                    announcementText.color = Color.green;
                    announcementText.text = "GO!";
                }
                return;
            }

            // TH2: Cảnh báo xe đi ngược chiều
            if (localRaceTracker != null && localRaceTracker.IsWrongWay && !localRaceTracker.IsFinished)
            {
                announcementPanel.SetActive(true);
                announcementText.color = Color.red;
                announcementText.text = "NGƯỢC CHIỀU!";
                return;
            }

            // TH3: Đếm ngược 30 giây khi có người đầu tiên về đích
            if (RaceManager.Instance != null && RaceManager.Instance.CurrentState == MatchState.FinalCountdown)
            {
                announcementPanel.SetActive(true);
                int sec = Mathf.CeilToInt(RaceManager.Instance.FinalCountdownTimer);
                announcementText.color = new Color(1f, 0.4f, 0.2f);
                announcementText.text = $"CÒN {sec}s!";
                return;
            }

            // Mặc định ẩn bảng thông báo lớn
            announcementPanel.SetActive(false);
        }

        private IEnumerator PunchScaleAnnouncement()
        {
            if (announcementText == null) yield break;

            Transform t = announcementText.transform;
            t.localScale = Vector3.one * 1.5f;

            float elapsed = 0f;
            while (elapsed < 0.25f)
            {
                elapsed += Time.deltaTime;
                t.localScale = Vector3.Lerp(Vector3.one * 1.5f, Vector3.one, elapsed / 0.25f);
                yield return null;
            }
            t.localScale = Vector3.one;
        }
        #endregion

        #region 6. Kill Feed Popup
        private void HandlePlayerKilled(ulong victimId, ulong killerId)
        {
            if (killFeedContainer == null) return;

            ulong myId = (NetworkManager.Singleton != null) ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;

            string killerName = (killerId == myId) ? "<color=yellow><b>Bạn</b></color>" : $"<color=#00D8FF>Player {killerId}</color>";
            string victimName = (victimId == myId) ? "<color=red><b>Bạn</b></color>" : $"Player {victimId}";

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
            if (localCarController == null)
            {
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
                    _ => "🎁 ĐANG QUAY..."
                };

                GUIStyle rollHeaderStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y, contentRect.width, 22f), "🎲 VÒNG QUAY VẬT PHẨM", rollHeaderStyle, Color.yellow, Color.black);

                GUIStyle itemStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 26f, contentRect.width, 30f), previewTitle, itemStyle, Color.white, Color.black);

                Color promptCol = (Mathf.PingPong(Time.time * 12f, 1f) > 0.5f) ? Color.yellow : Color.cyan;
                GUIStyle promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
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
                    _ => current.ToString()
                };

                string desc = current switch
                {
                    ItemType.Rocket => "Tự khóa xe dẫn đầu | Quay xe 360°",
                    ItemType.OilSlick => "Thả sau | [W+Space] ném trước",
                    ItemType.Nitro => "Phóng xé gió bứt tốc 145%",
                    ItemType.Star => "Bất tử 5.5s + Húc văng mọi đối thủ!",
                    _ => "Sử dụng vật phẩm"
                };

                GUIStyle titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 2f, contentRect.width, 26f), iconTitle, titleStyle, borderColor, Color.black);

                Color useCol = (Mathf.PingPong(Time.time * 6f, 1f) > 0.5f) ? Color.white : new Color(1f, 0.9f, 0.2f, 1f);
                GUIStyle useStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 30f, contentRect.width, 24f), "👉 BẤM [SPACE] SỬ DỤNG 👈", useStyle, useCol, Color.black);

                GUIStyle descStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 56f, contentRect.width, 22f), desc, descStyle, new Color(0.85f, 0.9f, 0.95f, 0.9f), Color.black);
            }
            else
            {
                GUIStyle emptyHeader = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 12f, contentRect.width, 24f), "📦 Ô VẬT PHẨM: TRỐNG", emptyHeader, new Color(0.6f, 0.7f, 0.85f, 0.85f), Color.black);

                GUIStyle emptyDesc = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                DrawShadowedLabel(new Rect(contentRect.x, contentRect.y + 40f, contentRect.width, 36f), "Cán qua Hộp Quà [?] trên đường đua\nđể nhận vật phẩm Mario Kart!", emptyDesc, new Color(0.7f, 0.75f, 0.85f, 0.75f), Color.black);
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

            GUIStyle arrowStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            DrawShadowedLabel(new Rect(boxX + 6f, boxY + 2f, 48f, 42f), info.ArrowIcon, arrowStyle, info.ThemeColor, Color.black);

            GUIStyle navTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            DrawShadowedLabel(new Rect(boxX + 58f, boxY + 4f, boxW - 64f, 20f), info.Title, navTitleStyle, Color.white, Color.black);

            GUIStyle hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleLeft };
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

            GUIStyle avNameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            DrawShadowedLabel(new Rect(avBoxX + 2, avBoxY + 76f, avBoxW - 4, 22), avatarName.ToUpper(), avNameStyle, Color.white, Color.black);

            // 2. Bộ đếm vòng đua Mario Kart (Lap Counter)
            float rightX = avBoxX + avBoxW + 8f;
            float rightW = panelW - avBoxW - 24f;

            int currentLap = localRaceTracker != null ? localRaceTracker.CurrentLap : 1;
            int maxLaps = localRaceTracker != null ? localRaceTracker.MaxLaps : 3;
            bool isFinished = localRaceTracker != null && localRaceTracker.IsFinished;
            bool isFinalLap = !isFinished && (currentLap >= maxLaps);

            Rect lapBoxRect = new Rect(rightX, panelY + 10f, rightW, 44f);
            Color lapBorderColor = isFinished ? new Color(0f, 1f, 0.4f, 1f) : (isFinalLap ? Color.red : new Color(0.2f, 0.5f, 0.85f, 0.85f));

            if (isFinalLap && Mathf.PingPong(Time.time * 8f, 1f) > 0.5f)
            {
                lapBorderColor = new Color(1f, 0.9f, 0.1f, 1f);
            }

            DrawBeveledBox(lapBoxRect, new Color(0.07f, 0.09f, 0.16f, 0.95f), lapBorderColor, 2);

            GUIStyle lapStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = isFinalLap ? 18 : 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            if (isFinished)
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
            GUI.color = new Color(0.02f, 0.04f, 0.08f, 0.8f);
            GUI.DrawTexture(barRect, Texture2D.whiteTexture);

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

            GUI.color = barCol;
            GUI.DrawTexture(new Rect(barRect.x, barRect.y, barRect.width * hpRatio, barRect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUIStyle hpLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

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

            GUIStyle timeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            string recordText = (localRaceTracker != null && localRaceTracker.HasNewBestLap)
                ? $"<color=yellow>KỶ LỤC MỚI: {bestLapStr}</color> | VÒNG: {curLapStr}"
                : $"<color=#66DDFF>BEST: {bestLapStr}</color> | <color=white>LAP: {curLapStr}</color>";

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

            GUIStyle headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(11 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            DrawShadowedLabel(new Rect(x, y + 6 * scale, w, 18 * scale), "VỊ TRÍ HIỆN TẠI", headerStyle, new Color(0.75f, 0.85f, 0.95f, 0.9f), Color.black);

            GUIStyle rankStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(48 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            DrawShadowedLabel(new Rect(x, y + 22 * scale, w, 62 * scale), $"{crownIcon}{rank}{suffix}", rankStyle, rankColor, Color.black, 3);

            GUIStyle footStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(12 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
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
            GUIStyle speedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 42,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            DrawShadowedLabel(new Rect(boxX, boxY + 6f, boxW, 52f), $"{Mathf.RoundToInt(speedKmh)}", speedStyle, Color.white, Color.black, 3);

            GUIStyle unitStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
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

            GUIStyle subStatusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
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

                GUIStyle pillStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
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

                string semLights;
                string semMain;
                string semSub;
                Color semColor;

                if (count >= 4)
                {
                    semLights = "<color=red>(O)</color>  <color=gray>(O)</color>  <color=gray>(O)</color>";
                    semMain = "SẴN SÀNG";
                    semSub = "CHUẨN BỊ VÀO VỊ TRÍ XUẤT PHÁT...";
                    semColor = new Color(0.2f, 0.85f, 1f, 1f);
                }
                else if (count == 3)
                {
                    semLights = "<color=red>(O)</color>  <color=gray>(O)</color>  <color=gray>(O)</color>";
                    semMain = "3";
                    semSub = "CHUẨN BỊ VÀO VỊ TRÍ...";
                    semColor = new Color(1f, 0.25f, 0.25f, 1f);
                }
                else if (count == 2)
                {
                    semLights = "<color=red>(O)</color>  <color=yellow>(O)</color>  <color=gray>(O)</color>";
                    semMain = "2";
                    semSub = "CHUẨN BỊ ĐỂ NHẤN GIỮ GA...";
                    semColor = new Color(1f, 0.85f, 0.15f, 1f);
                }
                else if (count == 1)
                {
                    semLights = "<color=red>(O)</color>  <color=yellow>(O)</color>  <color=yellow>(O)</color>";
                    semMain = "1";
                    semSub = "<color=#00FF88><b>NHẤN GIỮ [W] NGAY ĐỂ BỨT TỐC ROCKET START!</b></color>";
                    semColor = new Color(1f, 0.95f, 0.2f, 1f);
                }
                else
                {
                    semLights = "<color=#00FF44>(O)  (O)  (O)</color>";
                    semMain = "GO! GO! GO!";
                    semSub = (localCarController != null && localCarController.IsStalled)
                        ? "<color=orange><b>⚠️ XE BỊ NGHẸT GA (CHÁY MÁY DO ĐẠP GA QUÁ SỚM)!</b></color>"
                        : "🏁 XUẤT PHÁT BỨT PHÁ! 🏁";
                    semColor = new Color(0.1f, 1f, 0.4f, 1f);
                }

                GUIStyle lightStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(semX, semY + 8f, semW, 28f), semLights, lightStyle, Color.white, Color.black);

                GUIStyle mainStyle = new GUIStyle(GUI.skin.label) { fontSize = (count > 0 && count <= 3 ? 52 : (count >= 4 ? 36 : 46)), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(semX, semY + 34f, semW, 58f), semMain, mainStyle, semColor, Color.black, 3);

                GUIStyle subStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(semX, semY + 94f, semW, 26f), semSub, subStyle, Color.white, Color.black);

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

                GUIStyle nrStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(nrX, nrY + 6f, nrW, 30f), "🏆 KỶ LỤC VÒNG ĐUA MỚI! 🏆", nrStyle, Color.yellow, Color.black, 2);

                GUIStyle nrSubStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(nrX, nrY + 36f, nrW, 24f), "Thành tích vòng đua xuất sắc nhất của bạn đã được ghi nhận!", nrSubStyle, Color.white, Color.black);
            }

            // 2.0. Banner Nổ Xe & Đang Hồi Sinh Về Đoạn Đường Cũ
            if (localCarHealth != null && localCarHealth.IsDead)
            {
                float deadW = 520f;
                float deadH = 92f;
                float deadX = (Screen.width - deadW) / 2f;
                float deadY = Screen.height * 0.25f;

                Color borderFlash = (Mathf.PingPong(Time.time * 12f, 1f) > 0.5f) ? Color.red : Color.yellow;
                DrawBeveledBox(new Rect(deadX, deadY, deadW, deadH), new Color(0.20f, 0.03f, 0.03f, 0.96f), borderFlash, 3);

                GUIStyle deadStyle = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(deadX, deadY + 10f, deadW, 34f), $"[!] XE ĐÃ PHÁ HỦY! ĐANG ĐƯA VỀ ĐOẠN CŨ ({localCarHealth.RespawnTimerRemaining:F1}s) [!]", deadStyle, Color.red, Color.black, 2);

                GUIStyle subDeadStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(deadX, deadY + 48f, deadW, 30f), "TỰ ĐỘNG PHỤC HỒI 100% HP TẠI ĐOẠN ĐƯỜNG HỢP LỆ TRƯỚC ĐÓ!", subDeadStyle, Color.yellow, Color.black);
                return;
            }

            // 2a. Cảnh báo Lệch Khỏi Đường Đua & Đếm Ngược Nổ Xe Hồi Sinh Về Đoạn Cũ (Off-Track Warning)
            if (localRaceTracker != null && localRaceTracker.IsOffTrackWarning && !localRaceTracker.IsFinished)
            {
                float warnW = 500f;
                float warnH = 92f;
                float warnX = (Screen.width - warnW) / 2f;
                float warnY = Screen.height * 0.25f;

                Color borderFlash = (Mathf.PingPong(Time.time * 12f, 1f) > 0.5f) ? Color.red : Color.yellow;
                DrawBeveledBox(new Rect(warnX, warnY, warnW, warnH), new Color(0.18f, 0.03f, 0.03f, 0.96f), borderFlash, 3);

                GUIStyle warnStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(warnX, warnY + 10f, warnW, 34f), $"[!] CẢNH BÁO: RA KHỎI ĐƯỜNG ĐUA! ({localRaceTracker.OffTrackCountdownRemaining:F1}s) [!]", warnStyle, Color.red, Color.black, 2);

                GUIStyle subWarnStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(warnX, warnY + 48f, warnW, 30f), "QUAY LẠI ĐƯỜNG NGAY TRƯỚC KHI PHÁ XE VỀ ĐOẠN CŨ!", subWarnStyle, Color.yellow, Color.black);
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

                GUIStyle warnStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(warnX, warnY + 12f, warnW, 36f), "[!] ĐI NGƯỢC CHIỀU! [!]", warnStyle, Color.red, Color.black, 2);

                GUIStyle subWarnStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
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

                GUIStyle flStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(fX, fY + 10f, fW, 36f), "🔥 FINAL LAP! VÒNG CUỐI! 🔥", flStyle, Color.yellow, Color.black, 2);

                GUIStyle flSubStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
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

                GUIStyle fcStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(countX, countY + 8f, countW, 32f), $"⏱️ CÒN {sec} GIÂY ĐỂ VỀ ĐÍCH! ⏱️", fcStyle, new Color(1f, 0.5f, 0.2f, 1f), Color.black);

                GUIStyle fcSubStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                DrawShadowedLabel(new Rect(countX, countY + 40f, countW, 22f), "Xe đầu tiên đã cán đích thành công", fcSubStyle, Color.white, Color.black);
            }
        }
        #endregion

        #region Kỹ năng chuyên sâu: Drift Mini-Turbo, Núp gió (Drafting) & Cảnh báo Tên lửa bám đuôi
        private void DrawAdvancedDrivingFeedbackGUI()
        {
            if (localCarController == null) return;

            // 1. Cảnh báo tên lửa tầm nhiệt bám đuôi (Incoming Missile Warning)
            ulong myId = (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
                ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;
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

                GUIStyle mStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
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

                GUIStyle dStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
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
                GUI.color = new Color(0f, 0.9f, 1f, 0.45f);
                GUI.DrawTexture(fillRect, Texture2D.whiteTexture);
                GUI.color = Color.white;

                GUIStyle dfStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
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
            GUI.color = new Color(0.08f, 0.12f, 0.20f, 0.95f);
            GUI.DrawTexture(barBg, Texture2D.whiteTexture);

            Color fillCol = n2oPct > 80f ? new Color(1f, 0.3f, 0.2f, 0.95f) :
                            (n2oPct > 45f ? new Color(1f, 0.82f, 0.15f, 0.95f) : new Color(0.05f, 0.88f, 1f, 0.95f));
            GUI.color = fillCol;
            GUI.DrawTexture(new Rect(barBg.x + 2f, barBg.y + 2f, (barBg.width - 4f) * (n2oPct / 100f), barBg.height - 4f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUIStyle barLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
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

                GUIStyle jetStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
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

                GUIStyle popStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                DrawShadowedLabel(new Rect(popX, popY, popW, popH), techName, popStyle, Color.yellow, Color.black, 2);
            }

            // 7. Nhãn Tên Bản Đồ & Chế Độ Góc Nhìn Camera (Đặt tách biệt bên dưới khung Lap/HP tại Y=168..227 để không bao giờ đè chữ)
            if (Worlzz.Environment.TrackEnvironmentManager.Instance != null &&
                Worlzz.Environment.TrackEnvironmentManager.Instance.CurrentAppliedTrack != null)
            {
                var trk = Worlzz.Environment.TrackEnvironmentManager.Instance.CurrentAppliedTrack;
                Rect mapBadgeRect = new Rect(20f, 168f, 320f, 32f);
                DrawBeveledBox(mapBadgeRect, new Color(0.05f, 0.08f, 0.14f, 0.92f), trk.themeColor, 1);

                GUIStyle mapStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 10,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true
                };
                DrawShadowedLabel(mapBadgeRect, $"BẢN ĐỒ: {trk.displayName.ToUpper()}", mapStyle, Color.white, Color.black, 1);
            }

            if (Worlzz.Camera.SmoothFollowCamera2D.Instance != null)
            {
                var camFollow = Worlzz.Camera.SmoothFollowCamera2D.Instance;
                Rect camBadgeRect = new Rect(20f, 203f, 320f, 24f);
                DrawBeveledBox(camBadgeRect, new Color(0.05f, 0.10f, 0.18f, 0.92f), new Color(0.2f, 0.75f, 1f, 0.85f), 1);

                GUIStyle camStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 10,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                DrawShadowedLabel(camBadgeRect, $"GÓC NHÌN [PHÍM C]: {camFollow.GetRotationModeDisplayName()}", camStyle, new Color(0.45f, 0.92f, 1f, 1f), Color.black, 1);
            }
        }
        #endregion

        #region 7. In-Game Pause Menu & Settings
        private void DrawPauseMenuGUI()
        {
            if (!IsPaused) return;

            // 1. Phủ mờ màn hình bằng lớp overlay đen mờ
            GUI.color = new Color(0.03f, 0.05f, 0.09f, 0.88f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // 2. Khung hộp thoại trung tâm
            float boxW = 540f;
            float boxH = showInGameSettings ? 530f : 510f;
            float boxX = (Screen.width - boxW) / 2f;
            float boxY = (Screen.height - boxH) / 2f;

            DrawBeveledBox(new Rect(boxX - 3, boxY - 3, boxW + 6, boxH + 6), new Color(0.08f, 0.10f, 0.16f, 0.98f), new Color(0f, 0.85f, 1f, 0.95f), 3);

            GUILayout.BeginArea(new Rect(boxX + 25, boxY + 20, boxW - 50, boxH - 40));

            GUILayout.Label("<size=24><b>TẠM DỪNG / PAUSED</b></size>", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            GUILayout.Space(6);

            GUI.color = new Color(0.12f, 0.16f, 0.24f, 0.95f);
            GUILayout.BeginVertical("box");
            GUI.color = Color.white;
            GUILayout.Label("<b>HƯỚNG DẪN ĐIỀU KHIỂN & KỸ NĂNG ZING SPEED:</b>");
            GUILayout.Label("• <b>WASD / Mũi Tên</b>: Lái xe • <b>Shift</b>: Kéo Drift ôm cua & Tích Khí N2O");
            GUILayout.Label("• <b>Nhấp [W] + [W] sau khi thoát Drift</b>: Phun Khí Đôi (Double Jet)");
            GUILayout.Label("• <b>Phím [E] / [Ctrl] + [W-W]</b>: Bung Bình N2O Đỏ & Siêu Tổ Hợp CWW Boost!");
            GUILayout.Label("• <b>Phím [C]</b>: Đổi Góc Nhìn Camera (Xoay Dịu / Bán Xoay ±22° / Cố Định 0°)");
            GUILayout.Label("• <b>Phím Space</b>: Khai hỏa Vũ khí • <b>Phím M</b>: Đổi góc nhìn Minimap");
            GUILayout.Label("• <b>Phím Esc / P</b>: Mở / Đóng Menu tạm dừng này");
            GUILayout.EndVertical();

            GUILayout.Space(10);

            if (!showInGameSettings)
            {
                if (GUILayout.Button("<size=16><b>TIẾP TỤC ĐUA (RESUME)</b></size>", GUILayout.Height(44)))
                {
                    ResumeRace();
                }
                GUILayout.Space(6);

                if (GUILayout.Button("<size=16><b>ĐUA LẠI CHẶNG NÀY (RESTART)</b></size>", GUILayout.Height(44)))
                {
                    RestartRace();
                }
                GUILayout.Space(6);

                if (GUILayout.Button("<size=16><b>CÀI ĐẶT ÂM THANH (SETTINGS)</b></size>", GUILayout.Height(44)))
                {
                    showInGameSettings = true;
                }
                GUILayout.Space(6);

                GUI.color = new Color(1f, 0.4f, 0.4f, 1f);
                if (GUILayout.Button("<size=16><b>VỀ MENU CHÍNH (QUIT)</b></size>", GUILayout.Height(44)))
                {
                    QuitToMainMenu();
                }
                GUI.color = Color.white;
            }
            else
            {
                GUILayout.Label("<size=16><b>CÀI ĐẶT ÂM THANH:</b></size>");
                GUILayout.Space(4);

                if (Worlzz.Settings.GameSettingsManager.Instance != null)
                {
                    var settings = Worlzz.Settings.GameSettingsManager.Instance;
                    GUILayout.Label($"Âm lượng Tổng (Master): {Mathf.RoundToInt(settings.MasterVolume * 100)}%");
                    float newMaster = GUILayout.HorizontalSlider(settings.MasterVolume, 0.0001f, 1f);
                    if (Mathf.Abs(newMaster - settings.MasterVolume) > 0.01f) settings.SetMasterVolume(newMaster);

                    GUILayout.Label($"Nhạc nền (Music): {Mathf.RoundToInt(settings.MusicVolume * 100)}%");
                    float newMusic = GUILayout.HorizontalSlider(settings.MusicVolume, 0.0001f, 1f);
                    if (Mathf.Abs(newMusic - settings.MusicVolume) > 0.01f) settings.SetMusicVolume(newMusic);

                    GUILayout.Label($"Hiệu ứng (SFX): {Mathf.RoundToInt(settings.SFXVolume * 100)}%");
                    float newSfx = GUILayout.HorizontalSlider(settings.SFXVolume, 0.0001f, 1f);
                    if (Mathf.Abs(newSfx - settings.SFXVolume) > 0.01f) settings.SetSFXVolume(newSfx);
                }
                else if (Worlzz.Audio.AudioManager.Instance != null)
                {
                    var audio = Worlzz.Audio.AudioManager.Instance;
                    GUILayout.Label($"Nhạc nền (BGM): {Mathf.RoundToInt(audio.BGMVolume * 100)}%");
                    audio.BGMVolume = GUILayout.HorizontalSlider(audio.BGMVolume, 0f, 1f);

                    GUILayout.Label($"Hiệu ứng (SFX): {Mathf.RoundToInt(audio.SFXMasterVolume * 100)}%");
                    audio.SFXMasterVolume = GUILayout.HorizontalSlider(audio.SFXMasterVolume, 0f, 1f);
                }

                GUILayout.Space(12);
                if (GUILayout.Button("<< QUAY LẠI MENU TẠM DỪNG", GUILayout.Height(38)))
                {
                    showInGameSettings = false;
                }
            }

            GUILayout.EndArea();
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
            Color oldCol = GUI.color;
            GUI.color = borderColor;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = bgColor;
            GUI.DrawTexture(new Rect(rect.x + borderWidth, rect.y + borderWidth, Mathf.Max(0, rect.width - borderWidth * 2), Mathf.Max(0, rect.height - borderWidth * 2)), Texture2D.whiteTexture);
            GUI.color = oldCol;
        }

        private void DrawSegmentedBar(Rect rect, float fillRatio, int segmentCount = 10)
        {
            float totalW = rect.width;
            float gap = 3f;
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
                    if (t < 0.35f) segCol = new Color(0f, 0.95f, 1f, 1f); // Neon Cyan
                    else if (t < 0.65f) segCol = new Color(0.2f, 1f, 0.4f, 1f); // Lime Green
                    else if (t < 0.85f) segCol = new Color(1f, 0.85f, 0.1f, 1f); // Amber Yellow
                    else segCol = new Color(1f, 0.25f, 0.15f, 1f); // Crimson Red
                }
                else
                {
                    segCol = new Color(0.12f, 0.16f, 0.24f, 0.6f);
                }

                GUI.color = new Color(0f, 0f, 0f, 0.8f);
                GUI.DrawTexture(new Rect(segRect.x - 1, segRect.y - 1, segRect.width + 2, segRect.height + 2), Texture2D.whiteTexture);
                GUI.color = segCol;
                GUI.DrawTexture(segRect, Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }
        #endregion
        #endregion
    }
}
