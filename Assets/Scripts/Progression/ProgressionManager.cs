using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using Worlzz.Sprites;

namespace Worlzz.Progression
{
    /// <summary>
    /// Singleton quản lý toàn bộ hệ thống Tiến trình (Progression) và Lưu file (Save Game):
    /// - Quản lý Tiền thưởng (Coins), Điểm kinh nghiệm (XP), Cấp độ (Player Level).
    /// - Quản lý Mở khóa xe (Car Unlocks) & Nâng cấp 4 chỉ số xe (Engine, Turbo, Handling, Armor).
    /// - Tự động lưu/nạp file worlzz_save.json với mã kiểm tra toàn vẹn Integrity Checksum.
    /// - Phân phối phần thưởng phong phú sau mỗi trận đấu (Rank, Kills, Clean Race).
    /// </summary>
    public class ProgressionManager : MonoBehaviour
    {
        private static ProgressionManager instance;
        public static ProgressionManager Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<ProgressionManager>();
                    if (instance != null && instance.currentData == null)
                    {
                        instance.LoadOrCreateSave();
                    }
                }
                return instance;
            }
            private set => instance = value;
        }

        private const string SAVE_FILE_NAME = "worlzz_save.json";
        private const string BACKUP_FILE_NAME = "worlzz_save.bak";
        private const string CHECKSUM_SALT = "Worlzz2D_Racing_Secret_Salt_2026!";

        // Giá mở khóa các mẫu xe
        public static readonly int[] CarUnlockCosts = new int[]
        {
            0,      // 0: Red Turbo (Miễn phí)
            0,      // 1: Blue Streak (Miễn phí)
            600,    // 2: Green Viper
            1000,   // 3: Yellow Hornet
            1500,   // 4: Police Cruiser
            2200,   // 5: Orange Comet
            3000,   // 6: Olive Drifter
            4000,   // 7: Royal Blue
            5500    // 8: Pink Cruiser
        };

        // Cấp độ tối thiểu để mở khóa xe
        public static readonly int[] CarUnlockLevelReqs = new int[]
        {
            1, 1, 2, 3, 4, 5, 6, 7, 8
        };

        // Chi phí nâng cấp từng cấp (Cấp 1 -> 5)
        public static readonly int[] UpgradeCosts = new int[]
        {
            150,  // Lên Cấp 1
            300,  // Lên Cấp 2
            600,  // Lên Cấp 3
            1200, // Lên Cấp 4
            2500  // Lên Cấp 5 (Max)
        };

        [Header("State")]
        [SerializeField] private SaveData currentData;
        public SaveData Data => currentData;

        public int Coins => currentData != null ? currentData.coins : 0;
        public string PlayerName => (currentData != null && !string.IsNullOrWhiteSpace(currentData.playerName)) ? currentData.playerName : "Tay đua Worlzz";
        public int XP => currentData != null ? currentData.xp : 0;
        public int PlayerLevel => currentData != null ? currentData.playerLevel : 1;
        public int SelectedCarId => currentData != null ? currentData.selectedCarId : 0;
        public int SelectedUnderglowId => currentData != null ? currentData.selectedUnderglowId : 1;
        public int TotalWins => currentData != null ? currentData.totalWins : 0;
        public int TotalKills => currentData != null ? currentData.totalKills : 0;
        public int TotalRaces => currentData != null ? currentData.totalRaces : 0;
        public IReadOnlyList<string> UnlockedAchievements => currentData != null ? currentData.unlockedAchievements : (IReadOnlyList<string>)Array.Empty<string>();

        public static readonly string[] UnderglowNames = new string[]
        {
            "TẮT ĐÈN GẦM", "NEON CYAN", "VÀNG HOÀNG KIM", "LỤC BẢO EMERALD", "ĐỎ RỰC LỬA", "TÍM ULTRAVIOLET", "CẦU VỒNG PRISM"
        };

        public static readonly Color[] UnderglowColors = new Color[]
        {
            Color.clear,
            new Color(0.10f, 0.90f, 1.00f, 0.85f),
            new Color(1.00f, 0.80f, 0.12f, 0.85f),
            new Color(0.15f, 0.95f, 0.45f, 0.85f),
            new Color(1.00f, 0.22f, 0.28f, 0.85f),
            new Color(0.75f, 0.30f, 1.00f, 0.85f),
            new Color(1.00f, 0.45f, 0.95f, 0.90f)
        };

        public struct AchievementMeta
        {
            public string id;
            public string title;
            public int rewardCoins;
            public int rewardXP;
        }

        public static readonly AchievementMeta[] CareerMilestones = new AchievementMeta[]
        {
            new AchievementMeta { id = "FIRST_WIN", title = "VÔ ĐỊCH ĐẦU TIÊN (HẠNG 1)", rewardCoins = 250, rewardXP = 150 },
            new AchievementMeta { id = "TAKEDOWN_HUNTER", title = "XẠ THỦ ĐƯỜNG ĐUA (TỔNG 5 KILLS)", rewardCoins = 300, rewardXP = 200 },
            new AchievementMeta { id = "CLEAN_RACER", title = "TAY LÁI LỤA (HOÀN THÀNH KHÔNG NỔ XE)", rewardCoins = 180, rewardXP = 120 },
            new AchievementMeta { id = "COMBO_ACE", title = "BẬC THẦY COMBO (ĐẠT COMBO X4+)", rewardCoins = 250, rewardXP = 180 },
            new AchievementMeta { id = "COIN_HOARDER", title = "THỢ SĂN TIỀN THƯỞNG (SỞ HỮU 2,500+ COINS)", rewardCoins = 300, rewardXP = 150 },
            new AchievementMeta { id = "GARAGE_MODDER", title = "KỸ SƯ ĐỘ XE (NÂNG CẤP TỪ CẤP 3 TRỞ LÊN)", rewardCoins = 220, rewardXP = 160 }
        };

        // Events
        public static event Action<int> OnCoinsUpdated;
        public static event Action<string> OnPlayerNameUpdated;
        public static event Action<int, int> OnXPUpdated; // (currentXP, level)
        public static event Action<int, StatType, int> OnCarStatUpgraded; // (carId, stat, newLevel)
        public static event Action<int> OnCarUnlockedEvent;
        public static event Action<int> OnUnderglowChanged;
        public static event Action<AchievementMeta> OnAchievementUnlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }

            LoadOrCreateSave();
        }

        #region 1. Save / Load Persistence
        private string GetSavePath() => Path.Combine(Application.persistentDataPath, SAVE_FILE_NAME);
        private string GetBackupPath() => Path.Combine(Application.persistentDataPath, BACKUP_FILE_NAME);

        public void LoadOrCreateSave()
        {
            string path = GetSavePath();
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    currentData = JsonUtility.FromJson<SaveData>(json);

                    if (currentData == null)
                    {
                        Debug.LogWarning("[ProgressionManager] File save bị lỗi, đang phục hồi từ backup...");
                        RestoreFromBackup();
                    }
                }
                else
                {
                    // Tạo file save mới tinh
                    CreateDefaultSave();
                    Save();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ProgressionManager] Lỗi nạp save: {ex.Message}. Đang nạp backup hoặc tạo mới.");
                RestoreFromBackup();
            }

            EnsureDataIntegrity();
        }

        private void CreateDefaultSave()
        {
            currentData = new SaveData();
            // Khởi tạo nâng cấp mặc định cho 9 mẫu xe
            for (int i = 0; i < 9; i++)
            {
                currentData.carUpgrades.Add(new CarUpgradeEntry(i));
            }
        }

        private void RestoreFromBackup()
        {
            string backupPath = GetBackupPath();
            if (File.Exists(backupPath))
            {
                try
                {
                    string json = File.ReadAllText(backupPath, Encoding.UTF8);
                    currentData = JsonUtility.FromJson<SaveData>(json);
                    return;
                }
                catch { }
            }

            CreateDefaultSave();
            Save();
        }

        public void Save()
        {
            if (currentData == null) return;

            try
            {
                currentData.lastSaveTimestamp = DateTime.UtcNow.ToString("o");
                currentData.integrityHash = ComputeHash(currentData);

                string json = JsonUtility.ToJson(currentData, true);
                string mainPath = GetSavePath();
                string backupPath = GetBackupPath();

                // Tạo backup file trước khi ghi đè
                if (File.Exists(mainPath))
                {
                    File.Copy(mainPath, backupPath, true);
                }

                File.WriteAllText(mainPath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ProgressionManager] Lỗi ghi file save: {ex.Message}");
            }
        }

        private void EnsureDataIntegrity()
        {
            if (currentData == null) CreateDefaultSave();

            if (string.IsNullOrWhiteSpace(currentData.playerName))
            {
                currentData.playerName = "Tay đua Worlzz";
            }
            if (currentData.bestLaps == null) currentData.bestLaps = new List<BestLapRecord>();
            if (currentData.cupRecords == null) currentData.cupRecords = new List<CupRecord>();
            if (currentData.unlockedAchievements == null) currentData.unlockedAchievements = new List<string>();

            if (currentData.unlockedCars == null) currentData.unlockedCars = new System.Collections.Generic.List<int>();
            if (!currentData.unlockedCars.Contains(0)) currentData.unlockedCars.Add(0);
            if (!currentData.unlockedCars.Contains(1)) currentData.unlockedCars.Add(1);

            if (currentData.carUpgrades == null) currentData.carUpgrades = new System.Collections.Generic.List<CarUpgradeEntry>();
            for (int i = 0; i < 9; i++)
            {
                if (currentData.carUpgrades.Find(u => u.carId == i) == null)
                {
                    currentData.carUpgrades.Add(new CarUpgradeEntry(i));
                }
            }
        }

        private string ComputeHash(SaveData data)
        {
            string raw = $"{data.coins}_{data.xp}_{data.playerLevel}_{data.unlockedCars.Count}_{CHECKSUM_SALT}";
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }
        #endregion

        #region 2. Economy & Leveling
        public void AddCoins(int amount, string reason = "")
        {
            if (amount <= 0 || currentData == null) return;
            currentData.coins += amount;
            Debug.Log($"[ProgressionManager] 🪙 +{amount} Coins ({reason}). Tổng: {currentData.coins}");
            Save();
            OnCoinsUpdated?.Invoke(currentData.coins);
        }

        public bool SpendCoins(int amount)
        {
            if (currentData == null || currentData.coins < amount) return false;
            currentData.coins -= amount;
            Save();
            OnCoinsUpdated?.Invoke(currentData.coins);
            return true;
        }

        public void AddXP(int amount)
        {
            if (amount <= 0 || currentData == null) return;
            currentData.xp += amount;

            // Công thức tính Cấp độ: Level = 1 + floor(sqrt(XP / 100))
            int newLevel = 1 + Mathf.FloorToInt(Mathf.Sqrt(currentData.xp / 100f));
            newLevel = Mathf.Clamp(newLevel, 1, 50);

            if (newLevel > currentData.playerLevel)
            {
                int oldLevel = currentData.playerLevel;
                currentData.playerLevel = newLevel;
                Debug.Log($"[ProgressionManager] 🎉 LÊN CẤP! Cấp {oldLevel} ➔ Cấp {newLevel}!");
                // Thưởng lên cấp: +200 Coins mỗi cấp
                AddCoins((newLevel - oldLevel) * 200, "Thưởng Lên Cấp");
            }

            Save();
            OnXPUpdated?.Invoke(currentData.xp, currentData.playerLevel);
        }

        public int GetXPForNextLevel()
        {
            int nextLevel = currentData.playerLevel + 1;
            return (nextLevel - 1) * (nextLevel - 1) * 100;
        }

        public int GetXPForCurrentLevel()
        {
            int currentLvl = currentData.playerLevel;
            return (currentLvl - 1) * (currentLvl - 1) * 100;
        }
        #endregion

        #region 3. Car Unlocks & Upgrades
        public bool IsCarUnlocked(int carId)
        {
            if (currentData == null) return carId <= 1;
            return currentData.unlockedCars.Contains(carId);
        }

        public bool CanUnlockCar(int carId, out string reason)
        {
            reason = string.Empty;
            if (carId < 0 || carId >= CarUnlockCosts.Length)
            {
                reason = "Mẫu xe không tồn tại!";
                return false;
            }

            if (IsCarUnlocked(carId))
            {
                reason = "Xe này đã được sở hữu!";
                return false;
            }

            int reqLevel = CarUnlockLevelReqs[carId];
            if (currentData.playerLevel < reqLevel)
            {
                reason = $"Yêu cầu Cấp độ {reqLevel} (Hiện tại: Cấp {currentData.playerLevel})!";
                return false;
            }

            int cost = CarUnlockCosts[carId];
            if (currentData.coins < cost)
            {
                reason = $"Không đủ Coins ({currentData.coins}/{cost} Coins)!";
                return false;
            }

            return true;
        }

        public bool UnlockCar(int carId)
        {
            if (!CanUnlockCar(carId, out string _)) return false;

            int cost = CarUnlockCosts[carId];
            if (SpendCoins(cost))
            {
                currentData.unlockedCars.Add(carId);
                Save();
                OnCarUnlockedEvent?.Invoke(carId);
                Debug.Log($"[ProgressionManager] 🚗 Mở khóa thành công xe #{carId} ({SpriteDatabase.CarNames[carId]})!");
                return true;
            }
            return false;
        }

        public CarUpgradeEntry GetCarUpgrades(int carId)
        {
            if (currentData == null) return new CarUpgradeEntry(carId);
            var entry = currentData.carUpgrades.Find(u => u.carId == carId);
            if (entry == null)
            {
                entry = new CarUpgradeEntry(carId);
                currentData.carUpgrades.Add(entry);
            }
            return entry;
        }

        public int GetUpgradeCost(int currentLevel)
        {
            if (currentLevel >= 5) return -1; // Max cấp
            return UpgradeCosts[Mathf.Clamp(currentLevel, 0, 4)];
        }

        public bool CanUpgradeCarStat(int carId, StatType stat, out string reason)
        {
            reason = string.Empty;
            if (!IsCarUnlocked(carId))
            {
                reason = "Xe này chưa được mở khóa!";
                return false;
            }

            var entry = GetCarUpgrades(carId);
            int currentLevel = entry.GetLevel(stat);
            if (currentLevel >= 5)
            {
                reason = "Chỉ số này đã đạt cấp tối đa (Cấp 5)!";
                return false;
            }

            int cost = GetUpgradeCost(currentLevel);
            if (currentData.coins < cost)
            {
                reason = $"Không đủ Coins ({currentData.coins}/{cost} Coins)!";
                return false;
            }

            return true;
        }

        public bool UpgradeCarStat(int carId, StatType stat)
        {
            if (!CanUpgradeCarStat(carId, stat, out _)) return false;

            var entry = GetCarUpgrades(carId);
            int currentLevel = entry.GetLevel(stat);
            int cost = GetUpgradeCost(currentLevel);

            if (SpendCoins(cost))
            {
                entry.SetLevel(stat, currentLevel + 1);
                if (currentLevel + 1 >= 3)
                {
                    TryUnlockAchievement("GARAGE_MODDER");
                }
                Save();
                OnCarStatUpgraded?.Invoke(carId, stat, currentLevel + 1);
                Debug.Log($"[ProgressionManager] ⚡ Nâng cấp {stat} xe #{carId} lên Cấp {currentLevel + 1}!");
                return true;
            }
            return false;
        }

        public void SetUnderglow(int underglowId)
        {
            if (currentData == null) LoadOrCreateSave();
            int clamped = ((underglowId % UnderglowColors.Length) + UnderglowColors.Length) % UnderglowColors.Length;
            currentData.selectedUnderglowId = clamped;
            PlayerPrefs.SetInt("SelectedUnderglowId", clamped);
            Save();
            OnUnderglowChanged?.Invoke(clamped);
        }

        public bool HasAchievement(string achievementId)
        {
            return currentData != null && currentData.unlockedAchievements != null && currentData.unlockedAchievements.Contains(achievementId);
        }

        public bool TryUnlockAchievement(string achievementId)
        {
            if (currentData == null || string.IsNullOrEmpty(achievementId)) return false;
            if (currentData.unlockedAchievements == null) currentData.unlockedAchievements = new System.Collections.Generic.List<string>();
            if (currentData.unlockedAchievements.Contains(achievementId)) return false;

            for (int i = 0; i < CareerMilestones.Length; i++)
            {
                if (CareerMilestones[i].id == achievementId)
                {
                    var meta = CareerMilestones[i];
                    currentData.unlockedAchievements.Add(achievementId);
                    currentData.coins += meta.rewardCoins;
                    Save();
                    OnCoinsUpdated?.Invoke(currentData.coins);
                    AddXP(meta.rewardXP);
                    OnAchievementUnlocked?.Invoke(meta);
                    Worlzz.Audio.AudioManager.Instance?.PlayAchievementUnlock();
                    Debug.Log($"[ProgressionManager] MỞ KHÓA THÀNH TỰU: {meta.title} (+{meta.rewardCoins} Coins, +{meta.rewardXP} XP)");
                    return true;
                }
            }
            return false;
        }

        public void SelectCar(int carId)
        {
            if (IsCarUnlocked(carId))
            {
                currentData.selectedCarId = carId;
                Save();
            }
        }
        #endregion

        #region 4. Post-Race Rewards Calculation
        public struct PostRaceRewardResult
        {
            public int rankCoins;
            public int killCoins;
            public int cleanCoins;
            public int totalCoins;
            public int xpGained;
            public bool isLevelUp;
            public int oldLevel;
            public int newLevel;
        }

        public PostRaceRewardResult AwardPostRace(int finalRank, int kills, bool cleanRace, float finishTime, string trackId)
        {
            PostRaceRewardResult result = new PostRaceRewardResult();
            if (currentData == null) return result;

            currentData.totalRaces++;
            if (finalRank == 1) currentData.totalWins++;
            currentData.totalKills += kills;

            // 1. Tiền thưởng theo thứ hạng (Rank Bonus)
            switch (finalRank)
            {
                case 1: result.rankCoins = 500; result.xpGained += 300; break;
                case 2: result.rankCoins = 350; result.xpGained += 220; break;
                case 3: result.rankCoins = 250; result.xpGained += 160; break;
                case 4: result.rankCoins = 180; result.xpGained += 120; break;
                default: result.rankCoins = 100; result.xpGained += 80; break;
            }

            // 2. Thưởng Kills (+50 Coins & +30 XP mỗi kill)
            result.killCoins = kills * 50;
            result.xpGained += kills * 30;

            // 3. Thưởng Clean Race (không bị nổ xe trong cuộc đua)
            if (cleanRace)
            {
                result.cleanCoins = 120;
                result.xpGained += 50;
            }

            result.totalCoins = result.rankCoins + result.killCoins + result.cleanCoins;

            // Ghi nhận Best Lap nếu đua xong
            if (finishTime > 0f && !string.IsNullOrEmpty(trackId))
            {
                RecordBestLapTime(trackId, finishTime, false);
            }

            result.oldLevel = currentData.playerLevel;
            AddCoins(result.totalCoins, $"Thưởng Đua Xe Hạng {finalRank}");
            AddXP(result.xpGained);
            result.newLevel = currentData.playerLevel;
            result.isLevelUp = result.newLevel > result.oldLevel;

            // Đánh giá Thành tựu Nghề nghiệp (Career Milestones)
            if (finalRank == 1) TryUnlockAchievement("FIRST_WIN");
            if (currentData.totalKills >= 5) TryUnlockAchievement("TAKEDOWN_HUNTER");
            if (cleanRace) TryUnlockAchievement("CLEAN_RACER");
            if (currentData.coins >= 2500) TryUnlockAchievement("COIN_HOARDER");

            Save();
            return result;
        }

        public void SetPlayerName(string newName)
        {
            if (currentData == null) return;
            string cleaned = string.IsNullOrWhiteSpace(newName) ? "Tay đua Worlzz" : newName.Trim();
            if (cleaned.Length > 20) cleaned = cleaned.Substring(0, 20).TrimEnd();
            currentData.playerName = cleaned;
            Save();
            OnPlayerNameUpdated?.Invoke(cleaned);
        }

        public void RecordBestLapTime(string trackId, float lapSeconds, bool saveImmediately = true)
        {
            if (currentData == null || lapSeconds <= 0f || string.IsNullOrEmpty(trackId)) return;
            if (currentData.bestLaps == null) currentData.bestLaps = new List<BestLapRecord>();

            var record = currentData.bestLaps.Find(b => b.trackId == trackId);
            if (record == null)
            {
                currentData.bestLaps.Add(new BestLapRecord
                {
                    trackId = trackId,
                    bestLapSeconds = lapSeconds,
                    achievedDate = DateTime.UtcNow.ToString("d")
                });
                if (saveImmediately) Save();
            }
            else if (lapSeconds < record.bestLapSeconds)
            {
                record.bestLapSeconds = lapSeconds;
                record.achievedDate = DateTime.UtcNow.ToString("d");
                if (saveImmediately) Save();
            }
        }

        public BestLapRecord GetBestLapRecord(string trackId)
        {
            if (currentData == null || currentData.bestLaps == null || string.IsNullOrEmpty(trackId)) return null;
            return currentData.bestLaps.Find(b => b.trackId == trackId);
        }

        public CupRecord GetCupRecord(string cupId)
        {
            if (currentData == null || currentData.cupRecords == null || string.IsNullOrEmpty(cupId)) return null;
            return currentData.cupRecords.Find(c => c.cupId == cupId);
        }
        #endregion
    }
}

