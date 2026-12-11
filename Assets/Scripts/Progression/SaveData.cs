using System;
using System.Collections.Generic;
using UnityEngine;

namespace Worlzz.Progression
{
    [Serializable]
    public enum StatType
    {
        Engine = 0,    // Top Speed
        Turbo = 1,     // Acceleration & Nitro boost
        Handling = 2,  // Drift & Steering response
        Armor = 3      // Max Health & Damage resistance
    }

    [Serializable]
    public class CarUpgradeEntry
    {
        public int carId;
        public int engineLevel = 0;   // 0 - 5
        public int turboLevel = 0;    // 0 - 5
        public int handlingLevel = 0; // 0 - 5
        public int armorLevel = 0;    // 0 - 5

        public CarUpgradeEntry() { }

        public CarUpgradeEntry(int id)
        {
            carId = id;
            engineLevel = 0;
            turboLevel = 0;
            handlingLevel = 0;
            armorLevel = 0;
        }

        public int GetLevel(StatType stat)
        {
            switch (stat)
            {
                case StatType.Engine: return engineLevel;
                case StatType.Turbo: return turboLevel;
                case StatType.Handling: return handlingLevel;
                case StatType.Armor: return armorLevel;
                default: return 0;
            }
        }

        public void SetLevel(StatType stat, int level)
        {
            level = Mathf.Clamp(level, 0, 5);
            switch (stat)
            {
                case StatType.Engine: engineLevel = level; break;
                case StatType.Turbo: turboLevel = level; break;
                case StatType.Handling: handlingLevel = level; break;
                case StatType.Armor: armorLevel = level; break;
            }
        }
    }

    [Serializable]
    public class BestLapRecord
    {
        public string trackId;
        public float bestLapSeconds;
        public string achievedDate;
    }

    [Serializable]
    public class CupRecord
    {
        public string cupId;
        public int bestRank; // 1 = Gold, 2 = Silver, 3 = Bronze
        public int totalPoints;
    }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string playerName = "Tay đua Worlzz";
        public int coins = 800; // Khởi điểm 800 coins để người chơi trải nghiệm nâng cấp ngay
        public int xp = 0;
        public int playerLevel = 1;

        public int totalRaces = 0;
        public int totalWins = 0;
        public int totalKills = 0;

        public int selectedCarId = 0;
        public int selectedDriverId = 0;
        public int selectedUnderglowId = 1; // 0=Off, 1=Cyan, 2=Gold, 3=Emerald, 4=Crimson, 5=Purple, 6=Rainbow

        // Mặc định xe 0 (Red Turbo) và xe 1 (Blue Streak) mở sẵn
        public List<int> unlockedCars = new List<int> { 0, 1 };

        public List<CarUpgradeEntry> carUpgrades = new List<CarUpgradeEntry>();
        public List<BestLapRecord> bestLaps = new List<BestLapRecord>();
        public List<CupRecord> cupRecords = new List<CupRecord>();
        public List<string> unlockedAchievements = new List<string>();

        public string lastSaveTimestamp = string.Empty;
        public string integrityHash = string.Empty;
    }
}

