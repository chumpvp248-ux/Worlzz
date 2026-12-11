using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using Worlzz.Car;
using Worlzz.Combat;
using Worlzz.Network;
using Worlzz.Race;

namespace Worlzz.AI
{
    /// <summary>
    /// Bộ điều khiển AI Bot đua xe tự động:
    /// 1. Bám theo Waypoint với đường cong mượt mà (Racing Line).
    /// 2. Điều tiết chân ga thông minh: giảm tốc khi vào cua gắt, đạp lút ga trên đoạn thẳng.
    /// 3. Cảm biến 3 tia Raycast2D (trái, giữa, phải) né vật cản, bẫy dầu và xe khác.
    /// 4. Combat thông minh: Tự động bắn Rocket khi có xe địch trước mặt, thả OilSlick khi bị bám đuôi.
    /// 5. Tự động lùi thoát kẹt (Unstuck) khi va vào tường.
    /// </summary>
    [RequireComponent(typeof(TopDownCarController))]
    [RequireComponent(typeof(Rigidbody2D))]
    public class CarAIController : MonoBehaviour
    {
        [Header("Waypoints & Navigation")]
        [Tooltip("Hệ thống điểm mốc đường đua. Nếu để trống sẽ tự tìm trong Scene.")]
        [SerializeField] private TrackWaypoints trackWaypoints;

        [Tooltip("Khoảng cách tối thiểu để xác nhận xe đã đến Waypoint hiện tại.")]
        [SerializeField] private float waypointReachDistance = 4.5f;

        [Tooltip("Tỷ lệ nhìn trước (Lookahead) về phía waypoint tiếp theo để tạo đường cong mượt mà.")]
        [Range(0f, 0.6f)]
        [SerializeField] private float lookaheadRatio = 0.25f;

        [Tooltip("Góc lệch tối đa (độ) tính là bẻ lái hết cỡ (Steer = 1.0).")]
        [SerializeField] private float maxSteerAngle = 45f;

        [Header("Speed & Cornering Control")]
        [Tooltip("Góc tối đa được xem là đoạn thẳng để tăng tốc tối đa.")]
        [SerializeField] private float straightAngleThreshold = 18f;

        [Tooltip("Góc tối thiểu bắt đầu giảm ga vào cua.")]
        [SerializeField] private float sharpTurnAngleThreshold = 42f;

        [Tooltip("Tốc độ tối đa khi vào cua gắt.")]
        [SerializeField] private float maxCorneringSpeed = 11.5f;

        [Tooltip("Chân ga tối thiểu khi duy trì qua góc cua gắt.")]
        [Range(0.1f, 0.6f)]
        [SerializeField] private float corneringThrottle = 0.45f;

        [Tooltip("Hệ số kỹ năng tối đa của bot (1.0 = Max Speed, 0.8 = Normal, 0.6 = Easy).")]
        [Range(0.5f, 1.0f)]
        [SerializeField] private float skillFactor = 1.0f;

        [Header("Obstacle Avoidance (3 Raycast2D)")]
        [Tooltip("Khoảng cách cảm biến tia giữa (thẳng phía trước).")]
        [SerializeField] private float centerRayDistance = 7.5f;

        [Tooltip("Khoảng cách cảm biến tia trái và tia phải.")]
        [SerializeField] private float sideRayDistance = 5.5f;

        [Tooltip("Góc xòe của tia trái và phải (độ).")]
        [SerializeField] private float sideRayAngle = 26f;

        [Tooltip("Vị trí mũi xe nhô ra phía trước (mét).")]
        [SerializeField] private float frontBumperOffset = 1.6f;

        [Tooltip("Bán kính nửa chiều rộng xe để đặt vị trí 2 đèn pha trái/phải.")]
        [SerializeField] private float carHalfWidth = 0.75f;

        [Tooltip("Độ mạnh của lực bẻ lái né vật cản.")]
        [SerializeField] private float avoidanceForce = 1.4f;

        [Tooltip("Các Layer được xem là chướng ngại vật (Tường, xe đối thủ, vũng dầu,...).")]
        [SerializeField] private LayerMask obstacleLayerMask = ~0;

        [Header("Combat & Item Usage Logic")]
        [Tooltip("Tự động kích hoạt vật phẩm vũ khí khi đủ điều kiện.")]
        [SerializeField] private bool enableCombatAI = true;

        [Tooltip("Tầm phát hiện xe địch phía trước để khai hoả Rocket (mét).")]
        [SerializeField] private float rocketRange = 22f;

        [Tooltip("Góc ngắm thẳng tối đa để bắn tên lửa (độ).")]
        [SerializeField] private float rocketMaxStraightAngle = 18f;

        [Tooltip("Khoảng cách bám sát phía sau để thả bẫy dầu OilSlick (mét).")]
        [SerializeField] private float oilSlickRearDetectionDistance = 7.0f;

        [Tooltip("Góc nón phía sau đuôi xe để kích hoạt OilSlick (độ).")]
        [SerializeField] private float oilSlickRearAngle = 38f;

        [Tooltip("Chu kỳ kiểm tra radar combat (giây) để tối ưu hiệu năng.")]
        [SerializeField] private float combatCheckInterval = 0.15f;

        [Header("Anti-Stuck Mechanism (Chống kẹt tường)")]
        [Tooltip("Thời gian bị kẹt đứng yên trước khi tự động lùi.")]
        [SerializeField] private float stuckDetectionTime = 1.6f;
        [SerializeField] private float unstuckReverseDuration = 1.2f;

        [Header("Gizmos Debug")]
        [SerializeField] private bool showSensorsGizmos = true;

        // References & State
        private TopDownCarController carController;
        private Rigidbody2D rb;
        private CarWeaponController weaponController;
        private CarHealthAndCombat carHealth;
        private RaceProgressTracker progressTracker;
        private NetworkObject netObject;

        private int currentWaypointIndex = 0;
        private float nextCombatCheckTime = 0f;

        // Unstuck State
        private float stuckTimer = 0f;
        private float unstuckTimer = 0f;
        private bool isUnstuckActive = false;
        private float unstuckSteerDir = 1f;

        // Sensor Hit Telemetry (for Gizmos)
        private RaycastHit2D centerHit;
        private RaycastHit2D leftHit;
        private RaycastHit2D rightHit;
        private Vector3 lastTargetPos;

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            rb = GetComponent<Rigidbody2D>();
            weaponController = GetComponent<CarWeaponController>();
            carHealth = GetComponent<CarHealthAndCombat>();
            progressTracker = GetComponent<RaceProgressTracker>();
            netObject = GetComponent<NetworkObject>();
            if (carHealth != null)
            {
                carHealth.OnRespawned -= HandleBotRespawned;
                carHealth.OnRespawned += HandleBotRespawned;
            }
        }

        private void OnDestroy()
        {
            if (carHealth != null)
            {
                carHealth.OnRespawned -= HandleBotRespawned;
            }
        }

        private void HandleBotRespawned()
        {
            FindTrackWaypointsIfNeeded();
            if (trackWaypoints != null && trackWaypoints.WaypointCount > 0)
            {
                currentWaypointIndex = trackWaypoints.GetClosestWaypointIndex(transform.position);
            }
            isUnstuckActive = false;
            stuckTimer = 0f;
        }

        private void OnEnable()
        {
            // Vô hiệu hóa CarInputHandler nếu component AI này được bật (xe Bot)
            if (TryGetComponent<CarInputHandler>(out var playerInput))
            {
                playerInput.enabled = false;
            }
        }

        private void Start()
        {
            FindTrackWaypointsIfNeeded();
            if (trackWaypoints != null && trackWaypoints.WaypointCount > 0)
            {
                currentWaypointIndex = trackWaypoints.GetClosestWaypointIndex(transform.position);
            }

            // Tạo cá tính lái riêng cho từng Bot dựa trên EffectiveRacerId (tránh đoàn AI chạy giống hệt nhau)
            ulong id = carHealth != null ? carHealth.EffectiveRacerId : 101UL;
            int seed = (int)(id % 7);
            skillFactor = Mathf.Clamp(0.88f + seed * 0.02f, 0.85f, 1.0f);
            lookaheadRatio = Mathf.Clamp(0.20f + seed * 0.015f, 0.18f, 0.34f);
        }

        private void Update()
        {
            // Kiểm tra trạng thái mạng: Nếu là xe trong NGO, chỉ Server mới chạy logic AI
            if (netObject != null && netObject.IsSpawned && (netObject.NetworkManager != null && !netObject.NetworkManager.IsServer))
            {
                return;
            }

            // Nếu xe đang bị nổ hoặc đang chờ đếm ngược xuất phát (RaceManager Countdown)
            if (carHealth != null && carHealth.IsDead)
            {
                carController.SetInput(Vector2.zero, false);
                return;
            }

            if (RaceManager.Instance != null && !RaceManager.Instance.CanDrive)
            {
                carController.SetInput(Vector2.zero, false);
                return;
            }

            // Nếu đã về đích, AI chạy chậm lại tận hưởng chiến thắng
            if (progressTracker != null && progressTracker.IsFinished)
            {
                carController.SetInput(new Vector2(0f, 0.2f), false);
                return;
            }

            // 1. Quản lý trạng thái giải kẹt (Unstuck)
            if (HandleUnstuckRoutine())
            {
                return;
            }

            // 2. Lái xe và né vật cản
            DriveTowardsWaypoint();

            // 3. Logic chiến đấu sử dụng Item định kỳ
            if (enableCombatAI && Time.time >= nextCombatCheckTime)
            {
                nextCombatCheckTime = Time.time + combatCheckInterval;
                CheckAndUseCombatItems();
            }
        }

        private void FindTrackWaypointsIfNeeded()
        {
            if (trackWaypoints == null)
            {
                trackWaypoints = FindAnyObjectByType<TrackWaypoints>();
                if (trackWaypoints == null)
                {
                    // Tự động tạo GameObject TrackWaypoints nếu chưa có
                    GameObject wpObj = new GameObject("[TrackWaypoints_Auto]");
                    trackWaypoints = wpObj.AddComponent<TrackWaypoints>();
                    trackWaypoints.InitializeWaypoints();
                }
            }
        }

        #region Waypoint Following & Steering
        /// <summary>
        /// Tính toán góc đánh lái mượt mà tới Waypoint và kết hợp cảm biến né vật cản.
        /// </summary>
        private void DriveTowardsWaypoint()
        {
            if (trackWaypoints == null || trackWaypoints.WaypointCount == 0)
            {
                carController.SetInput(new Vector2(0f, 0.4f), false);
                return;
            }

            Vector3 currentWpPos = trackWaypoints.GetWaypointPosition(currentWaypointIndex);
            float distToWaypoint = Vector2.Distance(transform.position, currentWpPos);

            // Kiểm tra xem đã đến gần Waypoint chưa
            if (distToWaypoint <= waypointReachDistance)
            {
                AdvanceToNextWaypoint();
                currentWpPos = trackWaypoints.GetWaypointPosition(currentWaypointIndex);
            }
            else
            {
                // Kiểm tra phụ: Nếu xe đã vượt qua mặt phẳng Waypoint hiện tại hướng tới điểm kế tiếp
                int nextIndex = trackWaypoints.GetNextWaypointIndex(currentWaypointIndex);
                Vector2 wpToNext = (Vector2)trackWaypoints.GetWaypointPosition(nextIndex) - (Vector2)currentWpPos;
                Vector2 carToWp = (Vector2)currentWpPos - (Vector2)transform.position;

                if (Vector2.Dot(carToWp, wpToNext) < 0f && distToWaypoint < waypointReachDistance * 1.5f)
                {
                    AdvanceToNextWaypoint();
                    currentWpPos = trackWaypoints.GetWaypointPosition(currentWaypointIndex);
                }
            }

            // Tính toán vị trí mục tiêu có nội suy nhìn trước (Lookahead) cho góc ôm cua đẹp
            lastTargetPos = trackWaypoints.GetLookaheadPosition(currentWaypointIndex, lookaheadRatio);
            Vector2 toTarget = ((Vector2)lastTargetPos - (Vector2)transform.position).normalized;

            // Chuyển vector mục tiêu sang hệ toạ độ cục bộ của xe (transform.up là tiến, transform.right là phải)
            Vector2 localDir = transform.InverseTransformDirection(toTarget);

            // Tính góc lệch hướng theo độ (-180..180: Dương = lệch Phải, Âm = lệch Trái)
            float targetAngle = Mathf.Atan2(localDir.x, localDir.y) * Mathf.Rad2Deg;

            // Góc đánh lái thuần túy theo đường đua
            float waypointSteer = Mathf.Clamp(targetAngle / maxSteerAngle, -1f, 1f);

            // 3 tia Raycast2D né vật cản
            float avoidanceSteer = EvaluateObstacleAvoidance(out float speedPenaltyFactor);

            // Tổng hợp input đánh lái cuối cùng
            float finalSteer = Mathf.Clamp(waypointSteer + avoidanceSteer, -1f, 1f);

            // Điều tiết chân ga thông minh (giảm ga khi cua gắt, hết ga trên đoạn thẳng)
            float finalThrottle = CalculateSmartThrottle(Mathf.Abs(targetAngle), speedPenaltyFactor);

            // Kích hoạt phanh tay drift nếu cua gắt ở tốc độ cao (chuẩn Zing Speed ôm cua mượt mà)
            bool handbrake = (Mathf.Abs(targetAngle) > 36f && carController.CurrentSpeed > maxCorneringSpeed * 0.95f);

            // Khi vừa thoát cua drift: Kích hoạt Double Jet (W-W) hoặc bồi N2O bung tốc độ
            if (carController.IsDoubleJetWindowOpen && Mathf.Abs(targetAngle) < 28f)
            {
                carController.TriggerJetBoostTap();
            }

            // Kích hoạt N2O đỏ dự trữ trên đoạn thẳng thông thoáng
            if (carController.StoredN2OTanks > 0 && !carController.IsN2OTankActive && Mathf.Abs(targetAngle) < straightAngleThreshold && carController.CurrentSpeed > 10f)
            {
                carController.ActivateStoredN2O();
            }

            carController.SetInput(new Vector2(finalSteer, finalThrottle), handbrake);
        }

        private void AdvanceToNextWaypoint()
        {
            currentWaypointIndex = trackWaypoints.GetNextWaypointIndex(currentWaypointIndex);
        }

        /// <summary>
        /// Tự động giảm ga khi góc cua gắt, tăng tốc tối đa trên đoạn thẳng.
        /// Tích hợp cơ chế Rubberbanding AI giúp cuộc đua luôn bám sát và kịch tính.
        /// </summary>
        private float CalculateSmartThrottle(float absTurnAngle, float speedPenaltyFactor)
        {
            float dynamicSkill = skillFactor;

            // Rubberbanding AI đối với xe người chơi:
            // - Nếu Bot bị rớt lại phía sau > 18m: Tăng nhẹ ga bám đuổi (10%)
            // - Nếu Bot dẫn trước quá xa > 30m: Giảm nhẹ ga (8%) để cuộc đua cạnh tranh nghẹt thở
            var allCars = CarHealthAndCombat.AllCars;
            for (int i = 0; i < allCars.Count; i++)
            {
                var targetCar = allCars[i];
                if (targetCar != null && targetCar.gameObject != this.gameObject)
                {
                    if (!targetCar.TryGetComponent<CarAIController>(out var ai) || !ai.enabled)
                    {
                        float dist = Vector2.Distance(transform.position, targetCar.transform.position);
                        if (progressTracker != null && targetCar.TryGetComponent<RaceProgressTracker>(out var targetTracker))
                        {
                            if (progressTracker.CurrentRank > targetTracker.CurrentRank && dist > 18f)
                            {
                                dynamicSkill = Mathf.Min(1.15f, skillFactor * 1.10f);
                            }
                            else if (progressTracker.CurrentRank < targetTracker.CurrentRank && dist > 30f)
                            {
                                dynamicSkill = Mathf.Max(0.88f, skillFactor * 0.92f);
                            }
                        }
                        break;
                    }
                }
            }

            float throttle = 1.0f * dynamicSkill;

            // Đoạn thẳng: Tăng tốc tối đa
            if (absTurnAngle <= straightAngleThreshold)
            {
                throttle = 1.0f * dynamicSkill;
            }
            // Góc cua vừa: Giảm ga êm dịu theo độ nghiêng
            else if (absTurnAngle < sharpTurnAngleThreshold)
            {
                float t = (absTurnAngle - straightAngleThreshold) / (sharpTurnAngleThreshold - straightAngleThreshold);
                throttle = Mathf.Lerp(1.0f, 0.72f, t) * dynamicSkill;
            }
            // Góc cua gắt (Hairpin / 90 độ): Giảm tốc độ hoặc phanh nếu đang chạy quá nhanh
            else
            {
                float currentSpeed = carController.CurrentSpeed;
                if (currentSpeed > maxCorneringSpeed)
                {
                    // Xe đang chạy quá nhanh vào cua gắt -> Nhấn phanh hãm tốc
                    throttle = -0.25f;
                }
                else
                {
                    // Duy trì tốc độ vào cua mượt mà
                    throttle = corneringThrottle * dynamicSkill;
                }
            }

            // Áp dụng thêm hệ số giảm tốc nếu đang có vật cản phía trước
            throttle *= speedPenaltyFactor;

            return Mathf.Clamp(throttle, -1f, 1f);
        }
        #endregion

        #region 3 Raycasts Obstacle Avoidance
        /// <summary>
        /// Bắn 3 tia Raycast2D (trái, giữa, phải) từ cản trước để phát hiện và né tránh vật cản.
        /// </summary>
        /// <param name="speedPenalty">Hệ số giảm tốc nếu có vật cản gần trước mặt.</param>
        /// <returns>Giá trị bẻ lái bù trừ (-1 trái, +1 phải).</returns>
        private float EvaluateObstacleAvoidance(out float speedPenalty)
        {
            speedPenalty = 1.0f;
            float avoidanceSteer = 0f;

            Vector2 carPos = transform.position;
            Vector2 forward = transform.up;
            Vector2 right = transform.right;

            // Điểm xuất phát của 3 tia từ cản trước xe
            Vector2 centerOrigin = carPos + (forward * frontBumperOffset);
            Vector2 leftOrigin = centerOrigin - (right * carHalfWidth);
            Vector2 rightOrigin = centerOrigin + (right * carHalfWidth);

            // Hướng bắn của tia trái và phải xòe ra hai bên
            Vector2 leftDir = (Quaternion.Euler(0f, 0f, sideRayAngle) * forward).normalized;
            Vector2 rightDir = (Quaternion.Euler(0f, 0f, -sideRayAngle) * forward).normalized;

            // Thực hiện Raycast và lọc bỏ Checkpoint/Hộp quà/Bản thân xe
            centerHit = CastFilteredRay(centerOrigin, forward, centerRayDistance);
            leftHit = CastFilteredRay(leftOrigin, leftDir, sideRayDistance);
            rightHit = CastFilteredRay(rightOrigin, rightDir, sideRayDistance);

            bool hitCenter = centerHit.collider != null;
            bool hitLeft = leftHit.collider != null;
            bool hitRight = rightHit.collider != null;

            // 1. Phản ứng với tia bên Trái -> Bẻ lái sang Phải
            if (hitLeft)
            {
                float weight = 1f - (leftHit.distance / sideRayDistance);
                avoidanceSteer += weight * avoidanceForce;
            }

            // 2. Phản ứng với tia bên Phải -> Bẻ lái sang Trái
            if (hitRight)
            {
                float weight = 1f - (rightHit.distance / sideRayDistance);
                avoidanceSteer -= weight * avoidanceForce;
            }

            // 3. Phản ứng với tia ở Giữa (Vật cản trực diện)
            if (hitCenter)
            {
                float centerDistance = centerHit.distance;
                float urgency = 1f - (centerDistance / centerRayDistance);

                // Giảm ga hoặc phanh gấp khi vật cản quá gần mũi xe
                speedPenalty = Mathf.Lerp(0.8f, 0.1f, urgency);

                // Ưu tiên bẻ lái về phía thoáng hơn
                float leftSpace = hitLeft ? leftHit.distance : sideRayDistance;
                float rightSpace = hitRight ? rightHit.distance : sideRayDistance;

                if (leftSpace > rightSpace)
                {
                    avoidanceSteer -= urgency * (avoidanceForce * 1.5f); // Né sang trái
                }
                else
                {
                    avoidanceSteer += urgency * (avoidanceForce * 1.5f); // Né sang phải
                }
            }

            return Mathf.Clamp(avoidanceSteer, -1.5f, 1.5f);
        }

        /// <summary>
        /// Bắn tia Raycast và lọc bỏ collider của xe bản thân, TrackCheckpoint và Hộp quà (Item Box).
        /// </summary>
        private RaycastHit2D CastFilteredRay(Vector2 origin, Vector2 direction, float distance)
        {
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, direction, distance, obstacleLayerMask);
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit2D hit = hits[i];
                if (hit.collider == null) continue;

                // Bỏ qua các collider thuộc chính xe này
                if (hit.collider.transform.IsChildOf(transform)) continue;

                // Bỏ qua các trigger không phải chướng ngại vật (Checkpoint, ItemBox, SpeedBoostPad, Coin, OffRoad) để Bot chủ động ăn Boost & Xu
                if (hit.collider.isTrigger)
                {
                    bool isDangerTrigger = hit.collider.GetComponent<OilSlick>() != null
                        || hit.collider.GetComponent<Worlzz.Environment.ToxicChemicalPuddle>() != null
                        || hit.collider.GetComponent<Worlzz.Environment.MovingHazard>() != null
                        || hit.collider.GetComponent<Worlzz.Environment.TrainTriggerProxy>() != null
                        || hit.collider.GetComponent<Worlzz.Environment.TrainCrossingHazard>() != null;
                    if (!isDangerTrigger) continue;
                }

                // Đây là vật cản hợp lệ (Tường, xe khác, bẫy dầu, hóa chất, tàu hỏa)
                return hit;
            }

            return default;
        }
        #endregion

        #region Combat & Smart Item Logic
        /// <summary>
        /// Kiểm tra vũ khí đang giữ và kích hoạt thông minh:
        /// - Rocket: Bắn khi có đối thủ trong tầm ngắm thẳng phía trước.
        /// - OilSlick: Thả bẫy khi có đối thủ bám sát phía sau đuôi xe.
        /// - Nitro: Kích hoạt khi đang trên đoạn thẳng thông thoáng.
        /// </summary>
        private void CheckAndUseCombatItems()
        {
            if (weaponController == null || weaponController.CurrentItem == ItemType.None) return;

            ItemType currentItem = weaponController.CurrentItem;

            // 1. Phản xạ phòng thủ khẩn cấp khi có tên lửa tầm nhiệt địch bám sát phía sau
            if (IsIncomingMissileThreat())
            {
                if (currentItem == ItemType.Shield || currentItem == ItemType.EmpShockwave || currentItem == ItemType.OilSlick)
                {
                    weaponController.TriggerUseItem(); // Kích hoạt Khiên / EMP phá tên lửa hoặc Thả dầu đánh chặn
                    return;
                }
                else if (currentItem == ItemType.Nitro || currentItem == ItemType.Star)
                {
                    weaponController.TriggerUseItem(); // Bung nitro bứt tốc hoặc sao bất tử để thoát nạn
                    return;
                }
            }

            switch (currentItem)
            {
                case ItemType.Rocket:
                    if (IsEnemyCarInFrontStraight())
                    {
                        weaponController.TriggerUseItem();
                    }
                    break;

                case ItemType.OilSlick:
                    if (IsEnemyCarTailgating())
                    {
                        weaponController.TriggerUseItem();
                    }
                    break;

                case ItemType.Nitro:
                    // Thông minh: Bật Nitro khi đang đi thẳng và phía trước không vướng vật cản
                    if (centerHit.collider == null && carController.CurrentSpeed > 6.0f)
                    {
                        weaponController.TriggerUseItem();
                    }
                    break;

                case ItemType.Star:
                    // Bật Ngôi Sao Bất Tử khi đang có xe đối thủ trong tầm húc hoặc đang tăng tốc
                    if (carController.CurrentSpeed > 5.0f)
                    {
                        weaponController.TriggerUseItem();
                    }
                    break;

                case ItemType.Shield:
                    // Bật Khiên phòng thủ khi có xe áp sát hoặc máu dưới 65%
                    if ((carHealth != null && carHealth.CurrentHealth < 65) || IsEnemyCarTailgating())
                    {
                        weaponController.TriggerUseItem();
                    }
                    break;

                case ItemType.EmpShockwave:
                    if (CountNearbyRivalCars(13.5f) >= 1)
                    {
                        weaponController.TriggerUseItem();
                    }
                    break;
            }
        }

        private int CountNearbyRivalCars(float radius)
        {
            int count = 0;
            var allCars = CarHealthAndCombat.AllCars;
            Vector2 myPos = transform.position;
            for (int i = 0; i < allCars.Count; i++)
            {
                var c = allCars[i];
                if (c == null || c.gameObject == gameObject || c.IsDead) continue;
                if (Vector2.Distance(myPos, c.transform.position) <= radius) count++;
            }
            return count;
        }

        /// <summary>
        /// Quét tìm xem có xe đối thủ phía trước trong tầm bắn thẳng của Rocket không.
        /// </summary>
        private bool IsEnemyCarInFrontStraight()
        {
            var allCars = CarHealthAndCombat.AllCars;
            Vector2 myPos = transform.position;
            Vector2 forward = transform.up;

            for (int i = 0; i < allCars.Count; i++)
            {
                CarHealthAndCombat car = allCars[i];
                if (car == null || car.gameObject == gameObject || car.IsDead) continue;

                Vector2 toEnemy = (Vector2)car.transform.position - myPos;
                float dist = toEnemy.magnitude;

                // Nằm trong tầm bắn hiệu quả (3m đến 22m)
                if (dist >= 3.0f && dist <= rocketRange)
                {
                    // Kiểm tra góc ngắm thẳng
                    float angle = Vector2.Angle(forward, toEnemy.normalized);
                    if (angle <= rocketMaxStraightAngle)
                    {
                        // Kiểm tra không có bức tường nào chắn giữa xe mình và đối thủ
                        RaycastHit2D wallCheck = Physics2D.Raycast(myPos + forward * frontBumperOffset, toEnemy.normalized, dist, obstacleLayerMask);
                        if (wallCheck.collider == null || wallCheck.collider.transform.IsChildOf(car.transform))
                        {
                            return true; // Đủ điều kiện phóng Rocket!
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Quét tìm xem có xe đối thủ bám sát ngay phía sau đuôi xe để thả bẫy dầu OilSlick.
        /// </summary>
        private bool IsEnemyCarTailgating()
        {
            var allCars = CarHealthAndCombat.AllCars;
            Vector2 myPos = transform.position;
            Vector2 backward = -transform.up;

            for (int i = 0; i < allCars.Count; i++)
            {
                CarHealthAndCombat car = allCars[i];
                if (car == null || car.gameObject == gameObject || car.IsDead) continue;

                Vector2 toEnemy = (Vector2)car.transform.position - myPos;
                float dist = toEnemy.magnitude;

                // Xe đối thủ đang áp sát đuôi trong bán kính gần
                if (dist <= oilSlickRearDetectionDistance)
                {
                    float angle = Vector2.Angle(backward, toEnemy.normalized);
                    if (angle <= oilSlickRearAngle)
                    {
                        return true; // Xe địch đang bám sát đuôi -> Thả bẫy dầu ngay!
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Phát hiện xem có tên lửa tầm nhiệt địch đang khóa mục tiêu và lao về phía xe mình không.
        /// </summary>
        private bool IsIncomingMissileThreat()
        {
            var activeRockets = HomingRocket.ActiveRockets;
            if (activeRockets == null || activeRockets.Count == 0) return false;

            ulong myId = (carHealth != null)
                ? carHealth.EffectiveRacerId
                : ((netObject != null && netObject.IsSpawned && netObject.NetworkManager != null && netObject.NetworkManager.IsListening)
                    ? netObject.OwnerClientId : ulong.MaxValue);

            for (int i = 0; i < activeRockets.Count; i++)
            {
                var r = activeRockets[i];
                if (r == null) continue;

                bool targetsMe = (r.TargetOwnerClientId == myId) || (r.CurrentTarget == transform);
                if (targetsMe)
                {
                    float d = Vector2.Distance(r.transform.position, transform.position);
                    if (d < 22f) return true;
                }
            }

            return false;
        }
        #endregion

        #region Anti-Stuck Routine
        /// <summary>
        /// Phát hiện xe bị kẹt vào bờ tường/chướng ngại vật và tự động lùi thoát kẹt.
        /// </summary>
        private bool HandleUnstuckRoutine()
        {
            if (isUnstuckActive)
            {
                unstuckTimer -= Time.deltaTime;
                // Nhấn số lùi và đánh lái ngược hướng kẹt
                carController.SetInput(new Vector2(unstuckSteerDir, -1.0f), false);

                if (unstuckTimer <= 0f)
                {
                    isUnstuckActive = false;
                    stuckTimer = 0f;
                }
                return true;
            }

            // Xe đang cố đạp ga nhưng tốc độ thực tế gần như đứng yên (< 0.8)
            if (carController.CurrentSpeed < 0.8f && Mathf.Abs(carController.ThrottleInput) > 0.2f)
            {
                stuckTimer += Time.deltaTime;
                if (stuckTimer >= stuckDetectionTime)
                {
                    // Kích hoạt giải kẹt: Lùi trong 1.2 giây
                    isUnstuckActive = true;
                    unstuckTimer = unstuckReverseDuration;
                    unstuckSteerDir = (Random.value > 0.5f) ? 1f : -1f;
                    stuckTimer = 0f;
                    return true;
                }
            }
            else
            {
                stuckTimer = Mathf.Max(0f, stuckTimer - Time.deltaTime * 2f);
            }

            return false;
        }
        #endregion

        #region Scene View Gizmos
        private void OnDrawGizmosSelected()
        {
            if (!showSensorsGizmos) return;

            Vector3 carPos = transform.position;
            Vector3 forward = transform.up;
            Vector3 right = transform.right;

            Vector3 centerOrigin = carPos + (forward * frontBumperOffset);
            Vector3 leftOrigin = centerOrigin - (right * carHalfWidth);
            Vector3 rightOrigin = centerOrigin + (right * carHalfWidth);

            Vector3 leftDir = Quaternion.Euler(0f, 0f, sideRayAngle) * forward;
            Vector3 rightDir = Quaternion.Euler(0f, 0f, -sideRayAngle) * forward;

            // 1. Vẽ tia cảm biến giữa
            Gizmos.color = (centerHit.collider != null) ? Color.red : Color.green;
            Vector3 centerEnd = (centerHit.collider != null) ? (Vector3)centerHit.point : (centerOrigin + forward * centerRayDistance);
            Gizmos.DrawLine(centerOrigin, centerEnd);
            Gizmos.DrawWireSphere(centerEnd, 0.15f);

            // 2. Vẽ tia cảm biến trái
            Gizmos.color = (leftHit.collider != null) ? Color.red : Color.green;
            Vector3 leftEnd = (leftHit.collider != null) ? (Vector3)leftHit.point : (leftOrigin + leftDir * sideRayDistance);
            Gizmos.DrawLine(leftOrigin, leftEnd);
            Gizmos.DrawWireSphere(leftEnd, 0.15f);

            // 3. Vẽ tia cảm biến phải
            Gizmos.color = (rightHit.collider != null) ? Color.red : Color.green;
            Vector3 rightEnd = (rightHit.collider != null) ? (Vector3)rightHit.point : (rightOrigin + rightDir * sideRayDistance);
            Gizmos.DrawLine(rightOrigin, rightEnd);
            Gizmos.DrawWireSphere(rightEnd, 0.15f);

            // 4. Vẽ đường nối tới Waypoint mục tiêu
            if (Application.isPlaying && lastTargetPos != Vector3.zero)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(carPos, lastTargetPos);
                Gizmos.DrawWireSphere(lastTargetPos, 0.4f);
            }

            // 5. Vẽ radar Rocket phía trước
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.25f);
            Gizmos.DrawWireSphere(carPos + forward * (rocketRange * 0.5f), rocketRange * 0.5f);

            // 6. Vẽ radar OilSlick phía sau
            Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.25f);
            Gizmos.DrawWireSphere(carPos - forward * (oilSlickRearDetectionDistance * 0.5f), oilSlickRearDetectionDistance * 0.5f);
        }
        #endregion
    }
}
