using System;
using System.Collections.Generic;
using UnityEngine;
using Worlzz.SceneManagement;

namespace Worlzz.GameModes
{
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

        public TrackMetadata(string id, string name, CupType c, string theme, string diff, int lapCount, string desc, string scene, Color col)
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
        }
    }

    /// <summary>
    /// Cơ sở dữ liệu danh mục toàn bộ 10 đường đua trong Worlzz Racing 2D:
    /// - 3 Giải Cúp lớn (Cúp Nấm, Cúp Hoa, Cúp Sao) mỗi cúp 3 chặng đua.
    /// - 1 Đấu trường sinh tử (Battle Colosseum).
    /// </summary>
    public static class TrackDatabase
    {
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
                "Đường phố hiện đại rực rỡ nắng vàng, lòng đường rộng rãi, các góc cua 90 độ thoai thoải lý tưởng cho người mới làm quen.",
                GameSceneLoader.SCENE_CITY_CIRCUIT,
                new Color(0.2f, 0.7f, 1f)
            ),
            new TrackMetadata(
                "track_04_sunset_bay",
                "Bờ Biển Hoàng Hôn (Sunset Bay)",
                CupType.MushroomCup,
                "Ven Biển Nhiệt Đới",
                "Dễ",
                3,
                "Cung đường uốn lượn dọc bờ cát vàng óng ả, rặng dừa đung đưa trong gió biển và góc cua chữ S mượt mà.",
                GameSceneLoader.SCENE_CITY_CIRCUIT,
                new Color(1f, 0.6f, 0.2f)
            ),
            new TrackMetadata(
                "track_05_neon_express",
                "Cao Tốc Neon Đêm (Neon Expressway)",
                CupType.MushroomCup,
                "Đô Thị Về Đêm",
                "Trung Bình",
                3,
                "Đại lộ nhiều làn xe sáng rực đèn neon cyberpunk với những đoạn thẳng tắp cho phép bung hết công suất Nitro.",
                GameSceneLoader.SCENE_CITY_CIRCUIT,
                new Color(0.9f, 0.2f, 1f)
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
                new Color(1f, 0.4f, 0.1f)
            ),
            new TrackMetadata(
                "track_06_desert_canyon",
                "Hẻm Núi Sa Mạc (Desert Canyon)",
                CupType.FlowerCup,
                "Sa Mạc Bão Cát",
                "Khó",
                3,
                "Hẻm núi cát cháy bỏng với mặt đường đất trơn trượt, cồn cát cao giảm tốc và bẫy đá sạt lở bất ngờ.",
                GameSceneLoader.SCENE_INDUSTRIAL,
                new Color(0.9f, 0.75f, 0.3f)
            ),
            new TrackMetadata(
                "track_07_arctic_glacier",
                "Sông Băng Bắc Cực (Arctic Glacier)",
                CupType.FlowerCup,
                "Băng Tuyết Vĩnh Cửu",
                "Khó",
                3,
                "Mặt băng trơn tuột khiến xe dễ dàng drift không kiểm soát. Yêu cầu kỹ năng nhấp nhả phanh điêu luyện.",
                GameSceneLoader.SCENE_INDUSTRIAL,
                new Color(0.6f, 0.9f, 1f)
            ),

            // === ⭐ STAR CUP (CÚP SAO) ===
            new TrackMetadata(
                "track_03_grand_prix",
                "Đường Đua F1 (Grand Prix Speedway)",
                CupType.StarCup,
                "Trường Đua F1 Quốc Tế",
                "Khó",
                3,
                "Đường đua chuyên nghiệp chuẩn F1 với lòng đường rộng 14m, vỉa hè curbs sọc đỏ trắng, khán đài sôi động và góc cua Hairpin gắt.",
                GameSceneLoader.SCENE_GRAND_PRIX,
                new Color(0.2f, 1f, 0.5f)
            ),
            new TrackMetadata(
                "track_08_cyber_highway",
                "Xa Lộ Không Gian (Cyberpunk Highway)",
                CupType.StarCup,
                "Viễn Tưởng 2077",
                "Cực Khó",
                3,
                "Đường đua lơ lửng trên không trung giữa các tòa chọc trời neon, không có rào chắn ở một số góc cua nguy hiểm.",
                GameSceneLoader.SCENE_GRAND_PRIX,
                new Color(0.1f, 0.9f, 0.9f)
            ),
            new TrackMetadata(
                "track_09_volcano_ring",
                "Vành Đai Núi Lửa (Volcano Ring)",
                CupType.StarCup,
                "Núi Lửa Nham Thạch",
                "Cực Khó",
                3,
                "Cung đường bao quanh miệng núi lửa đang phun trào với những vũng dung nham sôi sục thiêu rụi bất kỳ xe nào sẩy chân.",
                GameSceneLoader.SCENE_GRAND_PRIX,
                new Color(1f, 0.2f, 0.2f)
            ),

            // === ⚔️ SPECIAL ARENA (ĐẤU TRƯỜNG SINH TỬ) ===
            new TrackMetadata(
                "arena_01_colosseum",
                "Đấu Trường Sinh Tử (Battle Colosseum)",
                CupType.SpecialArena,
                "Đấu Trường La Mã",
                "Đấu Trường",
                0, // Không tính vòng
                "Đấu trường khép kín không vạch đích! 8 xe chiến đấu hỗn loạn với hộp quà rơi liên tục trong 3 phút để tìm ra kẻ sống sót cuối cùng.",
                GameSceneLoader.SCENE_CITY_CIRCUIT,
                new Color(1f, 0.85f, 0.1f)
            )
        };

        public static List<TrackMetadata> GetTracksByCup(CupType cup)
        {
            return Tracks.FindAll(t => t.cup == cup);
        }

        public static TrackMetadata GetTrackById(string id)
        {
            return Tracks.Find(t => t.trackId == id) ?? Tracks[0];
        }
    }
}

