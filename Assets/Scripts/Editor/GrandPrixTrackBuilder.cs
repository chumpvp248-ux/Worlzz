using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Worlzz.AI;
using Worlzz.Camera;
using Worlzz.Car;
using Worlzz.Combat;
using Worlzz.Environment;
using Worlzz.Minimap;
using Worlzz.Race;
using Worlzz.SceneManagement;
using Worlzz.Sprites;
using Worlzz.UI;

namespace Worlzz.Editor
{
    /// <summary>
    /// Builder chuyên dụng kiến tạo Bản đồ Đua Grand Prix (Track 03)
    /// chuẩn xác 100% theo layout hình ảnh mẫu và sử dụng toàn bộ Sprite chính Mini Pixel Pack 2:
    /// - Đoạn thẳng xuất phát phía Nam với vạch đích cờ ca-rô (Marking_FinishLine) và Starting Grid 8 xe.
    /// - Vạch kẻ tim đường đứt đoạn (Marking_RoadDashes) và mũi tên báo cua (Marking_ArrowTurn/Straight).
    /// - Tòa nhà Pit Stop & Gas Station chính (Summer_gas_station) và nhà điều hành mái đỏ.
    /// - Bãi đỗ xe trung tâm Paddock "0 0 0 0" có xe NPC trưng bày đậu trong các ô.
    /// - Gờ giảm tốc sọc đỏ trắng (Curbs) tại 9 góc cua đặc trưng (Hairpin, Chicane, Sweepers).
    /// - Rừng cây xanh pixel art (Summer_Tree, Summer_Bush, Summer_Flowers, Summer_Grass).
    /// - Đạo cụ an toàn đường đua: Chồng lốp (Prop_TireStack), Chóp nón (Prop_TrafficCone), Rào chắn (Prop_RoadBarrier), Đèn đường (Prop_StreetLight).
    /// - Tích hợp đầy đủ Checkpoints, Waypoints cho AI Bots, Spawn Points và Standalone Tester.
    /// </summary>
    [InitializeOnLoad]
    public static class GrandPrixTrackBuilder
    {
        private const string SCENES_DIR = "Assets/Scenes";
        private const string SPRITES_DIR = "Assets/Sprites";
        private const string PREFABS_DIR = "Assets/Prefabs";
        private const string MINI_PIXEL_DIR = "Assets/MiniPixelPack2";
        public const string SCENE_NAME = "Track03_GrandPrix";
        public const string SCENE_PATH = "Assets/Scenes/Track03_GrandPrix.unity";

        static GrandPrixTrackBuilder()
        {
            EditorApplication.delayCall += CheckAndBuild;
            EditorApplication.playModeStateChanged += (state) =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    CheckAndBuild();
                }
            };
        }

        private static void CheckAndBuild()
        {
            if (!SessionState.GetBool("GrandPrixTrackBuilt_V5", false) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool("GrandPrixTrackBuilt_V5", true);
                BuildGrandPrixScene();
            }
        }

        #region Sprite Loading Helpers
        public static Sprite GetMiniPixelSprite(string relativePath, string spriteName)
        {
            string fullPath = $"{MINI_PIXEL_DIR}/{relativePath}.png";
            var assets = AssetDatabase.LoadAllAssetsAtPath(fullPath);
            if (assets != null)
            {
                foreach (var obj in assets)
                {
                    if (obj is Sprite s && s.name == spriteName) return s;
                }
            }

            // Fallback: Tìm qua Resources
            var resSprites = Resources.LoadAll<Sprite>($"MiniPixelPack2/{relativePath}");
            if (resSprites != null)
            {
                foreach (var s in resSprites)
                {
                    if (s.name == spriteName) return s;
                }
            }
            return null;
        }

        public static Sprite GetSingleSprite(string relativePath)
        {
            string fullPath = $"{MINI_PIXEL_DIR}/{relativePath}.png";
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(fullPath);
            if (s != null) return s;
            return Resources.Load<Sprite>($"MiniPixelPack2/{relativePath}");
        }
        #endregion

        [MenuItem("Worlzz/🏎️ Build Grand Prix Map (Main Sprites Pack)")]
        public static void BuildGrandPrixScene()
        {
            Debug.Log("[GrandPrixTrackBuilder] Bắt đầu khởi dựng Bản đồ Grand Prix Circuit từ Sprites chính Mini Pixel Pack 2...");

            if (!Directory.Exists(SPRITES_DIR)) Directory.CreateDirectory(SPRITES_DIR);
            if (!Directory.Exists(SCENES_DIR)) Directory.CreateDirectory(SCENES_DIR);

            GenerateProceduralGrandPrixSprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var scene = File.Exists(SCENE_PATH)
                ? EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            foreach (var root in scene.GetRootGameObjects())
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            // 1. Camera chính (Main Camera)
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 10f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.36f, 0.49f, 0.12f, 1f); // Xanh cỏ pixel art tự nhiên (#5C7C1E)
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<SmoothFollowCamera2D>();
            camObj.transform.position = new Vector3(15f, -52f, -10f); // Tập trung vạch xuất phát

            // 2. Global Light 2D
            GameObject lightObj = new GameObject("Global Light 2D");
            var light2D = lightObj.AddComponent<Light2D>();
            light2D.lightType = Light2D.LightType.Global;
            light2D.intensity = 1.15f;
            light2D.color = new Color(1f, 0.99f, 0.96f);

            // 3. EventSystem
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<InputSystemUIInputModule>();

            // 4. Race Managers
            GameObject raceMgrObj = new GameObject("RaceManager");
            raceMgrObj.AddComponent<NetworkObject>();
            var raceManager = raceMgrObj.AddComponent<RaceManager>();
            raceMgrObj.AddComponent<PlayerHUDController>();
            raceMgrObj.AddComponent<PostRaceUI>();
            raceMgrObj.AddComponent<TrackEnvironmentManager>();

            // 5. Minimap Camera (Quan sát toàn bộ sa bàn 240x150)
            GameObject minimapObj = new GameObject("Minimap_Camera");
            var mmCam = minimapObj.AddComponent<UnityEngine.Camera>();
            mmCam.orthographic = true;
            mmCam.orthographicSize = 82f;
            mmCam.clearFlags = CameraClearFlags.Color;
            mmCam.backgroundColor = new Color(0.36f, 0.49f, 0.12f, 1f);
            mmCam.depth = -2;
            minimapObj.AddComponent<MinimapController>();
            minimapObj.transform.position = new Vector3(0f, 6f, -15f);

            // 6. Nhóm Môi trường
            GameObject envRoot = new GameObject("TrackEnvironment");

            // Mặt sân cỏ nền (Grass Turf Backdrop)
            GameObject bgObj = new GameObject("Background_Grass");
            bgObj.transform.SetParent(envRoot.transform, false);
            var bgSr = bgObj.AddComponent<SpriteRenderer>();
            bgSr.sprite = LoadSpriteSafe($"{SPRITES_DIR}/GrandPrix_GrassBackdrop.png");
            bgSr.sortingOrder = -30;
            bgObj.transform.position = new Vector3(0f, 6f, 1f);
            bgObj.transform.localScale = new Vector3(255f, 165f, 1f);

            // 7. Tọa độ Tim đường đua & Tạo đường đua (Road, Curbs, Sand)
            Vector3[] controlPoints = GetGrandPrixControlPoints();
            Vector3[] splinePoints = GenerateSmoothCatmullRomLoop(controlPoints, 4);

            CreateGrandPrixRoadVisuals(envRoot.transform, splinePoints);

            // 8. Vạch Đích & Lưới Xuất Phát & Mũi tên chỉ đường
            CreateStartFinishVisuals(envRoot.transform, new Vector3(15f, -52f, 0f));
            CreateRoadDirectionalArrows(envRoot.transform, splinePoints);

            // 9. Điểm Xuất Phát (TrackSpawnPoints - 8 Slots)
            GameObject spawnRoot = new GameObject("TrackSpawnPoints");
            var spawnComp = spawnRoot.AddComponent<TrackSpawnPoints>();
            Transform[] spawnArr = new Transform[8];
            Quaternion spawnRot = Quaternion.Euler(0, 0, -90); // Hướng đầu xe về phía Đông (+X)
            for (int i = 0; i < 8; i++)
            {
                GameObject pt = new GameObject($"SpawnSlot_{i + 1}");
                pt.transform.SetParent(spawnRoot.transform);
                int col = i % 2; // 0: hàng trên (-49.5), 1: hàng dưới (-54.5)
                int row = i / 2; // từ 0 đến 3 (lùi dần về phía Tây)
                float posX = 2f - (row * 6.5f) - (col * 3.0f);
                float posY = (col == 0) ? -49.5f : -54.5f;
                pt.transform.position = new Vector3(posX, posY, 0f);
                pt.transform.rotation = spawnRot;
                spawnArr[i] = pt.transform;
            }
            SerializedObject spawnSo = new SerializedObject(spawnComp);
            SerializedProperty pointsProp = spawnSo.FindProperty("spawnPoints");
            pointsProp.ClearArray();
            for (int i = 0; i < 8; i++)
            {
                pointsProp.InsertArrayElementAtIndex(i);
                pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = spawnArr[i];
            }
            spawnSo.ApplyModifiedPropertiesWithoutUndo();

            // 10. Waypoints cho AI (120 điểm mốc theo tim đường đua)
            GameObject waypointsRoot = new GameObject("TrackWaypoints");
            var wpComp = waypointsRoot.AddComponent<TrackWaypoints>();
            int wpCount = 120;
            Transform[] wpArr = new Transform[wpCount];
            for (int i = 0; i < wpCount; i++)
            {
                float t = (float)i / wpCount;
                int splineIdx = Mathf.FloorToInt(t * splinePoints.Length) % splinePoints.Length;
                GameObject wp = new GameObject($"WP_{i:D3}");
                wp.transform.SetParent(waypointsRoot.transform);
                wp.transform.position = splinePoints[splineIdx];
                wpArr[i] = wp.transform;
            }
            SerializedObject wpSo = new SerializedObject(wpComp);
            SerializedProperty wpProp = wpSo.FindProperty("waypoints");
            wpProp.ClearArray();
            for (int i = 0; i < wpCount; i++)
            {
                wpProp.InsertArrayElementAtIndex(i);
                wpProp.GetArrayElementAtIndex(i).objectReferenceValue = wpArr[i];
            }
            wpSo.ApplyModifiedPropertiesWithoutUndo();

            // 11. Checkpoints kiểm soát vòng đua (16 checkpoints)
            GameObject cpRoot = new GameObject("TrackCheckpoints");
            int cpCount = 16;
            for (int i = 0; i < cpCount; i++)
            {
                float t = (float)i / cpCount;
                int idx = Mathf.FloorToInt(t * splinePoints.Length) % splinePoints.Length;
                Vector3 pos = splinePoints[idx];

                Vector3 pPrev = splinePoints[(idx - 1 + splinePoints.Length) % splinePoints.Length];
                Vector3 pNext = splinePoints[(idx + 1) % splinePoints.Length];
                Vector3 forward = (pNext - pPrev).normalized;
                float angle = Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg;

                GameObject cp = new GameObject($"Checkpoint_{i:D2}");
                cp.transform.SetParent(cpRoot.transform);
                cp.transform.position = pos;
                cp.transform.rotation = Quaternion.Euler(0, 0, angle);

                var box = cp.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(2.5f, 18.0f); // Phủ trọn bề ngang 14m đường + 2 bên lề

                var chkComp = cp.AddComponent<TrackCheckpoint>();
                chkComp.SetIndex(i);
                SerializedObject cpSo = new SerializedObject(chkComp);
                cpSo.FindProperty("checkpointIndex").intValue = i;
                cpSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 12. Công trình kiến trúc, Paddock, Cây xanh & Đạo cụ từ Mini Pixel Pack 2
            CreateAllBuildingsAndScenery(envRoot.transform, splinePoints);

            // 13. Đạo cụ an toàn (Chồng lốp, Chóp nón, Rào chắn)
            CreateSafetyPropsAndBarriers(envRoot.transform, splinePoints);

            // 13b. Biển báo Chevron chỉ hướng cỡ lớn tại các góc cua
            CreateChevronTurnSigns(envRoot.transform, splinePoints);

            // 14. Vật phẩm vũ khí (ItemBox), Hòm gỗ & Dải Tăng Tốc Zing Speed (SpeedBoostPad)
            SpawnTrackItemsAndCrates(envRoot.transform, splinePoints);
            CreateGrandPrixBoostPads(envRoot.transform, splinePoints);

            // 15. Tường bao chống văng xe khỏi bản đồ (Map Boundaries)
            CreateMapBoundaries(envRoot.transform);

            // Lưu Scene
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            UpdateBuildSettingsWithTrack03();

            Debug.Log($"[GrandPrixTrackBuilder] Hoàn tất kiến tạo {SCENE_NAME} chuẩn pixel art từ Sprites chính!");
        }

        #region 1. Procedural Texture Generation for Track Surfaces
        public static void GenerateProceduralGrandPrixSprites()
        {
            // A. Nền cỏ xanh lá phong cách pixel art tự nhiên (#5C7C1E)
            CreateProceduralTexture($"{SPRITES_DIR}/GrandPrix_GrassBackdrop.png", 64, 64, (x, y) =>
            {
                int noise = ((x * 17 + y * 31) ^ (x * y * 7)) % 100;
                float r = 0.36f + (noise * 0.0004f);
                float g = 0.49f + (noise * 0.0006f);
                float b = 0.12f + (noise * 0.0003f);
                return new Color(r, g, b, 1f);
            });

            // B. Mặt đường nhựa Asphalt hạt mịn pixel art (#303338)
            CreateProceduralTexture($"{SPRITES_DIR}/GrandPrix_AsphaltTile.png", 32, 32, (x, y) =>
            {
                int n = ((x * 13 + y * 29) ^ (x * 7)) % 40;
                float val = 0.20f + (n * 0.001f);
                return new Color(val, val + 0.01f, val + 0.02f, 1f);
            });

            // C. Gờ giảm tốc sọc đỏ trắng (Red/White Curbs) 32x16
            CreateProceduralTexture($"{SPRITES_DIR}/GrandPrix_CurbStriped.png", 32, 16, (x, y) =>
            {
                bool isRed = (x / 8) % 2 == 0;
                return isRed ? new Color(0.86f, 0.16f, 0.16f, 1f) : new Color(0.96f, 0.96f, 0.96f, 1f);
            });

            // D. Vạch tim đường đứt đoạn (White Dashed Line) 64x8
            CreateProceduralTexture($"{SPRITES_DIR}/GrandPrix_RoadDashed.png", 64, 8, (x, y) =>
            {
                if (y < 2 || y > 5) return Color.clear;
                bool isDash = (x >= 8 && x <= 48);
                return isDash ? new Color(0.95f, 0.95f, 0.95f, 0.95f) : Color.clear;
            });

            // E. Biển báo mũi tên chỉ hướng góc cua (Chevron Turn Sign) 32x32
            CreateProceduralTexture($"{SPRITES_DIR}/GrandPrix_ChevronSign.png", 32, 32, (x, y) =>
            {
                // Viền kim loại đen ngoài cùng
                if (x == 0 || x == 31 || y == 0 || y == 31)
                    return new Color(0.12f, 0.12f, 0.15f, 1f);

                // Nền vàng phản quang thể thao (#FDD835)
                Color bgYellow = new Color(0.99f, 0.85f, 0.21f, 1f);

                // 2 mũi tên chevron >> màu đen đậm
                float d = Mathf.Abs(y - 15.5f);
                float peak1 = 12f + 5f - (d * 0.6f);
                float peak2 = 22f + 5f - (d * 0.6f);

                bool isChevron1 = (x >= (peak1 - 3.2f) && x <= peak1);
                bool isChevron2 = (x >= (peak2 - 3.2f) && x <= peak2);

                if (isChevron1 || isChevron2)
                    return new Color(0.12f, 0.12f, 0.14f, 1f);

                return bgYellow;
            });

            // F. Dải tăng tốc Zing Speed (SpeedBoostPad Chevron 64x32)
            CreateProceduralTexture($"{SPRITES_DIR}/SpeedBoostPad_Chevron.png", 64, 32, (x, y) =>
            {
                if (y < 2 || y >= 30)
                    return new Color(0.15f, 0.90f, 1f, 0.95f);

                float dy = Mathf.Abs(y - 15.5f);
                for (int c = 0; c < 3; c++)
                {
                    float peakX = 16f + c * 18f - dy * 0.75f;
                    if (x >= peakX - 5f && x <= peakX)
                    {
                        if (x >= peakX - 3f && x <= peakX - 1f)
                            return new Color(1f, 0.95f, 0.30f, 1f);
                        return Color.white;
                    }
                }
                return new Color(0.08f, 0.14f, 0.24f, 0.92f);
            });
        }

        private static void CreateProceduralTexture(string path, int width, int height, Func<int, int, Color> colorFunc)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    tex.SetPixel(x, y, colorFunc(x, y));
                }
            }
            tex.Apply();
            byte[] bytes = tex.EncodeToPNG();
            File.WriteAllBytes(path, bytes);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point; // Crisp Pixel Art
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
        }

        private static Sprite LoadSpriteSafe(string path)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        #endregion

        #region 2. Track Coordinates & Spline Math
        private static Vector3[] GetGrandPrixControlPoints()
        {
            return new Vector3[]
            {
                // Đoạn thẳng chính phía Nam (Main Straight):
                new Vector3(15f, -52f, 0f),    // [00] Vạch xuất phát / Đích
                new Vector3(45f, -52f, 0f),    // [01]
                new Vector3(68f, -52f, 0f),    // [02] Bắt đầu vào góc cua số 1

                // Góc cua số 1 (Turn 1 - Vòng cung Đông Nam):
                new Vector3(88f, -48f, 0f),    // [03]
                new Vector3(104f, -36f, 0f),   // [04]
                new Vector3(107f, -20f, 0f),   // [05] Đỉnh vòng cung Đông Nam
                new Vector3(98f, -6f, 0f),     // [06]
                new Vector3(84f, 4f, 0f),      // [07] Thoát cua hướng Tây Bắc

                // Đoạn thẳng chéo hướng về vòng xoắn nội đồng (Infield Loop):
                new Vector3(66f, 15f, 0f),     // [08]
                new Vector3(50f, 23f, 0f),     // [09]

                // Góc cua số 2 (Turn 2 - Cua gắt Hairpin nội đồng 180 độ quay về Đông Bắc):
                new Vector3(36f, 26f, 0f),     // [10] Vào cua Hairpin
                new Vector3(25f, 16f, 0f),     // [11] Đỉnh cua Hairpin
                new Vector3(28f, 4f, 0f),      // [12] Thoát cua Hairpin
                new Vector3(44f, -1f, 0f),     // [13]

                // Tăng tốc hướng về góc cua Đông Bắc:
                new Vector3(64f, 5f, 0f),      // [14]
                new Vector3(82f, 15f, 0f),     // [15]
                new Vector3(96f, 28f, 0f),     // [16]

                // Góc cua số 3 (Turn 3 - Vòng cung lớn Đông Bắc Sweeper):
                new Vector3(106f, 42f, 0f),    // [17]
                new Vector3(104f, 56f, 0f),    // [18] Đỉnh vòng cung Đông Bắc
                new Vector3(90f, 66f, 0f),     // [19]
                new Vector3(72f, 68f, 0f),     // [20]

                // Đoạn thẳng phía Bắc & Đổ dốc vào Chicane trung tâm:
                new Vector3(52f, 64f, 0f),     // [21]
                new Vector3(36f, 55f, 0f),     // [22]
                new Vector3(22f, 44f, 0f),     // [23]
                new Vector3(12f, 30f, 0f),     // [24] Chicane giữa bãi đỗ xe và công trình Bắc

                // Đổi hướng uốn lượn xuống phía Nam:
                new Vector3(3f, 14f, 0f),      // [25]
                new Vector3(-4f, -1f, 0f),     // [26]
                new Vector3(-16f, -12f, 0f),   // [27]

                // Góc cua số 4 (Turn 4 - Hairpin hướng Tây vòng lên Tây Bắc):
                new Vector3(-32f, -17f, 0f),   // [28]
                new Vector3(-46f, -12f, 0f),   // [29]
                new Vector3(-51f, 0f, 0f),     // [30] Đỉnh cua Hairpin Tây
                new Vector3(-45f, 14f, 0f),    // [31] Thoát cua Hairpin
                new Vector3(-34f, 26f, 0f),    // [32]

                // Leo dốc Tây Bắc lên góc cua phía Tây:
                new Vector3(-28f, 38f, 0f),    // [33]
                new Vector3(-38f, 50f, 0f),    // [34]
                new Vector3(-54f, 61f, 0f),    // [35]

                // Góc cua số 5 (Turn 5 - Cua vòng Tây Bắc):
                new Vector3(-74f, 65f, 0f),    // [36] Đỉnh góc cua Tây Bắc
                new Vector3(-92f, 58f, 0f),    // [37]
                new Vector3(-102f, 46f, 0f),   // [38]

                // Đoạn uốn lượn S dọc bờ Tây xuống Nam:
                new Vector3(-105f, 30f, 0f),   // [39]
                new Vector3(-98f, 14f, 0f),    // [40]
                new Vector3(-86f, 0f, 0f),     // [41]
                new Vector3(-84f, -14f, 0f),   // [42]
                new Vector3(-92f, -28f, 0f),   // [43]
                new Vector3(-100f, -40f, 0f),  // [44]

                // Góc cua số 6 (Turn 6 - Nhập vào đường thẳng xuất phát):
                new Vector3(-94f, -50f, 0f),   // [45]
                new Vector3(-78f, -52f, 0f),   // [46] Nhập thẳng hoàn hảo vào đường xuất phát
                new Vector3(-40f, -52f, 0f),   // [47]
                new Vector3(-10f, -52f, 0f)    // [48] Tiến vào lưới xuất phát
            };
        }

        public static Vector3[] GenerateSmoothCatmullRomLoop(Vector3[] pts, int subdivisions)
        {
            int n = pts.Length;
            List<Vector3> smooth = new List<Vector3>(n * subdivisions);
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = pts[(i - 1 + n) % n];
                Vector3 p1 = pts[i];
                Vector3 p2 = pts[(i + 1) % n];
                Vector3 p3 = pts[(i + 2) % n];

                for (int s = 0; s < subdivisions; s++)
                {
                    float t = (float)s / subdivisions;
                    Vector3 pt = 0.5f * (
                        (2f * p1) +
                        (-p0 + p2) * t +
                        (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) +
                        (-p0 + 3f * p1 - 3f * p2 + p3) * (t * t * t)
                    );
                    smooth.Add(pt);
                }
            }
            return smooth.ToArray();
        }
        #endregion

        #region 3. Track Visuals (Road, Shoulder Sand, Curbs, Markings)
        private static void CreateGrandPrixRoadVisuals(Transform parent, Vector3[] spline)
        {
            Shader unlit2D = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (unlit2D == null) unlit2D = Shader.Find("Sprites/Default");

            // A. Dải cát ven đường (Sand Run-off Shoulder - Rộng 19m, Tầng -22)
            GameObject sandObj = new GameObject("Racetrack_SandShoulder");
            sandObj.transform.SetParent(parent, false);
            var slr = sandObj.AddComponent<LineRenderer>();
            slr.useWorldSpace = true;
            slr.loop = true;
            slr.numCornerVertices = 6;
            slr.numCapVertices = 6;
            slr.startWidth = 19f;
            slr.endWidth = 19f;
            slr.sortingOrder = -22;
            Material sandMat = new Material(unlit2D);
            sandMat.color = new Color(0.90f, 0.83f, 0.65f, 1f); // Cát vàng sa mạc MiniPixelPack2 (#E6D3A7)
            slr.material = sandMat;
            slr.positionCount = spline.Length;
            for (int i = 0; i < spline.Length; i++) slr.SetPosition(i, spline[i] + new Vector3(0, 0, 0.05f));

            // B. Mặt đường nhựa Asphalt cao cấp (Rộng 14m, Tầng -15)
            GameObject roadObj = new GameObject("Racetrack_Asphalt");
            roadObj.transform.SetParent(parent, false);
            var rlr = roadObj.AddComponent<LineRenderer>();
            rlr.useWorldSpace = true;
            rlr.loop = true;
            rlr.numCornerVertices = 6;
            rlr.numCapVertices = 6;
            rlr.startWidth = 14f;
            rlr.endWidth = 14f;
            rlr.sortingOrder = -15;
            Material roadMat = new Material(unlit2D);
            roadMat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SPRITES_DIR}/GrandPrix_AsphaltTile.png");
            roadMat.color = new Color(0.95f, 0.95f, 0.95f, 1f);
            rlr.material = roadMat;
            rlr.textureMode = LineTextureMode.Tile;
            rlr.positionCount = spline.Length;
            for (int i = 0; i < spline.Length; i++) rlr.SetPosition(i, spline[i] + new Vector3(0, 0, 0.03f));

            // C. Vạch kẻ mép đường trắng 2 bên (White Edge Lines)
            CreateRoadEdgeLine(parent, spline, 6.7f, unlit2D, "Road_Edge_Outer");
            CreateRoadEdgeLine(parent, spline, -6.7f, unlit2D, "Road_Edge_Inner");

            // D. Vạch kẻ tim đường đứt đoạn (White Dashed Centerline)
            GameObject centerObj = new GameObject("Racetrack_DashedCenter");
            centerObj.transform.SetParent(parent, false);
            var clr = centerObj.AddComponent<LineRenderer>();
            clr.useWorldSpace = true;
            clr.loop = true;
            clr.numCornerVertices = 3;
            clr.numCapVertices = 3;
            clr.startWidth = 0.5f;
            clr.endWidth = 0.5f;
            clr.sortingOrder = -11;
            Material dashedMat = new Material(unlit2D);
            dashedMat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SPRITES_DIR}/GrandPrix_RoadDashed.png");
            clr.material = dashedMat;
            clr.textureMode = LineTextureMode.Tile;
            clr.positionCount = spline.Length;
            for (int i = 0; i < spline.Length; i++) clr.SetPosition(i, spline[i] + new Vector3(0, 0, 0.01f));

            // E. Gờ giảm tốc sọc đỏ trắng (Curbs) tại 9 góc cua đặc trưng
            CreateAllTrackCurbs(parent, spline, unlit2D);
        }

        private static void CreateRoadEdgeLine(Transform parent, Vector3[] spline, float offsetDist, Shader shader, string name)
        {
            GameObject edgeObj = new GameObject(name);
            edgeObj.transform.SetParent(parent, false);
            var elr = edgeObj.AddComponent<LineRenderer>();
            elr.useWorldSpace = true;
            elr.loop = true;
            elr.numCornerVertices = 4;
            elr.numCapVertices = 4;
            elr.startWidth = 0.35f;
            elr.endWidth = 0.35f;
            elr.sortingOrder = -12;
            Material lineMat = new Material(shader);
            lineMat.color = new Color(0.96f, 0.96f, 0.96f, 0.92f);
            elr.material = lineMat;
            elr.positionCount = spline.Length;

            int n = spline.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 pPrev = spline[(i - 1 + n) % n];
                Vector3 pNext = spline[(i + 1) % n];
                Vector3 forward = (pNext - pPrev).normalized;
                Vector3 normal = new Vector3(-forward.y, forward.x, 0f); // Pháp tuyến vuông góc

                elr.SetPosition(i, spline[i] + normal * offsetDist + new Vector3(0, 0, 0.02f));
            }
        }

        private static void CreateAllTrackCurbs(Transform parent, Vector3[] spline, Shader shader)
        {
            // 1. Góc cua 1 ngoài (Đông Nam)
            CreateCurbSegment(parent, spline, 0.04f, 0.12f, 7.8f, shader, "Curb_Turn1_Outer");
            // 2. Góc cua 2 Hairpin nội đồng ngoài
            CreateCurbSegment(parent, spline, 0.18f, 0.25f, 7.8f, shader, "Curb_Turn2_Outer");
            // 3. Góc cua 2 Hairpin nội đồng đỉnh trong
            CreateCurbSegment(parent, spline, 0.20f, 0.24f, -7.8f, shader, "Curb_Turn2_Inner");
            // 4. Góc cua 3 Sweeper Đông Bắc ngoài (Vòng cung lớn đỏ trắng)
            CreateCurbSegment(parent, spline, 0.33f, 0.44f, 7.8f, shader, "Curb_Turn3_Outer");
            // 5. Chicane trung tâm cua trong
            CreateCurbSegment(parent, spline, 0.48f, 0.55f, -7.8f, shader, "Curb_Chicane_Inner");
            // 6. Hairpin Tây ngoài
            CreateCurbSegment(parent, spline, 0.58f, 0.67f, 7.8f, shader, "Curb_Turn4_Outer");
            // 7. Hairpin Tây đỉnh trong
            CreateCurbSegment(parent, spline, 0.60f, 0.65f, -7.8f, shader, "Curb_Turn4_Inner");
            // 8. Góc cua Tây Bắc ngoài
            CreateCurbSegment(parent, spline, 0.72f, 0.81f, 7.8f, shader, "Curb_Turn5_Outer");
            // 9. Đoạn S bờ Tây ngoài
            CreateCurbSegment(parent, spline, 0.86f, 0.94f, 7.8f, shader, "Curb_Turn6_Outer");
        }

        private static void CreateCurbSegment(Transform parent, Vector3[] spline, float startFrac, float endFrac, float offsetDist, Shader shader, string name)
        {
            int n = spline.Length;
            int startIdx = Mathf.Clamp(Mathf.RoundToInt(startFrac * n), 0, n - 1);
            int endIdx = Mathf.Clamp(Mathf.RoundToInt(endFrac * n), 0, n - 1);
            if (endIdx <= startIdx) return;

            int count = endIdx - startIdx + 1;
            GameObject curbObj = new GameObject(name);
            curbObj.transform.SetParent(parent, false);
            var clr = curbObj.AddComponent<LineRenderer>();
            clr.useWorldSpace = true;
            clr.loop = false;
            clr.numCornerVertices = 4;
            clr.numCapVertices = 4;
            clr.startWidth = 2.4f;
            clr.endWidth = 2.4f;
            clr.sortingOrder = -13;

            Material curbMat = new Material(shader);
            curbMat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SPRITES_DIR}/GrandPrix_CurbStriped.png");
            clr.material = curbMat;
            clr.textureMode = LineTextureMode.Tile;
            clr.positionCount = count;

            for (int i = 0; i < count; i++)
            {
                int idx = startIdx + i;
                Vector3 pPrev = spline[(idx - 1 + n) % n];
                Vector3 pNext = spline[(idx + 1) % n];
                Vector3 forward = (pNext - pPrev).normalized;
                Vector3 normal = new Vector3(-forward.y, forward.x, 0f);

                clr.SetPosition(i, spline[idx] + normal * offsetDist + new Vector3(0, 0, 0.02f));
            }
        }

        private static void CreateStartFinishVisuals(Transform parent, Vector3 finishPos)
        {
            Sprite finishSprite = LoadSpriteSafe($"{SPRITES_DIR}/Checkpoint_Banner.png");

            // Vạch đích kẻ ô bàn cờ (Checkered Finish Line) ngang qua mặt đường Y = -52
            GameObject finishLine = new GameObject("StartFinish_Banner");
            finishLine.transform.SetParent(parent, false);
            finishLine.transform.position = finishPos + new Vector3(0, 0, -0.01f);
            finishLine.transform.rotation = Quaternion.Euler(0, 0, 90);
            var sr = finishLine.AddComponent<SpriteRenderer>();
            sr.sprite = finishSprite;
            sr.sortingOrder = -8;
            finishLine.transform.localScale = new Vector3(3.5f, 1.8f, 1f);

            // Ô xuất phát vẽ trên mặt đường (Starting Grid Slots 1-8)
            Sprite dashSprite = GetMiniPixelSprite("Props/Road_markings", "Marking_RoadDashes")
                ?? LoadSpriteSafe($"{SPRITES_DIR}/GrandPrix_RoadDashed.png");

            for (int i = 0; i < 8; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float posX = 2f - (row * 6.5f) - (col * 3.0f);
                float posY = (col == 0) ? -49.5f : -54.5f;

                GameObject slotBox = new GameObject($"GridBox_{i + 1}");
                slotBox.transform.SetParent(parent, false);
                slotBox.transform.position = new Vector3(posX, posY, -0.01f);
                slotBox.transform.rotation = Quaternion.Euler(0, 0, -90);

                var boxSr = slotBox.AddComponent<SpriteRenderer>();
                boxSr.sprite = dashSprite;
                boxSr.color = new Color(1f, 1f, 1f, 0.85f);
                boxSr.sortingOrder = -9;
                slotBox.transform.localScale = new Vector3(2.6f, 0.40f, 1f);
            }
        }

        private static void CreateRoadDirectionalArrows(Transform parent, Vector3[] spline)
        {
            GameObject arrowsRoot = new GameObject("Road_DirectionalArrows");
            arrowsRoot.transform.SetParent(parent, false);

            Sprite arrowTurn = GetMiniPixelSprite("Props/Road_markings", "Marking_ArrowTurn");
            Sprite arrowStraight = GetMiniPixelSprite("Props/Road_markings", "Marking_ArrowStraight");

            // 1. Phủ đều mũi tên định hướng dọc toàn bộ 18 phân đoạn của đường đua (cách mỗi ~18m một mũi tên)
            int stepStride = 5;
            for (int i = 0; i < spline.Length; i += stepStride)
            {
                Vector3 pPrev = spline[(i - 2 + spline.Length) % spline.Length];
                Vector3 pNext = spline[(i + 2) % spline.Length];
                Vector3 fwd = (pNext - pPrev).normalized;
                float angleDeg = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg;
                float rotZ = angleDeg - 90f;

                // Đo độ uốn cong đường đua phía trước 25m
                Vector3 pAhead = spline[(i + 7) % spline.Length];
                Vector3 fwdAhead = (pAhead - spline[i]).normalized;
                float crossZ = fwd.x * fwdAhead.y - fwd.y * fwdAhead.x;

                if (crossZ > 0.15f && arrowTurn != null)
                {
                    // Rẽ trái (Arrow Turn lật gương trục X)
                    CreateMarking(arrowsRoot.transform, $"Arrow_TurnL_{i:D3}", arrowTurn, spline[i] + new Vector3(0, 0, -0.02f), rotZ, new Vector2(-2.4f, 2.4f));
                }
                else if (crossZ < -0.15f && arrowTurn != null)
                {
                    // Rẽ phải (Arrow Turn chuẩn)
                    CreateMarking(arrowsRoot.transform, $"Arrow_TurnR_{i:D3}", arrowTurn, spline[i] + new Vector3(0, 0, -0.02f), rotZ, new Vector2(2.4f, 2.4f));
                }
                else if (arrowStraight != null)
                {
                    // Đi thẳng bứt tốc
                    CreateMarking(arrowsRoot.transform, $"Arrow_Straight_{i:D3}", arrowStraight, spline[i] + new Vector3(0, 0, -0.02f), rotZ, new Vector2(2.2f, 2.2f));
                }
            }

            // 2. Mũi tên chỉ đường cọc mốc chi tiết sau mỗi góc cua và trước cửa vào cua:
            // Phân đoạn 1: Đoạn thẳng xuất phát về đích phía Nam (Main Straight - Y = -52)
            float[] straightX = new float[] { -70f, -50f, -30f, -10f, 25f, 45f };
            foreach (var x in straightX)
            {
                CreateMarking(arrowsRoot.transform, $"MainStraight_Fwd_{x:0}", arrowStraight, new Vector3(x, -52f, -0.02f), -90f, new Vector2(2.4f, 2.4f));
            }

            // Phân đoạn 2: Tiếp cận Góc cua 1 (Turn 1 - Đông Nam)
            if (arrowTurn != null)
            {
                CreateMarking(arrowsRoot.transform, "T1_Approach_1", arrowTurn, new Vector3(64f, -52f, -0.02f), -90f, new Vector2(-2.5f, 2.5f));
                CreateMarking(arrowsRoot.transform, "T1_Approach_2", arrowTurn, new Vector3(76f, -51f, -0.02f), -80f, new Vector2(-2.5f, 2.5f));
                CreateMarking(arrowsRoot.transform, "T1_Apex", arrowTurn, new Vector3(104f, -30f, -0.02f), 15f, new Vector2(-2.5f, 2.5f));
            }

            // Phân đoạn 3: Mũi tên chỉ đường SAU GÓC CUA 1 (Thoát cua 1 hướng vào Infield)
            CreateMarking(arrowsRoot.transform, "Post_T1_Exit", arrowStraight, new Vector3(88f, 2f, -0.02f), 45f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "Infield_Straight_1", arrowStraight, new Vector3(72f, 12f, -0.02f), 40f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "Infield_Straight_2", arrowStraight, new Vector3(56f, 20f, -0.02f), 35f, new Vector2(2.4f, 2.4f));

            // Phân đoạn 4: Tiếp cận Góc cua 2 (Turn 2 - Hairpin nội đồng 180 độ)
            if (arrowTurn != null)
            {
                CreateMarking(arrowsRoot.transform, "T2_Hairpin_Entry1", arrowTurn, new Vector3(45f, 25f, -0.02f), 30f, new Vector2(-2.6f, 2.6f));
                CreateMarking(arrowsRoot.transform, "T2_Hairpin_Entry2", arrowTurn, new Vector3(34f, 25f, -0.02f), 20f, new Vector2(-2.6f, 2.6f));
                CreateMarking(arrowsRoot.transform, "T2_Hairpin_Apex", arrowTurn, new Vector3(25f, 15f, -0.02f), -90f, new Vector2(-2.6f, 2.6f));
            }

            // Phân đoạn 5: Mũi tên chỉ đường SAU GÓC CUA 2 (Tăng tốc thoát cua Hairpin)
            CreateMarking(arrowsRoot.transform, "Post_T2_Exit", arrowStraight, new Vector3(35f, 2f, -0.02f), -115f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "BackStraight_1", arrowStraight, new Vector3(52f, 2f, -0.02f), -105f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "BackStraight_2", arrowStraight, new Vector3(72f, 10f, -0.02f), -115f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "BackStraight_3", arrowStraight, new Vector3(90f, 22f, -0.02f), -125f, new Vector2(2.4f, 2.4f));

            // Phân đoạn 6: Tiếp cận Góc cua 3 (Turn 3 - Vòng cung lớn Đông Bắc)
            if (arrowTurn != null)
            {
                CreateMarking(arrowsRoot.transform, "T3_Entry", arrowTurn, new Vector3(104f, 38f, -0.02f), -135f, new Vector2(-2.5f, 2.5f));
                CreateMarking(arrowsRoot.transform, "T3_Apex", arrowTurn, new Vector3(104f, 54f, -0.02f), -175f, new Vector2(-2.5f, 2.5f));
            }

            // Phân đoạn 7: Mũi tên chỉ đường SAU GÓC CUA 3 (Thoát cua 3 vào đoạn thẳng phía Bắc)
            CreateMarking(arrowsRoot.transform, "Post_T3_Exit", arrowStraight, new Vector3(80f, 68f, -0.02f), 90f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "NorthStraight_1", arrowStraight, new Vector3(62f, 67f, -0.02f), 85f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "NorthStraight_2", arrowStraight, new Vector3(44f, 59f, -0.02f), 70f, new Vector2(2.4f, 2.4f));

            // Phân đoạn 8: Đoạn Chicane trung tâm (S-Bends qua Paddock)
            if (arrowTurn != null)
            {
                CreateMarking(arrowsRoot.transform, "Chicane_Flick_1", arrowTurn, new Vector3(25f, 46f, -0.02f), 60f, new Vector2(-2.4f, 2.4f));
                CreateMarking(arrowsRoot.transform, "Chicane_Flick_2", arrowTurn, new Vector3(14f, 32f, -0.02f), 45f, new Vector2(2.4f, 2.4f));
                CreateMarking(arrowsRoot.transform, "Chicane_Descent", arrowStraight, new Vector3(4f, 15f, -0.02f), 35f, new Vector2(2.4f, 2.4f));
            }

            // Phân đoạn 9: Mũi tên chỉ đường SAU CHICANE (Đổ dốc về phía Turn 4)
            CreateMarking(arrowsRoot.transform, "Post_Chicane_Exit", arrowStraight, new Vector3(-8f, 1f, -0.02f), 40f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "Slope_To_T4", arrowStraight, new Vector3(-18f, -12f, -0.02f), 45f, new Vector2(2.4f, 2.4f));

            // Phân đoạn 10: Tiếp cận Góc cua 4 (Turn 4 - Hairpin Tây Nam)
            if (arrowTurn != null)
            {
                CreateMarking(arrowsRoot.transform, "T4_Entry_1", arrowTurn, new Vector3(-30f, -16f, -0.02f), 45f, new Vector2(2.5f, 2.5f));
                CreateMarking(arrowsRoot.transform, "T4_Entry_2", arrowTurn, new Vector3(-44f, -12f, -0.02f), 65f, new Vector2(2.5f, 2.5f));
                CreateMarking(arrowsRoot.transform, "T4_Apex", arrowTurn, new Vector3(-51f, 0f, -0.02f), 150f, new Vector2(2.5f, 2.5f));
            }

            // Phân đoạn 11: Mũi tên chỉ đường SAU GÓC CUA 4 (Tăng tốc leo dốc Tây Bắc)
            CreateMarking(arrowsRoot.transform, "Post_T4_Exit", arrowStraight, new Vector3(-42f, 18f, -0.02f), -45f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "HillClimb_1", arrowStraight, new Vector3(-32f, 30f, -0.02f), -45f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "HillClimb_2", arrowStraight, new Vector3(-35f, 45f, -0.02f), -35f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "HillClimb_3", arrowStraight, new Vector3(-50f, 58f, -0.02f), 15f, new Vector2(2.4f, 2.4f));

            // Phân đoạn 12: Tiếp cận Góc cua 5 (Turn 5 - Sweeper Tây Bắc)
            if (arrowTurn != null)
            {
                CreateMarking(arrowsRoot.transform, "T5_Entry", arrowTurn, new Vector3(-68f, 65f, -0.02f), 30f, new Vector2(-2.5f, 2.5f));
                CreateMarking(arrowsRoot.transform, "T5_Apex", arrowTurn, new Vector3(-88f, 60f, -0.02f), 65f, new Vector2(-2.5f, 2.5f));
            }

            // Phân đoạn 13: Mũi tên chỉ đường SAU GÓC CUA 5 (Lối vào cung đường uốn lượn bờ Tây)
            CreateMarking(arrowsRoot.transform, "Post_T5_Exit", arrowStraight, new Vector3(-102f, 44f, -0.02f), 140f, new Vector2(2.4f, 2.4f));

            // Phân đoạn 14: Chuỗi mũi tên định hướng đoạn uốn lượn S bờ Tây (West Snake)
            CreateMarking(arrowsRoot.transform, "Snake_Bend_1", arrowStraight, new Vector3(-104f, 26f, -0.02f), 170f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "Snake_Bend_2", arrowStraight, new Vector3(-96f, 10f, -0.02f), 150f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "Snake_Bend_3", arrowStraight, new Vector3(-86f, -3f, -0.02f), 180f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "Snake_Bend_4", arrowStraight, new Vector3(-86f, -16f, -0.02f), -160f, new Vector2(2.4f, 2.4f));
            CreateMarking(arrowsRoot.transform, "Snake_Bend_5", arrowStraight, new Vector3(-96f, -30f, -0.02f), -135f, new Vector2(2.4f, 2.4f));

            // Phân đoạn 15: Tiếp cận Góc cua 6 (Turn 6 - Cua nhập thẳng đích)
            if (arrowTurn != null)
            {
                CreateMarking(arrowsRoot.transform, "T6_Entry", arrowTurn, new Vector3(-100f, -40f, -0.02f), -145f, new Vector2(-2.5f, 2.5f));
                CreateMarking(arrowsRoot.transform, "T6_Apex", arrowTurn, new Vector3(-92f, -50f, -0.02f), -115f, new Vector2(-2.5f, 2.5f));
            }

            // Phân đoạn 16: Mũi tên chỉ đường SAU GÓC CUA 6 (Nhập thẳng vào vạch xuất phát)
            CreateMarking(arrowsRoot.transform, "Post_T6_Exit", arrowStraight, new Vector3(-78f, -52f, -0.02f), -90f, new Vector2(2.4f, 2.4f));
        }

        private static void CreateChevronTurnSigns(Transform parent, Vector3[] spline)
        {
            GameObject chevronRoot = new GameObject("TrackSide_ChevronSigns");
            chevronRoot.transform.SetParent(parent, false);

            Sprite chevronSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SPRITES_DIR}/GrandPrix_ChevronSign.png");
            if (chevronSprite == null) chevronSprite = Resources.Load<Sprite>("GrandPrix_ChevronSign");

            // Biển báo Chevron chỉ hướng tại 7 góc cua đặc trưng (Đã căn chỉnh an toàn trên dải cát ven đường >= 10m):
            // 1. Góc cua số 1 (Turn 1 - Đông Nam):
            CreateChevronCluster(chevronRoot.transform, chevronSprite, new Vector3[]
            {
                new Vector3(114f, -46f, 0f),
                new Vector3(118f, -34f, 0f),
                new Vector3(119f, -20f, 0f),
                new Vector3(114f, -5f, 0f),
                new Vector3(104f, 6f, 0f)
            }, -55f, false, spline);

            // 2. Góc cua số 2 (Turn 2 - Hairpin nội đồng):
            CreateChevronCluster(chevronRoot.transform, chevronSprite, new Vector3[]
            {
                new Vector3(10f, 20f, 0f),
                new Vector3(8f, 16f, 0f),
                new Vector3(10f, 8f, 0f),
                new Vector3(16f, -3f, 0f)
            }, 50f, false, spline);

            // 3. Góc cua số 3 (Turn 3 - Vòng cung lớn Đông Bắc):
            CreateChevronCluster(chevronRoot.transform, chevronSprite, new Vector3[]
            {
                new Vector3(116f, 36f, 0f),
                new Vector3(118f, 50f, 0f),
                new Vector3(114f, 64f, 0f),
                new Vector3(98f, 77f, 0f),
                new Vector3(82f, 78f, 0f)
            }, -135f, false, spline);

            // 4. Chicane trung tâm (S-Bends qua Paddock):
            CreateChevronCluster(chevronRoot.transform, chevronSprite, new Vector3[]
            {
                new Vector3(34f, 48f, 0f),
                new Vector3(-8f, 22f, 0f)
            }, -45f, false, spline);

            // 5. Góc cua số 4 (Turn 4 - Hairpin Tây Nam):
            CreateChevronCluster(chevronRoot.transform, chevronSprite, new Vector3[]
            {
                new Vector3(-36f, -26f, 0f),
                new Vector3(-52f, -20f, 0f),
                new Vector3(-62f, -2f, 0f),
                new Vector3(-60f, 14f, 0f),
                new Vector3(-48f, 26f, 0f)
            }, 65f, true, spline);

            // 6. Góc cua số 5 (Turn 5 - Sweeper Tây Bắc):
            CreateChevronCluster(chevronRoot.transform, chevronSprite, new Vector3[]
            {
                new Vector3(-70f, 75f, 0f),
                new Vector3(-86f, 76f, 0f),
                new Vector3(-104f, 68f, 0f),
                new Vector3(-114f, 52f, 0f)
            }, -120f, false, spline);

            // 7. Góc cua số 6 (Turn 6 - Nhập thẳng về đích):
            CreateChevronCluster(chevronRoot.transform, chevronSprite, new Vector3[]
            {
                new Vector3(-108f, -36f, 0f),
                new Vector3(-110f, -50f, 0f),
                new Vector3(-100f, -62f, 0f),
                new Vector3(-84f, -62f, 0f)
            }, 45f, false, spline);
        }

        private static void CreateChevronCluster(Transform parent, Sprite sprite, Vector3[] positions, float baseRotation, bool flipX, Vector3[] spline)
        {
            if (sprite == null) return;
            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 pos = positions[i];
                // Tự động đảm bảo biển báo đứng an toàn ngoài mép đường nhựa (>= 9.8m)
                if (spline != null && GetDistanceToSpline(pos, spline) < 9.5f)
                {
                    Vector3 closest = GetClosestSplinePoint(pos, spline);
                    Vector3 outDir = (pos - closest).normalized;
                    if (outDir.sqrMagnitude < 0.01f) outDir = Vector3.up;
                    pos = closest + outDir * 10.2f;
                }

                GameObject sign = new GameObject($"ChevronSign_{i + 1}");
                sign.transform.SetParent(parent, false);
                sign.transform.position = pos + new Vector3(0, 0, -0.05f);
                sign.transform.rotation = Quaternion.Euler(0, 0, baseRotation + (i * 8f));
                var sr = sign.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = 5;
                float sx = flipX ? -2.6f : 2.6f;
                sign.transform.localScale = new Vector3(sx, 2.6f, 1f);
            }
        }

        private static void CreateMarking(Transform parent, string name, Sprite sprite, Vector3 pos, float rotZ, Vector2 scale)
        {
            if (sprite == null) return;
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            obj.transform.rotation = Quaternion.Euler(0, 0, rotZ);
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = -10;
            obj.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        }
        #endregion

        #region 4. Buildings, Paddock & Scenery Placement
        public static float GetDistanceToSpline(Vector3 pos, Vector3[] spline)
        {
            if (spline == null || spline.Length == 0) return 999f;
            float minSqr = float.MaxValue;
            for (int i = 0; i < spline.Length; i++)
            {
                float dx = spline[i].x - pos.x;
                float dy = spline[i].y - pos.y;
                float sqr = dx * dx + dy * dy;
                if (sqr < minSqr) minSqr = sqr;
            }
            return Mathf.Sqrt(minSqr);
        }

        public static Vector3 GetClosestSplinePoint(Vector3 pos, Vector3[] spline)
        {
            if (spline == null || spline.Length == 0) return pos;
            float minSqr = float.MaxValue;
            int bestIdx = 0;
            for (int i = 0; i < spline.Length; i++)
            {
                float dx = spline[i].x - pos.x;
                float dy = spline[i].y - pos.y;
                float sqr = dx * dx + dy * dy;
                if (sqr < minSqr)
                {
                    minSqr = sqr;
                    bestIdx = i;
                }
            }
            return spline[bestIdx];
        }

        private static void CreateAllBuildingsAndScenery(Transform parent, Vector3[] spline)
        {
            GameObject sceneryRoot = new GameObject("Buildings_And_Scenery");
            sceneryRoot.transform.SetParent(parent, false);

            // A. Tòa nhà Pit Stop & Gas Station chính (Summer_gas_station)
            Sprite gasStationSprite = GetSingleSprite("Levels/Summer_gas_station");
            if (gasStationSprite != null)
            {
                GameObject gasObj = new GameObject("PitGarage_GasStation");
                gasObj.transform.SetParent(sceneryRoot.transform, false);
                gasObj.transform.position = new Vector3(-12f, -32f, 0f);
                gasObj.transform.rotation = Quaternion.Euler(0, 0, 90f);
                var gsr = gasObj.AddComponent<SpriteRenderer>();
                gsr.sprite = gasStationSprite;
                gsr.sortingOrder = 6;
                gasObj.transform.localScale = new Vector3(2.0f, 2.0f, 1f);
                var bc = gasObj.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(8f, 18f);
            }

            // B. Tòa nhà điều hành Pit Building mái đỏ lớn ở trung tâm phía Nam
            CreateBuilding(
                sceneryRoot.transform,
                "PitBuilding_RedRoof",
                $"{SPRITES_DIR}/GrandPrix_RedPitBuilding.png",
                new Vector3(18f, -34f, 0f),
                new Vector2(36f, 10f),
                true,
                spline
            );

            // C. Nhà phụ mái đỏ bậc thang
            CreateBuilding(
                sceneryRoot.transform,
                "Building_RedStepped",
                $"{SPRITES_DIR}/GrandPrix_RedSmallBuilding.png",
                new Vector3(-38f, -33f, 0f),
                new Vector2(14f, 10f),
                true,
                spline
            );

            // D. Bãi đỗ xe trung tâm Paddock "0 0 0 0" (Vị trí an toàn tuyệt đối 26.7m cách mọi khúc cua)
            CreateProp(
                sceneryRoot.transform,
                "Paddock_Parking_Lot",
                $"{SPRITES_DIR}/GrandPrix_ParkingPaddock.png",
                new Vector3(15f, -20f, 0f),
                new Vector2(24f, 10f),
                0f,
                -18,
                false
            );

            // Đậu 4 xe NPC trưng bày trong các ô bãi đỗ xe
            ParkShowcaseCarsInPaddock(sceneryRoot.transform, new Vector3(15f, -20f, 0f));

            // E. 3 Khối chữ L đen góc Bắc trung tâm, Tây Bắc và Đông Bắc (Đã dời an toàn lên phía Bắc > 18m)
            CreateBuilding(
                sceneryRoot.transform,
                "BlackStructure_MidNorth",
                $"{SPRITES_DIR}/GrandPrix_BlackStructure_Mid.png",
                new Vector3(-4f, 56f, 0f),
                new Vector2(20f, 14f),
                true,
                spline
            );

            CreateBuilding(
                sceneryRoot.transform,
                "BlackStructure_NorthWest",
                $"{SPRITES_DIR}/GrandPrix_BlackStructure_Left.png",
                new Vector3(-82f, 84f, 0f),
                new Vector2(24f, 12f),
                true,
                spline
            );

            CreateBuilding(
                sceneryRoot.transform,
                "BlackStructure_NorthEast",
                $"{SPRITES_DIR}/GrandPrix_BlackStructure_Right.png",
                new Vector3(75f, 86f, 0f),
                new Vector2(24f, 14f),
                true,
                spline
            );

            // F. 2 Nhà bạt/Container tím rìa Tây và Đông Nam
            CreateBuilding(
                sceneryRoot.transform,
                "PurpleTent_West",
                $"{SPRITES_DIR}/GrandPrix_PurpleTent.png",
                new Vector3(-120f, -6f, 0f),
                new Vector2(8f, 16f),
                true,
                spline
            );

            CreateBuilding(
                sceneryRoot.transform,
                "PurpleTent_SouthEast",
                $"{SPRITES_DIR}/GrandPrix_PurpleTent.png",
                new Vector3(98f, -65f, 0f),
                new Vector2(16f, 8f),
                true,
                spline
            );

            // G. Rừng cây xanh pixel art (Summer_Tree, Summer_Bush, Summer_Flowers)
            CreateAllTreesAndVegetation(sceneryRoot.transform, spline);
        }

        private static void ParkShowcaseCarsInPaddock(Transform parent, Vector3 center)
        {
            Sprite[] npcSprites = Resources.LoadAll<Sprite>("MiniPixelPack2/Cars/NPC_cars");
            if (npcSprites == null || npcSprites.Length < 16)
            {
                string fullPath = $"{MINI_PIXEL_DIR}/Cars/NPC_cars.png";
                var loaded = AssetDatabase.LoadAllAssetsAtPath(fullPath);
                List<Sprite> list = new List<Sprite>();
                foreach (var o in loaded) if (o is Sprite s) list.Add(s);
                npcSprites = list.ToArray();
            }

            // 4 vị trí đậu xe gọn gàng trong ô "0 0 0 0"
            Vector3[] slotPositions = new Vector3[]
            {
                center + new Vector3(-8f, 0f, 0f),
                center + new Vector3(-3f, 0f, 0f),
                center + new Vector3(3f, 0f, 0f),
                center + new Vector3(8f, 0f, 0f)
            };

            for (int i = 0; i < 4; i++)
            {
                Sprite carSprite = (npcSprites != null && i * 4 < npcSprites.Length) ? npcSprites[i * 4] : null;
                if (carSprite == null) continue;

                GameObject carObj = new GameObject($"Paddock_ParkedCar_{i + 1}");
                carObj.transform.SetParent(parent, false);
                carObj.transform.position = slotPositions[i];
                carObj.transform.rotation = Quaternion.identity;
                var sr = carObj.AddComponent<SpriteRenderer>();
                sr.sprite = carSprite;
                sr.sortingOrder = 4;
                carObj.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
                var bc = carObj.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(0.72f, 0.82f);
            }
        }

        private static void CreateAllTreesAndVegetation(Transform parent, Vector3[] spline)
        {
            Sprite treeSprite = GetMiniPixelSprite("Levels/Summer_details", "Summer_Tree")
                ?? LoadSpriteSafe($"{SPRITES_DIR}/GrandPrix_Tree.png");
            Sprite bushSprite = GetMiniPixelSprite("Levels/Summer_details", "Summer_Bush");
            Sprite flowerSprite = GetMiniPixelSprite("Levels/Summer_details", "Summer_Flowers");
            Sprite grassSprite = GetMiniPixelSprite("Levels/Summer_details", "Summer_Grass");

            // Danh sách toạ độ cây đã được kiểm định an toàn 100% (> 12m cách tim đường)
            Vector3[] treePositions = new Vector3[]
            {
                // Cụm rừng phía Tây Bắc (ngoài góc cua 5):
                new Vector3(-95f, 80f, 0f), new Vector3(-80f, 82f, 0f), new Vector3(-65f, 80f, 0f), new Vector3(-50f, 82f, 0f),
                // Cụm phía Bắc (trên đoạn thẳng Bắc):
                new Vector3(45f, 80f, 0f), new Vector3(65f, 82f, 0f), new Vector3(85f, 82f, 0f),
                // Vùng xanh nội đồng trung tâm:
                new Vector3(-32f, 6f, 0f), new Vector3(-28f, 10f, 0f), new Vector3(-24f, 4f, 0f),
                // Vùng xanh giữa Main Straight và Infield Loop:
                new Vector3(40f, -18f, 0f), new Vector3(56f, -18f, 0f), new Vector3(72f, -14f, 0f),
                // Rìa ngoài phía Đông (ngoài cua 1 & 3):
                new Vector3(124f, 48f, 0f), new Vector3(126f, 20f, 0f), new Vector3(124f, -15f, 0f), new Vector3(122f, -40f, 0f),
                // Rìa ngoài phía Tây (ngoài West Snake):
                new Vector3(-122f, 40f, 0f), new Vector3(-124f, 15f, 0f), new Vector3(-122f, -10f, 0f), new Vector3(-120f, -35f, 0f),
                // Phía Nam ngoài Main Straight:
                new Vector3(-55f, -70f, 0f), new Vector3(-25f, -70f, 0f), new Vector3(10f, -70f, 0f), new Vector3(45f, -70f, 0f)
            };

            foreach (var pos in treePositions)
            {
                var tObj = CreateTree(parent, pos, treeSprite, spline);
                if (tObj != null && bushSprite != null)
                {
                    CreateVegetation(parent, "Bush", bushSprite, pos + new Vector3(1.6f, -0.8f, 0f), 2.2f, 7, spline);
                }
            }

            // Rải các thảm hoa Summer_Flowers và bụi cỏ Summer_Grass tạo sức sống tự nhiên ngoài đường đua
            if (flowerSprite != null)
            {
                Vector3[] flowerSpots = new Vector3[]
                {
                    new Vector3(-90f, 76f, 0f), new Vector3(-26f, 14f, 0f), new Vector3(48f, -22f, 0f),
                    new Vector3(78f, -16f, 0f), new Vector3(122f, 15f, 0f), new Vector3(-118f, -5f, 0f),
                    new Vector3(-45f, -68f, 0f), new Vector3(25f, -68f, 0f)
                };
                foreach (var spot in flowerSpots)
                {
                    CreateVegetation(parent, "Flowers", flowerSprite, spot, 2.0f, -14, spline);
                }
            }

            if (grassSprite != null)
            {
                Vector3[] grassSpots = new Vector3[]
                {
                    new Vector3(-75f, 78f, 0f), new Vector3(55f, 78f, 0f), new Vector3(-30f, 2f, 0f),
                    new Vector3(45f, -14f, 0f), new Vector3(120f, -25f, 0f), new Vector3(-118f, 25f, 0f),
                    new Vector3(-35f, -68f, 0f), new Vector3(35f, -68f, 0f)
                };
                foreach (var spot in grassSpots)
                {
                    CreateVegetation(parent, "GrassTuft", grassSprite, spot, 1.8f, -14, spline);
                }
            }
        }

        private static GameObject CreateTree(Transform parent, Vector3 pos, Sprite treeSprite, Vector3[] spline)
        {
            // BẢO VỆ TUYỆT ĐỐI: Bán kính mặt đường là 7.0m, dải cát là 9.5m.
            // Bất kỳ cây nào có khoảng cách tới tim đường < 11.5m sẽ bị chặn ngay lập tức!
            if (spline != null && GetDistanceToSpline(pos, spline) < 11.5f)
            {
                Debug.LogWarning($"[GrandPrixTrackBuilder] Đã chặn cây tại toạ độ ({pos.x}, {pos.y}) do nằm trong hành lang an toàn đường đua!");
                return null;
            }

            GameObject treeObj = new GameObject("Tree_Cluster");
            treeObj.transform.SetParent(parent, false);
            treeObj.transform.position = pos;

            var sr = treeObj.AddComponent<SpriteRenderer>();
            sr.sprite = treeSprite;
            sr.sortingOrder = 10;
            treeObj.transform.localScale = new Vector3(2.8f, 2.8f, 1f);

            var cc = treeObj.AddComponent<CircleCollider2D>();
            cc.radius = 0.8f;

            return treeObj;
        }

        private static void CreateVegetation(Transform parent, string name, Sprite sprite, Vector3 pos, float scale, int sortingOrder, Vector3[] spline)
        {
            if (sprite == null) return;
            // Hoa và cỏ không được mọc trên mặt đường nhựa (< 9.0m)
            if (spline != null && GetDistanceToSpline(pos, spline) < 9.0f) return;

            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            obj.transform.localScale = new Vector3(scale, scale, 1f);
        }

        private static GameObject CreateBuilding(Transform parent, string name, string spritePath, Vector3 pos, Vector2 size, bool addCollider, Vector3[] spline)
        {
            // BẢO VỆ CÔNG TRÌNH: Tính bán kính bao của công trình
            float buildingRadius = Mathf.Sqrt(size.x * size.x + size.y * size.y) * 0.5f;
            if (spline != null && GetDistanceToSpline(pos, spline) < (buildingRadius + 7.5f))
            {
                Vector3 closest = GetClosestSplinePoint(pos, spline);
                Vector3 pushDir = (pos - closest).normalized;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector3.up;
                pos = closest + pushDir * (buildingRadius + 9.0f);
            }

            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSpriteSafe(spritePath);
            sr.sortingOrder = 6;
            obj.transform.localScale = Vector3.one;

            if (addCollider)
            {
                var bc = obj.AddComponent<BoxCollider2D>();
                bc.size = size;
            }
            return obj;
        }

        private static GameObject CreateProp(Transform parent, string name, string spritePath, Vector3 pos, Vector2 size, float rotZ, int sortingOrder, bool addCollider)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            obj.transform.rotation = Quaternion.Euler(0, 0, rotZ);

            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSpriteSafe(spritePath);
            sr.sortingOrder = sortingOrder;
            obj.transform.localScale = new Vector3(size.x / 8f, size.y / 4f, 1f);

            if (addCollider)
            {
                var bc = obj.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(8f, 4f);
            }

            return obj;
        }
        #endregion

        #region 5. Safety Props & Barriers (Tires, Cones, Street Lights)
        private static void CreateSafetyPropsAndBarriers(Transform parent, Vector3[] spline)
        {
            GameObject safetyRoot = new GameObject("TrackSafety_Props");
            safetyRoot.transform.SetParent(parent, false);

            Sprite tireSprite = GetMiniPixelSprite("Props/Misc_props", "Prop_TireStack");
            Sprite coneSprite = GetMiniPixelSprite("Props/Misc_props", "Prop_TrafficCone");
            Sprite barrierSprite = GetMiniPixelSprite("Props/Misc_props", "Prop_RoadBarrier");
            Sprite lightSprite = GetMiniPixelSprite("Props/Misc_props", "Prop_StreetLight");
            Sprite signSprite = GetMiniPixelSprite("Props/Misc_props", "Prop_SpeedSign");

            // 1. Chồng lốp (Tire Stacks) tại các vùng bẫy cua (Runoff zones - Outer Sand Shoulder >= 10m)
            if (tireSprite != null)
            {
                Vector3[] tireSpots = new Vector3[]
                {
                    // Vòng ngoài Turn 1:
                    new Vector3(116f, -40f, 0f), new Vector3(118f, -30f, 0f), new Vector3(118f, -15f, 0f),
                    // Vòng ngoài Turn 2 Hairpin:
                    new Vector3(12f, 16f, 0f), new Vector3(14f, 6f, 0f),
                    // Vòng ngoài Turn 3 Sweeper:
                    new Vector3(116f, 44f, 0f), new Vector3(114f, 62f, 0f), new Vector3(98f, 76f, 0f),
                    // Vòng ngoài Turn 4 Hairpin:
                    new Vector3(-62f, -4f, 0f), new Vector3(-60f, 8f, 0f),
                    // Vòng ngoài Turn 5 Tây Bắc:
                    new Vector3(-80f, 76f, 0f), new Vector3(-102f, 68f, 0f), new Vector3(-112f, 52f, 0f),
                    // Vòng ngoài Turn 6 Tây Nam:
                    new Vector3(-106f, -56f, 0f), new Vector3(-92f, -62f, 0f)
                };

                foreach (var spot in tireSpots)
                {
                    Vector3 p = spot;
                    if (spline != null && GetDistanceToSpline(p, spline) < 8.5f)
                    {
                        Vector3 closest = GetClosestSplinePoint(p, spline);
                        Vector3 outDir = (p - closest).normalized;
                        if (outDir.sqrMagnitude < 0.01f) outDir = Vector3.up;
                        p = closest + outDir * 10.0f;
                    }

                    GameObject tObj = new GameObject("TireStack_Barrier");
                    tObj.transform.SetParent(safetyRoot.transform, false);
                    tObj.transform.position = p;
                    var sr = tObj.AddComponent<SpriteRenderer>();
                    sr.sprite = tireSprite;
                    sr.sortingOrder = 7;
                    tObj.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
                    var cc = tObj.AddComponent<CircleCollider2D>();
                    cc.radius = 0.7f;
                }
            }

            // 2. Chóp nón (Traffic Cones) - Đạo cụ trang trí mép gờ giảm tốc (Curbs)
            // Đặt isTrigger = true để xe va chạm không bị kẹt hay khựng đột ngột!
            if (coneSprite != null)
            {
                Vector3[] coneSpots = new Vector3[]
                {
                    new Vector3(58f, -44f, 0f), new Vector3(62f, -44f, 0f),
                    new Vector3(18f, 22f, 0f), new Vector3(20f, 20f, 0f),
                    new Vector3(-24f, 32f, 0f), new Vector3(-26f, 36f, 0f),
                    new Vector3(-84f, -44f, 0f), new Vector3(-80f, -44f, 0f)
                };

                foreach (var spot in coneSpots)
                {
                    Vector3 p = spot;
                    // Lọc khoảng cách an toàn: chóp nón ở mép ngoài đường đua
                    if (spline != null && GetDistanceToSpline(p, spline) < 7.2f)
                    {
                        Vector3 closest = GetClosestSplinePoint(p, spline);
                        Vector3 outDir = (p - closest).normalized;
                        if (outDir.sqrMagnitude < 0.01f) outDir = Vector3.up;
                        p = closest + outDir * 7.6f;
                    }

                    GameObject cObj = new GameObject("TrafficCone_Marker");
                    cObj.transform.SetParent(safetyRoot.transform, false);
                    cObj.transform.position = p;
                    var sr = cObj.AddComponent<SpriteRenderer>();
                    sr.sprite = coneSprite;
                    sr.sortingOrder = 8;
                    cObj.transform.localScale = new Vector3(2.2f, 2.2f, 1f);
                    var cc = cObj.AddComponent<CircleCollider2D>();
                    cc.radius = 0.35f;
                    cc.isTrigger = true; // Không cản trở xe vật lý!
                }
            }

            // 3. Rào chắn (Road Barrier) đặt bảo vệ các góc hiểm trở
            if (barrierSprite != null)
            {
                Vector3[] barrierSpots = new Vector3[]
                {
                    new Vector3(115f, -26f, 0f),
                    new Vector3(104f, 68f, 0f),
                    new Vector3(-108f, 40f, 0f),
                    new Vector3(-106f, -32f, 0f)
                };

                foreach (var spot in barrierSpots)
                {
                    GameObject bObj = new GameObject("RoadBarrier_Guard");
                    bObj.transform.SetParent(safetyRoot.transform, false);
                    bObj.transform.position = spot;
                    var sr = bObj.AddComponent<SpriteRenderer>();
                    sr.sprite = barrierSprite;
                    sr.sortingOrder = 7;
                    bObj.transform.localScale = new Vector3(2.6f, 2.6f, 1f);
                    var bc = bObj.AddComponent<BoxCollider2D>();
                    bc.size = new Vector2(1.2f, 0.6f);
                }
            }

            // 4. Biển báo mũi tên dọc đoạn thẳng xuất phát
            Sprite startChevron = LoadSpriteSafe($"{SPRITES_DIR}/GrandPrix_ChevronSign.png");
            if (startChevron != null)
            {
                float[] lightX = new float[] { -60f, -30f, 35f, 60f };
                foreach (var lx in lightX)
                {
                    GameObject lObj = new GameObject("MainStraight_MarkerSign");
                    lObj.transform.SetParent(safetyRoot.transform, false);
                    lObj.transform.position = new Vector3(lx, -61.5f, 0f);
                    var sr = lObj.AddComponent<SpriteRenderer>();
                    sr.sprite = startChevron;
                    sr.sortingOrder = 12;
                    lObj.transform.localScale = new Vector3(1.8f, 1.8f, 1f);
                }
            }

            // 5. Biển báo tốc độ (Speed Sign)
            if (signSprite != null)
            {
                Vector3[] signSpots = new Vector3[]
                {
                    new Vector3(56f, -60f, 0f),
                    new Vector3(76f, 24f, 0f)
                };

                foreach (var sSpot in signSpots)
                {
                    GameObject sObj = new GameObject("SpeedSign");
                    sObj.transform.SetParent(safetyRoot.transform, false);
                    sObj.transform.position = sSpot;
                    var sr = sObj.AddComponent<SpriteRenderer>();
                    sr.sprite = signSprite;
                    sr.sortingOrder = 11;
                    sObj.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
                }
            }
        }
        #endregion

        #region 6. Items & Map Boundaries
        private static void SpawnTrackItemsAndCrates(Transform parent, Vector3[] spline)
        {
            GameObject itemsRoot = new GameObject("TrackItems_And_Hazards");
            itemsRoot.transform.SetParent(parent, false);

            GameObject itemBoxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFABS_DIR}/ItemBox.prefab");
            GameObject cratePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PREFABS_DIR}/DestructibleCrate.prefab");

            // Đặt các ItemBox tại 4 vị trí chiến lược
            int[] itemIndices = new int[]
            {
                Mathf.RoundToInt(spline.Length * 0.08f), // Sau góc cua 1
                Mathf.RoundToInt(spline.Length * 0.28f), // Đoạn tăng tốc sau Hairpin nội đồng
                Mathf.RoundToInt(spline.Length * 0.52f), // Trong đoạn Chicane trung tâm
                Mathf.RoundToInt(spline.Length * 0.78f)  // Lối ra góc cua Tây Bắc
            };

            if (itemBoxPrefab != null)
            {
                foreach (int idx in itemIndices)
                {
                    Vector3 pos = spline[idx % spline.Length];
                    var ib = PrefabUtility.InstantiatePrefab(itemBoxPrefab) as GameObject;
                    ib.transform.SetParent(itemsRoot.transform);
                    ib.transform.position = pos;
                }
            }

            // Đặt thùng gỗ Crate tại các góc thoát cua
            if (cratePrefab != null)
            {
                int[] crateIndices = new int[]
                {
                    Mathf.RoundToInt(spline.Length * 0.14f),
                    Mathf.RoundToInt(spline.Length * 0.38f),
                    Mathf.RoundToInt(spline.Length * 0.68f)
                };

                foreach (int idx in crateIndices)
                {
                    Vector3 pos = spline[idx % spline.Length] + new Vector3(2.5f, 0, 0);
                    var cr = PrefabUtility.InstantiatePrefab(cratePrefab) as GameObject;
                    cr.transform.SetParent(itemsRoot.transform);
                    cr.transform.position = pos;
                }
            }
        }

        public static void CreateGrandPrixBoostPads(Transform parent, Vector3[] spline)
        {
            if (spline == null || spline.Length < 8) return;

            GameObject padsRoot = new GameObject("Track_SpeedBoostPads");
            padsRoot.transform.SetParent(parent, false);

            Sprite padSprite = LoadSpriteSafe($"{SPRITES_DIR}/SpeedBoostPad_Chevron.png")
                ?? SpeedBoostPad.GetOrCreateProceduralPadSprite();

            float[] padFractions = new float[] { 0.03f, 0.12f, 0.26f, 0.44f, 0.55f, 0.68f, 0.85f, 0.95f };
            int n = spline.Length;

            for (int i = 0; i < padFractions.Length; i++)
            {
                int idx = Mathf.FloorToInt(padFractions[i] * n) % n;
                Vector3 pPrev = spline[(idx - 1 + n) % n];
                Vector3 pNext = spline[(idx + 1) % n];
                Vector3 fwd = (pNext - pPrev).normalized;
                float angle = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg;

                GameObject padObj = new GameObject($"SpeedBoostPad_{i + 1:D2}");
                padObj.transform.SetParent(padsRoot.transform, false);
                padObj.transform.position = new Vector3(spline[idx].x, spline[idx].y, -0.02f);
                padObj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                padObj.transform.localScale = new Vector3(1.5f, 1.5f, 1f);

                var sr = padObj.AddComponent<SpriteRenderer>();
                sr.sprite = padSprite;
                sr.sortingOrder = -7;

                var bc = padObj.AddComponent<BoxCollider2D>();
                bc.isTrigger = true;
                bc.size = new Vector2(4.0f, 2.2f);

                padObj.AddComponent<SpeedBoostPad>();
            }
        }

        private static void CreateMapBoundaries(Transform parent)
        {
            GameObject bounds = new GameObject("TrackBoundaries");
            bounds.transform.SetParent(parent);

            Vector2[] centers = new Vector2[]
            {
                new Vector2(0f, 90f),    // Tường Bắc
                new Vector2(0f, -80f),   // Tường Nam
                new Vector2(-130f, 5f),  // Tường Tây
                new Vector2(130f, 5f)    // Tường Đông
            };

            Vector2[] sizes = new Vector2[]
            {
                new Vector2(270f, 10f),
                new Vector2(270f, 10f),
                new Vector2(10f, 180f),
                new Vector2(10f, 180f)
            };

            for (int i = 0; i < 4; i++)
            {
                GameObject wall = new GameObject($"BoundaryWall_{i}");
                wall.transform.SetParent(bounds.transform);
                wall.transform.position = centers[i];
                var bc = wall.AddComponent<BoxCollider2D>();
                bc.size = sizes[i];
            }
        }
        #endregion

        #region 7. Build Settings Registration
        private static void UpdateBuildSettingsWithTrack03()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool hasTrack03 = false;
            foreach (var s in scenes)
            {
                if (s.path.Contains(SCENE_NAME)) { hasTrack03 = true; break; }
            }
            if (!hasTrack03)
            {
                scenes.Add(new EditorBuildSettingsScene(SCENE_PATH, true));
                EditorBuildSettings.scenes = scenes.ToArray();
                Debug.Log($"[GrandPrixTrackBuilder] Đã thêm {SCENE_NAME} vào Build Settings!");
            }
        }
        #endregion
    }
}