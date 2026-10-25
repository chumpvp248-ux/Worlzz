using UnityEngine;
using Worlzz.Car;
using Worlzz.Network;

namespace Worlzz.Camera
{
    /// <summary>
    /// Camera 2D theo dõi xe cá nhân mượt mà (Smooth Follow) cho từng Client:
    /// - Tự động liên kết (Auto-bind) vào xe của người chơi cục bộ (IsOwner == true).
    /// - Hiệu ứng nhìn trước (Lookahead) theo hướng mũi xe khi tăng tốc.
    /// - Hiệu ứng Zoom Out theo vận tốc: Chạy càng nhanh camera càng mở rộng tầm nhìn.
    /// - Rung chấn màn hình (Trauma Camera Shake) theo độ nảy vật lý khi va chạm mạnh hoặc nổ xe.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public class SmoothFollowCamera2D : MonoBehaviour
    {
        public static SmoothFollowCamera2D Instance { get; private set; }

        [Header("Target & Follow")]
        [SerializeField] private Transform target;
        [Tooltip("Độ mượt khi bám đuổi theo xe (giây). Giá trị càng nhỏ bám càng gắt.")]
        [SerializeField] private float smoothTime = 0.12f;

        [Tooltip("Cự ly camera lia về phía trước mũi xe theo tốc độ.")]
        [SerializeField] private float lookaheadDistance = 3.5f;

        [Header("Dynamic Speed Zoom")]
        [Tooltip("Kích thước camera khi xe đứng yên hoặc chạy chậm.")]
        [SerializeField] private float minOrthoSize = 8.5f;

        [Tooltip("Kích thước camera khi xe đạt tốc độ tối đa.")]
        [SerializeField] private float maxOrthoSize = 13.0f;

        [Tooltip("Tốc độ chuyển đổi độ zoom (Lerp rate).")]
        [SerializeField] private float zoomDampSpeed = 3.0f;

        [Header("Camera Shake (Trauma System)")]
        [SerializeField] private float maxShakeAngle = 4.0f;
        [SerializeField] private float maxShakeOffset = 0.6f;
        [SerializeField] private float traumaDecayRate = 1.4f;

        // Internal References & State
        private UnityEngine.Camera cam;
        private TopDownCarController carController;
        private CarHealthAndCombat carHealth;
        private Vector3 currentVelocity;
        private float currentTrauma = 0f;
        private float noiseTime = 0f;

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
        }

        private void Start()
        {
            // Lắng nghe sự kiện hạ gục để rung màn hình khi nổ xe
            CarHealthAndCombat.OnPlayerKilledPlayer += HandlePlayerKilled;
        }

        private void OnDestroy()
        {
            CarHealthAndCombat.OnPlayerKilledPlayer -= HandlePlayerKilled;
        }

        private void LateUpdate()
        {
            // 1. Tự động tìm xe của người chơi cục bộ nếu chưa có Target
            if (target == null)
            {
                FindLocalPlayerCar();
                return;
            }

            // 2. Tính toán vị trí theo dõi mượt mà kèm Lookahead
            UpdateCameraPosition();

            // 3. Zoom Out linh hoạt theo tốc độ
            UpdateDynamicZoom();

            // 4. Áp dụng rung chấn màn hình (Camera Shake)
            ApplyTraumaShake();
        }

        /// <summary>
        /// Tìm xe có IsOwner == true để liên kết Camera.
        /// </summary>
        private void FindLocalPlayerCar()
        {
            NetworkCarController[] cars = FindObjectsByType<NetworkCarController>();
            for (int i = 0; i < cars.Length; i++)
            {
                NetworkCarController carNet = cars[i];
                if (carNet != null && carNet.IsSpawned && carNet.IsOwner)
                {
                    // Bỏ qua xe Bot (xe Bot có CarAIController bật hoặc CarInputHandler tắt)
                    if (carNet.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;
                    if (carNet.TryGetComponent<Worlzz.Car.CarInputHandler>(out var input) && !input.enabled) continue;

                    SetTarget(
                        carNet.transform,
                        carNet.GetComponent<TopDownCarController>(),
                        carNet.GetComponent<CarHealthAndCombat>()
                    );
                    return;
                }
            }

            // Fallback khi test chế độ Singleplayer hoặc test nhanh không bật Netcode
            if (Unity.Netcode.NetworkManager.Singleton == null || !Unity.Netcode.NetworkManager.Singleton.IsListening)
            {
                TopDownCarController[] offlineCars = FindObjectsByType<TopDownCarController>();
                for (int i = 0; i < offlineCars.Length; i++)
                {
                    TopDownCarController offlineCar = offlineCars[i];
                    if (offlineCar.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;

                    SetTarget(
                        offlineCar.transform,
                        offlineCar,
                        offlineCar.GetComponent<CarHealthAndCombat>()
                    );
                    return;
                }
            }
        }

        public void SetTarget(Transform newTarget, TopDownCarController controller = null, CarHealthAndCombat health = null)
        {
            target = newTarget;
            carController = controller != null ? controller : target.GetComponent<TopDownCarController>();
            carHealth = health != null ? health : target.GetComponent<CarHealthAndCombat>();

            // Lập tức nhảy tới vị trí xe để tránh giật camera khi mới spawn
            if (target != null)
            {
                Vector3 initialPos = target.position;
                initialPos.z = -10f;
                transform.position = initialPos;
            }
            Debug.Log($"[Camera] SmoothFollowCamera2D đã liên kết thành công với xe mục tiêu: {target.name}");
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

            // Tốc độ càng cao thì Camera càng mở rộng kích thước Orthographic
            float speedRatio = Mathf.Clamp01(carController.CurrentSpeed / 22f);
            float targetOrtho = Mathf.Lerp(minOrthoSize, maxOrthoSize, speedRatio);

            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetOrtho, Time.deltaTime * zoomDampSpeed);
        }

        #region Camera Shake (Trauma System)
        /// <summary>
        /// Thêm độ rung chấn vào camera (0.0 đến 1.0).
        /// </summary>
        public void AddTrauma(float amount)
        {
            currentTrauma = Mathf.Clamp01(currentTrauma + amount);
        }

        /// <summary>
        /// Gọi rung màn hình từ bất kỳ script nào một cách tiện lợi.
        /// </summary>
        public static void TriggerShake(float amount = 0.5f)
        {
            if (Instance != null)
            {
                Instance.AddTrauma(amount);
            }
        }

        private void ApplyTraumaShake()
        {
            if (currentTrauma <= 0f) return;

            noiseTime += Time.deltaTime * 25f;

            // Công thức Trauma bình phương (Trauma^2) tạo cảm giác rung giật chân thực
            float shakeIntensity = currentTrauma * currentTrauma;

            // Tính toán độ lệch vị trí ngẫu nhiên bằng Perlin Noise
            float offsetX = (Mathf.PerlinNoise(noiseTime, 0f) - 0.5f) * 2f * maxShakeOffset * shakeIntensity;
            float offsetY = (Mathf.PerlinNoise(0f, noiseTime) - 0.5f) * 2f * maxShakeOffset * shakeIntensity;
            transform.position += new Vector3(offsetX, offsetY, 0f);

            // Tính toán độ rung góc quay Z
            float angleZ = (Mathf.PerlinNoise(noiseTime, noiseTime) - 0.5f) * 2f * maxShakeAngle * shakeIntensity;
            transform.rotation = Quaternion.Euler(0f, 0f, angleZ);

            // Giảm dần độ rung theo thời gian
            currentTrauma = Mathf.Max(0f, currentTrauma - traumaDecayRate * Time.deltaTime);
            if (currentTrauma == 0f)
            {
                transform.rotation = Quaternion.identity;
            }
        }

        private void HandlePlayerKilled(ulong victimId, ulong killerId)
        {
            if (target == null) return;

            // Nếu chính xe của mình bị nổ -> Rung chấn cực mạnh
            if (carHealth != null && carHealth.OwnerClientId == victimId)
            {
                AddTrauma(0.85f);
            }
            // Nếu xe đối thủ gần mình phát nổ -> Rung nhẹ lan tỏa
            else
            {
                AddTrauma(0.35f);
            }
        }
        #endregion
    }
}
