using System;
using Unity.Netcode;
using UnityEngine;
using Worlzz.AI;
using Worlzz.Car;

namespace Worlzz.Race
{
    /// <summary>
    /// Gắn trên mỗi xe để theo dõi tiến độ đua, số vòng (Lap), thứ hạng (Rank)
    /// và ngăn ngừa hành vi gian lận đi tắt hoặc đi lùi chiều.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class RaceProgressTracker : NetworkBehaviour
    {
        [Header("Race Rules")]
        [Tooltip("Số vòng đua tối đa cần hoàn thành để về đích.")]
        [SerializeField] private int maxLaps = 3;

        [Header("Wrong Way Detection Tuning")]
        [Tooltip("Thời gian (giây) đi ngược chiều liên tục để xác nhận và bật cảnh báo.")]
        [SerializeField] private float wrongWayConfirmTime = 1.25f;
        [Tooltip("Ngưỡng góc tích vô hướng ngược với hướng đường (âm càng lớn là càng ngược).")]
        [SerializeField] private float wrongWayDotThreshold = -0.38f;

        [Header("Network Synchronized State")]
        public NetworkVariable<int> currentLap = new NetworkVariable<int>(
            1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public NetworkVariable<int> currentRank = new NetworkVariable<int>(
            1,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public NetworkVariable<bool> isFinished = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public NetworkVariable<bool> isWrongWay = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private int offlineLap = 1;
        private int offlineRank = 1;
        private bool offlineFinished = false;
        private bool offlineWrongWay = false;

        // State trên Server
        private int lastCheckpointIndex = -1;
        private float distanceToNext;
        private float finishTime;

        // Wrong-way internal state
        private float wrongWayTimer = 0f;
        private TrackWaypoints cachedWaypoints;
        private TopDownCarController carController;
        private Worlzz.Network.CarHealthAndCombat carHealth;

        // Off-Track Warning & Auto-Destroy/Respawn state (Cảnh báo ra khỏi đường đua & Nổ xe hồi sinh về đoạn cũ)
        [Header("Off-Track Detection & Respawn")]
        [Tooltip("Khoảng cách từ tim đường (mét) được coi là đang nằm an toàn trên mặt đường nhựa.")]
        [SerializeField] private float safeRoadHalfWidth = 7.5f;
        [Tooltip("Khoảng cách vượt ra khỏi tim đường (mét) bắt đầu bật cảnh báo lệch khỏi đường đua.")]
        [SerializeField] private float offTrackWarningDistance = 9.0f;
        [Tooltip("Khoảng cách vượt quá xa khỏi đường đua (mét) sẽ kích hoạt nổ xe tức thì.")]
        [SerializeField] private float offTrackMaxInstantDistance = 17.5f;
        [Tooltip("Thời gian đếm ngược cảnh báo (giây) trước khi phá hủy xe và đưa về đoạn đường cũ.")]
        [SerializeField] private float offTrackGraceDuration = 1.6f;

        private float offTrackTimer = 0f;
        private float postRespawnGraceTimer = 0f;
        private bool isOffTrackWarning = false;
        private float currentDistanceFromRoad = 0f;
        private Vector3 lastValidRoadPos;
        private Quaternion lastValidRoadRot = Quaternion.identity;
        private bool hasValidRoadPose = false;

        // Lưu trữ kỷ lục Best Lap theo thời gian thực
        private float currentLapStartTime;
        private float currentLapTime;
        private float lastLapTime;
        private float bestLapTime = float.MaxValue;
        private bool hasNewBestLap = false;

        // Events
        public event Action<int> OnLapCompleted;
        public event Action<int> OnRaceFinished; // (finalRank)
        public static event Action<float> OnNewPersonalBestLap; // (newBestTime)

        public int CurrentLap => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? currentLap.Value : offlineLap;
        public int CurrentRank => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? currentRank.Value : offlineRank;
        public int MaxLaps => maxLaps;
        public bool IsFinished => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? isFinished.Value : offlineFinished;
        public bool IsWrongWay => (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? isWrongWay.Value : offlineWrongWay;
        public float DistanceToNext => distanceToNext;
        public int LastCheckpointIndex => lastCheckpointIndex;
        public float FinishTime => finishTime;
        public float CurrentLapTime => currentLapTime;
        public float LastLapTime => lastLapTime;
        public float BestLapTime => bestLapTime;
        public bool HasNewBestLap => hasNewBestLap;
        public bool IsOffTrackWarning => isOffTrackWarning;
        public float OffTrackCountdownRemaining => Mathf.Max(0f, offTrackGraceDuration - offTrackTimer);
        public float CurrentDistanceFromRoad => currentDistanceFromRoad;
        public Vector3 LastValidRoadPos => lastValidRoadPos;
        public Quaternion LastValidRoadRot => lastValidRoadRot;

        public ulong EffectiveRacerId
        {
            get
            {
                if (carHealth == null) carHealth = GetComponent<Worlzz.Network.CarHealthAndCombat>();
                if (carHealth != null) return carHealth.EffectiveRacerId;
                bool isNet = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
                return isNet ? OwnerClientId : 0UL;
            }
        }

        /// <summary>
        /// Điểm số tiến độ tổng hợp dùng để sắp xếp thứ hạng theo thời gian thực:
        /// - Vòng cao hơn luôn đứng trước.
        /// - Cùng vòng: Checkpoint cao hơn đứng trước.
        /// - Cùng Checkpoint: Xe nào gần Checkpoint tiếp theo hơn đứng trước (-khoảng cách).
        /// </summary>
        public float ProgressScore { get; private set; }

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            carHealth = GetComponent<Worlzz.Network.CarHealthAndCombat>();
            if (carHealth != null)
            {
                carHealth.OnRespawned -= HandleCarRespawned;
                carHealth.OnRespawned += HandleCarRespawned;
            }
            if (safeRoadHalfWidth > 8.0f) safeRoadHalfWidth = 7.5f;
            if (offTrackWarningDistance > 9.5f) offTrackWarningDistance = 9.0f;
            if (offTrackMaxInstantDistance > 18.5f) offTrackMaxInstantDistance = 17.5f;
            if (offTrackGraceDuration > 1.8f) offTrackGraceDuration = 1.6f;

            lastValidRoadPos = transform.position;
            lastValidRoadRot = transform.rotation;
        }

        private void HandleCarRespawned()
        {
            isOffTrackWarning = false;
            offTrackTimer = 0f;
            postRespawnGraceTimer = 1.5f;
        }

        private void Start()
        {
            string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bestLapTime = PlayerPrefs.GetFloat($"BestLap_{sceneName}", float.MaxValue);
            currentLapStartTime = Time.time;

            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                offlineLap = 1;
                offlineRank = 1;
                offlineFinished = false;
                offlineWrongWay = false;
                lastCheckpointIndex = -1;

                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.RegisterRacer(this);
                }
            }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.UnregisterRacer(this);
                }
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer)
            {
                currentLap.Value = 1;
                currentRank.Value = 1;
                isFinished.Value = false;
                isWrongWay.Value = false;
                lastCheckpointIndex = -1;

                if (RaceManager.Instance != null)
                {
                    RaceManager.Instance.RegisterRacer(this);
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();

            if (IsServer && RaceManager.Instance != null)
            {
                RaceManager.Instance.UnregisterRacer(this);
            }
        }

        private void Update()
        {
            bool isArenaMode = Worlzz.GameModes.BattleArenaManager.Instance != null && Worlzz.GameModes.BattleArenaManager.Instance.IsArenaActive;

            if (!isArenaMode && RaceManager.Instance != null && RaceManager.Instance.CanDrive && !IsFinished)
            {
                currentLapTime = Time.time - currentLapStartTime;
            }

            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;

            if (!isArenaMode)
            {
                UpdateProgressScore();
            }
            if (RaceManager.Instance == null || RaceManager.Instance.CanDrive)
            {
                EvaluateOffTrackBounds(Time.deltaTime);
            }
        }

        /// <summary>
        /// Kiểm tra khoảng cách xe so với mặt đường đua thực tế:
        /// - Khi xe nằm trên đường (<= safeRoadHalfWidth): lưu lại toạ độ & hướng của đoạn đường hợp lệ vừa đi qua.
        /// - Khi xe lao ra khỏi đường quá xa (> offTrackWarningDistance): bật cảnh báo đếm ngược trên HUD.
        /// - Khi hết thời gian cảnh báo hoặc đi quá xa (> offTrackMaxInstantDistance): phá hủy xe (nổ xe) và hồi sinh lại ở đoạn đường cũ.
        /// </summary>
        public void EvaluateOffTrackBounds(float dt)
        {
            if (IsFinished)
            {
                isOffTrackWarning = false;
                offTrackTimer = 0f;
                return;
            }

            if (carHealth == null) carHealth = GetComponent<Worlzz.Network.CarHealthAndCombat>();
            if (carHealth != null && carHealth.IsDead)
            {
                isOffTrackWarning = false;
                offTrackTimer = 0f;
                return;
            }

            if (cachedWaypoints == null)
            {
                cachedWaypoints = TrackWaypoints.Instance ?? FindAnyObjectByType<TrackWaypoints>();
            }
            if (cachedWaypoints == null || cachedWaypoints.WaypointCount < 2) return;

            if (!cachedWaypoints.GetNearestPointOnSmoothRoad(transform.position, out Vector3 roadPt, out Vector3 roadFwd, out float distFromRoad))
            {
                return;
            }

            currentDistanceFromRoad = distFromRoad;
            float roadAngle = Mathf.Atan2(roadFwd.y, roadFwd.x) * Mathf.Rad2Deg - 90f;
            Quaternion roadRot = Quaternion.Euler(0f, 0f, roadAngle);

            if (!hasValidRoadPose)
            {
                lastValidRoadPos = roadPt;
                lastValidRoadRot = roadRot;
                hasValidRoadPose = true;
            }

            if (postRespawnGraceTimer > 0f)
            {
                postRespawnGraceTimer = Mathf.Max(0f, postRespawnGraceTimer - dt);
                isOffTrackWarning = false;
                offTrackTimer = 0f;
                if (distFromRoad <= safeRoadHalfWidth)
                {
                    lastValidRoadPos = roadPt;
                    lastValidRoadRot = roadRot;
                    hasValidRoadPose = true;
                }
                return;
            }

            // 1. Xe đang nằm an toàn trên mặt đường đua
            if (distFromRoad <= safeRoadHalfWidth)
            {
                if (!IsWrongWay)
                {
                    lastValidRoadPos = roadPt;
                    lastValidRoadRot = roadRot;
                    hasValidRoadPose = true;
                }
                offTrackTimer = Mathf.Max(0f, offTrackTimer - dt * 3.0f);
                if (offTrackTimer <= 0.05f)
                {
                    isOffTrackWarning = false;
                }
                return;
            }

            // 2. Xe đang ở rìa lề cỏ nhẹ (giữa safeRoadHalfWidth và offTrackWarningDistance)
            if (distFromRoad <= offTrackWarningDistance)
            {
                offTrackTimer = Mathf.Max(0f, offTrackTimer - dt * 1.5f);
                if (offTrackTimer <= 0.05f)
                {
                    isOffTrackWarning = false;
                }
                return;
            }

            // 3. Xe đã văng ra khỏi đường đua quá xa (> offTrackWarningDistance) -> Bật cảnh báo!
            isOffTrackWarning = true;
            offTrackTimer += dt;

            if (distFromRoad >= offTrackMaxInstantDistance || offTrackTimer >= offTrackGraceDuration)
            {
                isOffTrackWarning = false;
                offTrackTimer = 0f;

                if (carHealth != null)
                {
                    carHealth.ForceDestroyAndRespawnAtPose(lastValidRoadPos, lastValidRoadRot);
                }
                else
                {
                    transform.SetPositionAndRotation(lastValidRoadPos, lastValidRoadRot);
                    if (TryGetComponent<Rigidbody2D>(out var rb2d))
                    {
                        rb2d.position = new Vector2(lastValidRoadPos.x, lastValidRoadPos.y);
                        rb2d.rotation = lastValidRoadRot.eulerAngles.z;
                        rb2d.linearVelocity = Vector2.zero;
                        rb2d.angularVelocity = 0f;
                        Physics2D.SyncTransforms();
                    }
                    if (carController != null) carController.ResetPhysics();
                }
            }
        }

        /// <summary>
        /// Tính toán khoảng cách đến Checkpoint tiếp theo và tổng điểm tiến độ.
        /// Đồng thời kiểm tra ngược chiều dựa trên tiếp tuyến đường đua thực tế.
        /// </summary>
        private void UpdateProgressScore()
        {
            if (RaceManager.Instance == null) return;

            if (cachedWaypoints == null)
            {
                cachedWaypoints = TrackWaypoints.Instance;
                if (cachedWaypoints == null)
                {
                    cachedWaypoints = FindAnyObjectByType<TrackWaypoints>();
                }
            }

            int totalCheckpoints = RaceManager.Instance.TotalCheckpoints;
            if (totalCheckpoints > 0)
            {
                int nextIndex = (lastCheckpointIndex + 1) % totalCheckpoints;
                TrackCheckpoint nextCp = RaceManager.Instance.GetCheckpoint(nextIndex);
                if (nextCp != null)
                {
                    distanceToNext = Vector2.Distance(transform.position, nextCp.transform.position);

                    // Đánh giá trạng thái đi ngược chiều với khả năng chống báo sai khi ôm cua/drift
                    EvaluateWrongWay(nextCp, totalCheckpoints);
                }
            }

            if (IsFinished)
            {
                // Người đã về đích giữ nguyên điểm số cao nhất theo thứ tự về đích
                ProgressScore = 10_000_000f + (100_000f - finishTime);
            }
            else if (cachedWaypoints != null && cachedWaypoints.WaypointCount >= 2)
            {
                // Sử dụng hàm tính điểm tổng tiến độ liên tục (mét) dọc theo tim đường đua
                ProgressScore = cachedWaypoints.GetTotalProgress(CurrentLap, lastCheckpointIndex, transform.position);
            }
            else if (totalCheckpoints > 0)
            {
                // Fallback nếu không có TrackWaypoints: Sử dụng Checkpoints chuẩn hóa
                float lapLength = totalCheckpoints * 100f;
                int effectiveLap = Mathf.Max(0, CurrentLap - 1);
                int effectiveCp = Mathf.Max(0, lastCheckpointIndex);
                float cpProgress = (effectiveCp * 100f) + Mathf.Max(0f, 100f - distanceToNext);
                ProgressScore = (effectiveLap * lapLength) + cpProgress;
            }
        }

        /// <summary>
        /// Đánh giá trạng thái đi ngược chiều với khả năng chống báo động giả (False Alarm)
        /// khi ôm cua gắt, trượt drift hoặc đứng yên tại chỗ.
        /// </summary>
        private void EvaluateWrongWay(TrackCheckpoint nextCp, int totalCheckpoints)
        {
            if (IsFinished || lastCheckpointIndex == -1)
            {
                wrongWayTimer = 0f;
                SetWrongWayState(false);
                return;
            }

            // 1. Xác định hướng tiếp tuyến (Track Tangent) của đường đua tại vị trí hiện tại
            Vector2 trackTangent = Vector2.zero;

            if (cachedWaypoints == null)
            {
                cachedWaypoints = TrackWaypoints.Instance;
            }

            if (cachedWaypoints != null && cachedWaypoints.WaypointCount >= 2)
            {
                int closestWp = cachedWaypoints.GetClosestWaypointIndex(transform.position);
                int nextWp = cachedWaypoints.GetNextWaypointIndex(closestWp);
                trackTangent = ((Vector2)cachedWaypoints.GetWaypointPosition(nextWp) - (Vector2)cachedWaypoints.GetWaypointPosition(closestWp)).normalized;
            }
            else
            {
                // Fallback: Vector từ Checkpoint trước đến Checkpoint tiếp theo
                int lastIdx = Mathf.Max(0, lastCheckpointIndex);
                TrackCheckpoint lastCp = RaceManager.Instance.GetCheckpoint(lastIdx);
                if (lastCp != null && nextCp != null && lastCp != nextCp)
                {
                    trackTangent = ((Vector2)nextCp.transform.position - (Vector2)lastCp.transform.position).normalized;
                }
                else if (nextCp != null)
                {
                    trackTangent = nextCp.transform.up; // Checkpoint có transform.up hướng theo đường đua
                }
            }

            if (trackTangent.sqrMagnitude < 0.01f)
            {
                trackTangent = ((Vector2)nextCp.transform.position - (Vector2)transform.position).normalized;
            }

            // 2. Tính toán độ lệch hướng giữa mũi xe (transform.up) và tiếp tuyến đường
            float headingDot = Vector2.Dot(transform.up, trackTangent);

            // 3. Vận tốc xe di chuyển
            float currentSpeed = (carController != null) ? carController.CurrentSpeed : 0f;
            float forwardVelocity = (carController != null) ? carController.ForwardVelocity : 0f;
            float velocityAlongTrack = (carController != null) ? Vector2.Dot(carController.Velocity, trackTangent) : 0f;

            // 4. Điều kiện nghi vấn ngược chiều:
            // - Mũi xe quay ngược với đường đua (headingDot < wrongWayDotThreshold, vd -0.38)
            // - HOẶC xe đang thụt lùi mạnh dọc theo đường đua (velocityAlongTrack < -1.8 m/s hoặc forwardVelocity < -1.8 m/s)
            // - VÀ xe đang thực sự di chuyển (currentSpeed > 1.2 m/s) hoặc đầu xe xoay ngược hẳn (headingDot < -0.7)
            bool isHeadingBackwards = headingDot < wrongWayDotThreshold;
            bool isMovingBackwards = velocityAlongTrack < -1.5f || forwardVelocity < -1.5f;
            bool isActivelyWrong = (isHeadingBackwards && currentSpeed > 1.2f) ||
                                  (headingDot < -0.65f) ||
                                  isMovingBackwards;

            if (isActivelyWrong)
            {
                wrongWayTimer += Time.deltaTime;
                if (wrongWayTimer >= wrongWayConfirmTime)
                {
                    SetWrongWayState(true);
                }
            }
            else
            {
                // Nếu xe đang quay đầu đúng hướng (headingDot > 0.15f) hoặc đang phóng nhanh theo hướng đua
                if (headingDot > 0.15f || velocityAlongTrack > 1.0f)
                {
                    wrongWayTimer = Mathf.Max(0f, wrongWayTimer - Time.deltaTime * 3.5f);
                    if (wrongWayTimer <= 0.2f)
                    {
                        SetWrongWayState(false);
                    }
                }
            }
        }

        private void SetWrongWayState(bool wrong)
        {
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                if (IsServer && isWrongWay.Value != wrong)
                {
                    isWrongWay.Value = wrong;
                }
            }
            else
            {
                offlineWrongWay = wrong;
            }
        }

        /// <summary>
        /// Xử lý khi xe đi qua một Checkpoint.
        /// Ngăn ngừa gian lận bỏ bước hoặc đi lùi.
        /// </summary>
        public void OnPassCheckpoint(TrackCheckpoint checkpoint)
        {
            if (Worlzz.GameModes.BattleArenaManager.Instance != null && Worlzz.GameModes.BattleArenaManager.Instance.IsArenaActive)
            {
                return;
            }

            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || IsFinished) return;

            int cpIndex = checkpoint.CheckpointIndex;
            int totalCheckpoints = RaceManager.Instance != null ? RaceManager.Instance.TotalCheckpoints : 1;

            // Nếu xe mới bắt đầu xuất phát và đi qua vạch số 0 (hoặc vạch số 1 nếu đệm)
            if (lastCheckpointIndex == -1)
            {
                if (cpIndex == 0 || cpIndex == 1)
                {
                    lastCheckpointIndex = cpIndex;
                    wrongWayTimer = 0f;
                    SetWrongWayState(false);
                }
                return;
            }

            int expectedIndex = (lastCheckpointIndex + 1) % totalCheckpoints;

            // Đúng trình tự: Đi qua Checkpoint tiếp theo hợp lệ
            if (cpIndex == expectedIndex)
            {
                // Nếu hoàn thành đủ 1 vòng (đi qua lại vạch đích 0)
                if (cpIndex == 0)
                {
                    // Ghi nhận thời gian vòng vừa hoàn thành (Lap Time)
                    if (currentLapStartTime > 0f)
                    {
                        float completedDuration = Time.time - currentLapStartTime;
                        lastLapTime = completedDuration;
                        currentLapStartTime = Time.time;

                        string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                        if (completedDuration < bestLapTime)
                        {
                            bestLapTime = completedDuration;
                            hasNewBestLap = true;
                            PlayerPrefs.SetFloat($"BestLap_{scene}", bestLapTime);
                            PlayerPrefs.Save();
                            OnNewPersonalBestLap?.Invoke(bestLapTime);
                            Debug.Log($"[RaceProgressTracker] KỶ LỤC VÒNG ĐUA MỚI: {bestLapTime:F2}s!");
                        }

                        if (Worlzz.GameModes.TimeTrialManager.Instance != null && Worlzz.GameModes.TimeTrialManager.Instance.IsTimeTrialActive)
                        {
                            Worlzz.GameModes.TimeTrialManager.Instance.OnLapCompleted(completedDuration);
                        }
                    }

                    int nextLap = CurrentLap + 1;
                    if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                    {
                        currentLap.Value = nextLap;
                    }
                    else
                    {
                        offlineLap = nextLap;
                    }

                    OnLapCompleted?.Invoke(nextLap);

                    // Đã chạy đủ số vòng quy định -> Hoàn thành cuộc đua!
                    if (nextLap > maxLaps)
                    {
                        if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                        {
                            currentLap.Value = maxLaps;
                            isFinished.Value = true;
                        }
                        else
                        {
                            offlineLap = maxLaps;
                            offlineFinished = true;
                        }

                        finishTime = Time.time;
                        OnRaceFinished?.Invoke(CurrentRank);
                        ulong myId = EffectiveRacerId;
                        Debug.Log($"[Race] Xe [{myId}] đã HOÀN THÀNH CUỘC ĐUA ở vị trí #{CurrentRank}!");
                    }
                }
                else if (Worlzz.GameModes.TimeTrialManager.Instance != null && Worlzz.GameModes.TimeTrialManager.Instance.IsTimeTrialActive)
                {
                    Worlzz.GameModes.TimeTrialManager.Instance.OnCheckpointHit(cpIndex);
                }

                lastCheckpointIndex = cpIndex;
                wrongWayTimer = 0f;
                SetWrongWayState(false);
            }
            // Đi lùi: Cán vào Checkpoint ngay phía sau
            else if (cpIndex == (lastCheckpointIndex - 1 + totalCheckpoints) % totalCheckpoints)
            {
                // Chỉ kích hoạt cảnh báo nếu xe thực sự đang chuyển động lùi hoặc quay mũi xe lùi
                if (carController != null && carController.ForwardVelocity < -0.5f)
                {
                    wrongWayTimer = wrongWayConfirmTime;
                    SetWrongWayState(true);
                    ulong myId = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? OwnerClientId : 0;
                    Debug.LogWarning($"[Race] Xe [{myId}] đang ĐI NGƯỢC CHIỀU!");
                }
            }
            // Đi tắt / gian lận: Nhảy cóc checkpoint -> Bỏ qua không công nhận
        }

        /// <summary>
        /// Gán thứ hạng do RaceManager tính toán từ Server.
        /// </summary>
        public void SetRank(int rank)
        {
            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                if (IsServer) currentRank.Value = rank;
            }
            else
            {
                offlineRank = rank;
            }
        }

        #region HUD Hiển Thị Thứ Hạng & Vòng Đua
        [Header("Debug IMGUI Overlay")]
        [SerializeField] private bool showDebugGUI = false;

        private void OnGUI()
        {
            if (!showDebugGUI) return;

            // Chỉ vẽ HUD trên màn hình của người sở hữu xe này
            bool isLocal = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsOwner : true;
            if (!isLocal) return;

            // Bảng thứ hạng góc trên bên trái
            float x = 20f;
            float y = 20f;
            float width = 230f;
            float height = 95f;

            GUI.Box(new Rect(x, y, width, height), string.Empty);
            GUILayout.BeginArea(new Rect(x + 10, y + 8, width - 20, height - 16));

            int rank = currentRank.Value;
            string rankSuffix = (rank == 1) ? "st" : (rank == 2) ? "nd" : (rank == 3) ? "rd" : "th";

            // Đổi màu thứ hạng: Hạng 1 (Vàng), Hạng 2-3 (Xanh sáng), Hạng khác (Trắng)
            Color rankColor = (rank == 1) ? new Color(1f, 0.85f, 0.2f) :
                              (rank <= 3) ? new Color(0.3f, 0.9f, 1f) : Color.white;

            GUI.color = rankColor;
            GUILayout.Label($"<size=22><b>🏆 HẠNG: {rank}{rankSuffix} / 8</b></size>");
            GUI.color = Color.white;

            string lapText = isFinished.Value ? "<color=green>ĐÃ HOÀN THÀNH!</color>" : $"{currentLap.Value} / {maxLaps}";
            GUILayout.Label($"<size=14><b>🏁 VÒNG ĐUA: {lapText}</b></size>");

            GUILayout.EndArea();

            // Cảnh báo ĐI NGƯỢC CHIỀU nhấp nháy giữa màn hình
            if (isWrongWay.Value && !isFinished.Value)
            {
                if (Mathf.PingPong(Time.time * 4f, 1f) > 0.4f)
                {
                    float warnWidth = 400f;
                    float warnHeight = 50f;
                    float warnX = (Screen.width - warnWidth) / 2f;
                    float warnY = 120f;

                    GUI.color = Color.red;
                    GUI.Box(new Rect(warnX, warnY, warnWidth, warnHeight), string.Empty);
                    GUI.Label(new Rect(warnX, warnY + 10, warnWidth, 30),
                        "<size=18><b>⚠️ CẢNH BÁO: ĐI NGƯỢC CHIỀU! QUAY LẠI! ⚠️</b></size>",
                        new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                    GUI.color = Color.white;
                }
            }

            // Banner chúc mừng về đích
            if (isFinished.Value)
            {
                float winWidth = 460f;
                float winHeight = 70f;
                float winX = (Screen.width - winWidth) / 2f;
                float winY = 110f;

                GUI.color = new Color(0.2f, 1f, 0.3f);
                GUI.Box(new Rect(winX, winY, winWidth, winHeight), string.Empty);
                GUI.Label(new Rect(winX, winY + 12, winWidth, 45),
                    $"<size=20><b>🏁 BẠN ĐÃ CÁN ĐÍCH Ở VỊ TRÍ HẠNG {rank}! 🏁</b></size>",
                    new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
                GUI.color = Color.white;
            }
        }
        #endregion
    }
}
