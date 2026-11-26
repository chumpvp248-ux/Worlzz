using System;
using System.Collections.Generic;
using UnityEngine;
using Worlzz.Audio;
using Worlzz.Progression;
using Worlzz.Race;
using Worlzz.SceneManagement;

namespace Worlzz.GameModes
{
    [Serializable]
    public class RacerStanding
    {
        public ulong clientId;
        public string racerName;
        public int totalPoints;
        public int lastRank;
        public bool isPlayer;

        public RacerStanding(ulong id, string name, bool player)
        {
            clientId = id;
            racerName = name;
            totalPoints = 0;
            lastRank = 1;
            isPlayer = player;
        }
    }

    /// <summary>
    /// Singleton quản lý Giải đấu Cúp (Grand Prix Championship Mode):
    /// - Điều phối chuỗi 3 chặng đua liên tiếp thuộc Cúp được chọn (Cúp Nấm, Cúp Hoa, Cúp Sao).
    /// - Tích lũy điểm số theo chuẩn Mario Kart/F1 (15, 12, 10, 8, 6, 4, 2, 1).
    /// - Quản lý bảng xếp hạng qua từng chặng và tổ chức Lễ trao cúp Vàng/Bạc/Đồng chung cuộc.
    /// </summary>
    public class ChampionshipManager : MonoBehaviour
    {
        public static ChampionshipManager Instance { get; private set; }

        public static readonly int[] PointsByRank = new int[]
        {
            15, // Hạng 1
            12, // Hạng 2
            10, // Hạng 3
            8,  // Hạng 4
            6,  // Hạng 5
            4,  // Hạng 6
            2,  // Hạng 7
            1   // Hạng 8
        };

        [Header("Championship State")]
        public bool IsChampionshipActive { get; private set; } = false;
        public CupType CurrentCup { get; private set; } = CupType.MushroomCup;
        public int CurrentRound { get; private set; } = 0; // 0, 1, 2 (3 chặng)
        public int TotalRounds => 3;

        private readonly List<TrackMetadata> cupTracks = new List<TrackMetadata>();
        private readonly List<RacerStanding> standings = new List<RacerStanding>();

        public IReadOnlyList<RacerStanding> Standings => standings;
        public TrackMetadata CurrentTrack => (CurrentRound < cupTracks.Count) ? cupTracks[CurrentRound] : null;

        // Events
        public static event Action<CupType, int> OnRoundStarted;
        public static event Action<List<RacerStanding>> OnStandingsUpdated;
        public static event Action<int, int> OnChampionshipFinished; // (playerFinalRank, totalPoints)

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            RaceManager.OnMatchResultsReceived += HandleRoundCompleted;
        }

        private void OnDisable()
        {
            RaceManager.OnMatchResultsReceived -= HandleRoundCompleted;
        }

        public void StartChampionship(CupType cup)
        {
            IsChampionshipActive = true;
            CurrentCup = cup;
            CurrentRound = 0;

            cupTracks.Clear();
            cupTracks.AddRange(TrackDatabase.GetTracksByCup(cup));

            standings.Clear();
            // Khởi tạo 8 tay đua trong giải (0 cho người chơi, 101..107 cho AI Bots)
            standings.Add(new RacerStanding(0UL, "Bạn (Người chơi)", true));
            for (int i = 1; i < 8; i++)
            {
                standings.Add(new RacerStanding(100UL + (ulong)i, $"AI Bot #{i}", false));
            }

            Debug.Log($"[ChampionshipManager] 🏆 BẮT ĐẦU GIẢI ĐẤU {cup}! Chặng 1/3: {CurrentTrack.displayName}");
            LoadCurrentRoundTrack();
        }

        public void LoadCurrentRoundTrack()
        {
            if (CurrentTrack == null) return;

            TrackDatabase.ActiveTrackId = CurrentTrack.trackId;
            OnRoundStarted?.Invoke(CurrentCup, CurrentRound + 1);
            if (Worlzz.UI.MainMenuUI.Instance != null)
            {
                Worlzz.UI.MainMenuUI.Instance.StartCustomModeMatch(CurrentTrack.targetSceneName, true);
            }
            else if (GameSceneLoader.Instance != null)
            {
                GameSceneLoader.Instance.LoadRaceTrack(CurrentTrack.targetSceneName);
            }
        }

        private void HandleRoundCompleted(List<RaceManager.FinalResultEntry> results)
        {
            if (!IsChampionshipActive) return;

            // Cộng điểm theo thứ hạng của chặng đua vừa xong
            foreach (var res in results)
            {
                int pts = (res.FinalRank >= 1 && res.FinalRank <= PointsByRank.Length)
                    ? PointsByRank[res.FinalRank - 1] : 1;

                var standing = standings.Find(s => s.clientId == res.ClientId);
                if (standing != null)
                {
                    standing.totalPoints += pts;
                    standing.lastRank = res.FinalRank;
                }
            }

            // Sắp xếp lại bảng xếp hạng tích lũy từ cao xuống thấp
            standings.Sort((a, b) => b.totalPoints.CompareTo(a.totalPoints));
            OnStandingsUpdated?.Invoke(standings);

            CurrentRound++;

            if (CurrentRound >= TotalRounds)
            {
                FinishChampionship();
            }
        }

        public void ProceedToNextRound()
        {
            if (CurrentRound < TotalRounds)
            {
                Debug.Log($"[ChampionshipManager] 🚀 Tiếp tục Chặng {CurrentRound + 1}/{TotalRounds}: {CurrentTrack.displayName}");
                LoadCurrentRoundTrack();
            }
        }

        private void FinishChampionship()
        {
            IsChampionshipActive = false;

            int playerRank = standings.FindIndex(s => s.isPlayer) + 1;
            var playerStanding = standings.Find(s => s.isPlayer);
            int totalPts = playerStanding != null ? playerStanding.totalPoints : 0;

            Debug.Log($"[ChampionshipManager] 🏁 KẾT THÚC GIẢI ĐẤU! Thứ hạng chung cuộc: Hạng {playerRank} ({totalPts} điểm)!");

            // Trao thưởng Cúp Vàng / Bạc / Đồng
            if (ProgressionManager.Instance != null)
            {
                int cupCoins = 0;
                int cupXP = 0;

                if (playerRank == 1)
                {
                    cupCoins = 2000;
                    cupXP = 1200;
                    AudioManager.Instance?.PlayItemFanfare();
                }
                else if (playerRank == 2)
                {
                    cupCoins = 1200;
                    cupXP = 800;
                }
                else if (playerRank == 3)
                {
                    cupCoins = 800;
                    cupXP = 500;
                }
                else
                {
                    cupCoins = 400;
                    cupXP = 300;
                }

                ProgressionManager.Instance.AddCoins(cupCoins, $"Thưởng Cúp {CurrentCup} Hạng {playerRank}");
                ProgressionManager.Instance.AddXP(cupXP);

                // Lưu cúp vào Save Data
                var cupRec = ProgressionManager.Instance.Data.cupRecords.Find(c => c.cupId == CurrentCup.ToString());
                if (cupRec == null)
                {
                    ProgressionManager.Instance.Data.cupRecords.Add(new CupRecord
                    {
                        cupId = CurrentCup.ToString(),
                        bestRank = playerRank,
                        totalPoints = totalPts
                    });
                }
                else if (playerRank < cupRec.bestRank)
                {
                    cupRec.bestRank = playerRank;
                    cupRec.totalPoints = Mathf.Max(cupRec.totalPoints, totalPts);
                }
                ProgressionManager.Instance.Save();
            }

            OnChampionshipFinished?.Invoke(playerRank, totalPts);
        }

        public void AbandonChampionship()
        {
            IsChampionshipActive = false;
            CurrentRound = 0;
            standings.Clear();
        }
    }
}

