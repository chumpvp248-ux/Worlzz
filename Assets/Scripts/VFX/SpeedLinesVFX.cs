using UnityEngine;
using Worlzz.Camera;
using Worlzz.Car;

namespace Worlzz.VFX
{
    /// <summary>
    /// Hiệu ứng Speed Lines (Tia gió tốc độ cao & Nitro Warp Streaks):
    /// - Tự động liên kết với Camera và xe của người chơi cục bộ.
    /// - Khi xe tăng tốc trên 14 m/s: các vệt gió trắng bạc chuyển động nhanh dần về các góc màn hình.
    /// - Khi kích hoạt Nitro: chuyển sang dải tia Xanh Neon Cyan rực rỡ, mật độ tăng vọt tạo cảm giác bẻ cong không gian.
    /// - Kết hợp hiệu ứng âm thanh rít gió (Wind Rush) theo vận tốc.
    /// </summary>
    public class SpeedLinesVFX : MonoBehaviour
    {
        [Header("Speed Thresholds")]
        [Tooltip("Vận tốc tối thiểu (m/s) để bắt đầu xuất hiện tia gió (khoảng 50 km/h).")]
        [SerializeField] private float speedThreshold = 13.5f;

        [Tooltip("Vận tốc đạt mật độ tia gió tối đa.")]
        [SerializeField] private float maxSpeedReference = 24.0f;

        [Header("Colors & Visuals")]
        [SerializeField] private Color normalSpeedColor = new Color(0.95f, 0.95f, 1.0f, 0.45f);
        [SerializeField] private Color nitroSpeedColor = new Color(0.1f, 0.85f, 1.0f, 0.90f);

        [Header("Audio Settings")]
        [Tooltip("Âm lượng tối đa của tiếng rít gió ở tốc độ cực đại.")]
        [SerializeField] private float maxWindVolume = 0.5f;

        private UnityEngine.Camera targetCam;
        private TopDownCarController carController;
        private ParticleSystem speedLinesPs;
        private ParticleSystemRenderer psRenderer;
        private ParticleSystem.EmissionModule emission;
        private ParticleSystem.MainModule mainModule;
        private AudioSource windAudioSource;

        private void Awake()
        {
            targetCam = GetComponent<UnityEngine.Camera>();
            if (targetCam == null) targetCam = UnityEngine.Camera.main;

            SetupSpeedLinesParticles();
            SetupWindAudio();
        }

        /// <summary>
        /// Tạo hệ thống hạt Stretched Billboard gắn ngay trước Camera Frustum.
        /// </summary>
        private void SetupSpeedLinesParticles()
        {
            GameObject psObj = new GameObject("SpeedLines_ParticleSystem");
            psObj.transform.SetParent(transform);
            psObj.transform.localPosition = new Vector3(0f, 0f, 5f); // Cách camera 5 đơn vị
            psObj.transform.localRotation = Quaternion.identity;

            speedLinesPs = psObj.AddComponent<ParticleSystem>();
            psRenderer = psObj.GetComponent<ParticleSystemRenderer>();

            // Cấu hình Main
            mainModule = speedLinesPs.main;
            mainModule.playOnAwake = true;
            mainModule.loop = true;
            mainModule.startLifetime = 0.18f;
            mainModule.startSpeed = new ParticleSystem.MinMaxCurve(12f, 28f);
            mainModule.startSize3D = true;
            mainModule.startSizeX = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            mainModule.startSizeY = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            mainModule.startSizeZ = 1f;
            mainModule.startColor = normalSpeedColor;
            mainModule.simulationSpace = ParticleSystemSimulationSpace.Local;

            // Cấu hình Shape (Vành xuyến Donut bao quanh tâm nhìn)
            var shape = speedLinesPs.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = 8.5f;
            shape.donutRadius = 3.5f;
            shape.radiusThickness = 0.8f;

            // Cấu hình Emission
            emission = speedLinesPs.emission;
            emission.rateOverTime = 0f;

            // Cấu hình Size Over Lifetime
            var sizeOverLife = speedLinesPs.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve curve = new AnimationCurve();
            curve.AddKey(0f, 0.4f);
            curve.AddKey(0.4f, 1.2f);
            curve.AddKey(1f, 0.1f);
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            // Cấu hình Color Over Lifetime
            var colorOverLife = speedLinesPs.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.3f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLife.color = grad;

            // Renderer Stretched
            psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            psRenderer.velocityScale = 0.18f;
            psRenderer.lengthScale = 2.2f;
            psRenderer.sortingOrder = 95; // Nằm trên hầu hết thế giới, dưới Canvas HUD (100)

            // Gán Sprite vệt gió
            Sprite streakSprite = Resources.Load<Sprite>("VFX_SpeedStreak");
#if UNITY_EDITOR
            if (streakSprite == null)
            {
                streakSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/VFX_SpeedStreak.png");
            }
#endif

            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                Material mat = new Material(shader);
                if (streakSprite != null) mat.mainTexture = streakSprite.texture;
                psRenderer.material = mat;
            }
        }

        private void SetupWindAudio()
        {
            windAudioSource = gameObject.AddComponent<AudioSource>();
            windAudioSource.loop = true;
            windAudioSource.playOnAwake = false;
            windAudioSource.spatialBlend = 0f; // 2D Stereo
            windAudioSource.volume = 0f;
            windAudioSource.clip = CreateWindAudioClip();
            windAudioSource.Play();
        }

        /// <summary>
        /// Tạo procedural audio clip tiếng gió rít (Wind Rush / Whoosh) không cần file ngoài.
        /// </summary>
        private AudioClip CreateWindAudioClip()
        {
            int sampleRate = 44100;
            float duration = 1.0f;
            int numSamples = (int)(sampleRate * duration);
            float[] samples = new float[numSamples];

            System.Random rand = new System.Random();
            float filtered = 0f;
            for (int i = 0; i < numSamples; i++)
            {
                float white = (float)(rand.NextDouble() * 2.0 - 1.0);
                // Low-pass filter mô phỏng tiếng gió rít trầm ấm
                filtered = Mathf.Lerp(filtered, white, 0.12f);
                samples[i] = filtered * 0.4f;
            }

            AudioClip clip = AudioClip.Create("Procedural_WindRush", numSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void BindCar(TopDownCarController car)
        {
            carController = car;
        }

        private void Update()
        {
            if (carController == null)
            {
                FindLocalCar();
                if (carController == null) return;
            }

            float currentSpeed = carController.CurrentSpeed;
            bool isNitro = carController.IsNitroActive;

            // 1. Tính toán tỉ lệ tốc độ (0.0 đến 1.0)
            float speedRatio = Mathf.Clamp01((currentSpeed - speedThreshold) / (maxSpeedReference - speedThreshold));
            if (isNitro) speedRatio = Mathf.Max(speedRatio, 0.75f);

            // 2. Cập nhật số lượng hạt tia gió (Emission Rate)
            if (currentSpeed >= speedThreshold || isNitro)
            {
                float baseRate = Mathf.Lerp(25f, 110f, speedRatio);
                float finalRate = isNitro ? (baseRate * 2.2f) : baseRate;
                emission.rateOverTime = finalRate;

                // 3. Đổi màu hạt theo trạng thái thường hoặc Nitro
                Color targetColor = isNitro ? nitroSpeedColor : normalSpeedColor;
                mainModule.startColor = targetColor;

                // 4. Mở rộng bán kính donut theo độ zoom camera
                if (targetCam != null)
                {
                    var shape = speedLinesPs.shape;
                    shape.radius = targetCam.orthographicSize * 0.95f;
                    shape.donutRadius = targetCam.orthographicSize * 0.45f;
                }
            }
            else
            {
                emission.rateOverTime = 0f;
            }

            // 5. Điều chỉnh âm lượng tiếng gió rít
            if (windAudioSource != null)
            {
                float targetVol = (currentSpeed >= speedThreshold || isNitro) ? (speedRatio * maxWindVolume) : 0f;
                windAudioSource.volume = Mathf.Lerp(windAudioSource.volume, targetVol, Time.deltaTime * 6f);
            }
        }

        private void FindLocalCar()
        {
            var followCam = GetComponent<SmoothFollowCamera2D>();
            if (followCam != null && followCam.Target != null)
            {
                carController = followCam.Target.GetComponent<TopDownCarController>();
            }
        }
    }
}
