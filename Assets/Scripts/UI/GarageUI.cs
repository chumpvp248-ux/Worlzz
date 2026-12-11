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

        private Button prevUnderglowBtn;
        private Button nextUnderglowBtn;
        private Image underglowSwatchImg;
        private TextMeshProUGUI underglowLabelText;
        private TextMeshProUGUI careerStatsText;
        private Image spotlightImg;

        private readonly Image[][] statPipImages = new Image[4][];
        private static readonly Color[] StatAccentColors = new Color[]
        {
            new Color(0.12f, 0.86f, 1.00f, 1f), // Engine: Cyan
            new Color(1.00f, 0.52f, 0.14f, 1f), // Turbo: Orange
            new Color(0.16f, 0.86f, 0.48f, 1f), // Handling: Emerald
            new Color(1.00f, 0.80f, 0.18f, 1f)  // Armor: Gold
        };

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

            TMP_FontAsset font = ModernUITheme.ResolveFont(transform);

            garagePanelRoot = new GameObject("GarageModal", typeof(RectTransform));
            garagePanelRoot.transform.SetParent(transform, false);
            RectTransform rt = garagePanelRoot.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1240, 750);
            ModernUITheme.CreateFullScreenScrim(garagePanelRoot.transform, "ScrimBackdrop", 0.90f)
                .GetComponent<RectTransform>().sizeDelta = new Vector2(5000, 5000);

            GameObject frame = new GameObject("DialogFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frame.transform.SetParent(garagePanelRoot.transform, false);
            RectTransform frt = frame.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            ModernUITheme.ApplyGlassCard(frame, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.58f), false, true);

            // Header Title & Top Economy Strip (gọn gàng 1 hàng trên đỉnh, tuyệt đối không chồng chéo)
            ModernUITheme.CreateTMP(garagePanelRoot.transform, "GarageTitle", "XƯỞNG ĐỘ XE & NÂNG CẤP PHỤ TÙNG",
                new Vector2(-315, 324), new Vector2(530, 44), 24, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);

            ModernUITheme.CreatePillBadge(garagePanelRoot.transform, "CoinsPill", "1,500 COINS", new Vector2(70, 324), new Vector2(210, 40),
                ModernUITheme.AccentGold, ModernUITheme.AccentGold, font, out coinsText, 17f);
            coinsText.gameObject.name = "CoinsText";

            GameObject lvlPill = new GameObject("LevelXPPill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            lvlPill.transform.SetParent(garagePanelRoot.transform, false);
            lvlPill.GetComponent<RectTransform>().anchoredPosition = new Vector2(300, 324);
            lvlPill.GetComponent<RectTransform>().sizeDelta = new Vector2(220, 44);
            ModernUITheme.ApplyGlassCard(lvlPill, ModernUITheme.GlassInputBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.55f), true, false);
            levelText = ModernUITheme.CreateTMP(lvlPill.transform, "LevelText", "CẤP 1", new Vector2(-58, 7), new Vector2(90, 22), 14, ModernUITheme.AccentCyan, font, TextAlignmentOptions.MidlineLeft);
            xpText = ModernUITheme.CreateTMP(lvlPill.transform, "XPText", "0 / 100 XP", new Vector2(40, 7), new Vector2(118, 22), 12, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineRight);
            xpSlider = ModernUITheme.CreateModernSlider(lvlPill.transform, "XPSlider", new Vector2(0, -10), new Vector2(190, 10), ModernUITheme.AccentCyan, false);
            xpSlider.interactable = false;

            bonusCoinsBtn = ModernUITheme.CreateModernButton(garagePanelRoot.transform, "BonusCoinsBtn", "+2,000 COINS",
                new Vector2(488, 324), new Vector2(138, 40), ModernUITheme.AccentEmerald, font, 13f, true, true);

            closeBtn = ModernUITheme.CreateIconCloseButton(garagePanelRoot.transform, "CloseGarageBtn", new Vector2(584, 336), 38f);

            ModernUITheme.CreateAccentDivider(garagePanelRoot.transform, "HeaderDiv", new Vector2(0, 286), new Vector2(1160, 2), ModernUITheme.BorderSubtle);

            // Cột Trái: Khung Trưng bày Xe (Car Showcase Card)
            GameObject leftCard = new GameObject("CarShowcaseCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            leftCard.transform.SetParent(garagePanelRoot.transform, false);
            RectTransform lcRt = leftCard.GetComponent<RectTransform>();
            lcRt.anchoredPosition = new Vector2(-335, -18);
            lcRt.sizeDelta = new Vector2(485, 535);
            ModernUITheme.ApplyGlassCard(leftCard, ModernUITheme.GlassCardBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.45f), false, true);

            carNameText = ModernUITheme.CreateTMP(leftCard.transform, "CarNameText", "RED TURBO", new Vector2(0, 215), new Vector2(430, 42), 28, ModernUITheme.AccentGold, font);
            driverNameText = ModernUITheme.CreateTMP(leftCard.transform, "DriverNameText", "Tài xế: Lemon", new Vector2(0, 178), new Vector2(430, 26), 16, ModernUITheme.AccentCyan, font, TextAlignmentOptions.Center, FontStyles.Normal);

            // Spotlight stage bên trong Left Card
            GameObject stageBox = new GameObject("GarageStage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            stageBox.transform.SetParent(leftCard.transform, false);
            stageBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 38);
            stageBox.GetComponent<RectTransform>().sizeDelta = new Vector2(430, 220);
            ModernUITheme.ApplyGlassCard(stageBox, new Color(0.035f, 0.055f, 0.115f, 0.92f), ModernUITheme.BorderSubtle, false, false);

            GameObject spotObj = new GameObject("Spotlight", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            spotObj.transform.SetParent(stageBox.transform, false);
            spotObj.GetComponent<RectTransform>().sizeDelta = new Vector2(230, 200);
            Image spotImg = spotObj.GetComponent<Image>();
            spotImg.sprite = ModernUITheme.SoftGlowSprite;
            spotImg.color = new Color(0.12f, 0.86f, 1f, 0.25f);
            spotImg.raycastTarget = false;
            spotlightImg = spotImg;

            GameObject carImgObj = new GameObject("CarDisplayImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            carImgObj.transform.SetParent(stageBox.transform, false);
            RectTransform ciRt = carImgObj.GetComponent<RectTransform>();
            ciRt.anchoredPosition = Vector2.zero;
            ciRt.sizeDelta = new Vector2(150, 150);
            carDisplayImage = carImgObj.GetComponent<Image>();
            carDisplayImage.preserveAspect = true;

            // Avatar góc trái stage
            GameObject drvBadge = new GameObject("DriverBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            drvBadge.transform.SetParent(stageBox.transform, false);
            drvBadge.GetComponent<RectTransform>().anchoredPosition = new Vector2(-160, 62);
            drvBadge.GetComponent<RectTransform>().sizeDelta = new Vector2(68, 68);
            ModernUITheme.ApplyGlassCard(drvBadge, ModernUITheme.GlassCardBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.5f), false, false);
            GameObject drvImgObj = new GameObject("DriverAvatar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            drvImgObj.transform.SetParent(drvBadge.transform, false);
            drvImgObj.GetComponent<RectTransform>().sizeDelta = new Vector2(52, 52);
            driverDisplayImage = drvImgObj.GetComponent<Image>();
            driverDisplayImage.preserveAspect = true;

            prevCarBtn = ModernUITheme.CreateModernButton(stageBox.transform, "PrevCarBtn", "<", new Vector2(-175, -18), new Vector2(52, 52), ModernUITheme.AccentCyan, font, 22f, false, true);
            nextCarBtn = ModernUITheme.CreateModernButton(stageBox.transform, "NextCarBtn", ">", new Vector2(175, -18), new Vector2(52, 52), ModernUITheme.AccentCyan, font, 22f, false, true);

            lockReasonText = ModernUITheme.CreateTMP(leftCard.transform, "LockReasonText", "ĐÃ MỞ KHÓA • SẴN SÀNG THI ĐẤU", new Vector2(0, -98), new Vector2(430, 42), 14, ModernUITheme.TextSecondary, font, TextAlignmentOptions.Center, FontStyles.Normal);

            // Neon Underglow Selector Bar
            GameObject glowRow = new GameObject("UnderglowBar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            glowRow.transform.SetParent(leftCard.transform, false);
            RectTransform glowRt = glowRow.GetComponent<RectTransform>();
            glowRt.anchoredPosition = new Vector2(0, -148);
            glowRt.sizeDelta = new Vector2(420, 42);
            ModernUITheme.ApplyGlassCard(glowRow, ModernUITheme.GlassInputBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.35f), true, false);

            prevUnderglowBtn = ModernUITheme.CreateModernButton(glowRow.transform, "PrevUnderglowBtn", "<", new Vector2(-178, 0), new Vector2(40, 34), ModernUITheme.AccentCyan, font, 16f, false, true);
            nextUnderglowBtn = ModernUITheme.CreateModernButton(glowRow.transform, "NextUnderglowBtn", ">", new Vector2(178, 0), new Vector2(40, 34), ModernUITheme.AccentCyan, font, 16f, false, true);

            GameObject swObj = new GameObject("UnderglowSwatch", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            swObj.transform.SetParent(glowRow.transform, false);
            swObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(-130, 0);
            swObj.GetComponent<RectTransform>().sizeDelta = new Vector2(18, 18);
            underglowSwatchImg = swObj.GetComponent<Image>();
            underglowSwatchImg.sprite = ModernUITheme.CircleSprite;

            underglowLabelText = ModernUITheme.CreateTMP(glowRow.transform, "UnderglowLabel", "ĐÈN GẦM: NEON CYAN", new Vector2(14, 0), new Vector2(265, 32), 14, Color.white, font, TextAlignmentOptions.MidlineLeft);

            unlockCarBtn = ModernUITheme.CreateModernButton(leftCard.transform, "UnlockCarBtn", "MỞ KHÓA XE", new Vector2(0, -206), new Vector2(390, 50), ModernUITheme.AccentOrange, font, 17f, true);
            unlockCarBtnText = unlockCarBtn.transform.Find("Text")?.GetComponent<TextMeshProUGUI>();
            selectCarBtn = ModernUITheme.CreateModernButton(leftCard.transform, "SelectCarBtn", "CHỌN XE NÀY", new Vector2(0, -206), new Vector2(390, 50), ModernUITheme.AccentEmerald, font, 17f, true);
            selectCarBtnText = selectCarBtn.transform.Find("Text")?.GetComponent<TextMeshProUGUI>();

            // Cột Phải: 4 Hàng Nâng Cấp Phụ Tùng với Progress Bar Segment hiện đại
            GameObject rightCard = new GameObject("StatsUpgradeCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rightCard.transform.SetParent(garagePanelRoot.transform, false);
            RectTransform rcRt = rightCard.GetComponent<RectTransform>();
            rcRt.anchoredPosition = new Vector2(260, -18);
            rcRt.sizeDelta = new Vector2(640, 535);
            ModernUITheme.ApplyGlassCard(rightCard, ModernUITheme.GlassCardBg, ModernUITheme.BorderSubtle, false, true);

            ModernUITheme.CreateTMP(rightCard.transform, "UpgradeHeader", "NÂNG CẤP PHỤ TÙNG CHUYÊN SÂU (TỐI ĐA CẤP 5)", new Vector2(0, 226), new Vector2(590, 34), 19, ModernUITheme.AccentCyan, font);

            CreateStatUpgradeRow(rightCard.transform, "Row_Engine", 142f, StatAccentColors[0], font, out engineLevelText, out engineUpgradeBtn, out engineBtnText, out statPipImages[0]);
            CreateStatUpgradeRow(rightCard.transform, "Row_Turbo", 38f, StatAccentColors[1], font, out turboLevelText, out turboUpgradeBtn, out turboBtnText, out statPipImages[1]);
            CreateStatUpgradeRow(rightCard.transform, "Row_Handling", -66f, StatAccentColors[2], font, out handlingLevelText, out handlingUpgradeBtn, out handlingBtnText, out statPipImages[2]);
            CreateStatUpgradeRow(rightCard.transform, "Row_Armor", -170f, StatAccentColors[3], font, out armorLevelText, out armorUpgradeBtn, out armorBtnText, out statPipImages[3]);

            // Footer Stats Pill + Close Button
            ModernUITheme.CreatePillBadge(garagePanelRoot.transform, "CareerStatsPill", "THẮNG: 0 • HẠ GỤC: 0 • THÀNH TỰU: 0/6",
                new Vector2(-215, -326), new Vector2(690, 44), ModernUITheme.GlassInputBg, ModernUITheme.AccentCyan, font, out careerStatsText, 14f);

            ModernUITheme.CreateModernButton(garagePanelRoot.transform, "BackMenuGarageBtn", "ĐÓNG / QUAY LẠI MENU CHÍNH", new Vector2(345, -326), new Vector2(370, 48), ModernUITheme.AccentCoral, font, 16f)
                .onClick.AddListener(CloseGarage);
        }

        private static void CreateStatUpgradeRow(Transform parent, string name, float posY, Color accentColor, TMP_FontAsset font,
            out TextMeshProUGUI statText, out Button upgradeBtn, out TextMeshProUGUI upgradeBtnText, out Image[] pipImages)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            row.transform.SetParent(parent, false);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(0, posY);
            rt.sizeDelta = new Vector2(596, 92);
            ModernUITheme.ApplyGlassCard(row, ModernUITheme.GlassRowBg, new Color(accentColor.r, accentColor.g, accentColor.b, 0.42f), false, false);

            // Left Color Accent Bar
            GameObject stripe = new GameObject("Stripe", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            stripe.transform.SetParent(row.transform, false);
            RectTransform srt = stripe.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0.18f);
            srt.anchorMax = new Vector2(0f, 0.82f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(10f, 0f);
            srt.sizeDelta = new Vector2(5f, 0f);
            Image stImg = stripe.GetComponent<Image>();
            stImg.sprite = ModernUITheme.PillSprite;
            stImg.type = Image.Type.Sliced;
            stImg.color = accentColor;

            statText = ModernUITheme.CreateTMP(row.transform, "StatLevelText", "1. ĐỘNG CƠ • TOP SPEED (+5%/Cấp)", new Vector2(-100, 18), new Vector2(335, 34), 15, Color.white, font, TextAlignmentOptions.MidlineLeft);

            // 5 Segmented Pill Level Bars (thay thế hoàn toàn ASCII [ ][ ] thô)
            pipImages = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                GameObject pipObj = new GameObject($"LevelPip_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                pipObj.transform.SetParent(row.transform, false);
                RectTransform prt = pipObj.GetComponent<RectTransform>();
                prt.anchoredPosition = new Vector2(-240f + i * 56f, -18f);
                prt.sizeDelta = new Vector2(48f, 12f);
                Image pImg = pipObj.GetComponent<Image>();
                pImg.sprite = ModernUITheme.PillSprite;
                pImg.type = Image.Type.Sliced;
                pImg.color = new Color(0.14f, 0.18f, 0.28f, 0.85f);
                pipImages[i] = pImg;
            }

            upgradeBtn = ModernUITheme.CreateModernButton(row.transform, "UpgradeBtn", "NÂNG CẤP (150 COINS)", new Vector2(182, 0), new Vector2(204, 54), accentColor, font, 14f, true);
            upgradeBtnText = upgradeBtn.transform.Find("Text")?.GetComponent<TextMeshProUGUI>();
        }

        private void EnsureBindings()
        {
            if (isInitialized) return;
            EnsureProgressionManager();
            EnsureRuntimeGarageUI();
            isInitialized = true;

            if (prevCarBtn != null) { prevCarBtn.onClick.RemoveAllListeners(); prevCarBtn.onClick.AddListener(() => ChangeCar(-1)); }
            if (nextCarBtn != null) { nextCarBtn.onClick.RemoveAllListeners(); nextCarBtn.onClick.AddListener(() => ChangeCar(1)); }
            if (prevUnderglowBtn != null) { prevUnderglowBtn.onClick.RemoveAllListeners(); prevUnderglowBtn.onClick.AddListener(() => ChangeUnderglow(-1)); }
            if (nextUnderglowBtn != null) { nextUnderglowBtn.onClick.RemoveAllListeners(); nextUnderglowBtn.onClick.AddListener(() => ChangeUnderglow(1)); }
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

        private void ChangeUnderglow(int delta)
        {
            EnsureProgressionManager();
            if (ProgressionManager.Instance == null) return;
            ProgressionManager.Instance.SetUnderglow(ProgressionManager.Instance.SelectedUnderglowId + delta);
            AudioManager.Instance?.PlayRouletteTick();
            RefreshCarShowcase();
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

            if (coinsText != null) coinsText.text = $"{coins:N0} COINS";
            if (levelText != null) levelText.text = $"CẤP {lvl}";

            int curLvlXP = ProgressionManager.Instance.GetXPForCurrentLevel();
            int nextLvlXP = ProgressionManager.Instance.GetXPForNextLevel();
            int needed = Mathf.Max(1, nextLvlXP - curLvlXP);
            int progress = Mathf.Max(0, xp - curLvlXP);

            if (xpText != null) xpText.text = $"{progress} / {needed} XP";
            if (xpSlider != null)
            {
                xpSlider.value = Mathf.Clamp01((float)progress / needed);
            }

            if (careerStatsText != null)
            {
                int achCount = ProgressionManager.Instance.UnlockedAchievements != null ? ProgressionManager.Instance.UnlockedAchievements.Count : 0;
                int achMax = ProgressionManager.CareerMilestones.Length;
                careerStatsText.text = $"THẮNG: {ProgressionManager.Instance.TotalWins}  •  HẠ GỤC: {ProgressionManager.Instance.TotalKills}  •  THÀNH TỰU: {achCount}/{achMax}";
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
                    selectCarBtnText.text = isSelected ? "ĐANG SỬ DỤNG" : "CHỌN XE NÀY";
                }
            }

            int glowId = ProgressionManager.Instance.SelectedUnderglowId;
            glowId = Mathf.Clamp(glowId, 0, ProgressionManager.UnderglowNames.Length - 1);
            Color glowCol = ProgressionManager.UnderglowColors[glowId];
            if (underglowLabelText != null)
            {
                underglowLabelText.text = $"ĐÈN GẦM: {ProgressionManager.UnderglowNames[glowId]}";
            }
            if (underglowSwatchImg != null)
            {
                underglowSwatchImg.color = glowId == 0 ? new Color(0.25f, 0.30f, 0.40f, 0.7f) : new Color(glowCol.r, glowCol.g, glowCol.b, 1f);
            }
            if (spotlightImg != null)
            {
                spotlightImg.color = glowId == 0
                    ? new Color(0.12f, 0.86f, 1f, 0.25f)
                    : new Color(glowCol.r, glowCol.g, glowCol.b, 0.42f);
            }
        }

        private void RefreshStatUpgrades()
        {
            if (ProgressionManager.Instance == null) return;

            bool isUnlocked = ProgressionManager.Instance.IsCarUnlocked(viewingCarIndex);
            var entry = ProgressionManager.Instance.GetCarUpgrades(viewingCarIndex);

            RefreshSingleStat(StatType.Engine, entry.engineLevel, isUnlocked, engineLevelText, engineUpgradeBtn, engineBtnText, "1. ĐỘNG CƠ • TOP SPEED (+5%/Cấp)", 0);
            RefreshSingleStat(StatType.Turbo, entry.turboLevel, isUnlocked, turboLevelText, turboUpgradeBtn, turboBtnText, "2. TURBO • GIA TỐC & N2O (+6%/Cấp)", 1);
            RefreshSingleStat(StatType.Handling, entry.handlingLevel, isUnlocked, handlingLevelText, handlingUpgradeBtn, handlingBtnText, "3. TAY LÁI • DRIFT & CUA (+5%/Cấp)", 2);
            RefreshSingleStat(StatType.Armor, entry.armorLevel, isUnlocked, armorLevelText, armorUpgradeBtn, armorBtnText, "4. GIÁP GẦM • MÁU (+10 HP/Cấp)", 3);
        }

        private void RefreshSingleStat(StatType stat, int lvl, bool carUnlocked, TextMeshProUGUI lvlText, Button btn, TextMeshProUGUI btnText, string label, int rowIndex)
        {
            if (lvlText != null)
            {
                lvlText.text = $"{label}  <color=#FFD700>[Cấp {lvl}/5]</color>";
            }

            if (rowIndex >= 0 && rowIndex < statPipImages.Length && statPipImages[rowIndex] != null)
            {
                Color activeCol = StatAccentColors[rowIndex];
                Color emptyCol = new Color(0.14f, 0.18f, 0.28f, 0.85f);
                Image[] pips = statPipImages[rowIndex];
                for (int i = 0; i < pips.Length; i++)
                {
                    if (pips[i] != null)
                    {
                        pips[i].color = (i < lvl) ? activeCol : emptyCol;
                    }
                }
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

    }
}
