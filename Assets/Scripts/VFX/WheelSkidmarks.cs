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

        [Header("Tire Drift Sparks Particles (Zing Speed & Mario Kart Multi-tier)")]
        [Tooltip("Hiệu ứng tia lửa bốc cháy từ bánh sau bên trái (Xanh, Cam, Tím).")]
        [SerializeField] private ParticleSystem leftDriftSparks;

        [Tooltip("Hiệu ứng tia lửa bốc cháy từ bánh sau bên phải (Xanh, Cam, Tím).")]
        [SerializeField] private ParticleSystem rightDriftSparks;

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
        private ParticleSystem.EmissionModule leftSparksEmission;
        private ParticleSystem.EmissionModule rightSparksEmission;
        private ParticleSystem.MainModule leftSparksMain;
        private ParticleSystem.MainModule rightSparksMain;

        public void EnsureComponents()
        {
            if (carController == null) carController = GetComponent<TopDownCarController>();
            if (rb == null) rb = GetComponent<Rigidbody2D>();

            SetupTrailRenderers();
            SetupProceduralSmokeParticles();
            SetupProceduralSparkParticles();
        }

        private void Awake()
        {
            EnsureComponents();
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
            }
            else
            {
                leftRearTrail.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
            }
            ConfigureTrailRenderer(leftRearTrail);

            // 2. Bánh sau phải
            if (rightRearTrail == null)
            {
                GameObject rightObj = new GameObject("RightRearSkidTrail");
                rightObj.transform.SetParent(transform);
                rightObj.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
                rightRearTrail = rightObj.AddComponent<TrailRenderer>();
            }
            else
            {
                rightRearTrail.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
            }
            ConfigureTrailRenderer(rightRearTrail);

            // 3. Bánh trước trái
            if (leftFrontTrail == null)
            {
                GameObject lfObj = new GameObject("LeftFrontSkidTrail");
                lfObj.transform.SetParent(transform);
                lfObj.transform.localPosition = new Vector3(-halfTrackWidth, frontAxleOffset, 0f);
                leftFrontTrail = lfObj.AddComponent<TrailRenderer>();
                leftFrontWheelTransform = lfObj.transform;
            }
            else
            {
                leftFrontTrail.transform.localPosition = new Vector3(-halfTrackWidth, frontAxleOffset, 0f);
                leftFrontWheelTransform = leftFrontTrail.transform;
            }
            ConfigureTrailRenderer(leftFrontTrail);

            // 4. Bánh trước phải
            if (rightFrontTrail == null)
            {
                GameObject rfObj = new GameObject("RightFrontSkidTrail");
                rfObj.transform.SetParent(transform);
                rfObj.transform.localPosition = new Vector3(halfTrackWidth, frontAxleOffset, 0f);
                rightFrontTrail = rfObj.AddComponent<TrailRenderer>();
                rightFrontWheelTransform = rfObj.transform;
            }
            else
            {
                rightFrontTrail.transform.localPosition = new Vector3(halfTrackWidth, frontAxleOffset, 0f);
                rightFrontWheelTransform = rightFrontTrail.transform;
            }
            ConfigureTrailRenderer(rightFrontTrail);

            SetEmitting(false);
        }

        private static Material sharedSkidTrailMaterial;
        private static Material sharedSoftParticleMaterial;

        /// <summary>
        /// Tạo Material 2D an toàn cho cả URP 2D Standalone Build (tránh bị lỗi hồng/tím magenta do Shader.Find bị strip).
        /// </summary>
        public static Material CreateSafe2DMaterial(Component context, bool useSoftCircleTexture = false)
        {
            if (!useSoftCircleTexture && sharedSkidTrailMaterial != null)
            {
                return sharedSkidTrailMaterial;
            }
            if (useSoftCircleTexture && sharedSoftParticleMaterial != null)
            {
                return sharedSoftParticleMaterial;
            }

            Material baseMat = null;
            if (context != null)
            {
                SpriteRenderer sr = context.GetComponentInChildren<SpriteRenderer>(true);
                if (sr == null && context.transform.root != null)
                {
                    sr = context.transform.root.GetComponentInChildren<SpriteRenderer>(true);
                }
                if (sr != null && sr.sharedMaterial != null)
                {
                    baseMat = new Material(sr.sharedMaterial);
                }
            }

            if (baseMat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")
                             ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default")
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Unlit/Transparent");
                if (shader != null)
                {
                    baseMat = new Material(shader);
                }
            }

            if (baseMat != null)
            {
                if (useSoftCircleTexture)
                {
                    int size = 32;
                    Texture2D softTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                    softTex.wrapMode = TextureWrapMode.Clamp;
                    float center = (size - 1) * 0.5f;
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                            float alpha = Mathf.Clamp01(1f - dist);
                            alpha = alpha * alpha;
                            softTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                        }
                    }
                    softTex.Apply();
                    baseMat.mainTexture = softTex;
                    sharedSoftParticleMaterial = baseMat;
                }
                else
                {
                    baseMat.mainTexture = Texture2D.whiteTexture;
                    sharedSkidTrailMaterial = baseMat;
                }
            }

            return baseMat;
        }

        private void ConfigureTrailRenderer(TrailRenderer trail)
        {
            if (trail == null) return;
            trail.time = skidmarkLifetime;
            trail.startWidth = baseTireWidth;
            trail.endWidth = baseTireWidth * 0.9f;
            trail.autodestruct = false;
            trail.emitting = false;
            trail.alignment = LineAlignment.TransformZ;
            trail.sortingOrder = 1; // Nằm ngay trên nền đường (sortingOrder 0) và dưới xe (>= 5)

            Material safeMat = CreateSafe2DMaterial(this, false);
            if (safeMat != null)
            {
                trail.sharedMaterial = safeMat;
            }

            UpdateTrailGradient(trail, 1.0f);
        }

        /// <summary>
        /// Xóa toàn bộ vệt lốp đang nối với xe (gọi khi xe nổ/dịch chuyển tức thời để không kéo vệt ngang bản đồ).
        /// </summary>
        public void ClearAllTrails()
        {
            SetEmitting(false);
            if (leftRearTrail != null) leftRearTrail.Clear();
            if (rightRearTrail != null) rightRearTrail.Clear();
            if (leftFrontTrail != null) leftFrontTrail.Clear();
            if (rightFrontTrail != null) rightFrontTrail.Clear();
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
            }
            else
            {
                leftDriftSmoke.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
            }
            ConfigureSmokeParticleSystem(leftDriftSmoke);

            if (rightDriftSmoke == null)
            {
                GameObject rsObj = new GameObject("RightDriftSmoke_VFX");
                rsObj.transform.SetParent(transform);
                rsObj.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
                rightDriftSmoke = rsObj.AddComponent<ParticleSystem>();
            }
            else
            {
                rightDriftSmoke.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
            }
            ConfigureSmokeParticleSystem(rightDriftSmoke);

            leftSmokeEmission = leftDriftSmoke.emission;
            rightSmokeEmission = rightDriftSmoke.emission;

            leftSmokeEmission.rateOverTime = 0f;
            rightSmokeEmission.rateOverTime = 0f;
        }

        /// <summary>
        /// Khởi tạo và thiết lập hệ thống hạt tia lửa điện đa cấp độ (Multi-tier Drift Sparks) chuẩn Zing Speed & Mario Kart.
        /// </summary>
        private void SetupProceduralSparkParticles()
        {
            if (leftDriftSparks == null)
            {
                GameObject lsObj = new GameObject("LeftDriftSparks_VFX");
                lsObj.transform.SetParent(transform);
                lsObj.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
                leftDriftSparks = lsObj.AddComponent<ParticleSystem>();
            }
            else
            {
                leftDriftSparks.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
            }
            ConfigureSparkParticleSystem(leftDriftSparks);

            if (rightDriftSparks == null)
            {
                GameObject rsObj = new GameObject("RightDriftSparks_VFX");
                rsObj.transform.SetParent(transform);
                rsObj.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
                rightDriftSparks = rsObj.AddComponent<ParticleSystem>();
            }
            else
            {
                rightDriftSparks.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
            }
            ConfigureSparkParticleSystem(rightDriftSparks);

            leftSparksEmission = leftDriftSparks.emission;
            rightSparksEmission = rightDriftSparks.emission;
            leftSparksMain = leftDriftSparks.main;
            rightSparksMain = rightDriftSparks.main;

            leftSparksEmission.rateOverTime = 0f;
            rightSparksEmission.rateOverTime = 0f;
        }

        private void ConfigureSparkParticleSystem(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new Color(1f, 0.85f, 0.2f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.1f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient sparkGrad = new Gradient();
            sparkGrad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.5f, 0.1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = sparkGrad;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.12f;
            renderer.lengthScale = 1.6f;
            renderer.sortingOrder = 6; // Nằm trên thân xe

            Material safeSparkMat = CreateSafe2DMaterial(this, true);
            if (safeSparkMat != null)
            {
                renderer.sharedMaterial = safeSparkMat;
            }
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

            if (leftDriftSparks != null) leftDriftSparks.transform.localPosition = new Vector3(-halfTrackWidth, rearAxleOffset, 0f);
            if (rightDriftSparks != null) rightDriftSparks.transform.localPosition = new Vector3(halfTrackWidth, rearAxleOffset, 0f);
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
            Material safeSmokeMat = CreateSafe2DMaterial(this, true);
            if (safeSmokeMat != null)
            {
                renderer.sharedMaterial = safeSmokeMat;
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

            // Tia lửa lốp xe nạp Mini-Turbo đa cấp độ (Zing Speed & Mario Kart)
            UpdateDriftSparksParticles(isSkidding, carController.CurrentDriftTier, lateralSpeed);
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

        private void UpdateDriftSparksParticles(bool emitting, int driftTier, float lateralSpeed)
        {
            if (leftDriftSparks == null || rightDriftSparks == null) return;

            if (emitting && (driftTier > 0 || lateralSpeed > driftThreshold * 1.1f))
            {
                Color sparkColor = driftTier switch
                {
                    1 => new Color(0f, 0.9f, 1f, 1f),      // Cyan / Blue Spark (Tiểu phóng)
                    2 => new Color(1f, 0.55f, 0.05f, 1f),  // Fiery Orange Flame (Đại phóng)
                    3 => new Color(0.92f, 0.25f, 1f, 1f),  // Ultra Violet Purple Overdrive (Siêu phóng W-Jet)
                    _ => new Color(1f, 0.85f, 0.25f, 1f)   // Golden Tire Friction Spark (Tia ma sát cao su)
                };

                leftSparksMain.startColor = sparkColor;
                rightSparksMain.startColor = sparkColor;

                float rate = driftTier switch
                {
                    1 => 32f,
                    2 => 54f,
                    3 => 80f,
                    _ => 16f
                };

                leftSparksEmission.rateOverTime = rate;
                rightSparksEmission.rateOverTime = rate;
            }
            else
            {
                leftSparksEmission.rateOverTime = 0f;
                rightSparksEmission.rateOverTime = 0f;
            }
        }

        private void OnDisable()
        {
            SetEmitting(false);
            if (leftSmokeEmission.enabled) leftSmokeEmission.rateOverTime = 0f;
            if (rightSmokeEmission.enabled) rightSmokeEmission.rateOverTime = 0f;
            if (leftSparksEmission.enabled) leftSparksEmission.rateOverTime = 0f;
            if (rightSparksEmission.enabled) rightSparksEmission.rateOverTime = 0f;
        }
    }
}
