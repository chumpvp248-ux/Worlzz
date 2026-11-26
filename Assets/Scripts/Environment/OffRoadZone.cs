using UnityEngine;
using Worlzz.Car;

namespace Worlzz.Environment
{
    /// <summary>
    /// Vùng địa hình xấu (Bãi cỏ, Cát lún, Bùn lầy) bên ngoài đường đua nhựa:
    /// - Khi xe đi vào: Giảm 50% tốc độ tối đa và tăng độ trượt bánh (giảm độ bám đường).
    /// - Khi xe quay lại mặt đường nhựa: Phục hồi lại 100% tốc độ và độ bám lốp ban đầu.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class OffRoadZone : MonoBehaviour
    {
        [Header("Terrain Multipliers")]
        [Tooltip("Hệ số giảm tốc độ tối đa (0.5 = giảm 50% tốc độ xe).")]
        [SerializeField] private float speedMultiplier = 0.5f;

        [Tooltip("Hệ số trượt lốp (1.08 = trượt bánh nhiều hơn, giảm bám đường).")]
        [SerializeField] private float driftMultiplier = 1.08f;

        [Tooltip("Độ cản hãm tốc độ tức thời khi mới lao từ đường nhựa vào cỏ (Lerp rate).")]
        [SerializeField] private float immediateDragRate = 2.5f;

        private Collider2D zoneCollider;

        private void Awake()
        {
            zoneCollider = GetComponent<Collider2D>();
            zoneCollider.isTrigger = true;
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TopDownCarController car = other.GetComponentInParent<TopDownCarController>();
            if (car != null)
            {
                // Áp dụng thông số địa hình cỏ/cát lún (hỗ trợ nhiều vùng OffRoadZone giao nhau)
                car.NotifyOffRoadEnter(this, speedMultiplier, driftMultiplier);

                // Giảm bớt vận tốc nếu đang phi vào cỏ với tốc độ quá cao
                if (car.CurrentSpeed > car.MaxSpeed * speedMultiplier)
                {
                    car.Velocity = Vector2.Lerp(car.Velocity, car.Velocity * speedMultiplier, Time.deltaTime * immediateDragRate);
                }
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            TopDownCarController car = other.GetComponentInParent<TopDownCarController>();
            if (car != null)
            {
                // Chỉ phục hồi về đường nhựa nếu đã thoát khỏi tất cả vùng OffRoadZone
                car.NotifyOffRoadExit(this);
            }
        }
    }
}
