using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.Car;
using Worlzz.Combat;
using Worlzz.Network;
using Worlzz.Race;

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
        private Rigidbody2D localCarRb;

        private float currentDisplayedHp = 100f;
        private int lastReportedCountdown = -1;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            // Lắng nghe sự kiện hạ gục để hiển thị Kill Feed
            CarHealthAndCombat.OnPlayerKilledPlayer += HandlePlayerKilled;
        }

        private void OnDestroy()
        {
            CarHealthAndCombat.OnPlayerKilledPlayer -= HandlePlayerKilled;
        }

        private void Update()
        {
            // 1. Nếu chưa tìm thấy xe của người chơi cục bộ -> Quét tìm kiếm
            if (localCarController == null)
            {
                FindLocalPlayerCar();
                return;
            }

            // 2. Cập nhật các module giao diện
            UpdateHealthBarUI();
            UpdateSpeedometerUI();
            UpdateRaceProgressUI();
            UpdateItemSlotUI();
            UpdateAnnouncementsUI();
        }

        /// <summary>
        /// Tìm kiếm chiếc xe thuộc quyền sở hữu của Client này (IsOwner == true).
        /// </summary>
        private void FindLocalPlayerCar()
        {
            NetworkCarController[] allCars = FindObjectsByType<NetworkCarController>();
            for (int i = 0; i < allCars.Length; i++)
            {
                NetworkCarController carNet = allCars[i];
                if (carNet != null && carNet.IsSpawned && carNet.IsOwner)
                {
                    // Bỏ qua xe Bot (xe Bot có CarAIController bật hoặc CarInputHandler tắt)
                    if (carNet.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;
                    if (carNet.TryGetComponent<Worlzz.Car.CarInputHandler>(out var input) && !input.enabled) continue;

                    localCarController = carNet.GetComponent<TopDownCarController>();
                    localCarHealth = carNet.GetComponent<CarHealthAndCombat>();
                    localCarWeapon = carNet.GetComponent<CarWeaponController>();
                    localRaceTracker = carNet.GetComponent<RaceProgressTracker>();
                    localCarRb = carNet.GetComponent<Rigidbody2D>();

                    if (localCarHealth != null)
                    {
                        currentDisplayedHp = localCarHealth.CurrentHealth;
                    }
                    Debug.Log($"[HUD] Đã kết nối HUD thành công với xe cục bộ [ID: {carNet.OwnerClientId}]!");
                    return;
                }
            }

            // Fallback khi test offline không chạy Netcode
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                TopDownCarController[] offlineCars = FindObjectsByType<TopDownCarController>();
                for (int i = 0; i < offlineCars.Length; i++)
                {
                    TopDownCarController offlineCar = offlineCars[i];
                    if (offlineCar.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;
                    if (offlineCar.TryGetComponent<Worlzz.Car.CarInputHandler>(out var input) && !input.enabled) continue;

                    localCarController = offlineCar;
                    localCarHealth = offlineCar.GetComponent<CarHealthAndCombat>();
                    localCarWeapon = offlineCar.GetComponent<CarWeaponController>();
                    localRaceTracker = offlineCar.GetComponent<RaceProgressTracker>();
                    localCarRb = offlineCar.GetComponent<Rigidbody2D>();

                    if (localCarHealth != null)
                    {
                        currentDisplayedHp = localCarHealth.CurrentHealth;
                    }
                    return;
                }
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
                // Chuyển màu máu: Xanh lá (> 50%) -> Vàng (25 - 50%) -> Đỏ (< 25%)
                hpFillImage.color = (hpRatio > 0.5f) ? Color.Lerp(Color.yellow, Color.green, (hpRatio - 0.5f) * 2f)
                                                     : Color.Lerp(Color.red, Color.yellow, hpRatio * 2f);
            }

            if (hpText != null)
            {
                hpText.text = $"{Mathf.CeilToInt(currentDisplayedHp)} / {maxHp} HP";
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

            if (item == ItemType.None)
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

        #region Fallback OnGUI HUD (Tự động hiển thị nếu chưa gắn uGUI Slider/Text)
        private void OnGUI()
        {
            // Nếu đã kết nối đầy đủ uGUI Canvas thì không cần vẽ OnGUI
            if (hpSlider != null) return;
            if (localCarController == null) return;

            // 1. Khung hiển thị Máu & Tốc độ góc trên bên trái
            float panelW = 280f;
            float panelH = 125f;
            GUI.Box(new Rect(15, 15, panelW, panelH), string.Empty);
            GUILayout.BeginArea(new Rect(25, 20, panelW - 20, panelH - 10));

            // Thanh Máu (HP)
            int hp = localCarHealth != null ? localCarHealth.CurrentHealth : 100;
            int maxHp = localCarHealth != null ? localCarHealth.MaxHealth : 100;
            float ratio = Mathf.Clamp01((float)hp / maxHp);

            Color hpCol = (ratio > 0.5f) ? Color.Lerp(Color.yellow, Color.green, (ratio - 0.5f) * 2f)
                                         : Color.Lerp(Color.red, Color.yellow, ratio * 2f);
            GUI.color = hpCol;
            GUILayout.Label($"<b>❤️ MÁU: {hp} / {maxHp} HP</b>");
            GUI.color = Color.white;

            // Đồng hồ tốc độ
            float speedKmh = localCarController.CurrentSpeed * 3.6f;
            GUILayout.Label($"<size=18><b>🏎️ {Mathf.RoundToInt(speedKmh)} KM/H</b></size>");

            // Thứ hạng & Vòng đua
            int rank = localRaceTracker != null ? localRaceTracker.CurrentRank : 1;
            string suffix = (rank == 1) ? "ST" : (rank == 2) ? "ND" : (rank == 3) ? "RD" : "TH";
            int lap = localRaceTracker != null ? localRaceTracker.CurrentLap : 1;
            int maxLaps = localRaceTracker != null ? localRaceTracker.MaxLaps : 3;

            GUI.color = (rank == 1) ? Color.yellow : (rank == 2 ? Color.cyan : Color.white);
            GUILayout.Label($"<b>🏆 HẠNG: {rank}{suffix}  |  🔄 VÒNG: {lap}/{maxLaps}</b>");
            GUI.color = Color.white;

            GUILayout.EndArea();

            // 2. Thông báo lớn giữa màn hình (Countdown / Ngược chiều)
            if (RaceManager.Instance != null && RaceManager.Instance.CurrentState == MatchState.Countdown)
            {
                int count = Mathf.CeilToInt(RaceManager.Instance.CountdownTimer);
                GUI.color = count > 0 ? Color.yellow : Color.green;
                string countStr = count > 0 ? count.ToString() : "GO!";
                GUI.Label(new Rect((Screen.width - 200) / 2f, Screen.height * 0.3f, 200, 80),
                    $"<size=48><b>{countStr}</b></size>", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                GUI.color = Color.white;
            }
            else if (localRaceTracker != null && localRaceTracker.IsWrongWay && !localRaceTracker.IsFinished)
            {
                GUI.color = Color.red;
                GUI.Label(new Rect((Screen.width - 350) / 2f, Screen.height * 0.28f, 350, 60),
                    "<size=26><b>⚠️ BẠN ĐANG ĐI NGƯỢC CHIỀU! ⚠️</b></size>", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                GUI.color = Color.white;
            }
        }
        #endregion
    }
}
