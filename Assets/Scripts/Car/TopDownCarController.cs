using UnityEngine;

namespace Worlzz.Car
{
    /// <summary>
    /// Module điều khiển xe 2D Top-Down vật lý chuẩn xác dựa trên Rigidbody2D.
    /// Thiết kế độc lập để dễ dàng tích hợp Netcode for GameObjects (NGO) hoặc Client Prediction sau này.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class TopDownCarController : MonoBehaviour
    {
        [Header("Engine & Speed")]
        [Tooltip("Lực tăng tốc khi tiến.")]
        [SerializeField] private float accelerationFactor = 43f;

        [Tooltip("Tốc độ tối đa khi tiến (đơn vị unit/giây).")]
        [SerializeField] private float maxSpeed = 24.5f;

        [Tooltip("Lực gia tốc khi lùi.")]
        [SerializeField] private float reverseFactor = 20f;

        [Tooltip("Tốc độ lùi tối đa.")]
        [SerializeField] private float maxReverseSpeed = 9f;

        [Tooltip("Lực phanh khi xe đang tiến mà người chơi nhấn lùi (hoặc ngược lại).")]
        [SerializeField] private float brakeFactor = 65f;

        [Header("Drift & Friction")]
        [Tooltip("Hệ số khử trượt ngang khi lái bình thường (0 = bám đường 100%, 1 = trượt như băng).")]
        [Range(0f, 1f)]
        [SerializeField] private float normalDriftFactor = 0.88f;

        [Tooltip("Hệ số trượt ngang khi kích hoạt phanh tay/drift.")]
        [Range(0f, 1f)]
        [SerializeField] private float handbrakeDriftFactor = 0.96f;

        [Tooltip("Hệ số cản tự nhiên (linear drag) khi không nhấn ga để xe từ từ dừng lại.")]
        [SerializeField] private float idleDrag = 2.0f;

        [Header("Steering")]
        [Tooltip("Tốc độ bẻ lái (độ xoay góc tối đa mỗi giây).")]
        [SerializeField] private float turnFactor = 205f;

        [Tooltip("Tốc độ tối thiểu để bắt đầu cho phép xe chuyển hướng.")]
        [SerializeField] private float minSpeedToTurn = 0.2f;

        [Tooltip("Độ nhạy đáp ứng góc lái (Lerp rate).")]
        [SerializeField] private float steeringResponsiveness = 16f;

        [Tooltip("Đảo chiều đánh lái khi lùi giống xe thật.")]
        [SerializeField] private bool invertSteeringOnReverse = true;

        [Header("Wheel Visuals (Optional)")]
        [Tooltip("Transform các bánh trước để xoay góc theo vô lăng (nếu xe tách sprite bánh xe).")]
        [SerializeField] private Transform[] frontWheels;

        [Tooltip("Góc bẻ lái tối đa của bánh xe trước (độ).")]
        [SerializeField] private float maxWheelSteerAngle = 30f;

        [Tooltip("Tốc độ bẻ lái trực quan của bánh xe.")]
        [SerializeField] private float wheelTurnLerpSpeed = 15f;

        // References & State
        private Rigidbody2D rb;
        private Vector2 currentInput;
        private bool isHandbrake;
        private float defaultLinearDrag;
        private float currentWheelAngle;
        private float baseMaxSpeed;
        private float archetypeBaseMaxSpeed;
        private float archetypeBaseAccel;
        private float archetypeBaseTurn;
        private float archetypeBaseNormalDrift;
        private int cachedEngineLevel;
        private int cachedTurboLevel;
        private int cachedHandlingLevel;
        private bool hasProgressionUpgradesApplied;
        private readonly System.Collections.Generic.HashSet<object> activeOffRoadZones = new System.Collections.Generic.HashSet<object>();
        private bool isSpinningOut;
        private Coroutine nitroCoroutine;
        private Coroutine spinOutCoroutine;
        private float surfaceSpeedMultiplier = 1.0f;
        private float surfaceDriftMultiplier = 1.0f;
        private Vector2 observedVelocity;
        private Vector3 lastTrackedPos;

        // Kỹ năng chuyên sâu: Drift Mini-Turbo (Mario Kart Sparks & Boost)
        private float driftDuration;
        private int currentDriftTier;
        private int lastNotifiedDriftTier;

        // Kỹ năng chuyên sâu: Start Dash (Rocket Start & Stall)
        private float throttleHoldDuringCountdown;
        private bool hasTriggeredStartDash;
        private float stallTimer;

        // Kỹ năng chuyên sâu: Slipstream / Drafting (Núp gió hút tốc độ)
        private float draftingTimer;
        private float draftingCooldown;
        private bool isDrafting;

        // Kỹ năng Zing Speed (QQ Speed / Speed Drifters): N2O Gauge, Double Jet (W-W), WCW & CWW Boost
        public const int MAX_N2O_TANKS = 2;
        private float n2oGauge; // 0% -> 100%
        private int storedN2OTanks; // Tối đa 2 bình N2O đỏ
        private float jetWindowTimer;
        private int jetComboStep; // 0: chưa phun, 1: Tiểu phun đơn (Single Jet), 2: Phun khí đôi (Double Jet)
        private float n2oTankTimer;
        private bool isN2OTankActive;
        private bool isWcwActive;
        private bool isCwwActive;
        private float lastDriftSteerSign;
        private string activeTechniqueName = string.Empty;
        private float activeTechniqueTimer;
        private float trackBaseSpeedMultiplier = 1.0f;
        private float trackBaseGripMultiplier = 1.0f;

        public int CurrentDriftTier => currentDriftTier;
        public float DriftDuration => driftDuration;
        public bool IsStalled => stallTimer > 0f;
        public bool IsSpinningOut => isSpinningOut;
        public bool IsDrafting => isDrafting;
        public float DraftingProgress => Mathf.Clamp01(draftingTimer / 1.35f);

        // Zing Speed Telemetry Properties
        public float N2OGauge => n2oGauge;
        public int StoredN2OTanks => storedN2OTanks;
        public int MaxN2OTanks => MAX_N2O_TANKS;
        public bool IsDoubleJetWindowOpen => jetWindowTimer > 0f;
        public float DoubleJetWindowRemaining => Mathf.Max(0f, jetWindowTimer);
        public int CurrentJetComboStep => jetComboStep;
        public bool IsN2OTankActive => isN2OTankActive;
        public bool IsWCWBoostActive => isWcwActive;
        public bool IsCWWBoostActive => isCwwActive;
        public string ActiveZingTechniqueName => activeTechniqueTimer > 0f ? activeTechniqueName : string.Empty;
        public float ActiveZingTechniqueTimer => Mathf.Max(0f, activeTechniqueTimer);

        public static event System.Action<TopDownCarController, int> OnMiniTurboBoostTriggered;
        public static event System.Action<TopDownCarController> OnRocketStartTriggered;
        public static event System.Action<TopDownCarController> OnEngineStallTriggered;
        public static event System.Action<TopDownCarController> OnDraftingBoostTriggered;
        public static event System.Action<TopDownCarController, int> OnN2OTankCharged;
        public static event System.Action<TopDownCarController> OnCWWBoostTriggered;

        #region Public Properties / Telemetry
        /// <summary>
        /// Wrapper tương thích cả Unity 2022 LTS (rb.velocity) và Unity 6 (rb.linearVelocity).
        /// Khi trên Client mạng (rb.simulated = false), tự động sử dụng observedVelocity nội suy từ toạ độ.
        /// </summary>
        public Vector2 Velocity
        {
            get
            {
                if (rb == null) EnsureComponents();
                if (rb == null) return Vector2.zero;
                if (!rb.simulated) return observedVelocity;
#if UNITY_6000_0_OR_NEWER
                return rb.linearVelocity;
#else
                return rb.velocity;
#endif
            }
            set
            {
                if (rb == null) EnsureComponents();
                if (rb == null) return;
                if (!rb.simulated)
                {
                    observedVelocity = value;
                    return;
                }
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = value;
#else
                rb.velocity = value;
#endif
            }
        }

        /// <summary>
        /// Vận tốc tiến/lùi dọc theo hướng mũi xe (transform.up).
        /// Dương = đang tiến, Âm = đang lùi.
        /// </summary>
        public float ForwardVelocity => Vector2.Dot(transform.up, Velocity);

        /// <summary>
        /// Vận tốc trượt ngang của xe (transform.right).
        /// </summary>
        public float LateralVelocity => Vector2.Dot(transform.right, Velocity);

        /// <summary>
        /// Tốc độ hiện tại của xe (|Velocity|).
        /// </summary>
        public float CurrentSpeed => Velocity.magnitude;

        /// <summary>
        /// Tốc độ tối đa khi tiến của xe.
        /// </summary>
        public float MaxSpeed => maxSpeed;

        /// <summary>
        /// Góc quay hiển thị trực quan hiện tại của bánh trước (tính theo độ).
        /// </summary>
        public float CurrentWheelAngle => currentWheelAngle;

        /// <summary>
        /// Đang xảy ra trượt bánh ngang ở mức độ đáng kể (phục vụ sinh khói/vết bánh xe).
        /// </summary>
        public bool IsSkidding => Mathf.Abs(LateralVelocity) > 2.5f || (isHandbrake && CurrentSpeed > 1f);

        public bool IsHandbrakeActive => isHandbrake;

        /// <summary>
        /// Input chân ga/lùi hiện tại (-1 lùi, 0 thả ga, 1 đạp ga tiến).
        /// </summary>
        public float ThrottleInput => currentInput.y;

        /// <summary>
        /// Input bẻ lái hiện tại (-1 trái, 1 phải).
        /// </summary>
        public float SteerInput => currentInput.x;

        /// <summary>
        /// Đang trong trạng thái kích hoạt tăng tốc Nitro.
        /// </summary>
        public bool IsNitroActive => nitroCoroutine != null;
        #endregion

        public void EnsureComponents()
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody2D>();
            }
            if (rb != null)
            {
                // Chuẩn hóa trọng lượng xe trong 2D physics: nếu mass bị set 1000f hay > 5f, hạ về 1.0f
                if (rb.mass > 5f)
                {
                    rb.mass = 1f;
                }
                defaultLinearDrag = rb.linearDamping;
            }
            if (TryGetComponent<Collider2D>(out var col) && col.sharedMaterial == null)
            {
                var mat = new PhysicsMaterial2D("Car_SmoothPhysicsMaterial")
                {
                    friction = 0.05f,
                    bounciness = 0.2f
                };
                col.sharedMaterial = mat;
            }
            if (archetypeBaseMaxSpeed <= 0f) archetypeBaseMaxSpeed = maxSpeed;
            if (archetypeBaseAccel <= 0f) archetypeBaseAccel = accelerationFactor;
            if (archetypeBaseTurn <= 0f) archetypeBaseTurn = turnFactor;
            if (archetypeBaseNormalDrift <= 0f) archetypeBaseNormalDrift = normalDriftFactor;
            if (baseMaxSpeed <= 0f) baseMaxSpeed = archetypeBaseMaxSpeed;
        }

        private void Awake()
        {
            EnsureComponents();
            if (rb != null && rb.mass > 5f)
            {
                rb.mass = 1f;
            }
        }

        private void Start()
        {
            ApplySavedUpgradesIfLocal();
        }

        public void ApplySavedUpgradesIfLocal()
        {
            if (Worlzz.Progression.ProgressionManager.Instance == null) return;
            if (TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) return;

            var netObj = GetComponent<Unity.Netcode.NetworkObject>();
            if (netObj == null || !netObj.IsSpawned || netObj.IsOwner)
            {
                int carId = Worlzz.Progression.ProgressionManager.Instance.SelectedCarId;
                var upgrades = Worlzz.Progression.ProgressionManager.Instance.GetCarUpgrades(carId);
                ApplyProgressionUpgrades(upgrades.engineLevel, upgrades.turboLevel, upgrades.handlingLevel);
            }
        }

        /// <summary>
        /// Áp dụng các chỉ số nâng cấp từ Xưởng Garage:
        /// - Engine: +5% Tốc độ tối đa mỗi cấp (tối đa +25%)
        /// - Turbo: +6% Gia tốc mỗi cấp (tối đa +30%)
        /// - Handling: +5% Tốc độ đánh lái & tăng độ bám đường khi ôm cua
        /// </summary>
        public void ApplyProgressionUpgrades(int engineLevel, int turboLevel, int handlingLevel)
        {
            EnsureComponents();
            cachedEngineLevel = engineLevel;
            cachedTurboLevel = turboLevel;
            cachedHandlingLevel = handlingLevel;
            hasProgressionUpgradesApplied = true;

            baseMaxSpeed = archetypeBaseMaxSpeed * (1f + engineLevel * 0.05f);
            maxSpeed = IsNitroActive ? Mathf.Max(maxSpeed, baseMaxSpeed) : baseMaxSpeed;
            accelerationFactor = archetypeBaseAccel * (1f + turboLevel * 0.06f);
            turnFactor = archetypeBaseTurn * (1f + handlingLevel * 0.05f);
            normalDriftFactor = Mathf.Clamp(archetypeBaseNormalDrift - handlingLevel * 0.015f, 0.72f, 0.95f);
        }

        private void Update()
        {
            if (rb != null && !rb.simulated)
            {
                float dt = Time.deltaTime;
                if (dt > 0.0001f)
                {
                    Vector2 deltaPos = (Vector2)(transform.position - lastTrackedPos);
                    Vector2 instantVel = deltaPos / dt;
                    observedVelocity = Vector2.Lerp(observedVelocity, instantVel, dt * 15f);
                }
                lastTrackedPos = transform.position;
            }
            else
            {
                lastTrackedPos = transform.position;
            }

            UpdateWheelVisuals();
            if (!IsControlLockedByMatchState())
            {
                UpdateDriftMiniTurbo();
                UpdateZingSpeedMechanics();
                UpdateDrafting();
            }
            UpdateRocketStartDetection();
        }

        public bool IsControlLockedByMatchState()
        {
            return Worlzz.Race.RaceManager.Instance != null && !Worlzz.Race.RaceManager.Instance.CanDrive;
        }

        /// <summary>
        /// Tìm chiếc xe thuộc quyền điều khiển của người chơi cục bộ (dùng chung cho Camera, Minimap & HUD).
        /// </summary>
        public static TopDownCarController FindLocalPlayerCar()
        {
            bool isNet = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
            ulong localId = isNet ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0UL;

            var allCars = Worlzz.Network.CarHealthAndCombat.AllCars;
            for (int i = 0; i < allCars.Count; i++)
            {
                var h = allCars[i];
                if (h == null || h.IsAIBot) continue;
                if (!h.TryGetComponent<TopDownCarController>(out var car)) continue;

                bool hasNetObj = h.TryGetComponent<Unity.Netcode.NetworkObject>(out var netObj) && netObj.IsSpawned;
                if (isNet)
                {
                    if (hasNetObj && !netObj.IsOwner && netObj.OwnerClientId != localId) continue;
                    return car;
                }
                else
                {
                    if (!hasNetObj || netObj.IsOwner) return car;
                }
            }

            TopDownCarController[] sceneCars = FindObjectsByType<TopDownCarController>();
            for (int i = 0; i < sceneCars.Length; i++)
            {
                var car = sceneCars[i];
                if (car == null) continue;
                if (car.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;

                bool hasNetObj = car.TryGetComponent<Unity.Netcode.NetworkObject>(out var netObj) && netObj.IsSpawned;
                if (isNet)
                {
                    if (hasNetObj && !netObj.IsOwner && netObj.OwnerClientId != localId) continue;
                    return car;
                }
                else if (!hasNetObj || netObj.IsOwner)
                {
                    return car;
                }
            }

            return null;
        }

        #region Kỹ năng 1: Drift Mini-Turbo (Mario Kart Drift Sparks) & Nạp N2O Zing Speed
        private void UpdateDriftMiniTurbo()
        {
            // Điều kiện nạp Mini-Turbo & N2O: Giữ nút Drift (Shift), xe đang chạy (> 4.0 m/s) và đang đánh lái ôm cua
            bool isDrifting = isHandbrake && CurrentSpeed > 4.0f && Mathf.Abs(currentInput.x) > 0.15f;

            if (isDrifting)
            {
                driftDuration += Time.deltaTime;
                lastDriftSteerSign = Mathf.Sign(currentInput.x);

                // Tích khí N2O tự động theo chuẩn Zing Speed (dựa trên tốc độ và độ văng ngang)
                float slipBonus = Mathf.Clamp(Mathf.Abs(LateralVelocity) * 2.5f, 0f, 22f);
                float chargeRate = 42f + slipBonus;
                AddN2OGauge(chargeRate * Time.deltaTime);

                int newTier = 0;
                if (driftDuration >= 2.5f) newTier = 3;      // Tím: Ultra Mini-Turbo
                else if (driftDuration >= 1.55f) newTier = 2; // Cam: Super Mini-Turbo
                else if (driftDuration >= 0.75f) newTier = 1; // Xanh: Mini-Turbo

                currentDriftTier = newTier;

                if (currentDriftTier > lastNotifiedDriftTier)
                {
                    lastNotifiedDriftTier = currentDriftTier;
                    Worlzz.Audio.AudioManager.Instance?.PlayMiniTurboSpark(transform.position, currentDriftTier);
                }
            }
            else
            {
                // Khi người chơi nhả phanh tay sau khi giữ Drift >= 0.40s: Mở cửa sổ Phun Khí Đôi (Double Jet W-W) kiểu Zing Speed!
                if (driftDuration >= 0.40f)
                {
                    jetWindowTimer = 0.85f;
                    jetComboStep = 0;

                    // Kiểm tra kỹ thuật Đoạn Khí Drift (Snap Drift): Bẻ ngược lái ngay lúc nhả Drift để ngắt văng ngang
                    if (Mathf.Abs(currentInput.x) > 0.25f && lastDriftSteerSign != 0f && Mathf.Sign(currentInput.x) != lastDriftSteerSign)
                    {
                        ExecuteSnapDrift();
                    }
                }

                // Khi người chơi nhả phanh tay (Drift Release): Phóng vọt cú bứt tốc theo cấp độ đã nạp!
                if (currentDriftTier > 0)
                {
                    float impulse = currentDriftTier switch { 1 => 9.5f, 2 => 16f, _ => 23f };
                    float speedMult = currentDriftTier switch { 1 => 1.22f, 2 => 1.36f, _ => 1.52f };
                    float dur = currentDriftTier switch { 1 => 0.75f, 2 => 1.2f, _ => 1.75f };

                    ApplyNitro(impulse, speedMult, dur);
                    Worlzz.Audio.AudioManager.Instance?.PlayMiniTurboRelease(transform.position, currentDriftTier);
                    OnMiniTurboBoostTriggered?.Invoke(this, currentDriftTier);

                    if (TryGetComponent<Unity.Netcode.NetworkObject>(out var netObj) ? netObj.IsOwner : true)
                    {
                        Worlzz.Camera.SmoothFollowCamera2D.TriggerBoostPunch(0.6f + currentDriftTier * 0.2f);
                    }
                }

                driftDuration = 0f;
                currentDriftTier = 0;
                lastNotifiedDriftTier = 0;
            }
        }
        #endregion

        #region Kỹ năng 1B: Cơ Chế Đua Zing Speed (N2O Gauge, Double Jet W-W, WCW & CWW Combo, Snap Drift)
        private void UpdateZingSpeedMechanics()
        {
            if (activeTechniqueTimer > 0f)
            {
                activeTechniqueTimer -= Time.deltaTime;
            }

            if (jetWindowTimer > 0f)
            {
                jetWindowTimer -= Time.deltaTime;
                if (jetWindowTimer <= 0f)
                {
                    jetComboStep = 0;
                }
            }

            if (n2oTankTimer > 0f)
            {
                n2oTankTimer -= Time.deltaTime;
                if (n2oTankTimer <= 0f)
                {
                    isN2OTankActive = false;
                    isWcwActive = false;
                    isCwwActive = false;
                }
            }

            // AI Bot tự chủ động thi triển kỹ năng Zing Speed (Double Jet & CWW Boost) trong CarAIController.DriveTowardsWaypoint()
        }

        /// <summary>
        /// Cộng thanh năng lượng N2O (0..100%). Khi chạm ngưỡng 100%, tự động đóng gói thành 1 Bình N2O Đỏ (tối đa 2 bình).
        /// </summary>
        public void AddN2OGauge(float amount)
        {
            if (amount <= 0f) return;
            n2oGauge += amount;

            while (n2oGauge >= 100f)
            {
                if (storedN2OTanks < MAX_N2O_TANKS)
                {
                    n2oGauge -= 100f;
                    storedN2OTanks++;
                    Worlzz.Audio.AudioManager.Instance?.PlayPickup(transform.position);
                    ShowZingTechniquePopup($"🧪 NẠP ĐẦY BÌNH N2O ({storedN2OTanks}/{MAX_N2O_TANKS})!", 1.5f);
                    OnN2OTankCharged?.Invoke(this, storedN2OTanks);
                }
                else
                {
                    n2oGauge = 100f;
                    break;
                }
            }
        }

        /// <summary>
        /// Kích hoạt Tiểu Phun / Phun Khí Đôi (Double Jet W-W) khi người chơi nhấp phím [W] sau khi thoát cua Drift.
        /// Nếu đang có Bình N2O Đỏ hoạt động, tự động tiến hóa thành tổ hợp WCW hoặc CWW Boost!
        /// </summary>
        public bool TriggerJetBoostTap()
        {
            if (IsControlLockedByMatchState()) return false;
            if (jetWindowTimer <= 0f) return false;

            if (jetComboStep == 0)
            {
                jetComboStep = 1;
                jetWindowTimer = 0.75f; // Gia hạn cửa sổ để bấm nhịp W thứ 2

                if (isN2OTankActive)
                {
                    isWcwActive = true;
                    ApplyNitro(18f, 1.45f, 2.8f);
                    ShowZingTechniquePopup("⚡ TỔ HỢP WCW BOOST (145% SPEED)!", 2.0f);
                }
                else
                {
                    ApplyNitro(11.5f, 1.25f, 0.9f);
                    ShowZingTechniquePopup("💨 TIỂU PHUN (SINGLE JET)!", 1.2f);
                }

                Worlzz.Audio.AudioManager.Instance?.PlayMiniTurboRelease(transform.position, 2);
                return true;
            }
            else if (jetComboStep == 1)
            {
                jetComboStep = 2;
                jetWindowTimer = 0.55f; // Vẫn cho phép bấm N2O muộn để thành WCW

                if (isN2OTankActive)
                {
                    isCwwActive = true;
                    isWcwActive = false;
                    ApplyNitro(26f, 1.54f, 3.2f);
                    ShowZingTechniquePopup("🌈 SIÊU TỔ HỢP CWW BOOST (154% MAX OVERDRIVE)!", 2.6f);
                    OnCWWBoostTriggered?.Invoke(this);
                }
                else
                {
                    ApplyNitro(17.5f, 1.35f, 1.3f);
                    ShowZingTechniquePopup("🔥 PHUN KHÍ ĐÔI (DOUBLE JET W-W)!", 1.7f);
                }

                Worlzz.Audio.AudioManager.Instance?.PlayMiniTurboRelease(transform.position, 3);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Kích hoạt 1 Bình N2O Đỏ đang dự trữ (Phím E / LeftCtrl / Space).
        /// Kết hợp với cửa sổ Double Jet để tạo thành WCW hoặc CWW Boost chuẩn Zing Speed!
        /// </summary>
        public bool ActivateStoredN2O()
        {
            if (IsControlLockedByMatchState()) return false;
            if (storedN2OTanks <= 0) return false;

            storedN2OTanks--;
            isN2OTankActive = true;
            n2oTankTimer = 3.0f;

            if (jetComboStep >= 2)
            {
                isCwwActive = true;
                isWcwActive = false;
                ApplyNitro(26f, 1.54f, 3.2f);
                ShowZingTechniquePopup("🌈 SIÊU TỔ HỢP CWW BOOST (154% MAX OVERDRIVE)!", 2.6f);
                OnCWWBoostTriggered?.Invoke(this);
            }
            else if (jetComboStep == 1)
            {
                isWcwActive = true;
                jetWindowTimer = Mathf.Max(jetWindowTimer, 0.75f); // Cho phép bồi thêm nhịp W thứ 2 để lên CWW
                ApplyNitro(20f, 1.45f, 2.8f);
                ShowZingTechniquePopup("⚡ TỔ HỢP WCW BOOST (145% SPEED)!", 2.2f);
            }
            else
            {
                if (jetWindowTimer > 0f)
                {
                    jetWindowTimer = Mathf.Max(jetWindowTimer, 0.85f); // Bấm C trước, sẵn sàng bấm W-W để lên CWW!
                }
                ApplyNitro(20f, 1.38f, 2.8f);
                ShowZingTechniquePopup("🚀 BUNG BÌNH N2O ĐỎ (138% SPEED)!", 1.8f);
            }

            Worlzz.Audio.AudioManager.Instance?.PlayNitro(transform.position);

            if (TryGetComponent<Unity.Netcode.NetworkObject>(out var netObj) ? netObj.IsOwner : true)
            {
                Worlzz.Camera.SmoothFollowCamera2D.TriggerBoostPunch(isCwwActive ? 1.25f : 0.95f);
            }
            return true;
        }

        /// <summary>
        /// Kỹ thuật Đoạn Khí Drift (Snap Drift): Thu hồi lập tức vận tốc trượt ngang chuyển thành vận tốc tiến + thưởng N2O.
        /// </summary>
        public void ExecuteSnapDrift()
        {
            EnsureComponents();
            float preservedSpeed = Mathf.Max(ForwardVelocity, CurrentSpeed * 0.92f);
            Velocity = transform.up * preservedSpeed;
            AddN2OGauge(18f);
            ShowZingTechniquePopup("💨 ĐOẠN KHÍ DRIFT (SNAP DRIFT +18% N2O)!", 1.6f);
        }

        /// <summary>
        /// Kích hoạt khi xe cán qua Dải Tăng Tốc (SpeedBoostPad) trên mặt đường đua.
        /// </summary>
        public void TriggerBoostPad(float impulse = 22f, float speedMult = 1.40f, float duration = 1.4f, float n2oBonus = 25f)
        {
            ApplyNitro(impulse, speedMult, duration);
            AddN2OGauge(n2oBonus);
            ShowZingTechniquePopup("⚡ DẢI TĂNG TỐC (+25% N2O)!", 1.3f);
            Worlzz.Audio.AudioManager.Instance?.PlayNitro(transform.position);
        }

        public void ShowZingTechniquePopup(string title, float duration = 1.6f)
        {
            activeTechniqueName = title;
            activeTechniqueTimer = duration;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            // Phạt hao hụt 25% khí N2O đang nạp dở nếu va đập mạnh vào tường trong lúc đang Drift (chuẩn Zing Speed)
            if (isHandbrake && n2oGauge > 5f && collision.relativeVelocity.magnitude > 6f)
            {
                if (collision.collider != null && collision.collider.GetComponentInParent<TopDownCarController>() == null)
                {
                    n2oGauge = Mathf.Max(0f, n2oGauge - 25f);
                }
            }
        }
        #endregion

        #region Kỹ năng 2: Start Dash (Rocket Start & Engine Stall)
        private void UpdateRocketStartDetection()
        {
            if (Worlzz.Race.RaceManager.Instance == null) return;

            var matchState = Worlzz.Race.RaceManager.Instance.CurrentState;

            // Trong lúc đếm ngược 3-2-1
            if (matchState == Worlzz.Race.MatchState.Countdown)
            {
                hasTriggeredStartDash = false;
                if (currentInput.y > 0.45f)
                {
                    throttleHoldDuringCountdown += Time.deltaTime;
                }
                else
                {
                    throttleHoldDuringCountdown = 0f;
                }
            }
            // Khoảnh khắc đèn chuyển sang GO!
            else if (matchState == Worlzz.Race.MatchState.Racing && !hasTriggeredStartDash)
            {
                hasTriggeredStartDash = true;

                // Căn chuẩn nhịp (giữ ga từ 0.35s đến 1.25s trước hiệu lệnh GO!): ROCKET START!
                if (throttleHoldDuringCountdown >= 0.35f && throttleHoldDuringCountdown <= 1.25f)
                {
                    ApplyNitro(28f, 1.45f, 1.8f);
                    Worlzz.Audio.AudioManager.Instance?.PlayRocketStart(transform.position);
                    OnRocketStartTriggered?.Invoke(this);
                    Debug.Log($"[Racing] PERFECT ROCKET START! (Held: {throttleHoldDuringCountdown:F2}s)");
                }
                // Giữ ga quá sớm (> 1.75s, giữ lì từ số 3): Xe bị nghẹt ga / cháy máy tạm thời!
                else if (throttleHoldDuringCountdown > 1.75f)
                {
                    stallTimer = 1.35f;
                    Worlzz.Audio.AudioManager.Instance?.PlayEngineStall(transform.position);
                    OnEngineStallTriggered?.Invoke(this);
                    Debug.Log($"[Racing] ENGINE STALL! Giữ ga quá sớm (Held: {throttleHoldDuringCountdown:F2}s)");
                }

                throttleHoldDuringCountdown = 0f;
            }
        }
        #endregion

        #region Kỹ năng 3: Slipstream / Drafting (Núp gió hút tốc độ)
        private void UpdateDrafting()
        {
            if (draftingCooldown > 0f)
            {
                draftingCooldown -= Time.deltaTime;
                isDrafting = false;
                return;
            }

            // Chỉ kích hoạt núp gió khi đang chạy tốc độ cao (> 8 m/s)
            if (CurrentSpeed < 8.0f)
            {
                draftingTimer = Mathf.Max(0f, draftingTimer - Time.deltaTime * 2.5f);
                isDrafting = false;
                return;
            }

            bool foundLeadCar = false;
            var allCars = Worlzz.Network.CarHealthAndCombat.AllCars;

            for (int i = 0; i < allCars.Count; i++)
            {
                var rival = allCars[i];
                if (rival == null || rival.gameObject == this.gameObject || rival.IsDead) continue;

                Vector2 toRival = rival.transform.position - transform.position;
                float dist = toRival.magnitude;

                // Núp trong khoảng cự ly 2m - 7m ngay phía trước mũi xe
                if (dist > 1.8f && dist < 7.2f)
                {
                    float forwardAlignment = Vector2.Dot(transform.up, toRival.normalized);
                    float headingAlignment = Vector2.Dot(transform.up, rival.transform.up);

                    if (forwardAlignment > 0.88f && headingAlignment > 0.65f)
                    {
                        foundLeadCar = true;
                        break;
                    }
                }
            }

            if (foundLeadCar)
            {
                draftingTimer += Time.deltaTime;
                isDrafting = true;

                // Núp gió đủ 1.35s -> Phóng vọt cú bứt tốc Slipstream!
                if (draftingTimer >= 1.35f)
                {
                    ApplyNitro(12f, 1.25f, 2.0f);
                    Worlzz.Audio.AudioManager.Instance?.PlayDraftingWhoosh(transform.position);
                    OnDraftingBoostTriggered?.Invoke(this);

                    draftingTimer = 0f;
                    draftingCooldown = 4.5f;
                    isDrafting = false;
                    Debug.Log("[Racing] SLIPSTREAM / DRAFTING BOOST TRIGGERED!");
                }
            }
            else
            {
                draftingTimer = Mathf.Max(0f, draftingTimer - Time.deltaTime * 2f);
                isDrafting = false;
            }
        }
        #endregion

        /// <summary>
        /// Cập nhật góc quay trực quan của các bánh trước dựa theo input bẻ lái và tốc độ di chuyển.
        /// </summary>
        private void UpdateWheelVisuals()
        {
            // Tốc độ càng cao thì góc ngoặt bánh xe trực quan đầm lại một chút
            float speedRatio = Mathf.Clamp01(CurrentSpeed / (maxSpeed * 0.7f));
            float dynamicMaxAngle = Mathf.Lerp(maxWheelSteerAngle, maxWheelSteerAngle * 0.65f, speedRatio);

            float targetAngle = -currentInput.x * dynamicMaxAngle;
            currentWheelAngle = Mathf.Lerp(currentWheelAngle, targetAngle, Time.deltaTime * wheelTurnLerpSpeed);

            if (frontWheels != null && frontWheels.Length > 0)
            {
                for (int i = 0; i < frontWheels.Length; i++)
                {
                    if (frontWheels[i] != null)
                    {
                        frontWheels[i].localRotation = Quaternion.Euler(0f, 0f, currentWheelAngle);
                    }
                }
            }
        }

        /// <summary>
        /// Cung cấp dữ liệu điều khiển từ Input Handler hoặc từ Netcode RPC/NetworkVariable.
        /// </summary>
        /// <param name="input">input.x: bẻ lái (-1 trái, 1 phải); input.y: ga/lùi (-1 lùi, 1 tiến)</param>
        /// <param name="handbrake">Trạng thái giữ phanh tay / nút drift</param>
        public void SetInput(Vector2 input, bool handbrake = false)
        {
            currentInput = new Vector2(
                Mathf.Clamp(input.x, -1f, 1f),
                Mathf.Clamp(input.y, -1f, 1f)
            );
            isHandbrake = handbrake;
        }

        /// <summary>
        /// Đặt lại vận tốc và quán tính về 0 (dùng khi hồi sinh hoặc dừng khẩn cấp).
        /// </summary>
        public void ResetPhysics()
        {
            EnsureComponents();
            Velocity = Vector2.zero;
            if (rb != null)
            {
                rb.angularVelocity = 0f;
            }
            currentInput = Vector2.zero;
            isHandbrake = false;
            isSpinningOut = false;
            throttleHoldDuringCountdown = 0f;
            hasTriggeredStartDash = false;
            stallTimer = 0f;
            maxSpeed = baseMaxSpeed;
            activeOffRoadZones.Clear();
            surfaceSpeedMultiplier = trackBaseSpeedMultiplier;
            surfaceDriftMultiplier = trackBaseGripMultiplier;
            if (nitroCoroutine != null)
            {
                StopCoroutine(nitroCoroutine);
                nitroCoroutine = null;
            }
            if (spinOutCoroutine != null)
            {
                StopCoroutine(spinOutCoroutine);
                spinOutCoroutine = null;
            }
        }

        public void NotifyOffRoadEnter(object zone, float speedMultiplier, float driftMultiplier)
        {
            if (zone != null) activeOffRoadZones.Add(zone);
            SetSurfaceModifier(speedMultiplier, driftMultiplier);
        }

        public void NotifyOffRoadExit(object zone)
        {
            if (zone != null) activeOffRoadZones.Remove(zone);
            if (activeOffRoadZones.Count == 0)
            {
                SetSurfaceModifier(1.0f, 1.0f);
            }
        }

        /// <summary>
        /// Thay đổi thông số mặt đường cục bộ (dùng cho bãi cỏ, cát lún, đường nhựa).
        /// </summary>
        public void SetSurfaceModifier(float speedMultiplier, float driftMultiplier)
        {
            surfaceSpeedMultiplier = Mathf.Clamp(speedMultiplier * trackBaseSpeedMultiplier, 0.1f, 1.5f);
            surfaceDriftMultiplier = Mathf.Clamp(driftMultiplier * trackBaseGripMultiplier, 0.5f, 1.5f);
        }

        /// <summary>
        /// Áp dụng đặc tính vật lý mặt đường theo Chủ đề Bản đồ (Băng trơn Bắc Cực, Cát Sa Mạc, Đường Từ Trường Cyberpunk).
        /// </summary>
        public void SetTrackBasePhysics(float baseSpeedMult, float baseDriftMult)
        {
            trackBaseSpeedMultiplier = Mathf.Clamp(baseSpeedMult, 0.7f, 1.25f);
            trackBaseGripMultiplier = Mathf.Clamp(baseDriftMult, 0.8f, 1.25f);
            surfaceSpeedMultiplier = trackBaseSpeedMultiplier;
            surfaceDriftMultiplier = trackBaseGripMultiplier;
        }

        private void FixedUpdate()
        {
            if (rb == null || !rb.simulated) return;

            if (IsControlLockedByMatchState())
            {
                var raceMgr = Worlzz.Race.RaceManager.Instance;
                if (raceMgr != null && raceMgr.CurrentState != Worlzz.Race.MatchState.Results)
                {
                    // Trước hiệu lệnh GO! (Waiting / Countdown): giữ xe đứng yên tuyệt đối tại vạch xuất phát
                    Velocity = Vector2.zero;
                    rb.angularVelocity = 0f;
                }
                else
                {
                    rb.linearDamping = Mathf.Lerp(rb.linearDamping, idleDrag * 2.5f, Time.fixedDeltaTime * 4f);
                }
                return;
            }

            if (isSpinningOut) return;

            ApplyEngineForce();
            KillOrthogonalVelocity();
            ApplySteering();
        }

        /// <summary>
        /// Tính toán lực gia tốc tiến, lùi và phanh chống trôi.
        /// </summary>
        private void ApplyEngineForce()
        {
            // Xe đang bị chết máy (Engine Stall do giữ ga quá sớm lúc đếm ngược xuất phát)
            if (stallTimer > 0f)
            {
                stallTimer -= Time.fixedDeltaTime;
                rb.linearDamping = Mathf.Lerp(rb.linearDamping, idleDrag * 2f, Time.fixedDeltaTime * 4f);
                return;
            }

            float forwardSpeed = ForwardVelocity;
            float throttle = currentInput.y;
            // Khi kích hoạt Nitro: Miễn nhiễm giảm tốc độ khi đi vào bãi cỏ/cát lún
            float effectiveSurfaceMultiplier = IsNitroActive ? Mathf.Max(surfaceSpeedMultiplier, 1.0f) : surfaceSpeedMultiplier;

            // Bonus tốc độ +1% mỗi Đồng Xu nhặt được trong ván đấu (tối đa +10% kiểu Mario Kart 8, chỉ áp dụng cho người chơi)
            float coinBonusMult = 1.0f;
            if (Application.isPlaying && (!TryGetComponent<Worlzz.AI.CarAIController>(out var aiComp) || !aiComp.enabled))
            {
                var styleSys = Worlzz.Gameplay.RaceStyleAndComboSystem.Instance;
                if (styleSys != null && styleSys.IsLocalPlayerCar(this))
                {
                    coinBonusMult = styleSys.CoinSpeedMultiplier;
                }
            }

            float effectiveMaxSpeed = maxSpeed * effectiveSurfaceMultiplier * coinBonusMult;
            float activeAccel = accelerationFactor * (IsNitroActive ? 1.35f : 1.0f);

            // Xử lý cản tự nhiên khi thả chân ga
            if (Mathf.Approximately(throttle, 0f))
            {
                rb.linearDamping = Mathf.Lerp(rb.linearDamping, idleDrag, Time.fixedDeltaTime * 3f);
            }
            else
            {
                rb.linearDamping = defaultLinearDrag;
            }

            // Trường hợp 1: Nhấn ga tiến (throttle > 0)
            if (throttle > 0f)
            {
                // Nếu đang trôi lùi mà nhấn tiến -> Áp dụng lực phanh hãm lại trước
                if (forwardSpeed < -0.1f)
                {
                    rb.AddForce(transform.up * (throttle * brakeFactor), ForceMode2D.Force);
                }
                // Nếu tốc độ chưa chạm ngưỡng maxSpeed thì tăng tốc dứt khoát
                else if (forwardSpeed < effectiveMaxSpeed)
                {
                    rb.AddForce(transform.up * (throttle * activeAccel), ForceMode2D.Force);
                }
            }
            // Trường hợp 2: Nhấn lùi/phanh (throttle < 0)
            else if (throttle < 0f)
            {
                // Nếu đang tiến mà nhấn lùi -> Đóng vai trò là PHANH chân dứt khoát
                if (forwardSpeed > 0.1f)
                {
                    rb.AddForce(transform.up * (throttle * brakeFactor), ForceMode2D.Force);
                }
                // Nếu xe đã dừng hoặc đang lùi -> Vào số lùi
                else if (forwardSpeed > -maxReverseSpeed * surfaceSpeedMultiplier)
                {
                    rb.AddForce(transform.up * (throttle * reverseFactor), ForceMode2D.Force);
                }
            }
        }

        /// <summary>
        /// Áp dụng đặc tính vật lý cân bằng cho từng dòng xe (Car Archetypes):
        /// - 0: RED TURBO (Supercar - Tốc độ tối đa cao nhất)
        /// - 1: BLUE STREAK (Sports - Cân bằng toàn diện)
        /// - 2: GREEN VIPER (Agile - Ôm cua cực sắc bén)
        /// - 3: YELLOW BEAST (Muscle - Đề-pa cực bốc)
        /// - 4: PURPLE PHANTOM (Drifter - Chuyên gia Drift đường đua)
        /// - 5: ORANGE COMET (Lightweight - Nhẹ, lướt nhanh)
        /// - 6: WHITE GHOST (Interceptor - Tốc độ ổn định đường trường)
        /// - 7: CYBER TRUCK (Heavy Cruiser - Đầm chắc, cản gió đầm)
        /// </summary>
        public void ApplyCarArchetype(int variantIndex)
        {
            EnsureComponents();
            int archetype = Mathf.Abs(variantIndex) % 8;
            switch (archetype)
            {
                case 0: // RED TURBO
                    accelerationFactor = 43f;
                    baseMaxSpeed = 25.2f;
                    turnFactor = 198f;
                    normalDriftFactor = 0.88f;
                    break;
                case 1: // BLUE STREAK
                    accelerationFactor = 44f;
                    baseMaxSpeed = 24.5f;
                    turnFactor = 205f;
                    normalDriftFactor = 0.88f;
                    break;
                case 2: // GREEN VIPER
                    accelerationFactor = 42f;
                    baseMaxSpeed = 23.8f;
                    turnFactor = 225f;
                    normalDriftFactor = 0.85f;
                    break;
                case 3: // YELLOW BEAST
                    accelerationFactor = 48f;
                    baseMaxSpeed = 23.5f;
                    turnFactor = 192f;
                    normalDriftFactor = 0.90f;
                    break;
                case 4: // PURPLE PHANTOM
                    accelerationFactor = 43f;
                    baseMaxSpeed = 24.6f;
                    turnFactor = 212f;
                    normalDriftFactor = 0.91f;
                    handbrakeDriftFactor = 0.96f;
                    break;
                case 5: // ORANGE COMET
                    accelerationFactor = 46f;
                    baseMaxSpeed = 24.2f;
                    turnFactor = 208f;
                    normalDriftFactor = 0.87f;
                    break;
                case 6: // WHITE GHOST
                    accelerationFactor = 44f;
                    baseMaxSpeed = 24.8f;
                    turnFactor = 202f;
                    normalDriftFactor = 0.88f;
                    break;
                case 7: // CYBER TRUCK
                    accelerationFactor = 41f;
                    baseMaxSpeed = 23.2f;
                    turnFactor = 185f;
                    normalDriftFactor = 0.86f;
                    break;
            }
            archetypeBaseMaxSpeed = baseMaxSpeed;
            archetypeBaseAccel = accelerationFactor;
            archetypeBaseTurn = turnFactor;
            archetypeBaseNormalDrift = normalDriftFactor;

            if (hasProgressionUpgradesApplied)
            {
                ApplyProgressionUpgrades(cachedEngineLevel, cachedTurboLevel, cachedHandlingLevel);
            }
            else
            {
                maxSpeed = baseMaxSpeed;
            }
        }

        /// <summary>
        /// Cơ chế KHỬ TRƯỢT NGANG (Lateral Friction Cancellation).
        /// Giữ lại toàn bộ vận tốc hướng tiến/lùi (Forward Velocity) và triệt tiêu vận tốc vuông góc (Lateral Velocity)
        /// theo hệ số driftFactor để tạo độ bám đường như lốp xe cao su.
        /// </summary>
        private void KillOrthogonalVelocity()
        {
            // Chiếu vận tốc lên 2 trục của xe
            Vector2 forwardVelocity = transform.up * Vector2.Dot(Velocity, transform.up);
            Vector2 rightVelocity = transform.right * Vector2.Dot(Velocity, transform.right);

            // Xác định hệ số drift hiện tại (kéo phanh tay thì trượt nhiều hơn, cát lún/cỏ cũng trượt hơn)
            float baseDrift = isHandbrake ? handbrakeDriftFactor : normalDriftFactor;
            float activeDriftFactor = Mathf.Clamp01(baseDrift * surfaceDriftMultiplier);

            // Vận tốc mới = hướng tiến + (hướng ngang * driftFactor)
            Velocity = forwardVelocity + (rightVelocity * activeDriftFactor);
        }

        /// <summary>
        /// Tính toán góc xoay xe theo tốc độ thực tế.
        /// Xe đứng yên không thể quay vô-lăng làm xe tự xoay tại chỗ.
        /// </summary>
        private void ApplySteering()
        {
            float speed = Velocity.magnitude;

            // Nếu xe di chuyển quá chậm thì không thể đánh lái xoay thân xe
            if (speed < minSpeedToTurn)
            {
                rb.angularVelocity = Mathf.Lerp(rb.angularVelocity, 0f, Time.fixedDeltaTime * steeringResponsiveness);
                return;
            }

            // Tỉ lệ tốc độ ảnh hưởng độ nhạy bẻ lái (ở tốc độ vừa phải xe cua mượt nhất)
            float speedFactor = Mathf.Clamp01(speed / (maxSpeed * 0.4f));

            // Xác định hướng tiến hay lùi để đảo lái khi lùi nếu bật invertSteeringOnReverse
            float directionSign = 1f;
            if (invertSteeringOnReverse && ForwardVelocity < -0.1f)
            {
                directionSign = -1f;
            }

            // Tính toán Angular Velocity mục tiêu
            // input.x: -1 (trái) -> góc quay Z dương; 1 (phải) -> góc quay Z âm
            float targetAngularVelocity = -currentInput.x * turnFactor * speedFactor * directionSign;

            // Áp dụng độ trễ điều khiển mượt mà (chống giật góc)
            rb.angularVelocity = Mathf.Lerp(
                rb.angularVelocity,
                targetAngularVelocity,
                Time.fixedDeltaTime * steeringResponsiveness
            );
        }

        #region Combat Effects (Nitro & Spin Out)
        /// <summary>
        /// Kích hoạt tăng tốc tức thì (Nitro Impulse & tạm tăng tốc độ tối đa).
        /// </summary>
        public void ApplyNitro(float impulse = 18f, float speedMultiplier = 1.35f, float duration = 2.5f)
        {
            if (IsControlLockedByMatchState()) return;
            if (nitroCoroutine != null) StopCoroutine(nitroCoroutine);
            nitroCoroutine = StartCoroutine(NitroRoutine(impulse, speedMultiplier, duration));
        }

        private System.Collections.IEnumerator NitroRoutine(float impulse, float speedMultiplier, float duration)
        {
            EnsureComponents();
            maxSpeed = baseMaxSpeed * speedMultiplier;
            if (rb != null)
            {
                rb.AddForce(transform.up * impulse, ForceMode2D.Impulse);
            }
            yield return new WaitForSeconds(duration);
            maxSpeed = baseMaxSpeed;
            nitroCoroutine = null;
        }

        /// <summary>
        /// Kích hoạt hiệu ứng trượt xoay tròn mất lái khi dẫm phải vũng dầu (Oil Slick).
        /// </summary>
        public void ApplySpinOut(float duration = 1.5f)
        {
            if (spinOutCoroutine != null) StopCoroutine(spinOutCoroutine);
            spinOutCoroutine = StartCoroutine(SpinOutRoutine(duration));
        }

        private System.Collections.IEnumerator SpinOutRoutine(float duration)
        {
            isSpinningOut = true;
            float spinDir = (UnityEngine.Random.value > 0.5f) ? 1f : -1f;
            rb.angularVelocity = spinDir * 650f;
            Velocity *= 0.7f; // Giảm tốc độ do trượt xoay
            yield return new WaitForSeconds(duration);
            rb.angularVelocity = 0f;
            isSpinningOut = false;
            spinOutCoroutine = null;
        }
        #endregion
    }
}
