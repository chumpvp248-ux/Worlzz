using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using Worlzz.AI;
using Worlzz.Audio;
using Worlzz.Camera;
using Worlzz.Car;
using Worlzz.Environment;
using Worlzz.GameModes;
using Worlzz.Network;
using Worlzz.Progression;
using Worlzz.Race;

namespace Worlzz.Gameplay
{
    /// <summary>
    /// Hệ thống Đánh giá Kỹ năng, Combo, Vượt mặt (Overtake), Lách hẹp (Near Miss) & Floating World Popups:
    /// - Lấy cảm hứng từ Burnout / Asphalt / Smashy Road / Mario Kart 8:
    ///   1. Combo Multiplier (x1..x6): Chaining Drift Mini-Turbo, Double Jet, CWW, Vượt mặt, Lách hẹp, Phá thùng, Hạ gục.
    ///   2. Mario Kart 8 Coin Stack (0..10 xu): Nhặt Xu vàng trên đường đua tăng dần Max Speed tới +10%.
    ///   3. Near-Miss Detection: Lách sát đối thủ hoặc cạm bẫy ở tốc độ cao thưởng N2O & điểm phong cách.
    ///   4. Zero-Allocation World Floating Popup Pool: Vẽ pop-up nổi bật trực tiếp trên vị trí xe/sự kiện.
    /// </summary>
    public class RaceStyleAndComboSystem : MonoBehaviour
    {
        public static RaceStyleAndComboSystem Instance { get; private set; }

        public struct FloatingPopup
        {
            public bool active;
            public Vector3 worldPos;
            public string text;
            public Color color;
            public float elapsed;
            public float duration;
            public float scale;
        }

        private const int MAX_POPUPS = 18;
        private const float COMBO_TIMEOUT = 4.2f;

        private readonly FloatingPopup[] popups = new FloatingPopup[MAX_POPUPS];
        public FloatingPopup[] Popups => popups;

        public int ComboCount { get; private set; } = 0;
        public int MaxComboReached { get; private set; } = 0;
        public float ComboTimer { get; private set; } = 0f;
        public int StyleScore { get; private set; } = 0;
        public int MatchCoinsCollected { get; private set; } = 0;
        public int CoinSpeedStacks { get; private set; } = 0; // 0..10 -> +0%..+10% Top Speed
        public int OvertakeCount { get; private set; } = 0;
        public int NearMissCount { get; private set; } = 0;
        public int CrateSmashCount { get; private set; } = 0;

        public float CoinSpeedMultiplier => 1f + Mathf.Clamp(CoinSpeedStacks, 0, 10) * 0.01f;
        public float ComboProgressNormalized => ComboCount > 0 ? Mathf.Clamp01(ComboTimer / COMBO_TIMEOUT) : 0f;

        private TopDownCarController localCar;
        private RaceProgressTracker localTracker;
        private int lastTrackedRank = -1;
        private bool coinsSpawnedForTrack = false;
        private float nextNearMissCheckTime = 0f;
        private float nextBindCheckTime = 0f;

        private readonly Dictionary<ulong, float> nearMissCooldowns = new Dictionary<ulong, float>();
        private static Sprite s_SharedCircleRing;

        public static RaceStyleAndComboSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            RaceStyleAndComboSystem existing = FindAnyObjectByType<RaceStyleAndComboSystem>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject("[RaceStyleAndComboSystem]");
            Instance = go.AddComponent<RaceStyleAndComboSystem>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            TopDownCarController.OnMiniTurboBoostTriggered += HandleMiniTurbo;
            TopDownCarController.OnRocketStartTriggered += HandleRocketStart;
            TopDownCarController.OnCWWBoostTriggered += HandleCWWBoost;
            CarHealthAndCombat.OnPlayerKilledPlayer += HandlePlayerKilled;
        }

        private void OnDisable()
        {
            TopDownCarController.OnMiniTurboBoostTriggered -= HandleMiniTurbo;
            TopDownCarController.OnRocketStartTriggered -= HandleRocketStart;
            TopDownCarController.OnCWWBoostTriggered -= HandleCWWBoost;
            CarHealthAndCombat.OnPlayerKilledPlayer -= HandlePlayerKilled;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (localCar == null && Time.unscaledTime >= nextBindCheckTime)
            {
                nextBindCheckTime = Time.unscaledTime + 0.35f;
                BindLocalCar();
            }

            if (!coinsSpawnedForTrack && TrackWaypoints.Instance != null && TrackWaypoints.Instance.WaypointCount >= 8)
            {
                coinsSpawnedForTrack = true;
                SpawnTrackCoinsAlongWaypoints();
            }

            // Update Popups pool
            float dt = Time.deltaTime;
            for (int i = 0; i < MAX_POPUPS; i++)
            {
                if (!popups[i].active) continue;
                popups[i].elapsed += dt;
                popups[i].worldPos.y += dt * 1.45f;
                if (popups[i].elapsed >= popups[i].duration)
                {
                    popups[i].active = false;
                }
            }

            // Decay combo timer
            if (ComboCount > 0)
            {
                ComboTimer -= dt;
                if (ComboTimer <= 0f)
                {
                    ComboCount = 0;
                    ComboTimer = 0f;
                }
            }

            if (localCar == null) return;

            bool isRacing = RaceManager.Instance == null || RaceManager.Instance.CanDrive;
            if (!isRacing) return;

            // Detect Overtakes
            if (localTracker != null && !localTracker.IsFinished)
            {
                int curRank = localTracker.CurrentRank;
                if (lastTrackedRank > 0 && curRank < lastTrackedRank && localCar.CurrentSpeed > 8f)
                {
                    OvertakeCount++;
                    RegisterStyleAction(localCar.transform.position + Vector3.up * 0.9f, "VƯỢT MẶT! +10% N2O", new Color(0.2f, 1f, 0.55f), 120, 10f, 15);
                }
                lastTrackedRank = curRank;
            }

            // Detect High-Speed Near-Misses
            if (Time.time >= nextNearMissCheckTime)
            {
                nextNearMissCheckTime = Time.time + 0.16f;
                CheckNearMissOpportunities();
            }
        }

        private void BindLocalCar()
        {
            var allCars = CarHealthAndCombat.AllCars;
            for (int i = 0; i < allCars.Count; i++)
            {
                var h = allCars[i];
                if (h == null || h.IsAIBot) continue;
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && h.TryGetComponent<NetworkObject>(out var net) && !net.IsOwner)
                {
                    continue;
                }
                localCar = h.GetComponent<TopDownCarController>();
                localTracker = h.GetComponent<RaceProgressTracker>();
                if (localTracker != null) lastTrackedRank = localTracker.CurrentRank;
                break;
            }
        }

        public bool IsLocalPlayerCar(TopDownCarController car)
        {
            if (car == null) return false;
            if (localCar == null) BindLocalCar();
            if (car == localCar) return true;
            if (car.TryGetComponent<CarAIController>(out var ai) && ai.enabled) return false;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && car.TryGetComponent<NetworkObject>(out var net))
            {
                return net.IsOwner;
            }
            return true;
        }

        private void HandleMiniTurbo(TopDownCarController car, int tier)
        {
            if (!IsLocalPlayerCar(car)) return;
            string label = tier switch
            {
                1 => "MINI-TURBO!",
                2 => "SUPER TURBO!",
                _ => "ULTRA TURBO!"
            };
            Color col = tier == 1 ? new Color(0.25f, 0.9f, 1f) : (tier == 2 ? new Color(1f, 0.65f, 0.15f) : new Color(0.88f, 0.35f, 1f));
            RegisterStyleAction(car.transform.position, label, col, tier * 80, 0f, tier * 8);
        }

        private void HandleRocketStart(TopDownCarController car)
        {
            if (!IsLocalPlayerCar(car)) return;
            RegisterStyleAction(car.transform.position + Vector3.up, "ROCKET START!!", new Color(1f, 0.85f, 0.15f), 250, 15f, 30);
        }

        private void HandleCWWBoost(TopDownCarController car)
        {
            if (!IsLocalPlayerCar(car)) return;
            RegisterStyleAction(car.transform.position + Vector3.up * 0.8f, "CWW OVERDRIVE!", new Color(1f, 0.4f, 0.95f), 320, 0f, 35);
        }

        private void HandlePlayerKilled(ulong victimId, ulong killerId)
        {
            if (localTracker != null && killerId == localTracker.EffectiveRacerId)
            {
                Vector3 popPos = localCar != null ? localCar.transform.position + Vector3.up * 1.1f : Vector3.zero;
                RegisterStyleAction(popPos, "HẠ GỤC! +75 COINS", new Color(1f, 0.35f, 0.35f), 350, 20f, 75);
                SmoothFollowCamera2D.TriggerHitstop(0.042f, 0.25f);
            }
        }

        public void NotifyCrateSmashed(Vector3 pos, bool byLocalPlayer)
        {
            if (!byLocalPlayer) return;
            CrateSmashCount++;
            RegisterStyleAction(pos, "PHÁ THÙNG! +25 COINS", new Color(1f, 0.8f, 0.2f), 100, 5f, 25);
            SmoothFollowCamera2D.TriggerHitstop(0.028f, 0.35f);
        }

        public void NotifyCoinPickedUp(Vector3 pos, int coinAmount = 10)
        {
            MatchCoinsCollected += coinAmount;
            CoinSpeedStacks = Mathf.Min(10, CoinSpeedStacks + 1);
            if (ProgressionManager.Instance != null)
            {
                ProgressionManager.Instance.AddCoins(coinAmount);
            }
            if (localCar != null)
            {
                localCar.AddN2OGauge(6f);
            }
            SpawnWorldPopup(pos, $"+{coinAmount} COINS", new Color(1f, 0.9f, 0.2f), 1.05f);
            AudioManager.Instance?.PlayCoinPickup(pos);
        }

        public void RegisterStyleAction(Vector3 worldPos, string label, Color color, int basePoints, float n2oBonus, int coinReward)
        {
            ComboCount++;
            if (ComboCount > MaxComboReached) MaxComboReached = ComboCount;
            ComboTimer = COMBO_TIMEOUT;

            int mult = Mathf.Clamp(1 + (ComboCount - 1) / 2, 1, 5);
            StyleScore += basePoints * mult;

            if (n2oBonus > 0f && localCar != null)
            {
                localCar.AddN2OGauge(n2oBonus);
            }

            if (coinReward > 0)
            {
                MatchCoinsCollected += coinReward;
                if (ProgressionManager.Instance != null)
                {
                    ProgressionManager.Instance.AddCoins(coinReward);
                }
            }

            if (ComboCount >= 4 && ProgressionManager.Instance != null)
            {
                ProgressionManager.Instance.TryUnlockAchievement("COMBO_ACE");
            }

            if (ComboCount >= 2)
            {
                AudioManager.Instance?.PlayComboUp(ComboCount);
            }

            string display = mult > 1 ? $"{label} [x{mult}]" : label;
            SpawnWorldPopup(worldPos, display, color, mult > 1 ? 1.15f : 1.0f);
        }

        private void CheckNearMissOpportunities()
        {
            if (localCar == null || localCar.CurrentSpeed < 16.5f) return;

            Vector2 myPos = localCar.transform.position;
            float now = Time.time;

            var allCars = CarHealthAndCombat.AllCars;
            for (int i = 0; i < allCars.Count; i++)
            {
                var other = allCars[i];
                if (other == null || other.gameObject == localCar.gameObject || other.IsDead) continue;

                float dist = Vector2.Distance(myPos, other.transform.position);
                if (dist >= 1.35f && dist <= 2.9f)
                {
                    ulong id = other.EffectiveRacerId;
                    if (!nearMissCooldowns.TryGetValue(id, out float nextOk) || now >= nextOk)
                    {
                        nearMissCooldowns[id] = now + 3.0f;
                        NearMissCount++;
                        RegisterStyleAction(localCar.transform.position + Vector3.up * 0.7f, "LÁCH SÁT! +8% N2O", new Color(0.25f, 0.92f, 1f), 110, 8f, 15);
                        return;
                    }
                }
            }
        }

        private void SpawnTrackCoinsAlongWaypoints()
        {
            if (TimeTrialManager.Instance != null && TimeTrialManager.Instance.IsTimeTrialActive) return;

            var wp = TrackWaypoints.Instance;
            if (wp == null || wp.WaypointCount < 8) return;

            GameObject root = new GameObject("[RuntimeTrackCoins]");
            int count = wp.WaypointCount;
            int step = Mathf.Max(2, count / 10);

            for (int i = 2; i < count - 1; i += step)
            {
                Vector3 pos = wp.GetWaypointPosition(i);
                Vector3 nextPos = wp.GetWaypointPosition((i + 1) % count);
                Vector3 dir = (nextPos - pos).normalized;
                Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
                float lateral = ((i / step) % 2 == 0) ? 2.6f : -2.6f;

                for (int c = 0; c < 3; c++)
                {
                    Vector3 coinPos = pos + dir * (c * 2.4f) + perp * lateral;
                    TrackCoinPickup.SpawnRuntimeCoin(coinPos, root.transform);
                }
            }
        }

        public static void SpawnWorldPopup(Vector3 worldPos, string text, Color color, float scale = 1f)
        {
            if (!Application.isPlaying) return;
            EnsureInstance();
            var sys = Instance;
            if (sys == null) return;

            int slot = 0;
            float oldest = -1f;
            for (int i = 0; i < MAX_POPUPS; i++)
            {
                if (!sys.popups[i].active)
                {
                    slot = i;
                    break;
                }
                if (sys.popups[i].elapsed > oldest)
                {
                    oldest = sys.popups[i].elapsed;
                    slot = i;
                }
            }

            sys.popups[slot] = new FloatingPopup
            {
                active = true,
                worldPos = worldPos,
                text = text,
                color = color,
                elapsed = 0f,
                duration = 1.25f,
                scale = scale
            };
        }

        public static void SpawnBurstCoins(Vector3 center, int count = 3)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < count; i++)
            {
                float angle = (i * (360f / Mathf.Max(1, count))) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 1.6f;
                TrackCoinPickup.SpawnRuntimeCoin(center + offset, null, false);
            }
        }

        public static void SpawnEmpRingVFX(Vector3 origin, float maxRadius = 15f)
        {
            if (!Application.isPlaying) return;
            GameObject ringObj = new GameObject("EMP_ShockwaveRing");
            ringObj.transform.position = origin;
            var runner = ringObj.AddComponent<EmpRingRunner>();
            runner.Initialize(maxRadius);
        }

        public int GrantPostRaceStyleBonus()
        {
            int bonusCoins = Mathf.Clamp(StyleScore / 20, 0, 400);
            if (bonusCoins > 0 && ProgressionManager.Instance != null)
            {
                ProgressionManager.Instance.AddCoins(bonusCoins, "Thưởng Điểm Phong Cách & Combo");
            }
            return bonusCoins;
        }

        private class EmpRingRunner : MonoBehaviour
        {
            private SpriteRenderer sr;
            private float targetRadius;
            private float elapsed;
            private const float DURATION = 0.42f;

            public void Initialize(float maxRadius)
            {
                targetRadius = maxRadius;
                sr = gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = GetSharedRingSprite();
                sr.color = new Color(0.15f, 0.92f, 1f, 0.95f);
                sr.sortingOrder = 14;
                transform.localScale = Vector3.one * 0.6f;
            }

            private void Update()
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / DURATION);
                float curDiameter = Mathf.Lerp(1.2f, targetRadius * 2f, 1f - Mathf.Pow(1f - t, 2f));
                transform.localScale = new Vector3(curDiameter, curDiameter, 1f);
                if (sr != null)
                {
                    sr.color = new Color(0.15f, 0.92f, 1f, (1f - t) * 0.9f);
                }
                if (t >= 1f) Destroy(gameObject);
            }
        }

        private static Sprite GetSharedRingSprite()
        {
            if (s_SharedCircleRing != null) return s_SharedCircleRing;
            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.46f;
            Vector2 c = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Abs(Vector2.Distance(new Vector2(x, y), c) - r);
                    float a = Mathf.Clamp01(1f - d / 4.0f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, false);
            tex.hideFlags = HideFlags.DontSave;
            s_SharedCircleRing = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            s_SharedCircleRing.hideFlags = HideFlags.DontSave;
            return s_SharedCircleRing;
        }
    }
}
