using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using Worlzz.Race;
using Worlzz.AI;

public static class AutomatedScreenshotRunner
{
    private const string ARTIFACTS_DIR = ".antigravity/artifacts";
    private const string SNAPSHOT_MAIN = ".antigravity/artifacts/game-snapshot.png";
    private const string SNAPSHOT_TRACK01 = ".antigravity/artifacts/track01-snapshot.png";
    private const string SNAPSHOT_TRACK02 = ".antigravity/artifacts/track02-snapshot.png";

    [MenuItem("Worlzz/📸 Run Automated QA Test and Capture")]
    public static void RunUITest()
    {
        Debug.Log("[AutomatedScreenshotRunner] >>> BẮT ĐẦU TEST HARNESS KIỂM THỬ GIAO DIỆN & GAMEPLAY <<<");

        int exitCode = 0;

        try
        {
            if (!Directory.Exists(ARTIFACTS_DIR))
            {
                Directory.CreateDirectory(ARTIFACTS_DIR);
            }

            // Tự động xây dựng và cập nhật toàn bộ Scene với UI và assets mới nhất
            Debug.Log("[AutomatedScreenshotRunner] Đang gọi WorlzzAutoSetup.BuildEverythingAndSaveScenes()...");
            Worlzz.Editor.WorlzzAutoSetup.BuildEverythingAndSaveScenes();

            // ==========================================
            // TEST SUITE 1: KIỂM THỬ MAIN MENU SCENE & UI
            // ==========================================
            Debug.Log("\n[AutomatedScreenshotRunner] --- TEST 1: MAIN MENU SCENE ---");
            string mainMenuPath = "Assets/Scenes/MainMenu_Scene.unity";
            var mainScene = EditorSceneManager.OpenScene(mainMenuPath, OpenSceneMode.Single);

            if (!mainScene.IsValid())
            {
                Debug.LogError($"[AutomatedScreenshotRunner] [FAIL] Không thể nạp scene: {mainMenuPath}");
                exitCode = 1;
            }
            else
            {
                Camera cam = Camera.main;
                if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();

                Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
                if (canvas != null && cam != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = 5f;
                }

                // Chụp ảnh màn hình Main Menu
                if (cam != null)
                {
                    CaptureCameraToPNG(cam, SNAPSHOT_MAIN, 1920, 1080);
                }

                // Assertions cho Main Menu
                bool hasCanvas = canvas != null;
                Button[] buttons = UnityEngine.Object.FindObjectsByType<Button>();
                bool hasButtons = buttons.Length >= 5;
                bool hasNetworkManager = UnityEngine.Object.FindAnyObjectByType<NetworkManager>() != null;

                Debug.Log($"[AutomatedScreenshotRunner] Kết quả Test Canvas: {(hasCanvas ? "PASS" : "FAIL")}");
                Debug.Log($"[AutomatedScreenshotRunner] Kết quả Test Nút bấm ({buttons.Length} nút): {(hasButtons ? "PASS" : "FAIL")}");
                Debug.Log($"[AutomatedScreenshotRunner] Kết quả Test NetworkManager: {(hasNetworkManager ? "PASS" : "FAIL")}");

                if (!hasCanvas || !hasButtons || !hasNetworkManager)
                {
                    Debug.LogError("[AutomatedScreenshotRunner] [FAIL] MainMenu_Scene thiếu các thành phần quan trọng!");
                    exitCode = 1;
                }
                else
                {
                    Debug.Log("[AutomatedScreenshotRunner] [PASS] MainMenu_Scene hoạt động chính xác!");
                }
            }

            // ==========================================
            // TEST SUITE 2: KIỂM THỬ TRACK 01 CITY CIRCUIT
            // ==========================================
            Debug.Log("\n[AutomatedScreenshotRunner] --- TEST 2: TRACK 01 CITY CIRCUIT ---");
            string track01Path = "Assets/Scenes/Track01_CityCircuit.unity";
            var track01Scene = EditorSceneManager.OpenScene(track01Path, OpenSceneMode.Single);

            if (!track01Scene.IsValid())
            {
                Debug.LogError($"[AutomatedScreenshotRunner] [FAIL] Không thể nạp scene: {track01Path}");
                exitCode = 1;
            }
            else
            {
                Camera trackCam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
                if (trackCam != null)
                {
                    CaptureCameraToPNG(trackCam, SNAPSHOT_TRACK01, 1920, 1080);
                }

                TrackCheckpoint[] cps = UnityEngine.Object.FindObjectsByType<TrackCheckpoint>();
                TrackWaypoints waypoints = UnityEngine.Object.FindAnyObjectByType<TrackWaypoints>();
                RaceManager raceMgr = UnityEngine.Object.FindAnyObjectByType<RaceManager>();

                bool hasCheckpoints = (cps.Length >= 8);
                bool hasWaypoints = (waypoints != null && waypoints.WaypointCount >= 10);
                bool hasRaceMgr = (raceMgr != null);

                Debug.Log($"[AutomatedScreenshotRunner] Track01 Checkpoints ({cps.Length}): {(hasCheckpoints ? "PASS" : "FAIL")}");
                Debug.Log($"[AutomatedScreenshotRunner] Track01 Waypoints: {(hasWaypoints ? "PASS" : "FAIL")}");
                Debug.Log($"[AutomatedScreenshotRunner] Track01 RaceManager: {(hasRaceMgr ? "PASS" : "FAIL")}");

                if (!hasCheckpoints || !hasWaypoints || !hasRaceMgr)
                {
                    Debug.LogError("[AutomatedScreenshotRunner] [FAIL] Track01 thiếu các thành phần đường đua!");
                    exitCode = 1;
                }
                else
                {
                    Debug.Log("[AutomatedScreenshotRunner] [PASS] Track01_CityCircuit đã thiết lập đầy đủ!");
                }
            }

            // ==========================================
            // TEST SUITE 3: KIỂM THỬ TRACK 02 INDUSTRIAL
            // ==========================================
            Debug.Log("\n[AutomatedScreenshotRunner] --- TEST 3: TRACK 02 INDUSTRIAL ---");
            string track02Path = "Assets/Scenes/Track02_Industrial.unity";
            var track02Scene = EditorSceneManager.OpenScene(track02Path, OpenSceneMode.Single);

            if (!track02Scene.IsValid())
            {
                Debug.LogError($"[AutomatedScreenshotRunner] [FAIL] Không thể nạp scene: {track02Path}");
                exitCode = 1;
            }
            else
            {
                Camera trackCam2 = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
                if (trackCam2 != null)
                {
                    CaptureCameraToPNG(trackCam2, SNAPSHOT_TRACK02, 1920, 1080);
                }

                TrackCheckpoint[] cps2 = UnityEngine.Object.FindObjectsByType<TrackCheckpoint>();
                bool hasTrain = UnityEngine.Object.FindAnyObjectByType<Worlzz.Environment.TrainCrossingHazard>() != null;

                Debug.Log($"[AutomatedScreenshotRunner] Track02 Checkpoints ({cps2.Length}): {(cps2.Length >= 6 ? "PASS" : "FAIL")}");
                Debug.Log($"[AutomatedScreenshotRunner] Track02 Train Hazard: {(hasTrain ? "PASS" : "FAIL")}");

                if (cps2.Length < 6 || !hasTrain)
                {
                    Debug.LogError("[AutomatedScreenshotRunner] [FAIL] Track02 thiếu các thành phần!");
                    exitCode = 1;
                }
                else
                {
                    Debug.Log("[AutomatedScreenshotRunner] [PASS] Track02_Industrial đã thiết lập đầy đủ!");
                }
            }

            // Trở về MainMenu_Scene
            EditorSceneManager.OpenScene(mainMenuPath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();

            if (exitCode == 0)
            {
                Debug.Log("\n[AutomatedScreenshotRunner] 🎉 TẤT CẢ 3 TEST SUITES ĐÃ PASS 100% THÀNH CÔNG!");
            }
            else
            {
                Debug.LogError("\n[AutomatedScreenshotRunner] ❌ MỘT HOẶC NHIỀU TEST BỊ THẤT BẠI!");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[AutomatedScreenshotRunner] EXCEPTION trong quá trình chạy test: {ex}");
            exitCode = 1;
        }

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(exitCode);
        }
    }

    private static void CaptureCameraToPNG(Camera cam, string outputPath, int width, int height)
    {
        Canvas.ForceUpdateCanvases();
        var tmps = UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>();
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
        Debug.Log($"[AutomatedScreenshotRunner] [SCREENSHOT] Đã lưu ảnh: {outputPath} ({bytes.Length} bytes)");
    }
}
