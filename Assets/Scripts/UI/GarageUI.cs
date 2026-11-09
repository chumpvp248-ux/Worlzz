using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.Audio;
using Worlzz.Progression;
using Worlzz.Sprites;

namespace Worlzz.UI
{
    /// <summary>
    /// Giao diện Garage và Xưởng nâng cấp xe (Garage & Tuning Shop):
    /// - Xem 9 mẫu xe pixel art, chuyển đổi xe và tài xế trong Showroom.
    /// - Quản lý mở khóa xe mới theo Cấp độ (Player Level) và Tiền thưởng (Coins).
    /// - Nâng cấp 4 chỉ số chuyên sâu: Engine (Top Speed), Turbo (Acceleration), Handling (Drift/Steer), Armor (HP/Giảm sát thương).
    /// - Hiển thị đồ họa thanh chỉ số 5 vạch phân đoạn trực quan, tự động cập nhật số dư Coins thời gian thực.
    /// </summary>
    public class GarageUI : MonoBehaviour
    {
        public static GarageUI Instance { get; private set; }

        [Header("Root Panel")]
        [SerializeField] private GameObject garagePanelRoot;

        [Header("Top Bar - Player Economy")]
        [SerializeField] private TextMeshProUGUI coinsText;
        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private TextMeshProUGUI xpText;
        [SerializeField] private Slider xpSlider;

        [Header("Car Selector & Showcase")]
        [SerializeField] private Image carDisplayImage;
        [SerializeField] private Image driverDisplayImage;
        [SerializeField] private TextMeshProUGUI carNameText;
        [SerializeField] private TextMeshProUGUI driverNameText;
        [SerializeField] private Button prevCarBtn;
        [SerializeField] private Button nextCarBtn;

        [Header("Car Lock Status")]
        [SerializeField] private GameObject lockOverlay;
        [SerializeField] private TextMeshProUGUI lockReasonText;
        [SerializeField] private Button unlockCarBtn;
        [SerializeField] private TextMeshProUGUI unlockCarBtnText;
        [SerializeField] private Button selectCarBtn;
        [SerializeField] private TextMeshProUGUI selectCarBtnText;

        [Header("4 Stat Upgrade Controls")]
        [SerializeField] private TextMeshProUGUI engineLevelText;
        [SerializeField] private Button engineUpgradeBtn;
        [SerializeField] private TextMeshProUGUI engineBtnText;

        [SerializeField] private TextMeshProUGUI turboLevelText;
        [SerializeField] private Button turboUpgradeBtn;
        [SerializeField] private TextMeshProUGUI turboBtnText;

        [SerializeField] private TextMeshProUGUI handlingLevelText;
        [SerializeField] private Button handlingUpgradeBtn;
        [SerializeField] private TextMeshProUGUI handlingBtnText;

        [SerializeField] private TextMeshProUGUI armorLevelText;
        [SerializeField] private Button armorUpgradeBtn;
        [SerializeField] private TextMeshProUGUI armorBtnText;

        [Header("Close Button")]
        [SerializeField] private Button closeBtn;

        private int viewingCarIndex = 0;
        private bool isInitialized = false;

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
            EnsureBindings();
            if (garagePanelRoot != null)
            {
                garagePanelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            ProgressionManager.OnCoinsUpdated += HandleCoinsUpdated;
            ProgressionManager.OnXPUpdated += HandleXPUpdated;
            ProgressionManager.OnCarStatUpgraded += HandleCarUpgraded;
            ProgressionManager.OnCarUnlockedEvent += HandleCarUnlocked;
        }

        private void OnDisable()
        {
            ProgressionManager.OnCoinsUpdated -= HandleCoinsUpdated;
            ProgressionManager.OnXPUpdated -= HandleXPUpdated;
            ProgressionManager.OnCarStatUpgraded -= HandleCarUpgraded;
            ProgressionManager.OnCarUnlockedEvent -= HandleCarUnlocked;
        }

        private void EnsureBindings()
        {
            if (isInitialized) return;
            isInitialized = true;

            if (prevCarBtn != null) prevCarBtn.onClick.AddListener(() => ChangeCar(-1));
            if (nextCarBtn != null) nextCarBtn.onClick.AddListener(() => ChangeCar(1));
            if (unlockCarBtn != null) unlockCarBtn.onClick.AddListener(OnUnlockClicked);
            if (selectCarBtn != null) selectCarBtn.onClick.AddListener(OnSelectClicked);

            if (engineUpgradeBtn != null) engineUpgradeBtn.onClick.AddListener(() => UpgradeStat(StatType.Engine));
            if (turboUpgradeBtn != null) turboUpgradeBtn.onClick.AddListener(() => UpgradeStat(StatType.Turbo));
            if (handlingUpgradeBtn != null) handlingUpgradeBtn.onClick.AddListener(() => UpgradeStat(StatType.Handling));
            if (armorUpgradeBtn != null) armorUpgradeBtn.onClick.AddListener(() => UpgradeStat(StatType.Armor));

            if (closeBtn != null) closeBtn.onClick.AddListener(CloseGarage);
        }

        public void OpenGarage()
        {
            EnsureBindings();
            if (garagePanelRoot != null) garagePanelRoot.SetActive(true);

            if (ProgressionManager.Instance != null)
            {
                viewingCarIndex = ProgressionManager.Instance.SelectedCarId;
            }

            RefreshAllUI();
        }

        public void CloseGarage()
        {
            if (garagePanelRoot != null) garagePanelRoot.SetActive(false);
            AudioManager.Instance?.PlayRouletteTick();
        }

        private void ChangeCar(int delta)
        {
            viewingCarIndex = (viewingCarIndex + delta + SpriteDatabase.CarCount) % SpriteDatabase.CarCount;
            AudioManager.Instance?.PlayRouletteTick();
            RefreshAllUI();
        }

        public void RefreshAllUI()
        {
            RefreshEconomyBar();
            RefreshCarShowcase();
            RefreshStatUpgrades();
        }

        private void RefreshEconomyBar()
        {
            if (ProgressionManager.Instance == null) return;

            int coins = ProgressionManager.Instance.Coins;
            int lvl = ProgressionManager.Instance.PlayerLevel;
            int xp = ProgressionManager.Instance.XP;

            if (coinsText != null) coinsText.text = $"🪙 {coins:N0} COINS";
            if (levelText != null) levelText.text = $"👑 CẤP {lvl}";

            int curLvlXP = ProgressionManager.Instance.GetXPForCurrentLevel();
            int nextLvlXP = ProgressionManager.Instance.GetXPForNextLevel();
            int needed = nextLvlXP - curLvlXP;
            int progress = xp - curLvlXP;

            if (xpText != null) xpText.text = $"XP: {progress}/{needed}";
            if (xpSlider != null && needed > 0)
            {
                xpSlider.value = Mathf.Clamp01((float)progress / needed);
            }
        }

        private void RefreshCarShowcase()
        {
            if (ProgressionManager.Instance == null) return;

            string carName = (viewingCarIndex >= 0 && viewingCarIndex < SpriteDatabase.CarNames.Length)
                ? SpriteDatabase.CarNames[viewingCarIndex] : $"Xe #{viewingCarIndex + 1}";

            if (carNameText != null) carNameText.text = carName.ToUpper();

            // Lấy Sprite xe và tài xế từ SpriteDatabase
            if (carDisplayImage != null)
            {
                Sprite sp = SpriteDatabase.GetCarSprite(viewingCarIndex);
                if (sp != null) carDisplayImage.sprite = sp;
            }

            int driverIdx = viewingCarIndex % SpriteDatabase.AvatarNames.Length;
            if (driverNameText != null)
            {
                driverNameText.text = $"Tài xế: {SpriteDatabase.AvatarNames[driverIdx]}";
            }
            if (driverDisplayImage != null)
            {
                Sprite drv = SpriteDatabase.GetAvatarSprite(driverIdx, DriverMood.Idle);
                if (drv != null) driverDisplayImage.sprite = drv;
            }

            // Kiểm tra trạng thái khóa
            bool isUnlocked = ProgressionManager.Instance.IsCarUnlocked(viewingCarIndex);
            bool isSelected = (viewingCarIndex == ProgressionManager.Instance.SelectedCarId);

            if (lockOverlay != null) lockOverlay.SetActive(!isUnlocked);
            if (unlockCarBtn != null) unlockCarBtn.gameObject.SetActive(!isUnlocked);

            if (!isUnlocked)
            {
                int cost = ProgressionManager.CarUnlockCosts[viewingCarIndex];
                int lvlReq = ProgressionManager.CarUnlockLevelReqs[viewingCarIndex];
                bool canUnlock = ProgressionManager.Instance.CanUnlockCar(viewingCarIndex, out string reason);

                if (lockReasonText != null)
                {
                    lockReasonText.text = $"🔒 Yêu cầu Cấp {lvlReq} • Giá: {cost:N0} Coins\n{reason}";
                }
                if (unlockCarBtnText != null)
                {
                    unlockCarBtnText.text = $"MỞ KHÓA ({cost:N0} COINS)";
                }
                if (unlockCarBtn != null) unlockCarBtn.interactable = canUnlock;
                if (selectCarBtn != null) selectCarBtn.gameObject.SetActive(false);
            }
            else
            {
                if (selectCarBtn != null)
                {
                    selectCarBtn.gameObject.SetActive(true);
                    selectCarBtn.interactable = !isSelected;
                }
                if (selectCarBtnText != null)
                {
                    selectCarBtnText.text = isSelected ? "ĐANG CHỌN ✓" : "CHỌN XE NÀY";
                }
            }
        }

        private void RefreshStatUpgrades()
        {
            if (ProgressionManager.Instance == null) return;

            bool isUnlocked = ProgressionManager.Instance.IsCarUnlocked(viewingCarIndex);
            var entry = ProgressionManager.Instance.GetCarUpgrades(viewingCarIndex);

            RefreshSingleStat(StatType.Engine, entry.engineLevel, isUnlocked, engineLevelText, engineUpgradeBtn, engineBtnText, "TỐC ĐỘ TỐI ĐA (+5%/Cấp)");
            RefreshSingleStat(StatType.Turbo, entry.turboLevel, isUnlocked, turboLevelText, turboUpgradeBtn, turboBtnText, "GIA TỐC & NITRO (+6%/Cấp)");
            RefreshSingleStat(StatType.Handling, entry.handlingLevel, isUnlocked, handlingLevelText, handlingUpgradeBtn, handlingBtnText, "ĐÁNH LÁI & DRIFT (+5%/Cấp)");
            RefreshSingleStat(StatType.Armor, entry.armorLevel, isUnlocked, armorLevelText, armorUpgradeBtn, armorBtnText, "GIÁP & MÁU TỐI ĐA (+10 HP/Cấp)");
        }

        private void RefreshSingleStat(StatType stat, int lvl, bool carUnlocked, TextMeshProUGUI lvlText, Button btn, TextMeshProUGUI btnText, string label)
        {
            if (lvlText != null)
            {
                string pips = "";
                for (int i = 1; i <= 5; i++)
                {
                    pips += (i <= lvl) ? "■ " : "□ ";
                }
                lvlText.text = $"{label}\nCẤP {lvl}/5: <color=#FFD700>{pips}</color>";
            }

            if (btn != null)
            {
                if (!carUnlocked)
                {
                    btn.interactable = false;
                    if (btnText != null) btnText.text = "XE ĐANG KHÓA";
                    return;
                }

                if (lvl >= 5)
                {
                    btn.interactable = false;
                    if (btnText != null) btnText.text = "TỐI ĐA (MAX)";
                }
                else
                {
                    int cost = ProgressionManager.Instance.GetUpgradeCost(lvl);
                    bool canUpgrade = ProgressionManager.Instance.CanUpgradeCarStat(viewingCarIndex, stat, out _);
                    btn.interactable = canUpgrade;
                    if (btnText != null) btnText.text = $"NÂNG CẤP ({cost:N0} COINS)";
                }
            }
        }

        private void UpgradeStat(StatType stat)
        {
            if (ProgressionManager.Instance == null) return;
            if (ProgressionManager.Instance.UpgradeCarStat(viewingCarIndex, stat))
            {
                AudioManager.Instance?.PlayNitro(Vector3.zero);
                RefreshAllUI();
            }
            else
            {
                AudioManager.Instance?.PlayCrash(Vector3.zero, 5f);
            }
        }

        private void OnUnlockClicked()
        {
            if (ProgressionManager.Instance == null) return;
            if (ProgressionManager.Instance.UnlockCar(viewingCarIndex))
            {
                ProgressionManager.Instance.SelectCar(viewingCarIndex);
                AudioManager.Instance?.PlayItemFanfare();
                RefreshAllUI();
            }
        }

        private void OnSelectClicked()
        {
            if (ProgressionManager.Instance == null) return;
            ProgressionManager.Instance.SelectCar(viewingCarIndex);
            AudioManager.Instance?.PlayRouletteTick();
            RefreshAllUI();
        }

        private void HandleCoinsUpdated(int _) => RefreshEconomyBar();
        private void HandleXPUpdated(int _, int __) => RefreshEconomyBar();
        private void HandleCarUpgraded(int carId, StatType _, int __)
        {
            if (carId == viewingCarIndex) RefreshStatUpgrades();
        }
        private void HandleCarUnlocked(int carId)
        {
            if (carId == viewingCarIndex) RefreshAllUI();
        }
    }
}

