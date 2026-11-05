using UnityEngine;
using Worlzz.Car;

namespace Worlzz.Audio
{
    /// <summary>
    /// Quản lý âm thanh động cơ (Engine RPM/Pitch) và tiếng rít bánh khi drift (Tire Skid Loop) của xe:
    /// - Điều chỉnh Pitch (0.8 - 2.2) và Volume của tiếng máy theo tốc độ di chuyển thực tế.
    /// - Tự động fade-in tiếng rít lốp khi trượt bánh ngang (Drift) và ngắt khi đi thẳng.
    /// - Hỗ trợ âm thanh không gian 3D (Spatial Sound) để nghe được tiếng xe của đối thủ ở cự ly gần.
    /// </summary>
    [RequireComponent(typeof(TopDownCarController))]
    public class CarEngineAudio : MonoBehaviour
    {
        [Header("Audio Sources")]
        [Tooltip("AudioSource phát tiếng động cơ loop (tiếng nổ máy).")]
        [SerializeField] private AudioSource engineAudioSource;

        [Tooltip("AudioSource phát tiếng rít lốp khi drift loop.")]
        [SerializeField] private AudioSource skidAudioSource;

        [Header("Engine Pitch & Volume")]
        [Tooltip("Pitch nhỏ nhất khi xe đứng yên nổ garanti (Idle).")]
        [SerializeField] private float minEnginePitch = 0.8f;

        [Tooltip("Pitch lớn nhất khi xe đạt tốc độ tối đa.")]
        [SerializeField] private float maxEnginePitch = 2.2f;

        [SerializeField] private float minEngineVolume = 0.35f;
        [SerializeField] private float maxEngineVolume = 0.95f;

        [Tooltip("Tốc độ tối đa quy chuẩn để tính tỉ lệ Pitch (m/s).")]
        [SerializeField] private float topSpeedReference = 22f;

        [Header("Tire Skid Settings")]
        [Tooltip("Vận tốc trượt ngang (m/s) bắt đầu phát tiếng rít bánh.")]
        [SerializeField] private float minSkidLateralSpeed = 2.5f;

        [Tooltip("Âm lượng tối đa của tiếng rít lốp.")]
        [SerializeField] private float maxSkidVolume = 0.85f;

        [Tooltip("Tốc độ Fade In / Fade Out tiếng rít bánh.")]
        [SerializeField] private float skidFadeSpeed = 10f;

        private TopDownCarController carController;
        private Rigidbody2D rb;

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            rb = GetComponent<Rigidbody2D>();

            SetupAudioSources();
        }

        private void SetupAudioSources()
        {
            // Tự động cấu hình AudioSource nếu chưa kéo trong Inspector
            if (engineAudioSource == null)
            {
                engineAudioSource = gameObject.AddComponent<AudioSource>();
                Configure3DAudioSource(engineAudioSource, true);
            }

            if (skidAudioSource == null)
            {
                skidAudioSource = gameObject.AddComponent<AudioSource>();
                Configure3DAudioSource(skidAudioSource, true);
                skidAudioSource.volume = 0f;
            }
        }

        private void Configure3DAudioSource(AudioSource source, bool loop)
        {
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0.75f; // Âm thanh 3D không gian
            source.dopplerLevel = 0.4f;  // Hiệu ứng Doppler khi xe phóng qua
            source.minDistance = 3f;
            source.maxDistance = 32f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
        }

        private void Start()
        {
            if (engineAudioSource != null)
            {
                if (engineAudioSource.clip == null)
                {
                    engineAudioSource.clip = CreateEngineLoopClip();
                }
                if (!engineAudioSource.isPlaying && engineAudioSource.clip != null)
                {
                    engineAudioSource.Play();
                }
            }

            if (skidAudioSource != null)
            {
                if (skidAudioSource.clip == null)
                {
                    skidAudioSource.clip = CreateSkidLoopClip();
                }
                if (!skidAudioSource.isPlaying && skidAudioSource.clip != null)
                {
                    skidAudioSource.Play();
                }
            }
        }

        private void Update()
        {
            if (carController == null) return;

            UpdateEngineSound();
            UpdateTireSkidSound();
        }

        /// <summary>
        /// Điều chỉnh Pitch (0.8 - 2.2) và Volume của động cơ theo tỷ lệ tốc độ xe từ Rigidbody2D (0 đến MaxSpeed).
        /// </summary>
        private void UpdateEngineSound()
        {
            if (engineAudioSource == null) return;

            // Lấy vận tốc từ carController (tự động nhận diện cả Server Physics và Client Observed Velocity)
            float currentSpeed = 0f;
            if (carController != null)
            {
                currentSpeed = carController.CurrentSpeed;
            }
            else if (rb != null)
            {
#if UNITY_6000_0_OR_NEWER
                currentSpeed = rb.simulated ? rb.linearVelocity.magnitude : 0f;
#else
                currentSpeed = rb.simulated ? rb.velocity.magnitude : 0f;
#endif
            }

            // Tốc độ tối đa quy chuẩn
            float maxSpeedLimit = (carController != null && carController.MaxSpeed > 0f) ? carController.MaxSpeed : topSpeedReference;
            float speedRatio = Mathf.Clamp01(currentSpeed / maxSpeedLimit);

            // Điều chỉnh cao độ Pitch (mặc định 0.8 đến 2.2)
            float targetPitch = Mathf.Lerp(minEnginePitch, maxEnginePitch, speedRatio);
            engineAudioSource.pitch = Mathf.Lerp(engineAudioSource.pitch, targetPitch, Time.deltaTime * 8f);

            // Điều chỉnh âm lượng Volume
            float targetVolume = Mathf.Lerp(minEngineVolume, maxEngineVolume, speedRatio);
            engineAudioSource.volume = Mathf.Lerp(engineAudioSource.volume, targetVolume, Time.deltaTime * 6f);
        }

        /// <summary>
        /// Tự động fade-in tiếng rít lốp khi xe drift (lateral velocity cao) hoặc kéo phanh tay, khi đi thẳng thì tắt.
        /// </summary>
        private void UpdateTireSkidSound()
        {
            if (skidAudioSource == null) return;

            // Tính toán vận tốc trượt ngang (lateral velocity) trực tiếp từ Rigidbody2D
#if UNITY_6000_0_OR_NEWER
            Vector2 currentVel = rb != null ? rb.linearVelocity : (carController != null ? carController.Velocity : Vector2.zero);
#else
            Vector2 currentVel = rb != null ? rb.velocity : (carController != null ? carController.Velocity : Vector2.zero);
#endif
            float lateralSpeed = Mathf.Abs(Vector2.Dot(transform.right, currentVel));
            float forwardSpeed = Vector2.Dot(transform.up, currentVel);

            bool isHandbraking = carController != null && carController.IsHandbrakeActive && Mathf.Abs(forwardSpeed) > 1.5f;
            bool isDrifting = lateralSpeed >= minSkidLateralSpeed || isHandbraking;

            float targetVolume = 0f;
            if (isDrifting)
            {
                float skidIntensity = Mathf.Clamp01((lateralSpeed - minSkidLateralSpeed) / 4.5f);
                targetVolume = Mathf.Lerp(0.35f, maxSkidVolume, skidIntensity);

                // Biến điệu cao độ tiếng rít lốp nhẹ theo độ gắt của cú cua
                skidAudioSource.pitch = Mathf.Lerp(0.9f, 1.25f, skidIntensity);
            }

            // Fade In / Fade Out mượt mà: khi đi thẳng targetVolume = 0 => tự động tắt
            skidAudioSource.volume = Mathf.Lerp(skidAudioSource.volume, targetVolume, Time.deltaTime * skidFadeSpeed);
        }

        private void OnDisable()
        {
            if (engineAudioSource != null) engineAudioSource.Stop();
            if (skidAudioSource != null) skidAudioSource.Stop();
        }

        #region Procedural Audio Synthesis Fallbacks
        private AudioClip CreateEngineLoopClip()
        {
            int sampleRate = 44100;
            int samples = sampleRate; // 1s seamless loop
            float[] data = new float[samples];
            float fundamental = 65f; // ~65Hz V8 idle rumble

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float s1 = Mathf.Sin(2f * Mathf.PI * fundamental * t) * 0.5f;
                float s2 = Mathf.Sin(2f * Mathf.PI * fundamental * 2f * t) * 0.3f;
                float s3 = Mathf.Sin(2f * Mathf.PI * fundamental * 3f * t) * 0.15f;
                float noise = (UnityEngine.Random.value * 2f - 1f) * 0.08f;
                data[i] = (s1 + s2 + s3 + noise) * 0.45f;
            }

            AudioClip clip = AudioClip.Create("SynthEngineLoop", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip CreateSkidLoopClip()
        {
            int sampleRate = 44100;
            int samples = sampleRate; // 1s seamless loop
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float noise = UnityEngine.Random.value * 2f - 1f;
                data[i] = noise * 0.35f;
            }

            AudioClip clip = AudioClip.Create("SynthSkidLoop", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
        #endregion
    }
}
