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
    /// - Tự động kiến tạo uGUI Modal hoàn chỉnh ngay khi khởi chạy nếu chưa có sẵn trong Scene.
    /// - Xem 9 mẫu xe pixel art, chuyển đổi xe và tài xế trong Showroom.
    /// - Quản lý mở khóa xe mới theo Cấp độ (Player Level) và Tiền thưởng (Coins).
    /// - Nâng cấp 4 chỉ số chuyên sâu: Engine (Top Speed), Turbo (Acceleration), Handling (Drift/Steer), Armor (HP/Giảm sát thương).
    /// - Hiển thị đồ họa thanh chỉ số 5 vạch phân đoạn trực quan, tự động cập nhật số dư Coins thời gian thực.
    /// </summary>
    public class GarageUI : MonoBehaviour
    {
        private static GarageUI instance;
        public static GarageUI Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<GarageUI>();
                }
                return instance;
            }
            private set => instance = value;
        }

        [Header("Root Panel")]
        [SerializeField] private GameObject garagePanelRoot;

        [Header("Top Bar - Player Economy")]
        [SerializeField] private TextMeshProUGUI coinsText;
        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private TextMeshProUGUI xpText;
        [SerializeField] private Slider xpSlider;
        [SerializeField] private Button bonusCoinsBtn;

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

        public bool IsOpen => garagePanelRoot != null && garagePanelRoot.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            EnsureRuntimeGarageUI();
            EnsureBindings();
            if (garagePanelRoot != null)
            {
                garagePanelRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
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

        private void EnsureProgressionManager()
        {
            if (ProgressionManager.Instance == null)
            {
                GameObject pmObj = new GameObject("ProgressionManager");
                pmObj.AddComponent<ProgressionManager>();
            }
        }

        private void EnsureRuntimeGarageUI()
        {
            if (garagePanelRoot == null)
            {
                Transform existing = transform.Find("GarageModal");
                if (existing != null) garagePanelRoot = existing.gameObject;
            }

            if (garagePanelRoot != null) return;

            TMP_FontAsset font = GetComponentInChildren<TextMeshProUGUI>(true)?.font;

            garagePanelRoot = new GameObject("GarageModal", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            garagePanelRoot.transform.SetParent(transform, false);
            RectTransform rt = garagePanelRoot.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1180, 720);
            garagePanelRoot.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.14f, 0.98f);

            // Top Accent Border
            GameObject topBorder = new GameObject("TopAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            topBorder.transform.SetParent(garagePanelRoot.transform, false);
            RectTransform tbRt = topBorder.GetComponent<RectTransform>();
            tbRt.anchoredPosition = new Vector2(0, 356);
            tbRt.sizeDelta = new Vector2(1180, 6);
            topBorder.GetComponent<Image>().color = new Color(0.98f, 0.82f, 0.15f, 1f);

            // Header & Economy Bar
            CreateTMP(garagePanelRoot.transform, "GarageTitle", "XƯỞNG ĐỘ XE & NÂNG CẤP PHỤ TÙNG (GARAGE)", new Vector2(-280, 310), new Vector2(560, 44), 22, new Color(1f, 0.86f, 0.2f), font, TextAlignmentOptions.Left);

            coinsText = CreateTMP(garagePanelRoot.transform, "CoinsText", "TIỀN: 1,500 COINS", new Vector2(210, 310), new Vector2(250, 38), 20, new Color(1f, 0.92f, 0.25f), font);
            levelText = CreateTMP(garagePanelRoot.transform, "LevelText", "CẤP ĐỘ: 1", new Vector2(410, 322), new Vector2(200, 28), 18, new Color(0.3f, 0.92f, 1f), font);
            xpText = CreateTMP(garagePanelRoot.transform, "XPText", "XP: 0 / 500", new Vector2(410, 296), new Vector2(200, 24), 14, new Color(0.75f, 0.9f, 1f), font);

            bonusCoinsBtn = CreateBtn(garagePanelRoot.transform, "BonusCoinsBtn", "+2,000 COINS & +500 XP (NHẬN THƯỞNG)", new Vector2(335, 256), new Vector2(390, 36), new Color(0.18f, 0.65f, 0.35f), font, out _, 14f);

            // Cột Trái: Khung Trưng bày Xe (Car Showcase Card)
            GameObject leftCard = new GameObject("CarShowcaseCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            leftCard.transform.SetParent(garagePanelRoot.transform, false);
            RectTransform lcRt = leftCard.GetComponent<RectTransform>();
            lcRt.anchoredPosition = new Vector2(-310, -10);
            lcRt.sizeDelta = new Vector2(460, 490);
            leftCard.GetComponent<Image>().color = new Color(0.06f, 0.11f, 0.22f, 0.96f);

            carNameText = CreateTMP(leftCard.transform, "CarNameText", "RED TURBO", new Vector2(0, 195), new Vector2(420, 40), 26, new Color(1f, 0.85f, 0.2f), font);
            driverNameText = CreateTMP(leftCard.transform, "DriverNameText", "Tài xế: Brian", new Vector2(0, 158), new Vector2(420, 28), 16, new Color(0.35f, 0.9f, 1f), font);

            // Hình ảnh xe ở giữa
            GameObject carImgObj = new GameObject("CarDisplayImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            carImgObj.transform.SetParent(leftCard.transform, false);
            RectTransform ciRt = carImgObj.GetComponent<RectTransform>();
            ciRt.anchoredPosition = new Vector2(0, 35);
            ciRt.sizeDelta = new Vector2(160, 160);
            carDisplayImage = carImgObj.GetComponent<Image>();
            carDisplayImage.preserveAspect = true;

            prevCarBtn = CreateBtn(leftCard.transform, "PrevCarBtn", "< XE TRƯỚC", new Vector2(-145, 35), new Vector2(120, 48), new Color(0.14f, 0.38f, 0.58f), font, out _, 15f);
            nextCarBtn = CreateBtn(leftCard.transform, "NextCarBtn", "XE TIẾP >", new Vector2(145, 35), new Vector2(120, 48), new Color(0.14f, 0.38f, 0.58f), font, out _, 15f);

            lockReasonText = CreateTMP(leftCard.transform, "LockReasonText", "ĐÃ MỞ KHÓA - SẴN SÀNG THI ĐẤU", new Vector2(0, -85), new Vector2(420, 52), 15, new Color(0.95f, 0.82f, 0.35f), font);

            unlockCarBtn = CreateBtn(leftCard.transform, "UnlockCarBtn", "MỞ KHÓA XE", new Vector2(0, -165), new Vector2(360, 54), new Color(0.92f, 0.55f, 0.12f), font, out unlockCarBtnText, 18f);
            selectCarBtn = CreateBtn(leftCard.transform, "SelectCarBtn", "CHỌN XE NÀY", new Vector2(0, -165), new Vector2(360, 54), new Color(0.18f, 0.75f, 0.38f), font, out selectCarBtnText, 18f);

            // Cột Phải: 4 Hàng Nâng Cấp Phụ Tùng (4 Stat Upgrade Rows)
            GameObject rightCard = new GameObject("StatsUpgradeCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rightCard.transform.SetParent(garagePanelRoot.transform, false);
            RectTransform rcRt = rightCard.GetComponent<RectTransform>();
            rcRt.anchoredPosition = new Vector2(235, -10);
            rcRt.sizeDelta = new Vector2(580, 490);
            rightCard.GetComponent<Image>().color = new Color(0.06f, 0.11f, 0.22f, 0.96f);

            CreateTMP(rightCard.transform, "UpgradeHeader", "NÂNG CẤP PHỤ TÙNG CHUYÊN SÂU (TỐI ĐA CẤP 5)", new Vector2(0, 205), new Vector2(540, 36), 20, new Color(0.25f, 0.92f, 1f), font);

            CreateStatUpgradeRow(rightCard.transform, "Row_Engine", 120f, font, out engineLevelText, out engineUpgradeBtn, out engineBtnText);
            CreateStatUpgradeRow(rightCard.transform, "Row_Turbo", 25f, font, out turboLevelText, out turboUpgradeBtn, out turboBtnText);
            CreateStatUpgradeRow(rightCard.transform, "Row_Handling", -70f, font, out handlingLevelText, out handlingUpgradeBtn, out handlingBtnText);
            CreateStatUpgradeRow(rightCard.transform, "Row_Armor", -165f, font, out armorLevelText, out armorUpgradeBtn, out armorBtnText);

            // Nút Đóng Garage
            closeBtn = CreateBtn(garagePanelRoot.transform, "CloseGarageBtn", "ĐÓNG / QUAY LẠI MENU CHÍNH", new Vector2(0, -305), new Vector2(400, 52), new Color(0.80f, 0.22f, 0.22f), font, out _, 18f);
        }

        private static void CreateStatUpgradeRow(Transform parent, string name, float posY, TMP_FontAsset font,
            out TextMeshProUGUI statText, out Button upgradeBtn, out TextMeshProUGUI upgradeBtnText)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            row.transform.SetParent(parent, false);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(0, posY);
            rt.sizeDelta = new Vector2(540, 82);
            row.GetComponent<Image>().color = new Color(0.04f, 0.08f, 0.16f, 0.95f);

            statText = CreateTMP(row.transform, "StatLevelText", "ĐỘNG CƠ (TOP SPEED)\nCẤP 1/5: [*] [ ] [ ] [ ] [ ]", new Vector2(-105, 0), new Vector2(300, 70), 15, Color.white, font, TextAlignmentOptions.Left);
            upgradeBtn = CreateBtn(row.transform, "UpgradeBtn", "NÂNG CẤP (250 COINS)", new Vector2(150, 0), new Vector2(210, 52), new Color(0.16f, 0.62f, 0.90f), font, out upgradeBtnText, 15f);
        }

        private void EnsureBindings()
        {
            if (isInitialized) return;
            EnsureProgressionManager();
            EnsureRuntimeGarageUI();
            isInitialized = true;

            if (prevCarBtn != null) { prevCarBtn.onClick.RemoveAllListeners(); prevCarBtn.onClick.AddListener(() => ChangeCar(-1)); }
            if (nextCarBtn != null) { nextCarBtn.onClick.RemoveAllListeners(); nextCarBtn.onClick.AddListener(() => ChangeCar(1)); }
            if (unlockCarBtn != null) { unlockCarBtn.onClick.RemoveAllListeners(); unlockCarBtn.onClick.AddListener(OnUnlockClicked); }
            if (selectCarBtn != null) { selectCarBtn.onClick.RemoveAllListeners(); selectCarBtn.onClick.AddListener(OnSelectClicked); }
            if (bonusCoinsBtn != null) { bonusCoinsBtn.onClick.RemoveAllListeners(); bonusCoinsBtn.onClick.AddListener(OnBonusCoinsClicked); }

            if (engineUpgradeBtn != null) { engineUpgradeBtn.onClick.RemoveAllListeners(); engineUpgradeBtn.onClick.AddListener(() => UpgradeStat(StatType.Engine)); }
            if (turboUpgradeBtn != null) { turboUpgradeBtn.onClick.RemoveAllListeners(); turboUpgradeBtn.onClick.AddListener(() => UpgradeStat(StatType.Turbo)); }
            if (handlingUpgradeBtn != null) { handlingUpgradeBtn.onClick.RemoveAllListeners(); handlingUpgradeBtn.onClick.AddListener(() => UpgradeStat(StatType.Handling)); }
            if (armorUpgradeBtn != null) { armorUpgradeBtn.onClick.RemoveAllListeners(); armorUpgradeBtn.onClick.AddListener(() => UpgradeStat(StatType.Armor)); }

            if (closeBtn != null) { closeBtn.onClick.RemoveAllListeners(); closeBtn.onClick.AddListener(CloseGarage); }
        }

        public void OpenGarage()
        {
            EnsureProgressionManager();
            EnsureRuntimeGarageUI();
            EnsureBindings();

            if (GameModeSelectUI.Instance != null && GameModeSelectUI.Instance.IsOpen)
            {
                GameModeSelectUI.Instance.CloseModal();
            }

            if (garagePanelRoot != null)
            {
                garagePanelRoot.SetActive(true);
                garagePanelRoot.transform.SetAsLastSibling();
            }

            if (ProgressionManager.Instance != null)
            {
                viewingCarIndex = ProgressionManager.Instance.SelectedCarId;
            }

            RefreshAllUI();
            AudioManager.Instance?.PlayRouletteTick();
        }

        public void CloseGarage()
        {
            if (garagePanelRoot != null) garagePanelRoot.SetActive(false);
            AudioManager.Instance?.PlayRouletteTick();
        }

        private void OnBonusCoinsClicked()
        {
            EnsureProgressionManager();
            if (ProgressionManager.Instance != null)
            {
                ProgressionManager.Instance.AddCoins(2000);
                ProgressionManager.Instance.AddXP(500);
                AudioManager.Instance?.PlayItemFanfare();
                RefreshAllUI();
            }
        }

        private void ChangeCar(int delta)
        {
            int count = Mathf.Max(1, SpriteDatabase.CarCount);
            viewingCarIndex = (viewingCarIndex + delta + count) % count;
            AudioManager.Instance?.PlayRouletteTick();
            RefreshAllUI();
        }

        public void RefreshAllUI()
        {
            EnsureProgressionManager();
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

            if (coinsText != null) coinsText.text = $"TIỀN: {coins:N0} COINS";
            if (levelText != null) levelText.text = $"CẤP ĐỘ: {lvl}";

            int curLvlXP = ProgressionManager.Instance.GetXPForCurrentLevel();
            int nextLvlXP = ProgressionManager.Instance.GetXPForNextLevel();
            int needed = Mathf.Max(1, nextLvlXP - curLvlXP);
            int progress = Mathf.Max(0, xp - curLvlXP);

            if (xpText != null) xpText.text = $"XP: {progress} / {needed}";
            if (xpSlider != null)
            {
                xpSlider.value = Mathf.Clamp01((float)progress / needed);
            }
        }

        private void RefreshCarShowcase()
        {
            if (ProgressionManager.Instance == null) return;

            SpriteDatabase.EnsureLoaded();
            string carName = (viewingCarIndex >= 0 && viewingCarIndex < SpriteDatabase.CarNames.Length)
                ? SpriteDatabase.CarNames[viewingCarIndex] : $"Xe #{viewingCarIndex + 1}";

            if (carNameText != null) carNameText.text = carName.ToUpper();

            if (carDisplayImage != null)
            {
                Sprite sp = SpriteDatabase.GetCarSprite(viewingCarIndex);
                if (sp == null && MainMenuUI.Instance != null)
                {
                    sp = MainMenuUI.Instance.GetCarSpriteByIndex(viewingCarIndex);
                }
                if (sp != null) carDisplayImage.sprite = sp;
            }

            int driverIdx = viewingCarIndex % Mathf.Max(1, SpriteDatabase.AvatarNames.Length);
            if (driverNameText != null)
            {
                driverNameText.text = $"Tài xế: {SpriteDatabase.AvatarNames[driverIdx]}";
            }
            if (driverDisplayImage != null)
            {
                Sprite drv = SpriteDatabase.GetAvatarSprite(driverIdx, DriverMood.Idle);
                if (drv != null) driverDisplayImage.sprite = drv;
            }

            bool isUnlocked = ProgressionManager.Instance.IsCarUnlocked(viewingCarIndex);
            bool isSelected = (viewingCarIndex == ProgressionManager.Instance.SelectedCarId);

            if (lockOverlay != null) lockOverlay.SetActive(!isUnlocked);
            if (unlockCarBtn != null) unlockCarBtn.gameObject.SetActive(!isUnlocked);

            if (!isUnlocked)
            {
                int cost = ProgressionManager.CarUnlockCosts[Mathf.Clamp(viewingCarIndex, 0, ProgressionManager.CarUnlockCosts.Length - 1)];
                int lvlReq = ProgressionManager.CarUnlockLevelReqs[Mathf.Clamp(viewingCarIndex, 0, ProgressionManager.CarUnlockLevelReqs.Length - 1)];
                bool canUnlock = ProgressionManager.Instance.CanUnlockCar(viewingCarIndex, out string reason);

                if (lockReasonText != null)
                {
                    lockReasonText.text = $"[KHÓA] Yêu cầu Cấp {lvlReq} • Giá: {cost:N0} Coins\n<color=#FF8888>{reason}</color>";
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
                if (lockReasonText != null)
                {
                    lockReasonText.text = isSelected
                        ? "<color=#55FF77>[ĐANG SỬ DỤNG] Xe này đang được chọn để thi đấu</color>"
                        : "<color=#88EEFF>[ĐÃ SỞ HỮU] Bấm nút bên dưới để chọn xe này</color>";
                }
                if (selectCarBtn != null)
                {
                    selectCarBtn.gameObject.SetActive(true);
                    selectCarBtn.interactable = !isSelected;
                }
                if (selectCarBtnText != null)
                {
                    selectCarBtnText.text = isSelected ? "ĐANG SỬ DỤNG [V]" : "CHỌN XE NÀY";
                }
            }
        }

        private void RefreshStatUpgrades()
        {
            if (ProgressionManager.Instance == null) return;

            bool isUnlocked = ProgressionManager.Instance.IsCarUnlocked(viewingCarIndex);
            var entry = ProgressionManager.Instance.GetCarUpgrades(viewingCarIndex);

            RefreshSingleStat(StatType.Engine, entry.engineLevel, isUnlocked, engineLevelText, engineUpgradeBtn, engineBtnText, "1. ĐỘNG CƠ - TOP SPEED (+5%/Cấp)");
            RefreshSingleStat(StatType.Turbo, entry.turboLevel, isUnlocked, turboLevelText, turboUpgradeBtn, turboBtnText, "2. TURBO - GIA TỐC & N2O (+6%/Cấp)");
            RefreshSingleStat(StatType.Handling, entry.handlingLevel, isUnlocked, handlingLevelText, handlingUpgradeBtn, handlingBtnText, "3. TAY LÁI - DRIFT & CUA (+5%/Cấp)");
            RefreshSingleStat(StatType.Armor, entry.armorLevel, isUnlocked, armorLevelText, armorUpgradeBtn, armorBtnText, "4. GIÁP GẦM - MÁU HP (+10 HP/Cấp)");
        }

        private void RefreshSingleStat(StatType stat, int lvl, bool carUnlocked, TextMeshProUGUI lvlText, Button btn, TextMeshProUGUI btnText, string label)
        {
            if (lvlText != null)
            {
                string pips = "";
                for (int i = 1; i <= 5; i++)
                {
                    pips += (i <= lvl) ? "[#] " : "[ ] ";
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
                    if (btnText != null) btnText.text = "ĐẠT TỐI ĐA (MAX)";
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
                MainMenuUI.Instance?.SetSelectedCarFromGarage(viewingCarIndex);
                AudioManager.Instance?.PlayItemFanfare();
                RefreshAllUI();
            }
        }

        private void OnSelectClicked()
        {
            if (ProgressionManager.Instance == null) return;
            ProgressionManager.Instance.SelectCar(viewingCarIndex);
            MainMenuUI.Instance?.SetSelectedCarFromGarage(viewingCarIndex);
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

        #region UI Builder Helpers
        private static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize, Color color, TMP_FontAsset font, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = FontStyles.Bold;
            return tmp;
        }

        private static Button CreateBtn(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, TMP_FontAsset font, out TextMeshProUGUI labelTmp, float customFontSize = 16f)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = btnObj.GetComponent<Image>();
            img.color = bgColor;

            Button btn = btnObj.GetComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = bgColor;
            cb.highlightedColor = bgColor * 1.2f;
            cb.pressedColor = bgColor * 0.8f;
            cb.disabledColor = new Color(0.25f, 0.28f, 0.34f, 0.85f);
            btn.colors = cb;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;

            labelTmp = txtObj.GetComponent<TextMeshProUGUI>();
            if (font != null) labelTmp.font = font;
            labelTmp.text = label;
            labelTmp.fontSize = customFontSize;
            labelTmp.color = Color.white;
            labelTmp.alignment = TextAlignmentOptions.Center;
            labelTmp.fontStyle = FontStyles.Bold;

            return btn;
        }
        #endregion
    }
}
