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

            TMP_FontAsset font = GetComponentInChildren<TextMeshProUGUI>(true)?.font;

            // Root Modal Panel
            modeSelectModalRoot = new GameObject("ModeSelectModal", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            modeSelectModalRoot.transform.SetParent(transform, false);
            RectTransform rt = modeSelectModalRoot.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1060, 680);
            modeSelectModalRoot.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.14f, 0.98f);

            // Viền sáng phía trên
            GameObject topBorder = new GameObject("TopAccent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            topBorder.transform.SetParent(modeSelectModalRoot.transform, false);
            RectTransform tbRt = topBorder.GetComponent<RectTransform>();
            tbRt.anchoredPosition = new Vector2(0, 336);
            tbRt.sizeDelta = new Vector2(1060, 6);
            topBorder.GetComponent<Image>().color = new Color(1f, 0.65f, 0.12f, 1f);

            CreateTMP(modeSelectModalRoot.transform, "ModalTitle", "CHỌN CHẾ ĐỘ THI ĐẤU & GIẢI CÚP (GAME MODES)", new Vector2(0, 290), new Vector2(960, 48), 28, new Color(1f, 0.85f, 0.2f), font);
            CreateTMP(modeSelectModalRoot.transform, "ModalSub", "Lựa chọn thể thức đua để chinh phục 10 bản đồ và nhận tiền thưởng nâng cấp xe", new Vector2(0, 250), new Vector2(960, 30), 16, new Color(0.55f, 0.88f, 1f), font);

            // Cột trái: 5 Chế độ chính
            quickRaceBtn = CreateBtn(modeSelectModalRoot.transform, "Mode_QuickRaceBtn", "1. ĐUA NHANH VỚI AI BOTS (QUICK RACE - 8 XE)", new Vector2(-235, 165), new Vector2(490, 58), new Color(0.16f, 0.68f, 0.38f), font);
            championshipBtn = CreateBtn(modeSelectModalRoot.transform, "Mode_ChampionshipBtn", "2. GIẢI ĐẤU CÚP MÙA GIẢI (CHAMPIONSHIP CUPS) >>", new Vector2(-235, 92), new Vector2(490, 58), new Color(0.92f, 0.52f, 0.10f), font);
            timeTrialBtn = CreateBtn(modeSelectModalRoot.transform, "Mode_TimeTrialBtn", "3. ĐUA TÍNH GIỜ SĂN KỶ LỤC (TIME TRIAL & GHOST)", new Vector2(-235, 19), new Vector2(490, 58), new Vector2(0.15f, 0.58f).x > 0 ? new Color(0.15f, 0.58f, 0.92f) : Color.blue, font);
            battleArenaBtn = CreateBtn(modeSelectModalRoot.transform, "Mode_BattleArenaBtn", "4. ĐẤU TRƯỜNG SINH TỬ (BATTLE ARENA COMBAT)", new Vector2(-235, -54), new Vector2(490, 58), new Color(0.82f, 0.22f, 0.28f), font);
            garageBtn = CreateBtn(modeSelectModalRoot.transform, "Mode_GarageBtn", "5. XƯỞNG ĐỘ XE & NÂNG CẤP PHỤ TÙNG (GARAGE)", new Vector2(-235, -127), new Vector2(490, 58), new Color(0.62f, 0.32f, 0.85f), font);

            // Cột phải: Bảng chọn 3 Giải Cúp (Grand Prix Cups)
            cupSubPanel = new GameObject("CupSubPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cupSubPanel.transform.SetParent(modeSelectModalRoot.transform, false);
            RectTransform cupRt = cupSubPanel.GetComponent<RectTransform>();
            cupRt.anchoredPosition = new Vector2(255, 20);
            cupRt.sizeDelta = new Vector2(450, 360);
            cupSubPanel.GetComponent<Image>().color = new Color(0.06f, 0.11f, 0.22f, 0.98f);

            CreateTMP(cupSubPanel.transform, "CupHeader", "CHỌN GIẢI ĐẤU CÚP (GRAND PRIX)", new Vector2(0, 140), new Vector2(420, 36), 20, new Color(1f, 0.88f, 0.25f), font);
            CreateTMP(cupSubPanel.transform, "CupDesc", "Đua liên hoàn tính điểm tổng sắp (15 - 12 - 10 - 8...)\nVô địch Giải Cúp nhận thưởng lớn tới +1,500 Coins!", new Vector2(0, 95), new Vector2(420, 44), 13, new Color(0.75f, 0.9f, 1f), font);

            mushroomCupBtn = CreateBtn(cupSubPanel.transform, "Cup_MushroomBtn", "GIẢI CÚP NẤM (MUSHROOM CUP - 3 MAP)\nCity • Sunset Bay • Grand Prix F1", new Vector2(0, 22), new Vector2(410, 64), new Color(0.18f, 0.72f, 0.36f), font, 15);
            flowerCupBtn = CreateBtn(cupSubPanel.transform, "Cup_FlowerBtn", "GIẢI CÚP HOA (FLOWER CUP - 3 MAP)\nIndustrial • Neon Express • Desert Canyon", new Vector2(0, -52), new Vector2(410, 64), new Color(0.90f, 0.52f, 0.12f), font, 15);
            starCupBtn = CreateBtn(cupSubPanel.transform, "Cup_StarBtn", "GIẢI CÚP SAO (STAR CUP - 4 MAP)\nArctic • Cyber Highway • Volcano • F1", new Vector2(0, -126), new Vector2(410, 64), new Color(0.75f, 0.22f, 0.65f), font, 15);

            // Nút đóng Modal ở dưới cùng
            closeBtn = CreateBtn(modeSelectModalRoot.transform, "CloseModeModalBtn", "ĐÓNG / QUAY LẠI MENU CHÍNH", new Vector2(0, -265), new Vector2(380, 54), new Color(0.78f, 0.22f, 0.22f), font);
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

        #region UI Builder Helpers
        private static TextMeshProUGUI CreateTMP(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize, Color color, TMP_FontAsset font)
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
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            return tmp;
        }

        private static Button CreateBtn(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, TMP_FontAsset font, float customFontSize = 18f)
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
            btn.colors = cb;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;

            TextMeshProUGUI tmp = txtObj.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = label;
            tmp.fontSize = customFontSize;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;

            return btn;
        }
        #endregion
    }
}
