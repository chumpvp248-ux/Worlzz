namespace Worlzz.GameModes
{
    public enum GameMode
    {
        ClassicRace = 0,    // Đua 3 vòng tính thứ hạng truyền thống (Quick Race)
        Championship = 1,   // Đua giải cúp 3 chặng tính điểm tích lũy theo mùa giải
        TimeTrial = 2,      // Đua tính giờ solo săn kỷ lục vòng chạy (Best Lap & Splits)
        BattleArena = 3     // Đấu trường sinh tử 8 xe (Deathmatch / Last Car Standing)
    }

    public enum CupType
    {
        MushroomCup = 0,    // Cúp Nấm (Độ khó: Dễ - Nhập môn)
        FlowerCup = 1,      // Cúp Hoa (Độ khó: Trung bình)
        StarCup = 2,        // Cúp Sao (Độ khó: Hardcore / Chuyên nghiệp)
        SpecialArena = 3    // Đấu trường sinh tử
    }
}

