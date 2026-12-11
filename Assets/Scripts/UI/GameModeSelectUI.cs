using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.Audio;
using Worlzz.GameModes;
using Worlzz.SceneManagement;

namespace Worlzz.UI
{
    /// <summary>
    /// Giao diện Lựa chọn Chế độ chơi & Giải Cúp (Game Mode & Cup Selector):
    /// - Tự động kiến tạo uGUI Modal hoàn chỉnh ngay khi khởi chạy nếu chưa có sẵn trong Scene.
    /// - 1. Đua Nhanh (Quick Race - 8 Xe)
    /// - 2. Giải Đấu Cúp (Grand Prix Championship - Cúp Nấm, Cúp Hoa, Cúp Sao)
    /// - 3. Đua Tính Giờ (Time Trial Solo Record & Ghost Car)
    /// - 4. Đấu Trường Sinh Tử (Battle Arena Deathmatch)
    /// - 5. Xưởng Nâng Cấp Xe (Garage & Tuning Shop)
    /// </summary>
    public class GameModeSelectUI : MonoBehaviour
    {
        private static GameModeSelectUI instance;
        public static GameModeSelectUI Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<GameModeSelectUI>();
                }
                return instance;
            }
            private set => instance = value;
        }

        [Header("Root Panel")]
        [SerializeField] private GameObject modeSelectModalRoot;

        [Header("Mode Buttons")]
        [SerializeField] private Button quickRaceBtn;
        [SerializeField] private Button championshipBtn;
        [SerializeField] private Button timeTrialBtn;
        [SerializeField] private Button battleArenaBtn;
        [SerializeField] private Button garageBtn;
        [SerializeField] private Button closeBtn;

        [Header("Cup Selector Sub-Panel")]
        [SerializeField] private GameObject cupSubPanel;
        [SerializeField] private Button mushroomCupBtn;
        [SerializeField] private Button flowerCupBtn;
        [SerializeField] private Button starCupBtn;
        [SerializeField] private Button closeCupSubBtn;

        private bool isBound = false;

        public bool IsOpen => modeSelectModalRoot != null && modeSelectModalRoot.activeSelf;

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
            EnsureRuntimeModalUI();
            EnsureBindings();
            if (modeSelectModalRoot != null) modeSelectModalRoot.SetActive(false);
            if (cupSubPanel != null) cupSubPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void EnsureRuntimeModalUI()
        {
            if (modeSelectModalRoot == null)
            {
                Transform existing = transform.Find("ModeSelectModal");
                if (existing != null) modeSelectModalRoot = existing.gameObject;
            }

            if (modeSelectModalRoot != null) return;

            TMP_FontAsset font = ModernUITheme.ResolveFont(transform);

            // Root Modal Panel + Full-Screen Scrim Backdrop
            modeSelectModalRoot = new GameObject("ModeSelectModal", typeof(RectTransform));
            modeSelectModalRoot.transform.SetParent(transform, false);
            RectTransform rt = modeSelectModalRoot.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1140, 700);
            ModernUITheme.CreateFullScreenScrim(modeSelectModalRoot.transform, "ScrimBackdrop", 0.90f)
                .GetComponent<RectTransform>().sizeDelta = new Vector2(5000, 5000);

            GameObject frame = new GameObject("DialogFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frame.transform.SetParent(modeSelectModalRoot.transform, false);
            RectTransform frt = frame.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            ModernUITheme.ApplyGlassCard(frame, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentOrange.r, ModernUITheme.AccentOrange.g, ModernUITheme.AccentOrange.b, 0.58f), false, true);

            // Header Title + Close Icon Button
            ModernUITheme.CreateTMP(modeSelectModalRoot.transform, "ModalTitle", "CHỌN CHẾ ĐỘ THI ĐẤU & GIẢI CÚP",
                new Vector2(-45, 302), new Vector2(920, 44), 26, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateTMP(modeSelectModalRoot.transform, "ModalSub", "Lựa chọn thể thức đua để chinh phục 10 bản đồ và nhận tiền thưởng nâng cấp xe",
                new Vector2(-45, 268), new Vector2(920, 26), 15, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            ModernUITheme.CreateAccentDivider(modeSelectModalRoot.transform, "HeaderDiv", new Vector2(0, 242), new Vector2(1060, 2), ModernUITheme.BorderSubtle);

            closeBtn = ModernUITheme.CreateIconCloseButton(modeSelectModalRoot.transform, "CloseModeModalBtn", new Vector2(525, 304), 40f);

            // Cột trái: 5 Chế độ chính dạng Modern Glass Cards có Accent Stripe
            quickRaceBtn = ModernUITheme.CreateModernButton(modeSelectModalRoot.transform, "Mode_QuickRaceBtn",
                "1. ĐUA NHANH VỚI AI BOTS (QUICK RACE)", new Vector2(-245, 170), new Vector2(540, 74),
                ModernUITheme.AccentEmerald, font, 17f, true, false,
                "Đua 8 tay đua tức thì trên đường đua đã chọn", true);

            championshipBtn = ModernUITheme.CreateModernButton(modeSelectModalRoot.transform, "Mode_ChampionshipBtn",
                "2. GIẢI ĐẤU CÚP MÙA GIẢI (GRAND PRIX)", new Vector2(-245, 84), new Vector2(540, 74),
                ModernUITheme.AccentOrange, font, 17f, false, false,
                "Đua liên hoàn nhiều chặng tính điểm tổng sắp >>", true);

            timeTrialBtn = ModernUITheme.CreateModernButton(modeSelectModalRoot.transform, "Mode_TimeTrialBtn",
                "3. ĐUA TÍNH GIỜ SĂN KỶ LỤC (TIME TRIAL)", new Vector2(-245, -2), new Vector2(540, 74),
                ModernUITheme.AccentCyan, font, 17f, false, false,
                "Chạy đơn cùng xe bóng ma (Ghost) phá kỷ lục thời gian", true);

            battleArenaBtn = ModernUITheme.CreateModernButton(modeSelectModalRoot.transform, "Mode_BattleArenaBtn",
                "4. ĐẤU TRƯỜNG SINH TỬ (BATTLE ARENA)", new Vector2(-245, -88), new Vector2(540, 74),
                ModernUITheme.AccentCoral, font, 17f, false, false,
                "Đấu trường sinh tồn 3 mạng • Bắn tên lửa hạ gục đối thủ", true);

            garageBtn = ModernUITheme.CreateModernButton(modeSelectModalRoot.transform, "Mode_GarageBtn",
                "5. XƯỞNG ĐỘ XE & NÂNG CẤP PHỤ TÙNG", new Vector2(-245, -174), new Vector2(540, 74),
                ModernUITheme.AccentPurple, font, 17f, false, false,
                "Mở khóa siêu xe & nâng cấp Động cơ, Turbo, Tay lái, Giáp", true);

            // Cột phải: Bảng chọn 3 Giải Cúp (Grand Prix Cups)
            cupSubPanel = new GameObject("CupSubPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cupSubPanel.transform.SetParent(modeSelectModalRoot.transform, false);
            RectTransform cupRt = cupSubPanel.GetComponent<RectTransform>();
            cupRt.anchoredPosition = new Vector2(280, -2);
            cupRt.sizeDelta = new Vector2(485, 420);
            ModernUITheme.ApplyGlassCard(cupSubPanel, ModernUITheme.GlassRowBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.45f), false, true);

            ModernUITheme.CreatePillBadge(cupSubPanel.transform, "CupTag", "CHAMPIONSHIP CUPS", new Vector2(0, 174), new Vector2(220, 28),
                ModernUITheme.AccentGold, ModernUITheme.AccentGold, font, out _, 12f);
            ModernUITheme.CreateTMP(cupSubPanel.transform, "CupHeader", "CHỌN GIẢI ĐẤU CÚP (GRAND PRIX)", new Vector2(0, 138), new Vector2(440, 34), 19, ModernUITheme.AccentGold, font);
            ModernUITheme.CreateTMP(cupSubPanel.transform, "CupDesc", "Tính điểm theo chặng (15 - 12 - 10 - 8...) • Thưởng tới +1,500 Coins!",
                new Vector2(0, 102), new Vector2(440, 32), 13, ModernUITheme.TextSecondary, font, TextAlignmentOptions.Center, FontStyles.Normal);

            mushroomCupBtn = ModernUITheme.CreateModernButton(cupSubPanel.transform, "Cup_MushroomBtn",
                "GIẢI CÚP KHỞI ĐỘNG (BRONZE CUP • 3 MAP)", new Vector2(0, 26), new Vector2(440, 80),
                ModernUITheme.AccentEmerald, font, 15f, false, false,
                "City Circuit  •  Sunset Bay  •  Neon Express", true);

            flowerCupBtn = ModernUITheme.CreateModernButton(cupSubPanel.transform, "Cup_FlowerBtn",
                "GIẢI CÚP THỬ THÁCH (SILVER CUP • 3 MAP)", new Vector2(0, -68), new Vector2(440, 80),
                ModernUITheme.AccentOrange, font, 15f, false, false,
                "Industrial Plant  •  Desert Canyon  •  Arctic Glacier", true);

            starCupBtn = ModernUITheme.CreateModernButton(cupSubPanel.transform, "Cup_StarBtn",
                "GIẢI CÚP VÔ ĐỊCH (GOLD CUP • 3 MAP)", new Vector2(0, -162), new Vector2(440, 80),
                ModernUITheme.AccentPurple, font, 15f, false, false,
                "Grand Prix Speedway  •  Cyber Highway  •  Volcano Ring", true);

            ModernUITheme.CreateModernButton(modeSelectModalRoot.transform, "BackMenuFooterBtn",
                "QUAY LẠI MENU CHÍNH", new Vector2(0, -284), new Vector2(360, 50),
                ModernUITheme.AccentCoral, font, 16f)
                .onClick.AddListener(CloseModal);
        }

        private void EnsureBindings()
        {
            if (isBound) return;
            EnsureRuntimeModalUI();
            isBound = true;

            if (quickRaceBtn != null) { quickRaceBtn.onClick.RemoveAllListeners(); quickRaceBtn.onClick.AddListener(OnQuickRace); }
            if (championshipBtn != null) { championshipBtn.onClick.RemoveAllListeners(); championshipBtn.onClick.AddListener(OnChampionship); }
            if (timeTrialBtn != null) { timeTrialBtn.onClick.RemoveAllListeners(); timeTrialBtn.onClick.AddListener(OnTimeTrial); }
            if (battleArenaBtn != null) { battleArenaBtn.onClick.RemoveAllListeners(); battleArenaBtn.onClick.AddListener(OnBattleArena); }
            if (garageBtn != null) { garageBtn.onClick.RemoveAllListeners(); garageBtn.onClick.AddListener(OnGarage); }
            if (closeBtn != null) { closeBtn.onClick.RemoveAllListeners(); closeBtn.onClick.AddListener(CloseModal); }

            if (mushroomCupBtn != null) { mushroomCupBtn.onClick.RemoveAllListeners(); mushroomCupBtn.onClick.AddListener(() => StartCup(CupType.MushroomCup)); }
            if (flowerCupBtn != null) { flowerCupBtn.onClick.RemoveAllListeners(); flowerCupBtn.onClick.AddListener(() => StartCup(CupType.FlowerCup)); }
            if (starCupBtn != null) { starCupBtn.onClick.RemoveAllListeners(); starCupBtn.onClick.AddListener(() => StartCup(CupType.StarCup)); }
            if (closeCupSubBtn != null) { closeCupSubBtn.onClick.RemoveAllListeners(); closeCupSubBtn.onClick.AddListener(() => { if (cupSubPanel != null) cupSubPanel.SetActive(false); }); }
        }

        public void OpenModal()
        {
            EnsureRuntimeModalUI();
            EnsureBindings();

            if (GarageUI.Instance != null && GarageUI.Instance.IsOpen)
            {
                GarageUI.Instance.CloseGarage();
            }

            if (modeSelectModalRoot != null)
            {
                modeSelectModalRoot.SetActive(true);
                modeSelectModalRoot.transform.SetAsLastSibling();
            }
            if (cupSubPanel != null)
            {
                cupSubPanel.SetActive(true);
            }
            AudioManager.Instance?.PlayRouletteTick();
        }

        public void CloseModal()
        {
            if (modeSelectModalRoot != null) modeSelectModalRoot.SetActive(false);
            AudioManager.Instance?.PlayRouletteTick();
        }

        private void OnQuickRace()
        {
            CloseModal();
            MainMenuUI.Instance?.OnQuickRaceClicked();
        }

        private void OnChampionship()
        {
            if (cupSubPanel != null)
            {
                cupSubPanel.SetActive(true);
                AudioManager.Instance?.PlayRouletteTick();
            }
            else
            {
                StartCup(CupType.MushroomCup);
            }
        }

        private void StartCup(CupType cup)
        {
            CloseModal();
            BattleArenaManager.Instance?.StopArena();
            TimeTrialManager.Instance?.EndTimeTrial();
            if (ChampionshipManager.Instance == null && MainMenuUI.Instance != null)
            {
                MainMenuUI.Instance.gameObject.AddComponent<ChampionshipManager>();
            }

            if (ChampionshipManager.Instance != null)
            {
                ChampionshipManager.Instance.StartChampionship(cup);
                return;
            }

            MainMenuUI.Instance?.OnQuickRaceClicked();
        }

        private void OnTimeTrial()
        {
            CloseModal();
            BattleArenaManager.Instance?.StopArena();
            ChampionshipManager.Instance?.AbandonChampionship();
            if (TimeTrialManager.Instance == null && MainMenuUI.Instance != null)
            {
                MainMenuUI.Instance.gameObject.AddComponent<TimeTrialManager>();
            }

            var activeMeta = TrackDatabase.GetTrackById(TrackDatabase.ActiveTrackId);
            if (TimeTrialManager.Instance != null)
            {
                TimeTrialManager.Instance.StartTimeTrial(activeMeta.trackId);
            }

            if (MainMenuUI.Instance != null)
            {
                MainMenuUI.Instance.StartCustomModeMatch(activeMeta.targetSceneName, false);
            }
        }

        private void OnBattleArena()
        {
            CloseModal();
            TimeTrialManager.Instance?.EndTimeTrial();
            ChampionshipManager.Instance?.AbandonChampionship();
            if (BattleArenaManager.Instance == null && MainMenuUI.Instance != null)
            {
                MainMenuUI.Instance.gameObject.AddComponent<BattleArenaManager>();
            }

            if (BattleArenaManager.Instance != null)
            {
                BattleArenaManager.Instance.StartArenaMatch();
            }

            TrackDatabase.ActiveTrackId = "arena_01_colosseum";
            var arenaMeta = TrackDatabase.GetTrackById("arena_01_colosseum");
            if (MainMenuUI.Instance != null)
            {
                MainMenuUI.Instance.StartCustomModeMatch(arenaMeta.targetSceneName, true);
            }
        }

        private void OnGarage()
        {
            CloseModal();
            if (GarageUI.Instance != null)
            {
                GarageUI.Instance.OpenGarage();
            }
        }

    }
}
