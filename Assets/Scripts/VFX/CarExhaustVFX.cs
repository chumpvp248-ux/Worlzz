using UnityEngine;
using Worlzz.Car;

namespace Worlzz.VFX
{
    /// <summary>
    /// Quản lý hiệu ứng khói xả từ ống pô và ngọn lửa tăng tốc Nitro:
    /// - Khi xe đứng yên (Idle): khói bốc nhẹ, lững lờ.
    /// - Khi đạp ga tiến: luồng khói phụt nhanh và dày đặc hơn theo tốc độ.
    /// - Khi kích hoạt Nitro: ngọn lửa xanh/cam bùng cháy dữ dội, tốc độ hạt tăng vọt.
    /// </summary>
    [RequireComponent(typeof(TopDownCarController))]
    public class CarExhaustVFX : MonoBehaviour
    {
        [Header("Particle Systems")]
        [Tooltip("Hệ thống hạt khói pô thông thường.")]
        [SerializeField] private ParticleSystem exhaustSmokeParticles;

        [Tooltip("Hệ thống hạt ngọn lửa bùng cháy khi đạp Nitro (phụ).")]
        [SerializeField] private ParticleSystem nitroFlameParticles;

        [Header("Exhaust Pipe Positions")]
        [Tooltip("Vị trí tương đối của ống xả ở đuôi xe (nếu tự tạo).")]
        [SerializeField] private Vector3 exhaustOffset = new Vector3(0f, -0.38f, 0f);

        [Header("Emission Rates")]
        [Tooltip("Số hạt khói mỗi giây khi xe đứng yên (Idle).")]
        [SerializeField] private float idleEmissionRate = 6f;

        [Tooltip("Số hạt khói mỗi giây khi đạp hết chân ga.")]
        [SerializeField] private float maxThrottleEmissionRate = 30f;

        [Tooltip("Số hạt khói mỗi giây khi kích hoạt Nitro.")]
        [SerializeField] private float nitroEmissionRate = 80f;

        [Header("Particle Velocities")]
        [SerializeField] private float idleStartSpeed = 1.0f;
        [SerializeField] private float maxThrottleStartSpeed = 4.0f;
        [SerializeField] private float nitroStartSpeed = 9.0f;

        [Header("Colors")]
        [SerializeField] private Color normalSmokeColor = new Color(0.8f, 0.8f, 0.8f, 0.45f);
        [SerializeField] private Color nitroFlameColor = new Color(0.1f, 0.75f, 1.0f, 0.9f); // Cyan Nitro Flame

        private TopDownCarController carController;
        private ParticleSystem.EmissionModule emissionModule;
        private ParticleSystem.MainModule mainModule;

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            SetupExhaustParticles();
        }

        private void SetupExhaustParticles()
        {
            if (exhaustSmokeParticles == null)
            {
                GameObject exhaustObj = new GameObject("ExhaustPipe_VFX");
                exhaustObj.transform.SetParent(transform);
                exhaustObj.transform.localPosition = exhaustOffset;
                // Quay hướng đuôi xe (-Y)
                exhaustObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                exhaustSmokeParticles = exhaustObj.AddComponent<ParticleSystem>();
                ConfigureProceduralExhaust(exhaustSmokeParticles);
            }
            else
            {
                exhaustSmokeParticles.transform.localPosition = exhaustOffset;
            }

            emissionModule = exhaustSmokeParticles.emission;
            mainModule = exhaustSmokeParticles.main;
        }

        /// <summary>
        /// Căn chỉnh vị trí ống xả theo kích thước thực tế của xe.
        /// </summary>
        public void SetExhaustOffset(Vector3 offset)
        {
            exhaustOffset = offset;
            if (exhaustSmokeParticles != null)
            {
                exhaustSmokeParticles.transform.localPosition = exhaustOffset;
            }
            if (nitroFlameParticles != null)
            {
                nitroFlameParticles.transform.localPosition = exhaustOffset;
            }
        }

        private void ConfigureProceduralExhaust(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = 0.55f;
            main.startSpeed = idleStartSpeed;
            main.startSize = 0.25f;
            main.startColor = normalSmokeColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World; // Hạt ở lại thế giới khi xe phóng đi

            var emission = ps.emission;
            emission.rateOverTime = idleEmissionRate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.08f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0f, 0.6f);
            sizeCurve.AddKey(1f, 1.8f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.gray, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = grad;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 2; // Dưới thân xe, trên vệt lốp
            if (renderer.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    renderer.material = new Material(shader);
                }
            }
        }

        private void Update()
        {
            if (carController == null || exhaustSmokeParticles == null) return;

            UpdateExhaustBehavior();
        }

        private void UpdateExhaustBehavior()
        {
            bool isNitro = carController.IsNitroActive;
            float throttle = Mathf.Max(0f, carController.ThrottleInput);
            float speedRatio = Mathf.Clamp01(carController.CurrentSpeed / carController.MaxSpeed);

            if (isNitro)
            {
                // Trạng thái siêu nạp Nitro
                emissionModule.rateOverTime = nitroEmissionRate;
                mainModule.startSpeed = nitroStartSpeed;
                mainModule.startColor = nitroFlameColor;

                if (nitroFlameParticles != null && !nitroFlameParticles.isPlaying)
                {
                    nitroFlameParticles.Play();
                }
            }
            else
            {
                // Trạng thái di chuyển bình thường
                float targetRate = Mathf.Lerp(idleEmissionRate, maxThrottleEmissionRate, (throttle + speedRatio) * 0.5f);
                float targetSpeed = Mathf.Lerp(idleStartSpeed, maxThrottleStartSpeed, throttle);

                emissionModule.rateOverTime = targetRate;
                mainModule.startSpeed = targetSpeed;
                mainModule.startColor = normalSmokeColor;

                if (nitroFlameParticles != null && nitroFlameParticles.isPlaying)
                {
                    nitroFlameParticles.Stop();
                }
            }
        }
    }
}
