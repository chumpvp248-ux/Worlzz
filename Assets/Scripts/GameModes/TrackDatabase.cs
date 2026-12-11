using System;
using System.Collections.Generic;
using UnityEngine;
using Worlzz.SceneManagement;

namespace Worlzz.GameModes
{
    public enum TrackWeatherType
    {
        Clear = 0,
        TropicalSun = 1,
        NeonRain = 2,
        IndustrialSmog = 3,
        Sandstorm = 4,
        SnowBlizzard = 5,
        CyberMatrix = 6,
        VolcanoEmbers = 7
    }

    [Serializable]
    public class TrackMetadata
    {
        public string trackId;
        public string displayName;
        public CupType cup;
        public string themeName;
        public string difficulty; // Dễ, Trung bình, Khó, Cực khó
        public int laps;
        public string description;
        public string targetSceneName;
        public Color themeColor;

        // Thông số Nâng cấp Bản đồ (Màu sắc mặt đường, Ánh sáng, Thời tiết & Vật lý địa hình)
        public Color roadColor;
        public Color curbColor;
        public Color shoulderColor;
        public Color backgroundColor;
        public Color ambientLightColor;
        public float ambientLightIntensity;
        public float surfaceSpeedMultiplier;
        public float surfaceDriftMultiplier;
        public TrackWeatherType weatherType;

        public TrackMetadata(
            string id, string name, CupType c, string theme, string diff, int lapCount,
            string desc, string scene, Color col,
            Color roadCol, Color curbCol, Color shoulderCol, Color bgCol,
            Color lightCol, float lightInt, float spdMult, float driftMult, TrackWeatherType weather)
        {
            trackId = id;
            displayName = name;
            cup = c;
            themeName = theme;
            difficulty = diff;
            laps = lapCount;
            description = desc;
            targetSceneName = scene;
            themeColor = col;

            roadColor = roadCol;
            curbColor = curbCol;
            shoulderColor = shoulderCol;
            backgroundColor = bgCol;
            ambientLightColor = lightCol;
            ambientLightIntensity = lightInt;
            surfaceSpeedMultiplier = spdMult;
            surfaceDriftMultiplier = driftMult;
            weatherType = weather;
        }
    }

    /// <summary>
    /// Cơ sở dữ liệu danh mục toàn bộ 10 đường đua trong Worlzz Racing 2D:
    /// - 3 Giải Cúp lớn (Cúp Nấm, Cúp Hoa, Cúp Sao) mỗi cúp 3 chặng đua.
    /// - 1 Đấu trường sinh tử (Battle Colosseum).
    /// - Tích hợp cấu hình Chủ đề Môi trường, Thời tiết và Vật lý Mặt đường riêng cho từng bản đồ.
    /// </summary>
    public static class TrackDatabase
    {
        public static string ActiveTrackId { get; set; } = string.Empty;

        public static readonly List<TrackMetadata> Tracks = new List<TrackMetadata>
        {
            // === 🍄 MUSHROOM CUP (CÚP NẤM) ===
            new TrackMetadata(
                "track_01_city",
                "Mạch Đua Đô Thị (City Circuit)",
                CupType.MushroomCup,
                "Đô Thị Ban Ngày",
                "Dễ",
                3,
                "Đường phố hiện đại rực rỡ nắng vàng, lòng đường rộng rãi, các góc cua 90 độ thoai thoải và 6 dải tăng tốc N2O.",
                GameSceneLoader.SCENE_CITY_CIRCUIT,
                new Color(0.2f, 0.7f, 1f),
                new Color(0.20f, 0.23f, 0.28f, 1f), // Road: Nhựa đô thị xanh xám
                new Color(0.90f, 0.22f, 0.22f, 1f), // Curb: Đỏ thể thao
                new Color(0.28f, 0.34f, 0.38f, 1f), // Shoulder: Vỉa hè đá lát
                new Color(0.10f, 0.24f, 0.18f, 1f), // Background: Công viên đô thị
                new Color(1f, 0.98f, 0.94f, 1f),    // Light: Nắng ban ngày
                1.15f, 1.0f, 1.0f, TrackWeatherType.Clear
            ),
            new TrackMetadata(
                "track_04_sunset_bay",
                "Bờ Biển Hoàng Hôn (Sunset Bay)",
                CupType.MushroomCup,
                "Ven Biển Nhiệt Đới",
                "Dễ",
                3,
                "Cung đường uốn lượn dọc bờ cát vàng óng ả dưới ánh hoàng hôn tím cam, rặng dừa nhiệt đới và gió biển mát rượi.",
                GameSceneLoader.SCENE_CITY_CIRCUIT,
                new Color(1f, 0.6f, 0.2f),
                new Color(0.28f, 0.24f, 0.30f, 1f), // Road: Nhựa ấm ánh hoàng hôn
                new Color(1f, 0.55f, 0.15f, 1f),    // Curb: Cam san hô
                new Color(0.92f, 0.82f, 0.55f, 1f), // Shoulder: Cát vàng bãi biển
                new Color(0.12f, 0.32f, 0.45f, 1f), // Background: Biển xanh hoàng hôn
                new Color(1f, 0.85f, 0.68f, 1f),    // Light: Nắng chiều hoàng hôn
                1.12f, 1.02f, 1.0f, TrackWeatherType.TropicalSun
            ),
            new TrackMetadata(
                "track_05_neon_express",
                "Cao Tốc Neon Đêm (Neon Expressway)",
                CupType.MushroomCup,
                "Đô Thị Về Đêm",
                "Trung Bình",
                3,
                "Đại lộ nhiều làn xe sáng rực đèn neon tím-xanh lúc nửa đêm với những đoạn thẳng dài cho phép bung hết công suất CWW Boost.",
                GameSceneLoader.SCENE_CITY_CIRCUIT,
                new Color(0.9f, 0.2f, 1f),
                new Color(0.12f, 0.10f, 0.22f, 1f), // Road: Nhựa đêm phản quang tím
                new Color(0.05f, 0.95f, 1f, 1f),    // Curb: Neon Cyan phát sáng
                new Color(0.22f, 0.08f, 0.32f, 1f), // Shoulder: Lề tím Neon Tương Lai
                new Color(0.04f, 0.05f, 0.12f, 1f), // Background: Đêm đô thị sâu thẳm
                new Color(0.82f, 0.75f, 1f, 1f),    // Light: Đèn Neon đêm
                1.05f, 1.04f, 0.98f, TrackWeatherType.NeonRain
            ),

            // === 🌺 FLOWER CUP (CÚP HOA) ===
            new TrackMetadata(
                "track_02_industrial",
                "Khu Công Nghiệp (Industrial Plant)",
                CupType.FlowerCup,
                "Nhà Máy Độc Hại",
                "Trung Bình",
                3,
                "Nhà máy công nghiệp nặng với các cạm bẫy chết người: Đoàn tàu hỏa chở than cắt ngang, vũng hóa chất trơn trượt và máy cưa tuần tra.",
                GameSceneLoader.SCENE_INDUSTRIAL,
                new Color(1f, 0.4f, 0.1f),
                new Color(0.20f, 0.18f, 0.15f, 1f), // Road: Bê tông nhà máy
                new Color(0.92f, 0.72f, 0.10f, 1f), // Curb: Vàng cảnh báo công nghiệp
                new Color(0.32f, 0.26f, 0.20f, 1f), // Shoulder: Đất xỉ than
                new Color(0.14f, 0.12f, 0.09f, 1f), // Background: Khu mỏ công nghiệp
                new Color(1f, 0.94f, 0.84f, 1f),    // Light: Ánh đèn natri nhà xưởng
                1.08f, 1.0f, 1.0f, TrackWeatherType.IndustrialSmog
            ),
            new TrackMetadata(
                "track_06_desert_canyon",
                "Hẻm Núi Sa Mạc (Desert Canyon)",
                CupType.FlowerCup,
                "Sa Mạc Bão Cát",
                "Khó",
                3,
                "Hẻm núi đá đỏ Grand Canyon giữa cơn bão cát sa mạc cháy bỏng, mặt đường cát bụi dễ văng đuôi khi ôm cua tốc độ cao.",
                GameSceneLoader.SCENE_INDUSTRIAL,
                new Color(0.9f, 0.75f, 0.3f),
                new Color(0.48f, 0.34f, 0.22f, 1f), // Road: Đường đất đá đỏ Canyon
                new Color(0.95f, 0.50f, 0.15f, 1f), // Curb: Đá sa thạch cam
                new Color(0.85f, 0.68f, 0.38f, 1f), // Shoulder: Cát sa mạc vàng rực
                new Color(0.38f, 0.24f, 0.12f, 1f), // Background: Thung lũng đá đỏ
                new Color(1f, 0.88f, 0.68f, 1f),    // Light: Nắng gắt sa mạc
                1.18f, 0.97f, 1.04f, TrackWeatherType.Sandstorm
            ),
            new TrackMetadata(
                "track_07_arctic_glacier",
                "Sông Băng Bắc Cực (Arctic Glacier)",
                CupType.FlowerCup,
                "Băng Tuyết Vĩnh Cửu",
                "Khó",
                3,
                "Mặt băng vĩnh cửu trơn láng dưới cơn bão tuyết trắng xóa! Độ trượt bánh cao giúp kéo Drift dài và nạp đầy bình N2O cực nhanh.",
                GameSceneLoader.SCENE_INDUSTRIAL,
                new Color(0.6f, 0.9f, 1f),
                new Color(0.55f, 0.78f, 0.92f, 1f), // Road: Mặt băng xanh trong suốt
                new Color(0.95f, 0.98f, 1f, 1f),    // Curb: Băng tuyết trắng sáng
                new Color(0.78f, 0.90f, 0.98f, 1f), // Shoulder: Tuyết dày ven đường
                new Color(0.18f, 0.30f, 0.42f, 1f), // Background: Hồ băng Bắc Cực
                new Color(0.88f, 0.96f, 1f, 1f),    // Light: Ánh sáng lạnh vùng cực
                1.15f, 1.03f, 1.07f, TrackWeatherType.SnowBlizzard
            ),

            // === 🏆 GOLD CUP (CÚP VÔ ĐỊCH) ===
            new TrackMetadata(
                "track_03_grand_prix",
                "Đường Đua Chuyên Nghiệp (Grand Prix Speedway)",
                CupType.StarCup,
                "Trường Đua Quốc Tế",
                "Khó",
                3,
                "Đường đua chuyên nghiệp chuẩn quốc tế với lòng đường rộng 14m, vỉa hè curbs sọc đỏ trắng, khu Pit Stop Paddock và 8 dải tăng tốc Nitro.",
                GameSceneLoader.SCENE_GRAND_PRIX,
                new Color(0.2f, 1f, 0.5f),
                new Color(0.22f, 0.24f, 0.28f, 1f), // Road: Nhựa trường đua chuyên nghiệp
                new Color(0.88f, 0.18f, 0.18f, 1f), // Curb: Đỏ trắng thể thao
                new Color(0.90f, 0.83f, 0.65f, 1f), // Shoulder: Bẫy cát vàng Run-off
                new Color(0.36f, 0.49f, 0.12f, 1f), // Background: Thảm cỏ xanh Grand Prix
                new Color(1f, 0.99f, 0.96f, 1f),    // Light: Nắng sân vận động
                1.15f, 1.02f, 1.0f, TrackWeatherType.Clear
            ),
            new TrackMetadata(
                "track_08_cyber_highway",
                "Xa Lộ Không Gian (Cyber Highway)",
                CupType.StarCup,
                "Đô Thị Tương Lai",
                "Cực Khó",
                3,
                "Đường đua từ trường lơ lửng giữa siêu đô thị tương lai! Mặt đường năng lượng tăng +6% tốc độ tối đa cho mọi dòng xe.",
                GameSceneLoader.SCENE_GRAND_PRIX,
                new Color(0.1f, 0.9f, 0.9f),
                new Color(0.10f, 0.14f, 0.26f, 1f), // Road: Đường kính từ trường xanh đen
                new Color(0.0f, 0.98f, 0.95f, 1f),  // Curb: Viền Laser Cyan
                new Color(0.28f, 0.08f, 0.42f, 1f), // Shoulder: Hào quang Magenta
                new Color(0.03f, 0.04f, 0.10f, 1f), // Background: Không gian số Cyber
                new Color(0.80f, 0.92f, 1f, 1f),    // Light: Ánh sáng Hologram
                1.10f, 1.06f, 0.97f, TrackWeatherType.CyberMatrix
            ),
            new TrackMetadata(
                "track_09_volcano_ring",
                "Vành Đai Núi Lửa (Volcano Ring)",
                CupType.StarCup,
                "Núi Lửa Nham Thạch",
                "Cực Khó",
                3,
                "Cung đường đá bazan bao quanh miệng núi lửa đang phun trào! Tàn lửa bay rợp trời và dải dung nham nóng bỏng hai bên lề đường.",
                GameSceneLoader.SCENE_GRAND_PRIX,
                new Color(1f, 0.2f, 0.2f),
                new Color(0.18f, 0.14f, 0.14f, 1f), // Road: Đá bazan núi lửa đen nhánh
                new Color(1f, 0.35f, 0.05f, 1f),    // Curb: Đá nóng chảy đỏ cam
                new Color(0.85f, 0.22f, 0.05f, 1f), // Shoulder: Dòng nham thạch rực lửa
                new Color(0.16f, 0.05f, 0.04f, 1f), // Background: Lòng chảo núi lửa
                new Color(1f, 0.78f, 0.65f, 1f),    // Light: Ánh lửa dung nham
                1.12f, 1.03f, 1.02f, TrackWeatherType.VolcanoEmbers
            ),

            // === ⚔️ SPECIAL ARENA (ĐẤU TRƯỜNG SINH TỬ) ===
            new TrackMetadata(
                "arena_01_colosseum",
                "Đấu Trường Sinh Tử (Battle Colosseum)",
                CupType.SpecialArena,
                "Đấu Trường La Mã",
                "Đấu Trường",
                0, // Không tính vòng
                "Đấu trường khép kín rực lửa chiến đấu! 8 xe hỗn chiến với hộp quà vũ khí và dải tăng tốc để tìm ra nhà vô địch sống sót cuối cùng.",
                GameSceneLoader.SCENE_CITY_CIRCUIT,
                new Color(1f, 0.85f, 0.1f),
                new Color(0.32f, 0.26f, 0.20f, 1f), // Road: Nền đá Đấu trường cổ đại
                new Color(0.95f, 0.75f, 0.15f, 1f), // Curb: Viền Vàng Hoàng Kim
                new Color(0.55f, 0.42f, 0.26f, 1f), // Shoulder: Cát đấu trường
                new Color(0.20f, 0.14f, 0.08f, 1f), // Background: Thành lũy Colosseum
                new Color(1f, 0.92f, 0.78f, 1f),    // Light: Đuốc đấu trường
                1.15f, 1.02f, 1.0f, TrackWeatherType.VolcanoEmbers
            )
        };

        public static List<TrackMetadata> GetTracksByCup(CupType cup)
        {
            return Tracks.FindAll(t => t.cup == cup);
        }

        public static TrackMetadata GetTrackById(string id)
        {
            if (string.IsNullOrEmpty(id)) return Tracks[0];
            return Tracks.Find(t => t.trackId == id) ?? Tracks[0];
        }

        /// <summary>
        /// Trả về TrackMetadata đang được kích hoạt hoặc tự động suy ra từ tên Scene hiện tại.
        /// </summary>
        public static TrackMetadata GetActiveOrSceneDefaultTrack(string activeSceneName)
        {
            if (!string.IsNullOrEmpty(ActiveTrackId))
            {
                var found = Tracks.Find(t => t.trackId == ActiveTrackId);
                if (found != null) return found;
            }

            if (!string.IsNullOrEmpty(activeSceneName))
            {
                if (activeSceneName.Contains("GrandPrix") || activeSceneName.Contains("Track03"))
                    return GetTrackById("track_03_grand_prix");
                if (activeSceneName.Contains("Industrial") || activeSceneName.Contains("Track02"))
                    return GetTrackById("track_02_industrial");
            }

            return GetTrackById("track_01_city");
        }
    }
}
