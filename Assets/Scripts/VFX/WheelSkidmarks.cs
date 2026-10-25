using UnityEngine;
using Worlzz.Car;

namespace Worlzz.VFX
{
    /// <summary>
    /// Quản lý vệt lốp xe (Tire Skidmarks) và khói trượt bánh:
    /// - Sử dụng TrailRenderer gắn ở các bánh sau của xe.
    /// - Chỉ kích hoạt phát vệt lốp (TrailRenderer.emitting = true) khi xe drift quá ngưỡng hoặc phanh gấp.
    /// - Khi xe chạy thẳng hoặc dừng lại: tự động ngắt vệt in (emitting = false) để không làm rác đường đua.
    /// </summary>
    [RequireComponent(typeof(TopDownCarController))]
    public class WheelSkidmarks : MonoBehaviour
    {
        [Header("Tire Trail Renderers")]
        [Tooltip("TrailRenderer của bánh sau bên trái.")]
        [SerializeField] private TrailRenderer leftRearTrail;

        [Tooltip("TrailRenderer của bánh sau bên phải.")]
        [SerializeField] private TrailRenderer rightRearTrail;

        [Header("Tire Drift Smoke (Optional)")]
        [Tooltip("Hiệu ứng hạt khói trắng bốc lên từ 2 bánh sau khi trượt gắt.")]
        [SerializeField] private ParticleSystem leftDriftSmoke;
        [SerializeField] private ParticleSystem rightDriftSmoke;

        [Header("Skid Activation Thresholds")]
        [Tooltip("Vận tốc trượt ngang tối thiểu (m/s) để bắt đầu in vệt lốp.")]
        [SerializeField] private float driftThreshold = 2.4f;

        [Tooltip("Tốc độ tối thiểu của xe để cho phép in vệt phanh.")]
        [SerializeField] private float minBrakeSpeed = 2.0f;

        [Header("Trail Settings (Auto Setup)")]
        [Tooltip("Thời gian tồn tại của vệt lốp trên mặt đường (giây).")]
        [SerializeField] private float skidmarkLifetime = 3.5f;

        [Tooltip("Độ rộng của vệt lốp bánh xe (mét).")]
        [SerializeField] private float tireWidth = 0.28f;

        [Tooltip("Màu sắc của vệt cao su cháy mài xuống đường.")]
        [SerializeField] private Color skidmarkColor = new Color(0.12f, 0.12f, 0.12f, 0.65f);

        private TopDownCarController carController;
        private Rigidbody2D rb;
        private bool isSkidding = false;

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            rb = GetComponent<Rigidbody2D>();

            SetupTrailRenderers();
        }

        /// <summary>
        /// Tự động khởi tạo TrailRenderer ở vị trí 2 bánh sau nếu chưa gán trong Inspector.
        /// </summary>
        private void SetupTrailRenderers()
        {
            if (leftRearTrail == null)
            {
                GameObject leftObj = new GameObject("LeftRearSkidTrail");
                leftObj.transform.SetParent(transform);
                leftObj.transform.localPosition = new Vector3(-0.65f, -0.95f, 0f);
                leftRearTrail = leftObj.AddComponent<TrailRenderer>();
                ConfigureTrailRenderer(leftRearTrail);
            }

            if (rightRearTrail == null)
            {
                GameObject rightObj = new GameObject("RightRearSkidTrail");
                rightObj.transform.SetParent(transform);
                rightObj.transform.localPosition = new Vector3(0.65f, -0.95f, 0f);
                rightRearTrail = rightObj.AddComponent<TrailRenderer>();
                ConfigureTrailRenderer(rightRearTrail);
            }

            // Mặc định ban đầu tắt phát vệt lốp
            SetEmitting(false);
        }

        private void ConfigureTrailRenderer(TrailRenderer trail)
        {
            trail.time = skidmarkLifetime;
            trail.startWidth = tireWidth;
            trail.endWidth = tireWidth * 0.85f;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.alignment = LineAlignment.TransformZ;
            trail.sortingOrder = 1; // Nằm trên nền đường (sortingOrder 0) và dưới thân xe (sortingOrder >= 5)

            // Tạo Material mặc định với Shader Sprites/Default nếu chưa có
            if (trail.material == null || trail.material.shader.name.Contains("Standard") || trail.material.name.Contains("Default-Material"))
            {
                Shader spriteShader = Shader.Find("Sprites/Default");
                if (spriteShader != null)
                {
                    trail.material = new Material(spriteShader);
                }
            }

            // Tạo dải màu chuyển tiếp: Bắt đầu đậm, cuối dải mờ dần về trong suốt
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(skidmarkColor, 0f),
                    new GradientColorKey(skidmarkColor, 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(skidmarkColor.a, 0f),
                    new GradientAlphaKey(skidmarkColor.a * 0.5f, 0.7f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            trail.colorGradient = gradient;
        }

        private void Update()
        {
            if (carController == null) return;

            EvaluateSkidState();
        }

        /// <summary>
        /// Đánh giá trạng thái trượt lốp của xe:
        /// 1. Xe đang drift ngang với vận tốc bên cao.
        /// 2. Xe đang kéo phanh tay (Handbrake) khi có vận tốc.
        /// 3. Xe đang phanh khẩn cấp (Hard Braking: xe đang tiến mà người chơi đạp hết ga lùi).
        /// </summary>
        private void EvaluateSkidState()
        {
            float speed = carController.CurrentSpeed;
            float lateralSpeed = Mathf.Abs(carController.LateralVelocity);
            float forwardSpeed = carController.ForwardVelocity;
            float throttle = carController.ThrottleInput;

            bool isDrifting = lateralSpeed >= driftThreshold;
            bool isHandbraking = carController.IsHandbrakeActive && (speed >= minBrakeSpeed);
            bool isHardBraking = (forwardSpeed > 3.0f) && (throttle < -0.1f);

            bool shouldSkid = (isDrifting || isHandbraking || isHardBraking) && (speed > 1.2f);

            if (shouldSkid != isSkidding)
            {
                isSkidding = shouldSkid;
                SetEmitting(isSkidding);
            }

            // Quản lý hạt khói lốp (nếu có gán)
            UpdateSmokeParticles(isSkidding, lateralSpeed);
        }

        private void SetEmitting(bool emit)
        {
            if (leftRearTrail != null) leftRearTrail.emitting = emit;
            if (rightRearTrail != null) rightRearTrail.emitting = emit;
        }

        private void UpdateSmokeParticles(bool emitting, float lateralSpeed)
        {
            if (leftDriftSmoke == null && rightDriftSmoke == null) return;

            if (emitting && lateralSpeed > driftThreshold * 1.1f)
            {
                if (leftDriftSmoke != null && !leftDriftSmoke.isPlaying) leftDriftSmoke.Play();
                if (rightDriftSmoke != null && !rightDriftSmoke.isPlaying) rightDriftSmoke.Play();
            }
            else
            {
                if (leftDriftSmoke != null && leftDriftSmoke.isPlaying) leftDriftSmoke.Stop();
                if (rightDriftSmoke != null && rightDriftSmoke.isPlaying) rightDriftSmoke.Stop();
            }
        }

        private void OnDisable()
        {
            SetEmitting(false);
            if (leftDriftSmoke != null) leftDriftSmoke.Stop();
            if (rightDriftSmoke != null) rightDriftSmoke.Stop();
        }
    }
}
