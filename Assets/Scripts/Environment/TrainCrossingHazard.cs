using System.Collections;
using Unity.Netcode;
using UnityEngine;
using Worlzz.Network;

namespace Worlzz.Environment
{
    /// <summary>
    /// Đường ray xe lửa cắt ngang đường đua (Dành cho Track02_Industrial):
    /// - Chu kỳ đèn đỏ cảnh báo chuông 3 giây trước khi đoàn tàu phóng qua.
    /// - Đoàn tàu chở hàng chạy tốc độ cao cắt ngang đường đua.
    /// - Xe nào bị tàu húc trúng sẽ nhận 90 sát thương cực lớn hoặc nổ ngay lập tức.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class TrainCrossingHazard : NetworkBehaviour
    {
        [Header("Timing")]
        [Tooltip("Khoảng thời gian giữa các chuyến tàu (giây).")]
        [SerializeField] private float trainInterval = 18f;

        [Tooltip("Thời gian đèn nháy cảnh báo trước khi tàu tới (giây).")]
        [SerializeField] private float warningDuration = 3.5f;

        [Header("Train Movement")]
        [SerializeField] private Transform trainObject;
        [SerializeField] private Transform trainStartPoint;
        [SerializeField] private Transform trainEndPoint;
        [SerializeField] private float trainSpeed = 35f;

        [Header("Damage")]
        [Tooltip("Sát thương khổng lồ gây ra khi tàu tông trúng xe.")]
        [SerializeField] private int trainImpactDamage = 90;

        [Header("VFX / Lights")]
        [SerializeField] private SpriteRenderer[] warningLightRenderers;

        private bool isWarning = false;
        private bool isTrainPassing = false;
        public bool IsWarning => isWarning;
        public bool IsTrainPassing => isTrainPassing;

        private void Start()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                StartCoroutine(TrainScheduleRoutine());
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer)
            {
                StartCoroutine(TrainScheduleRoutine());
            }
        }

        private IEnumerator TrainScheduleRoutine()
        {
            // Đặt tàu ở điểm xuất phát
            if (trainObject != null && trainStartPoint != null)
            {
                trainObject.position = trainStartPoint.position;
                trainObject.gameObject.SetActive(false);
            }

            while (true)
            {
                yield return new WaitForSeconds(trainInterval);

                // 1. Bật đèn cảnh báo chuông
                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                {
                    SetWarningLightsClientRpc(true);
                }
                else
                {
                    ApplyWarningLights(true);
                }

                yield return new WaitForSeconds(warningDuration);

                // 2. Cho tàu phóng qua đường ray
                yield return StartCoroutine(MoveTrainRoutine());

                // 3. Tắt đèn cảnh báo
                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                {
                    SetWarningLightsClientRpc(false);
                }
                else
                {
                    ApplyWarningLights(false);
                }
            }
        }

        private IEnumerator MoveTrainRoutine()
        {
            if (trainObject == null || trainStartPoint == null || trainEndPoint == null) yield break;

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                TriggerTrainAudioClientRpc();
            }
            else
            {
                Worlzz.Audio.AudioManager.Instance?.PlayTrainHorn(transform.position);
            }

            isTrainPassing = true;
            trainObject.position = trainStartPoint.position;
            trainObject.gameObject.SetActive(true);

            while (Vector3.Distance(trainObject.position, trainEndPoint.position) > 0.5f)
            {
                trainObject.position = Vector3.MoveTowards(
                    trainObject.position,
                    trainEndPoint.position,
                    trainSpeed * Time.deltaTime
                );
                yield return null;
            }

            trainObject.gameObject.SetActive(false);
            trainObject.position = trainStartPoint.position;
            isTrainPassing = false;
        }

        private void ApplyWarningLights(bool warning)
        {
            isWarning = warning;
            if (warningLightRenderers != null)
            {
                for (int i = 0; i < warningLightRenderers.Length; i++)
                {
                    if (warningLightRenderers[i] != null)
                    {
                        warningLightRenderers[i].color = warning ? Color.red : Color.gray;
                    }
                }
            }
        }

        [ClientRpc]
        private void SetWarningLightsClientRpc(bool warning)
        {
            ApplyWarningLights(warning);
        }

        [ClientRpc]
        private void TriggerTrainAudioClientRpc()
        {
            Worlzz.Audio.AudioManager.Instance?.PlayTrainHorn(transform.position);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandleHit(other);
        }

        public void HandleHit(Collider2D other)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;

            CarHealthAndCombat carHealth = other.GetComponentInParent<CarHealthAndCombat>();
            if (carHealth != null && !carHealth.IsDead)
            {
                Debug.Log($"[Train Hazard] Tàu hỏa đã tông nát xe của Client [{carHealth.OwnerClientId}]!");
                carHealth.TakeDamage(trainImpactDamage, ulong.MaxValue);
            }
        }
    }

    /// <summary>
    /// Proxy chuyển tiếp tín hiệu va chạm từ thân tàu hỏa lên TrainCrossingHazard cha.
    /// </summary>
    public class TrainTriggerProxy : MonoBehaviour
    {
        public TrainCrossingHazard hazardParent;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (hazardParent != null)
            {
                hazardParent.HandleHit(other);
            }
            else
            {
                TrainCrossingHazard hazard = GetComponentInParent<TrainCrossingHazard>();
                if (hazard != null) hazard.HandleHit(other);
            }
        }
    }
}
