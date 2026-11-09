using UnityEngine;
using UnityEngine.UI;
using Worlzz.Car;
using Worlzz.Network;
using Worlzz.Race;
using Worlzz.VFX;

namespace Worlzz.Camera
{
    /// <summary>
    /// Camera 2D điện ảnh theo dõi xe cá nhân mượt mà (Cinematic Smooth Follow):
    /// - Tự động liên kết (Auto-bind) vào xe của người chơi cục bộ (IsOwner == true).
    /// - Hiệu ứng nhìn trước (Lookahead) theo hướng mũi xe khi tăng tốc.
    /// - Hiệu ứng Zoom Out theo vận tốc: Chạy càng nhanh camera càng mở rộng tầm nhìn.
    /// - Rung chấn màn hình (Trauma Camera Shake) theo độ nảy vật lý khi va chạm mạnh hoặc nổ xe.
    /// - [NÂNG CẤP ĐIỆN ẢNH]:
    ///   1. Dynamic Dutch Tilt: Nghiêng góc máy theo lực quán tính khi bẻ lái và drift (-2.4° đến +2.4°).
    ///   2. Nitro Zoom Punch: Giật lùi camera đàn hồi khi kích hoạt Nitro, tạo cảm giác xe xé gió lao đi.
    ///   3. Screen Vignette & Glow: Viền tối điện ảnh khi chạy nhanh, viền sáng xanh Cyan khi Nitro, chớp đỏ khi mất máu/nguy cấp.
    ///   4. Tự động liên kết hiệu ứng SpeedLinesVFX.
    ///   5. Cinematic Intro Dolly: Lướt sà camera xuống xe khi đếm ngược xuất phát 3-2-1.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public class SmoothFollowCamera2D : MonoBehaviour
    {
        public static SmoothFollowCamera2D Instance { get; private set; }

        [Header("1. Target & Follow")]
        [SerializeField] private Transform target;
        [Tooltip("Độ mượt khi bám đuổi theo xe (giây). Giá trị càng nhỏ bám càng gắt.")]
        [SerializeField] private float smoothTime = 0.12f;

        [Tooltip("Cự ly camera lia về phía trước mũi xe theo tốc độ.")]
        [SerializeField] private float lookaheadDistance = 3.5f;

        [Header("2. Dynamic Speed Zoom")]
        [Tooltip("Kích thước camera khi xe đứng yên hoặc chạy chậm.")]
        [SerializeField] private float minOrthoSize = 8.5f;

        [Tooltip("Kích thước camera khi xe đạt tốc độ tối đa.")]
        [SerializeField] private float maxOrthoSize = 13.0f;

        [Tooltip("Tốc độ chuyển đổi độ zoom (Lerp rate).")]
        [SerializeField] private float zoomDampSpeed = 3.0f;

        [Header("3. Cinematic Dutch Tilt & Car Heading Rotation")]
        [Tooltip("Cho phép góc quay camera xoay theo hướng mũi xe (mặc định: Bật). Nhấn phím [C] trong trận để đổi chế độ.")]
        [SerializeField] private bool rotateWithCar = true;

        [Tooltip("Độ mượt khi camera xoay theo góc lái của xe (giây).")]
        [SerializeField] private float rotationSmoothTime = 0.08f;

        [Tooltip("Góc nghiêng tối đa của camera khi bẻ lái gắt hoặc drift (độ).")]
        [SerializeField] private float maxLeanAngle = 2.4f;

        [Tooltip("Độ mượt của hiệu ứng nghiêng máy.")]
        [SerializeField] private float leanDampTime = 0.14f;

        [Header("4. Nitro Speed Punch")]
        [Tooltip("Độ giật mở rộng khung hình khi vừa nhấn Nitro.")]
        [SerializeField] private float nitroZoomPunch = 1.8f;

        [Tooltip("Tốc độ hồi phục của camera sau cú Nitro Punch.")]
        [SerializeField] private float punchRecoverySpeed = 3.5f;

        [Header("5. Camera Shake (Trauma System)")]
        [SerializeField] private float maxShakeAngle = 4.0f;
        [SerializeField] private float maxShakeOffset = 0.6f;
        [SerializeField] private float traumaDecayRate = 1.4f;

        [Header("6. Cinematic Vignette & Glow Overlay")]
        [SerializeField] private bool enableCinematicVignette = true;
        [SerializeField] private Image vignetteImage;

        [Header("7. Intro Countdown Dolly")]
        [Tooltip("Độ mở rộng camera toàn cảnh khi bắt đầu đếm ngược 3-2-1.")]
        [SerializeField] private float introDollyStartSize = 15.0f;

        // Internal References & State
        private UnityEngine.Camera cam;
        private TopDownCarController carController;
        private CarHealthAndCombat carHealth;
        private SpeedLinesVFX speedLines;
        private Vector3 currentVelocity;
        private float currentTrauma = 0f;
        private float noiseTime = 0f;

        private float currentLeanAngle = 0f;
        private float leanVelocity = 0f;
        private float currentFollowAngleZ = 0f;
        private float followAngleVelocity = 0f;

        public bool RotateWithCar
        {
            get => rotateWithCar;
            set => rotateWithCar = value;
        }

        private float currentPunchOffset = 0f;
        private bool wasNitroActiveLastFrame = false;

        private float damageFlashTimer = 0f;
        private int lastHealth = 100;
        private float nextFindTargetTime = 0f;

        public Transform Target => target;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            cam = GetComponent<UnityEngine.Camera>();
            cam.orthographic = true;
            cam.orthographicSize = minOrthoSize;

            int minimapLayer = LayerMask.NameToLayer("Minimap");
            if (minimapLayer != -1)
            {
                cam.cullingMask &= ~(1 << minimapLayer);
            }

            SetupSpeedLinesComponent();
            SetupCinematicVignetteOverlay();
        }

        private void SetupSpeedLinesComponent()
        {
            speedLines = GetComponent<SpeedLinesVFX>();
            if (speedLines == null)
            {
                speedLines = gameObject.AddComponent<SpeedLinesVFX>();
            }
        }

        private void SetupCinematicVignetteOverlay()
        {
            if (!enableCinematicVignette || vignetteImage != null) return;

            GameObject vignetteCanvasObj = new GameObject("CinematicVignette_Canvas");
            vignetteCanvasObj.transform.SetParent(transform);
            var canvas = vignetteCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90; // Nằm dưới HUD (100) nhưng trên Gameplay

            var scaler = vignetteCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            GameObject imgObj = new GameObject("Vignette_Image");
            imgObj.transform.SetParent(vignetteCanvasObj.transform, false);
            var rt = imgObj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            vignetteImage = imgObj.AddComponent<Image>();
            vignetteImage.raycastTarget = false;

            Sprite vSpr = Resources.Load<Sprite>("VFX_Vignette");
#if UNITY_EDITOR
            if (vSpr == null)
            {
                vSpr = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/VFX_Vignette.png");
            }
#endif
            if (vSpr != null)
            {
                vignetteImage.sprite = vSpr;
            }
            vignetteImage.color = new Color(0f, 0f, 0f, 0.16f);
        }

        private void Start()
        {
            CarHealthAndCombat.OnPlayerKilledPlayer += HandlePlayerKilled;
        }

        private void OnDestroy()
        {
            CarHealthAndCombat.OnPlayerKilledPlayer -= HandlePlayerKilled;
            if (carHealth != null)
            {
                carHealth.OnHealthChanged -= HandleHealthChanged;
            }
        }

        private void LateUpdate()
        {
            // 1. Tự động tìm xe của người chơi cục bộ nếu chưa có Target (chu kỳ 0.2s để tránh rác GC)
            if (target == null)
            {
                if (Time.time >= nextFindTargetTime)
                {
                    nextFindTargetTime = Time.time + 0.2f;
                    FindLocalPlayerCar();
                }
                return;
            }

            // 2. Tính toán vị trí theo dõi mượt mà kèm Lookahead
            UpdateCameraPosition();

            // 3. Zoom Out linh hoạt theo tốc độ + Nitro Punch + Intro Dolly
            UpdateDynamicZoom();

            // 4. Góc nghiêng máy quay điện ảnh (Dutch Tilt)
            UpdateCinematicTilt();

            // 5. Áp dụng rung chấn màn hình (Camera Shake) kết hợp góc nghiêng
            ApplyTraumaAndRotation();

            // 6. Cập nhật màu sắc viền màn hình điện ảnh (Vignette)
            UpdateVignetteVisuals();
        }

        /// <summary>
        /// Tìm xe có IsOwner == true hoặc thuộc LocalClientId để liên kết Camera.
        /// </summary>
        public void FindLocalPlayerCar()
        {
            if (target != null) return;

            // TH1: Tìm trong mạng Netcode for GameObjects
            if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                ulong localId = Unity.Netcode.NetworkManager.Singleton.LocalClientId;
                NetworkCarController[] cars = FindObjectsByType<NetworkCarController>(FindObjectsSortMode.None);
                for (int i = 0; i < cars.Length; i++)
                {
                    NetworkCarController carNet = cars[i];
                    if (carNet == null) continue;

                    if (!carNet.IsOwner && carNet.OwnerClientId != localId) continue;
                    if (carNet.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;

                    SetTarget(
                        carNet.transform,
                        carNet.GetComponent<TopDownCarController>(),
                        carNet.GetComponent<CarHealthAndCombat>()
                    );
                    return;
                }
            }

            // TH2: Fallback khi test chế độ Singleplayer hoặc test nhanh không bật Netcode
            TopDownCarController[] offlineCars = FindObjectsByType<TopDownCarController>(FindObjectsSortMode.None);
            for (int i = 0; i < offlineCars.Length; i++)
            {
                TopDownCarController offlineCar = offlineCars[i];
                if (offlineCar == null) continue;
                if (offlineCar.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;

                if (offlineCar.TryGetComponent<Unity.Netcode.NetworkObject>(out var netObj) && netObj.IsSpawned)
                {
                    if (Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening && !netObj.IsOwner) continue;
                }

                SetTarget(
                    offlineCar.transform,
                    offlineCar,
                    offlineCar.GetComponent<CarHealthAndCombat>()
                );
                return;
            }
        }

        public void SetTarget(Transform newTarget, TopDownCarController controller = null, CarHealthAndCombat health = null)
        {
            if (carHealth != null)
            {
                carHealth.OnHealthChanged -= HandleHealthChanged;
            }

            target = newTarget;
            carController = controller != null ? controller : target.GetComponent<TopDownCarController>();
            carHealth = health != null ? health : target.GetComponent<CarHealthAndCombat>();

            if (carHealth != null)
            {
                lastHealth = carHealth.CurrentHealth;
                carHealth.OnHealthChanged += HandleHealthChanged;
            }

            if (speedLines != null && carController != null)
            {
                speedLines.BindCar(carController);
            }

            // Lập tức nhảy tới vị trí và góc hướng của xe để tránh giật camera khi mới spawn
            if (target != null)
            {
                Vector3 initialPos = target.position;
                initialPos.z = -10f;
                transform.position = initialPos;

                currentFollowAngleZ = target.eulerAngles.z;
                followAngleVelocity = 0f;
                if (rotateWithCar)
                {
                    transform.rotation = Quaternion.Euler(0f, 0f, currentFollowAngleZ);
                }
            }
            Debug.Log($"[Camera] SmoothFollowCamera2D đã liên kết thành công với xe mục tiêu: {target.name}");
        }

        private void HandleHealthChanged(int current, int max)
        {
            if (current < lastHealth)
            {
                // Bị mất máu: Chớp đỏ viền màn hình và rung nhẹ
                damageFlashTimer = 0.45f;
                AddTrauma(0.35f);
            }
            lastHealth = current;
        }

        private void UpdateCameraPosition()
        {
            Vector3 targetPos = target.position;

            // Tính toán khoảng lia về phía trước mũi xe theo tốc độ
            if (carController != null)
            {
                float speedRatio = Mathf.Clamp01(carController.CurrentSpeed / 20f);
                Vector3 lookaheadOffset = target.up * (lookaheadDistance * speedRatio);
                targetPos += lookaheadOffset;
            }

            targetPos.z = -10f; // Khóa trục Z chuẩn 2D

            transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref currentVelocity, smoothTime);
        }

        private void UpdateDynamicZoom()
        {
            if (carController == null || cam == null) return;

            // 1. Xử lý Nitro Zoom Punch khi vừa kích hoạt Nitro
            bool isNitro = carController.IsNitroActive;
            if (isNitro && !wasNitroActiveLastFrame)
            {
                currentPunchOffset = nitroZoomPunch;
                AddTrauma(0.25f); // Cú giật nhẹ khi bung nitro
            }
            wasNitroActiveLastFrame = isNitro;

            currentPunchOffset = Mathf.Lerp(currentPunchOffset, 0f, Time.deltaTime * punchRecoverySpeed);

            // 2. Tính toán target ortho size theo tốc độ
            float speedRatio = Mathf.Clamp01(carController.CurrentSpeed / 22f);
            float baseTargetOrtho = Mathf.Lerp(minOrthoSize, maxOrthoSize, speedRatio) + currentPunchOffset;

            // 3. Xử lý Cinematic Intro Dolly khi đếm ngược 3-2-1
            if (RaceManager.Instance != null && RaceManager.Instance.currentMatchState.Value == MatchState.Countdown)
            {
                float cd = Mathf.Clamp01(RaceManager.Instance.countdownTimer.Value / 3.0f);
                // Lúc bắt đầu (cd = 1): cam mở rộng 15.0f. Đến GO! (cd = 0): cam sà xuống 8.5f
                float dollySize = Mathf.Lerp(minOrthoSize, introDollyStartSize, cd);
                baseTargetOrtho = Mathf.Max(baseTargetOrtho, dollySize);
            }

            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, baseTargetOrtho, Time.deltaTime * zoomDampSpeed);
        }

        /// <summary>
        /// Nghiêng góc quay camera (Dutch Tilt) theo góc cua và lực quán tính drift.
        /// </summary>
        private void UpdateCinematicTilt()
        {
            if (carController == null)
            {
                currentLeanAngle = Mathf.SmoothDampAngle(currentLeanAngle, 0f, ref leanVelocity, leanDampTime);
                return;
            }

            // Tính toán góc nghiêng mục tiêu dựa trên lực trượt ngang và tay lái
            float lateralVel = carController.LateralVelocity;
            float steerInput = carController.SteerInput;

            float targetTilt = Mathf.Clamp((-steerInput * 1.4f) + (lateralVel * 0.25f), -maxLeanAngle, maxLeanAngle);
            currentLeanAngle = Mathf.SmoothDampAngle(currentLeanAngle, targetTilt, ref leanVelocity, leanDampTime);
        }

        #region Camera Shake (Trauma System) & Rotation
        public void AddTrauma(float amount)
        {
            currentTrauma = Mathf.Clamp01(currentTrauma + amount);
        }

        public static void TriggerShake(float amount = 0.5f)
        {
            if (Instance != null)
            {
                Instance.AddTrauma(amount);
            }
        }

        private void ApplyTraumaAndRotation()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.cKey.wasPressedThisFrame)
            {
                rotateWithCar = !rotateWithCar;
            }
#endif
            float shakeAngleZ = 0f;

            if (currentTrauma > 0f)
            {
                noiseTime += Time.deltaTime * 25f;
                float shakeIntensity = currentTrauma * currentTrauma;

                float offsetX = (Mathf.PerlinNoise(noiseTime, 0f) - 0.5f) * 2f * maxShakeOffset * shakeIntensity;
                float offsetY = (Mathf.PerlinNoise(0f, noiseTime) - 0.5f) * 2f * maxShakeOffset * shakeIntensity;
                transform.position += new Vector3(offsetX, offsetY, 0f);

                shakeAngleZ = (Mathf.PerlinNoise(noiseTime, noiseTime) - 0.5f) * 2f * maxShakeAngle * shakeIntensity;
                currentTrauma = Mathf.Max(0f, currentTrauma - traumaDecayRate * Time.deltaTime);
            }

            if (rotateWithCar && target != null)
            {
                currentFollowAngleZ = Mathf.SmoothDampAngle(currentFollowAngleZ, target.eulerAngles.z, ref followAngleVelocity, rotationSmoothTime);
            }
            else
            {
                currentFollowAngleZ = Mathf.SmoothDampAngle(currentFollowAngleZ, 0f, ref followAngleVelocity, rotationSmoothTime);
            }

            // Kết hợp góc hướng mũi xe + góc nghiêng Dutch Tilt + rung chấn màn hình
            float finalAngleZ = currentFollowAngleZ + currentLeanAngle + shakeAngleZ;
            transform.rotation = Quaternion.Euler(0f, 0f, finalAngleZ);
        }

        private void HandlePlayerKilled(ulong victimId, ulong killerId)
        {
            if (target == null) return;

            if (carHealth != null && carHealth.OwnerClientId == victimId)
            {
                damageFlashTimer = 0.9f;
                AddTrauma(0.85f);
            }
            else
            {
                AddTrauma(0.35f);
            }
        }
        #endregion

        #region Cinematic Vignette Visuals
        private void UpdateVignetteVisuals()
        {
            if (vignetteImage == null || !enableCinematicVignette) return;

            Color targetColor = new Color(0f, 0f, 0f, 0.16f); // Viền tối nhẹ mặc định

            if (carController != null)
            {
                float speed = carController.CurrentSpeed;
                bool isNitro = carController.IsNitroActive;

                // 1. Khi kích hoạt Nitro: Viền ánh sáng Cyan Neon rực rỡ
                if (isNitro)
                {
                    targetColor = new Color(0.12f, 0.85f, 1.0f, 0.55f);
                }
                // 2. Khi chạy tốc độ cao: Viền tối đường hầm (Tunnel Vision)
                else if (speed > 14f)
                {
                    float ratio = Mathf.Clamp01((speed - 14f) / 10f);
                    float darkAlpha = Mathf.Lerp(0.16f, 0.42f, ratio);
                    targetColor = new Color(0f, 0f, 0f, darkAlpha);
                }

                // 3. Khi máu yếu (< 25%): Viền đỏ cảnh báo nhấp nháy theo nhịp tim
                if (carHealth != null && carHealth.CurrentHealth <= 25)
                {
                    float pulse = 0.45f + Mathf.PingPong(Time.time * 3.5f, 0.35f);
                    targetColor = Color.Lerp(targetColor, new Color(0.95f, 0.1f, 0.1f, pulse), 0.75f);
                }

                // 4. Khi vừa bị trúng đạn / va quẹt mạnh: Chớp đỏ lóe sáng tức thì
                if (damageFlashTimer > 0f)
                {
                    damageFlashTimer -= Time.deltaTime;
                    targetColor = Color.Lerp(targetColor, new Color(1.0f, 0.15f, 0.15f, 0.75f), damageFlashTimer / 0.45f);
                }
            }

            vignetteImage.color = Color.Lerp(vignetteImage.color, targetColor, Time.deltaTime * 6f);
        }
        #endregion
    }
}
