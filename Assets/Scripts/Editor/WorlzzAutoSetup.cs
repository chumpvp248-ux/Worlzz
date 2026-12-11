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
            if (!SessionState.GetBool("WorlzzAutoSetupV15", false) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.SetBool("WorlzzAutoSetupV15", true);
                BuildEverythingAndSaveScenes();
            }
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
                GrandPrixTrackBuilder.GenerateProceduralGrandPrixSprites();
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
                SetupTrack02Scene(itemBoxPrefab, cratePrefab, postRaceRowPrefab, killFeedPrefab);
                Debug.Log("[WorlzzAutoSetup] 5/5: Thiết lập hoàn tất Track02_Industrial!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi thiết lập Track02_Industrial: {ex}");
            }

            try
            {
                GrandPrixTrackBuilder.BuildGrandPrixScene();
                Debug.Log("[WorlzzAutoSetup] 6/6: Thiết lập hoàn tất Track03_GrandPrix (Grand Prix Circuit)!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[WorlzzAutoSetup] Lỗi thiết lập Track03_GrandPrix: {ex}");
            }

            try
            {
                EditorBuildSettingsScene[] buildScenes = new EditorBuildSettingsScene[]
                {
                    new EditorBuildSettingsScene($"{SCENES_DIR}/MainMenu_Scene.unity", true),
                    new EditorBuildSettingsScene($"{SCENES_DIR}/Track01_CityCircuit.unity", true),
                    new EditorBuildSettingsScene($"{SCENES_DIR}/Track02_Industrial.unity", true),
                    new EditorBuildSettingsScene($"{SCENES_DIR}/Track03_GrandPrix.unity", true)
                };
                EditorBuildSettings.scenes = buildScenes;
                Debug.Log("[WorlzzAutoSetup] Đã đăng ký 4 Scenes vào Build Settings thành công!");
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
            if (!Directory.Exists("Assets/Resources/UI")) Directory.CreateDirectory("Assets/Resources/UI");
        }

        #region 1. Procedural Sprite Generation
        private static void GenerateAllProceduralSprites()
        {
            GenerateModernUISprites();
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

            CreateProceduralTexture($"{SPRITES_DIR}/Track_Asphalt.png", 128, 128, (x, y) =>
            {
                int hash = ((x * 37 + y * 91) ^ (x * y * 13)) & 255;
                float noise = (hash / 255f - 0.5f) * 0.04f;
                return new Color(0.19f + noise, 0.21f + noise, 0.24f + noise, 1f);
            }, FilterMode.Bilinear, TextureWrapMode.Repeat);

            CreateProceduralTexture($"{SPRITES_DIR}/Track_Curb.png", 64, 16, (x, y) =>
            {
                if (y == 0 || y == 15) return new Color(0.12f, 0.13f, 0.16f, 1f);
                bool isRed = (x / 16) % 2 == 0;
                return isRed ? new Color(0.9f, 0.15f, 0.15f, 1f) : new Color(0.95f, 0.95f, 0.95f, 1f);
            }, FilterMode.Point, TextureWrapMode.Repeat);

            // Nền quảng trường bê tông đô thị cho Track01_CityCircuit (128x128 Tiled)
            CreateProceduralTexture($"{SPRITES_DIR}/Track_CityPlaza.png", 128, 128, (x, y) =>
            {
                bool isSeam = (x % 32 == 0) || (y % 32 == 0);
                int tileId = (x / 32) + (y / 32) * 3;
                int hash = ((x * 41 + y * 83) ^ (tileId * 19)) & 255;
                float grain = (hash / 255f - 0.5f) * 0.03f;
                float tileTone = ((tileId % 2) == 0 ? 0.26f : 0.28f) + grain;
                if (isSeam) tileTone -= 0.055f;
                return new Color(tileTone * 0.94f, tileTone * 0.98f, tileTone * 1.08f, 1f);
            }, FilterMode.Bilinear, TextureWrapMode.Repeat);

            // Nền bê tông nhà máy công nghiệp cho Track02_Industrial (128x128 Tiled)
            CreateProceduralTexture($"{SPRITES_DIR}/Track_IndustrialConcrete.png", 128, 128, (x, y) =>
            {
                bool isJoint = (x % 64 < 2) || (y % 64 < 2);
                int hash = ((x * 59 + y * 97) ^ (x * y * 7)) & 255;
                float grain = (hash / 255f - 0.5f) * 0.045f;
                float wear = Mathf.Sin(x * 0.08f) * Mathf.Cos(y * 0.07f) * 0.025f;
                float val = 0.27f + grain + wear;
                if (isJoint) val -= 0.07f;
                return new Color(Mathf.Clamp01(val * 1.04f), Mathf.Clamp01(val * 0.96f), Mathf.Clamp01(val * 0.84f), 1f);
            }, FilterMode.Bilinear, TextureWrapMode.Repeat);

            // Gờ curb xanh-trắng đường phố đô thị (64x16)
            CreateProceduralTexture($"{SPRITES_DIR}/Track_UrbanCurb.png", 64, 16, (x, y) =>
            {
                if (y == 0 || y == 15) return new Color(0.11f, 0.14f, 0.20f, 1f);
                bool isBlue = (x / 16) % 2 == 0;
                Color c = isBlue ? new Color(0.14f, 0.48f, 0.92f, 1f) : new Color(0.93f, 0.95f, 0.98f, 1f);
                if (y <= 2) c *= 0.85f;
                c.a = 1f;
                return c;
            }, FilterMode.Point, TextureWrapMode.Repeat);

            // Gờ curb đen-vàng cảnh báo khu công nghiệp (64x16)
            CreateProceduralTexture($"{SPRITES_DIR}/Track_HazardCurb.png", 64, 16, (x, y) =>
            {
                if (y == 0 || y == 15) return new Color(0.10f, 0.09f, 0.08f, 1f);
                bool isYellow = (((x + y) / 16) % 2) == 0;
                Color c = isYellow ? new Color(0.95f, 0.72f, 0.10f, 1f) : new Color(0.18f, 0.17f, 0.16f, 1f);
                c.a = 1f;
                return c;
            }, FilterMode.Point, TextureWrapMode.Repeat);

            // Đường ray xe lửa cắt ngang (64x32 Tiled ngang trục X)
            CreateProceduralTexture($"{SPRITES_DIR}/Track_RailTrack.png", 64, 32, (x, y) =>
            {
                // Hai thanh ray thép song song
                if ((y >= 7 && y <= 9) || (y >= 22 && y <= 24))
                {
                    bool highlight = (y == 8 || y == 23);
                    return highlight ? new Color(0.78f, 0.81f, 0.85f, 1f) : new Color(0.32f, 0.34f, 0.38f, 1f);
                }
                // Tà vẹt gỗ / bê tông dọc trục Y
                bool isSleeper = (x % 16) >= 3 && (x % 16) <= 8;
                if (isSleeper && y >= 2 && y <= 29)
                {
                    return new Color(0.28f, 0.21f, 0.15f, 0.96f);
                }
                // Đá dăm đường ray bán trong suốt để hòa nền Asphalt
                int gravelHash = ((x * 23 + y * 57) ^ (x * y * 11)) & 15;
                if (y >= 3 && y <= 28 && gravelHash < 4)
                    return new Color(0.35f, 0.33f, 0.30f, 0.45f);
                return Color.clear;
            }, FilterMode.Point, TextureWrapMode.Repeat);

            // Mái tòa nhà cao tầng hiện đại từ trên xuống cho CityCircuit (128x128)
            CreateProceduralTexture($"{SPRITES_DIR}/Track_CityTower.png", 128, 128, (x, y) =>
            {
                if (x < 3 || x >= 125 || y < 3 || y >= 125)
                    return new Color(0.10f, 0.14f, 0.20f, 1f);
                // Viền kính mặt tiền
                if (x < 12 || x >= 116 || y < 12 || y >= 116)
                {
                    bool pane = ((x / 8) + (y / 8)) % 2 == 0;
                    return pane ? new Color(0.18f, 0.42f, 0.64f, 1f) : new Color(0.24f, 0.52f, 0.76f, 1f);
                }
                // Gờ mái bê tông sáng
                if (x < 17 || x >= 111 || y < 17 || y >= 111)
                    return new Color(0.62f, 0.66f, 0.72f, 1f);
                // Bãi đáp trực thăng 'H' ở chính giữa mái
                float dx = x - 64f;
                float dy = y - 64f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist >= 22f && dist <= 25f) return new Color(0.95f, 0.78f, 0.18f, 1f);
                bool inH = (Mathf.Abs(dx) >= 8f && Mathf.Abs(dx) <= 13f && Mathf.Abs(dy) <= 14f) ||
                           (Mathf.Abs(dx) <= 10f && Mathf.Abs(dy) <= 3f);
                if (dist < 22f && inH) return new Color(0.94f, 0.96f, 0.98f, 1f);
                // Cụm điều hòa mái góc trên phải
                if (x >= 84 && x <= 102 && y >= 84 && y <= 102)
                    return ((x + y) % 4 == 0) ? new Color(0.26f, 0.30f, 0.35f, 1f) : new Color(0.46f, 0.50f, 0.56f, 1f);
                return new Color(0.32f, 0.36f, 0.42f, 1f);
            }, FilterMode.Point, TextureWrapMode.Clamp);

            // Mái nhà xưởng công nghiệp cho Track02_Industrial (128x64)
            CreateProceduralTexture($"{SPRITES_DIR}/Track_IndustrialWarehouse.png", 128, 64, (x, y) =>
            {
                if (x < 3 || x >= 125 || y < 3 || y >= 61)
                    return new Color(0.14f, 0.13f, 0.12f, 1f);
                if (y <= 7 || y >= 57)
                {
                    bool stripe = ((x + y) / 8) % 2 == 0;
                    return stripe ? new Color(0.88f, 0.64f, 0.10f, 1f) : new Color(0.20f, 0.19f, 0.18f, 1f);
                }
                // Cửa sổ kính mái nhà xưởng
                if ((x % 32 >= 8 && x % 32 <= 22) && (y >= 16 && y <= 24))
                    return new Color(0.32f, 0.52f, 0.62f, 1f);
                // Quạt thông gió công nghiệp
                float d1 = Vector2.Distance(new Vector2(x, y), new Vector2(32f, 40f));
                float d2 = Vector2.Distance(new Vector2(x, y), new Vector2(96f, 40f));
                if ((d1 >= 6f && d1 <= 9f) || (d2 >= 6f && d2 <= 9f))
                    return new Color(0.20f, 0.22f, 0.24f, 1f);
                if (d1 < 6f || d2 < 6f)
                    return new Color(0.45f, 0.42f, 0.38f, 1f);
                // Tôn lợp sóng dọc
                bool rib = (x % 4) == 0;
                return rib ? new Color(0.32f, 0.30f, 0.28f, 1f) : new Color(0.40f, 0.38f, 0.35f, 1f);
            }, FilterMode.Point, TextureWrapMode.Clamp);
        }

        private static void CreateProceduralTexture(
            string path,
            int width,
            int height,
            Func<int, int, Color> colorFunc,
            FilterMode filterMode = FilterMode.Bilinear,
            TextureWrapMode wrapMode = TextureWrapMode.Clamp)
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
                importer.filterMode = filterMode;
                importer.wrapMode = wrapMode;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void GenerateModernUISprites()
        {
            const string uiDir = "Assets/Resources/UI";
            if (!Directory.Exists(uiDir)) Directory.CreateDirectory(uiDir);

            SaveModernUISpriteAsset($"{uiDir}/UI_GlassCard.png", ModernUITheme.GenerateRoundedTexture(64, 14f, true), new Vector4(16, 16, 16, 16), TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_GlassBorder.png", ModernUITheme.GenerateRoundedBorderTexture(64, 14f, 2.2f), new Vector4(16, 16, 16, 16), TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_Pill.png", ModernUITheme.GenerateRoundedTexture(64, 28f, true), new Vector4(30, 30, 30, 30), TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_PillBorder.png", ModernUITheme.GenerateRoundedBorderTexture(64, 28f, 2.0f), new Vector4(30, 30, 30, 30), TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_Circle.png", ModernUITheme.GenerateCircleTexture(64), Vector4.zero, TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_SoftGlow.png", ModernUITheme.GenerateSoftGlowTexture(128), Vector4.zero, TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_TopHighlight.png", ModernUITheme.GenerateTopHighlightTexture(64, 14f), new Vector4(16, 16, 16, 16), TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_Checkmark.png", ModernUITheme.GenerateCheckmarkTexture(48), Vector4.zero, TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_CloseX.png", ModernUITheme.GenerateCloseXTexture(48), Vector4.zero, TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_ChevronDown.png", ModernUITheme.GenerateChevronDownTexture(48), Vector4.zero, TextureWrapMode.Clamp);
            SaveModernUISpriteAsset($"{uiDir}/UI_GridTile.png", ModernUITheme.GenerateGridTileTexture(64), Vector4.zero, TextureWrapMode.Repeat);
        }

        private static void SaveModernUISpriteAsset(string path, Texture2D tex, Vector4 border, TextureWrapMode wrapMode)
        {
            if (tex == null) return;
            byte[] bytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            File.WriteAllBytes(path, bytes);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = border;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = wrapMode;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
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
            go.transform.localScale = new Vector3(2.4f, 2.4f, 1f);

            Sprite[] allRedSprites = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OfType<Sprite>(AssetDatabase.LoadAllAssetsAtPath("Assets/MiniPixelPack2/Cars/Player_red.png")));
            Sprite sprite = System.Linq.Enumerable.FirstOrDefault(allRedSprites, s => s.name.EndsWith("_Up")) 
                ?? AssetDatabase.LoadAssetAtPath<Sprite>("Assets/MiniPixelPack2/Cars/Player_red.png") 
                ?? LoadSpriteSafe($"{SPRITES_DIR}/Cars_SpriteSheet.png");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 5;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.72f, 0.82f);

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

            CarExhaustVFX exhaustComp = go.AddComponent<CarExhaustVFX>();
            SerializedObject exhaustSo = new SerializedObject(exhaustComp);
            SerializedProperty exhOffsetProp = exhaustSo.FindProperty("exhaustOffset");
            if (exhOffsetProp != null) exhOffsetProp.vector3Value = new Vector3(0f, -0.38f, 0f);
            exhaustSo.ApplyModifiedPropertiesWithoutUndo();

            go.AddComponent<CollisionSparksVFX>();
            go.AddComponent<CarEngineAudio>();

            CarVisuals visualsComp = go.AddComponent<CarVisuals>();
            SerializedObject visualsSo = new SerializedObject(visualsComp);
            SerializedProperty carScaleProp = visualsSo.FindProperty("carScale");
            if (carScaleProp != null) carScaleProp.floatValue = 2.4f;
            visualsSo.ApplyModifiedPropertiesWithoutUndo();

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
            cam.backgroundColor = new Color(0.02f, 0.032f, 0.07f, 1f);
            camObj.AddComponent<AudioListener>();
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
            netManagerObj.AddComponent<Worlzz.Progression.ProgressionManager>();
            netManagerObj.AddComponent<Worlzz.Network.Online.OnlineRelayManager>();
            netManagerObj.AddComponent<Worlzz.GameModes.ChampionshipManager>();
            netManagerObj.AddComponent<Worlzz.GameModes.TimeTrialManager>();
            netManagerObj.AddComponent<Worlzz.GameModes.BattleArenaManager>();

            // 5. Showroom Transform Reference (giữ Showcase_Car ẩn phía sau Showroom UI Card để tương thích & xoay xe trong Card)
            GameObject showroom = new GameObject("Showroom_Display");
            GameObject carShow = new GameObject("Showcase_Car");
            carShow.transform.SetParent(showroom.transform);
            carShow.transform.position = new Vector3(4.5f, 0.2f, 2f);
            carShow.transform.localScale = new Vector3(3.2f, 3.2f, 1f);
            SpriteRenderer carSr = carShow.AddComponent<SpriteRenderer>();
            Sprite redCarSpr = Worlzz.Sprites.SpriteDatabase.GetCarSprite(0) ?? LoadSpriteSafe($"{SPRITES_DIR}/Car_Chassis.png");
            carSr.sprite = redCarSpr;
            carSr.color = new Color(1f, 1f, 1f, 0f); // Hero UI Card sẽ vẽ sắc nét ở mọi tỷ lệ khung hình
            carSr.sortingOrder = -50;

            // 6. Giao diện Neo-Arcade Glass uGUI Canvas cho Main Menu
            GameObject canvasObj = new GameObject("MainMenu_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasObj.AddComponent<GraphicRaycaster>();
            MainMenuUI menuUI = canvasObj.AddComponent<MainMenuUI>();
            GarageUI garageUI = canvasObj.AddComponent<GarageUI>();
            GameModeSelectUI modeSelectUI = canvasObj.AddComponent<GameModeSelectUI>();
            ProfileAndLeaderboardUI profileUI = canvasObj.AddComponent<ProfileAndLeaderboardUI>();
            TMP_FontAsset font = ModernUITheme.ResolveFont(canvasObj.transform);

            // 6a. Nền không gian Cyber-Motorsport có Grid & Ambient Spotlight Glow
            GameObject bgLayer = new GameObject("MenuBackdropGroup", typeof(RectTransform));
            bgLayer.transform.SetParent(canvasObj.transform, false);
            RectTransform bglRt = bgLayer.GetComponent<RectTransform>();
            bglRt.anchorMin = Vector2.zero;
            bglRt.anchorMax = Vector2.one;
            bglRt.offsetMin = Vector2.zero;
            bglRt.offsetMax = Vector2.zero;

            GameObject gridObj = new GameObject("CyberGrid", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gridObj.transform.SetParent(bgLayer.transform, false);
            RectTransform gridRt = gridObj.GetComponent<RectTransform>();
            gridRt.anchorMin = Vector2.zero;
            gridRt.anchorMax = Vector2.one;
            gridRt.offsetMin = Vector2.zero;
            gridRt.offsetMax = Vector2.zero;
            Image gridImg = gridObj.GetComponent<Image>();
            gridImg.sprite = ModernUITheme.GridTileSprite;
            gridImg.type = Image.Type.Tiled;
            gridImg.color = new Color(0.2f, 0.72f, 1f, 0.25f);
            gridImg.raycastTarget = false;

            Image glowRight = CreateUIImage(bgLayer.transform, "GlowRight", new Vector2(390, 20), new Vector2(980, 980), new Color(0.08f, 0.65f, 1f, 0.16f), ModernUITheme.SoftGlowSprite);
            glowRight.raycastTarget = false;
            Image glowLeft = CreateUIImage(bgLayer.transform, "GlowLeft", new Vector2(-560, 290), new Vector2(820, 620), new Color(1f, 0.68f, 0.12f, 0.09f), ModernUITheme.SoftGlowSprite);
            glowLeft.raycastTarget = false;

            // 6b. Top Header: Brand Title & Top-Right Economy Pill
            ModernUITheme.CreateTMP(canvasObj.transform, "GameTitle", "<color=#FFFFFF>WORLZZ</color> <color=#FFCE2E>RACING 2D</color>",
                new Vector2(-505, 435), new Vector2(720, 74), 56, Color.white, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateTMP(canvasObj.transform, "GameSubtitle", "<color=#1EDBFF>TURBO COMBAT EDITION</color>  •  8-PLAYER MULTIPLAYER",
                new Vector2(-505, 382), new Vector2(720, 32), 17, ModernUITheme.AccentCyan, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateAccentDivider(canvasObj.transform, "TitleAccentLine", new Vector2(-695, 358), new Vector2(340, 4), new Color(0.12f, 0.86f, 1f, 0.85f));

            // Top-right Profile & Economy Pill (Coins + Level)
            GameObject btnProfile = ModernUITheme.CreateModernButton(canvasObj.transform, "ProfileBtn",
                "HỒ SƠ & KỶ LỤC", new Vector2(275, 430), new Vector2(210, 52),
                ModernUITheme.AccentPurple, font, 14f, false, true).gameObject;

            GameObject topEcoPill = new GameObject("MenuEconomyPill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            topEcoPill.transform.SetParent(canvasObj.transform, false);
            RectTransform ecoRt = topEcoPill.GetComponent<RectTransform>();
            ecoRt.anchoredPosition = new Vector2(615, 430);
            ecoRt.sizeDelta = new Vector2(440, 56);
            ModernUITheme.ApplyGlassCard(topEcoPill, ModernUITheme.GlassCardBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.55f), true, false);
            TextMeshProUGUI menuCoinsTxt = ModernUITheme.CreateTMP(topEcoPill.transform, "MenuCoinsText", "1,500 COINS", new Vector2(-85, 0), new Vector2(210, 40), 18, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateAccentDivider(topEcoPill.transform, "EcoSep", new Vector2(40, 0), new Vector2(2, 26), ModernUITheme.BorderSubtle);
            TextMeshProUGUI menuLevelTxt = ModernUITheme.CreateTMP(topEcoPill.transform, "MenuLevelText", "CẤP ĐỘ 1", new Vector2(130, 0), new Vector2(140, 40), 17, ModernUITheme.AccentCyan, font, TextAlignmentOptions.MidlineRight);

            // 6c. Panel các nút bấm chức năng chính (Bên trái - Structured Dark Glass Navigation Dock)
            GameObject buttonsPanel = new GameObject("ButtonsPanel", typeof(RectTransform));
            buttonsPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform bpRt = buttonsPanel.GetComponent<RectTransform>();
            bpRt.anchoredPosition = new Vector2(-545, -18);
            bpRt.sizeDelta = new Vector2(640, 620);

            GameObject btnQuick = ModernUITheme.CreateModernButton(buttonsPanel.transform, "QuickRaceBtn",
                "ĐUA NHANH VỚI BOT (QUICK RACE)", new Vector2(0, 232), new Vector2(600, 84),
                ModernUITheme.AccentEmerald, font, 20f, true, false,
                "Khởi hành ngay trên đường đua • 8 tay đua tốc độ cao", true).gameObject;

            GameObject btnMode = ModernUITheme.CreateModernButton(buttonsPanel.transform, "ModeSelectBtn",
                "CHẾ ĐỘ THI ĐẤU & GIẢI CÚP (MODES)", new Vector2(0, 134), new Vector2(600, 78),
                ModernUITheme.AccentOrange, font, 18f, false, false,
                "Grand Prix Cups • Đua Tính Giờ • Đấu Trường Sinh Tử", true).gameObject;

            GameObject btnHost = ModernUITheme.CreateModernButton(buttonsPanel.transform, "HostBtn",
                "TẠO PHÒNG ĐẤU", new Vector2(-152, 42), new Vector2(294, 72),
                ModernUITheme.AccentEmerald, font, 17f, false, false,
                "Mã Join Code & Wi-Fi", true).gameObject;

            GameObject btnJoin = ModernUITheme.CreateModernButton(buttonsPanel.transform, "JoinBtn",
                "NHẬP MÃ PHÒNG", new Vector2(152, 42), new Vector2(294, 72),
                ModernUITheme.AccentCyan, font, 17f, false, false,
                "Internet & LAN 8 người", true).gameObject;

            GameObject btnGarage = ModernUITheme.CreateModernButton(buttonsPanel.transform, "GarageBtn",
                "XƯỞNG ĐỘ XE & NÂNG CẤP (GARAGE)", new Vector2(0, -48), new Vector2(600, 74),
                ModernUITheme.AccentGold, font, 18f, false, false,
                "Mở khóa 9 mẫu xe • Độ Động cơ, Turbo, Tay lái, Giáp", true).gameObject;

            GameObject btnTrack = ModernUITheme.CreateModernButton(buttonsPanel.transform, "TrackBtn",
                "BẢN ĐỒ: GRAND PRIX (1/10)", new Vector2(-98, -134), new Vector2(402, 62),
                ModernUITheme.AccentPurple, font, 15f, false, false, null, true).gameObject;

            GameObject btnBot = ModernUITheme.CreateModernButton(buttonsPanel.transform, "BotToggleBtn",
                "AI BOTS: BẬT", new Vector2(204, -134), new Vector2(190, 62),
                ModernUITheme.AccentCyan, font, 15f, false, false).gameObject;

            GameObject btnSettings = ModernUITheme.CreateModernButton(buttonsPanel.transform, "SettingsBtn",
                "CÀI ĐẶT (SETTINGS)", new Vector2(-152, -214), new Vector2(294, 54),
                new Color(0.45f, 0.58f, 0.78f), font, 16f, false, false).gameObject;

            GameObject btnQuit = ModernUITheme.CreateModernButton(buttonsPanel.transform, "QuitBtn",
                "THOÁT GAME", new Vector2(152, -214), new Vector2(294, 54),
                ModernUITheme.AccentCoral, font, 16f, false, false).gameObject;

            // 6d. Right Hero Showroom Stage Card
            GameObject showroomPanel = new GameObject("ShowroomCarPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            showroomPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform spRt = showroomPanel.GetComponent<RectTransform>();
            spRt.anchoredPosition = new Vector2(365, -24);
            spRt.sizeDelta = new Vector2(780, 690);
            ModernUITheme.ApplyGlassCard(showroomPanel, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.45f), false, true);

            // Top badge row inside Showroom Card
            ModernUITheme.CreatePillBadge(showroomPanel.transform, "ShowroomBadge", "SHOWROOM XE ĐUA", new Vector2(-240, 298), new Vector2(210, 32),
                ModernUITheme.AccentCyan, ModernUITheme.AccentCyan, font, out _, 13f);
            ModernUITheme.CreatePillBadge(showroomPanel.transform, "CarClassBadge", "DÒNG: SUPERCAR", new Vector2(225, 298), new Vector2(240, 32),
                ModernUITheme.AccentGold, ModernUITheme.AccentGold, font, out TextMeshProUGUI scClassText, 13f);

            // Spotlight Stage container
            GameObject stageBox = new GameObject("ShowroomStageBox", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            stageBox.transform.SetParent(showroomPanel.transform, false);
            RectTransform sbRt = stageBox.GetComponent<RectTransform>();
            sbRt.anchoredPosition = new Vector2(0, 128);
            sbRt.sizeDelta = new Vector2(700, 270);
            ModernUITheme.ApplyGlassCard(stageBox, new Color(0.03f, 0.05f, 0.11f, 0.92f), ModernUITheme.BorderSubtle, false, false);

            Image spotGlow = CreateUIImage(stageBox.transform, "StageSpotlight", Vector2.zero, new Vector2(340, 250), new Color(0.12f, 0.86f, 1f, 0.25f), ModernUITheme.SoftGlowSprite);
            spotGlow.raycastTarget = false;
            Image padRing = CreateUIImage(stageBox.transform, "StagePadRing", new Vector2(0, -14), new Vector2(230, 92), new Color(0.12f, 0.86f, 1f, 0.22f), ModernUITheme.PillSprite);
            padRing.raycastTarget = false;

            Image scCarPreview = CreateUIImage(stageBox.transform, "ShowroomCarPreview", new Vector2(0, 8), new Vector2(180, 180), Color.white, redCarSpr);
            scCarPreview.raycastTarget = false;

            // Corner Driver Avatar Portrait Card
            GameObject drvCard = new GameObject("ShowroomDriverBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            drvCard.transform.SetParent(stageBox.transform, false);
            RectTransform dcRt = drvCard.GetComponent<RectTransform>();
            dcRt.anchoredPosition = new Vector2(-265, 68);
            dcRt.sizeDelta = new Vector2(126, 98);
            ModernUITheme.ApplyGlassCard(drvCard, ModernUITheme.GlassCardBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.45f), false, false);
            Sprite firstAvatar = Worlzz.Sprites.SpriteDatabase.GetAvatarSprite(0, Worlzz.Sprites.DriverMood.Idle);
            Image scDriverImg = CreateUIImage(drvCard.transform, "ShowroomDriverAvatar", new Vector2(0, 10), new Vector2(56, 56), Color.white, firstAvatar);
            scDriverImg.raycastTarget = false;
            ModernUITheme.CreateTMP(drvCard.transform, "DriverLabel", "TÀI XẾ", new Vector2(0, -30), new Vector2(114, 22), 11, ModernUITheme.AccentGold, font);

            GameObject btnPrevCar = ModernUITheme.CreateModernButton(stageBox.transform, "PrevCarBtn", "<", new Vector2(-285, -18), new Vector2(58, 58), ModernUITheme.AccentCyan, font, 24f, false, true).gameObject;
            GameObject btnNextCar = ModernUITheme.CreateModernButton(stageBox.transform, "NextCarBtn", ">", new Vector2(285, -18), new Vector2(58, 58), ModernUITheme.AccentCyan, font, 24f, false, true).gameObject;

            TextMeshProUGUI scIndexTxt = ModernUITheme.CreateTMP(stageBox.transform, "CarIndexBadge", "XE 1 / 9", new Vector2(265, 92), new Vector2(120, 26), 13, ModernUITheme.TextSecondary, font);

            // Car Name & Driver subtitle
            TextMeshProUGUI scName = ModernUITheme.CreateTMP(showroomPanel.transform, "CarNameText", "RED TURBO", new Vector2(0, -38), new Vector2(680, 44), 32, ModernUITheme.AccentGold, font);
            TextMeshProUGUI scDriver = ModernUITheme.CreateTMP(showroomPanel.transform, "DriverNameText", "Tài xế: Lemon", new Vector2(0, -76), new Vector2(680, 28), 16, ModernUITheme.AccentCyan, font, TextAlignmentOptions.Center, FontStyles.Normal);

            // 4 Spec Progress Bars Card
            GameObject specsCard = new GameObject("ShowroomSpecsCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            specsCard.transform.SetParent(showroomPanel.transform, false);
            RectTransform scSpecRt = specsCard.GetComponent<RectTransform>();
            scSpecRt.anchoredPosition = new Vector2(0, -214);
            scSpecRt.sizeDelta = new Vector2(700, 196);
            ModernUITheme.ApplyGlassCard(specsCard, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);

            CreateShowroomStatBarRow(specsCard.transform, "StatSpeed", "TỐC ĐỘ TỐI ĐA", 62f, ModernUITheme.AccentCyan, font);
            CreateShowroomStatBarRow(specsCard.transform, "StatAccel", "GIA TỐC & N2O", 20f, ModernUITheme.AccentOrange, font);
            CreateShowroomStatBarRow(specsCard.transform, "StatHandling", "KHẢ NĂNG VÀO CUA", -22f, ModernUITheme.AccentEmerald, font);
            CreateShowroomStatBarRow(specsCard.transform, "StatArmor", "ĐỘ BỀN & GIÁP", -64f, ModernUITheme.AccentGold, font);

            // 6e. Bottom Info Glass Card (tạo trước các Modal để luôn nằm phía sau ScrimBackdrop)
            GameObject infoPanel = new GameObject("InfoPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            infoPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform ipRt = infoPanel.GetComponent<RectTransform>();
            ipRt.anchoredPosition = new Vector2(-545, -354);
            ipRt.sizeDelta = new Vector2(600, 86);
            ModernUITheme.ApplyGlassCard(infoPanel, ModernUITheme.GlassCardBg, ModernUITheme.BorderSubtle, false, false);

            TextMeshProUGUI trackText = ModernUITheme.CreateTMP(infoPanel.transform, "TrackTitleText", "BẢN ĐỒ 1/10: GRAND PRIX SPEEDWAY", new Vector2(0, 17), new Vector2(560, 32), 17, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI statusText = ModernUITheme.CreateTMP(infoPanel.transform, "StatusText", "SẴN SÀNG! CHỌN CHẾ ĐỘ ĐỂ BẮT ĐẦU ĐUA.", new Vector2(0, -17), new Vector2(560, 28), 14, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);

            // 7. Join Room Modal (Nhập mã Join Code / Wi-Fi)
            GameObject joinRoomModal = new GameObject("JoinRoomPanel", typeof(RectTransform));
            joinRoomModal.transform.SetParent(canvasObj.transform, false);
            RectTransform jmRt = joinRoomModal.GetComponent<RectTransform>();
            jmRt.anchoredPosition = Vector2.zero;
            jmRt.sizeDelta = new Vector2(880, 580);
            ModernUITheme.CreateFullScreenScrim(joinRoomModal.transform, "ScrimBackdrop", 0.90f).GetComponent<RectTransform>().sizeDelta = new Vector2(5000, 5000);
            GameObject joinFrame = new GameObject("DialogFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            joinFrame.transform.SetParent(joinRoomModal.transform, false);
            RectTransform jfRt = joinFrame.GetComponent<RectTransform>();
            jfRt.anchorMin = Vector2.zero; jfRt.anchorMax = Vector2.one; jfRt.offsetMin = Vector2.zero; jfRt.offsetMax = Vector2.zero;
            ModernUITheme.ApplyGlassCard(joinFrame, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.55f), false, true);

            ModernUITheme.CreateTMP(joinRoomModal.transform, "JoinTitle", "THAM GIA PHÒNG ĐUA (INTERNET & WI-FI)", new Vector2(-30, 240), new Vector2(760, 44), 24, ModernUITheme.AccentCyan, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateAccentDivider(joinRoomModal.transform, "JoinDiv", new Vector2(0, 210), new Vector2(800, 2), ModernUITheme.BorderSubtle);
            ModernUITheme.CreateTMP(joinRoomModal.transform, "JoinSec1", "CÁCH 1: NHẬP MÃ PHÒNG HOẶC IP:PORT", new Vector2(-40, 175), new Vector2(720, 30), 17, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateTMP(joinRoomModal.transform, "JoinSec1Sub", "Nhập mã WZ-8G4P-2AK7M hoặc IP trực tiếp (ví dụ: 192.168.1.5:7777):", new Vector2(-40, 145), new Vector2(740, 24), 14, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);

            TMP_InputField joinInput = ModernUITheme.CreateModernInputField(joinRoomModal.transform, "JoinCodeInputField", "NHẬP MÃ WZ-XXXX-XXXXX HOẶC IP:PORT...", new Vector2(-135, 92), new Vector2(450, 52), font);
            GameObject btnPaste = ModernUITheme.CreateModernButton(joinRoomModal.transform, "PasteCodeBtn", "DÁN MÃ", new Vector2(155, 92), new Vector2(115, 52), ModernUITheme.AccentCyan, font, 15f).gameObject;
            GameObject btnEnter = ModernUITheme.CreateModernButton(joinRoomModal.transform, "EnterCodeBtn", "VÀO ĐUA", new Vector2(295, 92), new Vector2(140, 52), ModernUITheme.AccentEmerald, font, 16f, true).gameObject;
            TextMeshProUGUI joinErr = ModernUITheme.CreateTMP(joinRoomModal.transform, "JoinCodeErrorText", string.Empty, new Vector2(0, 44), new Vector2(780, 28), 14, ModernUITheme.AccentCoral, font);

            GameObject wifiCard = new GameObject("WifiDiscoveryBox", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            wifiCard.transform.SetParent(joinRoomModal.transform, false);
            RectTransform wcRt = wifiCard.GetComponent<RectTransform>();
            wcRt.anchoredPosition = new Vector2(0, -68);
            wcRt.sizeDelta = new Vector2(800, 150);
            ModernUITheme.ApplyGlassCard(wifiCard, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);

            ModernUITheme.CreateTMP(joinRoomModal.transform, "JoinSec2", "CÁCH 2: TÌM PHÒNG TỰ ĐỘNG TRÊN CÙNG MẠNG WI-FI / LAN", new Vector2(-40, -18), new Vector2(720, 30), 17, ModernUITheme.TextPrimary, font, TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI wifiStatus = ModernUITheme.CreateTMP(joinRoomModal.transform, "WifiStatusText", "Đang quét phòng tự động trên mạng Wi-Fi...", new Vector2(0, -76), new Vector2(740, 62), 15, ModernUITheme.TextSecondary, font, TextAlignmentOptions.Center, FontStyles.Normal);

            GameObject btnRefreshWifi = ModernUITheme.CreateModernButton(joinRoomModal.transform, "RefreshWifiBtn", "QUÉT LẠI WI-FI", new Vector2(-150, -222), new Vector2(260, 50), ModernUITheme.AccentGold, font, 16f).gameObject;
            GameObject btnCloseJoin = ModernUITheme.CreateModernButton(joinRoomModal.transform, "CloseJoinBtn", "ĐÓNG / QUAY LẠI", new Vector2(150, -222), new Vector2(260, 50), ModernUITheme.AccentCoral, font, 16f).gameObject;

            joinRoomModal.SetActive(false);

            // 8. Lobby Panel (uGUI Modal 8 người chơi hoàn chỉnh + Scrim Backdrop)
            GameObject lobbyModal = new GameObject("LobbyPanel", typeof(RectTransform));
            lobbyModal.transform.SetParent(canvasObj.transform, false);
            RectTransform lmRt = lobbyModal.GetComponent<RectTransform>();
            lmRt.anchoredPosition = Vector2.zero;
            lmRt.sizeDelta = new Vector2(1380, 780);
            ModernUITheme.CreateFullScreenScrim(lobbyModal.transform, "ScrimBackdrop", 0.92f).GetComponent<RectTransform>().sizeDelta = new Vector2(5000, 5000);
            GameObject lobbyFrame = new GameObject("DialogFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            lobbyFrame.transform.SetParent(lobbyModal.transform, false);
            RectTransform lfRt = lobbyFrame.GetComponent<RectTransform>();
            lfRt.anchorMin = Vector2.zero; lfRt.anchorMax = Vector2.one; lfRt.offsetMin = Vector2.zero; lfRt.offsetMax = Vector2.zero;
            ModernUITheme.ApplyGlassCard(lobbyFrame, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.55f), false, true);

            ModernUITheme.CreateTMP(lobbyModal.transform, "LobbyTitle", "PHÒNG CHỜ THI ĐẤU  •  8 TAY ĐUA MULTIPLAYER", new Vector2(-240, 345), new Vector2(820, 42), 24, ModernUITheme.AccentCyan, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreatePillBadge(lobbyModal.transform, "LobbyCountBadge", "1 / 8 TAY ĐUA", new Vector2(510, 345), new Vector2(210, 36),
                ModernUITheme.AccentCyan, ModernUITheme.AccentCyan, font, out TextMeshProUGUI lobbyCount, 15f);
            lobbyCount.gameObject.name = "LobbyPlayerCount";

            // Top Control Strip inside Lobby
            GameObject lobbyTopBar = new GameObject("LobbyControlStrip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            lobbyTopBar.transform.SetParent(lobbyModal.transform, false);
            RectTransform ltbRt = lobbyTopBar.GetComponent<RectTransform>();
            ltbRt.anchoredPosition = new Vector2(0, 276);
            ltbRt.sizeDelta = new Vector2(1290, 76);
            ModernUITheme.ApplyGlassCard(lobbyTopBar, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);

            TextMeshProUGUI lobbyCode = ModernUITheme.CreateTMP(lobbyModal.transform, "LobbyRoomCode", "MÃ PHÒNG: WZ-XXXX-XXXXX", new Vector2(-418, 293), new Vector2(435, 28), 18, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            GameObject btnCopy = ModernUITheme.CreateModernButton(lobbyModal.transform, "LobbyCopyCodeBtn", "SAO CHÉP", new Vector2(-130, 276), new Vector2(124, 42), ModernUITheme.AccentCyan, font, 14f, false, true).gameObject;

            TextMeshProUGUI lobbyTrack = ModernUITheme.CreateTMP(lobbyModal.transform, "LobbyTrackTitle", "Đường đua: Grand Prix Speedway", new Vector2(-418, 259), new Vector2(435, 24), 14, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
            GameObject btnLobbyTrack = ModernUITheme.CreateModernButton(lobbyModal.transform, "LobbyTrackBtn", "ĐỔI BẢN ĐỒ", new Vector2(45, 276), new Vector2(170, 42), ModernUITheme.AccentPurple, font, 14f, false, true).gameObject;

            TextMeshProUGUI lobbyBots = ModernUITheme.CreateTMP(lobbyModal.transform, "LobbyBotsTitle", "AI Bots: BẬT (Đủ 8 xe)", new Vector2(298, 276), new Vector2(280, 32), 15, ModernUITheme.AccentCyan, font, TextAlignmentOptions.MidlineLeft);
            GameObject btnLobbyBots = ModernUITheme.CreateModernButton(lobbyModal.transform, "LobbyBotsBtn", "AI BOTS: BẬT", new Vector2(540, 276), new Vector2(170, 42), ModernUITheme.AccentCyan, font, 14f, false, true).gameObject;

            // Grid 8 Player Slots (2 hàng x 4 cột)
            float[] colX = new float[] { -486f, -162f, 162f, 486f };
            float[] rowY = new float[] { 105f, -112f };

            GameObject[] slotCards = new GameObject[8];
            TextMeshProUGUI[] slotTitles = new TextMeshProUGUI[8];
            TextMeshProUGUI[] slotBadges = new TextMeshProUGUI[8];
            Image[] slotCarImgs = new Image[8];
            TextMeshProUGUI[] slotCarNames = new TextMeshProUGUI[8];
            TextMeshProUGUI[] slotDriverNames = new TextMeshProUGUI[8];
            GameObject[] slotWaitingGroups = new GameObject[8];
            GameObject[] slotControlGroups = new GameObject[8];
            Button[] slotPrevBtns = new Button[8];
            Button[] slotNextBtns = new Button[8];

            for (int i = 0; i < 8; i++)
            {
                int r = i / 4;
                int c = i % 4;
                Vector2 cardPos = new Vector2(colX[c], rowY[r]);

                GameObject slotObj = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                slotObj.transform.SetParent(lobbyModal.transform, false);
                RectTransform sRt = slotObj.GetComponent<RectTransform>();
                sRt.anchoredPosition = cardPos;
                sRt.sizeDelta = new Vector2(304, 198);
                ModernUITheme.ApplyGlassCard(slotObj,
                    (i == 0) ? new Color(0.09f, 0.16f, 0.28f, 0.96f) : ModernUITheme.GlassCardBg,
                    (i == 0) ? new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.72f) : ModernUITheme.BorderSubtle,
                    false, true);
                slotCards[i] = slotObj;

                string defaultTitle = (i == 0) ? "[HOST] CHỦ PHÒNG [BẠN]" : $"TAY ĐUA #{i + 1}";
                Color titleColor = (i == 0) ? ModernUITheme.AccentGold : ModernUITheme.AccentCyan;
                TextMeshProUGUI sTitle = ModernUITheme.CreateTMP(slotObj.transform, "SlotTitle", defaultTitle, new Vector2(0, 74), new Vector2(280, 26), 15, titleColor, font);
                slotTitles[i] = sTitle;

                string defaultBadge = (i == 0) ? "SẴN SÀNG" : "CHỜ NGƯỜI CHƠI";
                Color badgeColor = (i == 0) ? ModernUITheme.AccentEmerald : ModernUITheme.TextMuted;
                TextMeshProUGUI sBadge = ModernUITheme.CreateTMP(slotObj.transform, "SlotReadyBadge", defaultBadge, new Vector2(0, 50), new Vector2(280, 22), 13, badgeColor, font);
                slotBadges[i] = sBadge;

                Image sImg = CreateUIImage(slotObj.transform, "SlotCarImage", new Vector2(0, 6), new Vector2(96, 56), Color.white, redCarSpr);
                if (i > 0) sImg.gameObject.SetActive(false);
                slotCarImgs[i] = sImg;

                TextMeshProUGUI sCar = ModernUITheme.CreateTMP(slotObj.transform, "SlotCarName", "RED TURBO", new Vector2(0, -32), new Vector2(280, 22), 15, ModernUITheme.AccentGold, font);
                if (i > 0) sCar.gameObject.SetActive(false);
                slotCarNames[i] = sCar;

                TextMeshProUGUI sDriver = ModernUITheme.CreateTMP(slotObj.transform, "SlotDriverName", "Tài xế: Lemon", new Vector2(0, -52), new Vector2(280, 20), 13, ModernUITheme.TextSecondary, font, TextAlignmentOptions.Center, FontStyles.Normal);
                if (i > 0) sDriver.gameObject.SetActive(false);
                slotDriverNames[i] = sDriver;

                // Waiting group when empty
                GameObject waitGrp = new GameObject("SlotWaitingGroup", typeof(RectTransform));
                waitGrp.transform.SetParent(slotObj.transform, false);
                RectTransform wgRt = waitGrp.GetComponent<RectTransform>();
                wgRt.anchoredPosition = new Vector2(0, -14);
                wgRt.sizeDelta = new Vector2(280, 50);
                ModernUITheme.CreateTMP(waitGrp.transform, "WaitText", "Đang chờ người chơi...", Vector2.zero, new Vector2(280, 40), 13, ModernUITheme.TextMuted, font, TextAlignmentOptions.Center, FontStyles.Normal);
                waitGrp.SetActive(i > 0);
                slotWaitingGroups[i] = waitGrp;

                // Controls group for switching car
                GameObject ctrlGrp = new GameObject("SlotControlsGroup", typeof(RectTransform));
                ctrlGrp.transform.SetParent(slotObj.transform, false);
                RectTransform cgRt = ctrlGrp.GetComponent<RectTransform>();
                cgRt.anchoredPosition = new Vector2(0, -76);
                cgRt.sizeDelta = new Vector2(280, 28);

                GameObject btnPrev = ModernUITheme.CreateModernButton(ctrlGrp.transform, "SlotPrevBtn", "< ĐỔI XE", new Vector2(-68, 0), new Vector2(104, 28), ModernUITheme.AccentCyan, font, 12f, false, true).gameObject;
                GameObject btnNext = ModernUITheme.CreateModernButton(ctrlGrp.transform, "SlotNextBtn", "ĐỔI XE >", new Vector2(68, 0), new Vector2(104, 28), ModernUITheme.AccentCyan, font, 12f, false, true).gameObject;
                ctrlGrp.SetActive(i == 0);
                slotControlGroups[i] = ctrlGrp;
                slotPrevBtns[i] = btnPrev.GetComponent<Button>();
                slotNextBtns[i] = btnNext.GetComponent<Button>();
            }

            // Footer bar in Lobby (Y = -310)
            GameObject btnDisband = ModernUITheme.CreateModernButton(lobbyModal.transform, "DisbandRoomBtn", "GIẢI TÁN PHÒNG", new Vector2(-490, -310), new Vector2(230, 52), ModernUITheme.AccentCoral, font, 15f).gameObject;
            GameObject btnLeave = ModernUITheme.CreateModernButton(lobbyModal.transform, "LeaveRoomBtn", "RỜI PHÒNG", new Vector2(-490, -310), new Vector2(230, 52), ModernUITheme.AccentCoral, font, 15f).gameObject;
            btnLeave.SetActive(false);

            GameObject btnMyPrev = ModernUITheme.CreateModernButton(lobbyModal.transform, "LobbyMyPrevCarBtn", "<", new Vector2(-145, -310), new Vector2(48, 46), ModernUITheme.AccentCyan, font, 20f, false, true).gameObject;
            TextMeshProUGUI myCarTxt = ModernUITheme.CreateTMP(lobbyModal.transform, "LobbyMyCarText", "RED TURBO", new Vector2(0, -310), new Vector2(220, 44), 18, ModernUITheme.AccentGold, font);
            GameObject btnMyNext = ModernUITheme.CreateModernButton(lobbyModal.transform, "LobbyMyNextCarBtn", ">", new Vector2(145, -310), new Vector2(48, 46), ModernUITheme.AccentCyan, font, 20f, false, true).gameObject;

            GameObject btnStartMatch = ModernUITheme.CreateModernButton(lobbyModal.transform, "StartMatchBtn", "BẮT ĐẦU VỚI AI BOTS", new Vector2(455, -310), new Vector2(360, 54), ModernUITheme.AccentEmerald, font, 16f, true).gameObject;
            GameObject btnClientReady = ModernUITheme.CreateModernButton(lobbyModal.transform, "ClientReadyBtn", "BẤM ĐỂ SẴN SÀNG", new Vector2(455, -310), new Vector2(340, 54), ModernUITheme.AccentEmerald, font, 16f, true).gameObject;
            btnClientReady.SetActive(false);

            TextMeshProUGUI clientHint = ModernUITheme.CreateTMP(lobbyModal.transform, "ClientStatusHint", "Đang đợi Chủ phòng bắt đầu...", new Vector2(455, -352), new Vector2(360, 22), 13, ModernUITheme.AccentGold, font);
            clientHint.gameObject.SetActive(false);

            lobbyModal.SetActive(false);

            // Gán Serialized Properties cho MainMenuUI
            SerializedObject uiSo = new SerializedObject(menuUI);
            uiSo.FindProperty("mainButtonsPanel").objectReferenceValue = buttonsPanel;
            uiSo.FindProperty("showroomCarPanel").objectReferenceValue = showroomPanel;
            SafeSetObjectRef(uiSo, "infoPanel", infoPanel);
            uiSo.FindProperty("joinRoomPanel").objectReferenceValue = joinRoomModal;
            uiSo.FindProperty("lobbyPanel").objectReferenceValue = lobbyModal;

            uiSo.FindProperty("hostButton").objectReferenceValue = btnHost.GetComponent<Button>();
            uiSo.FindProperty("joinButton").objectReferenceValue = btnJoin.GetComponent<Button>();
            uiSo.FindProperty("quickRaceButton").objectReferenceValue = btnQuick.GetComponent<Button>();
            SafeSetObjectRef(uiSo, "modeSelectButton", btnMode.GetComponent<Button>());
            SafeSetObjectRef(uiSo, "garageButton", btnGarage.GetComponent<Button>());
            uiSo.FindProperty("trackButton").objectReferenceValue = btnTrack.GetComponent<Button>();
            uiSo.FindProperty("botToggleButton").objectReferenceValue = btnBot.GetComponent<Button>();
            uiSo.FindProperty("settingsButton").objectReferenceValue = btnSettings.GetComponent<Button>();
            SafeSetObjectRef(uiSo, "profileButton", btnProfile.GetComponent<Button>());
            uiSo.FindProperty("quitButton").objectReferenceValue = btnQuit.GetComponent<Button>();

            uiSo.FindProperty("prevCarButton").objectReferenceValue = btnPrevCar.GetComponent<Button>();
            uiSo.FindProperty("nextCarButton").objectReferenceValue = btnNextCar.GetComponent<Button>();
            uiSo.FindProperty("showroomCarNameText").objectReferenceValue = scName;
            uiSo.FindProperty("showroomDriverNameText").objectReferenceValue = scDriver;
            SafeSetObjectRef(uiSo, "showroomCarImage", scCarPreview);
            SafeSetObjectRef(uiSo, "showroomDriverAvatarImage", scDriverImg);
            SafeSetObjectRef(uiSo, "showroomClassBadgeText", scClassText);
            SafeSetObjectRef(uiSo, "showroomIndexText", scIndexTxt);
            SafeSetObjectRef(uiSo, "menuCoinsText", menuCoinsTxt);
            SafeSetObjectRef(uiSo, "menuLevelText", menuLevelTxt);

            uiSo.FindProperty("joinCodeInputField").objectReferenceValue = joinInput;
            uiSo.FindProperty("pasteCodeButton").objectReferenceValue = btnPaste.GetComponent<Button>();
            uiSo.FindProperty("enterCodeButton").objectReferenceValue = btnEnter.GetComponent<Button>();
            uiSo.FindProperty("closeJoinButton").objectReferenceValue = btnCloseJoin.GetComponent<Button>();
            uiSo.FindProperty("refreshWifiButton").objectReferenceValue = btnRefreshWifi.GetComponent<Button>();
            uiSo.FindProperty("joinCodeErrorText").objectReferenceValue = joinErr;
            uiSo.FindProperty("wifiStatusText").objectReferenceValue = wifiStatus;

            uiSo.FindProperty("lobbyRoomCodeText").objectReferenceValue = lobbyCode;
            uiSo.FindProperty("lobbyCopyCodeButton").objectReferenceValue = btnCopy.GetComponent<Button>();
            uiSo.FindProperty("lobbyPlayerCountText").objectReferenceValue = lobbyCount;
            uiSo.FindProperty("lobbyTrackTitleText").objectReferenceValue = lobbyTrack;
            uiSo.FindProperty("lobbyTrackButton").objectReferenceValue = btnLobbyTrack.GetComponent<Button>();
            uiSo.FindProperty("lobbyBotsTitleText").objectReferenceValue = lobbyBots;
            uiSo.FindProperty("lobbyBotsButton").objectReferenceValue = btnLobbyBots.GetComponent<Button>();

            // 8 Player Slots mapping
            SerializedProperty slotsProp = uiSo.FindProperty("lobbySlots");
            if (slotsProp != null)
            {
                slotsProp.arraySize = 8;
                for (int i = 0; i < 8; i++)
                {
                    SerializedProperty elem = slotsProp.GetArrayElementAtIndex(i);
                    elem.FindPropertyRelative("slotRoot").objectReferenceValue = slotCards[i];
                    elem.FindPropertyRelative("slotBackground").objectReferenceValue = slotCards[i].GetComponent<Image>();
                    elem.FindPropertyRelative("titleText").objectReferenceValue = slotTitles[i];
                    elem.FindPropertyRelative("readyBadgeText").objectReferenceValue = slotBadges[i];
                    elem.FindPropertyRelative("carImage").objectReferenceValue = slotCarImgs[i];
                    elem.FindPropertyRelative("carNameText").objectReferenceValue = slotCarNames[i];
                    elem.FindPropertyRelative("driverNameText").objectReferenceValue = slotDriverNames[i];
                    elem.FindPropertyRelative("waitingGroup").objectReferenceValue = slotWaitingGroups[i];
                    elem.FindPropertyRelative("localControlsGroup").objectReferenceValue = slotControlGroups[i];
                    elem.FindPropertyRelative("prevCarButton").objectReferenceValue = slotPrevBtns[i];
                    elem.FindPropertyRelative("nextCarButton").objectReferenceValue = slotNextBtns[i];
                }
            }

            uiSo.FindProperty("lobbyMyPrevCarButton").objectReferenceValue = btnMyPrev.GetComponent<Button>();
            uiSo.FindProperty("lobbyMyNextCarButton").objectReferenceValue = btnMyNext.GetComponent<Button>();
            uiSo.FindProperty("lobbyMyCarText").objectReferenceValue = myCarTxt;

            // Legacy bindings (Slot 0 and Slot 1)
            uiSo.FindProperty("hostCardTitleText").objectReferenceValue = slotTitles[0];
            uiSo.FindProperty("hostReadyBadgeText").objectReferenceValue = slotBadges[0];
            uiSo.FindProperty("hostCarImage").objectReferenceValue = slotCarImgs[0];
            uiSo.FindProperty("hostCarNameText").objectReferenceValue = slotCarNames[0];
            uiSo.FindProperty("hostDriverNameText").objectReferenceValue = slotDriverNames[0];
            uiSo.FindProperty("hostPrevCarButton").objectReferenceValue = slotPrevBtns[0];
            uiSo.FindProperty("hostNextCarButton").objectReferenceValue = slotNextBtns[0];

            uiSo.FindProperty("clientCardTitleText").objectReferenceValue = slotTitles[1];
            uiSo.FindProperty("clientReadyBadgeText").objectReferenceValue = slotBadges[1];
            uiSo.FindProperty("clientCarImage").objectReferenceValue = slotCarImgs[1];
            uiSo.FindProperty("clientCarNameText").objectReferenceValue = slotCarNames[1];
            uiSo.FindProperty("clientDriverNameText").objectReferenceValue = slotDriverNames[1];
            uiSo.FindProperty("clientPrevCarButton").objectReferenceValue = slotPrevBtns[1];
            uiSo.FindProperty("clientNextCarButton").objectReferenceValue = slotNextBtns[1];
            uiSo.FindProperty("clientWaitingGroup").objectReferenceValue = slotWaitingGroups[1];

            uiSo.FindProperty("disbandRoomButton").objectReferenceValue = btnDisband.GetComponent<Button>();
            uiSo.FindProperty("leaveRoomButton").objectReferenceValue = btnLeave.GetComponent<Button>();
            uiSo.FindProperty("startMatchButton").objectReferenceValue = btnStartMatch.GetComponent<Button>();
            uiSo.FindProperty("clientReadyButton").objectReferenceValue = btnClientReady.GetComponent<Button>();
            uiSo.FindProperty("clientStatusHintText").objectReferenceValue = clientHint;

            uiSo.FindProperty("trackTitleText").objectReferenceValue = trackText;
            uiSo.FindProperty("statusText").objectReferenceValue = statusText;
            uiSo.FindProperty("showroomCarTransform").objectReferenceValue = carShow.transform;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            SettingsMenuUI settingsUI = netManagerObj.GetComponent<SettingsMenuUI>();
            CreateSettingsPanelUI(canvasObj.transform, settingsUI);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WorlzzAutoSetup] Đã thiết lập xong MainMenu_Scene.unity hoàn chỉnh với Neo-Arcade Glass UI!");
        }

        private static void CreateShowroomStatBarRow(Transform parent, string name, string label, float y, Color barColor, TMP_FontAsset font)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(0, y);
            rt.sizeDelta = new Vector2(650, 32);

            ModernUITheme.CreateTMP(row.transform, "StatLabel", label, new Vector2(-215, 0), new Vector2(195, 28), 14, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft);

            GameObject track = new GameObject("Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            track.transform.SetParent(row.transform, false);
            RectTransform trt = track.GetComponent<RectTransform>();
            trt.anchoredPosition = new Vector2(70, 0);
            trt.sizeDelta = new Vector2(360, 14);
            Image trackImg = track.GetComponent<Image>();
            trackImg.sprite = ModernUITheme.PillSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = new Color(0.05f, 0.08f, 0.16f, 0.96f);

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform frt = fill.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0.85f, 1f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            Image fillImg = fill.GetComponent<Image>();
            fillImg.sprite = ModernUITheme.PillSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = barColor;

            ModernUITheme.CreateTMP(row.transform, "StatValue", "85%", new Vector2(288, 0), new Vector2(64, 28), 15, barColor, font, TextAlignmentOptions.MidlineRight);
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
            raceMgrObj.AddComponent<TrackEnvironmentManager>();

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

            // 6. Track Waypoints (16 points in closed circuit - smoothed S-chicane & clean corners)
            GameObject waypointsRoot = new GameObject("TrackWaypoints");
            TrackWaypoints waypointsComp = waypointsRoot.AddComponent<TrackWaypoints>();
            Vector3[] wpCoords = new Vector3[]
            {
                new Vector3(0f, 5f, 0f),       // WP 00: Vạch xuất phát / Đích (0, 5)
                new Vector3(0f, 52f, 0f),      // WP 01: Cuối đại lộ xuất phát
                new Vector3(16f, 86f, 0f),     // WP 02: Vào góc cua Bắc
                new Vector3(46f, 105f, 0f),    // WP 03: Đỉnh góc cua Bắc
                new Vector3(86f, 105f, 0f),    // WP 04: Đoạn thẳng phía Bắc
                new Vector3(116f, 85f, 0f),    // WP 05: Thoát cua Đông Bắc
                new Vector3(130f, 50f, 0f),    // WP 06: Đại lộ phía Đông
                new Vector3(130f, 0f, 0f),     // WP 07: Giữa đại lộ phía Đông
                new Vector3(114f, -42f, 0f),   // WP 08: Vào cua Đông Nam
                new Vector3(78f, -65f, 0f),    // WP 09: Đoạn thẳng phía Nam
                new Vector3(38f, -65f, 0f),    // WP 10: Đoạn thẳng phía Nam
                new Vector3(10f, -52f, 0f),    // WP 11: Vào chữ S Tây Nam
                new Vector3(-16f, -50f, 0f),   // WP 12: Đỉnh ngoài chữ S
                new Vector3(-24f, -32f, 0f),   // WP 13: Đỉnh lượn hướng thẳng về lưới xuất phát
                new Vector3(0f, -22f, 0f),     // WP 14: Nhập thẳng hoàn hảo vào đường xuất phát
                new Vector3(0f, -10f, 0f)      // WP 15: Qua lưới xuất phát hướng về vạch đích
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

            Vector3[] smoothSpline = GrandPrixTrackBuilder.GenerateSmoothCatmullRomLoop(wpCoords, 8);

            // 7. Track Checkpoints (10 checkpoints xoay chuẩn vuông góc mặt đường trên toàn vòng đua)
            GameObject cpRoot = new GameObject("TrackCheckpoints");
            Sprite bannerSprite = LoadSpriteSafe($"{SPRITES_DIR}/Checkpoint_Banner.png");
            CreateOrientedSplineCheckpoints(cpRoot.transform, smoothSpline, 10, bannerSprite);

            // 8. Đặt các Hộp quà ItemBox & Thùng gỗ Crate ngay trên làn đua hợp lí
            GameObject envRoot = new GameObject("TrackEnvironment");
            Vector3[] itemPositions = new Vector3[]
            {
                new Vector3(0f, 26f, 0f),
                new Vector3(66f, 105f, 0f),
                new Vector3(130f, 22f, 0f),
                new Vector3(58f, -65f, 0f)
            };
            foreach (var pos in itemPositions)
            {
                GameObject ib = PrefabUtility.InstantiatePrefab(itemBoxPrefab) as GameObject;
                ib.transform.SetParent(envRoot.transform);
                ib.transform.position = pos;
            }

            Vector3[] cratePositions = new Vector3[]
            {
                new Vector3(-2.8f, 44f, 0f),
                new Vector3(98f, 99f, 0f),
                new Vector3(127.5f, -18f, 0f),
                new Vector3(18f, -57f, 0f)
            };
            foreach (var pos in cratePositions)
            {
                GameObject cr = PrefabUtility.InstantiatePrefab(cratePrefab) as GameObject;
                cr.transform.SetParent(envRoot.transform);
                cr.transform.position = pos;
            }

            // 9. Công viên trung tâm thành phố (OffRoadZone có thảm cỏ trực quan thay cho vùng trống ngoài tường)
            CreateCityParkOffRoadPatch(envRoot.transform, "OffRoad_CityPark_North", new Vector3(66f, 76f, 0f), new Vector2(28f, 10f));
            CreateCityParkOffRoadPatch(envRoot.transform, "OffRoad_CityPark_East", new Vector3(96f, 14f, 0f), new Vector2(12f, 24f));

            // 10. Tường bao giới hạn đường đua (Boundary Colliders)
            CreateTrackBoundaries(envRoot.transform);

            // 11. Đồ họa mặt đường phố Đô Thị (Quảng trường bê tông, curb xanh-trắng, vạch tim vàng)
            CreateTrackRoadVisuals(envRoot.transform, smoothSpline, new Color(0.19f, 0.21f, 0.26f, 1f), new Color(0.18f, 0.56f, 0.94f, 1f), TrackVisualTheme.UrbanCity);

            // 11b. Công trình Đô Thị, Trạm dịch vụ, Đèn đường & Hàng rào an toàn
            BuildUrbanCityScenery(envRoot.transform, smoothSpline);

            // 12. Giao diện Gameplay HUD & Màn hình Kết quả PostRace
            CreateInGameHUDAndPostRaceCanvas(raceMgrObj, postRaceRowPrefab, killFeedPrefab);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[WorlzzAutoSetup] Đã thiết lập xong Track01_CityCircuit.unity!");
        }

        private static void SetupTrack02Scene(GameObject itemBoxPrefab, GameObject cratePrefab, GameObject postRaceRowPrefab, GameObject killFeedPrefab)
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
            raceMgrObj.AddComponent<TrackEnvironmentManager>();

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

            // 6. Track Waypoints (Industrial Complex - smoothed SW corner flow)
            GameObject waypointsRoot = new GameObject("TrackWaypoints");
            TrackWaypoints waypointsComp = waypointsRoot.AddComponent<TrackWaypoints>();
            Vector3[] wpCoords = new Vector3[]
            {
                new Vector3(0f, 5f, 0f),       // WP 00: Vạch xuất phát / Đích
                new Vector3(0f, 60f, 0f),      // WP 01: Đoạn thẳng chính qua đường tàu
                new Vector3(26f, 90f, 0f),     // WP 02: Vào góc cua nhà máy 1
                new Vector3(66f, 90f, 0f),     // WP 03: Đoạn thẳng Bắc
                new Vector3(100f, 64f, 0f),    // WP 04: Góc cua Đông Bắc
                new Vector3(100f, 18f, 0f),    // WP 05: Khu bồn hóa chất Đông
                new Vector3(70f, 0f, 0f),      // WP 06: Chữ S trung tâm
                new Vector3(85f, -36f, 0f),    // WP 07: Khu máy nghiền Đông Nam
                new Vector3(60f, -70f, 0f),    // WP 08: Đoạn thẳng Nam
                new Vector3(20f, -70f, 0f),    // WP 09: Đoạn thẳng Nam
                new Vector3(-12f, -58f, 0f),   // WP 10: Vào cua Tây Nam rộng mượt
                new Vector3(-24f, -34f, 0f),   // WP 11: Thoát cua Tây Nam
                new Vector3(0f, -22f, 0f),     // WP 12: Nhập thẳng vào đoạn xuất phát
                new Vector3(0f, -10f, 0f)      // WP 13: Qua lưới xe xuất phát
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

            Vector3[] smoothSpline = GrandPrixTrackBuilder.GenerateSmoothCatmullRomLoop(wpCoords, 8);

            // 7. Track Checkpoints (8 checkpoints xoay vuông góc chuẩn xác)
            GameObject cpRoot = new GameObject("TrackCheckpoints");
            Sprite bannerSprite = LoadSpriteSafe($"{SPRITES_DIR}/Checkpoint_Banner.png");
            CreateOrientedSplineCheckpoints(cpRoot.transform, smoothSpline, 8, bannerSprite);

            // 8. Cạm bẫy đặc trưng đường đua Công nghiệp:
            GameObject hazardRoot = new GameObject("IndustrialHazards");

            // A. Đường ray xe lửa cắt ngang (Y = 40) + Nền đường ray thực tế + Rào chắn & Đèn báo hiệu
            CreateIndustrialRailTrackVisual(hazardRoot.transform, 40f, -50f, 60f);

            GameObject trainCrossingObj = new GameObject("TrainCrossingHazard");
            trainCrossingObj.transform.SetParent(hazardRoot.transform);
            trainCrossingObj.transform.position = new Vector3(0f, 40f, 0f);
            trainCrossingObj.AddComponent<NetworkObject>();

            TrainCrossingHazard trainHazard = trainCrossingObj.AddComponent<TrainCrossingHazard>();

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
            trainStartPt.transform.position = new Vector3(-50f, 40f, 0f);

            GameObject trainEndPt = new GameObject("TrainEndPoint");
            trainEndPt.transform.SetParent(trainCrossingObj.transform);
            trainEndPt.transform.position = new Vector3(60f, 40f, 0f);

            SerializedObject trainSo = new SerializedObject(trainHazard);
            trainSo.FindProperty("trainObject").objectReferenceValue = trainBody.transform;
            trainSo.FindProperty("trainStartPoint").objectReferenceValue = trainStartPt.transform;
            trainSo.FindProperty("trainEndPoint").objectReferenceValue = trainEndPt.transform;
            trainSo.FindProperty("trainSpeed").floatValue = 38f;
            trainSo.FindProperty("trainInterval").floatValue = 16f;
            trainSo.ApplyModifiedPropertiesWithoutUndo();

            // B. 3 Vũng hóa chất độc hại (đặt lệch mép đường để xe né lách chiến thuật)
            Vector3[] puddleSpots = new Vector3[]
            {
                new Vector3(68f, -3f, 0f),
                new Vector3(102.5f, 36f, 0f),
                new Vector3(38f, -67.5f, 0f)
            };
            Sprite puddleSprite = LoadSpriteSafe($"{SPRITES_DIR}/Chemical_Puddle.png");
            for (int pIdx = 0; pIdx < puddleSpots.Length; pIdx++)
            {
                GameObject puddleObj = new GameObject($"ToxicChemicalPuddle_{pIdx + 1}");
                puddleObj.transform.SetParent(hazardRoot.transform);
                puddleObj.transform.position = puddleSpots[pIdx];
                SpriteRenderer puddleSr = puddleObj.AddComponent<SpriteRenderer>();
                puddleSr.sprite = puddleSprite;
                puddleSr.sortingOrder = 1;
                CircleCollider2D puddleCol = puddleObj.AddComponent<CircleCollider2D>();
                puddleCol.isTrigger = true;
                puddleCol.radius = 2.2f;
                puddleObj.AddComponent<ToxicChemicalPuddle>();
            }

            // C. 2 Máy nghiền tuần tra di động (MovingHazard)
            CreateMovingCrusher(hazardRoot.transform, "MovingCrusherHazard_East", new Vector3(76f, -26f, 0f), new Vector3(92f, -46f, 0f), 10f);
            CreateMovingCrusher(hazardRoot.transform, "MovingCrusherHazard_North", new Vector3(36f, 89f, 0f), new Vector3(58f, 89f, 0f), 9f);

            // D. Item Boxes & Thùng gỗ phá hủy
            Vector3[] itemPositions = new Vector3[]
            {
                new Vector3(0f, 24f, 0f),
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

            if (cratePrefab != null)
            {
                Vector3[] cratePositions = new Vector3[]
                {
                    new Vector3(2.8f, 52f, 0f),
                    new Vector3(84f, 78f, 0f),
                    new Vector3(82f, -18f, 0f),
                    new Vector3(-20f, -42f, 0f)
                };
                foreach (var pos in cratePositions)
                {
                    GameObject cr = PrefabUtility.InstantiatePrefab(cratePrefab) as GameObject;
                    cr.transform.SetParent(hazardRoot.transform);
                    cr.transform.position = pos;
                }
            }

            // E. Đồ họa mặt đường khu Công Nghiệp (Nền bê tông công nghiệp, curb đen-vàng cảnh báo)
            CreateTrackRoadVisuals(hazardRoot.transform, smoothSpline, new Color(0.18f, 0.16f, 0.14f, 1f), new Color(0.95f, 0.72f, 0.08f, 1f), TrackVisualTheme.IndustrialComplex);

            // Eb. Nhà xưởng công nghiệp, Thùng phuy, Rào chắn bê tông & Chóp nón cảnh báo (Hoàn toàn đồng nhất chủ đề)
            BuildIndustrialComplexScenery(hazardRoot.transform, smoothSpline);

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

        private static TextAlignmentOptions ConvertAnchorToTMP(TextAnchor anchor)
        {
            return anchor switch
            {
                TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
                TextAnchor.UpperCenter => TextAlignmentOptions.Top,
                TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
                TextAnchor.MiddleLeft => TextAlignmentOptions.MidlineLeft,
                TextAnchor.MiddleCenter => TextAlignmentOptions.Center,
                TextAnchor.MiddleRight => TextAlignmentOptions.MidlineRight,
                TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
                TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
                TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
                _ => TextAlignmentOptions.Center
            };
        }

        private static GameObject CreateUIButton(Transform parent, string name, string labelText, Vector2 pos, Vector2 size, Color btnColor)
        {
            return ModernUITheme.CreateModernButton(parent, name, labelText, pos, size, btnColor, ModernUITheme.ResolveFont(parent), 18f).gameObject;
        }

        private static TextMeshProUGUI CreateUIText(Transform parent, string name, string content, Vector2 pos, Vector2 size, int fontSize, Color col, TextAnchor align = TextAnchor.MiddleCenter)
        {
            return ModernUITheme.CreateTMP(parent, name, content, pos, size, fontSize, col, ModernUITheme.ResolveFont(parent), ConvertAnchorToTMP(align));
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
#pragma warning disable CS0618
                        AssetDatabase.ImportPackage(packages[0], false);
#pragma warning restore CS0618
                    }
                }
            }
        }
        private static GameObject CreatePostRaceRowPrefab()
        {
            string prefabPath = $"{PREFABS_DIR}/PostRaceRow.prefab";
            GameObject go = new GameObject("PostRaceRow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(880, 40);

            Image bgImg = go.GetComponent<Image>();
            bgImg.sprite = ModernUITheme.GlassCardSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.08f, 0.12f, 0.21f, 0.92f);

            HorizontalLayoutGroup hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            hlg.spacing = 16;
            hlg.padding = new RectOffset(24, 24, 4, 4);

            TMP_FontAsset font = ModernUITheme.ResolveFont(null);
            TextMeshProUGUI rankTxt = CreateTMPText(go.transform, "RankText", "1ST", new Vector2(95, 32), 19, ModernUITheme.AccentGold, TextAlignmentOptions.Left);
            if (font != null) rankTxt.font = font;
            TextMeshProUGUI nameTxt = CreateTMPText(go.transform, "PlayerNameText", "Player 1", new Vector2(360, 32), 17, Color.white, TextAlignmentOptions.Left);
            if (font != null) nameTxt.font = font;
            TextMeshProUGUI timeTxt = CreateTMPText(go.transform, "TotalTimeText", "01:23.45", new Vector2(180, 32), 16, ModernUITheme.AccentCyan, TextAlignmentOptions.Center);
            if (font != null) timeTxt.font = font;
            TextMeshProUGUI killsTxt = CreateTMPText(go.transform, "TakedownsText", "3 KILLS", new Vector2(130, 32), 16, new Color(1f, 0.45f, 0.48f), TextAlignmentOptions.Right);
            if (font != null) killsTxt.font = font;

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
            rt.sizeDelta = new Vector2(360, 38);

            ModernUITheme.ApplyGlassCard(go, new Color(0.06f, 0.09f, 0.16f, 0.88f), new Color(ModernUITheme.AccentCoral.r, ModernUITheme.AccentCoral.g, ModernUITheme.AccentCoral.b, 0.55f), true, false);

            TextMeshProUGUI tmp = CreateTMPText(go.transform, "MessageText", "P1 đã hạ gục P2", new Vector2(330, 32), 15, Color.white, TextAlignmentOptions.Right);
            TMP_FontAsset font = ModernUITheme.ResolveFont(null);
            if (font != null) tmp.font = font;
            RectTransform tmpRt = tmp.GetComponent<RectTransform>();
            tmpRt.anchorMin = Vector2.zero;
            tmpRt.anchorMax = Vector2.one;
            tmpRt.offsetMin = new Vector2(14f, 2f);
            tmpRt.offsetMax = new Vector2(-14f, -2f);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static float GetDistanceToPolyline(Vector3 pos, Vector3[] polyline)
        {
            if (polyline == null || polyline.Length == 0) return 999f;
            float minSqr = float.MaxValue;
            for (int i = 0; i < polyline.Length; i++)
            {
                float dx = polyline[i].x - pos.x;
                float dy = polyline[i].y - pos.y;
                float sqr = dx * dx + dy * dy;
                if (sqr < minSqr) minSqr = sqr;
            }
            return Mathf.Sqrt(minSqr);
        }

        private enum TrackVisualTheme
        {
            UrbanCity,
            IndustrialComplex
        }

        private static Vector3 GetClosestPointOnPolyline(Vector3 pos, Vector3[] polyline)
        {
            if (polyline == null || polyline.Length == 0) return pos;
            Vector3 best = polyline[0];
            float minSqr = float.MaxValue;
            for (int i = 0; i < polyline.Length; i++)
            {
                float dx = polyline[i].x - pos.x;
                float dy = polyline[i].y - pos.y;
                float sqr = dx * dx + dy * dy;
                if (sqr < minSqr)
                {
                    minSqr = sqr;
                    best = polyline[i];
                }
            }
            return best;
        }

        private static Vector3 ComputeSmoothedNormal(Vector3[] spline, int index)
        {
            int n = spline.Length;
            Vector3 tangentSum = Vector3.zero;
            for (int offset = 1; offset <= 2; offset++)
            {
                Vector3 pPrev = spline[(index - offset + n) % n];
                Vector3 pNext = spline[(index + offset) % n];
                tangentSum += (pNext - pPrev).normalized;
            }
            if (tangentSum.sqrMagnitude < 0.0001f) tangentSum = Vector3.right;
            Vector3 fwd = tangentSum.normalized;
            return new Vector3(-fwd.y, fwd.x, 0f);
        }

        private static void CreateOrientedSplineCheckpoints(Transform cpRoot, Vector3[] smoothSpline, int cpCount, Sprite bannerSprite)
        {
            int n = smoothSpline.Length;
            for (int i = 0; i < cpCount; i++)
            {
                int idx = Mathf.RoundToInt((float)i / cpCount * n) % n;
                Vector3 pos = smoothSpline[idx];
                Vector3 pPrev = smoothSpline[(idx - 2 + n) % n];
                Vector3 pNext = smoothSpline[(idx + 2) % n];
                Vector3 fwd = (pNext - pPrev).normalized;
                float angle = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg;

                GameObject cp = new GameObject($"Checkpoint_{i:00}");
                cp.transform.SetParent(cpRoot);
                cp.transform.position = pos;
                cp.transform.rotation = Quaternion.Euler(0f, 0f, angle);

                BoxCollider2D bc = cp.AddComponent<BoxCollider2D>();
                bc.isTrigger = true;
                bc.size = new Vector2(3.0f, 18.5f); // Trải kín toàn bộ 13.6m mặt đường bất kể hướng cua

                TrackCheckpoint comp = cp.AddComponent<TrackCheckpoint>();
                comp.SetIndex(i);

                if (i == 0 && bannerSprite != null)
                {
                    GameObject bannerVisual = new GameObject("StartFinish_Banner");
                    bannerVisual.transform.SetParent(cp.transform, false);
                    bannerVisual.transform.localPosition = Vector3.zero;
                    bannerVisual.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    bannerVisual.transform.localScale = new Vector3(3.4f, 1.5f, 1f);
                    SpriteRenderer bsr = bannerVisual.AddComponent<SpriteRenderer>();
                    bsr.sprite = bannerSprite;
                    bsr.sortingOrder = -6;
                }
            }
        }

        private static void CreateCityParkOffRoadPatch(Transform parent, string name, Vector3 pos, Vector2 size)
        {
            GameObject parkObj = new GameObject(name);
            parkObj.transform.SetParent(parent, false);
            parkObj.transform.position = pos;

            Sprite grassSprite = LoadSpriteSafe($"{SPRITES_DIR}/GrandPrix_GrassBackdrop.png");
            if (grassSprite != null)
            {
                var sr = parkObj.AddComponent<SpriteRenderer>();
                sr.sprite = grassSprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = size;
                sr.sortingOrder = -24;
            }

            BoxCollider2D offCol = parkObj.AddComponent<BoxCollider2D>();
            offCol.isTrigger = true;
            offCol.size = size;
            parkObj.AddComponent<OffRoadZone>();
        }

        private static void CreateIndustrialRailTrackVisual(Transform parent, float yPos, float startX, float endX)
        {
            float length = Mathf.Abs(endX - startX);
            float midX = (startX + endX) * 0.5f;

            Sprite railSprite = LoadSpriteSafe($"{SPRITES_DIR}/Track_RailTrack.png");
            if (railSprite != null)
            {
                GameObject railObj = new GameObject("Industrial_RailTrackVisual");
                railObj.transform.SetParent(parent, false);
                railObj.transform.position = new Vector3(midX, yPos, 0.01f);
                var sr = railObj.AddComponent<SpriteRenderer>();
                sr.sprite = railSprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = new Vector2(length, 3.6f);
                sr.sortingOrder = -13; // Nằm trên Asphalt (-15), dưới xe và tàu
            }

            Sprite barrierSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Misc_props", "Prop_RoadBarrier");
            Vector3[] gateSpots = new Vector3[]
            {
                new Vector3(-10.2f, yPos + 3.2f, 0f),
                new Vector3(10.2f, yPos + 3.2f, 0f),
                new Vector3(-10.2f, yPos - 3.2f, 0f),
                new Vector3(10.2f, yPos - 3.2f, 0f)
            };
            for (int i = 0; i < gateSpots.Length; i++)
            {
                GameObject gate = new GameObject($"RailCrossing_Signal_{i + 1}");
                gate.transform.SetParent(parent, false);
                gate.transform.position = gateSpots[i];
                if (barrierSprite != null)
                {
                    var sr = gate.AddComponent<SpriteRenderer>();
                    sr.sprite = barrierSprite;
                    sr.sortingOrder = 7;
                    gate.transform.localScale = new Vector3(2.0f, 2.0f, 1f);
                }
                var beacon = gate.AddComponent<Light2D>();
                beacon.lightType = Light2D.LightType.Point;
                beacon.color = new Color(1f, 0.35f, 0.08f, 1f);
                beacon.intensity = 0.75f;
                beacon.pointLightInnerRadius = 1.5f;
                beacon.pointLightOuterRadius = 10f;
            }
        }

        private static void CreateMovingCrusher(Transform parent, string name, Vector3 wp1, Vector3 wp2, float moveSpeed)
        {
            GameObject movingHazardObj = new GameObject(name);
            movingHazardObj.transform.SetParent(parent);
            movingHazardObj.transform.position = (wp1 + wp2) * 0.5f;
            movingHazardObj.AddComponent<NetworkObject>();
            CircleCollider2D hazardCol = movingHazardObj.AddComponent<CircleCollider2D>();
            hazardCol.radius = 1.4f;

            SpriteRenderer hazardSr = movingHazardObj.AddComponent<SpriteRenderer>();
            hazardSr.sprite = LoadSpriteSafe($"{SPRITES_DIR}/Moving_Hazard.png");
            hazardSr.sortingOrder = 7;

            MovingHazard moverComp = movingHazardObj.AddComponent<MovingHazard>();
            GameObject hWp1 = new GameObject($"{name}_WP1");
            hWp1.transform.SetParent(parent);
            hWp1.transform.position = wp1;

            GameObject hWp2 = new GameObject($"{name}_WP2");
            hWp2.transform.SetParent(parent);
            hWp2.transform.position = wp2;

            SerializedObject moverSo = new SerializedObject(moverComp);
            SerializedProperty moverWaypoints = moverSo.FindProperty("waypoints");
            moverWaypoints.ClearArray();
            moverWaypoints.InsertArrayElementAtIndex(0);
            moverWaypoints.GetArrayElementAtIndex(0).objectReferenceValue = hWp1.transform;
            moverWaypoints.InsertArrayElementAtIndex(1);
            moverWaypoints.GetArrayElementAtIndex(1).objectReferenceValue = hWp2.transform;
            moverSo.FindProperty("moveSpeed").floatValue = moveSpeed;
            moverSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SpawnSafeStructure(Transform parent, string name, Sprite sprite, Vector3 pos, Vector2 desiredSize, float rotZ, Vector3[] spline, float minClearance, int sortingOrder = 6)
        {
            if (sprite == null) return;
            if (spline != null && GetDistanceToPolyline(pos, spline) < minClearance)
            {
                Vector3 closest = GetClosestPointOnPolyline(pos, spline);
                Vector3 pushDir = (pos - closest).normalized;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector3.right;
                pos = closest + pushDir * (minClearance + 2f);
            }

            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            obj.transform.rotation = Quaternion.Euler(0f, 0f, rotZ);

            var sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;

            Vector2 baseSize = sprite.bounds.size;
            float sx = baseSize.x > 0.01f ? desiredSize.x / baseSize.x : 1f;
            float sy = baseSize.y > 0.01f ? desiredSize.y / baseSize.y : 1f;
            obj.transform.localScale = new Vector3(sx, sy, 1f);

            var bc = obj.AddComponent<BoxCollider2D>();
            bc.size = baseSize;
        }

        private static void BuildUrbanCityScenery(Transform parent, Vector3[] spline)
        {
            GameObject cityRoot = new GameObject("UrbanCity_Scenery");
            cityRoot.transform.SetParent(parent, false);

            Sprite towerSprite = LoadSpriteSafe($"{SPRITES_DIR}/Track_CityTower.png");
            Sprite gasStationSprite = GrandPrixTrackBuilder.GetSingleSprite("Levels/Highway_gas_station");
            Sprite streetLightSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Misc_props", "Prop_StreetLight");
            Sprite tireSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Misc_props", "Prop_TireStack");
            Sprite barrierSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Misc_props", "Prop_RoadBarrier");
            Sprite treeSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Levels/Summer_details", "Summer_Tree");
            Sprite dashSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Road_markings", "Marking_RoadDashes");

            // 1. Vạch qua đường cho người đi bộ (Crosswalk bars) tại đại lộ xuất phát & đại lộ Bắc
            if (dashSprite != null)
            {
                for (int b = -2; b <= 2; b++)
                {
                    GameObject bar1 = new GameObject($"Crosswalk_South_{b + 3}");
                    bar1.transform.SetParent(cityRoot.transform, false);
                    bar1.transform.position = new Vector3(b * 2.1f, 15.5f, -0.02f);
                    bar1.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                    bar1.transform.localScale = new Vector3(1.8f, 0.9f, 1f);
                    var sr1 = bar1.AddComponent<SpriteRenderer>();
                    sr1.sprite = dashSprite;
                    sr1.color = new Color(0.95f, 0.96f, 0.98f, 0.85f);
                    sr1.sortingOrder = -10;
                }
            }

            // 2. Trạm dịch vụ đường đua (Highway_gas_station) đặt dọc đại lộ chính (-20, 24)
            SpawnSafeStructure(cityRoot.transform, "City_PitServiceStation", gasStationSprite, new Vector3(-20f, 24f, 0f), new Vector2(9f, 20f), 0f, spline, 16f, 6);

            // 3. Các tòa nhà cao tầng mái trực thăng quanh nội đô & ngoại vi
            Vector3[] towerPositions = new Vector3[]
            {
                new Vector3(44f, 40f, 0f),
                new Vector3(84f, 44f, 0f),
                new Vector3(50f, -18f, 0f),
                new Vector3(-36f, 68f, 0f),
                new Vector3(148f, 75f, 0f),
                new Vector3(-28f, -72f, 0f)
            };
            for (int i = 0; i < towerPositions.Length; i++)
            {
                SpawnSafeStructure(cityRoot.transform, $"City_Skyscraper_{i + 1:02}", towerSprite, towerPositions[i], new Vector2(18f, 18f), (i % 2 == 0) ? 0f : 90f, spline, 19f, 6);
            }

            // 4. Đèn đường đô thị + Ánh sáng ấm Light2D dọc trục chính & góc cua
            Vector3[] lightSpots = new Vector3[]
            {
                new Vector3(-9.5f, 22f, 0f), new Vector3(9.5f, 46f, 0f),
                new Vector3(46f, 115f, 0f), new Vector3(86f, 115f, 0f),
                new Vector3(140f, 40f, 0f), new Vector3(140f, 0f, 0f),
                new Vector3(62f, -75f, 0f), new Vector3(22f, -75f, 0f)
            };
            for (int i = 0; i < lightSpots.Length; i++)
            {
                Vector3 pos = lightSpots[i];
                if (GetDistanceToPolyline(pos, spline) < 9.0f) continue;

                GameObject lamp = new GameObject($"City_StreetLight_{i + 1:02}");
                lamp.transform.SetParent(cityRoot.transform, false);
                lamp.transform.position = pos;
                if (streetLightSprite != null)
                {
                    var sr = lamp.AddComponent<SpriteRenderer>();
                    sr.sprite = streetLightSprite;
                    sr.sortingOrder = 9;
                    lamp.transform.localScale = new Vector3(2.2f, 2.2f, 1f);
                }
                var pt = lamp.AddComponent<Light2D>();
                pt.lightType = Light2D.LightType.Point;
                pt.color = new Color(1f, 0.86f, 0.56f, 1f);
                pt.intensity = 0.65f;
                pt.pointLightInnerRadius = 2.5f;
                pt.pointLightOuterRadius = 18f;
            }

            // 5. Cây xanh quy hoạch gọn gàng trong 2 công viên đô thị + Chồng lốp an toàn góc cua
            if (treeSprite != null)
            {
                Vector3[] parkTrees = new Vector3[]
                {
                    new Vector3(58f, 76f, 0f), new Vector3(74f, 76f, 0f),
                    new Vector3(96f, 8f, 0f), new Vector3(96f, 20f, 0f)
                };
                foreach (var spot in parkTrees)
                {
                    if (GetDistanceToPolyline(spot, spline) < 12.0f) continue;
                    GameObject tObj = new GameObject("CityPark_Tree");
                    tObj.transform.SetParent(cityRoot.transform, false);
                    tObj.transform.position = spot;
                    var sr = tObj.AddComponent<SpriteRenderer>();
                    sr.sprite = treeSprite;
                    sr.sortingOrder = 10;
                    tObj.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
                    var cc = tObj.AddComponent<CircleCollider2D>();
                    cc.radius = 0.75f;
                }
            }

            Vector3[] safetySpots = new Vector3[]
            {
                new Vector3(36f, 114.5f, 0f), new Vector3(96f, 114.5f, 0f),
                new Vector3(139.5f, 26f, 0f), new Vector3(122f, -48f, 0f),
                new Vector3(48f, -74.5f, 0f), new Vector3(-33f, -32f, 0f)
            };
            for (int i = 0; i < safetySpots.Length; i++)
            {
                Vector3 pos = safetySpots[i];
                if (GetDistanceToPolyline(pos, spline) < 9.0f) continue;
                Sprite prop = (i % 2 == 0 && tireSprite != null) ? tireSprite : barrierSprite;
                if (prop == null) continue;
                GameObject pObj = new GameObject($"City_SafetyBarrier_{i + 1:02}");
                pObj.transform.SetParent(cityRoot.transform, false);
                pObj.transform.position = pos;
                var sr = pObj.AddComponent<SpriteRenderer>();
                sr.sprite = prop;
                sr.sortingOrder = 7;
                pObj.transform.localScale = new Vector3(2.3f, 2.3f, 1f);
            }
        }

        private static void BuildIndustrialComplexScenery(Transform parent, Vector3[] spline)
        {
            GameObject indRoot = new GameObject("IndustrialComplex_Scenery");
            indRoot.transform.SetParent(parent, false);

            Sprite warehouseSprite = LoadSpriteSafe($"{SPRITES_DIR}/Track_IndustrialWarehouse.png");
            Sprite drumSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Misc_props", "Prop_OilDrum");
            Sprite barrierSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Misc_props", "Prop_RoadBarrier");
            Sprite coneSprite = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Misc_props", "Prop_TrafficCone");

            // 1. Nhà xưởng công nghiệp (Factory Warehouses) sạch sẽ đúng chủ đề
            Vector3[] warehouseSpots = new Vector3[]
            {
                new Vector3(44f, 40f, 0f),
                new Vector3(44f, -32f, 0f),
                new Vector3(-28f, 62f, 0f),
                new Vector3(124f, -20f, 0f)
            };
            float[] warehouseRots = new float[] { 0f, 0f, 90f, 90f };
            for (int i = 0; i < warehouseSpots.Length; i++)
            {
                SpawnSafeStructure(indRoot.transform, $"Industrial_Warehouse_{i + 1:02}", warehouseSprite, warehouseSpots[i], new Vector2(22f, 12f), warehouseRots[i], spline, 18f, 6);
            }

            // 2. Cụm thùng phuy hóa chất bên lề an toàn (>= 10m cách tim đường)
            if (drumSprite != null)
            {
                Vector3[] dSpots = new Vector3[]
                {
                    new Vector3(18f, 66f, 0f), new Vector3(21f, 66f, 0f),
                    new Vector3(112f, 44f, 0f), new Vector3(112f, 40f, 0f),
                    new Vector3(98f, -46f, 0f), new Vector3(-22f, -68f, 0f)
                };
                for (int i = 0; i < dSpots.Length; i++)
                {
                    Vector3 spot = dSpots[i];
                    if (GetDistanceToPolyline(spot, spline) < 9.8f) continue;
                    GameObject dObj = new GameObject($"Industrial_OilDrum_{i + 1:02}");
                    dObj.transform.SetParent(indRoot.transform, false);
                    dObj.transform.position = spot;
                    var sr = dObj.AddComponent<SpriteRenderer>();
                    sr.sprite = drumSprite;
                    sr.sortingOrder = 8;
                    dObj.transform.localScale = new Vector3(2.3f, 2.3f, 1f);
                    var cc = dObj.AddComponent<CircleCollider2D>();
                    cc.radius = 0.45f;
                }
            }

            // 3. Rào chắn bê tông & Chóp nón cảnh báo ở các góc cua công trường
            Vector3[] hazardProps = new Vector3[]
            {
                new Vector3(45f, 100f, 0f), new Vector3(68f, 100f, 0f),
                new Vector3(110f, 64f, 0f), new Vector3(110f, 18f, 0f),
                new Vector3(58f, -80f, 0f), new Vector3(24f, -80f, 0f),
                new Vector3(-34f, -34f, 0f)
            };
            for (int i = 0; i < hazardProps.Length; i++)
            {
                Vector3 spot = hazardProps[i];
                if (GetDistanceToPolyline(spot, spline) < 9.2f) continue;
                Sprite sp = (i % 2 == 0 && barrierSprite != null) ? barrierSprite : coneSprite;
                if (sp == null) continue;
                GameObject pObj = new GameObject($"Industrial_SafetyProp_{i + 1:02}");
                pObj.transform.SetParent(indRoot.transform, false);
                pObj.transform.position = spot;
                var sr = pObj.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingOrder = 7;
                pObj.transform.localScale = new Vector3(2.2f, 2.2f, 1f);
            }
        }

        private static void CreateTrackRoadVisuals(
            Transform parent,
            Vector3[] smoothSpline,
            Color roadColor,
            Color curbColor,
            TrackVisualTheme theme)
        {
            if (smoothSpline == null || smoothSpline.Length == 0) return;

            Shader srpShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (srpShader == null) srpShader = Shader.Find("Sprites/Default");

            // 0. Thảm nền sân lặp Tiled sắc nét theo chủ đề từng map (không kéo dãn pixel mờ)
            string bgPath = theme == TrackVisualTheme.IndustrialComplex
                ? $"{SPRITES_DIR}/Track_IndustrialConcrete.png"
                : $"{SPRITES_DIR}/Track_CityPlaza.png";
            Sprite bgSprite = LoadSpriteSafe(bgPath) ?? LoadSpriteSafe($"{SPRITES_DIR}/GrandPrix_GrassBackdrop.png");
            if (bgSprite != null)
            {
                GameObject bgObj = new GameObject("Background_Backdrop");
                bgObj.transform.SetParent(parent, false);
                bgObj.transform.position = new Vector3(50f, 20f, 1f);
                bgObj.transform.localScale = Vector3.one;
                var bgSr = bgObj.AddComponent<SpriteRenderer>();
                bgSr.sprite = bgSprite;
                bgSr.drawMode = SpriteDrawMode.Tiled;
                bgSr.tileMode = SpriteTileMode.Continuous;
                bgSr.size = new Vector2(360f, 340f);
                bgSr.sortingOrder = -30;
                bgSr.color = Color.white;
            }

            // 1. Lề đường phụ (Run-off Shoulder - Width 18.8f, SortingOrder = -22)
            Color shoulderColor = theme == TrackVisualTheme.IndustrialComplex
                ? new Color(0.42f, 0.34f, 0.24f, 1f)
                : new Color(0.32f, 0.35f, 0.40f, 1f);
            Material shoulderMat = new Material(srpShader) { color = shoulderColor };
            GameObject shoulderObj = new GameObject("Racetrack_Shoulder");
            shoulderObj.transform.SetParent(parent, false);
            LineRenderer slr = shoulderObj.AddComponent<LineRenderer>();
            slr.useWorldSpace = true;
            slr.loop = true;
            slr.numCornerVertices = 8;
            slr.numCapVertices = 8;
            slr.startWidth = 18.8f;
            slr.endWidth = 18.8f;
            slr.sortingOrder = -22;
            slr.material = shoulderMat;
            slr.startColor = shoulderColor;
            slr.endColor = shoulderColor;
            slr.positionCount = smoothSpline.Length;
            for (int i = 0; i < smoothSpline.Length; i++) slr.SetPosition(i, smoothSpline[i] + new Vector3(0, 0, 0.05f));

            // 2. Hai dải Gờ Curb dọc mép ngoài & mép trong (-17: nằm gọn dưới Asphalt -15 để không lem lên mặt đường!)
            string curbTexPath = theme == TrackVisualTheme.IndustrialComplex
                ? $"{SPRITES_DIR}/Track_HazardCurb.png"
                : $"{SPRITES_DIR}/Track_UrbanCurb.png";
            Texture2D curbTex = AssetDatabase.LoadAssetAtPath<Texture2D>(curbTexPath)
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{SPRITES_DIR}/GrandPrix_CurbStriped.png");
            CreateParallelCurbLine(parent, smoothSpline, 7.25f, curbTex, curbColor, srpShader, "Racetrack_Curb_Outer");
            CreateParallelCurbLine(parent, smoothSpline, -7.25f, curbTex, curbColor, srpShader, "Racetrack_Curb_Inner");

            // 3. Mặt đường nhựa Asphalt hạt mịn (Width 13.6f, SortingOrder = -15)
            Color roadTint = theme == TrackVisualTheme.IndustrialComplex
                ? new Color(0.92f, 0.90f, 0.86f, 1f)
                : new Color(0.95f, 0.96f, 0.99f, 1f);
            Material roadMat = new Material(srpShader);
            Texture2D roadTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SPRITES_DIR}/GrandPrix_AsphaltTile.png")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{SPRITES_DIR}/Track_Asphalt.png");
            if (roadTex != null)
            {
                roadMat.mainTexture = roadTex;
                roadMat.mainTextureScale = new Vector2(2.2f, 2.2f);
            }
            roadMat.color = roadTint;

            GameObject roadObj = new GameObject("Racetrack_Asphalt");
            roadObj.transform.SetParent(parent, false);
            LineRenderer rlr = roadObj.AddComponent<LineRenderer>();
            rlr.useWorldSpace = true;
            rlr.loop = true;
            rlr.numCornerVertices = 8;
            rlr.numCapVertices = 8;
            rlr.startWidth = 13.6f;
            rlr.endWidth = 13.6f;
            rlr.sortingOrder = -15;
            rlr.material = roadMat;
            rlr.textureMode = LineTextureMode.Tile;
            rlr.startColor = roadTint;
            rlr.endColor = roadTint;
            rlr.positionCount = smoothSpline.Length;
            for (int i = 0; i < smoothSpline.Length; i++) rlr.SetPosition(i, smoothSpline[i] + new Vector3(0, 0, 0.03f));

            // 4. Vạch kẻ mép đường trắng 2 bên sắc nét (SortingOrder = -12)
            CreateSmoothEdgeLine(parent, smoothSpline, 6.45f, srpShader, "Road_Edge_Outer");
            CreateSmoothEdgeLine(parent, smoothSpline, -6.45f, srpShader, "Road_Edge_Inner");

            // 5. Vạch tim đường đứt đoạn chuẩn tỉ lệ (SortingOrder = -11)
            Material centerMat = new Material(srpShader);
            Texture2D dashTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SPRITES_DIR}/GrandPrix_RoadDashed.png");
            if (dashTex != null) centerMat.mainTexture = dashTex;
            Color centerMarking = theme == TrackVisualTheme.IndustrialComplex
                ? new Color(1f, 0.84f, 0.20f, 0.92f)
                : new Color(0.98f, 0.94f, 0.55f, 0.92f);
            centerMat.color = centerMarking;

            GameObject centerObj = new GameObject("Racetrack_CenterLine");
            centerObj.transform.SetParent(parent, false);
            LineRenderer cnlr = centerObj.AddComponent<LineRenderer>();
            cnlr.useWorldSpace = true;
            cnlr.loop = true;
            cnlr.numCornerVertices = 4;
            cnlr.numCapVertices = 4;
            cnlr.startWidth = 0.38f;
            cnlr.endWidth = 0.38f;
            cnlr.sortingOrder = -11;
            cnlr.material = centerMat;
            cnlr.textureMode = LineTextureMode.Tile;
            cnlr.startColor = centerMarking;
            cnlr.endColor = centerMarking;
            cnlr.positionCount = smoothSpline.Length;
            for (int i = 0; i < smoothSpline.Length; i++) cnlr.SetPosition(i, smoothSpline[i] + new Vector3(0, 0, 0.01f));

            // 6. Đặt Dải Tăng Tốc Zing Speed (SpeedBoostPad) dọc đường đua
            GrandPrixTrackBuilder.CreateGrandPrixBoostPads(parent, smoothSpline);

            // 7. Đặt Mũi tên chỉ hướng trên mặt đường & Biển báo Chevron góc cua (không đẻ cây rừng lạc quẻ)
            DecorateTrackWithMarkingsAndProps(parent, smoothSpline);
        }

        private static void CreateParallelCurbLine(
            Transform parent,
            Vector3[] spline,
            float offsetDist,
            Texture2D curbTex,
            Color curbColor,
            Shader shader,
            string name)
        {
            Color curbTint = Color.Lerp(Color.white, curbColor, 0.15f);
            Material curbMat = new Material(shader);
            if (curbTex != null) curbMat.mainTexture = curbTex;
            curbMat.color = curbTint;

            GameObject curbObj = new GameObject(name);
            curbObj.transform.SetParent(parent, false);
            LineRenderer clr = curbObj.AddComponent<LineRenderer>();
            clr.useWorldSpace = true;
            clr.loop = true;
            clr.numCornerVertices = 6;
            clr.numCapVertices = 6;
            clr.startWidth = 2.2f;
            clr.endWidth = 2.2f;
            clr.sortingOrder = -17;
            clr.material = curbMat;
            clr.textureMode = LineTextureMode.Tile;
            clr.startColor = curbTint;
            clr.endColor = curbTint;
            clr.positionCount = spline.Length;

            int n = spline.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 normal = ComputeSmoothedNormal(spline, i);
                clr.SetPosition(i, spline[i] + normal * offsetDist + new Vector3(0, 0, 0.04f));
            }
        }

        private static void CreateSmoothEdgeLine(Transform parent, Vector3[] spline, float offsetDist, Shader shader, string name)
        {
            GameObject edgeObj = new GameObject(name);
            edgeObj.transform.SetParent(parent, false);
            var elr = edgeObj.AddComponent<LineRenderer>();
            elr.useWorldSpace = true;
            elr.loop = true;
            elr.numCornerVertices = 6;
            elr.numCapVertices = 6;
            elr.startWidth = 0.28f;
            elr.endWidth = 0.28f;
            elr.sortingOrder = -12;
            Material lineMat = new Material(shader) { color = new Color(0.95f, 0.96f, 0.98f, 0.90f) };
            elr.material = lineMat;
            elr.positionCount = spline.Length;

            int n = spline.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 normal = ComputeSmoothedNormal(spline, i);
                elr.SetPosition(i, spline[i] + normal * offsetDist + new Vector3(0, 0, 0.02f));
            }
        }

        private static void DecorateTrackWithMarkingsAndProps(Transform parent, Vector3[] spline)
        {
            if (spline == null || spline.Length < 12) return;

            GameObject decoRoot = new GameObject("Track_ProDecorations");
            decoRoot.transform.SetParent(parent, false);

            Sprite arrowStraight = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Road_markings", "Marking_ArrowStraight");
            Sprite arrowTurn = GrandPrixTrackBuilder.GetMiniPixelSprite("Props/Road_markings", "Marking_ArrowTurn");
            Sprite chevronSprite = LoadSpriteSafe($"{SPRITES_DIR}/GrandPrix_ChevronSign.png");

            int n = spline.Length;
            float accumDist = 16f;
            float lastChevronDist = 18f;
            for (int i = 1; i < n; i++)
            {
                float step = Vector3.Distance(spline[i - 1], spline[i]);
                accumDist += step;
                lastChevronDist += step;

                Vector3 pPrev = spline[(i - 4 + n) % n];
                Vector3 pNext = spline[(i + 4) % n];
                Vector3 fwd = (pNext - pPrev).normalized;
                Vector3 normal = ComputeSmoothedNormal(spline, i);
                float angleDeg = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg;
                float rotZ = angleDeg - 90f;

                Vector3 pAhead = spline[(i + 9) % n];
                Vector3 fwdAhead = (pAhead - spline[i]).normalized;
                float crossZ = fwd.x * fwdAhead.y - fwd.y * fwdAhead.x;

                // Biển báo Chevron đặt lề ngoài các góc cua gắt (cách nhau >= 14m, cách tim đường >= 10.2m)
                if (Mathf.Abs(crossZ) > 0.22f && chevronSprite != null && lastChevronDist >= 14f)
                {
                    Vector3 signPos = spline[i] + (crossZ > 0 ? -normal : normal) * 10.6f;
                    if (GetDistanceToPolyline(signPos, spline) >= 9.8f)
                    {
                        lastChevronDist = 0f;
                        GameObject sign = new GameObject($"ChevronSign_{i:D3}");
                        sign.transform.SetParent(decoRoot.transform, false);
                        sign.transform.position = signPos;
                        sign.transform.rotation = Quaternion.Euler(0, 0, angleDeg);
                        sign.transform.localScale = new Vector3(2.3f, 2.3f, 1f);
                        var ssr = sign.AddComponent<SpriteRenderer>();
                        ssr.sprite = chevronSprite;
                        ssr.sortingOrder = 5;
                    }
                }

                // Mũi tên chỉ hướng gọn gàng cách mỗi ~24m dọc tim đường (tránh trùng vạch xuất phát)
                if (accumDist < 24f || i < 8 || i > n - 8) continue;
                accumDist = 0f;

                if (Mathf.Abs(crossZ) > 0.16f && arrowTurn != null)
                {
                    GameObject arr = new GameObject($"RoadArrow_Turn_{i:D3}");
                    arr.transform.SetParent(decoRoot.transform, false);
                    arr.transform.position = spline[i] + new Vector3(0, 0, -0.01f);
                    arr.transform.rotation = Quaternion.Euler(0, 0, rotZ);
                    arr.transform.localScale = new Vector3(crossZ > 0 ? -2.2f : 2.2f, 2.2f, 1f);
                    var sr = arr.AddComponent<SpriteRenderer>();
                    sr.sprite = arrowTurn;
                    sr.sortingOrder = -10;
                }
                else if (arrowStraight != null)
                {
                    GameObject arr = new GameObject($"RoadArrow_Straight_{i:D3}");
                    arr.transform.SetParent(decoRoot.transform, false);
                    arr.transform.position = spline[i] + new Vector3(0, 0, -0.01f);
                    arr.transform.rotation = Quaternion.Euler(0, 0, rotZ);
                    arr.transform.localScale = new Vector3(2.0f, 2.0f, 1f);
                    var sr = arr.AddComponent<SpriteRenderer>();
                    sr.sprite = arrowStraight;
                    sr.sortingOrder = -10;
                }
            }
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

        private static Image CreateUIImage(Transform parent, string name, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.color = color;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.preserveAspect = true;
            }
            return img;
        }

        private static TMP_InputField CreateTMPInputField(Transform parent, string name, string placeholderText, Vector2 pos, Vector2 size)
        {
            return ModernUITheme.CreateModernInputField(parent, name, placeholderText, pos, size, ModernUITheme.ResolveFont(parent));
        }

        private static Slider CreateUISlider(Transform parent, string name, Vector2 pos, Vector2 size, Color fillColor)
        {
            return ModernUITheme.CreateModernSlider(parent, name, pos, size, fillColor, true);
        }

        private static Toggle CreateUIToggle(Transform parent, string name, string labelText, Vector2 pos, Vector2 size)
        {
            return ModernUITheme.CreateModernCheckbox(parent, name, labelText, pos, size, ModernUITheme.ResolveFont(parent));
        }

        private static TMP_Dropdown CreateUIDropdown(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            return ModernUITheme.CreateModernDropdown(parent, name, pos, size, "1920 x 1080", ModernUITheme.ResolveFont(parent));
        }

        private static void CreateSettingsPanelUI(Transform canvasTransform, SettingsMenuUI settingsUI)
        {
            if (settingsUI == null) return;
            TMP_FontAsset font = ModernUITheme.ResolveFont(canvasTransform);

            // Root Modal Backdrop
            GameObject panelObj = ModernUITheme.CreateFullScreenScrim(canvasTransform, "SettingsModalPanel", 0.90f);

            // Khung cửa sổ chính giữa màn hình (Glass Dialog Window)
            GameObject dialogObj = new GameObject("DialogWindow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dialogObj.transform.SetParent(panelObj.transform, false);
            RectTransform dRt = dialogObj.GetComponent<RectTransform>();
            dRt.sizeDelta = new Vector2(920, 640);
            dRt.anchoredPosition = Vector2.zero;
            ModernUITheme.ApplyGlassCard(dialogObj, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.55f), false, true);

            // Header Title + Accent Line
            ModernUITheme.CreateTMP(dialogObj.transform, "SettingsTitle", "CÀI ĐẶT HỆ THỐNG (SETTINGS)", new Vector2(-20, 272), new Vector2(820, 44), 24, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateAccentDivider(dialogObj.transform, "HeaderDiv", new Vector2(0, 240), new Vector2(850, 2), ModernUITheme.BorderSubtle);

            // Segmented Pill Tab Bar Container
            GameObject tabsContainer = new GameObject("TabsContainer", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            tabsContainer.transform.SetParent(dialogObj.transform, false);
            RectTransform tcRt = tabsContainer.GetComponent<RectTransform>();
            tcRt.anchoredPosition = new Vector2(0, 200);
            tcRt.sizeDelta = new Vector2(850, 56);
            ModernUITheme.ApplyGlassCard(tabsContainer, ModernUITheme.GlassInputBg, ModernUITheme.BorderSubtle, true, false);

            GameObject btnAudio = ModernUITheme.CreateModernButton(tabsContainer.transform, "AudioTabBtn", "ÂM THANH (AUDIO)", new Vector2(-276, 0), new Vector2(272, 44), ModernUITheme.AccentCyan, font, 15f, true, true).gameObject;
            GameObject btnDisplay = ModernUITheme.CreateModernButton(tabsContainer.transform, "DisplayTabBtn", "ĐỒ HỌA (DISPLAY)", new Vector2(0, 0), new Vector2(272, 44), ModernUITheme.AccentCyan, font, 15f, false, true).gameObject;
            GameObject btnControls = ModernUITheme.CreateModernButton(tabsContainer.transform, "ControlsTabBtn", "ĐIỀU KHIỂN (CONTROLS)", new Vector2(276, 0), new Vector2(272, 44), ModernUITheme.AccentCyan, font, 15f, false, true).gameObject;

            // --- TAB 1: AUDIO PANEL ---
            GameObject audioPanel = new GameObject("AudioPanel", typeof(RectTransform));
            audioPanel.transform.SetParent(dialogObj.transform, false);
            RectTransform apRt = audioPanel.GetComponent<RectTransform>();
            apRt.anchoredPosition = new Vector2(0, -10);
            apRt.sizeDelta = new Vector2(850, 340);

            CreateSettingsAudioRow(audioPanel.transform, "MasterRow", "Âm Lượng Tổng (Master)", "MasterSlider", "MasterValueText", 95f, ModernUITheme.AccentCyan, font, out Slider masterSld, out TextMeshProUGUI masterVal);
            CreateSettingsAudioRow(audioPanel.transform, "MusicRow", "Nhạc Nền (Music)", "MusicSlider", "MusicValueText", 0f, ModernUITheme.AccentEmerald, font, out Slider musicSld, out TextMeshProUGUI musicVal);
            CreateSettingsAudioRow(audioPanel.transform, "SFXRow", "Hiệu Ứng Âm Thanh (SFX)", "SFXSlider", "SFXValueText", -95f, ModernUITheme.AccentOrange, font, out Slider sfxSld, out TextMeshProUGUI sfxVal);

            // --- TAB 2: DISPLAY PANEL ---
            GameObject displayPanel = new GameObject("DisplayPanel", typeof(RectTransform));
            displayPanel.transform.SetParent(dialogObj.transform, false);
            RectTransform dpRt = displayPanel.GetComponent<RectTransform>();
            dpRt.anchoredPosition = new Vector2(0, -10);
            dpRt.sizeDelta = new Vector2(850, 340);
            displayPanel.SetActive(false);

            GameObject resRow = new GameObject("ResRow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            resRow.transform.SetParent(displayPanel.transform, false);
            resRow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 105f);
            resRow.GetComponent<RectTransform>().sizeDelta = new Vector2(830, 68);
            ModernUITheme.ApplyGlassCard(resRow, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);
            ModernUITheme.CreateTMP(resRow.transform, "ResLabel", "Độ Phân Giải (Resolution)", new Vector2(-210, 0), new Vector2(340, 36), 18, Color.white, font, TextAlignmentOptions.MidlineLeft);
            TMP_Dropdown resDd = ModernUITheme.CreateModernDropdown(displayPanel.transform, "ResolutionDropdown", new Vector2(185, 105f), new Vector2(360, 44), "1920 x 1080", font);

            GameObject toggleRow = new GameObject("ToggleRow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            toggleRow.transform.SetParent(displayPanel.transform, false);
            toggleRow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 20f);
            toggleRow.GetComponent<RectTransform>().sizeDelta = new Vector2(830, 68);
            ModernUITheme.ApplyGlassCard(toggleRow, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);
            Toggle fsToggle = ModernUITheme.CreateModernCheckbox(toggleRow.transform, "FullscreenToggle", "Toàn màn hình (Fullscreen)", new Vector2(-190, 0), new Vector2(350, 38), font);
            Toggle vsyncToggle = ModernUITheme.CreateModernCheckbox(toggleRow.transform, "VSyncToggle", "Đồng bộ khung hình (V-Sync)", new Vector2(195, 0), new Vector2(350, 38), font);

            GameObject qualRow = new GameObject("QualRow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            qualRow.transform.SetParent(displayPanel.transform, false);
            qualRow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -65f);
            qualRow.GetComponent<RectTransform>().sizeDelta = new Vector2(830, 68);
            ModernUITheme.ApplyGlassCard(qualRow, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);
            ModernUITheme.CreateTMP(qualRow.transform, "QualityLabel", "Chất Lượng Đồ Họa", new Vector2(-210, 0), new Vector2(340, 36), 18, Color.white, font, TextAlignmentOptions.MidlineLeft);
            TMP_Dropdown qualDd = ModernUITheme.CreateModernDropdown(displayPanel.transform, "QualityDropdown", new Vector2(185, -65f), new Vector2(360, 44), "High / Ultra", font);

            // --- TAB 3: CONTROLS PANEL ---
            GameObject controlsPanel = new GameObject("ControlsPanel", typeof(RectTransform));
            controlsPanel.transform.SetParent(dialogObj.transform, false);
            RectTransform cpRt = controlsPanel.GetComponent<RectTransform>();
            cpRt.anchoredPosition = new Vector2(0, -10);
            cpRt.sizeDelta = new Vector2(850, 340);
            controlsPanel.SetActive(false);

            GameObject guideCard = new GameObject("ControlsGuideCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            guideCard.transform.SetParent(controlsPanel.transform, false);
            guideCard.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 42f);
            guideCard.GetComponent<RectTransform>().sizeDelta = new Vector2(830, 210);
            ModernUITheme.ApplyGlassCard(guideCard, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);

            CreateControlsKeycapItem(guideCard.transform, "WASD / MŨI TÊN", "Lái xe, Tăng tốc & Lùi xe (Left Stick / Triggers)", -205f, 68f, ModernUITheme.AccentCyan, font);
            CreateControlsKeycapItem(guideCard.transform, "SHIFT / X", "Kéo Drift ôm cua & Tích Khí N2O 3 Cấp độ", 205f, 68f, ModernUITheme.AccentGold, font);
            CreateControlsKeycapItem(guideCard.transform, "W-W / F", "Phun Khí Đôi (Double Jet) khi thoát cua", -205f, 4f, ModernUITheme.AccentOrange, font);
            CreateControlsKeycapItem(guideCard.transform, "E / CTRL / Y", "Bung Bình N2O Đỏ (CWW / WCW Overdrive)", 205f, 4f, ModernUITheme.AccentCoral, font);
            CreateControlsKeycapItem(guideCard.transform, "SPACE / ENTER", "Quay/Dừng Roulette & Bắn Vũ Khí", -205f, -60f, ModernUITheme.AccentEmerald, font);
            CreateControlsKeycapItem(guideCard.transform, "C • M • ESC", "Camera • Bản Đồ • Tạm Dừng Trận Đấu", 205f, -60f, ModernUITheme.AccentPurple, font);

            GameObject deviceCard = new GameObject("GamepadStatusCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            deviceCard.transform.SetParent(controlsPanel.transform, false);
            deviceCard.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -108f);
            deviceCard.GetComponent<RectTransform>().sizeDelta = new Vector2(830, 68);
            ModernUITheme.ApplyGlassCard(deviceCard, ModernUITheme.GlassCardBg, new Color(ModernUITheme.AccentEmerald.r, ModernUITheme.AccentEmerald.g, ModernUITheme.AccentEmerald.b, 0.50f), false, false);

            GameObject gpStatusObj = new GameObject("GamepadStatus", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gpStatusObj.transform.SetParent(deviceCard.transform, false);
            RectTransform gpRt = gpStatusObj.GetComponent<RectTransform>();
            gpRt.anchoredPosition = new Vector2(-375, 0);
            gpRt.sizeDelta = new Vector2(18, 18);
            Image gpIcon = gpStatusObj.GetComponent<Image>();
            gpIcon.sprite = ModernUITheme.CircleSprite;
            gpIcon.color = ModernUITheme.AccentEmerald;

            TextMeshProUGUI gpTxt = ModernUITheme.CreateTMP(deviceCard.transform, "GamepadStatusText", "Thiết bị điều khiển: Bàn phím & Chuột (Sẵn sàng)", new Vector2(15, 0), new Vector2(730, 48), 16, Color.white, font, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);

            // --- BOTTOM BUTTONS ---
            GameObject btnReset = ModernUITheme.CreateModernButton(dialogObj.transform, "ResetDefaultsBtn", "MẶC ĐỊNH", new Vector2(-265, -258), new Vector2(220, 48), ModernUITheme.AccentOrange, font, 16f).gameObject;
            GameObject btnApply = ModernUITheme.CreateModernButton(dialogObj.transform, "ApplyBtn", "ÁP DỤNG", new Vector2(0, -258), new Vector2(240, 48), ModernUITheme.AccentEmerald, font, 16f, true).gameObject;
            GameObject btnClose = ModernUITheme.CreateModernButton(dialogObj.transform, "CloseBtn", "ĐÓNG", new Vector2(265, -258), new Vector2(220, 48), ModernUITheme.AccentCoral, font, 16f).gameObject;

            TextMeshProUGUI toastTxt = ModernUITheme.CreateTMP(dialogObj.transform, "FeedbackToast", "Đã lưu cài đặt!", new Vector2(0, -206), new Vector2(460, 34), 16, ModernUITheme.AccentGold, font);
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

        private static void CreateSettingsAudioRow(Transform parent, string rowName, string labelText, string sliderName, string valName,
            float y, Color fillColor, TMP_FontAsset font, out Slider slider, out TextMeshProUGUI valueText)
        {
            GameObject row = new GameObject(rowName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            row.transform.SetParent(parent, false);
            RectTransform rrt = row.GetComponent<RectTransform>();
            rrt.anchoredPosition = new Vector2(0, y);
            rrt.sizeDelta = new Vector2(830, 78);
            ModernUITheme.ApplyGlassCard(row, ModernUITheme.GlassRowBg, ModernUITheme.BorderSubtle, false, false);

            ModernUITheme.CreateTMP(row.transform, "Label", labelText, new Vector2(-225, 0), new Vector2(310, 40), 18, Color.white, font, TextAlignmentOptions.MidlineLeft);
            slider = ModernUITheme.CreateModernSlider(row.transform, sliderName, new Vector2(105, 0), new Vector2(310, 26), fillColor, true);
            ModernUITheme.CreatePillBadge(row.transform, "ValuePill", "100%", new Vector2(335, 0), new Vector2(92, 36), fillColor, Color.white, font, out valueText, 16f);
            valueText.gameObject.name = valName;
        }

        private static void CreateControlsKeycapItem(Transform parent, string keyText, string actionDesc, float x, float y, Color accentColor, TMP_FontAsset font)
        {
            GameObject cell = new GameObject("KeyItem_" + keyText, typeof(RectTransform));
            cell.transform.SetParent(parent, false);
            RectTransform rt = cell.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(385, 52);

            ModernUITheme.CreatePillBadge(cell.transform, "KeyBadge", keyText, new Vector2(-115, 0), new Vector2(142, 36), accentColor, Color.white, font, out _, 13f);
            ModernUITheme.CreateTMP(cell.transform, "ActionText", actionDesc, new Vector2(75, 0), new Vector2(220, 46), 13, ModernUITheme.TextPrimary, font, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        }

        private static void SafeSetObjectRef(SerializedObject so, string propName, UnityEngine.Object obj)
        {
            var prop = so.FindProperty(propName);
            if (prop != null)
            {
                prop.objectReferenceValue = obj;
            }
        }

        public static void CreateInGameHUDAndPostRaceCanvas(GameObject raceMgrObj, GameObject rowPrefab, GameObject killFeedPrefab)
        {
            GameObject hudCanvasObj = new GameObject("InGameHUD_Canvas");
            Canvas canvas = hudCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = hudCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            hudCanvasObj.AddComponent<GraphicRaycaster>();

            PlayerHUDController hud = raceMgrObj.GetComponent<PlayerHUDController>();
            PostRaceUI postRace = raceMgrObj.GetComponent<PostRaceUI>();
            TMP_FontAsset font = ModernUITheme.ResolveFont(hudCanvasObj.transform);

            // 1. Health & Speed Glass Card (Top Left)
            GameObject hpGroup = new GameObject("HP_Group", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hpGroup.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform hpgRt = hpGroup.GetComponent<RectTransform>();
            hpgRt.anchorMin = new Vector2(0f, 1f);
            hpgRt.anchorMax = new Vector2(0f, 1f);
            hpgRt.pivot = new Vector2(0f, 1f);
            hpgRt.anchoredPosition = new Vector2(28f, -24f);
            hpgRt.sizeDelta = new Vector2(350f, 88f);
            ModernUITheme.ApplyGlassCard(hpGroup, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.45f), false, true);

            Slider hpSlider = ModernUITheme.CreateModernSlider(hpGroup.transform, "HPSlider", new Vector2(175f, -30f), new Vector2(314f, 26f), ModernUITheme.AccentEmerald, false);
            Image hpFillImg = hpSlider.fillRect.GetComponent<Image>();

            TextMeshProUGUI hpText = ModernUITheme.CreateTMP(hpGroup.transform, "HPText", "100 / 100 HP", new Vector2(175f, -62f), new Vector2(310f, 24f), 14f, ModernUITheme.TextPrimary, font, TextAlignmentOptions.MidlineLeft);

            GameObject hpGlowObj = new GameObject("HPGlow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hpGlowObj.transform.SetParent(hpGroup.transform, false);
            RectTransform glowRt = hpGlowObj.GetComponent<RectTransform>();
            glowRt.anchorMin = Vector2.zero;
            glowRt.anchorMax = Vector2.one;
            glowRt.sizeDelta = Vector2.zero;
            Image hpGlowImg = hpGlowObj.GetComponent<Image>();
            hpGlowImg.sprite = ModernUITheme.GlassBorderSprite;
            hpGlowImg.type = Image.Type.Sliced;
            hpGlowImg.color = new Color(1f, 0.2f, 0.2f, 0f);
            hpGlowImg.raycastTarget = false;

            hpGroup.SetActive(false);

            // 2. Speedometer Card (Top Left below HP)
            GameObject spdGroup = new GameObject("Speed_Group", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            spdGroup.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform spdRt = spdGroup.GetComponent<RectTransform>();
            spdRt.anchorMin = new Vector2(0f, 1f);
            spdRt.anchorMax = new Vector2(0f, 1f);
            spdRt.pivot = new Vector2(0f, 1f);
            spdRt.anchoredPosition = new Vector2(28f, -122f);
            spdRt.sizeDelta = new Vector2(350f, 58f);
            ModernUITheme.ApplyGlassCard(spdGroup, ModernUITheme.GlassCardBg, ModernUITheme.BorderSubtle, false, false);

            TextMeshProUGUI speedText = ModernUITheme.CreateTMP(spdGroup.transform, "SpeedText", "0 KM/H", new Vector2(115f, -29f), new Vector2(190f, 40f), 26f, ModernUITheme.AccentGold, font, TextAlignmentOptions.MidlineLeft);

            GameObject gaugeBg = new GameObject("SpeedGaugeBg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gaugeBg.transform.SetParent(spdGroup.transform, false);
            RectTransform gbRt = gaugeBg.GetComponent<RectTransform>();
            gbRt.anchoredPosition = new Vector2(262f, -29f);
            gbRt.sizeDelta = new Vector2(124f, 14f);
            Image gbImg = gaugeBg.GetComponent<Image>();
            gbImg.sprite = ModernUITheme.PillSprite;
            gbImg.type = Image.Type.Sliced;
            gbImg.color = new Color(0.05f, 0.08f, 0.14f, 0.95f);

            GameObject gaugeObj = new GameObject("SpeedGauge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gaugeObj.transform.SetParent(gaugeBg.transform, false);
            RectTransform gRt = gaugeObj.GetComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero; gRt.anchorMax = Vector2.one; gRt.offsetMin = Vector2.zero; gRt.offsetMax = Vector2.zero;
            Image gaugeFill = gaugeObj.GetComponent<Image>();
            gaugeFill.sprite = ModernUITheme.PillSprite;
            gaugeFill.type = Image.Type.Filled;
            gaugeFill.fillMethod = Image.FillMethod.Horizontal;
            gaugeFill.color = ModernUITheme.AccentCyan;

            spdGroup.SetActive(false);

            // 3. Position Badge & Lap Counter (Top Right Glass Card)
            GameObject rankGroup = new GameObject("Rank_Group", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rankGroup.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform rgRt = rankGroup.GetComponent<RectTransform>();
            rgRt.anchorMin = new Vector2(1f, 1f);
            rgRt.anchorMax = new Vector2(1f, 1f);
            rgRt.pivot = new Vector2(1f, 1f);
            rgRt.anchoredPosition = new Vector2(-28f, -24f);
            rgRt.sizeDelta = new Vector2(300f, 82f);
            ModernUITheme.ApplyGlassCard(rankGroup, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.55f), false, true);

            GameObject badgeBgObj = new GameObject("BadgeBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            badgeBgObj.transform.SetParent(rankGroup.transform, false);
            RectTransform bbgRt = badgeBgObj.GetComponent<RectTransform>();
            bbgRt.anchoredPosition = new Vector2(-62f, -41f);
            bbgRt.sizeDelta = new Vector2(104f, 60f);
            Image badgeBg = badgeBgObj.GetComponent<Image>();
            badgeBg.sprite = ModernUITheme.GlassCardSprite;
            badgeBg.type = Image.Type.Sliced;
            badgeBg.color = ModernUITheme.AccentGold;

            TextMeshProUGUI rankText = ModernUITheme.CreateTMP(badgeBgObj.transform, "RankBadgeText", "1ST", Vector2.zero, new Vector2(104f, 60f), 32f, new Color(0.08f, 0.10f, 0.16f), font);

            TextMeshProUGUI lapText = ModernUITheme.CreateTMP(rankGroup.transform, "LapCounterText", "VÒNG 1 / 3", new Vector2(-202f, -41f), new Vector2(150f, 40f), 20f, ModernUITheme.AccentCyan, font, TextAlignmentOptions.MidlineRight);

            rankGroup.SetActive(false);

            // 4. Item Weapon Slot (Bottom Left Glass Frame)
            GameObject itemGroup = new GameObject("ItemSlot_Group", typeof(RectTransform), typeof(CanvasGroup));
            itemGroup.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform itRt = itemGroup.GetComponent<RectTransform>();
            itRt.anchorMin = new Vector2(0f, 0f);
            itRt.anchorMax = new Vector2(0f, 0f);
            itRt.pivot = new Vector2(0f, 0f);
            itRt.anchoredPosition = new Vector2(28f, 28f);
            itRt.sizeDelta = new Vector2(148f, 152f);
            CanvasGroup itemCg = itemGroup.GetComponent<CanvasGroup>();

            GameObject itemBoxBg = new GameObject("ItemBoxBg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            itemBoxBg.transform.SetParent(itemGroup.transform, false);
            RectTransform ibRt = itemBoxBg.GetComponent<RectTransform>();
            ibRt.sizeDelta = new Vector2(124f, 124f);
            ibRt.anchoredPosition = new Vector2(74f, 82f);
            ModernUITheme.ApplyGlassCard(itemBoxBg, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentCyan.r, ModernUITheme.AccentCyan.g, ModernUITheme.AccentCyan.b, 0.65f), false, true);

            GameObject iconObj = new GameObject("ItemIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.transform.SetParent(itemBoxBg.transform, false);
            RectTransform icRt = iconObj.GetComponent<RectTransform>();
            icRt.sizeDelta = new Vector2(76f, 76f);
            Image iconImg = iconObj.GetComponent<Image>();
            Sprite rocketSpr = LoadSpriteSafe($"{SPRITES_DIR}/Rocket_Missile.png");
            Sprite oilSpr = LoadSpriteSafe($"{SPRITES_DIR}/Oil_Slick.png");
            Sprite nitroSpr = LoadSpriteSafe($"{SPRITES_DIR}/Nitro_Flame.png") ?? rocketSpr;
            iconImg.sprite = rocketSpr;
            iconImg.preserveAspect = true;

            ModernUITheme.CreatePillBadge(itemGroup.transform, "ItemInstructionPill", "SPACE: DÙNG", new Vector2(74f, 12f), new Vector2(132f, 26f),
                ModernUITheme.AccentGold, ModernUITheme.AccentGold, font, out TextMeshProUGUI itemInst, 13f);
            itemInst.gameObject.name = "ItemInstruction";
            itemGroup.SetActive(false);

            // 5. Center Big Announcement
            GameObject announceObj = new GameObject("AnnouncementPanel", typeof(RectTransform));
            announceObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform anRt = announceObj.GetComponent<RectTransform>();
            anRt.sizeDelta = new Vector2(600f, 150f);
            anRt.anchoredPosition = new Vector2(0f, 150f);
            TextMeshProUGUI announceTxt = ModernUITheme.CreateTMP(announceObj.transform, "AnnouncementText", "3", Vector2.zero, new Vector2(600f, 150f), 80f, ModernUITheme.AccentGold, font);
            announceObj.SetActive(false);

            // 6. Kill Feed Container (Top Right below rank)
            GameObject kfObj = new GameObject("KillFeedContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
            kfObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform kfRt = kfObj.GetComponent<RectTransform>();
            kfRt.anchorMin = new Vector2(1f, 1f);
            kfRt.anchorMax = new Vector2(1f, 1f);
            kfRt.pivot = new Vector2(1f, 1f);
            kfRt.anchoredPosition = new Vector2(-28f, -120f);
            kfRt.sizeDelta = new Vector2(360f, 220f);
            VerticalLayoutGroup kfVlg = kfObj.GetComponent<VerticalLayoutGroup>();
            kfVlg.childAlignment = TextAnchor.UpperRight;
            kfVlg.childControlWidth = false;
            kfVlg.childControlHeight = false;
            kfVlg.spacing = 8f;

            // 7. PostRace Results Panel (Modern Glass Podium Modal + Full-Screen Scrim)
            GameObject resultsObj = new GameObject("PostRaceResultsPanel", typeof(RectTransform));
            resultsObj.transform.SetParent(hudCanvasObj.transform, false);
            RectTransform resRt = resultsObj.GetComponent<RectTransform>();
            resRt.sizeDelta = new Vector2(940f, 620f);
            resRt.anchoredPosition = Vector2.zero;
            ModernUITheme.CreateFullScreenScrim(resultsObj.transform, "ScrimBackdrop", 0.88f).GetComponent<RectTransform>().sizeDelta = new Vector2(5000, 5000);
            GameObject resFrame = new GameObject("DialogFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            resFrame.transform.SetParent(resultsObj.transform, false);
            RectTransform rfRt = resFrame.GetComponent<RectTransform>();
            rfRt.anchorMin = Vector2.zero; rfRt.anchorMax = Vector2.one; rfRt.offsetMin = Vector2.zero; rfRt.offsetMax = Vector2.zero;
            ModernUITheme.ApplyGlassCard(resFrame, ModernUITheme.GlassPanelBg, new Color(ModernUITheme.AccentGold.r, ModernUITheme.AccentGold.g, ModernUITheme.AccentGold.b, 0.58f), false, true);

            ModernUITheme.CreateTMP(resultsObj.transform, "ResultsTitle", "KẾT QUẢ CHẶNG ĐUA (FINAL RESULTS)", new Vector2(0, 272), new Vector2(880, 42), 24, ModernUITheme.AccentGold, font);
            ModernUITheme.CreateAccentDivider(resultsObj.transform, "ResultsDiv", new Vector2(0, 244), new Vector2(880, 2), ModernUITheme.BorderSubtle);

            // Column Header Bar
            GameObject headerBar = new GameObject("TableHeader", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            headerBar.transform.SetParent(resultsObj.transform, false);
            RectTransform hbRt = headerBar.GetComponent<RectTransform>();
            hbRt.anchoredPosition = new Vector2(0, 218);
            hbRt.sizeDelta = new Vector2(880, 32);
            ModernUITheme.ApplyGlassCard(headerBar, ModernUITheme.GlassInputBg, ModernUITheme.BorderSubtle, true, false);
            ModernUITheme.CreateTMP(headerBar.transform, "ColRank", "HẠNG", new Vector2(-365, 0), new Vector2(95, 26), 13, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateTMP(headerBar.transform, "ColName", "TAY ĐUA", new Vector2(-120, 0), new Vector2(360, 26), 13, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineLeft);
            ModernUITheme.CreateTMP(headerBar.transform, "ColTime", "THỜI GIAN ĐÍCH", new Vector2(165, 0), new Vector2(180, 26), 13, ModernUITheme.TextSecondary, font);
            ModernUITheme.CreateTMP(headerBar.transform, "ColKills", "HẠ GỤC", new Vector2(345, 0), new Vector2(130, 26), 13, ModernUITheme.TextSecondary, font, TextAlignmentOptions.MidlineRight);

            GameObject rowsContainer = new GameObject("RowsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
            rowsContainer.transform.SetParent(resultsObj.transform, false);
            RectTransform rowsRt = rowsContainer.GetComponent<RectTransform>();
            rowsRt.anchoredPosition = new Vector2(0, 14);
            rowsRt.sizeDelta = new Vector2(880, 366);
            VerticalLayoutGroup rVlg = rowsContainer.GetComponent<VerticalLayoutGroup>();
            rVlg.childControlWidth = true;
            rVlg.childControlHeight = false;
            rVlg.childForceExpandWidth = true;
            rVlg.spacing = 6;

            GameObject btnRematch = ModernUITheme.CreateModernButton(resultsObj.transform, "RematchBtn", "CHƠI LẠI (TIẾP TỤC)", new Vector2(-290, -268), new Vector2(260, 48), ModernUITheme.AccentEmerald, font, 15f, true).gameObject;
            GameObject btnChangeTrack = ModernUITheme.CreateModernButton(resultsObj.transform, "ChangeTrackBtn", "ĐỔI BẢN ĐỒ", new Vector2(0, -268), new Vector2(260, 48), ModernUITheme.AccentPurple, font, 15f).gameObject;
            GameObject btnLobby = ModernUITheme.CreateModernButton(resultsObj.transform, "BackToLobbyBtn", "THOÁT RA MENU", new Vector2(290, -268), new Vector2(260, 48), ModernUITheme.AccentCoral, font, 15f).gameObject;

            resultsObj.SetActive(false);

            // Wire PlayerHUDController
            if (hud != null)
            {
                SerializedObject hudSo = new SerializedObject(hud);
                SafeSetObjectRef(hudSo, "hpSlider", hpSlider);
                SafeSetObjectRef(hudSo, "hpFillImage", hpFillImg);
                SafeSetObjectRef(hudSo, "hpText", hpText);
                SafeSetObjectRef(hudSo, "hpWarningGlow", hpGlowImg);
                SafeSetObjectRef(hudSo, "speedKmhText", speedText);
                SafeSetObjectRef(hudSo, "speedGaugeFill", gaugeFill);
                SafeSetObjectRef(hudSo, "rankBadgeText", rankText);
                SafeSetObjectRef(hudSo, "rankBadgeBackground", badgeBg);
                SafeSetObjectRef(hudSo, "lapCounterText", lapText);
                SafeSetObjectRef(hudSo, "itemIconImage", iconImg);
                SafeSetObjectRef(hudSo, "itemSlotCanvasGroup", itemCg);
                SafeSetObjectRef(hudSo, "itemInstructionText", itemInst);
                SafeSetObjectRef(hudSo, "rocketIcon", rocketSpr);
                SafeSetObjectRef(hudSo, "oilSlickIcon", oilSpr);
                SafeSetObjectRef(hudSo, "nitroIcon", nitroSpr);
                SafeSetObjectRef(hudSo, "announcementPanel", announceObj);
                SafeSetObjectRef(hudSo, "announcementText", announceTxt);
                SafeSetObjectRef(hudSo, "killFeedContainer", kfObj.transform);
                if (killFeedPrefab != null)
                {
                    SafeSetObjectRef(hudSo, "killFeedItemPrefab", killFeedPrefab);
                }
                hudSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Wire PostRaceUI
            if (postRace != null)
            {
                SerializedObject prSo = new SerializedObject(postRace);
                SafeSetObjectRef(prSo, "resultsPanel", resultsObj);
                SafeSetObjectRef(prSo, "rowsContainer", rowsContainer.transform);
                if (rowPrefab != null)
                {
                    SafeSetObjectRef(prSo, "rowPrefab", rowPrefab);
                }
                SafeSetObjectRef(prSo, "rematchButton", btnRematch.GetComponent<Button>());
                SafeSetObjectRef(prSo, "changeTrackButton", btnChangeTrack.GetComponent<Button>());
                SafeSetObjectRef(prSo, "backToLobbyButton", btnLobby.GetComponent<Button>());
                prSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        #endregion
    }
}
