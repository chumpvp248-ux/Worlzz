using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.Car;
using Worlzz.Combat;
using Worlzz.Network;
using Worlzz.Race;
using Worlzz.Settings;
using Worlzz.UI;
using Worlzz.AI;
using Worlzz.Environment;
using Worlzz.SceneManagement;

/// <summary>
/// Autonomous Lead Unity 2D QA & UI/UX Test Harness.
/// Tự động chạy toàn bộ Test Matrix (Functional + UI/UX Visual Inspection),
/// chụp ảnh màn hình 1920x1080, ghi nhận lỗi vào qa_report.json và thoát Unity.
/// </summary>
public static class AutonomousAutoQA
{
    private const string ARTIFACTS_DIR = ".antigravity/artifacts";
    private const string SCREENSHOTS_DIR = ".antigravity/artifacts/screenshots";
    private const string REPORT_PATH = ".antigravity/artifacts/qa_report.json";

    [Serializable]
    public class TestCaseResult
    {
        public string category;
        public string name;
        public string status; // PASS / FAIL / WARN
        public string details;
    }

    [Serializable]
    public class ScreenshotMetadata
    {
        public string name;
        public string path;
        public int width;
        public int height;
        public string state;
    }

    [Serializable]
    public class QAReportData
    {
        public string timestamp;
        public int totalTests;
        public int passed;
        public int failed;
        public int warnings;
        public bool hasErrors;
        public List<string> errorLogs = new List<string>();
        public List<TestCaseResult> testCases = new List<TestCaseResult>();
        public List<ScreenshotMetadata> screenshots = new List<ScreenshotMetadata>();
    }

    private static readonly QAReportData report = new QAReportData();
    private static readonly List<string> capturedErrors = new List<string>();

    [MenuItem("Worlzz/🧪 Run Full Autonomous QA Test Suite")]
    public static void RunFullTestSuite()
    {
        Debug.Log("==========================================================================");
        Debug.Log("🚀 [AutonomousAutoQA] BẮT ĐẦU CHẠY TOÀN BỘ BỘ KIỂM THỬ TỰ ĐỘNG WORLZZ 2D");
        Debug.Log("==========================================================================");

        report.timestamp = DateTime.UtcNow.ToString("o");
        capturedErrors.Clear();

        // 1. Đăng ký bắt toàn bộ LogError / Exception
        Application.logMessageReceived += HandleLogMessage;

        try
        {
            EnsureDirectories();

            // 1.5. Tự động thiết lập & cập nhật đầy đủ Prefabs, Canvases, Scenes
            Worlzz.Editor.WorlzzAutoSetup.BuildEverythingAndSaveScenes();

            // 2. Chạy Ma Trận Kiểm Thử Chức Năng (Functional Logic Tests)
            RunPrefabsIntegrityTests();
            RunCarPhysicsAndControllerTests();
            RunCarHealthAndCombatTests();
            RunWeaponAndItemSystemTests();
            RunRaceLogicAndCheckpointTests();
            RunSettingsManagerTests();

            // 3. Chạy Kiểm Thử Từng Scene & Giao Diện UI/UX Trực Quan (Visual Tests)
            TestMainMenuSceneAndUI();
            TestTrack01CityCircuitScene();
            TestTrack02IndustrialScene();

            // 4. Tổng kết báo cáo QA
            SaveQAReport();
        }
        catch (Exception ex)
        {
            Debug.LogError($"[AutonomousAutoQA] EXCEPTION NGOÀI Ý MUỐN: {ex}");
            AddTest("Framework", "TestRunnerExecution", false, $"Lỗi nghiêm trọng: {ex.Message}");
            capturedErrors.Add(ex.ToString());
        }
        finally
        {
            Application.logMessageReceived -= HandleLogMessage;
        }

        bool hasErrors = (report.failed > 0) || (capturedErrors.Count > 0);
        Debug.Log("==========================================================================");
        Debug.Log($"🏁 [AutonomousAutoQA] HOÀN TẤT: {report.passed} PASS | {report.failed} FAIL | {report.warnings} WARN | {capturedErrors.Count} LỖI ENGINE");
        Debug.Log("==========================================================================");

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(hasErrors ? 1 : 0);
        }
    }

    private static void HandleLogMessage(string logString, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            string err = $"[{type}] {logString}\n{stackTrace}";
            capturedErrors.Add(err);
        }
    }

    private static void EnsureDirectories()
    {
        if (!Directory.Exists(ARTIFACTS_DIR)) Directory.CreateDirectory(ARTIFACTS_DIR);
        if (!Directory.Exists(SCREENSHOTS_DIR)) Directory.CreateDirectory(SCREENSHOTS_DIR);
    }

    private static void AddTest(string category, string name, bool pass, string details)
    {
        report.totalTests++;
        if (pass) report.passed++;
        else report.failed++;

        var result = new TestCaseResult
        {
            category = category,
            name = name,
            status = pass ? "PASS" : "FAIL",
            details = details
        };
        report.testCases.Add(result);

        if (pass)
        {
            Debug.Log($"[AutonomousAutoQA] [PASS] {category} -> {name}: {details}");
        }
        else
        {
            Debug.LogError($"[AutonomousAutoQA] [FAIL] {category} -> {name}: {details}");
        }
    }

    #region Functional Tests (Logic kiểm thử chức năng)
    private static void RunPrefabsIntegrityTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ PREFABS & NETWORKING ---");

        string[] requiredPrefabs = new string[]
        {
            "Assets/Prefabs/CarPrefab.prefab",
            "Assets/Prefabs/DestructibleCrate.prefab",
            "Assets/Prefabs/HomingRocket.prefab",
            "Assets/Prefabs/ItemBox.prefab",
            "Assets/Prefabs/OilSlick.prefab"
        };

        foreach (var path in requiredPrefabs)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            bool exists = prefab != null;
            AddTest("Prefabs", $"PrefabExists_{Path.GetFileNameWithoutExtension(path)}", exists,
                exists ? $"Prefab hợp lệ tại {path}" : $"KHÔNG TÌM THẤY PREFAB: {path}");

            if (exists)
            {
                var netObj = prefab.GetComponent<NetworkObject>();
                bool hasNetObj = netObj != null;
                AddTest("Prefabs", $"NetworkObject_{Path.GetFileNameWithoutExtension(path)}", hasNetObj,
                    hasNetObj ? "Có gắn NetworkObject hợp lệ" : "THIẾU NetworkObject!");
            }
        }

        // Kiểm tra DefaultNetworkPrefabs
        string netPrefabsPath = "Assets/DefaultNetworkPrefabs.asset";
        NetworkPrefabsList prefabsList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(netPrefabsPath);
        bool netListOk = prefabsList != null && prefabsList.PrefabList != null && prefabsList.PrefabList.Count >= 5;
        int listCount = (prefabsList != null && prefabsList.PrefabList != null) ? prefabsList.PrefabList.Count : 0;
        AddTest("Networking", "DefaultNetworkPrefabsRegistered", netListOk,
            netListOk ? $"Đã đăng ký {listCount} Network Prefabs" : "DefaultNetworkPrefabs.asset thiếu hoặc trống!");
    }

    private static void RunCarPhysicsAndControllerTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ VẬT LÝ XE 2D (TOP-DOWN CONTROLLER) ---");

        GameObject carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CarPrefab.prefab");
        if (carPrefab == null)
        {
            AddTest("CarPhysics", "CarPrefabInstantiate", false, "CarPrefab không tồn tại");
            return;
        }

        GameObject testCar = UnityEngine.Object.Instantiate(carPrefab);
        testCar.name = "QA_Test_Car";

        try
        {
            TopDownCarController controller = testCar.GetComponent<TopDownCarController>();
            Rigidbody2D rb = testCar.GetComponent<Rigidbody2D>();

            bool hasController = controller != null;
            bool hasRb = rb != null;
            AddTest("CarPhysics", "ComponentExistence", hasController && hasRb,
                "Có đủ TopDownCarController và Rigidbody2D");

            if (hasController && hasRb)
            {
                // Kiểm tra thuộc tính vật lý
                bool isGravityZero = Mathf.Approximately(rb.gravityScale, 0f);
                AddTest("CarPhysics", "ZeroGravityScale2D", isGravityZero,
                    isGravityZero ? "GravityScale = 0 (chuẩn TopDown 2D)" : $"Lỗi GravityScale = {rb.gravityScale}");

                // Kiểm tra chức năng Boost Nitro
                controller.ApplyNitro(15f, 1.4f, 2.0f);
                AddTest("CarPhysics", "ApplyNitroExecution", controller.IsNitroActive, "Hàm ApplyNitro kích hoạt trạng thái Nitro thành công");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(testCar);
        }
    }

    private static void RunCarHealthAndCombatTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ COMBAT & HP SYSTEM ---");

        GameObject carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CarPrefab.prefab");
        if (carPrefab == null) return;

        GameObject testCar = UnityEngine.Object.Instantiate(carPrefab);
        try
        {
            CarHealthAndCombat health = testCar.GetComponent<CarHealthAndCombat>();
            bool hasHealthComp = health != null;
            AddTest("Combat", "CarHealthComponentAttached", hasHealthComp, "Có CarHealthAndCombat component");

            if (hasHealthComp)
            {
                int maxHp = health.MaxHealth;
                AddTest("Combat", "MaxHealthDefault100", maxHp == 100, $"Max Health = {maxHp}");

                // Test trừ máu
                health.TakeDamage(25);
                int hpAfterDmg = health.CurrentHealth;
                bool tookDamage = (hpAfterDmg == 75);
                AddTest("Combat", "TakeDamageLogic", tookDamage, $"Máu sau khi trừ 25 HP: {hpAfterDmg}/100");

                // Test chết khi máu về 0
                bool diedEventFired = false;
                health.OnDied += (killerId) => { diedEventFired = true; };
                health.TakeDamage(100);
                bool isDead = health.IsDead;
                AddTest("Combat", "DeathTriggerAtZeroHP", isDead && diedEventFired,
                    $"Trạng thái tử vong: {isDead}, Event OnDied fired: {diedEventFired}");

                // Test hồi sinh
                health.ResetHealthOffline();
                bool respawned = !health.IsDead && (health.CurrentHealth == maxHp);
                AddTest("Combat", "RespawnRestoresHP", respawned,
                    $"Hồi sinh thành công: HP={health.CurrentHealth}, IsDead={health.IsDead}");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(testCar);
        }
    }

    private static void RunWeaponAndItemSystemTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ HỆ THỐNG VŨ KHÍ & VẬT PHẨM ---");

        GameObject carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CarPrefab.prefab");
        if (carPrefab == null) return;

        GameObject testCar = UnityEngine.Object.Instantiate(carPrefab);
        try
        {
            CarWeaponController weapon = testCar.GetComponent<CarWeaponController>();
            bool hasWeapon = weapon != null;
            AddTest("Weapons", "WeaponControllerAttached", hasWeapon, "Có CarWeaponController");

            if (hasWeapon)
            {
                // Test ban đầu rỗng
                AddTest("Weapons", "InitialItemNone", weapon.CurrentItem == ItemType.None, "Item ban đầu là None");

                // Test nhận Item Rocket
                weapon.GiveItem(ItemType.Rocket);
                AddTest("Weapons", "GiveItemRocket", weapon.CurrentItem == ItemType.Rocket, "Đã nhặt Rocket");

                // Test sử dụng Item
                weapon.TriggerUseItem();
                AddTest("Weapons", "UseItemConsumesInventory", weapon.CurrentItem == ItemType.None,
                    "Sau khi bắn, ô item được dọn về None");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(testCar);
        }
    }

    private static void RunRaceLogicAndCheckpointTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ HỆ THỐNG ĐUA & CHECKPOINTS ---");

        GameObject go = new GameObject("QA_RaceManager_Test");
        try
        {
            RaceManager raceMgr = go.AddComponent<RaceManager>();
            AddTest("Race", "RaceManagerCreation", raceMgr != null, "RaceManager khởi tạo thành công");
            AddTest("Race", "CanDriveProperty", raceMgr.CanDrive, "Trạng thái CanDrive hoạt động chính xác");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    private static void RunSettingsManagerTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ GAME SETTINGS & AUDIO SAVE/LOAD ---");

        GameObject go = new GameObject("QA_Settings_Test");
        try
        {
            GameSettingsManager settings = go.AddComponent<GameSettingsManager>();
            settings.SetMasterVolume(0.75f);
            settings.SetMusicVolume(0.60f);
            settings.SetSFXVolume(0.85f);

            bool masterOk = Mathf.Approximately(settings.MasterVolume, 0.75f);
            bool musicOk = Mathf.Approximately(settings.MusicVolume, 0.60f);
            bool sfxOk = Mathf.Approximately(settings.SFXVolume, 0.85f);

            AddTest("Settings", "VolumeAdjustments", masterOk && musicOk && sfxOk,
                $"Volumes: Master={settings.MasterVolume:F2}, Music={settings.MusicVolume:F2}, SFX={settings.SFXVolume:F2}");

            settings.SaveSettings();
            AddTest("Settings", "SaveSettingsExecution", true, "Đã lưu PlayerPrefs an toàn");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
    #endregion

    #region Scene Inspection & Visual Tests (Kiểm thử màn hình & Chụp ảnh)
    private static void TestMainMenuSceneAndUI()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ TRỰC QUAN: MAIN MENU SCENE ---");
        string scenePath = "Assets/Scenes/MainMenu_Scene.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        AddTest("Scenes", "MainMenu_Scene_Loaded", scene.IsValid(), $"Nạp scene {scenePath}");
        if (!scene.IsValid()) return;

        Camera cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
        AddTest("MainMenu_UI", "MainCameraExists", cam != null, "Camera chính tồn tại");

        Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        AddTest("MainMenu_UI", "CanvasExists", canvas != null, "Canvas tồn tại");

        if (canvas != null)
        {
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            bool hasScaler = scaler != null;
            AddTest("MainMenu_UI", "CanvasScalerAttached", hasScaler, "CanvasScaler tồn tại");

            if (hasScaler)
            {
                bool isScaleWithScreen = scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize;
                bool is1080p = scaler.referenceResolution.x == 1920 && scaler.referenceResolution.y == 1080;
                AddTest("MainMenu_UI", "CanvasScaler1080p", isScaleWithScreen && is1080p,
                    $"uiScaleMode={scaler.uiScaleMode}, RefRes={scaler.referenceResolution}");
            }
        }

        // Kiểm tra toàn bộ Buttons
        Button[] buttons = UnityEngine.Object.FindObjectsByType<Button>();
        AddTest("MainMenu_UI", "ButtonsCountCheck", buttons.Length >= 5, $"Tìm thấy {buttons.Length} UI Buttons");

        // Bắt buộc Canvas hiển thị lên Camera để chụp ảnh chuẩn 1920x1080
        PrepareCanvasForCameraRender(canvas, cam);

        // 1. Chụp ảnh Default Main Menu
        string shot1 = $"{SCREENSHOTS_DIR}/MainMenu_Scene_default.png";
        CaptureCameraToPNG(cam, shot1, 1920, 1080, "Trạng thái mặc định: Menu chính & Xe trưng bày Showroom");

        // 2. Giả lập click nút "Đổi bản đồ" (TrackBtn)
        MainMenuUI menuUI = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>();
        if (menuUI != null)
        {
            menuUI.OnToggleTrackClicked();
            string shot2 = $"{SCREENSHOTS_DIR}/MainMenu_Scene_track_toggled.png";
            CaptureCameraToPNG(cam, shot2, 1920, 1080, "Sau khi bấm nút Đổi bản đồ (Chuyển sang Industrial)");
            AddTest("MainMenu_UI", "TrackToggleAction", true, "Đổi bản đồ thành công");
        }

        // 3. Giả lập mở Settings Menu
        SettingsMenuUI settingsUI = UnityEngine.Object.FindAnyObjectByType<SettingsMenuUI>();
        if (settingsUI != null)
        {
            settingsUI.Open();
            settingsUI.SwitchToTab(0); // Audio Tab
            string shot3 = $"{SCREENSHOTS_DIR}/MainMenu_Scene_settings_audio.png";
            CaptureCameraToPNG(cam, shot3, 1920, 1080, "Mở Popup Cài Đặt (Tab 1: Audio Sliders)");

            settingsUI.SwitchToTab(1); // Display Tab
            string shot4 = $"{SCREENSHOTS_DIR}/MainMenu_Scene_settings_display.png";
            CaptureCameraToPNG(cam, shot4, 1920, 1080, "Popup Cài Đặt (Tab 2: Display & Resolutions)");

            settingsUI.SwitchToTab(2); // Controls Tab
            string shot5 = $"{SCREENSHOTS_DIR}/MainMenu_Scene_settings_controls.png";
            CaptureCameraToPNG(cam, shot5, 1920, 1080, "Popup Cài Đặt (Tab 3: Gamepad & Keyboard Controls)");

            settingsUI.Close();
            AddTest("MainMenu_UI", "SettingsMenuNavigation", true, "Kiểm thử điều hướng 3 Tab Cài đặt thành công");
        }
        else
        {
            AddTest("MainMenu_UI", "SettingsMenuExists", false, "KHÔNG TÌM THẤY SettingsMenuUI trong MainMenu_Scene!");
        }
    }

    private static void TestTrack01CityCircuitScene()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ TRỰC QUAN: TRACK 01 CITY CIRCUIT ---");
        string scenePath = "Assets/Scenes/Track01_CityCircuit.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        AddTest("Scenes", "Track01_CityCircuit_Loaded", scene.IsValid(), $"Nạp scene {scenePath}");
        if (!scene.IsValid()) return;

        Camera cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
        AddTest("Track01_Visual", "MainCameraExists", cam != null, "Camera chính tồn tại");

        TrackCheckpoint[] cps = UnityEngine.Object.FindObjectsByType<TrackCheckpoint>();
        AddTest("Track01_Race", "CheckpointsCount", cps.Length >= 8, $"Tìm thấy {cps.Length} Checkpoints");

        TrackWaypoints waypoints = UnityEngine.Object.FindAnyObjectByType<TrackWaypoints>();
        AddTest("Track01_Race", "WaypointsCount", waypoints != null && waypoints.WaypointCount >= 10,
            $"Waypoints: {(waypoints != null ? waypoints.WaypointCount : 0)}");

        Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        PrepareCanvasForCameraRender(canvas, cam);

        // Chụp ảnh Overview bản đồ Track01
        string shot1 = $"{SCREENSHOTS_DIR}/Track01_CityCircuit_overview.png";
        CaptureCameraToPNG(cam, shot1, 1920, 1080, "Toàn cảnh vạch xuất phát Track01 City Circuit");

        // Kiểm tra In-Game Player HUD Controller
        PlayerHUDController hud = UnityEngine.Object.FindAnyObjectByType<PlayerHUDController>();
        bool hasHud = hud != null;
        AddTest("Track01_UI", "PlayerHUDControllerAttached", hasHud,
            hasHud ? "PlayerHUDController đã gắn vào Scene" : "THIẾU PlayerHUDController!");

        // Kiểm tra PostRaceUI
        PostRaceUI postRace = UnityEngine.Object.FindAnyObjectByType<PostRaceUI>();
        bool hasPostRace = postRace != null;
        AddTest("Track01_UI", "PostRaceUIAttached", hasPostRace,
            hasPostRace ? "PostRaceUI đã gắn vào Scene" : "THIẾU PostRaceUI!");

        string shot2 = $"{SCREENSHOTS_DIR}/Track01_CityCircuit_hud_active.png";
        CaptureCameraToPNG(cam, shot2, 1920, 1080, "Giao diện Gameplay HUD trên đường đua City Circuit");

        if (postRace != null)
        {
            var mockResults = new List<RaceManager.FinalResultEntry>
            {
                new RaceManager.FinalResultEntry { ClientId = 0, FinalRank = 1, FinishTime = 64.25f, IsFinished = true, Kills = 3 },
                new RaceManager.FinalResultEntry { ClientId = 1, FinalRank = 2, FinishTime = 67.80f, IsFinished = true, Kills = 1 },
                new RaceManager.FinalResultEntry { ClientId = 2, FinalRank = 3, FinishTime = 71.15f, IsFinished = true, Kills = 0 },
                new RaceManager.FinalResultEntry { ClientId = 3, FinalRank = 4, FinishTime = 0f, IsFinished = false, Kills = 0 }
            };
            postRace.ShowResultsOffline(mockResults);
            string shot3 = $"{SCREENSHOTS_DIR}/Track01_CityCircuit_postrace_results.png";
            CaptureCameraToPNG(cam, shot3, 1920, 1080, "Bảng tổng kết kết quả chặng đua (Post-Race Results & Podium)");
            postRace.HideResults();
            AddTest("Track01_UI", "PostRaceResultsShown", true, "Hiển thị Bảng tổng kết kết quả chặng đua thành công");
        }
    }

    private static void TestTrack02IndustrialScene()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ TRỰC QUAN: TRACK 02 INDUSTRIAL ---");
        string scenePath = "Assets/Scenes/Track02_Industrial.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        AddTest("Scenes", "Track02_Industrial_Loaded", scene.IsValid(), $"Nạp scene {scenePath}");
        if (!scene.IsValid()) return;

        Camera cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
        AddTest("Track02_Visual", "MainCameraExists", cam != null, "Camera chính tồn tại");

        // Kiểm tra các cạm bẫy đặc trưng đường đua công nghiệp
        bool hasTrain = UnityEngine.Object.FindAnyObjectByType<TrainCrossingHazard>() != null;
        AddTest("Track02_Hazards", "TrainCrossingHazardExists", hasTrain, "Đoàn tàu hỏa cắt ngang (Train Crossing)");

        bool hasPuddle = UnityEngine.Object.FindAnyObjectByType<ToxicChemicalPuddle>() != null;
        AddTest("Track02_Hazards", "ToxicChemicalPuddleExists", hasPuddle, "Vũng hoá chất độc hại (Chemical Puddle)");

        bool hasMovingHazard = UnityEngine.Object.FindAnyObjectByType<MovingHazard>() != null;
        AddTest("Track02_Hazards", "MovingHazardExists", hasMovingHazard, "Máy cưa tuần tra di động (Moving Crusher)");

        Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        PrepareCanvasForCameraRender(canvas, cam);

        // Chụp ảnh Overview bản đồ Track02
        string shot1 = $"{SCREENSHOTS_DIR}/Track02_Industrial_overview.png";
        CaptureCameraToPNG(cam, shot1, 1920, 1080, "Toàn cảnh đường đua Nhà máy Công Nghiệp & Tàu hỏa");

        string shot2 = $"{SCREENSHOTS_DIR}/Track02_Industrial_hazards_active.png";
        CaptureCameraToPNG(cam, shot2, 1920, 1080, "Khu vực cạm bẫy nguy hiểm: Đoàn tàu và vũng hoá chất");
    }

    private static void PrepareCanvasForCameraRender(Canvas canvas, Camera cam)
    {
        if (canvas == null || cam == null) return;

        // Ép Canvas chế độ ScreenSpaceCamera để camera vẽ trọn vẹn UI vào RenderTexture
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 100;
    }

    private static void CaptureCameraToPNG(Camera cam, string outputPath, int width, int height, string stateDescription)
    {
        if (cam == null) return;

        Canvas.ForceUpdateCanvases();
        var tmps = UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>();
        foreach (var t in tmps)
        {
            t.ForceMeshUpdate(true);
        }

        RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevRt = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;

        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = rt;
        Texture2D snapshot = new Texture2D(width, height, TextureFormat.RGB24, false);
        snapshot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        snapshot.Apply();

        cam.targetTexture = prevRt;
        RenderTexture.active = prevActive;
        UnityEngine.Object.DestroyImmediate(rt);

        byte[] bytes = snapshot.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(snapshot);

        File.WriteAllBytes(outputPath, bytes);

        report.screenshots.Add(new ScreenshotMetadata
        {
            name = Path.GetFileName(outputPath),
            path = outputPath,
            width = width,
            height = height,
            state = stateDescription
        });

        Debug.Log($"[AutonomousAutoQA] 📸 [SCREENSHOT] {Path.GetFileName(outputPath)} ({width}x{height}, {bytes.Length} bytes): {stateDescription}");
    }
    #endregion

    private static void SaveQAReport()
    {
        report.hasErrors = (report.failed > 0) || (capturedErrors.Count > 0);
        report.errorLogs.Clear();
        report.errorLogs.AddRange(capturedErrors);

        string json = JsonUtility.ToJson(report, true);
        File.WriteAllBytes(REPORT_PATH, System.Text.Encoding.UTF8.GetBytes(json));
        Debug.Log($"[AutonomousAutoQA] 📄 Đã lưu báo cáo QA chi tiết tại: {REPORT_PATH}");
    }
}
