using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Worlzz.AI;
using Worlzz.Car;
using Worlzz.GameModes;
using Worlzz.Race;

namespace Worlzz.Environment
{
    /// <summary>
    /// Quản lý Môi trường, Chủ đề Đồ họa, Hiệu ứng Thời tiết & Vật lý Địa hình cho toàn bộ 10 Bản đồ:
    /// - Tự động nhận diện bản đồ đang chọn từ TrackDatabase (City, Sunset Bay, Neon Expressway, Industrial,
    ///   Desert Canyon, Arctic Glacier, Grand Prix F1, Cyberpunk Highway, Volcano Ring, Battle Colosseum).
    /// - Biến đổi màu sắc mặt đường nhựa/băng/đá đỏ/từ trường, gờ giảm tốc Curbs, lề đường phụ, nền sân và ánh sáng Light2D.
    /// - Sinh hiệu ứng thời tiết hạt 2D (Tuyết rơi Bắc Cực, Bão cát Sa mạc, Tàn lửa Núi lửa, Mưa ánh sáng Neon).
    /// - Áp dụng hệ số vật lý mặt đường (tốc độ & độ trượt băng/cát) lên toàn bộ xe đua trên sân.
    /// </summary>
    public class TrackEnvironmentManager : MonoBehaviour
    {
        public static TrackEnvironmentManager Instance { get; private set; }

        public TrackMetadata CurrentAppliedTrack { get; private set; }

        private ParticleSystem weatherParticleSystem;
        private float nextCarPhysicsSyncTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            TrackMetadata activeMeta = TrackDatabase.GetActiveOrSceneDefaultTrack(sceneName);
            ApplyTrackMetadata(activeMeta);
            EnsureStrategicBoostPads();
        }

        private void Update()
        {
            if (CurrentAppliedTrack == null) return;

            // Giữ hệ thống hạt thời tiết đi theo Camera chính
            if (weatherParticleSystem != null && UnityEngine.Camera.main != null)
            {
                Vector3 camPos = UnityEngine.Camera.main.transform.position;
                weatherParticleSystem.transform.position = new Vector3(camPos.x, camPos.y, -2f);
            }

            // Đồng bộ thông số vật lý mặt đường cho các xe vừa spawn vào trận
            if (Time.time >= nextCarPhysicsSyncTime)
            {
                nextCarPhysicsSyncTime = Time.time + 1.0f;
                ApplySurfacePhysicsToAllCars(CurrentAppliedTrack);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ApplyTrackTheme(string trackId)
        {
            TrackDatabase.ActiveTrackId = trackId;
            TrackMetadata meta = TrackDatabase.GetTrackById(trackId);
            ApplyTrackMetadata(meta);
        }

        public void ApplyTrackMetadata(TrackMetadata meta)
        {
            if (meta == null) return;
            CurrentAppliedTrack = meta;

            // 1. Cập nhật màu nền Camera chính & Camera Minimap
            var allCameras = FindObjectsByType<UnityEngine.Camera>(FindObjectsSortMode.None);
            foreach (var cam in allCameras)
            {
                if (cam == null) continue;
                if (cam.name.Contains("Minimap"))
                {
                    cam.backgroundColor = Color.Lerp(meta.backgroundColor, Color.black, 0.35f);
                }
                else
                {
                    cam.backgroundColor = meta.backgroundColor;
                }
            }

            // 2. Cập nhật tấm thảm nền sân (Background_Grass / Background_Backdrop)
            var allRenderers = FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);
            foreach (var sr in allRenderers)
            {
                if (sr == null) continue;
                if (sr.name.StartsWith("Background_"))
                {
                    // Nếu là bản đồ gốc Grand Prix (track_03_grand_prix), giữ nguyên màu cỏ tự nhiên trắng (1,1,1)
                    if (meta.trackId == "track_03_grand_prix" || meta.trackId == "track_01_city" || meta.trackId == "track_02_industrial")
                    {
                        sr.color = Color.white;
                    }
                    else
                    {
                        sr.color = Color.Lerp(Color.white, meta.backgroundColor * 1.6f, 0.75f);
                    }
                }
            }

            // 3. Cập nhật Ánh sáng toàn cục Light2D
            var allLights = FindObjectsByType<Light2D>(FindObjectsSortMode.None);
            foreach (var l in allLights)
            {
                if (l != null && l.lightType == Light2D.LightType.Global)
                {
                    l.color = meta.ambientLightColor;
                    l.intensity = meta.ambientLightIntensity;
                }
            }

            // 4. Cập nhật màu sắc Mặt đường, Gờ giảm tốc Curbs & Lề đường (LineRenderers)
            var lineRenderers = FindObjectsByType<LineRenderer>(FindObjectsSortMode.None);
            foreach (var lr in lineRenderers)
            {
                if (lr == null) continue;
                string lrName = lr.name;

                if (lrName.Contains("Asphalt"))
                {
                    bool hasTex = lr.sharedMaterial != null && lr.sharedMaterial.mainTexture != null;
                    Color targetRoad = hasTex
                        ? Color.Lerp(new Color(0.95f, 0.95f, 0.95f, 1f), meta.themeColor, 0.18f)
                        : meta.roadColor;

                    lr.startColor = targetRoad;
                    lr.endColor = targetRoad;
                    if (lr.sharedMaterial != null)
                    {
                        lr.sharedMaterial.color = targetRoad;
                    }
                }
                else if (lrName.Contains("Curb"))
                {
                    bool hasTex = lr.sharedMaterial != null && lr.sharedMaterial.mainTexture != null;
                    Color targetCurb = hasTex
                        ? Color.Lerp(Color.white, meta.curbColor, 0.25f)
                        : meta.curbColor;

                    lr.startColor = targetCurb;
                    lr.endColor = targetCurb;
                    if (lr.sharedMaterial != null)
                    {
                        lr.sharedMaterial.color = targetCurb;
                    }
                }
                else if (lrName.Contains("Shoulder"))
                {
                    lr.startColor = meta.shoulderColor;
                    lr.endColor = meta.shoulderColor;
                    if (lr.sharedMaterial != null)
                    {
                        lr.sharedMaterial.color = meta.shoulderColor;
                    }
                }
            }

            // 5. Khởi tạo Hiệu ứng Thời tiết Hạt 2D (Tuyết, Bão cát, Tàn lửa, Mưa Neon)
            ConfigureWeatherParticles(meta.weatherType, meta.themeColor);

            // 6. Áp dụng Vật lý Mặt đường cho toàn bộ xe
            ApplySurfacePhysicsToAllCars(meta);

            Debug.Log($"[TrackEnvironmentManager] 🌍 Đã kích hoạt Chủ đề Bản đồ: {meta.displayName} ({meta.themeName}) | Speed={meta.surfaceSpeedMultiplier:F2}x, Drift={meta.surfaceDriftMultiplier:F2}x, Weather={meta.weatherType}");
        }

        private void ApplySurfacePhysicsToAllCars(TrackMetadata meta)
        {
            if (meta == null) return;
            var cars = FindObjectsByType<TopDownCarController>(FindObjectsSortMode.None);
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] != null)
                {
                    cars[i].SetTrackBasePhysics(meta.surfaceSpeedMultiplier, meta.surfaceDriftMultiplier);
                }
            }
        }

        private void ConfigureWeatherParticles(TrackWeatherType weather, Color themeCol)
        {
            if (weather == TrackWeatherType.Clear)
            {
                if (weatherParticleSystem != null)
                {
                    weatherParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                return;
            }

            if (weatherParticleSystem == null)
            {
                GameObject wpObj = new GameObject("TrackWeatherParticles");
                wpObj.transform.SetParent(transform, false);
                weatherParticleSystem = wpObj.AddComponent<ParticleSystem>();

                var renderer = wpObj.GetComponent<ParticleSystemRenderer>();
                Shader pShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
                if (pShader != null)
                {
                    renderer.material = new Material(pShader);
                }
                renderer.sortingOrder = 25;
            }

            weatherParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = weatherParticleSystem.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.startLifetime = 3.2f;

            var emission = weatherParticleSystem.emission;
            emission.rateOverTime = 35f;

            var shape = weatherParticleSystem.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 22f, 1f);

            var vel = weatherParticleSystem.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;

            switch (weather)
            {
                case TrackWeatherType.SnowBlizzard:
                    main.startColor = new Color(0.92f, 0.98f, 1f, 0.75f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
                    vel.x = new ParticleSystem.MinMaxCurve(-3.5f, -1.5f);
                    vel.y = new ParticleSystem.MinMaxCurve(-4.5f, -2.0f);
                    break;

                case TrackWeatherType.Sandstorm:
                    main.startColor = new Color(0.95f, 0.78f, 0.42f, 0.55f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                    vel.x = new ParticleSystem.MinMaxCurve(5.0f, 9.0f);
                    vel.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.0f);
                    break;

                case TrackWeatherType.VolcanoEmbers:
                    main.startColor = new Color(1f, 0.42f, 0.1f, 0.85f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                    vel.x = new ParticleSystem.MinMaxCurve(-1.5f, 2.5f);
                    vel.y = new ParticleSystem.MinMaxCurve(1.8f, 4.5f);
                    break;

                case TrackWeatherType.NeonRain:
                case TrackWeatherType.CyberMatrix:
                    main.startColor = new Color(themeCol.r, themeCol.g, themeCol.b, 0.65f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
                    vel.x = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
                    vel.y = new ParticleSystem.MinMaxCurve(-6.0f, -3.5f);
                    break;

                default: // TropicalSun / IndustrialSmog
                    main.startColor = new Color(1f, 0.92f, 0.65f, 0.45f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
                    vel.x = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
                    vel.y = new ParticleSystem.MinMaxCurve(-1.2f, 0.8f);
                    break;
            }

            weatherParticleSystem.Play();
        }

        /// <summary>
        /// Đảm bảo mọi bản đồ đua đều có ít nhất 5 Dải Tăng Tốc (SpeedBoostPad) đặt chuẩn theo hướng đường đua.
        /// </summary>
        public void EnsureStrategicBoostPads()
        {
            var existingPads = FindObjectsByType<SpeedBoostPad>(FindObjectsSortMode.None);
            if (existingPads != null && existingPads.Length >= 4) return;

            TrackWaypoints wpComp = FindAnyObjectByType<TrackWaypoints>();
            if (wpComp == null || wpComp.WaypointCount < 6) return;

            GameObject padRoot = new GameObject("Runtime_SpeedBoostPads");
            padRoot.transform.SetParent(transform, false);

            int count = wpComp.WaypointCount;
            float[] fractions = new float[] { 0.08f, 0.26f, 0.46f, 0.66f, 0.86f };

            for (int i = 0; i < fractions.Length; i++)
            {
                int idx = Mathf.FloorToInt(fractions[i] * count) % count;
                int nextIdx = (idx + 1) % count;
                Transform wpCurr = wpComp.GetWaypoint(idx);
                Transform wpNext = wpComp.GetWaypoint(nextIdx);
                if (wpCurr == null || wpNext == null) continue;

                Vector3 pos = Vector3.Lerp(wpCurr.position, wpNext.position, 0.35f);
                Vector3 fwd = (wpNext.position - wpCurr.position).normalized;
                float angle = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg;

                GameObject padObj = new GameObject($"SpeedBoostPad_{i + 1:D2}");
                padObj.transform.SetParent(padRoot.transform, false);
                padObj.transform.position = new Vector3(pos.x, pos.y, -0.02f);
                padObj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                padObj.transform.localScale = new Vector3(1.6f, 1.6f, 1f);

                var sr = padObj.AddComponent<SpriteRenderer>();
                sr.sprite = SpeedBoostPad.GetOrCreateProceduralPadSprite();
                sr.sortingOrder = -7;

                var bc = padObj.AddComponent<BoxCollider2D>();
                bc.isTrigger = true;
                bc.size = new Vector2(4.0f, 2.2f);

                padObj.AddComponent<SpeedBoostPad>();
            }
        }
    }
}
