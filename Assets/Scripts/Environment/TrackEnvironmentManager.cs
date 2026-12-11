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
    ///   Desert Canyon, Arctic Glacier, Grand Prix Speedway, Cyber Highway, Volcano Ring, Battle Colosseum).
    /// - Biến đổi màu sắc mặt đường nhựa/băng/đá đỏ/từ trường, gờ giảm tốc Curbs, lề đường phụ, nền sân và ánh sáng Light2D.
    /// - Sinh hiệu ứng thời tiết hạt 2D (Tuyết rơi Bắc Cực, Bão cát Sa mạc, Tàn lửa Núi lửa, Mưa ánh sáng Neon).
    /// - Tạo cảnh quan, cổng ánh sáng, cột lửa/băng và layout riêng (Boost Ring Đấu Trường / Cyber Boost Lanes) cho từng đường đua.
    /// - Áp dụng hệ số vật lý mặt đường (tốc độ & độ trượt băng/cát) lên toàn bộ xe đua trên sân.
    /// </summary>
    public class TrackEnvironmentManager : MonoBehaviour
    {
        public static TrackEnvironmentManager Instance { get; private set; }

        public TrackMetadata CurrentAppliedTrack { get; private set; }

        private float nextCarPhysicsSyncTime;
        private GameObject themedPropsRoot;
        private GameObject weatherParticleRoot;
        private Transform weatherAnchorCam;
        private static Sprite cachedPropCircleSprite;
        private static Texture2D cachedParticleTex;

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
            var allCameras = FindObjectsByType<UnityEngine.Camera>();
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
            bool isDefaultSceneTheme = meta.trackId == "track_03_grand_prix"
                || meta.trackId == "track_01_city"
                || meta.trackId == "track_02_industrial";

            var allRenderers = FindObjectsByType<SpriteRenderer>();
            foreach (var sr in allRenderers)
            {
                if (sr == null) continue;
                if (sr.name.StartsWith("Background_"))
                {
                    if (isDefaultSceneTheme)
                    {
                        sr.color = Color.white;
                    }
                    else
                    {
                        Color tint = meta.backgroundColor * 1.45f;
                        tint.a = 1f;
                        sr.color = Color.Lerp(Color.white, tint, 0.58f);
                    }
                }
            }

            // 3. Cập nhật Ánh sáng toàn cục Light2D
            var allLights = FindObjectsByType<Light2D>();
            foreach (var l in allLights)
            {
                if (l != null && l.lightType == Light2D.LightType.Global)
                {
                    l.color = meta.ambientLightColor;
                    l.intensity = meta.ambientLightIntensity;
                }
            }

            // 4. Cập nhật màu sắc Mặt đường, Gờ giảm tốc Curbs & Lề đường (LineRenderers)
            var lineRenderers = FindObjectsByType<LineRenderer>();
            foreach (var lr in lineRenderers)
            {
                if (lr == null) continue;
                string lrName = lr.name;

                if (lrName.Contains("Asphalt"))
                {
                    bool hasTex = lr.sharedMaterial != null && lr.sharedMaterial.mainTexture != null;
                    Color targetRoad = hasTex
                        ? Color.Lerp(new Color(0.95f, 0.95f, 0.95f, 1f), meta.themeColor, isDefaultSceneTheme ? 0.14f : 0.24f)
                        : meta.roadColor;
                    targetRoad.a = 1f;

                    lr.startColor = targetRoad;
                    lr.endColor = targetRoad;
                    if (Application.isPlaying && lr.material != null)
                    {
                        lr.material.color = targetRoad;
                    }
                }
                else if (lrName.Contains("Curb"))
                {
                    bool hasTex = lr.sharedMaterial != null && lr.sharedMaterial.mainTexture != null;
                    Color targetCurb = hasTex
                        ? Color.Lerp(Color.white, meta.curbColor, isDefaultSceneTheme ? 0.15f : 0.72f)
                        : meta.curbColor;
                    targetCurb.a = 1f;

                    lr.startColor = targetCurb;
                    lr.endColor = targetCurb;
                    if (Application.isPlaying && lr.material != null)
                    {
                        lr.material.color = targetCurb;
                    }
                }
                else if (lrName.Contains("Shoulder"))
                {
                    lr.startColor = meta.shoulderColor;
                    lr.endColor = meta.shoulderColor;
                    if (Application.isPlaying && lr.material != null)
                    {
                        lr.material.color = meta.shoulderColor;
                    }
                }
            }

            // 5. Áp dụng Vật lý Mặt đường cho toàn bộ xe
            ApplySurfacePhysicsToAllCars(meta);

            // 6. Sinh hiệu ứng thời tiết hạt 2D (Tuyết / Cát / Tàn lửa / Mưa Neon)
            EnsureWeatherParticles(meta);

            // 7. Tạo đạo cụ cảnh quan & điểm nhấn bố cục riêng cho từng đường đua / Đấu trường Colosseum
            EnsureThemedTrackGeometryAndProps(meta);

            Debug.Log($"[TrackEnvironmentManager] 🌍 Đã kích hoạt Chủ đề Bản đồ: {meta.displayName} ({meta.themeName}) | Speed={meta.surfaceSpeedMultiplier:F2}x, Drift={meta.surfaceDriftMultiplier:F2}x, Weather={meta.weatherType}");
        }

        private void LateUpdate()
        {
            if (weatherParticleRoot != null)
            {
                if (weatherAnchorCam == null && UnityEngine.Camera.main != null)
                {
                    weatherAnchorCam = UnityEngine.Camera.main.transform;
                }
                if (weatherAnchorCam != null)
                {
                    weatherParticleRoot.transform.position = new Vector3(weatherAnchorCam.position.x, weatherAnchorCam.position.y, -1f);
                }
            }
        }

        private void EnsureWeatherParticles(TrackMetadata meta)
        {
            if (weatherParticleRoot != null)
            {
                Destroy(weatherParticleRoot);
                weatherParticleRoot = null;
            }
            if (!Application.isPlaying || meta == null || meta.weatherType == TrackWeatherType.Clear) return;

            weatherParticleRoot = new GameObject($"WeatherVFX_{meta.weatherType}");
            weatherParticleRoot.transform.SetParent(transform, false);

            ParticleSystem ps = weatherParticleRoot.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;

            var emission = ps.emission;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(38f, 24f, 1f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;

            switch (meta.weatherType)
            {
                case TrackWeatherType.SnowBlizzard:
                    main.startLifetime = 2.6f;
                    main.startSpeed = 1.2f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
                    main.startColor = new Color(0.95f, 0.98f, 1f, 0.55f);
                    emission.rateOverTime = 45f;
                    vel.x = new ParticleSystem.MinMaxCurve(-4.5f, -2.0f);
                    vel.y = new ParticleSystem.MinMaxCurve(-5.0f, -2.5f);
                    break;
                case TrackWeatherType.Sandstorm:
                    main.startLifetime = 1.8f;
                    main.startSpeed = 3.0f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                    main.startColor = new Color(0.95f, 0.78f, 0.45f, 0.28f);
                    emission.rateOverTime = 40f;
                    vel.x = new ParticleSystem.MinMaxCurve(-8.0f, -4.5f);
                    vel.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
                    break;
                case TrackWeatherType.NeonRain:
                    main.startLifetime = 1.2f;
                    main.startSpeed = 2.0f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.20f);
                    main.startColor = new Color(0.25f, 0.90f, 1f, 0.42f);
                    emission.rateOverTime = 50f;
                    vel.x = new ParticleSystem.MinMaxCurve(-2.2f, -1.2f);
                    vel.y = new ParticleSystem.MinMaxCurve(-9.0f, -6.0f);
                    break;
                case TrackWeatherType.CyberMatrix:
                    main.startLifetime = 2.0f;
                    main.startSpeed = 0.8f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
                    main.startColor = new Color(0.15f, 1f, 0.95f, 0.48f);
                    emission.rateOverTime = 36f;
                    vel.x = 0f;
                    vel.y = new ParticleSystem.MinMaxCurve(-4.0f, -2.0f);
                    break;
                case TrackWeatherType.VolcanoEmbers:
                    main.startLifetime = 2.2f;
                    main.startSpeed = 1.5f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.1f, 0.72f), new Color(1f, 0.85f, 0.25f, 0.55f));
                    emission.rateOverTime = 42f;
                    vel.x = new ParticleSystem.MinMaxCurve(-1.5f, 2.2f);
                    vel.y = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
                    break;
                case TrackWeatherType.IndustrialSmog:
                    main.startLifetime = 3.0f;
                    main.startSpeed = 0.5f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
                    main.startColor = new Color(0.60f, 0.55f, 0.42f, 0.14f);
                    emission.rateOverTime = 16f;
                    vel.x = new ParticleSystem.MinMaxCurve(-1.2f, 0.8f);
                    vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
                    break;
                case TrackWeatherType.TropicalSun:
                default:
                    main.startLifetime = 3.2f;
                    main.startSpeed = 0.3f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.32f);
                    main.startColor = new Color(1f, 0.92f, 0.55f, 0.26f);
                    emission.rateOverTime = 14f;
                    vel.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
                    vel.y = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
                    break;
            }

            if (weatherParticleRoot.TryGetComponent<ParticleSystemRenderer>(out var psr))
            {
                psr.sortingOrder = 15;
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    Material mat = new Material(sh);
                    mat.mainTexture = GetOrCreateSoftParticleTexture();
                    psr.sharedMaterial = mat;
                }
            }
        }

        private void EnsureThemedTrackGeometryAndProps(TrackMetadata meta)
        {
            if (themedPropsRoot != null)
            {
                Destroy(themedPropsRoot);
                themedPropsRoot = null;
            }
            if (!Application.isPlaying || meta == null) return;

            TrackWaypoints wpComp = FindAnyObjectByType<TrackWaypoints>();
            if (wpComp == null || wpComp.WaypointCount < 6) return;

            themedPropsRoot = new GameObject($"TrackProps_{meta.trackId}");
            themedPropsRoot.transform.SetParent(transform, false);

            int wpCount = wpComp.WaypointCount;
            Sprite circleSpr = GetOrCreatePropCircleSprite();

            // Đặt trụ ánh sáng / đá / băng / đuốc dọc hai bên ngoài lề đường (cách tim >= 8.8m để không bao giờ chắn đường đua)
            Color primaryAccent = meta.curbColor;
            Color secondaryAccent = meta.themeColor;
            float outerOffset = 9.0f;
            float propScale = 1.35f;

            if (meta.trackId == "track_04_sunset_bay")
            {
                primaryAccent = new Color(0.18f, 0.82f, 0.35f, 1f);
                secondaryAccent = new Color(1f, 0.72f, 0.22f, 1f);
                propScale = 2.0f;
            }
            else if (meta.trackId == "track_07_arctic_glacier")
            {
                primaryAccent = new Color(0.75f, 0.96f, 1f, 1f);
                secondaryAccent = new Color(0.35f, 0.75f, 1f, 1f);
                propScale = 1.65f;
            }
            else if (meta.trackId == "track_09_volcano_ring" || meta.trackId == "arena_01_colosseum")
            {
                primaryAccent = meta.trackId == "arena_01_colosseum" ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(1f, 0.32f, 0.08f, 1f);
                secondaryAccent = new Color(1f, 0.68f, 0.15f, 1f);
                propScale = 1.55f;
            }

            int step = Mathf.Max(1, wpCount / 14);
            for (int i = 0; i < wpCount; i += step)
            {
                Transform a = wpComp.GetWaypoint(i);
                Transform b = wpComp.GetWaypoint((i + 1) % wpCount);
                if (a == null || b == null) continue;

                Vector2 dir = ((Vector2)(b.position - a.position)).normalized;
                Vector2 normal = new Vector2(-dir.y, dir.x);
                int side = ((i / step) % 2 == 0) ? 1 : -1;
                Vector3 propPos = a.position + (Vector3)(normal * (outerOffset * side));

                CreateAmbientTrackProp(themedPropsRoot.transform, $"SideProp_{i:D2}", propPos, propScale, primaryAccent, secondaryAccent, circleSpr);

                // Với Cyber Highway / Neon Express: thêm cặp cột đèn laser 2 bên cổng đường đua
                if (meta.trackId == "track_08_cyber_highway" || meta.trackId == "track_05_neon_express")
                {
                    Vector3 oppPos = a.position - (Vector3)(normal * (outerOffset * side));
                    CreateAmbientTrackProp(themedPropsRoot.transform, $"GatePylon_{i:D2}", oppPos, 1.15f, meta.curbColor, meta.themeColor, circleSpr);
                }
            }

            // Cyber Highway: tăng cường thêm 2 dải tăng tốc điện quang trên đoạn đường chính
            if (meta.trackId == "track_08_cyber_highway")
            {
                CreateBoostPadAtFraction(themedPropsRoot.transform, wpComp, 0.16f, "CyberBoost_A", 1.65f, 0.5f);
                CreateBoostPadAtFraction(themedPropsRoot.transform, wpComp, 0.56f, "CyberBoost_B", 1.65f, 0.5f);
            }

            // Đấu trường Sinh Tử (Battle Colosseum): dựng Vòng Đấu Trường trung tâm + 4 dải tăng tốc chiến thuật quanh tâm
            if (meta.trackId == "arena_01_colosseum")
            {
                Vector3 center = Vector3.zero;
                for (int i = 0; i < wpCount; i++)
                {
                    Transform wp = wpComp.GetWaypoint(i);
                    if (wp != null) center += wp.position;
                }
                center /= Mathf.Max(1, wpCount);

                // Huy hiệu Vòng Tròn Đấu Trường ở chính giữa sân
                CreateAmbientTrackProp(themedPropsRoot.transform, "Colosseum_CenterEmblem", center, 5.2f,
                    new Color(0.95f, 0.72f, 0.14f, 0.35f), new Color(1f, 0.35f, 0.1f, 0.25f), circleSpr, -8);

                for (int q = 0; q < 4; q++)
                {
                    CreateBoostPadAtFraction(themedPropsRoot.transform, wpComp, 0.12f + q * 0.25f, $"ColosseumBoost_{q + 1}", 1.65f, 0.5f);
                }
            }
        }

        private static void CreateBoostPadAtFraction(Transform parent, TrackWaypoints wpComp, float fraction, string padName, float scale = 1.6f, float lerpT = 0.35f)
        {
            if (parent == null || wpComp == null || wpComp.WaypointCount < 4) return;
            int idx = Mathf.FloorToInt(Mathf.Repeat(fraction, 1f) * wpComp.WaypointCount) % wpComp.WaypointCount;
            int nextIdx = (idx + 1) % wpComp.WaypointCount;
            Transform wpCurr = wpComp.GetWaypoint(idx);
            Transform wpNext = wpComp.GetWaypoint(nextIdx);
            if (wpCurr == null || wpNext == null) return;

            Vector3 pos = Vector3.Lerp(wpCurr.position, wpNext.position, lerpT);
            Vector3 fwd = (wpNext.position - wpCurr.position).normalized;
            float angle = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg;

            GameObject padObj = new GameObject(padName);
            padObj.transform.SetParent(parent, false);
            padObj.transform.position = new Vector3(pos.x, pos.y, -0.02f);
            padObj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            padObj.transform.localScale = new Vector3(scale, scale, 1f);

            var sr = padObj.AddComponent<SpriteRenderer>();
            sr.sprite = SpeedBoostPad.GetOrCreateProceduralPadSprite();
            sr.sortingOrder = -7;

            var bc = padObj.AddComponent<BoxCollider2D>();
            bc.isTrigger = true;
            bc.size = new Vector2(4.0f, 2.2f);
            padObj.AddComponent<SpeedBoostPad>();
        }

        private static void CreateAmbientTrackProp(Transform parent, string name, Vector3 pos, float scale, Color coreCol, Color glowCol, Sprite spr, int sortingOrder = -4)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            go.transform.localScale = Vector3.one * scale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.color = coreCol;
            sr.sortingOrder = sortingOrder;

            GameObject glow = new GameObject("Glow");
            glow.transform.SetParent(go.transform, false);
            glow.transform.localScale = Vector3.one * 1.9f;
            var gsr = glow.AddComponent<SpriteRenderer>();
            gsr.sprite = spr;
            gsr.color = new Color(glowCol.r, glowCol.g, glowCol.b, 0.24f);
            gsr.sortingOrder = sortingOrder - 1;
        }

        private static Sprite GetOrCreatePropCircleSprite()
        {
            if (cachedPropCircleSprite != null) return cachedPropCircleSprite;
            Texture2D tex = GetOrCreateSoftParticleTexture();
            cachedPropCircleSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 32f);
            return cachedPropCircleSprite;
        }

        private static Texture2D GetOrCreateSoftParticleTexture()
        {
            if (cachedParticleTex != null) return cachedParticleTex;
            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                    float a = Mathf.Clamp01(1f - d * d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            cachedParticleTex = tex;
            return cachedParticleTex;
        }

        private void ApplySurfacePhysicsToAllCars(TrackMetadata meta)
        {
            if (meta == null) return;
            var cars = FindObjectsByType<TopDownCarController>();
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] != null)
                {
                    cars[i].SetTrackBasePhysics(meta.surfaceSpeedMultiplier, meta.surfaceDriftMultiplier);
                }
            }
        }

        /// <summary>
        /// Đảm bảo mọi bản đồ đua đều có ít nhất 5 Dải Tăng Tốc (SpeedBoostPad) đặt chuẩn theo hướng đường đua.
        /// </summary>
        public void EnsureStrategicBoostPads()
        {
            var existingPads = FindObjectsByType<SpeedBoostPad>();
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
