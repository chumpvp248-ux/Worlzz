using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using Worlzz.AI;
using Worlzz.Audio;
using Worlzz.Camera;
using Worlzz.Car;
using Worlzz.Combat;
using Worlzz.Environment;
using Worlzz.Minimap;
using Worlzz.Network;
using Worlzz.Race;
using Worlzz.SceneManagement;
using Worlzz.Settings;
using Worlzz.UI;
using Worlzz.VFX;

namespace Worlzz.Editor
{
    [InitializeOnLoad]
    public static class WorlzzAutoSetup
    {
        private const string PREFABS_DIR = "Assets/Prefabs";
        private const string SPRITES_DIR = "Assets/Sprites";
        private const string SCENES_DIR = "Assets/Scenes";

        static WorlzzAutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool("WorlzzAutoSetupV6", false))
                {
                    SessionState.SetBool("WorlzzAutoSetupV6", true);
                    BuildEverythingAndSaveScenes();
                }
            };
        }

        [MenuItem("Worlzz/🚀 Auto Setup All Prefabs and Scenes")]
        public static void BuildEverythingAndSaveScenes()
        {
            Debug.Log("[WorlzzAutoSetup] Bắt đầu tự động thiết lập toàn diện Game Worlzz...");

            try
            {
                EnsureTMPEssentialsImported();
                EnsureDirectories();
                GenerateAllProceduralSprites();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi sinh Sprites: {ex}");
            }

            GameObject carPrefab = null;
            GameObject homingRocketPrefab = null;
            GameObject oilSlickPrefab = null;
            GameObject itemBoxPrefab = null;
            GameObject cratePrefab = null;
            GameObject postRaceRowPrefab = null;
            GameObject killFeedPrefab = null;

            try
            {
                homingRocketPrefab = CreateHomingRocketPrefab();
                oilSlickPrefab = CreateOilSlickPrefab();
                itemBoxPrefab = CreateItemBoxPrefab();
                cratePrefab = CreateDestructibleCratePrefab();
                carPrefab = CreateCarPrefab(homingRocketPrefab, oilSlickPrefab);
                postRaceRowPrefab = CreatePostRaceRowPrefab();
                killFeedPrefab = CreateKillFeedItemPrefab();
                Debug.Log("[WorlzzAutoSetup] 1/5: Tạo thành công toàn bộ 7 Prefabs!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi tạo Prefabs: {ex}");
            }

            try
            {
                RegisterNetworkPrefabs(carPrefab, homingRocketPrefab, oilSlickPrefab, itemBoxPrefab, cratePrefab);
                Debug.Log("[WorlzzAutoSetup] 2/5: Đăng ký thành công Network Prefabs!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi đăng ký Network Prefabs: {ex}");
            }

            try
            {
                SetupMainMenuScene(carPrefab);
                Debug.Log("[WorlzzAutoSetup] 3/5: Thiết lập hoàn tất MainMenu_Scene!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi thiết lập MainMenu_Scene: {ex}");
            }

            try
            {
                SetupTrack01Scene(itemBoxPrefab, cratePrefab, postRaceRowPrefab, killFeedPrefab);
                Debug.Log("[WorlzzAutoSetup] 4/5: Thiết lập hoàn tất Track01_CityCircuit!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi thiết lập Track01_CityCircuit: {ex}");
            }

            try
            {
                SetupTrack02Scene(itemBoxPrefab, postRaceRowPrefab, killFeedPrefab);
                Debug.Log("[WorlzzAutoSetup] 5/5: Thiết lập hoàn tất Track02_Industrial!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi thiết lập Track02_Industrial: {ex}");
            }

            try
            {
                EditorBuildSettingsScene[] buildScenes = new EditorBuildSettingsScene[]
                {
                    new EditorBuildSettingsScene($"{SCENES_DIR}/MainMenu_Scene.unity", true),
                    new EditorBuildSettingsScene($"{SCENES_DIR}/Track01_CityCircuit.unity", true),
                    new EditorBuildSettingsScene($"{SCENES_DIR}/Track02_Industrial.unity", true)
                };
                EditorBuildSettings.scenes = buildScenes;
                Debug.Log("[WorlzzAutoSetup] Đã đăng ký 3 Scenes vào Build Settings thành công!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi đăng ký Build Settings: {ex}");
            }

            try
            {
                EditorSceneManager.OpenScene($"{SCENES_DIR}/MainMenu_Scene.unity", OpenSceneMode.Single);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WorlzzAutoSetup] Cảnh báo khi mở lại MainMenu: {ex.Message}");
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[WorlzzAutoSetup] ✅ HOÀN THÀNH TỰ ĐỘNG THIẾT LẬP TOÀN BỘ GAME WORLZZ THÀNH CÔNG RỰC RỠ!");
        }

        private static void EnsureDirectories()
        {
            if (!Directory.Exists(PREFABS_DIR)) Directory.CreateDirectory(PREFABS_DIR);
            if (!Directory.Exists(SPRITES_DIR)) Directory.CreateDirectory(SPRITES_DIR);
            if (!Directory.Exists(SCENES_DIR)) Directory.CreateDirectory(SCENES_DIR);
        }

        #region 1. Procedural Sprite Generation
        private static void GenerateAllProceduralSprites()
        {
            CreateProceduralTexture($"{SPRITES_DIR}/Car_Chassis.png", 64, 128, (x, y) =>
            {
                // Thân xe đua Top-down
                float nx = (x - 32f) / 32f;
                float ny = (y - 64f) / 64f;

                // Bo viền thân xe hình elip vát
                if (Mathf.Abs(nx) > 0.85f || Mathf.Abs(ny) > 0.95f) return Color.clear;

                // Kính chắn gió trước (y từ 15 đến 35)
                if (y > 75 && y < 95 && Mathf.Abs(nx) < 0.65f)
                    return new Color(0.1f, 0.75f, 0.95f, 0.9f); // Kính xanh ngọc

                // Mui xe (nóc xe)
                if (y >= 45 && y <= 75 && Mathf.Abs(nx) < 0.7f)
                    return new Color(0.12f, 0.15f, 0.22f, 1f); // Nóc carbon đen mờ

                // Đèn pha trước
                if (y > 118 && Mathf.Abs(nx) > 0.45f && Mathf.Abs(nx) < 0.75f)
                    return new Color(1f, 1f, 0.5f, 1f); // Đèn vàng neon

                // Đèn hậu sau
                if (y < 8 && Mathf.Abs(nx) > 0.45f && Mathf.Abs(nx) < 0.75f)
                    return new Color(1f, 0.1f, 0.1f, 1f); // Đèn đỏ

                // Thân sơn chính (Màu xanh Cyan thể thao metallic)
                Color bodyColor = new Color(0.08f, 0.55f, 0.95f, 1f);

                // Đường sọc đua kép màu vàng neon ở giữa
                if (Mathf.Abs(x - 32) < 4)
                    return new Color(1f, 0.85f, 0.1f, 1f);

                return bodyColor;
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Rocket_Missile.png", 32, 64, (x, y) =>
            {
                float nx = (x - 16f) / 16f;
                float ny = (y - 32f) / 32f;
                if (Mathf.Abs(nx) > 0.8f || Mathf.Abs(ny) > 0.9f) return Color.clear;

                // Mũi tên lửa nhọn hình nón
                if (y > 48 && Mathf.Abs(nx) > (64 - y) / 16f) return Color.clear;

                if (y > 45) return new Color(1f, 0.2f, 0.2f, 1f); // Mũi đỏ
                if (y < 12 && Mathf.Abs(nx) > 0.5f) return new Color(0.2f, 0.2f, 0.25f, 1f); // Cánh đuôi

                return new Color(0.9f, 0.9f, 0.95f, 1f); // Thân trắng bạc
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Oil_Slick.png", 64, 64, (x, y) =>
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(32, 32));
                // Vũng dầu tròn méo tự nhiên
                float noise = Mathf.Sin(x * 0.4f) * 3f + Mathf.Cos(y * 0.4f) * 3f;
                if (dist + noise > 28f) return Color.clear;

                // Màu dầu đen bóng phản quang
                float sheen = Mathf.Sin(dist * 0.5f);
                return new Color(0.08f + sheen * 0.05f, 0.08f + sheen * 0.08f, 0.12f + sheen * 0.12f, 0.85f);
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Item_Box.png", 64, 64, (x, y) =>
            {
                if (x < 6 || x > 57 || y < 6 || y > 57) return Color.clear;

                // Khung viền hộp quà vàng neon
                if (x < 10 || x > 53 || y < 10 || y > 53)
                    return new Color(1f, 0.85f, 0.1f, 1f);

                // Dấu hỏi hoặc lõi pha lê cyan ở giữa
                float dCenter = Vector2.Distance(new Vector2(x, y), new Vector2(32, 32));
                if (dCenter < 12f)
                    return new Color(1f, 1f, 0.3f, 1f);

                return new Color(0.1f, 0.65f, 0.95f, 0.85f); // Khối hộp pha lê xanh
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Wooden_Crate.png", 64, 64, (x, y) =>
            {
                if (x < 4 || x > 59 || y < 4 || y > 59) return Color.clear;

                // Viền gỗ sẫm
                if (x < 8 || x > 55 || y < 8 || y > 55)
                    return new Color(0.45f, 0.28f, 0.12f, 1f);

                // Thanh bắt chéo chữ X
                if (Mathf.Abs(x - y) < 4 || Mathf.Abs(x - (63 - y)) < 4)
                    return new Color(0.55f, 0.35f, 0.16f, 1f);

                return new Color(0.72f, 0.48f, 0.24f, 1f); // Ván gỗ nâu sáng
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Chemical_Puddle.png", 128, 128, (x, y) =>
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(64, 64));
                float wobble = Mathf.Sin(x * 0.25f) * 6f + Mathf.Cos(y * 0.25f) * 6f;
                if (dist + wobble > 56f) return Color.clear;

                // Vũng axít độc xanh huỳnh quang phát sáng
                float glow = 1f - Mathf.Clamp01(dist / 56f);
                return new Color(0.1f + glow * 0.2f, 0.95f, 0.15f + glow * 0.3f, 0.8f);
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Train_Locomotive.png", 64, 220, (x, y) =>
            {
                if (x < 6 || x > 57 || y < 6 || y > 213) return Color.clear;

                // Mũi tàu sắt công nghiệp bo vát
                if (y > 195 && (x < 12 || x > 51)) return Color.clear;

                // Kính buồng lái
                if (y > 165 && y < 185 && x > 14 && x < 50)
                    return new Color(0.2f, 0.8f, 1f, 0.9f);

                // Đèn pha tàu hỏa
                if (y > 205 && Mathf.Abs(x - 32) < 8)
                    return new Color(1f, 1f, 0.6f, 1f);

                // Thân đầu máy xe lửa màu vàng công nghiệp + vạch đen
                bool stripe = ((y / 15) % 2 == 0);
                return stripe ? new Color(0.95f, 0.75f, 0.05f, 1f) : new Color(0.15f, 0.15f, 0.18f, 1f);
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Moving_Hazard.png", 80, 80, (x, y) =>
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(40, 40));
                if (dist > 36f) return Color.clear;

                // Lưỡi cưa / Búa nghiền xoay tròn với sọc cảnh báo nguy hiểm
                bool hazardStripe = ((int)(x + y) / 10) % 2 == 0;
                return hazardStripe ? new Color(1f, 0.8f, 0.05f, 1f) : new Color(0.12f, 0.12f, 0.14f, 1f);
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Checkpoint_Banner.png", 128, 32, (x, y) =>
            {
                // Vạch đích kẻ ô bàn cờ trắng đen chuẩn đua xe
                bool isWhite = ((x / 16) + (y / 16)) % 2 == 0;
                return isWhite ? Color.white : new Color(0.1f, 0.1f, 0.12f, 0.9f);
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Nitro_Flame.png", 64, 64, (x, y) =>
            {
                float nx = (x - 32f) / 24f;
                float ny = (y - 8f) / 48f;
                if (ny < 0f || ny > 1f) return Color.clear;
                float widthAtY = (1f - ny) * Mathf.Sin(ny * Mathf.PI);
                if (Mathf.Abs(nx) > widthAtY * 1.3f) return Color.clear;
                if (ny < 0.4f) return new Color(0.1f, 0.85f, 1f, 0.95f);
                if (ny < 0.75f) return new Color(1f, 0.65f, 0.1f, 0.95f);
                return new Color(1f, 0.25f, 0.1f, 0.9f);
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Track_Asphalt.png", 64, 64, (x, y) =>
            {
                float noise = Mathf.PerlinNoise(x * 0.15f, y * 0.15f) * 0.08f;
                return new Color(0.18f + noise, 0.20f + noise, 0.22f + noise, 1f);
            });

            CreateProceduralTexture($"{SPRITES_DIR}/Track_Curb.png", 64, 16, (x, y) =>
            {
                bool isRed = (x / 16) % 2 == 0;
                return isRed ? new Color(0.9f, 0.15f, 0.15f, 1f) : new Color(0.95f, 0.95f, 0.95f, 1f);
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

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 32f;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
        }

        private static Sprite LoadSpriteSafe(string path)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 32f;
                importer.filterMode = FilterMode.Bilinear;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
                s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            return s;
        }
        #endregion

        #region 2. Prefabs Creation
        private static GameObject CreateHomingRocketPrefab()
        {
            string prefabPath = $"{PREFABS_DIR}/HomingRocket.prefab";
            GameObject go = new GameObject("HomingRocket");

            Sprite sprite = LoadSpriteSafe($"{SPRITES_DIR}/Rocket_Missile.png");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 8;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.45f;

            go.AddComponent<NetworkObject>();
            go.AddComponent<NetworkTransform>();
            go.AddComponent<HomingRocket>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateOilSlickPrefab()
        {
            string prefabPath = $"{PREFABS_DIR}/OilSlick.prefab";
            GameObject go = new GameObject("OilSlick");

            Sprite sprite = LoadSpriteSafe($"{SPRITES_DIR}/Oil_Slick.png");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 2;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 1.1f;

            go.AddComponent<NetworkObject>();
            go.AddComponent<OilSlick>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateItemBoxPrefab()
        {
            string prefabPath = $"{PREFABS_DIR}/ItemBox.prefab";
            GameObject go = new GameObject("ItemBox");

            Sprite sprite = LoadSpriteSafe($"{SPRITES_DIR}/Item_Box.png");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 6;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.6f, 1.6f);

            go.AddComponent<NetworkObject>();
            go.AddComponent<ItemBoxSpawner>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateDestructibleCratePrefab()
        {
            string prefabPath = $"{PREFABS_DIR}/DestructibleCrate.prefab";
            GameObject go = new GameObject("DestructibleCrate");

            Sprite sprite = LoadSpriteSafe($"{SPRITES_DIR}/Wooden_Crate.png");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 4;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.5f, 1.5f);

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.mass = 40f;
            rb.linearDamping = 3f;
            rb.angularDamping = 3f;
            rb.gravityScale = 0f;

            go.AddComponent<NetworkObject>();
            go.AddComponent<NetworkTransform>();
            go.AddComponent<DestructibleCrate>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateCarPrefab(GameObject rocketPrefab, GameObject oilSlickPrefab)
        {
            string prefabPath = $"{PREFABS_DIR}/CarPrefab.prefab";
            GameObject go = new GameObject("CarPrefab");
            go.tag = "Player";

            Sprite sprite = LoadSpriteSafe($"{SPRITES_DIR}/Car_Chassis.png");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 5;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.3f, 2.6f);

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.mass = 1f;
            rb.gravityScale = 0f;
            rb.linearDamping = 2.5f;
            rb.angularDamping = 3.5f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            go.AddComponent<NetworkObject>();
            go.AddComponent<NetworkTransform>();

            go.AddComponent<TopDownCarController>();
            go.AddComponent<CarInputHandler>();

            CarAIController aiController = go.AddComponent<CarAIController>();
            aiController.enabled = false; // Tắt mặc định cho người lái; GameSceneLoader sẽ bật cho Bot

            go.AddComponent<NetworkCarController>();
            go.AddComponent<CarHealthAndCombat>();

            CarWeaponController weaponController = go.AddComponent<CarWeaponController>();
            // Gán prefab vũ khí qua SerializedObject
            SerializedObject weaponSo = new SerializedObject(weaponController);
            weaponSo.FindProperty("rocketPrefab").objectReferenceValue = rocketPrefab;
            weaponSo.FindProperty("oilSlickPrefab").objectReferenceValue = oilSlickPrefab;
            weaponSo.ApplyModifiedPropertiesWithoutUndo();

            go.AddComponent<RaceProgressTracker>();
            go.AddComponent<WheelSkidmarks>();
            go.AddComponent<CarExhaustVFX>();
            go.AddComponent<CollisionSparksVFX>();
            go.AddComponent<CarEngineAudio>();

            MinimapMarker marker = go.AddComponent<MinimapMarker>();
            SerializedObject markerSo = new SerializedObject(marker);
            SerializedProperty localColProp = markerSo.FindProperty("localPlayerColor");
            if (localColProp != null) localColProp.colorValue = new Color(0.1f, 1f, 0.2f, 1f);
            SerializedProperty oppColProp = markerSo.FindProperty("opponentColor");
            if (oppColProp != null) oppColProp.colorValue = new Color(1f, 0.2f, 0.2f, 1f);
            markerSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void RegisterNetworkPrefabs(params GameObject[] prefabs)
        {
            string path = "Assets/DefaultNetworkPrefabs.asset";
            NetworkPrefabsList prefabsList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(path);
            if (prefabsList == null)
            {
                prefabsList = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(prefabsList, path);
            }

            SerializedObject so = new SerializedObject(prefabsList);
            SerializedProperty listProp = so.FindProperty("List");
            if (listProp != null)
            {
                listProp.ClearArray();
                for (int i = 0; i < prefabs.Length; i++)
                {
                    if (prefabs[i] == null) continue;
                    listProp.InsertArrayElementAtIndex(i);
                    SerializedProperty elem = listProp.GetArrayElementAtIndex(i);
                    SerializedProperty prefabProp = elem.FindPropertyRelative("Prefab");
                    if (prefabProp != null)
                    {
                        prefabProp.objectReferenceValue = prefabs[i];
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(prefabsList);
            }
        }
        #endregion

        #region 3. Scenes Setup
        private static void SetupMainMenuScene(GameObject carPrefab)
        {
            string scenePath = $"{SCENES_DIR}/MainMenu_Scene.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // Xóa các vật thể cũ
            foreach (var root in scene.GetRootGameObjects())
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            // 1. Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            UnityEngine.Camera cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.06f, 0.12f, 1f);
            camObj.AddComponent<AudioListener>();
            camObj.transform.position = new Vector3(0, 0, -10);

            // 2. Global Light 2D
            GameObject lightObj = new GameObject("Global Light 2D");
            Light2D light = lightObj.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1.1f;

            // 3. EventSystem
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemObj.AddComponent<InputSystemUIInputModule>();

            // 4. Network and Game Managers
            GameObject netManagerObj = new GameObject("NetworkManager");
            NetworkManager netManager = netManagerObj.AddComponent<NetworkManager>();
            UnityTransport transport = netManagerObj.AddComponent<UnityTransport>();

            // Gán NetworkConfig
            SerializedObject netSo = new SerializedObject(netManager);
            SerializedProperty netConfigProp = netSo.FindProperty("NetworkConfig");
            if (netConfigProp != null)
            {
                // KHÔNG gán PlayerPrefab để tránh Netcode tự động spawn xe vào MainMenu_Scene
                SerializedProperty playerPrefabProp = netConfigProp.FindPropertyRelative("PlayerPrefab");
                if (playerPrefabProp != null) playerPrefabProp.objectReferenceValue = null;

                SerializedProperty sceneMgmtProp = netConfigProp.FindPropertyRelative("EnableSceneManagement");
                if (sceneMgmtProp != null) sceneMgmtProp.boolValue = true;

                SerializedProperty connApprovalProp = netConfigProp.FindPropertyRelative("ConnectionApproval");
                if (connApprovalProp != null) connApprovalProp.boolValue = true;

                SerializedProperty transportProp = netConfigProp.FindPropertyRelative("NetworkTransport");
                if (transportProp != null) transportProp.objectReferenceValue = transport;

                SerializedProperty prefabsListProp = netConfigProp.FindPropertyRelative("Prefabs");
                if (prefabsListProp != null)
                {
                    SerializedProperty listsProp = prefabsListProp.FindPropertyRelative("NetworkPrefabsLists");
                    if (listsProp != null)
                    {
                        NetworkPrefabsList listAsset = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
                        if (listAsset != null)
                        {
                            listsProp.ClearArray();
                            listsProp.InsertArrayElementAtIndex(0);
                            listsProp.GetArrayElementAtIndex(0).objectReferenceValue = listAsset;
                        }
                    }
                }
            }
            netSo.ApplyModifiedPropertiesWithoutUndo();

            GameNetworkManager gameNet = netManagerObj.AddComponent<GameNetworkManager>();
            SerializedObject gameNetSo = new SerializedObject(gameNet);
            gameNetSo.FindProperty("carPrefab").objectReferenceValue = carPrefab;
            var debugGuiProp = gameNetSo.FindProperty("showDebugGUI");
            if (debugGuiProp != null) debugGuiProp.boolValue = false;
            gameNetSo.ApplyModifiedPropertiesWithoutUndo();

            LobbyManager lobby = netManagerObj.AddComponent<LobbyManager>();
            SerializedObject lobbySo = new SerializedObject(lobby);
            lobbySo.FindProperty("useSceneLoading").boolValue = true;
            var lobbyGuiProp = lobbySo.FindProperty("showLobbyGUI");
            if (lobbyGuiProp != null) lobbyGuiProp.boolValue = false;
            lobbySo.ApplyModifiedPropertiesWithoutUndo();

            GameSceneLoader sceneLoader = netManagerObj.AddComponent<GameSceneLoader>();
            SerializedObject loaderSo = new SerializedObject(sceneLoader);
            loaderSo.FindProperty("carPrefab").objectReferenceValue = carPrefab;
            loaderSo.FindProperty("fillEmptySlotsWithBots").boolValue = true;
            var loadGuiProp = loaderSo.FindProperty("showDebugLoadingGUI");
            if (loadGuiProp != null) loadGuiProp.boolValue = false;
            loaderSo.ApplyModifiedPropertiesWithoutUndo();

            netManagerObj.AddComponent<AudioManager>();
            netManagerObj.AddComponent<GameSettingsManager>();
            netManagerObj.AddComponent<SettingsMenuUI>();

            // 5. Showroom Xe Trưng bày trực quan ngay giữa màn hình
            GameObject showroom = new GameObject("Showroom_Display");
            GameObject carShow = new GameObject("Showcase_Car");
            carShow.transform.SetParent(showroom.transform);
            carShow.transform.position = new Vector3(3.2f, -0.2f, 0f);
            carShow.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
            carShow.transform.rotation = Quaternion.Euler(0, 0, -20f);
            SpriteRenderer carSr = carShow.AddComponent<SpriteRenderer>();
            carSr.sprite = LoadSpriteSafe($"{SPRITES_DIR}/Car_Chassis.png");
            carSr.sortingOrder = 5;

            GameObject carLight = new GameObject("Showcase_Light");
            carLight.transform.SetParent(carShow.transform);
            Light2D cl = carLight.AddComponent<Light2D>();
            cl.lightType = Light2D.LightType.Point;
            cl.pointLightOuterRadius = 7f;
            cl.intensity = 2.0f;
            cl.color = new Color(0.1f, 0.85f, 1f, 1f);

            // 6. Giao diện uGUI Canvas cho Main Menu (Hiển thị ngay trên Scene & Game view)
            GameObject canvasObj = new GameObject("MainMenu_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasObj.AddComponent<GraphicRaycaster>();
            MainMenuUI menuUI = canvasObj.AddComponent<MainMenuUI>();

            // Header Tiêu đề Game
            CreateUIText(canvasObj.transform, "GameTitle", "WORLZZ RACING 2D", new Vector2(-460, 390), new Vector2(750, 110), 64, new Color(1f, 0.85f, 0.2f), TextAnchor.MiddleLeft);
            CreateUIText(canvasObj.transform, "GameSubtitle", "TOP-DOWN MULTIPLAYER CAR COMBAT 2D", new Vector2(-460, 320), new Vector2(750, 45), 22, new Color(0.25f, 0.85f, 1f, 0.95f), TextAnchor.MiddleLeft);

            // Panel các nút bấm chức năng chính (Bên trái)
            GameObject buttonsPanel = new GameObject("ButtonsPanel", typeof(RectTransform));
            buttonsPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform bpRt = buttonsPanel.GetComponent<RectTransform>();
            bpRt.anchoredPosition = new Vector2(-550, -45);
            bpRt.sizeDelta = new Vector2(460, 520);

            GameObject btnQuick = CreateUIButton(buttonsPanel.transform, "QuickRaceBtn", "CHƠI ĐƠN VỚI BOT (QUICK RACE)", new Vector2(0, 190), new Vector2(450, 56), new Color(0.95f, 0.72f, 0.1f));
            GameObject btnHost = CreateUIButton(buttonsPanel.transform, "HostBtn", "TẠO PHÒNG (START HOST)", new Vector2(0, 125), new Vector2(450, 52), new Color(0.18f, 0.75f, 0.38f));
            GameObject btnJoin = CreateUIButton(buttonsPanel.transform, "JoinBtn", "VÀO PHÒNG (START CLIENT)", new Vector2(0, 65), new Vector2(450, 52), new Color(0.18f, 0.6f, 0.95f));
            GameObject btnTrack = CreateUIButton(buttonsPanel.transform, "TrackBtn", "ĐỔI BẢN ĐỒ (TRACK 1 / 2)", new Vector2(0, 5), new Vector2(450, 50), new Color(0.55f, 0.28f, 0.75f));
            GameObject btnBot = CreateUIButton(buttonsPanel.transform, "BotToggleBtn", "AI BOTS: BẬT (ĐIỀN ĐỦ 8 XE)", new Vector2(0, -55), new Vector2(450, 50), new Color(0.18f, 0.75f, 0.95f));
            GameObject btnSettings = CreateUIButton(buttonsPanel.transform, "SettingsBtn", "CÀI ĐẶT (SETTINGS)", new Vector2(0, -115), new Vector2(450, 46), new Color(0.28f, 0.34f, 0.42f));
            GameObject btnQuit = CreateUIButton(buttonsPanel.transform, "QuitBtn", "THOÁT GAME", new Vector2(0, -170), new Vector2(450, 46), new Color(0.75f, 0.22f, 0.22f));

            // 7. Lobby Panel (uGUI cho phòng chờ Multiplayer)
            GameObject lobbyPanel = new GameObject("LobbyPanel", typeof(RectTransform));
            lobbyPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform lpRt = lobbyPanel.GetComponent<RectTransform>();
            lpRt.anchoredPosition = new Vector2(-550, -45);
            lpRt.sizeDelta = new Vector2(460, 520);

            CreateUIText(lobbyPanel.transform, "LobbyHeader", "🏁 PHÒNG CHỜ MULTIPLAYER", new Vector2(0, 190), new Vector2(440, 50), 24, new Color(1f, 0.85f, 0.2f), TextAnchor.MiddleCenter);
            CreateUIText(lobbyPanel.transform, "LobbySub", "Đang chờ người chơi... (Tối đa 8 xe)", new Vector2(0, 145), new Vector2(440, 35), 15, new Color(0.3f, 0.9f, 1f), TextAnchor.MiddleCenter);

            GameObject btnStartMatch = CreateUIButton(lobbyPanel.transform, "StartMatchBtn", "BẮT ĐẦU ĐUA (START MATCH)", new Vector2(0, 95), new Vector2(440, 56), new Color(0.18f, 0.75f, 0.38f));
            GameObject btnLobbyTrack = CreateUIButton(lobbyPanel.transform, "LobbyTrackBtn", "ĐỔI BẢN ĐỒ (TRACK 1 / 2)", new Vector2(0, 30), new Vector2(440, 48), new Color(0.55f, 0.28f, 0.75f));
            GameObject btnLobbyBots = CreateUIButton(lobbyPanel.transform, "LobbyBotsBtn", "AI BOTS: BẬT (TỰ ĐIỀN ĐỦ 8 XE)", new Vector2(0, -30), new Vector2(440, 48), new Color(0.18f, 0.75f, 0.95f));
            GameObject btnLeaveLobby = CreateUIButton(lobbyPanel.transform, "LeaveLobbyBtn", "RỜI PHÒNG (LEAVE LOBBY)", new Vector2(0, -90), new Vector2(440, 48), new Color(0.75f, 0.22f, 0.22f));

            lobbyPanel.SetActive(false); // Mặc định ẩn, chỉ hiện khi StartHost hoặc StartClient

            // Info panel (Hiển thị bản đồ đang chọn và trạng thái phía dưới các nút bấm)
            GameObject infoPanel = new GameObject("InfoPanel", typeof(RectTransform));
            infoPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform ipRt = infoPanel.GetComponent<RectTransform>();
            ipRt.anchoredPosition = new Vector2(-460, -320);
            ipRt.sizeDelta = new Vector2(750, 90);

            UnityEngine.UI.Text trackText = CreateUIText(infoPanel.transform, "TrackTitleText", "BẢN ĐỒ 1: CITY CIRCUIT (ĐƯỜNG PHỐ)", new Vector2(0, 20), new Vector2(750, 40), 20, new Color(1f, 0.95f, 0.4f), TextAnchor.MiddleLeft);
            UnityEngine.UI.Text statusText = CreateUIText(infoPanel.transform, "StatusText", "SẴN SÀNG! CHỌN CHẾ ĐỘ ĐỂ BẮT ĐẦU ĐUA.", new Vector2(0, -18), new Vector2(750, 35), 16, Color.white, TextAnchor.MiddleLeft);

            // Gán Serialized Properties cho MainMenuUI
            SerializedObject uiSo = new SerializedObject(menuUI);
            uiSo.FindProperty("mainButtonsPanel").objectReferenceValue = buttonsPanel;
            uiSo.FindProperty("lobbyPanel").objectReferenceValue = lobbyPanel;
            uiSo.FindProperty("quickRaceButton").objectReferenceValue = btnQuick.GetComponent<Button>();
            uiSo.FindProperty("hostButton").objectReferenceValue = btnHost.GetComponent<Button>();
            uiSo.FindProperty("joinButton").objectReferenceValue = btnJoin.GetComponent<Button>();
            uiSo.FindProperty("trackButton").objectReferenceValue = btnTrack.GetComponent<Button>();
            uiSo.FindProperty("botToggleButton").objectReferenceValue = btnBot.GetComponent<Button>();
            uiSo.FindProperty("settingsButton").objectReferenceValue = btnSettings.GetComponent<Button>();
            uiSo.FindProperty("quitButton").objectReferenceValue = btnQuit.GetComponent<Button>();

            uiSo.FindProperty("startMatchButton").objectReferenceValue = btnStartMatch.GetComponent<Button>();
            uiSo.FindProperty("lobbyTrackButton").objectReferenceValue = btnLobbyTrack.GetComponent<Button>();
            uiSo.FindProperty("lobbyBotsButton").objectReferenceValue = btnLobbyBots.GetComponent<Button>();
            uiSo.FindProperty("leaveLobbyButton").objectReferenceValue = btnLeaveLobby.GetComponent<Button>();

            uiSo.FindProperty("trackTitleLegacyText").objectReferenceValue = trackText;
            uiSo.FindProperty("statusLegacyText").objectReferenceValue = statusText;
            uiSo.FindProperty("showroomCarTransform").objectReferenceValue = carShow.transform;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            SettingsMenuUI settingsUI = netManagerObj.GetComponent<SettingsMenuUI>();
            CreateSettingsPanelUI(canvasObj.transform, settingsUI);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WorlzzAutoSetup] Đã thiết lập xong MainMenu_Scene.unity!");
        }

        private static void SetupTrack01Scene(GameObject itemBoxPrefab, GameObject cratePrefab, GameObject postRaceRowPrefab, GameObject killFeedPrefab)
        {
            string scenePath = $"{SCENES_DIR}/Track01_CityCircuit.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            foreach (var root in scene.GetRootGameObjects())
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            // 1. Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            UnityEngine.Camera cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.14f, 0.18f, 1f); // Tông xanh phố đêm
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<SmoothFollowCamera2D>();
            camObj.transform.position = new Vector3(0, 0, -10);

            // 2. Global Light 2D
            GameObject lightObj = new GameObject("Global Light 2D");
            Light2D light = lightObj.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1.15f;

            // 3. EventSystem
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemObj.AddComponent<InputSystemUIInputModule>();

            // 4. Race Managers
            GameObject raceMgrObj = new GameObject("RaceManager");
            raceMgrObj.AddComponent<NetworkObject>();
            raceMgrObj.AddComponent<RaceManager>();
            raceMgrObj.AddComponent<PlayerHUDController>();
            raceMgrObj.AddComponent<PostRaceUI>();

            // Minimap Camera (Camera phụ chiếu radar bản đồ)
            GameObject minimapObj = new GameObject("Minimap_Camera");
            UnityEngine.Camera mmCam = minimapObj.AddComponent<UnityEngine.Camera>();
            mmCam.orthographic = true;
            mmCam.orthographicSize = 65f;
            mmCam.clearFlags = CameraClearFlags.Color;
            mmCam.backgroundColor = new Color(0.04f, 0.07f, 0.1f, 1f);
            mmCam.depth = -2;
            minimapObj.AddComponent<MinimapController>();
            minimapObj.transform.position = new Vector3(50f, 30f, -15f);

            // 5. Track Spawn Points (8 Grid slots)
            GameObject spawnRoot = new GameObject("TrackSpawnPoints");
            TrackSpawnPoints spawnPointsComp = spawnRoot.AddComponent<TrackSpawnPoints>();
            Transform[] spawnArr = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                GameObject pt = new GameObject($"SpawnSlot_{i + 1}");
                pt.transform.SetParent(spawnRoot.transform);
                int col = i % 2;
                int row = i / 2;
                pt.transform.position = new Vector3(col == 0 ? -2.2f : 2.2f, -(row * 4.5f) - (col * 2.0f), 0f);
                pt.transform.rotation = Quaternion.identity;
                spawnArr[i] = pt.transform;
            }
            SerializedObject spawnSo = new SerializedObject(spawnPointsComp);
            SerializedProperty pointsProp = spawnSo.FindProperty("spawnPoints");
            pointsProp.ClearArray();
            for (int i = 0; i < 8; i++)
            {
                pointsProp.InsertArrayElementAtIndex(i);
                pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = spawnArr[i];
            }
            spawnSo.ApplyModifiedPropertiesWithoutUndo();

            // 6. Track Waypoints (16 points in closed circuit)
            GameObject waypointsRoot = new GameObject("TrackWaypoints");
            TrackWaypoints waypointsComp = waypointsRoot.AddComponent<TrackWaypoints>();
            Vector3[] wpCoords = new Vector3[]
            {
                new Vector3(0f, 5f, 0f),       // WP 00: Vạch xuất phát / Đích (0, 5)
                new Vector3(0f, 50f, 0f),      // WP 01: Cuối đoạn thẳng chính (0, 50)
                new Vector3(15f, 85f, 0f),     // WP 02: Vào góc cua số 1
                new Vector3(45f, 105f, 0f),    // WP 03: Đỉnh góc cua Bắc
                new Vector3(85f, 105f, 0f),    // WP 04: Đoạn thẳng phía Bắc
                new Vector3(115f, 85f, 0f),    // WP 05: Lối ra góc cua Bắc
                new Vector3(130f, 50f, 0f),    // WP 06: Đoạn thẳng phía Đông
                new Vector3(130f, 0f, 0f),     // WP 07: Giữa đoạn thẳng phía Đông
                new Vector3(115f, -40f, 0f),   // WP 08: Vào góc cua số 2 phía Nam
                new Vector3(80f, -65f, 0f),    // WP 09: Đoạn thẳng phía Nam
                new Vector3(40f, -65f, 0f),    // WP 10: Đoạn thẳng phía Nam
                new Vector3(10f, -50f, 0f),    // WP 11: Góc cua Tây Nam
                new Vector3(-15f, -42f, 0f),   // WP 12: Đoạn cong uốn lượn
                new Vector3(-18f, -32f, 0f),   // WP 13: Đỉnh cong chicane
                new Vector3(0f, -28f, 0f),     // WP 14: Nhập thẳng hoàn hảo vào đường xuất phát
                new Vector3(0f, -12f, 0f)      // WP 15: Đi thẳng qua lưới xe xuất phát hướng về vạch đích
            };
            Transform[] wpArr = new Transform[wpCoords.Length];
            for (int i = 0; i < wpCoords.Length; i++)
            {
                GameObject wp = new GameObject($"Waypoint_{i:00}");
                wp.transform.SetParent(waypointsRoot.transform);
                wp.transform.position = wpCoords[i];
                wpArr[i] = wp.transform;
            }
            SerializedObject wpSo = new SerializedObject(waypointsComp);
            SerializedProperty wpListProp = wpSo.FindProperty("waypoints");
            wpListProp.ClearArray();
            for (int i = 0; i < wpArr.Length; i++)
            {
                wpListProp.InsertArrayElementAtIndex(i);
                wpListProp.GetArrayElementAtIndex(i).objectReferenceValue = wpArr[i];
            }
            SerializedProperty loopProp1 = wpSo.FindProperty("isLoop");
            if (loopProp1 != null) loopProp1.boolValue = true;
            wpSo.ApplyModifiedPropertiesWithoutUndo();

            // 7. Track Checkpoints (10 checkpoints along circuit)
            GameObject cpRoot = new GameObject("TrackCheckpoints");
            Vector3[] cpCoords = new Vector3[]
            {
                new Vector3(0f, 5f, 0f),       // CP 0: Vạch xuất phát / Đích
                new Vector3(0f, 45f, 0f),      // CP 1: Cuối đoạn thẳng chính
                new Vector3(30f, 95f, 0f),     // CP 2: Góc cua số 1
                new Vector3(95f, 95f, 0f),     // CP 3: Thoát cua số 1
                new Vector3(125f, 35f, 0f),    // CP 4: Đoạn thẳng phía Đông
                new Vector3(100f, -30f, 0f),   // CP 5: Góc cua số 2
                new Vector3(60f, -65f, 0f),    // CP 6: Đoạn thẳng phía Nam
                new Vector3(15f, -45f, 0f),    // CP 7: Thoát cua phía Nam
                new Vector3(-16f, -32f, 0f),   // CP 8: Đỉnh góc cua trước đường thẳng
                new Vector3(0f, -20f, 0f)      // CP 9: Điểm đón trước khi vào lưới xuất phát
            };

            Sprite bannerSprite = LoadSpriteSafe($"{SPRITES_DIR}/Checkpoint_Banner.png");
            for (int i = 0; i < cpCoords.Length; i++)
            {
                GameObject cp = new GameObject($"Checkpoint_{i:00}");
                cp.transform.SetParent(cpRoot.transform);
                cp.transform.position = cpCoords[i];

                BoxCollider2D bc = cp.AddComponent<BoxCollider2D>();
                bc.isTrigger = true;
                bc.size = new Vector2(16f, 3f);

                TrackCheckpoint comp = cp.AddComponent<TrackCheckpoint>();
                comp.SetIndex(i);

                // Thêm hình ảnh vạch đích ở CP 0
                if (i == 0)
                {
                    SpriteRenderer bsr = cp.AddComponent<SpriteRenderer>();
                    bsr.sprite = bannerSprite;
                    bsr.sortingOrder = 1;
                }
            }

            // 8. Đặt các Hộp quà ItemBox & Thùng gỗ Crate
            GameObject envRoot = new GameObject("TrackEnvironment");
            Vector3[] itemPositions = new Vector3[]
            {
                new Vector3(0f, 25f, 0f),
                new Vector3(65f, 105f, 0f),
                new Vector3(130f, 25f, 0f),
                new Vector3(60f, -65f, 0f)
            };
            foreach (var pos in itemPositions)
            {
                GameObject ib = PrefabUtility.InstantiatePrefab(itemBoxPrefab) as GameObject;
                ib.transform.SetParent(envRoot.transform);
                ib.transform.position = pos;
            }

            Vector3[] cratePositions = new Vector3[]
            {
                new Vector3(12f, 88f, 0f),
                new Vector3(14f, 85f, 0f),
                new Vector3(112f, 82f, 0f),
                new Vector3(78f, -68f, 0f)
            };
            foreach (var pos in cratePositions)
            {
                GameObject cr = PrefabUtility.InstantiatePrefab(cratePrefab) as GameObject;
                cr.transform.SetParent(envRoot.transform);
                cr.transform.position = pos;
            }

            // 9. Vùng chạy chậm cỏ / lề đường (OffRoadZone)
            GameObject offRoadObj = new GameObject("OffRoad_OuterCurve");
            offRoadObj.transform.SetParent(envRoot.transform);
            offRoadObj.transform.position = new Vector3(60f, 120f, 0f);
            BoxCollider2D offCol = offRoadObj.AddComponent<BoxCollider2D>();
            offCol.isTrigger = true;
            offCol.size = new Vector2(90f, 15f);
            offRoadObj.AddComponent<OffRoadZone>();

            // 10. Tường bao giới hạn đường đua (Boundary Colliders)
            CreateTrackBoundaries(envRoot.transform);

            // 11. Đồ họa mặt đường đua Racetrack Asphalt & Curbs
            CreateTrackRoadVisuals(envRoot.transform, wpCoords, new Color(0.20f, 0.22f, 0.26f, 1f), new Color(0.85f, 0.22f, 0.22f, 1f));

            // 12. Giao diện Gameplay HUD & Màn hình Kết quả PostRace
            CreateInGameHUDAndPostRaceCanvas(raceMgrObj, postRaceRowPrefab, killFeedPrefab);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WorlzzAutoSetup] Đã thiết lập xong Track01_CityCircuit.unity!");
        }

        private static void SetupTrack02Scene(GameObject itemBoxPrefab, GameObject postRaceRowPrefab, GameObject killFeedPrefab)
        {
            string scenePath = $"{SCENES_DIR}/Track02_Industrial.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            foreach (var root in scene.GetRootGameObjects())
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            // 1. Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            UnityEngine.Camera cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.11f, 0.08f, 1f); // Tông công nghiệp han gỉ
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<SmoothFollowCamera2D>();
            camObj.transform.position = new Vector3(0, 0, -10);

            // 2. Global Light 2D
            GameObject lightObj = new GameObject("Global Light 2D");
            Light2D light = lightObj.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1.05f;
            light.color = new Color(1f, 0.95f, 0.85f);

            // 3. EventSystem
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystemObj.AddComponent<InputSystemUIInputModule>();

            // 4. Race Managers
            GameObject raceMgrObj = new GameObject("RaceManager");
            raceMgrObj.AddComponent<NetworkObject>();
            raceMgrObj.AddComponent<RaceManager>();
            raceMgrObj.AddComponent<PlayerHUDController>();
            raceMgrObj.AddComponent<PostRaceUI>();

            // Minimap Camera (Camera phụ chiếu radar bản đồ)
            GameObject minimapObj = new GameObject("Minimap_Camera");
            UnityEngine.Camera mmCam = minimapObj.AddComponent<UnityEngine.Camera>();
            mmCam.orthographic = true;
            mmCam.orthographicSize = 65f;
            mmCam.clearFlags = CameraClearFlags.Color;
            mmCam.backgroundColor = new Color(0.06f, 0.05f, 0.04f, 1f);
            mmCam.depth = -2;
            minimapObj.AddComponent<MinimapController>();
            minimapObj.transform.position = new Vector3(40f, 10f, -15f);

            // 5. Spawn Points
            GameObject spawnRoot = new GameObject("TrackSpawnPoints");
            TrackSpawnPoints spawnPointsComp = spawnRoot.AddComponent<TrackSpawnPoints>();
            Transform[] spawnArr = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                GameObject pt = new GameObject($"SpawnSlot_{i + 1}");
                pt.transform.SetParent(spawnRoot.transform);
                int col = i % 2;
                int row = i / 2;
                pt.transform.position = new Vector3(col == 0 ? -2.2f : 2.2f, -(row * 4.5f) - (col * 2.0f), 0f);
                pt.transform.rotation = Quaternion.identity;
                spawnArr[i] = pt.transform;
            }
            SerializedObject spawnSo = new SerializedObject(spawnPointsComp);
            SerializedProperty pointsProp = spawnSo.FindProperty("spawnPoints");
            pointsProp.ClearArray();
            for (int i = 0; i < 8; i++)
            {
                pointsProp.InsertArrayElementAtIndex(i);
                pointsProp.GetArrayElementAtIndex(i).objectReferenceValue = spawnArr[i];
            }
            spawnSo.ApplyModifiedPropertiesWithoutUndo();

            // 6. Track Waypoints (Industrial Complex)
            GameObject waypointsRoot = new GameObject("TrackWaypoints");
            TrackWaypoints waypointsComp = waypointsRoot.AddComponent<TrackWaypoints>();
            Vector3[] wpCoords = new Vector3[]
            {
                new Vector3(0f, 5f, 0f),       // WP 00: Vạch xuất phát / Đích
                new Vector3(0f, 60f, 0f),      // WP 01: Đoạn thẳng chính
                new Vector3(25f, 90f, 0f),     // WP 02: Góc cua số 1
                new Vector3(65f, 90f, 0f),     // WP 03
                new Vector3(100f, 65f, 0f),    // WP 04
                new Vector3(100f, 20f, 0f),    // WP 05
                new Vector3(70f, 0f, 0f),      // WP 06
                new Vector3(85f, -35f, 0f),    // WP 07
                new Vector3(60f, -70f, 0f),    // WP 08
                new Vector3(20f, -70f, 0f),    // WP 09
                new Vector3(-5f, -50f, 0f),    // WP 10
                new Vector3(-18f, -35f, 0f),   // WP 11: Thoát cua Tây Nam
                new Vector3(0f, -28f, 0f),     // WP 12: Nhập thẳng vào đoạn xuất phát
                new Vector3(0f, -12f, 0f)      // WP 13: Đi thẳng qua lưới xe xuất phát
            };
            Transform[] wpArr = new Transform[wpCoords.Length];
            for (int i = 0; i < wpCoords.Length; i++)
            {
                GameObject wp = new GameObject($"Waypoint_{i:00}");
                wp.transform.SetParent(waypointsRoot.transform);
                wp.transform.position = wpCoords[i];
                wpArr[i] = wp.transform;
            }
            SerializedObject wpSo = new SerializedObject(waypointsComp);
            SerializedProperty wpListProp = wpSo.FindProperty("waypoints");
            wpListProp.ClearArray();
            for (int i = 0; i < wpArr.Length; i++)
            {
                wpListProp.InsertArrayElementAtIndex(i);
                wpListProp.GetArrayElementAtIndex(i).objectReferenceValue = wpArr[i];
            }
            SerializedProperty loopProp2 = wpSo.FindProperty("isLoop");
            if (loopProp2 != null) loopProp2.boolValue = true;
            wpSo.ApplyModifiedPropertiesWithoutUndo();

            // 7. Track Checkpoints
            GameObject cpRoot = new GameObject("TrackCheckpoints");
            Vector3[] cpCoords = new Vector3[]
            {
                new Vector3(0f, 5f, 0f),       // CP 0: Vạch xuất phát / Đích
                new Vector3(0f, 50f, 0f),      // CP 1
                new Vector3(45f, 90f, 0f),     // CP 2
                new Vector3(100f, 45f, 0f),    // CP 3
                new Vector3(75f, -15f, 0f),    // CP 4
                new Vector3(40f, -70f, 0f),    // CP 5
                new Vector3(-12f, -42f, 0f),   // CP 6: Góc cua Tây Nam
                new Vector3(0f, -20f, 0f)      // CP 7: Điểm đón trước khi vào lưới xuất phát
            };

            Sprite bannerSprite = LoadSpriteSafe($"{SPRITES_DIR}/Checkpoint_Banner.png");
            for (int i = 0; i < cpCoords.Length; i++)
            {
                GameObject cp = new GameObject($"Checkpoint_{i:00}");
                cp.transform.SetParent(cpRoot.transform);
                cp.transform.position = cpCoords[i];

                BoxCollider2D bc = cp.AddComponent<BoxCollider2D>();
                bc.isTrigger = true;
                bc.size = new Vector2(16f, 3f);

                TrackCheckpoint comp = cp.AddComponent<TrackCheckpoint>();
                comp.SetIndex(i);

                if (i == 0)
                {
                    SpriteRenderer bsr = cp.AddComponent<SpriteRenderer>();
                    bsr.sprite = bannerSprite;
                    bsr.sortingOrder = 1;
                }
            }

            // 8. Cạm bẫy đặc trưng đường đua Công nghiệp:
            GameObject hazardRoot = new GameObject("IndustrialHazards");

            // A. Đường ray xe lửa cắt ngang đường thẳng (TrainCrossingHazard)
            GameObject trainCrossingObj = new GameObject("TrainCrossingHazard");
            trainCrossingObj.transform.SetParent(hazardRoot.transform);
            trainCrossingObj.transform.position = new Vector3(0f, 40f, 0f);
            trainCrossingObj.AddComponent<NetworkObject>();

            TrainCrossingHazard trainHazard = trainCrossingObj.AddComponent<TrainCrossingHazard>();

            // Đoàn tàu hỏa
            GameObject trainBody = new GameObject("LocomotiveTrain");
            trainBody.transform.SetParent(trainCrossingObj.transform);
            SpriteRenderer trainSr = trainBody.AddComponent<SpriteRenderer>();
            trainSr.sprite = LoadSpriteSafe($"{SPRITES_DIR}/Train_Locomotive.png");
            trainSr.sortingOrder = 12;
            BoxCollider2D trainCol = trainBody.AddComponent<BoxCollider2D>();
            trainCol.isTrigger = true;
            trainCol.size = new Vector2(2f, 6.5f);
            Rigidbody2D trainRb = trainBody.AddComponent<Rigidbody2D>();
            trainRb.bodyType = RigidbodyType2D.Kinematic;
            TrainTriggerProxy proxy = trainBody.AddComponent<TrainTriggerProxy>();
            proxy.hazardParent = trainHazard;

            GameObject trainStartPt = new GameObject("TrainStartPoint");
            trainStartPt.transform.SetParent(trainCrossingObj.transform);
            trainStartPt.transform.position = new Vector3(-45f, 40f, 0f);

            GameObject trainEndPt = new GameObject("TrainEndPoint");
            trainEndPt.transform.SetParent(trainCrossingObj.transform);
            trainEndPt.transform.position = new Vector3(55f, 40f, 0f);

            SerializedObject trainSo = new SerializedObject(trainHazard);
            trainSo.FindProperty("trainObject").objectReferenceValue = trainBody.transform;
            trainSo.FindProperty("trainStartPoint").objectReferenceValue = trainStartPt.transform;
            trainSo.FindProperty("trainEndPoint").objectReferenceValue = trainEndPt.transform;
            trainSo.FindProperty("trainSpeed").floatValue = 38f;
            trainSo.FindProperty("trainInterval").floatValue = 16f;
            trainSo.ApplyModifiedPropertiesWithoutUndo();

            // B. Vũng hóa chất độc hại (ToxicChemicalPuddle)
            GameObject puddleObj = new GameObject("ToxicChemicalPuddle");
            puddleObj.transform.SetParent(hazardRoot.transform);
            puddleObj.transform.position = new Vector3(70f, 0f, 0f);
            SpriteRenderer puddleSr = puddleObj.AddComponent<SpriteRenderer>();
            puddleSr.sprite = LoadSpriteSafe($"{SPRITES_DIR}/Chemical_Puddle.png");
            puddleSr.sortingOrder = 1;

            CircleCollider2D puddleCol = puddleObj.AddComponent<CircleCollider2D>();
            puddleCol.isTrigger = true;
            puddleCol.radius = 2.4f;
            puddleObj.AddComponent<ToxicChemicalPuddle>();

            // C. Máy nghiền / Cưa tuần tra di động (MovingHazard)
            GameObject movingHazardObj = new GameObject("MovingCrusherHazard");
            movingHazardObj.transform.SetParent(hazardRoot.transform);
            movingHazardObj.transform.position = new Vector3(85f, -35f, 0f);
            movingHazardObj.AddComponent<NetworkObject>();
            CircleCollider2D hazardCol = movingHazardObj.AddComponent<CircleCollider2D>();
            hazardCol.radius = 1.4f;

            SpriteRenderer hazardSr = movingHazardObj.AddComponent<SpriteRenderer>();
            hazardSr.sprite = LoadSpriteSafe($"{SPRITES_DIR}/Moving_Hazard.png");
            hazardSr.sortingOrder = 7;

            MovingHazard moverComp = movingHazardObj.AddComponent<MovingHazard>();
            GameObject hWp1 = new GameObject("HazardWP_1");
            hWp1.transform.SetParent(hazardRoot.transform);
            hWp1.transform.position = new Vector3(75f, -25f, 0f);

            GameObject hWp2 = new GameObject("HazardWP_2");
            hWp2.transform.SetParent(hazardRoot.transform);
            hWp2.transform.position = new Vector3(95f, -45f, 0f);

            SerializedObject moverSo = new SerializedObject(moverComp);
            SerializedProperty moverWaypoints = moverSo.FindProperty("waypoints");
            moverWaypoints.ClearArray();
            moverWaypoints.InsertArrayElementAtIndex(0);
            moverWaypoints.GetArrayElementAtIndex(0).objectReferenceValue = hWp1.transform;
            moverWaypoints.InsertArrayElementAtIndex(1);
            moverWaypoints.GetArrayElementAtIndex(1).objectReferenceValue = hWp2.transform;
            moverSo.FindProperty("moveSpeed").floatValue = 10f;
            moverSo.ApplyModifiedPropertiesWithoutUndo();

            // D. Item Boxes
            Vector3[] itemPositions = new Vector3[]
            {
                new Vector3(0f, 25f, 0f),
                new Vector3(50f, 90f, 0f),
                new Vector3(100f, 20f, 0f),
                new Vector3(40f, -70f, 0f)
            };
            foreach (var pos in itemPositions)
            {
                GameObject ib = PrefabUtility.InstantiatePrefab(itemBoxPrefab) as GameObject;
                ib.transform.SetParent(hazardRoot.transform);
                ib.transform.position = pos;
            }

            // E. Đồ họa mặt đường đua Racetrack Asphalt & Curbs
            CreateTrackRoadVisuals(hazardRoot.transform, wpCoords, new Color(0.18f, 0.16f, 0.13f, 1f), new Color(0.85f, 0.65f, 0.1f, 1f));

            // F. Giao diện Gameplay HUD & Màn hình Kết quả PostRace
            CreateInGameHUDAndPostRaceCanvas(raceMgrObj, postRaceRowPrefab, killFeedPrefab);

            CreateTrackBoundaries(hazardRoot.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WorlzzAutoSetup] Đã thiết lập xong Track02_Industrial.unity!");
        }

        private static void CreateTrackBoundaries(Transform parent)
        {
            GameObject bounds = new GameObject("TrackBoundaries");
            bounds.transform.SetParent(parent);

            // Tạo 4 bức tường xung quanh bản đồ
            Vector2[] centers = new Vector2[]
            {
                new Vector2(50f, 135f),  // Tường Bắc
                new Vector2(50f, -95f),  // Tường Nam
                new Vector2(-55f, 20f),  // Tường Tây
                new Vector2(155f, 20f)   // Tường Đông
            };

            Vector2[] sizes = new Vector2[]
            {
                new Vector2(250f, 10f),
                new Vector2(250f, 10f),
                new Vector2(10f, 250f),
                new Vector2(10f, 250f)
            };

            for (int i = 0; i < 4; i++)
            {
                GameObject wall = new GameObject($"Wall_{i}");
                wall.transform.SetParent(bounds.transform);
                wall.transform.position = centers[i];
                BoxCollider2D bc = wall.AddComponent<BoxCollider2D>();
                bc.size = sizes[i];
            }
        }

        private static GameObject CreateUIButton(Transform parent, string name, string labelText, Vector2 pos, Vector2 size, Color btnColor)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = btnObj.GetComponent<Image>();
            img.color = btnColor;

            Button btn = btnObj.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = btnColor;
            cb.highlightedColor = btnColor * 1.25f;
            cb.pressedColor = btnColor * 0.8f;
            btn.colors = cb;

            GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Text));
            textObj.transform.SetParent(btnObj.transform, false);
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;

            UnityEngine.UI.Text txt = textObj.GetComponent<UnityEngine.UI.Text>();
            Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/arial.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.font = font;
            txt.text = labelText;
            txt.fontSize = 20;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.fontStyle = FontStyle.Bold;

            return btnObj;
        }

        private static UnityEngine.UI.Text CreateUIText(Transform parent, string name, string content, Vector2 pos, Vector2 size, int fontSize, Color col, TextAnchor align = TextAnchor.MiddleCenter)
        {
            GameObject textObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Text));
            textObj.transform.SetParent(parent, false);
            RectTransform rt = textObj.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            UnityEngine.UI.Text txt = textObj.GetComponent<UnityEngine.UI.Text>();
            Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/arial.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = col;
            txt.alignment = align;
            txt.fontStyle = FontStyle.Bold;
            return txt;
        }

        private static void EnsureTMPEssentialsImported()
        {
            string fontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
            if (!File.Exists(fontPath))
            {
                if (Directory.Exists("Library/PackageCache"))
                {
                    string[] packages = Directory.GetFiles("Library/PackageCache", "TMP Essential Resources.unitypackage", SearchOption.AllDirectories);
                    if (packages.Length > 0)
                    {
                        Debug.Log($"[WorlzzAutoSetup] Tự động import TMP Essential Resources từ: {packages[0]}");
                        AssetDatabase.ImportPackage(packages[0], false);
                    }
                }
            }
        }
        private static GameObject CreatePostRaceRowPrefab()
        {
            string prefabPath = $"{PREFABS_DIR}/PostRaceRow.prefab";
            GameObject go = new GameObject("PostRaceRow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(800, 48);

            Image bgImg = go.GetComponent<Image>();
            bgImg.color = new Color(0.12f, 0.15f, 0.22f, 0.75f);

            HorizontalLayoutGroup hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            hlg.spacing = 15;
            hlg.padding = new RectOffset(20, 20, 5, 5);

            TextMeshProUGUI rankTxt = CreateTMPText(go.transform, "RankText", "1ST", new Vector2(100, 38), 20, Color.yellow, TextAlignmentOptions.Left);
            TextMeshProUGUI nameTxt = CreateTMPText(go.transform, "PlayerNameText", "Player 1", new Vector2(300, 38), 20, Color.white, TextAlignmentOptions.Left);
            TextMeshProUGUI timeTxt = CreateTMPText(go.transform, "TotalTimeText", "01:23.45", new Vector2(180, 38), 18, new Color(0.2f, 0.85f, 1f), TextAlignmentOptions.Center);
            TextMeshProUGUI killsTxt = CreateTMPText(go.transform, "TakedownsText", "3 KILLS", new Vector2(120, 38), 18, new Color(1f, 0.35f, 0.35f), TextAlignmentOptions.Right);

            PostRaceRowUI rowUI = go.AddComponent<PostRaceRowUI>();
            SerializedObject so = new SerializedObject(rowUI);
            so.FindProperty("rankText").objectReferenceValue = rankTxt;
            so.FindProperty("playerNameText").objectReferenceValue = nameTxt;
            so.FindProperty("totalTimeText").objectReferenceValue = timeTxt;
            so.FindProperty("takedownsText").objectReferenceValue = killsTxt;
            so.FindProperty("rowBackgroundImage").objectReferenceValue = bgImg;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateKillFeedItemPrefab()
        {
            string prefabPath = $"{PREFABS_DIR}/KillFeedItem.prefab";
            GameObject go = new GameObject("KillFeedItem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(340, 36);

            Image bg = go.GetComponent<Image>();
            bg.color = new Color(0.08f, 0.1f, 0.14f, 0.7f);

            TextMeshProUGUI tmp = CreateTMPText(go.transform, "MessageText", "P1 đã hạ gục P2", new Vector2(320, 32), 16, Color.white, TextAlignmentOptions.Right);
            RectTransform tmpRt = tmp.GetComponent<RectTransform>();
            tmpRt.anchorMin = Vector2.zero;
            tmpRt.anchorMax = Vector2.one;
            tmpRt.sizeDelta = Vector2.zero;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void CreateTrackRoadVisuals(Transform parent, Vector3[] wpCoords, Color roadColor, Color curbColor)
        {
            if (wpCoords == null || wpCoords.Length == 0) return;

            Shader srpShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (srpShader == null) srpShader = Shader.Find("Sprites/Default");

            Material curbMat = new Material(srpShader);
            curbMat.color = curbColor;

            Material roadMat = new Material(srpShader);
            roadMat.color = roadColor;

            Material centerMat = new Material(srpShader);
            centerMat.color = new Color(1f, 0.88f, 0.25f, 0.95f);

            // 1. Curbs / Shoulder (Width 16f, Z = 0.04f, SortingOrder = -10)
            GameObject curbObj = new GameObject("Racetrack_Curbs");
            curbObj.transform.SetParent(parent, false);
            curbObj.transform.localPosition = new Vector3(0, 0, 0.04f);
            LineRenderer clr = curbObj.AddComponent<LineRenderer>();
            clr.useWorldSpace = true;
            clr.loop = true;
            clr.numCornerVertices = 4;
            clr.numCapVertices = 4;
            clr.startWidth = 16f;
            clr.endWidth = 16f;
            clr.sortingOrder = -10;
            clr.material = curbMat;
            clr.startColor = curbColor;
            clr.endColor = curbColor;
            clr.positionCount = wpCoords.Length;
            for (int i = 0; i < wpCoords.Length; i++) clr.SetPosition(i, wpCoords[i] + new Vector3(0, 0, 0.04f));

            // 2. Asphalt Roadbed (Width 13f, Z = 0.02f, SortingOrder = -8)
            GameObject roadObj = new GameObject("Racetrack_Asphalt");
            roadObj.transform.SetParent(parent, false);
            roadObj.transform.localPosition = new Vector3(0, 0, 0.02f);
            LineRenderer rlr = roadObj.AddComponent<LineRenderer>();
            rlr.useWorldSpace = true;
            rlr.loop = true;
            rlr.numCornerVertices = 4;
            rlr.numCapVertices = 4;
            rlr.startWidth = 13f;
            rlr.endWidth = 13f;
            rlr.sortingOrder = -8;
            rlr.material = roadMat;
            rlr.startColor = roadColor;
            rlr.endColor = roadColor;
            rlr.positionCount = wpCoords.Length;
            for (int i = 0; i < wpCoords.Length; i++) rlr.SetPosition(i, wpCoords[i] + new Vector3(0, 0, 0.02f));

            // 3. Center Marking Line (Width 0.6f, Z = 0.00f, SortingOrder = -6)
            GameObject centerObj = new GameObject("Racetrack_CenterLine");
            centerObj.transform.SetParent(parent, false);
            centerObj.transform.localPosition = Vector3.zero;
            LineRenderer cnlr = centerObj.AddComponent<LineRenderer>();
            cnlr.useWorldSpace = true;
            cnlr.loop = true;
            cnlr.numCornerVertices = 2;
            cnlr.numCapVertices = 2;
            cnlr.startWidth = 0.6f;
            cnlr.endWidth = 0.6f;
            cnlr.sortingOrder = -6;
            cnlr.material = centerMat;
            Color yellowMarking = new Color(1f, 0.88f, 0.25f, 0.95f);
            cnlr.startColor = yellowMarking;
            cnlr.endColor = yellowMarking;
            cnlr.positionCount = wpCoords.Length;
            for (int i = 0; i < wpCoords.Length; i++) cnlr.SetPosition(i, wpCoords[i]);
        }

        private static TextMeshProUGUI CreateTMPText(Transform parent, string name, string content, Vector2 size, float fontSize, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = FontStyles.Bold;
            return tmp;
        }

        private static Slider CreateUISlider(Transform parent, string name, Vector2 pos, Vector2 size, Color fillColor)
        {
            GameObject sliderObj = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderObj.transform.SetParent(parent, false);
            RectTransform rt = sliderObj.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            Slider slider = sliderObj.GetComponent<Slider>();

            // Background
            GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgObj.transform.SetParent(sliderObj.transform, false);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.sizeDelta = Vector2.zero;
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.color = new Color(0.12f, 0.14f, 0.2f, 0.85f);

            // Fill Area
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = Vector2.zero;
            faRt.anchorMax = Vector2.one;
            faRt.sizeDelta = Vector2.zero;

            // Fill
            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillObj.transform.SetParent(fillArea.transform, false);
            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.sizeDelta = Vector2.zero;
            Image fillImg = fillObj.GetComponent<Image>();
            fillImg.color = fillColor;

            slider.fillRect = fillRt;
            slider.targetGraphic = fillImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            return slider;
        }

        private static Toggle CreateUIToggle(Transform parent, string name, string labelText, Vector2 pos, Vector2 size)
        {
            GameObject toggleObj = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            toggleObj.transform.SetParent(parent, false);
            RectTransform rt = toggleObj.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            Toggle toggle = toggleObj.GetComponent<Toggle>();

            // Checkbox Box
            GameObject boxObj = new GameObject("Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            boxObj.transform.SetParent(toggleObj.transform, false);
            RectTransform boxRt = boxObj.GetComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0f, 0.5f);
            boxRt.anchorMax = new Vector2(0f, 0.5f);
            boxRt.pivot = new Vector2(0f, 0.5f);
            boxRt.anchoredPosition = new Vector2(0f, 0f);
            boxRt.sizeDelta = new Vector2(28f, 28f);
            Image boxImg = boxObj.GetComponent<Image>();
            boxImg.color = new Color(0.15f, 0.2f, 0.3f, 1f);

            // Checkmark
            GameObject checkObj = new GameObject("Checkmark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            checkObj.transform.SetParent(boxObj.transform, false);
            RectTransform checkRt = checkObj.GetComponent<RectTransform>();
            checkRt.anchorMin = new Vector2(0.2f, 0.2f);
            checkRt.anchorMax = new Vector2(0.8f, 0.8f);
            checkRt.sizeDelta = Vector2.zero;
            Image checkImg = checkObj.GetComponent<Image>();
            checkImg.color = new Color(0.2f, 0.9f, 1f, 1f);

            toggle.targetGraphic = boxImg;
            toggle.graphic = checkImg;
            toggle.isOn = true;

            // Label
            TextMeshProUGUI label = CreateTMPText(toggleObj.transform, "Label", labelText, new Vector2(size.x - 40f, 32f), 18f, Color.white, TextAlignmentOptions.Left);
            RectTransform lblRt = label.GetComponent<RectTransform>();
            lblRt.anchorMin = new Vector2(0f, 0.5f);
            lblRt.anchorMax = new Vector2(0f, 0.5f);
            lblRt.pivot = new Vector2(0f, 0.5f);
            lblRt.anchoredPosition = new Vector2(40f, 0f);

            return toggle;
        }

        private static TMP_Dropdown CreateUIDropdown(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            GameObject dropObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(TMP_Dropdown));
            dropObj.transform.SetParent(parent, false);
            RectTransform rt = dropObj.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;

            Image img = dropObj.GetComponent<Image>();
            img.color = new Color(0.15f, 0.18f, 0.26f, 1f);

            TMP_Dropdown dd = dropObj.GetComponent<TMP_Dropdown>();

            // Label
            GameObject labelObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelObj.transform.SetParent(dropObj.transform, false);
            RectTransform lblRt = labelObj.GetComponent<RectTransform>();
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.sizeDelta = new Vector2(-20, 0);
            TextMeshProUGUI label = labelObj.GetComponent<TextMeshProUGUI>();
            label.text = "Tùy chọn";
            label.fontSize = 18f;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            dd.captionText = label;

            return dd;
        }

        private static void CreateSettingsPanelUI(Transform canvasTransform, SettingsMenuUI settingsUI)
        {
            if (settingsUI == null) return;

            // Root Modal Backdrop (Che toàn màn hình, làm mờ showroom car và main menu)
            GameObject panelObj = new GameObject("SettingsModalPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObj.transform.SetParent(canvasTransform, false);
            RectTransform pRt = panelObj.GetComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;
            Image pImg = panelObj.GetComponent<Image>();
            pImg.color = new Color(0.02f, 0.04f, 0.08f, 0.92f); // Scrim tối che background

            // Khung cửa sổ chính giữa màn hình (Dialog Window)
            GameObject dialogObj = new GameObject("DialogWindow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dialogObj.transform.SetParent(panelObj.transform, false);
            RectTransform dRt = dialogObj.GetComponent<RectTransform>();
            dRt.sizeDelta = new Vector2(900, 620);
            dRt.anchoredPosition = Vector2.zero;
            Image dImg = dialogObj.GetComponent<Image>();
            dImg.color = new Color(0.07f, 0.10f, 0.17f, 0.98f);

            // Header Title
            CreateUIText(dialogObj.transform, "SettingsTitle", "[SETTINGS] CÀI ĐẶT TRÒ CHƠI", new Vector2(0, 260), new Vector2(820, 45), 26, new Color(1f, 0.85f, 0.2f));

            // Tab Buttons Container
            GameObject tabsContainer = new GameObject("TabsContainer", typeof(RectTransform));
            tabsContainer.transform.SetParent(dialogObj.transform, false);
            RectTransform tcRt = tabsContainer.GetComponent<RectTransform>();
            tcRt.anchoredPosition = new Vector2(0, 210);
            tcRt.sizeDelta = new Vector2(820, 48);

            GameObject btnAudio = CreateUIButton(tabsContainer.transform, "AudioTabBtn", "ÂM THANH (AUDIO)", new Vector2(-270, 0), new Vector2(260, 44), new Color(0.2f, 0.8f, 1f));
            GameObject btnDisplay = CreateUIButton(tabsContainer.transform, "DisplayTabBtn", "ĐỒ HỌA (DISPLAY)", new Vector2(0, 0), new Vector2(260, 44), new Color(0.35f, 0.4f, 0.5f));
            GameObject btnControls = CreateUIButton(tabsContainer.transform, "ControlsTabBtn", "ĐIỀU KHIỂN (CONTROLS)", new Vector2(270, 0), new Vector2(260, 44), new Color(0.35f, 0.4f, 0.5f));

            // --- TAB 1: AUDIO PANEL ---
            GameObject audioPanel = new GameObject("AudioPanel", typeof(RectTransform));
            audioPanel.transform.SetParent(dialogObj.transform, false);
            RectTransform apRt = audioPanel.GetComponent<RectTransform>();
            apRt.anchoredPosition = new Vector2(0, 15);
            apRt.sizeDelta = new Vector2(820, 310);

            CreateUIText(audioPanel.transform, "MasterLabel", "Âm Lượng Tổng (Master)", new Vector2(-220, 90), new Vector2(300, 35), 20, Color.white, TextAnchor.MiddleLeft);
            Slider masterSld = CreateUISlider(audioPanel.transform, "MasterSlider", new Vector2(70, 90), new Vector2(260, 24), new Color(0.2f, 0.85f, 1f));
            TextMeshProUGUI masterVal = CreateTMPText(audioPanel.transform, "MasterValueText", "100%", new Vector2(70, 35), 18, Color.yellow);
            masterVal.rectTransform.anchoredPosition = new Vector2(245, 90);

            CreateUIText(audioPanel.transform, "MusicLabel", "Nhạc Nền (Music)", new Vector2(-220, 15), new Vector2(300, 35), 20, Color.white, TextAnchor.MiddleLeft);
            Slider musicSld = CreateUISlider(audioPanel.transform, "MusicSlider", new Vector2(70, 15), new Vector2(260, 24), new Color(0.25f, 0.9f, 0.4f));
            TextMeshProUGUI musicVal = CreateTMPText(audioPanel.transform, "MusicValueText", "100%", new Vector2(70, 35), 18, Color.yellow);
            musicVal.rectTransform.anchoredPosition = new Vector2(245, 15);

            CreateUIText(audioPanel.transform, "SFXLabel", "Hiệu Ứng Âm Thanh (SFX)", new Vector2(-220, -60), new Vector2(300, 35), 20, Color.white, TextAnchor.MiddleLeft);
            Slider sfxSld = CreateUISlider(audioPanel.transform, "SFXSlider", new Vector2(70, -60), new Vector2(260, 24), new Color(1f, 0.65f, 0.15f));
            TextMeshProUGUI sfxVal = CreateTMPText(audioPanel.transform, "SFXValueText", "100%", new Vector2(70, 35), 18, Color.yellow);
            sfxVal.rectTransform.anchoredPosition = new Vector2(245, -60);

            // --- TAB 2: DISPLAY PANEL ---
            GameObject displayPanel = new GameObject("DisplayPanel", typeof(RectTransform));
            displayPanel.transform.SetParent(dialogObj.transform, false);
            RectTransform dpRt = displayPanel.GetComponent<RectTransform>();
            dpRt.anchoredPosition = new Vector2(0, 15);
            dpRt.sizeDelta = new Vector2(820, 310);
            displayPanel.SetActive(false);

            CreateUIText(displayPanel.transform, "ResLabel", "Độ Phân Giải (Resolution)", new Vector2(-220, 90), new Vector2(300, 35), 20, Color.white, TextAnchor.MiddleLeft);
            TMP_Dropdown resDd = CreateUIDropdown(displayPanel.transform, "ResolutionDropdown", new Vector2(120, 90), new Vector2(320, 38));

            Toggle fsToggle = CreateUIToggle(displayPanel.transform, "FullscreenToggle", "Toàn màn hình (Fullscreen)", new Vector2(-150, 20), new Vector2(360, 35));
            Toggle vsyncToggle = CreateUIToggle(displayPanel.transform, "VSyncToggle", "Đồng bộ khung hình (V-Sync)", new Vector2(-150, -45), new Vector2(360, 35));

            CreateUIText(displayPanel.transform, "QualityLabel", "Chất Lượng Đồ Họa", new Vector2(-220, -105), new Vector2(300, 35), 20, Color.white, TextAnchor.MiddleLeft);
            TMP_Dropdown qualDd = CreateUIDropdown(displayPanel.transform, "QualityDropdown", new Vector2(120, -105), new Vector2(320, 38));

            // --- TAB 3: CONTROLS PANEL ---
            GameObject controlsPanel = new GameObject("ControlsPanel", typeof(RectTransform));
            controlsPanel.transform.SetParent(dialogObj.transform, false);
            RectTransform cpRt = controlsPanel.GetComponent<RectTransform>();
            cpRt.anchoredPosition = new Vector2(0, 15);
            cpRt.sizeDelta = new Vector2(820, 310);
            controlsPanel.SetActive(false);

            CreateUIText(controlsPanel.transform, "ControlsGuide", 
                "• WASD / MŨI TÊN: Lái xe & Tăng tốc / Lùi xe\n" +
                "• SPACE: Kích hoạt Vũ khí / Tên lửa / Vũng dầu / Nitro\n" +
                "• LEFT SHIFT: Phanh tay Rê bánh (Drift)\n" +
                "• R: Tự động khôi phục / Hồi sinh khi lật xe\n" +
                "• ESC: Mở menu Cài đặt / Tạm dừng",
                new Vector2(0, 45), new Vector2(760, 150), 18, new Color(0.85f, 0.95f, 1f), TextAnchor.MiddleLeft);

            GameObject gpStatusObj = new GameObject("GamepadStatus", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gpStatusObj.transform.SetParent(controlsPanel.transform, false);
            RectTransform gpRt = gpStatusObj.GetComponent<RectTransform>();
            gpRt.anchoredPosition = new Vector2(-300, -90);
            gpRt.sizeDelta = new Vector2(28, 28);

            Image gpIcon = gpStatusObj.GetComponent<Image>();
            gpIcon.color = new Color(0.3f, 0.9f, 0.4f, 1f);

            TextMeshProUGUI gpTxt = CreateTMPText(controlsPanel.transform, "GamepadStatusText", "Trạng thái: Bàn phím & Chuột (Sẵn sàng)", new Vector2(500, 35), 18, Color.white, TextAlignmentOptions.Left);
            gpTxt.rectTransform.anchoredPosition = new Vector2(-30, -90);

            // --- BOTTOM BUTTONS ---
            GameObject btnReset = CreateUIButton(dialogObj.transform, "ResetDefaultsBtn", "MẶC ĐỊNH", new Vector2(-260, -245), new Vector2(220, 46), new Color(0.45f, 0.35f, 0.25f));
            GameObject btnApply = CreateUIButton(dialogObj.transform, "ApplyBtn", "ÁP DỤNG", new Vector2(0, -245), new Vector2(220, 46), new Color(0.18f, 0.72f, 0.35f));
            GameObject btnClose = CreateUIButton(dialogObj.transform, "CloseBtn", "ĐÓNG", new Vector2(260, -245), new Vector2(220, 46), new Color(0.72f, 0.22f, 0.22f));

            TextMeshProUGUI toastTxt = CreateTMPText(dialogObj.transform, "FeedbackToast", "Đã lưu cài đặt!", new Vector2(400, 35), 18, Color.yellow);
            toastTxt.rectTransform.anchoredPosition = new Vector2(0, -190);
            toastTxt.gameObject.SetActive(false);

            // Wire serialized fields on SettingsMenuUI
            SerializedObject so = new SerializedObject(settingsUI);
            so.FindProperty("settingsPanel").objectReferenceValue = panelObj;
            so.FindProperty("audioTabBtn").objectReferenceValue = btnAudio.GetComponent<Button>();
            so.FindProperty("displayTabBtn").objectReferenceValue = btnDisplay.GetComponent<Button>();
            so.FindProperty("controlsTabBtn").objectReferenceValue = btnControls.GetComponent<Button>();
            so.FindProperty("audioPanel").objectReferenceValue = audioPanel;
            so.FindProperty("displayPanel").objectReferenceValue = displayPanel;
            so.FindProperty("controlsPanel").objectReferenceValue = controlsPanel;
            so.FindProperty("masterSlider").objectReferenceValue = masterSld;
            so.FindProperty("masterValueText").objectReferenceValue = masterVal;
            so.FindProperty("musicSlider").objectReferenceValue = musicSld;
            so.FindProperty("musicValueText").objectReferenceValue = musicVal;
            so.FindProperty("sfxSlider").objectReferenceValue = sfxSld;
            so.FindProperty("sfxValueText").objectReferenceValue = sfxVal;
            so.FindProperty("resolutionDropdown").objectReferenceValue = resDd;
            so.FindProperty("fullscreenToggle").objectReferenceValue = fsToggle;
            so.FindProperty("vSyncToggle").objectReferenceValue = vsyncToggle;
            so.FindProperty("qualityDropdown").objectReferenceValue = qualDd;
            so.FindProperty("gamepadStatusText").objectReferenceValue = gpTxt;
            so.FindProperty("gamepadStatusIcon").objectReferenceValue = gpIcon;
            so.FindProperty("applyButton").objectReferenceValue = btnApply.GetComponent<Button>();
            so.FindProperty("resetDefaultsButton").objectReferenceValue = btnReset.GetComponent<Button>();
            so.FindProperty("closeButton").objectReferenceValue = btnClose.GetComponent<Button>();
            so.FindProperty("feedbackToastText").objectReferenceValue = toastTxt;
            so.ApplyModifiedPropertiesWithoutUndo();

            panelObj.SetActive(false);
        }

        private static void CreateInGameHUDAndPostRaceCanvas(GameObject raceMgrObj, GameObject rowPrefab, GameObject killFeedPrefab)
        {
            GameObject hudCanvasObj = new GameObject("InGameHUD_Canvas");
            Canvas canvas = hudCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = hudCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            hudCanvasObj.AddComponent<GraphicRaycaster>();

            PlayerHUDController hud = raceMgrObj.GetComponent<PlayerHUDController>();
            PostRaceUI postRace = raceMgrObj.GetComponent<PostRaceUI>();

            // 1. Health Bar (Top Left)
            GameObject hpGroup = new GameObject("HP_Group", typeof(RectTransform));
            hpGroup.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform hpgRt = hpGroup.GetComponent<RectTransform>();
            hpgRt.anchorMin = new Vector2(0f, 1f);
            hpgRt.anchorMax = new Vector2(0f, 1f);
            hpgRt.pivot = new Vector2(0f, 1f);
            hpgRt.anchoredPosition = new Vector2(40f, -40f);
            hpgRt.sizeDelta = new Vector2(340f, 45f);

            Slider hpSlider = CreateUISlider(hpGroup.transform, "HPSlider", new Vector2(170f, -22f), new Vector2(340f, 38f), new Color(0.18f, 0.85f, 0.35f));
            Image hpFillImg = hpSlider.fillRect.GetComponent<Image>();

            TextMeshProUGUI hpText = CreateTMPText(hpGroup.transform, "HPText", "100 / 100 HP", new Vector2(340f, 38f), 18f, Color.white);
            hpText.rectTransform.anchoredPosition = new Vector2(170f, -22f);

            GameObject hpGlowObj = new GameObject("HPGlow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hpGlowObj.transform.SetParent(hpGroup.transform, false);
            RectTransform glowRt = hpGlowObj.GetComponent<RectTransform>();
            glowRt.anchorMin = Vector2.zero;
            glowRt.anchorMax = Vector2.one;
            glowRt.sizeDelta = new Vector2(16f, 16f);
            Image hpGlowImg = hpGlowObj.GetComponent<Image>();
            hpGlowImg.color = new Color(1f, 0.2f, 0.2f, 0f);

            // 2. Speedometer (Top Left below HP)
            GameObject spdGroup = new GameObject("Speed_Group", typeof(RectTransform));
            spdGroup.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform spdRt = spdGroup.GetComponent<RectTransform>();
            spdRt.anchorMin = new Vector2(0f, 1f);
            spdRt.anchorMax = new Vector2(0f, 1f);
            spdRt.pivot = new Vector2(0f, 1f);
            spdRt.anchoredPosition = new Vector2(40f, -95f);
            spdRt.sizeDelta = new Vector2(340f, 45f);

            TextMeshProUGUI speedText = CreateTMPText(spdGroup.transform, "SpeedText", "0 KM/H", new Vector2(220f, 40f), 28f, new Color(1f, 0.85f, 0.2f), TextAlignmentOptions.Left);
            speedText.rectTransform.anchoredPosition = new Vector2(110f, -22f);

            GameObject gaugeObj = new GameObject("SpeedGauge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gaugeObj.transform.SetParent(spdGroup.transform, false);
            RectTransform gRt = gaugeObj.GetComponent<RectTransform>();
            gRt.anchoredPosition = new Vector2(280f, -22f);
            gRt.sizeDelta = new Vector2(90f, 16f);
            Image gaugeFill = gaugeObj.GetComponent<Image>();
            gaugeFill.color = new Color(0.2f, 0.8f, 1f, 0.85f);

            // 3. Position Badge & Lap Counter (Top Right)
            GameObject rankGroup = new GameObject("Rank_Group", typeof(RectTransform));
            rankGroup.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform rgRt = rankGroup.GetComponent<RectTransform>();
            rgRt.anchorMin = new Vector2(1f, 1f);
            rgRt.anchorMax = new Vector2(1f, 1f);
            rgRt.pivot = new Vector2(1f, 1f);
            rgRt.anchoredPosition = new Vector2(-40f, -40f);
            rgRt.sizeDelta = new Vector2(280f, 75f);

            GameObject badgeBgObj = new GameObject("BadgeBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            badgeBgObj.transform.SetParent(rankGroup.transform, false);
            RectTransform bbgRt = badgeBgObj.GetComponent<RectTransform>();
            bbgRt.anchoredPosition = new Vector2(-60f, -38f);
            bbgRt.sizeDelta = new Vector2(100f, 65f);
            Image badgeBg = badgeBgObj.GetComponent<Image>();
            badgeBg.color = new Color(0.95f, 0.75f, 0.1f, 0.9f);

            TextMeshProUGUI rankText = CreateTMPText(badgeBgObj.transform, "RankBadgeText", "1ST", new Vector2(100f, 65f), 34f, new Color(0.1f, 0.12f, 0.18f), TextAlignmentOptions.Center);

            TextMeshProUGUI lapText = CreateTMPText(rankGroup.transform, "LapCounterText", "VÒNG 1 / 3", new Vector2(160f, 40f), 22f, new Color(0.3f, 0.9f, 1f), TextAlignmentOptions.Right);
            lapText.rectTransform.anchoredPosition = new Vector2(-195f, -38f);

            // 4. Item Weapon Slot (Bottom Left)
            GameObject itemGroup = new GameObject("ItemSlot_Group", typeof(RectTransform), typeof(CanvasGroup));
            itemGroup.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform itRt = itemGroup.GetComponent<RectTransform>();
            itRt.anchorMin = new Vector2(0f, 0f);
            itRt.anchorMax = new Vector2(0f, 0f);
            itRt.pivot = new Vector2(0f, 0f);
            itRt.anchoredPosition = new Vector2(40f, 40f);
            itRt.sizeDelta = new Vector2(140f, 140f);
            CanvasGroup itemCg = itemGroup.GetComponent<CanvasGroup>();

            GameObject itemBoxBg = new GameObject("ItemBoxBg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            itemBoxBg.transform.SetParent(itemGroup.transform, false);
            RectTransform ibRt = itemBoxBg.GetComponent<RectTransform>();
            ibRt.sizeDelta = new Vector2(120f, 120f);
            ibRt.anchoredPosition = new Vector2(70f, 70f);
            Image ibImg = itemBoxBg.GetComponent<Image>();
            ibImg.color = new Color(0.1f, 0.14f, 0.22f, 0.85f);

            GameObject iconObj = new GameObject("ItemIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.transform.SetParent(itemBoxBg.transform, false);
            RectTransform icRt = iconObj.GetComponent<RectTransform>();
            icRt.sizeDelta = new Vector2(80f, 80f);
            Image iconImg = iconObj.GetComponent<Image>();
            Sprite rocketSpr = LoadSpriteSafe($"{SPRITES_DIR}/Rocket_Missile.png");
            Sprite oilSpr = LoadSpriteSafe($"{SPRITES_DIR}/Oil_Slick.png");
            Sprite nitroSpr = LoadSpriteSafe($"{SPRITES_DIR}/Nitro_Flame.png") ?? rocketSpr;
            iconImg.sprite = rocketSpr;

            TextMeshProUGUI itemInst = CreateTMPText(itemGroup.transform, "ItemInstruction", "SPACE: DÙNG", new Vector2(140f, 30f), 15f, Color.yellow);
            itemInst.rectTransform.anchoredPosition = new Vector2(70f, -5f);

            // 5. Center Big Announcement
            GameObject announceObj = new GameObject("AnnouncementPanel", typeof(RectTransform));
            announceObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform anRt = announceObj.GetComponent<RectTransform>();
            anRt.sizeDelta = new Vector2(600f, 150f);
            anRt.anchoredPosition = new Vector2(0f, 150f);
            TextMeshProUGUI announceTxt = CreateTMPText(announceObj.transform, "AnnouncementText", "3", new Vector2(600f, 150f), 80f, new Color(1f, 0.85f, 0.1f));
            announceObj.SetActive(false);

            // 6. Kill Feed Container (Top Right below rank)
            GameObject kfObj = new GameObject("KillFeedContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
            kfObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform kfRt = kfObj.GetComponent<RectTransform>();
            kfRt.anchorMin = new Vector2(1f, 1f);
            kfRt.anchorMax = new Vector2(1f, 1f);
            kfRt.pivot = new Vector2(1f, 1f);
            kfRt.anchoredPosition = new Vector2(-40f, -135f);
            kfRt.sizeDelta = new Vector2(360f, 220f);
            VerticalLayoutGroup kfVlg = kfObj.GetComponent<VerticalLayoutGroup>();
            kfVlg.childAlignment = TextAnchor.UpperRight;
            kfVlg.childControlWidth = false;
            kfVlg.childControlHeight = false;
            kfVlg.spacing = 8f;

            // 7. PostRace Results Panel
            GameObject resultsObj = new GameObject("PostRaceResultsPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            resultsObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform resRt = resultsObj.GetComponent<RectTransform>();
            resRt.sizeDelta = new Vector2(920f, 640f);
            resRt.anchoredPosition = Vector2.zero;
            Image resImg = resultsObj.GetComponent<Image>();
            resImg.color = new Color(0.06f, 0.08f, 0.14f, 0.96f);

            CreateUIText(resultsObj.transform, "ResultsTitle", "KẾT QUẢ CHẶNG ĐUA (FINAL RESULTS)", new Vector2(0, 270), new Vector2(850, 45), 28, new Color(1f, 0.85f, 0.2f));

            GameObject rowsContainer = new GameObject("RowsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
            rowsContainer.transform.SetParent(resultsObj.transform, false);
            RectTransform rowsRt = rowsContainer.GetComponent<RectTransform>();
            rowsRt.anchoredPosition = new Vector2(0, 30);
            rowsRt.sizeDelta = new Vector2(860, 420);
            VerticalLayoutGroup rVlg = rowsContainer.GetComponent<VerticalLayoutGroup>();
            rVlg.childControlWidth = true;
            rVlg.childControlHeight = false;
            rVlg.childForceExpandWidth = true;
            rVlg.spacing = 10;

            GameObject btnRematch = CreateUIButton(resultsObj.transform, "RematchBtn", "ĐUA LẠI (REMATCH)", new Vector2(-280, -255), new Vector2(250, 50), new Color(0.18f, 0.72f, 0.35f));
            GameObject btnChangeTrack = CreateUIButton(resultsObj.transform, "ChangeTrackBtn", "ĐỔI BẢN ĐỒ", new Vector2(0, -255), new Vector2(250, 50), new Color(0.55f, 0.28f, 0.75f));
            GameObject btnLobby = CreateUIButton(resultsObj.transform, "BackToLobbyBtn", "VỀ SẢNH CHỜ", new Vector2(280, -255), new Vector2(250, 50), new Color(0.75f, 0.22f, 0.22f));

            resultsObj.SetActive(false);

            // Wire PlayerHUDController
            if (hud != null)
            {
                SerializedObject hudSo = new SerializedObject(hud);
                hudSo.FindProperty("hpSlider").objectReferenceValue = hpSlider;
                hudSo.FindProperty("hpFillImage").objectReferenceValue = hpFillImg;
                hudSo.FindProperty("hpText").objectReferenceValue = hpText;
                hudSo.FindProperty("hpWarningGlow").objectReferenceValue = hpGlowImg;
                hudSo.FindProperty("speedKmhText").objectReferenceValue = speedText;
                hudSo.FindProperty("speedGaugeFill").objectReferenceValue = gaugeFill;
                hudSo.FindProperty("rankBadgeText").objectReferenceValue = rankText;
                hudSo.FindProperty("rankBadgeBackground").objectReferenceValue = badgeBg;
                hudSo.FindProperty("lapCounterText").objectReferenceValue = lapText;
                hudSo.FindProperty("itemIconImage").objectReferenceValue = iconImg;
                hudSo.FindProperty("itemSlotCanvasGroup").objectReferenceValue = itemCg;
                hudSo.FindProperty("itemInstructionText").objectReferenceValue = itemInst;
                hudSo.FindProperty("rocketIcon").objectReferenceValue = rocketSpr;
                hudSo.FindProperty("oilSlickIcon").objectReferenceValue = oilSpr;
                hudSo.FindProperty("nitroIcon").objectReferenceValue = nitroSpr;
                hudSo.FindProperty("announcementPanel").objectReferenceValue = announceObj;
                hudSo.FindProperty("announcementText").objectReferenceValue = announceTxt;
                hudSo.FindProperty("killFeedContainer").objectReferenceValue = kfObj.transform;
                if (killFeedPrefab != null)
                {
                    hudSo.FindProperty("killFeedItemPrefab").objectReferenceValue = killFeedPrefab;
                }
                hudSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Wire PostRaceUI
            if (postRace != null)
            {
                SerializedObject prSo = new SerializedObject(postRace);
                prSo.FindProperty("resultsPanel").objectReferenceValue = resultsObj;
                prSo.FindProperty("rowsContainer").objectReferenceValue = rowsContainer.transform;
                if (rowPrefab != null)
                {
                    prSo.FindProperty("rowPrefab").objectReferenceValue = rowPrefab;
                }
                prSo.FindProperty("rematchButton").objectReferenceValue = btnRematch.GetComponent<Button>();
                prSo.FindProperty("changeTrackButton").objectReferenceValue = btnChangeTrack.GetComponent<Button>();
                prSo.FindProperty("backToLobbyButton").objectReferenceValue = btnLobby.GetComponent<Button>();
                prSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        #endregion
    }
}
