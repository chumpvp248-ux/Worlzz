using UnityEngine;

namespace Worlzz.VFX
{
    /// <summary>
    /// Hiệu ứng nổ tung xe khi cạn HP:
    /// - Quả cầu lửa & sóng xung kích chớp sáng tức thì.
    /// - Mảnh vỡ kim loại / sắt vụn (Metal Shrapnel & Debris) bắn tung tóe 360 độ, xoay tròn theo vật lý, mờ dần trong 2 giây.
    /// - Khói đen cuồn cuộn bốc lên sau vụ nổ.
    /// - Tự động dọn dẹp huỷ GameObject sau khi kết thúc vòng đời hiệu ứng.
    /// </summary>
    public class VehicleExplosionVFX : MonoBehaviour
    {
        [Header("Explosion Components")]
        [Tooltip("Hệ thống hạt mảnh vỡ sắt vụn bắn bung ra đa hướng.")]
        [SerializeField] private ParticleSystem shrapnelParticles;

        [Tooltip("Hệ thống hạt quả cầu lửa bùng cháy ban đầu.")]
        [SerializeField] private ParticleSystem fireballParticles;

        [Tooltip("Hệ thống hạt khói đen cuồn cuộn.")]
        [SerializeField] private ParticleSystem smokeParticles;

        [Header("Lifetime Settings")]
        [Tooltip("Thời gian tồn tại của hiệu ứng nổ trước khi tự hủy (giây).")]
        [SerializeField] private float totalDuration = 2.2f;

        [Header("Shrapnel Dynamics")]
        [SerializeField] private int shrapnelCount = 35;
        [SerializeField] private float minShrapnelSpeed = 5.0f;
        [SerializeField] private float maxShrapnelSpeed = 14.0f;

        private void Awake()
        {
            SetupProceduralExplosionIfNeeded();
        }

        private void Start()
        {
            PlayAllEffects();
            Destroy(gameObject, totalDuration);
        }

        private void SetupProceduralExplosionIfNeeded()
        {
            // Tự động tạo hệ thống mảnh vỡ sắt vụn nếu chưa gán Prefab trong Inspector
            if (shrapnelParticles == null)
            {
                GameObject shrapnelObj = new GameObject("Shrapnel_Debris");
                shrapnelObj.transform.SetParent(transform);
                shrapnelObj.transform.localPosition = Vector3.zero;

                shrapnelParticles = shrapnelObj.AddComponent<ParticleSystem>();
                ConfigureShrapnelSystem(shrapnelParticles);
            }

            // Tự động tạo quả cầu lửa
            if (fireballParticles == null)
            {
                GameObject fireObj = new GameObject("Fireball_Flash");
                fireObj.transform.SetParent(transform);
                fireObj.transform.localPosition = Vector3.zero;

                fireballParticles = fireObj.AddComponent<ParticleSystem>();
                ConfigureFireballSystem(fireballParticles);
            }

            // Tự động tạo khói đen
            if (smokeParticles == null)
            {
                GameObject smokeObj = new GameObject("Black_Smoke");
                smokeObj.transform.SetParent(transform);
                smokeObj.transform.localPosition = Vector3.zero;

                smokeParticles = smokeObj.AddComponent<ParticleSystem>();
                ConfigureSmokeSystem(smokeParticles);
            }
        }

        private void ConfigureShrapnelSystem(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.0f); // Mảnh vỡ tồn tại trong ~2 giây
            main.startSpeed = new ParticleSystem.MinMaxCurve(minShrapnelSpeed, maxShrapnelSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, shrapnelCount) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f;

            // Xoay tròn mảnh vỡ dữ dội khi bay
            var rotOverLifetime = ps.rotationOverLifetime;
            rotOverLifetime.enabled = true;
            rotOverLifetime.z = new ParticleSystem.MinMaxCurve(-720f * Mathf.Deg2Rad, 720f * Mathf.Deg2Rad);

            // Mảnh vỡ bay nhanh rồi chậm dần do ma sát không khí
            var limitVelocity = ps.limitVelocityOverLifetime;
            limitVelocity.enabled = true;
            limitVelocity.limit = 0.5f;
            limitVelocity.dampen = 0.45f;

            // Mảnh vỡ kim loại xám/đen pha cháy sém, mờ dần trong 2 giây
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(0.2f, 0.2f, 0.22f), 0f),     // Kim loại đen xám
                    new GradientColorKey(new Color(0.85f, 0.35f, 0.05f), 0.15f), // Đốm lửa cháy
                    new GradientColorKey(new Color(0.1f, 0.1f, 0.1f), 0.5f)      // Xỉ than nguội
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1.0f, 0f),
                    new GradientAlphaKey(0.9f, 0.65f),
                    new GradientAlphaKey(0.0f, 1.0f) // Mờ hẳn về 0 ở giây thứ 2
                }
            );
            colorOverLifetime.color = grad;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 12; // Hiển thị trên mặt đất
            SetDefaultMaterial(renderer);
        }

        private void ConfigureFireballSystem(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.15f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 12) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.4f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0f), 0.5f), new GradientColorKey(Color.red, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = grad;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 15;
            SetDefaultMaterial(renderer);
        }

        private void ConfigureSmokeSystem(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0.05f, 18) });

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve curve = new AnimationCurve();
            curve.AddKey(0f, 0.8f);
            curve.AddKey(1f, 2.5f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.18f, 0.18f, 0.18f), 0f), new GradientColorKey(Color.black, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.4f, 0.6f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = grad;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 11;
            SetDefaultMaterial(renderer);
        }

        private void SetDefaultMaterial(ParticleSystemRenderer renderer)
        {
            if (renderer.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    renderer.material = new Material(shader);
                }
            }
        }

        public void PlayAllEffects()
        {
            if (fireballParticles != null) fireballParticles.Play();
            if (shrapnelParticles != null) shrapnelParticles.Play();
            if (smokeParticles != null) smokeParticles.Play();
        }
    }
}
