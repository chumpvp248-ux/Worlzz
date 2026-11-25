using UnityEngine;
using Worlzz.Car;

namespace Worlzz.VFX
{
    /// <summary>
    /// Tạo hiệu ứng tia lửa ma sát (Sparks) khi xe đâm va hoặc cạ sườn vào bờ tường / xe đối thủ:
    /// - Khi va chạm mạnh (OnCollisionEnter2D): bùng nổ chùm tia lửa tại điểm tiếp xúc.
    /// - Khi cạ sườn lướt theo bờ tường (OnCollisionStay2D): tia lửa kim loại liên tục tóe ra kéo dài về phía sau.
    /// - Sử dụng stretched billboard để tia lửa nhọn hoắt và chân thực.
    /// </summary>
    [RequireComponent(typeof(TopDownCarController))]
    public class CollisionSparksVFX : MonoBehaviour
    {
        [Header("Particle System")]
        [Tooltip("ParticleSystem phát tia lửa. Nếu để trống sẽ tự động khởi tạo.")]
        [SerializeField] private ParticleSystem sparksParticleSystem;

        [Header("Collision Thresholds")]
        [Tooltip("Vận tốc va chạm tối thiểu (m/s) để kích hoạt burst tia lửa ban đầu.")]
        [SerializeField] private float minImpactSpeed = 3.2f;

        [Tooltip("Vận tốc xe tối thiểu khi cạ sườn (Grinding) để tiếp tục phun tia lửa.")]
        [SerializeField] private float minGrindSpeed = 2.5f;

        [Header("Visual Settings")]
        [SerializeField] private Color sparkStartColor = new Color(1f, 0.85f, 0.2f, 1f); // Vàng sáng rực
        [SerializeField] private Color sparkEndColor = new Color(1f, 0.35f, 0.05f, 1f);   // Đỏ cam cháy

        private TopDownCarController carController;
        private ParticleSystem.EmissionModule emissionModule;

        private void Awake()
        {
            carController = GetComponent<TopDownCarController>();
            SetupSparksParticleSystem();
        }

        private void SetupSparksParticleSystem()
        {
            if (sparksParticleSystem == null)
            {
                GameObject sparksObj = new GameObject("Sparks_VFX");
                sparksObj.transform.SetParent(transform);
                sparksObj.transform.localPosition = Vector3.zero;

                sparksParticleSystem = sparksObj.AddComponent<ParticleSystem>();
            }
            ConfigureProceduralSparks(sparksParticleSystem);

            emissionModule = sparksParticleSystem.emission;
            emissionModule.enabled = false;
        }

        private void ConfigureProceduralSparks(ParticleSystem ps)
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 0.22f; // Tuổi thọ hạt ngắn, vụt tắt nhanh
            main.startSpeed = 8.0f;
            main.startSize = 0.12f;
            main.startColor = sparkStartColor;
            main.gravityModifier = 0.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.1f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(sparkStartColor, 0f), new GradientColorKey(sparkEndColor, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = grad;

            // Kéo giãn tia lửa theo vận tốc (Stretched Billboard) để tia nhọn hoắt
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.14f;
            renderer.lengthScale = 1.6f;
            renderer.sortingOrder = 10; // Hiển thị trên cả thân xe

            Material safeMat = WheelSkidmarks.CreateSafe2DMaterial(this, true);
            if (safeMat != null)
            {
                renderer.sharedMaterial = safeMat;
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < minImpactSpeed) return;

            ContactPoint2D contact = collision.GetContact(0);
            TriggerSparkBurst(contact.point, contact.normal, impactSpeed);

            // Rung chấn màn hình theo lực va chạm vật lý
            float shake = Mathf.Clamp01((impactSpeed - minImpactSpeed) / 14f) * 0.45f;
            if (shake > 0.05f)
            {
                Worlzz.Camera.SmoothFollowCamera2D.TriggerShake(shake);
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (carController == null || sparksParticleSystem == null) return;

            // Kiểm tra xe đang cạ sườn ở tốc độ cao
            if (carController.CurrentSpeed >= minGrindSpeed)
            {
                ContactPoint2D contact = collision.GetContact(0);
                SpurtGrindSparks(contact.point, -transform.up);
            }
        }

        /// <summary>
        /// Phun nổ một cụm tia lửa tức thời khi đâm va mạnh.
        /// </summary>
        public void TriggerSparkBurst(Vector2 contactPoint, Vector2 contactNormal, float impactSpeed)
        {
            if (sparksParticleSystem == null) return;

            sparksParticleSystem.transform.position = contactPoint;
            // Hướng tia lửa phản xạ theo pháp tuyến bề mặt va chạm
            sparksParticleSystem.transform.up = contactNormal;

            int count = Mathf.Clamp(Mathf.RoundToInt(impactSpeed * 3f), 12, 45);
            sparksParticleSystem.Emit(count);
        }

        /// <summary>
        /// Phun tia lửa liên tục khi cạ sườn lướt theo bờ tường.
        /// </summary>
        private void SpurtGrindSparks(Vector2 contactPoint, Vector2 sprayDirection)
        {
            if (sparksParticleSystem == null) return;

            sparksParticleSystem.transform.position = contactPoint;
            sparksParticleSystem.transform.up = sprayDirection;

            // Emit ngẫu nhiên 2 - 4 hạt mỗi khung hình khi cọ xát
            int count = Random.Range(2, 5);
            sparksParticleSystem.Emit(count);
        }
    }
}
