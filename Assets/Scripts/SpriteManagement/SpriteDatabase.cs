using System;
using System.Collections.Generic;
using UnityEngine;

namespace Worlzz.Sprites
{
    public enum DriverMood
    {
        Idle = 0,
        Win = 1,
        Hurt = 2
    }

    public enum PropType
    {
        TrafficCone = 0,
        OilDrum = 1,
        TireStack = 2,
        RoadBarrier = 3,
        OilPuddle = 4,
        WoodenCrate = 5,
        SpeedSign = 6,
        StreetLight = 7
    }

    public enum MarkingType
    {
        ArrowStraight = 0,
        ArrowCurve = 1,
        FinishLine = 2,
        RoadDashes = 3
    }

    /// <summary>
    /// Cơ sở dữ liệu tập trung quản lý toàn bộ hệ thống Sprites Mini Pixel Pack 2:
    /// - 9 mẫu xe đua pixel art với hệ thống 8 góc xoay đa hướng
    /// - 5 nhân vật lái xe đại diện (Carrot, Cherry, Cop, Lemon, Slime) với 3 trạng thái (Idle, Win, Hurt)
    /// - Toàn bộ đạo cụ đường đua (Chóp nón, Vỏ lốp, Thùng dầu, Rào chắn, Vũng dầu, Hòm gỗ)
    /// - Vạch kẻ đường, vạch đích ca-rô, biển báo
    /// - Cảnh quan môi trường (Mùa hè, Sa mạc, Mùa đông)
    /// - Giao diện HUD retro (Chữ số tốc độ pixel, biểu tượng hư hại)
    /// </summary>
    public static class SpriteDatabase
    {
        public static readonly string[] CarNames = new string[]
        {
            "Red Turbo",
            "Blue Streak",
            "Green Viper",
            "Yellow Hornet",
            "Police Cruiser",
            "Orange Comet",
            "Olive Drifter",
            "Royal Blue",
            "Pink Cruiser"
        };

        public static readonly string[] AvatarNames = new string[]
        {
            "Lemon",
            "Cherry",
            "Cop",
            "Carrot",
            "Slime"
        };

        // Cache
        private static bool isInitialized = false;
        private static List<Sprite> carUpSprites = new List<Sprite>();
        private static Dictionary<int, Sprite[]> carDirectionalMap = new Dictionary<int, Sprite[]>();
        private static Dictionary<string, Sprite[]> avatarMap = new Dictionary<string, Sprite[]>();
        private static Dictionary<PropType, Sprite> propMap = new Dictionary<PropType, Sprite>();
        private static Dictionary<MarkingType, Sprite> markingMap = new Dictionary<MarkingType, Sprite>();
        private static Dictionary<string, Sprite[]> sceneryMap = new Dictionary<string, Sprite[]>();
        private static Sprite[] speedDigits = new Sprite[10];
        private static Sprite damageNormal;
        private static Sprite damageCritical;

        public static int CarCount
        {
            get
            {
                EnsureLoaded();
                return carUpSprites.Count;
            }
        }
        public static int AvatarCount => AvatarNames.Length;

        public static void EnsureLoaded()
        {
            if (isInitialized) return;
            isInitialized = true;

            LoadCars();
            LoadAvatars();
            LoadProps();
            LoadScenery();
            LoadUI();
        }

        private static void LoadCars()
        {
            carUpSprites.Clear();
            carDirectionalMap.Clear();

            string[] playerFiles = new string[] { "Player_red", "Player_blue", "Player_green", "Player_yellow", "Police" };
            int carIndex = 0;

            foreach (var f in playerFiles)
            {
                Sprite[] dirSprites = LoadSpritesSafe($"MiniPixelPack2/Cars/{f}");
                if (dirSprites != null && dirSprites.Length >= 8)
                {
                    // Sắp xếp đúng chuẩn 8 hướng:
                    // 0=Up (Tiến), 1=UpRight, 2=Right, 3=DownRight, 4=Down, 5=DownLeft, 6=Left, 7=UpLeft
                    Sprite[] orderedDirs = new Sprite[8];
                    for (int i = 0; i < dirSprites.Length; i++)
                    {
                        Sprite s = dirSprites[i];
                        string sName = s.name.ToLower();
                        if (sName.EndsWith("_up")) orderedDirs[0] = s;
                        else if (sName.EndsWith("_upright")) orderedDirs[1] = s;
                        else if (sName.EndsWith("_right")) orderedDirs[2] = s;
                        else if (sName.EndsWith("_downright")) orderedDirs[3] = s;
                        else if (sName.EndsWith("_down")) orderedDirs[4] = s;
                        else if (sName.EndsWith("_downleft")) orderedDirs[5] = s;
                        else if (sName.EndsWith("_left")) orderedDirs[6] = s;
                        else if (sName.EndsWith("_upleft")) orderedDirs[7] = s;
                    }

                    // Fallback theo tọa độ X nếu tên sprite không kết thúc bằng hậu tố chuẩn
                    for (int i = 0; i < 8; i++)
                    {
                        if (orderedDirs[i] == null)
                        {
                            foreach (var s in dirSprites)
                            {
                                int col = Mathf.RoundToInt(s.rect.x / 16f);
                                if (col == i) { orderedDirs[i] = s; break; }
                            }
                        }
                    }

                    // Sprite hướng tiến (UP) chuẩn xác
                    Sprite upSprite = orderedDirs[0];
                    if (upSprite == null)
                    {
                        foreach (var s in dirSprites)
                        {
                            if (s.name.ToLower().EndsWith("_up")) { upSprite = s; break; }
                        }
                    }
                    if (upSprite == null) upSprite = dirSprites[0];

                    carUpSprites.Add(upSprite);
                    carDirectionalMap[carIndex] = orderedDirs;
                }
                carIndex++;
            }

            // NPC cars (16 sprites: 4 models x 4 directions)
            Sprite[] npcSprites = LoadSpritesSafe("MiniPixelPack2/Cars/NPC_cars");
            if (npcSprites != null && npcSprites.Length >= 16)
            {
                string[] npcModels = new string[] { "NPC_Orange", "NPC_Green", "NPC_Blue", "NPC_Pink" };
                for (int m = 0; m < npcModels.Length; m++)
                {
                    string model = npcModels[m];
                    // 4 hướng: 0=Up, 1=Right, 2=Down, 3=Left
                    Sprite[] modelDirs = new Sprite[4];
                    for (int i = 0; i < npcSprites.Length; i++)
                    {
                        Sprite s = npcSprites[i];
                        if (s.name.StartsWith(model, StringComparison.OrdinalIgnoreCase))
                        {
                            string sName = s.name.ToLower();
                            if (sName.EndsWith("_up")) modelDirs[0] = s;
                            else if (sName.EndsWith("_right")) modelDirs[1] = s;
                            else if (sName.EndsWith("_down")) modelDirs[2] = s;
                            else if (sName.EndsWith("_left")) modelDirs[3] = s;
                        }
                    }

                    Sprite upSprite = modelDirs[0];
                    if (upSprite == null)
                    {
                        foreach (var s in npcSprites)
                        {
                            if (s.name.StartsWith(model, StringComparison.OrdinalIgnoreCase) && s.name.ToLower().EndsWith("_up"))
                            {
                                upSprite = s;
                                break;
                            }
                        }
                    }
                    if (upSprite == null) upSprite = npcSprites[m * 4];

                    carUpSprites.Add(upSprite);
                    carDirectionalMap[carIndex] = modelDirs;
                    carIndex++;
                }
            }
        }

        private static void LoadAvatars()
        {
            avatarMap.Clear();
            foreach (var name in AvatarNames)
            {
                Sprite[] sprites = LoadSpritesSafe($"MiniPixelPack2/Player sprite icons/{name}");
                if (sprites != null && sprites.Length >= 3)
                {
                    avatarMap[name] = sprites; // [0]=Idle, [1]=Win, [2]=Hurt
                }
            }
        }

        private static void LoadProps()
        {
            propMap.Clear();
            Sprite[] misc = LoadSpritesSafe("MiniPixelPack2/Props/Misc_props");
            if (misc != null)
            {
                for (int i = 0; i < misc.Length && i < 8; i++)
                {
                    propMap[(PropType)i] = misc[i];
                }
            }

            markingMap.Clear();
            Sprite[] marks = LoadSpritesSafe("MiniPixelPack2/Props/Road_markings");
            if (marks != null)
            {
                for (int i = 0; i < marks.Length && i < 4; i++)
                {
                    markingMap[(MarkingType)i] = marks[i];
                }
            }
        }

        private static void LoadScenery()
        {
            sceneryMap.Clear();
            sceneryMap["Summer"] = LoadSpritesSafe("MiniPixelPack2/Levels/Summer_details");
            sceneryMap["Desert"] = LoadSpritesSafe("MiniPixelPack2/Levels/Desert_details");
            sceneryMap["Winter"] = LoadSpritesSafe("MiniPixelPack2/Levels/Winter_details");
        }

        private static void LoadUI()
        {
            Sprite[] digits = LoadSpritesSafe("MiniPixelPack2/UI/Speed_indicator_numbers");
            if (digits != null)
            {
                for (int i = 0; i < digits.Length && i < 10; i++)
                {
                    speedDigits[i] = digits[i];
                }
            }

            Sprite[] dmgs = LoadSpritesSafe("MiniPixelPack2/UI/Damage_indicator");
            if (dmgs != null && dmgs.Length >= 2)
            {
                damageNormal = dmgs[0];
                damageCritical = dmgs[1];
            }
        }

        private static Sprite[] LoadSpritesSafe(string resourcePath)
        {
            Sprite[] list = Resources.LoadAll<Sprite>(resourcePath);
            if (list == null || list.Length == 0)
            {
                // Fallback thử với tên kèm định dạng (nếu tên file có đuôi kích thước)
                list = Resources.LoadAll<Sprite>($"{resourcePath} (16 x 16)");
                if (list == null || list.Length == 0)
                {
                    list = Resources.LoadAll<Sprite>($"{resourcePath} (32 x 32)");
                }
                if (list == null || list.Length == 0)
                {
                    list = Resources.LoadAll<Sprite>($"{resourcePath} (8 x 8)");
                }
            }
            return list;
        }

        /// <summary>
        /// Lấy Sprite mặc định (hướng về phía trước Up) của xe theo chỉ số mẫu.
        /// </summary>
        public static Sprite GetCarSprite(int carIndex)
        {
            EnsureLoaded();
            if (carUpSprites.Count == 0) return null;
            int clamped = Mathf.Clamp(carIndex, 0, carUpSprites.Count - 1);
            return carUpSprites[clamped];
        }

        /// <summary>
        /// Lấy mảng Sprite đa hướng (8 hướng hoặc 4 hướng) của xe.
        /// </summary>
        public static Sprite[] GetCarDirectionalSprites(int carIndex)
        {
            EnsureLoaded();
            if (carDirectionalMap.TryGetValue(carIndex, out var dirs))
            {
                return dirs;
            }
            return null;
        }

        /// <summary>
        /// Lấy Sprite avatar đại diện của nhân vật theo tâm trạng (Idle, Win, Hurt).
        /// </summary>
        public static Sprite GetAvatarSprite(int avatarIndex, DriverMood mood)
        {
            EnsureLoaded();
            int idx = Mathf.Clamp(avatarIndex, 0, AvatarNames.Length - 1);
            string name = AvatarNames[idx];
            if (avatarMap.TryGetValue(name, out var moods))
            {
                int moodIdx = Mathf.Clamp((int)mood, 0, moods.Length - 1);
                return moods[moodIdx];
            }
            return null;
        }

        /// <summary>
        /// Lấy Sprite đạo cụ đường đua (Cone, Tire, Oil Drum, Crate, Barrier).
        /// </summary>
        public static Sprite GetPropSprite(PropType type)
        {
            EnsureLoaded();
            if (propMap.TryGetValue(type, out var s)) return s;
            return null;
        }

        /// <summary>
        /// Lấy Sprite vạch kẻ đường hoặc vạch đích ca-rô.
        /// </summary>
        public static Sprite GetRoadMarking(MarkingType type)
        {
            EnsureLoaded();
            if (markingMap.TryGetValue(type, out var s)) return s;
            return null;
        }

        /// <summary>
        /// Lấy Sprite chữ số tốc độ retro (0..9).
        /// </summary>
        public static Sprite GetSpeedDigit(int digit)
        {
            EnsureLoaded();
            int clamped = Mathf.Clamp(digit, 0, 9);
            return speedDigits[clamped];
        }

        /// <summary>
        /// Lấy biểu tượng cảnh báo hư hại (Damage Indicator).
        /// </summary>
        public static Sprite GetDamageIndicator(bool isCritical)
        {
            EnsureLoaded();
            return isCritical ? damageCritical : damageNormal;
        }
    }
}
