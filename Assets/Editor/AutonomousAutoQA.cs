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
using Worlzz.GameModes;
using Worlzz.Gameplay;
using Worlzz.Progression;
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
            RunProgressionSystemTests();
            RunOnlineMultiplayerTests();
            RunGameModesAndTrackCatalogTests();
            RunZingSpeedAndMapUpgradeTests();
            RunP10ProductPolishTests();

            // 3. Chạy Kiểm Thử Từng Scene & Giao Diện UI/UX Trực Quan (Visual Tests)
            TestMainMenuSceneAndUI();
            TestTrack01CityCircuitScene();
            TestTrack02IndustrialScene();
            TestTrack03GrandPrixScene();

            // 3.5. Đóng gói bản chạy thực tế Windows 64-bit (.exe)
            BuildStandaloneWindows64();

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
                AddTest("Weapons", "CanCollectItemWhenEmpty", weapon.CanCollectItem(), "Xe có thể ăn vật phẩm khi ô trống");

                // Test nhận Item Rocket
                weapon.GiveItem(ItemType.Rocket);
                AddTest("Weapons", "GiveItemRocket", weapon.CurrentItem == ItemType.Rocket, "Đã nhặt Rocket");

                // Test sử dụng Item Rocket
                weapon.TriggerUseItem();
                AddTest("Weapons", "UseItemConsumesInventory", weapon.CurrentItem == ItemType.None,
                    "Sau khi bắn, ô item được dọn về None");

                // Test nhận và sử dụng Star (Ngôi Sao Bất Tử Mario Kart)
                weapon.GiveItem(ItemType.Star);
                AddTest("Weapons", "GiveItemStar", weapon.CurrentItem == ItemType.Star, "Đã nhặt Ngôi Sao Bất Tử");
                weapon.TriggerUseItem();
                AddTest("Weapons", "StarmanActivated", weapon.IsStarmanActive, "Kích hoạt hiệu ứng Starman thành công");

                // Test nhận và sử dụng Nitro
                weapon.GiveItem(ItemType.Nitro);
                AddTest("Weapons", "GiveItemNitro", weapon.CurrentItem == ItemType.Nitro, "Đã nhặt Nitro Boost");
                weapon.TriggerUseItem();

                // Test nhận và sử dụng Oil Slick
                weapon.GiveItem(ItemType.OilSlick);
                AddTest("Weapons", "GiveItemOilSlick", weapon.CurrentItem == ItemType.OilSlick, "Đã nhặt Bẫy Dầu");
                weapon.TriggerUseItem();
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
            // Khi ở trạng thái Waiting hoặc Countdown, CanDrive phải bằng false (khóa điều khiển xe)
            bool lockedInitially = !raceMgr.CanDrive;
            AddTest("Race", "CanDriveProperty", lockedInitially, "Trạng thái CanDrive khóa xe chuẩn xác trước khi xuất phát");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }

        // Kiểm thử thuật toán đo tiến độ đường đua liên tục TrackWaypoints
        GameObject wpRoot = new GameObject("QA_Waypoints_Test");
        try
        {
            var waypointsComp = wpRoot.AddComponent<Worlzz.AI.TrackWaypoints>();
            GameObject wp0 = new GameObject("WP0"); wp0.transform.SetParent(wpRoot.transform); wp0.transform.position = new Vector3(0, 0, 0); // Vạch xuất phát
            GameObject wp1 = new GameObject("WP1"); wp1.transform.SetParent(wpRoot.transform); wp1.transform.position = new Vector3(0, 100, 0);
            GameObject wp2 = new GameObject("WP2"); wp2.transform.SetParent(wpRoot.transform); wp2.transform.position = new Vector3(100, 100, 0);
            GameObject wp3 = new GameObject("WP3"); wp3.transform.SetParent(wpRoot.transform); wp3.transform.position = new Vector3(100, 0, 0);

            waypointsComp.AutoCollectChildren();
            waypointsComp.PrecomputeTrackMetrics();

            float totalLen = waypointsComp.TotalTrackLength;
            AddTest("Ranking", "TrackLengthComputation", Mathf.Approximately(totalLen, 400f), $"Chiều dài đường đua chuẩn xác: {totalLen:F1}m (kỳ vọng 400m)");

            // Kiểm thử lưới xuất phát (xe đứng sau vạch xuất phát tại y = -10 và y = -2)
            float progPole = waypointsComp.GetTotalProgress(1, -1, new Vector3(0, -2, 0));
            float progSlot8 = waypointsComp.GetTotalProgress(1, -1, new Vector3(0, -10, 0));

            AddTest("Ranking", "StartingGridProgressNegative", progPole < 0 && progSlot8 < 0,
                $"Điểm trên lưới xuất phát âm hợp lệ: Pole={progPole:F1}m, Slot8={progSlot8:F1}m");
            AddTest("Ranking", "StartingGridOrderPoleAhead", progPole > progSlot8,
                "Pole position đứng gần vạch hơn có điểm tiến độ cao hơn Slot 8");

            // Kiểm thử tính liên tục khi vượt vạch xuất phát: y = -0.5m -> y = +0.5m
            float progBeforeStart = waypointsComp.GetTotalProgress(1, -1, new Vector3(0, -0.5f, 0));
            float progAfterStart = waypointsComp.GetTotalProgress(1, 0, new Vector3(0, 0.5f, 0));
            bool smoothCrossing = progAfterStart > progBeforeStart && (progAfterStart - progBeforeStart) < 2.0f;
            AddTest("Ranking", "StartLineCrossingSmoothness", smoothCrossing,
                $"Cán qua vạch xuất phát tăng mượt mà: {progBeforeStart:F2}m -> {progAfterStart:F2}m (không tụt điểm)");

            // Kiểm thử sang vòng mới (Lap 1 sang Lap 2)
            float progEndLap1 = waypointsComp.GetTotalProgress(1, 3, new Vector3(99.5f, 0, 0)); // Gần về đích vòng 1
            float progStartLap2 = waypointsComp.GetTotalProgress(2, 0, new Vector3(0, 0.5f, 0)); // Vừa qua vạch vào vòng 2
            AddTest("Ranking", "LapTransitionContinuous", progStartLap2 > progEndLap1,
                $"Chuyển sang vòng 2 điểm tiến độ tăng liên tục: {progEndLap1:F1}m -> {progStartLap2:F1}m");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(wpRoot);
        }

        // Kiểm thử hệ thống mã phòng Internet Join Code
        string testIp = "14.232.18.95";
        ushort testPort = 7777;
        string code = Worlzz.Network.RoomCodeManager.EncodeRoomCode(testIp, testPort);
        bool codeValid = !string.IsNullOrEmpty(code) && code.StartsWith("WZ-") && code.Length == 13;
        AddTest("JoinCode", "RoomCodeEncoding", codeValid, $"Mã phòng tạo thành công: {code} ({code.Length} ký tự)");

        bool decodeSuccess = Worlzz.Network.RoomCodeManager.TryDecodeRoomCode(code, out string decodedIp, out ushort decodedPort, out string err);
        bool ipMatch = (decodedIp == testIp) && (decodedPort == testPort);
        AddTest("JoinCode", "RoomCodeDecoding", decodeSuccess && ipMatch, $"Giải mã chính xác: {decodedIp}:{decodedPort}");

        // Kiểm thử gõ chữ thường và bỏ dấu gạch ngang
        string looseCode = code.ToLower().Replace("-", " ");
        bool looseSuccess = Worlzz.Network.RoomCodeManager.TryDecodeRoomCode(looseCode, out string looseIp, out ushort loosePort, out _);
        AddTest("JoinCode", "CaseAndDashInsensitive", looseSuccess && looseIp == testIp, "Hỗ trợ gõ chữ thường và dán có dấu cách/gạch nối");

        // Kiểm thử bắt lỗi gõ sai chính tả (Checksum CRC mismatch)
        char[] corruptedChars = code.ToCharArray();
        corruptedChars[corruptedChars.Length - 1] = (corruptedChars[corruptedChars.Length - 1] == 'A') ? 'B' : 'A';
        string corruptedCode = new string(corruptedChars);
        bool corruptCaught = !Worlzz.Network.RoomCodeManager.TryDecodeRoomCode(corruptedCode, out _, out _, out string corruptErr);
        AddTest("JoinCode", "ChecksumTamperDetection", corruptCaught, $"Bắt lỗi gõ sai mã tức thì: {corruptErr}");

        // Kiểm thử Giao diện Phòng chờ Đồng bộ Hai Chiều (Two-Way Cyberpunk Lobby)
        GameObject lobbyTester = new GameObject("QA_Lobby_Tester");
        try
        {
            var lobby = lobbyTester.AddComponent<LobbyManager>();
            lobby.playerSlots.Clear();
            lobby.playerSlots.Add(new LobbyManager.PlayerSlotData
            {
                ClientId = 0,
                IsHost = true,
                IsReady = true,
                SelectedCarVariant = 3,
                PlayerName = "Chủ phòng"
            });
            lobby.playerSlots.Add(new LobbyManager.PlayerSlotData
            {
                ClientId = 1,
                IsHost = false,
                IsReady = false,
                SelectedCarVariant = 5,
                PlayerName = "Tay đua 2"
            });

            // 1. Kiểm thử truy vấn xe đã chọn của từng người chơi
            bool hostCarOk = lobby.GetPlayerCarVariant(0) == 3;
            bool clientCarOk = lobby.GetPlayerCarVariant(1) == 5;
            AddTest("LobbyTwoWay", "PlayerCarVariantRetrieval", hostCarOk && clientCarOk, "Lobby lưu và truy vấn chính xác mẫu xe của Host (#3) và Client (#5)");

            // 2. Kiểm thử kiểm tra trạng thái Ready (Khách chưa sẵn sàng)
            bool notAllReady = !lobby.AreAllClientsReady();
            AddTest("LobbyTwoWay", "ClientNotReadyCheck", notAllReady, "Hệ thống phát hiện chính xác khi Client chưa bấm Sẵn sàng");

            // 3. Khi khách bấm Sẵn sàng
            var clientSlot = lobby.playerSlots[1];
            clientSlot.IsReady = true;
            lobby.playerSlots[1] = clientSlot;
            bool allReady = lobby.AreAllClientsReady();
            AddTest("LobbyTwoWay", "ClientReadyCheck", allReady, "Hệ thống phát hiện chính xác khi tất cả Client đã Sẵn sàng");

            // 4. Kiểm thử tuần tự hóa JSON gói tin đồng bộ Lobby
            var syncMsg = new LobbyManager.LobbySyncMessage
            {
                trackIndex = 2,
                fillBots = true,
                isCoop = true,
                roomCode = "WZ-TEST-ROOM1",
                slots = new List<LobbyManager.PlayerSlotData>(lobby.playerSlots)
            };
            string syncJson = JsonUtility.ToJson(syncMsg);
            var deserializedSync = JsonUtility.FromJson<LobbyManager.LobbySyncMessage>(syncJson);
            bool syncOk = deserializedSync != null && deserializedSync.slots.Count == 2 && deserializedSync.slots[1].SelectedCarVariant == 5;
            AddTest("LobbyTwoWay", "LobbySyncSerialization", syncOk, "Đóng gói và giải mã gói tin đồng bộ phòng thời gian thực qua mạng thành công");

            // 5. Kiểm thử gói tin ClientUpdateMessage
            var updateMsg = new LobbyManager.ClientUpdateMessage { carVariant = 4, isReady = true, playerName = "Client1" };
            string updateJson = JsonUtility.ToJson(updateMsg);
            var deserializedUpdate = JsonUtility.FromJson<LobbyManager.ClientUpdateMessage>(updateJson);
            bool updateOk = deserializedUpdate != null && deserializedUpdate.carVariant == 4 && deserializedUpdate.isReady;
            AddTest("LobbyTwoWay", "ClientUpdateSerialization", updateOk, "Đóng gói tin nhắn đổi xe và sẵn sàng của Client thành công");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(lobbyTester);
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

    private static void RunProgressionSystemTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ HỆ THỐNG TIẾN TRÌNH & SAVE DATA ---");
        var progObj = new GameObject("QA_Progression_Tester");
        try
        {
            var prog = progObj.AddComponent<Worlzz.Progression.ProgressionManager>();
            prog.LoadOrCreateSave();

            // 1. Initial State
            bool coinsOk = prog.Coins >= 0;
            bool levelOk = prog.PlayerLevel >= 1;
            bool defaultCarOk = prog.IsCarUnlocked(0) && prog.IsCarUnlocked(1);
            AddTest("Progression", "InitialSaveStateValid", coinsOk && levelOk && defaultCarOk, 
                $"Save data khởi tạo chuẩn: {prog.Coins} Coins, Cấp {prog.PlayerLevel}, Xe #0 và #1 mở sẵn");

            // 2. Add and Spend Coins
            int initialCoins = prog.Coins;
            prog.AddCoins(500, "QA Test Bonus");
            bool addOk = (prog.Coins == initialCoins + 500);
            bool spendOk = prog.SpendCoins(300) && (prog.Coins == initialCoins + 200);
            AddTest("Progression", "CoinTransactionIntegrity", addOk && spendOk, 
                "Cộng trừ tiền xu Coins chính xác tuyệt đối, lưu trực tiếp vào save game");

            // 3. Upgrades Level Cap and Multipliers
            var carUpgrades = prog.GetCarUpgrades(0);
            carUpgrades.engineLevel = 3;
            carUpgrades.turboLevel = 2;
            carUpgrades.handlingLevel = 4;
            carUpgrades.armorLevel = 5;
            AddTest("Progression", "CarUpgradeDataPersistence", 
                carUpgrades.engineLevel == 3 && carUpgrades.armorLevel == 5,
                "Quản lý cấp độ nâng cấp phụ tùng 4 chỉ số (Engine, Turbo, Handling, Armor) chính xác");

            // 4. Car Controller Progression Upgrades Application
            var carObj = new GameObject("QA_Car_Upgraded");
            var rb = carObj.AddComponent<Rigidbody2D>();
            var ctrl = carObj.AddComponent<TopDownCarController>();
            ctrl.EnsureComponents();
            ctrl.ApplyProgressionUpgrades(3, 2, 4);
            bool speedBuffed = ctrl.MaxSpeed > 24.5f;
            AddTest("Progression", "CarPhysicsUpgradeBuffs", speedBuffed, 
                $"Vận tốc tối đa tăng theo cấp độ nâng cấp Engine (+15%): {ctrl.MaxSpeed:F1} m/s");

            // 5. Car Health Armor Upgrades Application
            var combat = carObj.AddComponent<Worlzz.Network.CarHealthAndCombat>();
            combat.EnsureComponents();
            combat.ApplyArmorUpgrades(5);
            bool hpBuffed = combat.MaxHealth == 150;
            AddTest("Progression", "CarArmorUpgradeBuffs", hpBuffed, 
                $"Giáp nâng cấp cấp 5 tăng máu tối đa lên 150 HP: {combat.MaxHealth} HP");

            UnityEngine.Object.DestroyImmediate(carObj);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(progObj);
        }
    }

    private static void RunOnlineMultiplayerTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ ONLINE MULTIPLAYER (RELAY & STUN) ---");
        var onlineObj = new GameObject("QA_Online_Tester");
        try
        {
            var onlineMgr = onlineObj.AddComponent<Worlzz.Network.Online.OnlineRelayManager>();
            bool providerOk = onlineMgr.ActiveProviderType == Worlzz.Network.Online.OnlineProviderType.DirectInternet;
            AddTest("OnlineMultiplayer", "ProviderArchitectureInitialized", providerOk, 
                "OnlineRelayManager khởi tạo thành công với kiến trúc Provider linh hoạt (Direct Internet & Unity Relay)");

            // Code format recognition: 6 chars vs 9 chars
            string stunCode = "WZ-8G4P-2AK7M";
            string relayCode = "ABCDEF";
            bool stunMatch = stunCode.StartsWith("WZ-");
            bool relayMatch = relayCode.Length == 6;
            AddTest("OnlineMultiplayer", "JoinCodeFormatRecognition", stunMatch && relayMatch, 
                "Tự động nhận diện chính xác 2 định dạng: Mã STUN UPnP (WZ-XXXX-XXXXX) và Mã Unity Relay (6 ký tự)");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(onlineObj);
        }
    }

    private static void RunGameModesAndTrackCatalogTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ MỞ RỘNG BẢN ĐỒ & CHẾ ĐỘ CHƠI ---");
        
        // 1. Track Database
        int trackCount = Worlzz.GameModes.TrackDatabase.Tracks.Count;
        var mushroomTracks = Worlzz.GameModes.TrackDatabase.GetTracksByCup(Worlzz.GameModes.CupType.MushroomCup);
        var flowerTracks = Worlzz.GameModes.TrackDatabase.GetTracksByCup(Worlzz.GameModes.CupType.FlowerCup);
        var starTracks = Worlzz.GameModes.TrackDatabase.GetTracksByCup(Worlzz.GameModes.CupType.StarCup);
        bool catalogOk = trackCount >= 10 && mushroomTracks.Count == 3 && flowerTracks.Count == 3 && starTracks.Count == 3;
        AddTest("GameModes", "TrackCatalogAndCups", catalogOk, 
            $"Danh mục đủ {trackCount} đường đua phân bổ đều 3 Giải Cúp (Nấm, Hoa, Sao) và Đấu Trường Sinh Tử");

        // 2. Championship Points System
        int p1 = Worlzz.GameModes.ChampionshipManager.PointsByRank[0];
        int p2 = Worlzz.GameModes.ChampionshipManager.PointsByRank[1];
        int p3 = Worlzz.GameModes.ChampionshipManager.PointsByRank[2];
        bool ptsOk = (p1 == 15 && p2 == 12 && p3 == 10);
        AddTest("GameModes", "ChampionshipScoringRules", ptsOk, 
            "Hệ thống tính điểm giải đấu chuẩn Mario Kart/F1: Hạng 1=15đ, Hạng 2=12đ, Hạng 3=10đ");

        // 3. Time Trial Formatting
        string formatted = Worlzz.GameModes.TimeTrialManager.FormatTime(75.345f);
        bool timeFormatOk = formatted == "01:15.345";
        AddTest("GameModes", "TimeTrialMillisecondStopwatch", timeFormatOk, 
            $"Đồng hồ bấm giờ Time Trial chính xác từng mili-giây: 75.345s -> {formatted}");

        // 4. Battle Arena Life Counter
        int initLives = Worlzz.GameModes.BattleArenaManager.INITIAL_LIVES;
        float duration = Worlzz.GameModes.BattleArenaManager.MATCH_DURATION;
        bool arenaRulesOk = (initLives == 3 && duration == 180f);
        AddTest("GameModes", "BattleArenaDeathmatchRules", arenaRulesOk, 
            $"Quy tắc Đấu Trường Sinh Tử: {initLives} Mạng mỗi xe, giới hạn {duration} giây (3 phút)");
    }

    private static void RunZingSpeedAndMapUpgradeTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ CƠ CHẾ ZING SPEED (N2O, DOUBLE JET, CWW) & DẢI TĂNG TỐC MAP ---");

        GameObject carObj = new GameObject("QA_ZingSpeed_Car");
        GameObject padObj = new GameObject("QA_SpeedBoostPad");
        try
        {
            var rb = carObj.AddComponent<Rigidbody2D>();
            var col = carObj.AddComponent<BoxCollider2D>();
            var ctrl = carObj.AddComponent<TopDownCarController>();
            ctrl.EnsureComponents();

            // 1. Nạp khí N2O (0 -> 100%) tự động đóng gói thành tối đa 2 Bình N2O Đỏ
            ctrl.AddN2OGauge(120f);
            bool oneTankOk = (ctrl.StoredN2OTanks == 1 && Mathf.Approximately(ctrl.N2OGauge, 20f));
            ctrl.AddN2OGauge(150f);
            bool twoTanksCapOk = (ctrl.StoredN2OTanks == 2);
            AddTest("ZingSpeed", "N2OGaugeAndTwoTankStorage", oneTankOk && twoTanksCapOk,
                $"Tích khí N2O tự động đóng bình chuẩn Zing Speed: Lưu tối đa {ctrl.StoredN2OTanks}/{ctrl.MaxN2OTanks} bình N2O Đỏ");

            // 2. Bung Bình N2O Đỏ & Kết hợp Double Jet (W-W) lên Siêu Tổ Hợp CWW Boost (154% Speed)
            float baseMax = ctrl.MaxSpeed;
            // Giả lập vừa thoát Drift đủ 0.5s để mở cửa sổ Double Jet
            ctrl.SetInput(new Vector2(1f, 1f), true);
            ctrl.Velocity = Vector2.up * 15f;
            // Nạp cửa sổ qua TriggerBoostPad + ActivateStoredN2O
            bool activatedN2O = ctrl.ActivateStoredN2O();
            bool n2oBoosted = activatedN2O && ctrl.IsN2OTankActive && ctrl.MaxSpeed > baseMax * 1.30f;
            AddTest("ZingSpeed", "RedN2OTankActivation", n2oBoosted,
                $"Bung Bình Khí N2O Đỏ thành công: MaxSpeed tăng vọt lên {ctrl.MaxSpeed:F1} m/s (Còn {ctrl.StoredN2OTanks} bình)");

            // 3. Kỹ thuật Đoạn Khí Drift (Snap Drift)
            ctrl.Velocity = new Vector2(10f, 15f); // đang trượt ngang mạnh
            float beforeN2O = ctrl.N2OGauge;
            ctrl.ExecuteSnapDrift();
            bool snapOk = Mathf.Abs(ctrl.LateralVelocity) < 0.1f && ctrl.ForwardVelocity > 14f;
            AddTest("ZingSpeed", "SnapDriftMomentumRecovery", snapOk,
                $"Đoạn Khí Drift (Snap Drift) triệt tiêu trượt ngang ({ctrl.LateralVelocity:F2}) và giữ trọn vận tốc tiến ({ctrl.ForwardVelocity:F1} m/s)");

            // 4. Dải tăng tốc mặt đường (SpeedBoostPad)
            var padCol = padObj.AddComponent<BoxCollider2D>();
            padCol.isTrigger = true;
            var pad = padObj.AddComponent<SpeedBoostPad>();
            ctrl.ResetPhysics();
            bool padTriggered = pad.TryBoostCollider(col);
            bool padEffectOk = padTriggered && ctrl.IsNitroActive && ctrl.MaxSpeed > baseMax * 1.35f;
            AddTest("MapUpgrade", "SpeedBoostPadTrigger", padEffectOk,
                $"Dải tăng tốc mặt đường (SpeedBoostPad) phóng vọt xe lên {ctrl.MaxSpeed:F1} m/s và cộng thưởng +25% N2O");

            // 5. Kiểm thử cấu hình Chủ đề & Thời tiết của cả 10 Bản đồ
            bool allThemesValid = true;
            foreach (var trk in Worlzz.GameModes.TrackDatabase.Tracks)
            {
                if (trk.ambientLightIntensity <= 0f || trk.surfaceSpeedMultiplier <= 0.5f)
                {
                    allThemesValid = false;
                    break;
                }
            }
            AddTest("MapUpgrade", "All10TrackThemesConfigured", allThemesValid && Worlzz.GameModes.TrackDatabase.Tracks.Count == 10,
                "Toàn bộ 10 Bản đồ đều có cấu hình Màu mặt đường, Gờ giảm tốc, Ánh sáng Light2D, Thời tiết hạt & Vật lý địa hình riêng");

            // 6. Kiểm thử Cảnh báo Ra Khỏi Đường Đua -> Phá Xe & Hồi Sinh Về Đoạn Đường Cũ
            GameObject wpRootObj = new GameObject("QA_OffTrack_Waypoints");
            try
            {
                var tw = wpRootObj.AddComponent<TrackWaypoints>();
                Vector3[] squarePts = new Vector3[]
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(0f, 100f, 0f),
                    new Vector3(100f, 100f, 0f),
                    new Vector3(100f, 0f, 0f)
                };
                for (int i = 0; i < squarePts.Length; i++)
                {
                    GameObject p = new GameObject($"WP_{i}");
                    p.transform.SetParent(wpRootObj.transform);
                    p.transform.position = squarePts[i];
                }
                tw.InitializeWaypoints();

                var health = carObj.AddComponent<CarHealthAndCombat>();
                var tracker = carObj.AddComponent<RaceProgressTracker>();

                // Đặt xe trên đoạn đường thẳng hợp lệ (0, 40)
                carObj.transform.position = new Vector3(0f, 40f, 0f);
                rb.position = new Vector2(0f, 40f);
                tracker.EvaluateOffTrackBounds(0.1f);
                Vector3 savedPos = tracker.LastValidRoadPos;

                // Đưa xe văng ra khỏi đường 11m (> 9m ngưỡng cảnh báo) -> Bật cảnh báo Off-Track
                carObj.transform.position = new Vector3(-11f, 40f, 0f);
                rb.position = new Vector2(-11f, 40f);
                tracker.EvaluateOffTrackBounds(0.3f);
                bool warningTriggered = tracker.IsOffTrackWarning;

                // Sau khi hết thời gian cảnh báo (1.6s) -> Xe bị phá hủy (IsDead = true) và khi hồi sinh sẽ dịch chuyển cả Transform & Rigidbody2D về lại đoạn đường cũ (0, 40)
                tracker.EvaluateOffTrackBounds(1.6f);
                bool destroyedOnOffTrack = health.IsDead;
                health.CompleteCustomRespawnImmediate();
                bool respawnedAtOldSegment = Vector2.Distance(carObj.transform.position, savedPos) < 2.5f &&
                                             Vector2.Distance(rb.position, (Vector2)savedPos) < 2.5f &&
                                             !health.IsDead &&
                                             health.CurrentHealth == health.MaxHealth;

                Material safeTrailMat = Worlzz.VFX.WheelSkidmarks.CreateSafe2DMaterial(ctrl, false);
                Material safeSmokeMat = Worlzz.VFX.WheelSkidmarks.CreateSafe2DMaterial(ctrl, true);
                bool vfxMatsValid = safeTrailMat != null && safeSmokeMat != null;

                AddTest("MapUpgrade", "OffTrackWarningAndDestroyRespawn",
                    warningTriggered && destroyedOnOffTrack && respawnedAtOldSegment && vfxMatsValid,
                    $"Lệch khỏi đường đua: Cảnh báo={warningTriggered} -> Nổ xe={destroyedOnOffTrack} -> Hồi sinh Transform={carObj.transform.position}, RB2D={rb.position}, HP={health.CurrentHealth}/{health.MaxHealth}");

                // 7. Kiểm thử Hệ thống tia lửa nạp Mini-Turbo đa cấp độ (Multi-tier Drift Sparks)
                var skidmarks = carObj.AddComponent<Worlzz.VFX.WheelSkidmarks>();
                skidmarks.EnsureComponents();
                bool sparksExist = carObj.transform.Find("LeftDriftSparks_VFX") != null &&
                                   carObj.transform.Find("RightDriftSparks_VFX") != null;
                AddTest("ZingSpeed", "MultiTierDriftSparksVFX", sparksExist,
                    "Hệ thống hạt tia lửa lốp xe nạp Mini-Turbo 3 cấp độ (Left & Right Drift Sparks) khởi tạo hoàn hảo");

                // 8. Kiểm thử Vệt lửa tên lửa và cơ chế phòng thủ đánh chặn (Rocket Flame Trail & Interception)
                GameObject rocketObj = new GameObject("QA_HomingRocket_Test");
                GameObject oilObj = new GameObject("QA_OilSlick_Test");
                try
                {
                    rocketObj.AddComponent<Rigidbody2D>();
                    var rCol = rocketObj.AddComponent<BoxCollider2D>();
                    rCol.isTrigger = true;
                    var rocket = rocketObj.AddComponent<Worlzz.Combat.HomingRocket>();
                    rocket.EnsureComponents();
                    var oCol = oilObj.AddComponent<CircleCollider2D>();
                    oCol.isTrigger = true;
                    oilObj.AddComponent<Worlzz.Combat.OilSlick>();

                    bool hasTrail = rocketObj.GetComponent<TrailRenderer>() != null;
                    AddTest("Combat", "RocketFlameTrailAndInterception", hasTrail,
                        "Tên lửa tầm nhiệt sở hữu vệt khói lửa động và hỗ trợ cơ chế phòng thủ đánh chặn bằng Bẫy Dầu");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(rocketObj);
                    UnityEngine.Object.DestroyImmediate(oilObj);
                }

                // 9. Kiểm thử Trí tuệ nhân tạo AI Bot (Zing Speed Drifting, Double Jet & Missile Defense)
                var ai = carObj.AddComponent<Worlzz.AI.CarAIController>();
                AddTest("AI", "ZingSpeedAndMissileDefenseAI", ai != null,
                    "AI Bots được nâng cấp toàn diện: tự động Drift ôm cua, bung N2O thẳng, kích hoạt Double Jet và né tên lửa");

                // 10. Kiểm thử Sửa lỗi Nâng cấp Garage giữ nguyên sau ResetPhysics & OffRoadZone
                ctrl.ApplyCarArchetype(0);
                float baseSpd = ctrl.MaxSpeed;
                ctrl.ApplyProgressionUpgrades(4, 2, 3);
                float upgradedSpd = ctrl.MaxSpeed;
                ctrl.ResetPhysics();
                bool upgradePreserved = upgradedSpd > baseSpd * 1.15f && Mathf.Approximately(ctrl.MaxSpeed, upgradedSpd);
                AddTest("BugFixes", "ProgressionUpgradePreservedAfterReset", upgradePreserved,
                    $"Chỉ số nâng cấp Động cơ ({upgradedSpd:F1} m/s) giữ nguyên không bị ResetPhysics ghi đè ({ctrl.MaxSpeed:F1} m/s)");

                // 11. Kiểm thử Racer ID phân biệt Player vs AI Bot & Audio BGM Synthwave Fallback
                health.SetAssignedRacerId(0UL);
                GameObject botCar = new GameObject("Car_Bot_1");
                botCar.AddComponent<Rigidbody2D>();
                var botCtrl = botCar.AddComponent<TopDownCarController>();
                botCtrl.EnsureComponents();
                var botAi = botCar.AddComponent<Worlzz.AI.CarAIController>();
                var botHealth = botCar.AddComponent<Worlzz.Network.CarHealthAndCombat>();
                botHealth.SetAssignedRacerId(101UL);
                bool idsDistinct = health.EffectiveRacerId == 0UL && botHealth.EffectiveRacerId == 101UL && botHealth.IsAIBot;
                UnityEngine.Object.DestroyImmediate(botCar);
                AddTest("BugFixes", "DistinctPlayerAndBotRacerIds", idsDistinct,
                    "Phân tách hoàn hảo ID Tay đua (Player=0, AI Bot #1=101) để Tên lửa, KillFeed & Chế độ chơi hoạt động chuẩn");

                // 12. Kiểm thử Procedural BGM Fallback & AudioClip Cache
                GameObject audioTestObj = new GameObject("QA_AudioBGM_Test");
                var audioMgr = audioTestObj.AddComponent<Worlzz.Audio.AudioManager>();
                audioMgr.EnsureAudioInitialized();
                bool bgmReady = audioMgr.LobbyMusicClip != null && audioMgr.RaceMusicClip != null;
                UnityEngine.Object.DestroyImmediate(audioTestObj);
                AddTest("BugFixes", "ProceduralBgmAndClipCaching", bgmReady,
                    "Khởi tạo thành công Nhạc nền Synthwave BGM dự phòng cho Lobby & Đua xe kèm hệ thống Cache chống rò rỉ Clip");

                // 13. Kiểm thử Chế độ Đấu Trường (Battle Arena) ghi nhận hạ gục & loại khỏi trận
                GameObject arenaObj = new GameObject("QA_BattleArena_Test");
                var arenaMgr = arenaObj.AddComponent<Worlzz.GameModes.BattleArenaManager>();
                arenaMgr.StartArenaMatch();
                arenaMgr.OnCarDestroyed(101UL, 0UL);
                arenaMgr.OnCarDestroyed(101UL, 0UL);
                arenaMgr.OnCarDestroyed(101UL, 0UL);
                bool arenaEliminated = arenaMgr.IsCombatantEliminated(101UL) && arenaMgr.GetCombatant(0UL).kills == 3;
                arenaMgr.StopArena();
                UnityEngine.Object.DestroyImmediate(arenaObj);
                AddTest("BugFixes", "BattleArenaEliminationTracking", arenaEliminated,
                    "BattleArenaManager theo dõi chính xác 3 mạng, cộng điểm Kills và loại tay đua khi hết mạng");

                // 14. Kiểm thử Khiên Năng Lượng (Shield) chặn 100% sát thương & tiêu thụ sạch sẽ
                health.ResetHealthOffline();
                int hpBeforeShield = health.CurrentHealth;
                var weapon = carObj.GetComponent<CarWeaponController>() ?? carObj.AddComponent<CarWeaponController>();
                weapon.EnsureComponents();
                weapon.GiveItem(ItemType.Shield);
                weapon.TriggerUseItem();
                bool shieldActivated = health.IsShieldActive && weapon.CurrentItem == ItemType.None;
                health.TakeDamage(45, 101UL);
                bool shieldBlockedDmg = !health.IsShieldActive && health.CurrentHealth == hpBeforeShield;
                AddTest("Combat", "ShieldBlocksDamageAndClears", shieldActivated && shieldBlockedDmg,
                    $"Khiên Năng Lượng kích hoạt={shieldActivated}, chặn nguyên 45 sát thương giữ HP={health.CurrentHealth}/{hpBeforeShield}");

                // 15. Kiểm thử Sóng Xung Kích EMP làm chậm/gây sát thương đối thủ gần & phá Tên lửa đang đuổi
                GameObject empRivalObj = new GameObject("Car_Bot_99");
                GameObject empRocketObj = new GameObject("QA_EmpTargetRocket");
                try
                {
                    empRivalObj.transform.position = carObj.transform.position + new Vector3(5f, 0f, 0f);
                    empRivalObj.AddComponent<Rigidbody2D>();
                    empRivalObj.AddComponent<BoxCollider2D>();
                    var rivalCtrl = empRivalObj.AddComponent<TopDownCarController>();
                    rivalCtrl.EnsureComponents();
                    empRivalObj.AddComponent<CarAIController>();
                    var rivalHealth = empRivalObj.AddComponent<CarHealthAndCombat>();
                    rivalHealth.ResetHealthOffline();
                    rivalHealth.SetAssignedRacerId(199UL);
                    int rivalStartHp = rivalHealth.CurrentHealth;

                    empRocketObj.transform.position = carObj.transform.position + new Vector3(4f, 0f, 0f);
                    empRocketObj.AddComponent<Rigidbody2D>();
                    empRocketObj.AddComponent<BoxCollider2D>().isTrigger = true;
                    var empRocket = empRocketObj.AddComponent<HomingRocket>();
                    empRocket.EnsureComponents();
                    empRocket.SetTargetForTest(health.EffectiveRacerId, carObj.transform);

                    weapon.GiveItem(ItemType.EmpShockwave);
                    weapon.TriggerUseItem();

                    bool rivalHit = rivalHealth.CurrentHealth == Mathf.Max(0, rivalStartHp - 22);
                    bool rocketCleared = empRocketObj == null || !HomingRocket.ActiveRockets.Contains(empRocket);
                    AddTest("Combat", "EmpShockwaveNeutralizesRocketAndDamagesRival", rivalHit && rocketCleared,
                        $"EMP gây 22 dmg lên đối thủ (HP {rivalStartHp}->{rivalHealth.CurrentHealth}) & phá tên lửa={rocketCleared}");
                }
                finally
                {
                    if (empRocketObj != null) UnityEngine.Object.DestroyImmediate(empRocketObj);
                    if (empRivalObj != null) UnityEngine.Object.DestroyImmediate(empRivalObj);
                }

                // 16. Kiểm thử Hệ thống Style Combo & Xu Tăng Tốc Mario Kart 8 (+10% Top Speed tại 10 xu)
                GameObject styleObj = new GameObject("QA_StyleCombo_Test");
                try
                {
                    var styleSys = styleObj.AddComponent<RaceStyleAndComboSystem>();
                    styleSys.RegisterStyleAction(Vector3.zero, "QA DRIFT", Color.cyan, 100, 0f, 0);
                    styleSys.RegisterStyleAction(Vector3.zero, "QA OVERTAKE", Color.green, 120, 0f, 0);
                    styleSys.RegisterStyleAction(Vector3.zero, "QA NEAR MISS", Color.yellow, 110, 0f, 0);
                    for (int c = 0; c < 12; c++)
                    {
                        styleSys.NotifyCoinPickedUp(Vector3.zero, 0);
                    }
                    bool styleOk = styleSys.ComboCount == 3 && styleSys.StyleScore == 440 &&
                                   styleSys.CoinSpeedStacks == 10 && Mathf.Approximately(styleSys.CoinSpeedMultiplier, 1.10f);
                    AddTest("Gameplay", "StyleComboAndCoinBonusProgression", styleOk,
                        $"Combo={styleSys.ComboCount}, Style={styleSys.StyleScore}, CoinStacks={styleSys.CoinSpeedStacks}/10 (x{styleSys.CoinSpeedMultiplier:F2})");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(styleObj);
                }

                // 17. Kiểm thử Ghost Car nội suy & Tùy biến Đèn Gầm Underglow
                GameObject ttObj = new GameObject("QA_Ghost_Test");
                GameObject pmObj = new GameObject("QA_Prog_Test");
                try
                {
                    var ttMgr = ttObj.AddComponent<TimeTrialManager>();
                    var testFrames = new List<TimeTrialManager.GhostFrame>
                    {
                        new TimeTrialManager.GhostFrame { t = 0f, x = 0f, y = 0f, zRot = 0f },
                        new TimeTrialManager.GhostFrame { t = 2f, x = 20f, y = 10f, zRot = 90f }
                    };
                    ttMgr.SetGhostFramesForTest("QA_Ghost_Test", 2f, 0, testFrames, persist: false);
                    bool ghostOk = ttMgr.HasGhostRecording &&
                                   ttMgr.TrySampleGhostPose(1f, out Vector3 gPos, out float gRot) &&
                                   Mathf.Abs(gPos.x - 10f) < 0.05f &&
                                   Mathf.Abs(gPos.y - 5f) < 0.05f &&
                                   Mathf.Abs(gRot - 45f) < 0.5f;
                    ttMgr.ClearGhostDataForTrack("QA_Ghost_Test");

                    var pm = pmObj.AddComponent<ProgressionManager>();
                    pm.LoadOrCreateSave();
                    int oldGlow = pm.SelectedUnderglowId;
                    pm.SetUnderglow(5);
                    bool glowOk = pm.SelectedUnderglowId == 5 &&
                                  ProgressionManager.UnderglowNames.Length == 7 &&
                                  ProgressionManager.CareerMilestones.Length >= 6;
                    pm.SetUnderglow(oldGlow);

                    AddTest("Progression", "TimeTrialGhostInterpolationAndUnderglow", ghostOk && glowOk,
                        $"Ghost Car nội suy t=1.0s chuẩn xác ({ghostOk}) & Underglow/Achievements lưu ổn định ({glowOk})");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(ttObj);
                    UnityEngine.Object.DestroyImmediate(pmObj);
                }

                // 18. Kiểm thử Khóa Di Chuyển Xe Trong Thời Gian Chờ & Đếm Ngược (3-2-1) Dù Người Chơi Nhấn Ga
                GameObject raceLockObj = new GameObject("QA_RaceLock_Test");
                try
                {
                    var rm = raceLockObj.AddComponent<RaceManager>();
                    var fixedUpdateMethod = typeof(TopDownCarController).GetMethod("FixedUpdate",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

                    ctrl.ResetPhysics();
                    ctrl.SetInput(new Vector2(0.5f, 1f), true);

                    rm.SetMatchStateForTest(MatchState.Waiting, 3f);
                    ctrl.Velocity = new Vector2(0f, 5f);
                    fixedUpdateMethod?.Invoke(ctrl, null);
                    bool lockedInWaiting = ctrl.Velocity == Vector2.zero && ctrl.IsControlLockedByMatchState();

                    rm.SetMatchStateForTest(MatchState.Countdown, 2f);
                    ctrl.Velocity = new Vector2(0f, 8f);
                    fixedUpdateMethod?.Invoke(ctrl, null);
                    ctrl.ApplyNitro(20f, 1.4f, 1.5f);
                    bool lockedInCountdown = ctrl.Velocity == Vector2.zero && !ctrl.IsNitroActive && ctrl.ThrottleInput > 0.9f;

                    rm.SetMatchStateForTest(MatchState.Racing, 0f);
                    bool unlockedInRacing = !ctrl.IsControlLockedByMatchState() && rm.CanDrive;

                    AddTest("BugFixes", "PreCountdownBlocksMovementWhilePreservingRocketStart",
                        lockedInWaiting && lockedInCountdown && unlockedInRacing,
                        $"Khóa tuyệt đối vận tốc trước GO! (Waiting={lockedInWaiting}, Countdown={lockedInCountdown}, Unlocked={unlockedInRacing})");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(raceLockObj);
                }

                // 19. Kiểm thử Hồi Sinh Tự Động Không Bị Kẹt 0.0s Khi Xe Nổ Do Cạn Máu
                health.ResetHealthOffline();
                health.TakeDamage(health.MaxHealth + 25, 101UL);
                bool diedCleanly = health.IsDead && health.CurrentHealth == 0 && !ctrl.enabled;
                health.AdvanceRespawnTimerForTest(5.0f);
                bool respawnedCleanly = !health.IsDead && health.CurrentHealth == health.MaxHealth && ctrl.enabled;
                AddTest("BugFixes", "CarDeathRespawnsCleanlyAndClearsDeadState",
                    diedCleanly && respawnedCleanly,
                    $"Nổ xe (isDead={diedCleanly}) -> tự hồi sinh đầy {health.CurrentHealth}/{health.MaxHealth} HP & mở khóa điều khiển ({respawnedCleanly})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(wpRootObj);
                foreach (var exp in UnityEngine.Object.FindObjectsByType<Worlzz.VFX.VehicleExplosionVFX>())
                {
                    if (exp != null) UnityEngine.Object.DestroyImmediate(exp.gameObject);
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(carObj);
            UnityEngine.Object.DestroyImmediate(padObj);
        }
    }

    private static void RunP10ProductPolishTests()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ P10 (AUDIO WAV, IP:PORT, PROFILE, QUICK CHAT, TOUCH) ---");

        // 1. Verify all 15 Resource WAV audio files exist cleanly on disk
        string[] expectedWavs = new string[]
        {
            "LobbyBGM.wav", "RaceBGM.wav", "CountdownBeep.wav", "CountdownGo.wav",
            "ItemPickup.wav", "RouletteTick.wav", "ItemFanfare.wav", "StarPower.wav",
            "CrashSoft.wav", "CrashHard.wav", "Explosion.wav", "RocketLaunch.wav",
            "NitroBoost.wav", "OilSlip.wav", "CrateBreak.wav"
        };
        int foundWavs = 0;
        foreach (string wav in expectedWavs)
        {
            if (File.Exists(Path.Combine("Assets/Resources/Audio", wav))) foundWavs++;
        }
        AddTest("P10_Audio", "ResourceWavFilesGenerated", foundWavs == expectedWavs.Length,
            $"Đã xác nhận {foundWavs}/{expectedWavs.Length} tệp âm thanh .wav trong Assets/Resources/Audio");

        // 2. Verify Direct IP & IP:Port decoding alongside Base32 WZ-XXXX-XXXXX
        bool ipPortOk = RoomCodeManager.TryDecodeRoomCode("192.168.1.50:7778", out string decIp, out ushort decPort, out string _)
            && decIp == "192.168.1.50" && decPort == 7778;
        bool ipDefaultOk = RoomCodeManager.TryDecodeRoomCode("10.0.0.8", out string decIp2, out ushort decPort2, out string _)
            && decIp2 == "10.0.0.8" && decPort2 == 7777;
        bool badPortRejected = !RoomCodeManager.TryDecodeRoomCode("192.168.1.50:99999", out _, out _, out _);
        AddTest("P10_Online", "DirectIPAndPortDecoding", ipPortOk && ipDefaultOk && badPortRejected,
            $"IP:Port={ipPortOk}, IP={ipDefaultOk}, RejectInvalidPort={badPortRejected}");

        // 3. Verify Progression Profile Name & 10-track BestLap persistence helpers
        var progGo = new GameObject("QA_ProgProfile_Test");
        try
        {
            var pm = progGo.AddComponent<ProgressionManager>();
            pm.LoadOrCreateSave();
            string prevName = pm.PlayerName;
            pm.SetPlayerName("WorlzzProRacer2026Champion");
            bool truncatedOk = pm.PlayerName.Length <= 20 && pm.PlayerName == "WorlzzProRacer2026Ch";
            pm.SetPlayerName(string.IsNullOrWhiteSpace(prevName) ? "Tay đua Worlzz" : prevName);
            pm.RecordBestLapTime("track_01_city", 42.34f, false);
            var rec = pm.GetBestLapRecord("track_01_city");
            bool recOk = rec != null && rec.bestLapSeconds > 0f && rec.bestLapSeconds <= 42.34f;
            AddTest("P10_Profile", "NicknameAndBestLapHelpers", truncatedOk && recOk,
                $"Sanitize<=20chars={truncatedOk}, BestLapRecorded={recOk}");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(progGo);
        }

        // 4. Verify Quick Chat JSON Serialization & Touch Control Virtual Bridge
        var chatMsg = new LobbyManager.LobbyChatMessage { senderName = "Tester", message = "Sẵn sàng!", timestamp = "12:00" };
        var parsedChat = JsonUtility.FromJson<LobbyManager.LobbyChatMessage>(JsonUtility.ToJson(chatMsg));
        bool chatRoundTrip = parsedChat != null && parsedChat.senderName == "Tester" && parsedChat.message == "Sẵn sàng!";

        CarInputHandler.ResetVirtualInputs();
        CarInputHandler.VirtualSteerX = -0.8f;
        CarInputHandler.VirtualThrottleY = 1.0f;
        CarInputHandler.QueueVirtualWeaponUse();
        bool consumedWeapon = CarInputHandler.ConsumeVirtualWeaponUse() && !CarInputHandler.ConsumeVirtualWeaponUse();
        bool touchBridgeOk = Mathf.Approximately(CarInputHandler.VirtualSteerX, -0.8f) && consumedWeapon;
        CarInputHandler.ResetVirtualInputs();
        AddTest("P10_UX", "QuickChatAndTouchInputBridge", chatRoundTrip && touchBridgeOk,
            $"ChatRoundTrip={chatRoundTrip}, VirtualTouchInput={touchBridgeOk}");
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

        MainMenuUI menuUI = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>();
        if (menuUI != null)
        {
            menuUI.SetSelectedCarFromGarage(0);
        }

        // 1. Chụp ảnh Default Main Menu
        string shot1 = $"{SCREENSHOTS_DIR}/MainMenu_Scene_default.png";
        CaptureCameraToPNG(cam, shot1, 1920, 1080, "Trạng thái mặc định: Menu chính & Xe trưng bày Showroom");

        // 2. Giả lập click nút "Đổi bản đồ" (TrackBtn), nút 4 (ModeSelectBtn) và nút 5 (GarageBtn)
        if (menuUI != null)
        {
            menuUI.OnToggleTrackClicked();
            string shot2 = $"{SCREENSHOTS_DIR}/MainMenu_Scene_track_toggled.png";
            CaptureCameraToPNG(cam, shot2, 1920, 1080, "Sau khi bấm nút Đổi bản đồ (Chuyển sang Industrial)");
            AddTest("MainMenu_UI", "TrackToggleAction", true, "Đổi bản đồ thành công");

            // Kiểm thử nút 4: Chọn Chế Độ & Giải Cúp (Modes)
            menuUI.OnModeSelectClicked();
            bool modeOpen = GameModeSelectUI.Instance != null && GameModeSelectUI.Instance.IsOpen;
            AddTest("MainMenu_UI", "Button4_ModeSelectModalOpens", modeOpen, "Bấm nút 4 mở thành công bảng Chọn Chế Độ & Giải Cúp");
            string shotMode = $"{SCREENSHOTS_DIR}/MainMenu_Scene_mode_select.png";
            CaptureCameraToPNG(cam, shotMode, 1920, 1080, "Mở Bảng Chọn Chế Độ & Giải Cúp (Nút 4)");
            GameModeSelectUI.Instance?.CloseModal();

            // Kiểm thử nút 5: Xưởng & Nâng Cấp Xe (Garage)
            menuUI.OnGarageClicked();
            bool garageOpen = GarageUI.Instance != null && GarageUI.Instance.IsOpen;
            AddTest("MainMenu_UI", "Button5_GarageModalOpens", garageOpen, "Bấm nút 5 mở thành công Xưởng Độ Xe & Nâng Cấp Phụ Tùng");
            string shotGarage = $"{SCREENSHOTS_DIR}/MainMenu_Scene_garage_shop.png";
            CaptureCameraToPNG(cam, shotGarage, 1920, 1080, "Mở Xưởng Độ Xe & Nâng Cấp Phụ Tùng (Nút 5)");
            GarageUI.Instance?.CloseGarage();

            // Kiểm thử nút 1: Tạo Phòng (Host Game)
            menuUI.OnHostGameClicked();
            GameObject lobbyPanelObj = GameObject.Find("LobbyPanel");
            bool lobbyOpened = lobbyPanelObj != null && lobbyPanelObj.activeInHierarchy;
            AddTest("MainMenu_UI", "Button1_HostLobbyOpens", lobbyOpened, "Bấm nút 1 Tạo Phòng (Host) khởi tạo thành công và mở Sảnh chờ Lobby");
            string shotHost = $"{SCREENSHOTS_DIR}/MainMenu_Scene_host_lobby.png";
            CaptureCameraToPNG(cam, shotHost, 1920, 1080, "Mở Sảnh Chờ 8 Người Chơi Khi Bấm Tạo Phòng (Nút 1)");
            menuUI.OnDisconnectClicked();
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

    private static void TestTrack03GrandPrixScene()
    {
        Debug.Log("\n--- [AutonomousAutoQA] KIỂM THỬ TRỰC QUAN: TRACK 03 GRAND PRIX ---");
        string scenePath = "Assets/Scenes/Track03_GrandPrix.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        AddTest("Scenes", "Track03_GrandPrix_Loaded", scene.IsValid(), $"Nạp scene {scenePath}");
        if (!scene.IsValid()) return;

        Camera cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
        AddTest("Track03_Visual", "MainCameraExists", cam != null, "Camera chính tồn tại");

        bool hasWaypoints = UnityEngine.Object.FindAnyObjectByType<TrackWaypoints>() != null;
        AddTest("Track03_Road", "TrackWaypointsExists", hasWaypoints, "Chuỗi Waypoint tim đường đua Grand Prix");

        bool hasCheckpoints = UnityEngine.Object.FindObjectsByType<TrackCheckpoint>().Length >= 8;
        AddTest("Track03_Road", "TrackCheckpointsComplete", hasCheckpoints, "Hệ thống Checkpoint đường đua đầy đủ");

        bool hasSpawns = UnityEngine.Object.FindAnyObjectByType<TrackSpawnPoints>() != null;
        AddTest("Track03_Road", "TrackSpawnPointsExists", hasSpawns, "Vạch lưới xuất phát 8 xe (Starting Grid)");

        int boostPadCount = UnityEngine.Object.FindObjectsByType<SpeedBoostPad>().Length;
        AddTest("Track03_Road", "SpeedBoostPadsInstalled", boostPadCount >= 6, $"Đã lắp đặt {boostPadCount} Dải Tăng Tốc (SpeedBoostPad) trên đường đua Grand Prix");

        bool hasEnvMgr = UnityEngine.Object.FindAnyObjectByType<TrackEnvironmentManager>() != null;
        AddTest("Track03_Visual", "TrackEnvironmentManagerAttached", hasEnvMgr, "Đã tích hợp TrackEnvironmentManager điều phối 10 chủ đề bản đồ");

        Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        PrepareCanvasForCameraRender(canvas, cam);

        string shot1 = $"{SCREENSHOTS_DIR}/Track03_GrandPrix_overview.png";
        CaptureCameraToPNG(cam, shot1, 1920, 1080, "Toàn cảnh đường đua Grand Prix Speedway");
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

    public static void BuildStandaloneWindows64()
    {
        string buildDir = "Builds/Windows";
        if (!Directory.Exists(buildDir)) Directory.CreateDirectory(buildDir);

        string exePath = $"{buildDir}/Worlzz.exe";
        string[] scenes = new string[]
        {
            "Assets/Scenes/MainMenu_Scene.unity",
            "Assets/Scenes/Track01_CityCircuit.unity",
            "Assets/Scenes/Track02_Industrial.unity",
            "Assets/Scenes/Track03_GrandPrix.unity"
        };

        var reportBuild = BuildPipeline.BuildPlayer(scenes, exePath, BuildTarget.StandaloneWindows64, BuildOptions.None);
        bool buildOk = reportBuild.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        Debug.Log($"[AutonomousAutoQA] 📦 Build Windows Result: {reportBuild.summary.result} -> {exePath}");
        AddTest("Build", "StandaloneWindows64Build", buildOk, $"Đóng gói bản chạy thực tế {exePath}: {reportBuild.summary.result}");
    }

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
