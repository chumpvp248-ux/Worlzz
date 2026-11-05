using Unity.Netcode;
using UnityEngine;
using Worlzz.Car;
using Worlzz.Network;

namespace Worlzz.Combat
{
    /// <summary>
    /// Bẫy vũng dầu (Oil Slick) rải trên đường đua.
    /// Khi xe khác cán phải sẽ bị xoay tròn mất kiểm soát và giảm tốc độ.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(Collider2D))]
    public class OilSlick : NetworkBehaviour
    {
        [Header("Trap Settings")]
        [Tooltip("Thời gian tồn tại của vũng dầu trên đường đua (giây).")]
        [SerializeField] private float lifeTime = 18f;

        [Tooltip("Thời gian xe bị mất lái xoay vòng khi dẫm phải (giây).")]
        [SerializeField] private float spinOutDuration = 1.2f;

        [Tooltip("Số lần bẫy có thể tác động trước khi biến mất.")]
        [SerializeField] private int maxTriggers = 1;

        [Header("VFX (Optional)")]
        [SerializeField] private GameObject splashVfxPrefab;

        private ulong dropperClientId = ulong.MaxValue;
        private float aliveTime;
        private int currentTriggers;

        public void Initialize(ulong dropperId)
        {
            dropperClientId = dropperId;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            aliveTime = 0f;
            currentTriggers = 0;
        }

        private void Update()
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;

            aliveTime += Time.deltaTime;
            if (aliveTime >= lifeTime)
            {
                DespawnTrap();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;

            // Bỏ qua người thả bẫy trong 0.6s đầu để xe thả chạy thoát khỏi vũng dầu
            if (aliveTime < 0.6f && other.TryGetComponent<NetworkObject>(out var netObj) && netObj.OwnerClientId == dropperClientId)
            {
                return;
            }

            // Kiểm tra xem đối tượng cán phải có phải là xe không
            TopDownCarController car = other.GetComponentInParent<TopDownCarController>();
            if (car != null)
            {
                var health = car.GetComponent<CarHealthAndCombat>();
                if (health != null && (health.IsDead || health.IsInvulnerable))
                {
                    return;
                }

                // Trong chế độ Co-op Wi-Fi: Không làm trượt bánh xe của người chơi đồng đội
                if (LobbyManager.Instance != null && LobbyManager.Instance.isCoopMode && dropperClientId != ulong.MaxValue)
                {
                    if (!car.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) || !ai.enabled)
                    {
                        return;
                    }
                }

                // Kích hoạt xoay mất lái trên Server Physics và gây sát thương nhẹ
                car.ApplySpinOut(spinOutDuration);
                if (health != null) health.TakeDamage(15, dropperClientId);

                currentTriggers++;

                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                {
                    TriggerSlipClientRpc(car.transform.position);
                }
                else
                {
                    if (splashVfxPrefab != null)
                    {
                        Instantiate(splashVfxPrefab, car.transform.position, Quaternion.identity);
                    }
                    Worlzz.Audio.AudioManager.Instance?.PlayOilSlip(car.transform.position);
                }

                if (currentTriggers >= maxTriggers)
                {
                    DespawnTrap();
                }
            }
        }

        [ClientRpc]
        private void TriggerSlipClientRpc(Vector3 carPos)
        {
            if (splashVfxPrefab != null)
            {
                Instantiate(splashVfxPrefab, carPos, Quaternion.identity);
            }

            Worlzz.Audio.AudioManager.Instance?.PlayOilSlip(carPos);
        }

        private void DespawnTrap()
        {
            if (NetworkObject != null && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}
