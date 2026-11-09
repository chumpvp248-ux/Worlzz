using System;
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
        public int XP => currentData != null ? currentData.xp : 0;
        public int PlayerLevel => currentData != null ? currentData.playerLevel : 1;
        public int SelectedCarId => currentData != null ? currentData.selectedCarId : 0;

        // Events
        public static event Action<int> OnCoinsUpdated;
        public static event Action<int, int> OnXPUpdated; // (currentXP, level)
        public static event Action<int, StatType, int> OnCarStatUpgraded; // (carId, stat, newLevel)
        public static event Action<int> OnCarUnlockedEvent;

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
                Save();
                OnCarStatUpgraded?.Invoke(carId, stat, currentLevel + 1);
                Debug.Log($"[ProgressionManager] ⚡ Nâng cấp {stat} xe #{carId} lên Cấp {currentLevel + 1}!");
                return true;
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
                var record = currentData.bestLaps.Find(b => b.trackId == trackId);
                if (record == null)
                {
                    currentData.bestLaps.Add(new BestLapRecord
                    {
                        trackId = trackId,
                        bestLapSeconds = finishTime,
                        achievedDate = DateTime.UtcNow.ToString("d")
                    });
                }
                else if (finishTime < record.bestLapSeconds)
                {
                    record.bestLapSeconds = finishTime;
                    record.achievedDate = DateTime.UtcNow.ToString("d");
                }
            }

            result.oldLevel = currentData.playerLevel;
            AddCoins(result.totalCoins, $"Thưởng Đua Xe Hạng {finalRank}");
            AddXP(result.xpGained);
            result.newLevel = currentData.playerLevel;
            result.isLevelUp = result.newLevel > result.oldLevel;

            Save();
            return result;
        }
        #endregion
    }
}

