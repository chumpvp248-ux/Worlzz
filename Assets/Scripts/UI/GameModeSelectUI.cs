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
    /// Giao diện Lựa chọn Chế độ chơi (Game Mode Selector):
    /// - 🏁 Đua Nhanh (Quick Race)
    /// - 🏆 Giải Cúp (Grand Prix Championship - Cúp Nấm, Cúp Hoa, Cúp Sao)
    /// - ⏱️ Đua Tính Giờ (Time Trial Solo Record)
    /// - ⚔️ Đấu Trường Sinh Tử (Battle Arena Deathmatch)
    /// - 🔧 Xưởng Nâng Cấp (Garage & Tuning)
    /// </summary>
    public class GameModeSelectUI : MonoBehaviour
    {
        public static GameModeSelectUI Instance { get; private set; }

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
            if (modeSelectModalRoot != null) modeSelectModalRoot.SetActive(false);
            if (cupSubPanel != null) cupSubPanel.SetActive(false);
        }

        private void EnsureBindings()
        {
            if (quickRaceBtn != null) quickRaceBtn.onClick.AddListener(OnQuickRace);
            if (championshipBtn != null) championshipBtn.onClick.AddListener(OnChampionship);
            if (timeTrialBtn != null) timeTrialBtn.onClick.AddListener(OnTimeTrial);
            if (battleArenaBtn != null) battleArenaBtn.onClick.AddListener(OnBattleArena);
            if (garageBtn != null) garageBtn.onClick.AddListener(OnGarage);
            if (closeBtn != null) closeBtn.onClick.AddListener(CloseModal);

            if (mushroomCupBtn != null) mushroomCupBtn.onClick.AddListener(() => StartCup(CupType.MushroomCup));
            if (flowerCupBtn != null) flowerCupBtn.onClick.AddListener(() => StartCup(CupType.FlowerCup));
            if (starCupBtn != null) starCupBtn.onClick.AddListener(() => StartCup(CupType.StarCup));
            if (closeCupSubBtn != null) closeCupSubBtn.onClick.AddListener(() => cupSubPanel.SetActive(false));
        }

        public void OpenModal()
        {
            EnsureBindings();
            if (modeSelectModalRoot != null) modeSelectModalRoot.SetActive(true);
            if (cupSubPanel != null) cupSubPanel.SetActive(false);
            AudioManager.Instance?.PlayRouletteTick();
        }

        public void CloseModal()
        {
            if (modeSelectModalRoot != null) modeSelectModalRoot.SetActive(false);
            if (cupSubPanel != null) cupSubPanel.SetActive(false);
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
            }
            else
            {
                // Mặc định Cúp Nấm nếu không có sub-panel
                StartCup(CupType.MushroomCup);
            }
        }

        private void StartCup(CupType cup)
        {
            CloseModal();
            if (ChampionshipManager.Instance != null)
            {
                ChampionshipManager.Instance.StartChampionship(cup);
            }
        }

        private void OnTimeTrial()
        {
            CloseModal();
            if (TimeTrialManager.Instance != null)
            {
                TimeTrialManager.Instance.StartTimeTrial("track_01_city");
            }

            // Tải đường đua solo không có bot
            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.FillEmptySlotsWithBots = false;
                GameSceneLoader.Instance.LoadRaceTrack(GameSceneLoader.SCENE_CITY_CIRCUIT);
            }
        }

        private void OnBattleArena()
        {
            CloseModal();
            if (BattleArenaManager.Instance != null)
            {
                BattleArenaManager.Instance.StartArenaMatch();
            }

            if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.FillEmptySlotsWithBots = true;
                GameSceneLoader.Instance.LoadRaceTrack(GameSceneLoader.SCENE_CITY_CIRCUIT);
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

