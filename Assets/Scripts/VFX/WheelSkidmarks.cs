using UnityEngine;
using Worlzz.Car;

namespace Worlzz.VFX
{
    /// <summary>
    /// Quản lý vệt lốp xe (Persistent Tire Skidmarks) và khói trượt bánh (Drift Smoke):
    /// - Hỗ trợ cả 4 bánh (2 bánh trước xoay theo góc lái, 2 bánh sau bám mặt đường).
    /// - Thời gian lưu vệt lốp lên tới 20 giây, in hằn dấu vết cao su cháy khét quanh các góc cua.
    /// - Độ đậm nhạt và bề rộng vệt lốp biến thiên theo vận tốc trượt ngang (Drift Intensity).
    /// - Tự động sinh hệ thống hạt khói cuộn tròn (Volumetric Tire Smoke) khi trượt bánh hoặc burn-out.
    /// </summary>
    [RequireComponent(typeof(TopDownCarController))]
    public class WheelSkidmarks : MonoBehaviour
    {
        [Header("Tire Trail Renderers (4 Wheels)")]
        [Tooltip("TrailRenderer của bánh sau bên trái.")]
        [SerializeField] private TrailRenderer leftRearTrail;

        [Tooltip("TrailRenderer của bánh sau bên phải.")]
        [SerializeField] private TrailRenderer rightRearTrail;

        [Tooltip("TrailRenderer của bánh trước bên trái.")]
        [SerializeField] private TrailRenderer leftFrontTrail;

        [Tooltip("TrailRenderer của bánh trước bên phải.")]
        [SerializeField] private TrailRenderer rightFrontTrail;

        [Header("Tire Drift Smoke Particles")]
        [Tooltip("Hiệu ứng hạt khói trắng bốc lên từ bánh sau bên trái khi trượt gắt.")]
        [SerializeField] private ParticleSystem leftDriftSmoke;

        [Tooltip("Hiệu ứng hạt khói trắng bốc lên từ bánh sau bên phải khi trượt gắt.")]
        [SerializeField] private ParticleSystem rightDriftSmoke;

        [Header("Wheel Offsets (Local Coordinates)")]
        [Tooltip("Khoảng cách từ tâm xe ra bánh xe bên hông (0.31 x 2.4 = 0.74m).")]
        [SerializeField] private float halfTrackWidth = 0.31f;

        [Tooltip("Vị trí trục bánh trước so với tâm xe (0.22 x 2.4 = 0.53m).")]
        [SerializeField] private float frontAxleOffset = 0.22f;

        [Tooltip("Vị trí trục bánh sau so với tâm xe (-0.25 x 2.4 = -0.60m).")]
        [SerializeField] private float rearAxleOffset = -0.25f;

        [Header("Skid Activation Thresholds")]
        [Tooltip("Vận tốc trượt ngang tối thiểu (m/s) để bắt đầu in vệt lốp.")]
        [SerializeField] private float driftThreshold = 2.2f;

        [Tooltip("Tốc độ tối thiểu của xe để cho phép in vệt phanh.")]
        [SerializeField] private float minBrakeSpeed = 1.8f;

        [Header("Persistent Trail Settings")]
        [Tooltip("Thời gian tồn tại của vệt lốp trên mặt đường (giây). 20s cho phép in hằn vết cua dài lâu.")]
        [SerializeField] private float skidmarkLifetime = 20.0f;

        [Tooltip("Độ rộng tiêu chuẩn của vệt lốp bánh xe (mét).")]
        [SerializeField] private float baseTireWidth = 0.30f;

        [Tooltip("Độ rộng tối đa của vệt lốp khi trượt gắt (mét).")]
        [SerializeField] private float maxTireWidth = 0.45f;

        [Tooltip("Màu sắc của vệt cao su cháy mài xuống đường.")]
        [SerializeField] private Color skidmarkColor = new Color(0.08f, 0.08f, 0.08f, 0.85f);

        private TopDownCarController carController;
        private Rigidbody2D rb;
        private bool isSkidding = false;
        private Transform leftFrontWheelTransform;
        private Transform rightFrontWheelTransform;

        private ParticleSystem.EmissionModule leftSmokeEmission;
        private ParticleSystem.EmissionModule rightSmokeEmission;

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            rb = GetComponent<Rigidbody2D>();

            SetupTrailRenderers();
            SetupProceduralSmokeParticles();
        }

        /// <summary>
        /// Khởi tạo và thiết lập TrailRenderer cho 4 bánh xe.
        /// </summary>
        private void SetupTrailRenderers()
        {
            // 1. Bánh sau trái
            if (leftRearTrail == null)
            {
                GameObject leftObj = new GameObject("LeftRearSkidTrail");
                leftObj.transform.SetParent(transform);
                leftObj.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
                leftRearTrail = leftObj.AddComponent<TrailRenderer>();
                ConfigureTrailRenderer(leftRearTrail);
            }
            else
            {
                leftRearTrail.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
            }

            // 2. Bánh sau phải
            if (rightRearTrail == null)
            {
                GameObject rightObj = new GameObject("RightRearSkidTrail");
                rightObj.transform.SetParent(transform);
                rightObj.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
                rightRearTrail = rightObj.AddComponent<TrailRenderer>();
                ConfigureTrailRenderer(rightRearTrail);
            }
            else
            {
                rightRearTrail.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
            }

            // 3. Bánh trước trái
            if (leftFrontTrail == null)
            {
                GameObject lfObj = new GameObject("LeftFrontSkidTrail");
                lfObj.transform.SetParent(transform);
                lfObj.transform.localPosition = new Vector3(-halfTrackWidth, frontAxleOffset, 0f);
                leftFrontTrail = lfObj.AddComponent<TrailRenderer>();
                leftFrontWheelTransform = lfObj.transform;
                ConfigureTrailRenderer(leftFrontTrail);
            }
            else
            {
                leftFrontTrail.transform.localPosition = new Vector3(-halfTrackWidth, frontAxleOffset, 0f);
                leftFrontWheelTransform = leftFrontTrail.transform;
            }

            // 4. Bánh trước phải
            if (rightFrontTrail == null)
            {
                GameObject rfObj = new GameObject("RightFrontSkidTrail");
                rfObj.transform.SetParent(transform);
                rfObj.transform.localPosition = new Vector3(halfTrackWidth, frontAxleOffset, 0f);
                rightFrontTrail = rfObj.AddComponent<TrailRenderer>();
                rightFrontWheelTransform = rfObj.transform;
                ConfigureTrailRenderer(rightFrontTrail);
            }
            else
            {
                rightFrontTrail.transform.localPosition = new Vector3(halfTrackWidth, frontAxleOffset, 0f);
                rightFrontWheelTransform = rightFrontTrail.transform;
            }

            SetEmitting(false);
        }

        private void ConfigureTrailRenderer(TrailRenderer trail)
        {
            trail.time = skidmarkLifetime;
            trail.startWidth = baseTireWidth;
            trail.endWidth = baseTireWidth * 0.9f;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.alignment = LineAlignment.TransformZ;
            trail.sortingOrder = 1; // Nằm ngay trên nền đường (sortingOrder 0) và dưới xe (>= 5)

            if (trail.material == null || trail.material.shader.name.Contains("Standard") || trail.material.name.Contains("Default-Material"))
            {
                Shader spriteShader = Shader.Find("Sprites/Default");
                if (spriteShader != null)
                {
                    trail.material = new Material(spriteShader);
                }
            }

            UpdateTrailGradient(trail, 1.0f);
        }

        private void UpdateTrailGradient(TrailRenderer trail, float intensity)
        {
            float alpha = Mathf.Clamp(skidmarkColor.a * intensity, 0.25f, 0.95f);
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(skidmarkColor, 0f),
                    new GradientColorKey(skidmarkColor, 1f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(alpha, 0f),
                    new GradientAlphaKey(alpha * 0.8f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            trail.colorGradient = gradient;
        }

        /// <summary>
        /// Tự động sinh hệ thống hạt khói lốp (Tire Drift Smoke) chân thực.
        /// </summary>
        private void SetupProceduralSmokeParticles()
        {
            if (leftDriftSmoke == null)
            {
                GameObject lsObj = new GameObject("LeftDriftSmoke_VFX");
                lsObj.transform.SetParent(transform);
                lsObj.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
                leftDriftSmoke = lsObj.AddComponent<ParticleSystem>();
                ConfigureSmokeParticleSystem(leftDriftSmoke);
            }
            else
            {
                leftDriftSmoke.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
            }

            if (rightDriftSmoke == null)
            {
                GameObject rsObj = new GameObject("RightDriftSmoke_VFX");
                rsObj.transform.SetParent(transform);
                rsObj.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
                rightDriftSmoke = rsObj.AddComponent<ParticleSystem>();
                ConfigureSmokeParticleSystem(rightDriftSmoke);
            }
            else
            {
                rightDriftSmoke.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
            }

            leftSmokeEmission = leftDriftSmoke.emission;
            rightSmokeEmission = rightDriftSmoke.emission;

            leftSmokeEmission.rateOverTime = 0f;
            rightSmokeEmission.rateOverTime = 0f;
        }

        /// <summary>
        /// Căn chỉnh vị trí 4 bánh xe và hạt khói theo kích thước thực tế của xe.
        /// </summary>
        public void AlignWheelPositions(float widthHalf, float frontY, float rearY)
        {
            halfTrackWidth = widthHalf;
            frontAxleOffset = frontY;
            rearAxleOffset = rearY;

            if (leftRearTrail != null) leftRearTrail.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
            if (rightRearTrail != null) rightRearTrail.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
            if (leftFrontTrail != null) leftFrontTrail.transform.localPosition = new Vector3(-halfTrackWidth, frontAxleOffset, 0f);
            if (rightFrontTrail != null) rightFrontTrail.transform.localPosition = new Vector3(halfTrackWidth, frontAxleOffset, 0f);

            if (leftDriftSmoke != null) leftDriftSmoke.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
            if (rightDriftSmoke != null) rightDriftSmoke.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
        }

        private void ConfigureSmokeParticleSystem(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startColor = new Color(0.85f, 0.85f, 0.88f, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World; // Khói ở lại thế giới

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.15f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0f, 0.5f);
            sizeCurve.AddKey(0.4f, 1.2f);
            sizeCurve.AddKey(1f, 2.2f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient smokeGradient = new Gradient();
            smokeGradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.75f, 0.75f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.4f, 0.4f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = smokeGradient;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 3; // Nằm trên vệt lốp nhưng dưới thân xe
            if (renderer.material == null || renderer.material.name.Contains("Default"))
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null) renderer.material = new Material(shader);
            }
        }

        private void Update()
        {
            if (carController == null) return;

            UpdateSteerWheelAngle();
            EvaluateSkidState();
        }

        /// <summary>
        /// Xoay vị trí vệt lốp bánh trước theo góc đánh lái hiện tại của xe.
        /// </summary>
        private void UpdateSteerWheelAngle()
        {
            float steerInput = carController.SteerInput;
            float angle = -steerInput * 32f; // Tối đa 32 độ
            Quaternion steerRot = Quaternion.Euler(0f, 0f, angle);

            if (leftFrontWheelTransform != null) leftFrontWheelTransform.localRotation = steerRot;
            if (rightFrontWheelTransform != null) rightFrontWheelTransform.localRotation = steerRot;
        }

        /// <summary>
        /// Đánh giá trạng thái trượt lốp của xe:
        /// 1. Drift ngang mạnh.
        /// 2. Kéo phanh tay (Handbrake) khi xe đang lao nhanh.
        /// 3. Phanh gấp (Hard Braking) làm khóa bánh cháy đường.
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

            // Tính toán cường độ trượt (0.0 đến 1.0)
            float skidRatio = Mathf.Clamp01((lateralSpeed - driftThreshold * 0.8f) / 6.0f);
            if (isHandbraking) skidRatio = Mathf.Max(skidRatio, 0.85f);
            if (isHardBraking) skidRatio = Mathf.Max(skidRatio, 0.75f);

            if (shouldSkid != isSkidding)
            {
                isSkidding = shouldSkid;
                SetEmitting(isSkidding);
            }

            if (isSkidding)
            {
                // Điều chỉnh độ rộng và độ đậm vệt lốp theo cường độ trượt
                float dynamicWidth = Mathf.Lerp(baseTireWidth, maxTireWidth, skidRatio);
                SetTrailWidth(dynamicWidth);
            }

            // Khói bốc lên mạnh khi drift gắt
            UpdateSmokeParticles(isSkidding, skidRatio, lateralSpeed);
        }

        private void SetEmitting(bool emit)
        {
            if (leftRearTrail != null) leftRearTrail.emitting = emit;
            if (rightRearTrail != null) rightRearTrail.emitting = emit;

            // Bánh trước in vệt khi drift gắt (skid mạnh) hoặc phanh tay
            bool frontEmit = emit && (Mathf.Abs(carController.LateralVelocity) > driftThreshold * 1.2f || carController.IsHandbrakeActive);
            if (leftFrontTrail != null) leftFrontTrail.emitting = frontEmit;
            if (rightFrontTrail != null) rightFrontTrail.emitting = frontEmit;
        }

        private void SetTrailWidth(float width)
        {
            if (leftRearTrail != null) leftRearTrail.startWidth = width;
            if (rightRearTrail != null) rightRearTrail.startWidth = width;
            if (leftFrontTrail != null) leftFrontTrail.startWidth = width * 0.9f;
            if (rightFrontTrail != null) rightFrontTrail.startWidth = width * 0.9f;
        }

        private void UpdateSmokeParticles(bool emitting, float skidRatio, float lateralSpeed)
        {
            if (leftDriftSmoke == null || rightDriftSmoke == null) return;

            if (emitting && lateralSpeed > driftThreshold * 0.9f)
            {
                float rate = Mathf.Lerp(12f, 48f, skidRatio);
                leftSmokeEmission.rateOverTime = rate;
                rightSmokeEmission.rateOverTime = rate;
            }
            else
            {
                leftSmokeEmission.rateOverTime = 0f;
                rightSmokeEmission.rateOverTime = 0f;
            }
        }

        private void OnDisable()
        {
            SetEmitting(false);
            if (leftSmokeEmission.enabled) leftSmokeEmission.rateOverTime = 0f;
            if (rightSmokeEmission.enabled) rightSmokeEmission.rateOverTime = 0f;
        }
    }
}
