using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using Worlzz.Car;
using Worlzz.Network;

namespace Worlzz.Environment
{
    /// <summary>
    /// Vũng hóa chất độc hại trong nhà máy (Dành cho Track02_Industrial):
    /// - Làm giảm ma sát và giảm 35% tốc độ xe khi đi qua.
    /// - Ăn mòn và rút máu (Damage Over Time) liên tục khi xe ngâm trong hóa chất.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ToxicChemicalPuddle : MonoBehaviour
    {
        [Header("Damage Settings")]
        [Tooltip("Lượng máu bị rút mỗi lần giật sát thương.")]
        [SerializeField] private int damagePerTick = 8;

        [Tooltip("Chu kỳ rút máu (giây). 0.4s = rút 8 HP mỗi 0.4 giây.")]
        [SerializeField] private float damageInterval = 0.4f;

        [Header("Slowing Effect")]
        [Tooltip("Hệ số làm chậm tốc độ xe khi đang lội trong vũng hóa chất (0.65 = giảm 35%).")]
        [SerializeField] private float slowMultiplier = 0.65f;

        private readonly Dictionary<CarHealthAndCombat, float> carDamageTimers = new Dictionary<CarHealthAndCombat, float>();

        private void OnTriggerStay2D(Collider2D other)
        {
            // Kiểm tra xe
            TopDownCarController car = other.GetComponentInParent<TopDownCarController>();
            if (car != null)
            {
                // Làm chậm vận tốc xe
                car.Velocity = Vector2.Lerp(car.Velocity, car.Velocity * slowMultiplier, Time.deltaTime * 3f);
            }

            // Xử lý rút máu trên Server hoặc khi chơi offline
            bool isServer = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) ? NetworkManager.Singleton.IsServer : true;
            if (isServer)
            {
                CarHealthAndCombat health = other.GetComponentInParent<CarHealthAndCombat>();
                if (health != null && !health.IsDead)
                {
                    if (!carDamageTimers.ContainsKey(health))
                    {
                        carDamageTimers[health] = 0f;
                    }

                    carDamageTimers[health] += Time.deltaTime;
                    if (carDamageTimers[health] >= damageInterval)
                    {
                        carDamageTimers[health] = 0f;
                        health.TakeDamage(damagePerTick, ulong.MaxValue);
                    }
                }
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            bool isServer = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) ? NetworkManager.Singleton.IsServer : true;
            if (isServer)
            {
                CarHealthAndCombat health = other.GetComponentInParent<CarHealthAndCombat>();
                if (health != null && carDamageTimers.ContainsKey(health))
                {
                    carDamageTimers.Remove(health);
                }
            }
        }
    }
}
