using System.Collections;
using Unity.Netcode;
using UnityEngine;
using Worlzz.Car;
using Worlzz.Network;

namespace Worlzz.Environment
{
    /// <summary>
    /// Chướng ngại vật di chuyển theo chu kỳ Waypoints (Xe lửa, Cần cẩu, Máy nghiền công nghiệp):
    /// - Di chuyển tuần hoàn giữa các mốc tọa độ định sẵn trên Server.
    /// - Khi đâm trúng xe: Ngay lập tức trừ 80% máu, hất văng xe ra xa và làm xe xoay tít mất lái.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(Collider2D))]
    public class MovingHazard : NetworkBehaviour
    {
        [Header("Waypoints & Movement")]
        [Tooltip("Danh sách các điểm tuần tra mà vật thể di chuyển qua lại.")]
        [SerializeField] private Transform[] waypoints;

        [Tooltip("Tốc độ di chuyển của cạm bẫy.")]
        [SerializeField] private float moveSpeed = 12f;

        [Tooltip("Thời gian dừng nghỉ tại mỗi mốc Waypoint (giây).")]
        [SerializeField] private float waitTimeAtWaypoint = 0.5f;

        [Tooltip("Di chuyển theo chu kỳ vòng tròn (Loop) hay lặp đi lặp lại đảo chiều (Ping-Pong).")]
        [SerializeField] private bool isLooping = false;

        [Header("Hazard Damage & Knockback")]
        [Tooltip("Tỉ lệ máu tối đa bị trừ khi bị đâm (0.8 = trừ 80% máu).")]
        [SerializeField] private float maxHealthDamageRatio = 0.8f;

        [Tooltip("Lực hất văng xe khi va chạm.")]
        [SerializeField] private float knockbackImpulse = 40f;

        [Header("VFX")]
        [SerializeField] private GameObject crashSparksVfxPrefab;

        private int currentWaypointIndex = 0;
        private bool movingForward = true;
        private bool isWaiting = false;

        private void Start()
        {
            if (waypoints != null && waypoints.Length > 0 && waypoints[0] != null)
            {
                transform.position = waypoints[0].position;
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (waypoints != null && waypoints.Length > 0 && waypoints[0] != null)
            {
                transform.position = waypoints[0].position;
            }
        }

        private void Update()
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer || isWaiting || waypoints == null || waypoints.Length < 2) return;

            Transform target = waypoints[currentWaypointIndex];
            if (target == null) return;

            // Di chuyển về phía Waypoint mục tiêu
            transform.position = Vector3.MoveTowards(transform.position, target.position, moveSpeed * Time.deltaTime);

            // Xoay đầu theo hướng di chuyển
            Vector3 moveDir = (target.position - transform.position).normalized;
            if (moveDir != Vector3.zero)
            {
                float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg - 90f;
                transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(0f, 0f, angle), Time.deltaTime * 10f);
            }

            // Khi chạm đến Waypoint
            if (Vector3.Distance(transform.position, target.position) < 0.15f)
            {
                StartCoroutine(WaypointWaitRoutine());
            }
        }

        private IEnumerator WaypointWaitRoutine()
        {
            isWaiting = true;
            yield return new WaitForSeconds(waitTimeAtWaypoint);

            if (isLooping)
            {
                currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
            }
            else
            {
                // Kiểu di chuyển Ping-Pong qua lại
                if (movingForward)
                {
                    currentWaypointIndex++;
                    if (currentWaypointIndex >= waypoints.Length)
                    {
                        currentWaypointIndex = waypoints.Length - 2;
                        movingForward = false;
                    }
                }
                else
                {
                    currentWaypointIndex--;
                    if (currentWaypointIndex < 0)
                    {
                        currentWaypointIndex = 1;
                        movingForward = true;
                    }
                }
            }

            isWaiting = false;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            ProcessHit(other.gameObject);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            ProcessHit(collision.gameObject);
        }

        private void ProcessHit(GameObject hitObj)
        {
            bool isServer = (IsSpawned && NetworkManager != null && NetworkManager.IsListening) ? IsServer : true;
            if (!isServer) return;

            CarHealthAndCombat carHealth = hitObj.GetComponentInParent<CarHealthAndCombat>();
            TopDownCarController car = hitObj.GetComponentInParent<TopDownCarController>();
            Rigidbody2D carRb = hitObj.GetComponentInParent<Rigidbody2D>();

            if (carHealth != null && !carHealth.IsDead && carRb != null)
            {
                // 1. Trừ 80% máu tối đa
                int damage = Mathf.RoundToInt(carHealth.MaxHealth * maxHealthDamageRatio);
                carHealth.TakeDamage(damage, ulong.MaxValue);

                // 2. Tính hướng hất văng xe ra xa tâm va chạm
                Vector2 knockbackDir = ((Vector2)carRb.position - (Vector2)transform.position).normalized;
                if (knockbackDir == Vector2.zero) knockbackDir = transform.right;

                // Áp dụng lực hất văng
                carRb.AddForce(knockbackDir * knockbackImpulse, ForceMode2D.Impulse);

                // 3. Làm xe quay cuồng mất lái
                if (car != null)
                {
                    car.ApplySpinOut(1.4f);
                }

                // Phát hiệu ứng tóe lửa va chạm
                if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
                {
                    PlayCrashVfxClientRpc(carRb.position);
                }
                else if (crashSparksVfxPrefab != null)
                {
                    Instantiate(crashSparksVfxPrefab, carRb.position, Quaternion.identity);
                }

                Debug.Log($"[Hazard] Cạm bẫy di động đã đè trúng xe của Client [{carHealth.OwnerClientId}]! Trừ {damage} HP và hất văng.");
            }
        }

        [ClientRpc]
        private void PlayCrashVfxClientRpc(Vector3 pos)
        {
            if (crashSparksVfxPrefab != null)
            {
                Instantiate(crashSparksVfxPrefab, pos, Quaternion.identity);
            }
        }

        private void OnDrawGizmos()
        {
            if (waypoints == null || waypoints.Length < 2) return;

            Gizmos.color = Color.magenta;
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null) continue;
                Gizmos.DrawSphere(waypoints[i].position, 0.4f);

                int next = (i + 1) % waypoints.Length;
                if (!isLooping && i == waypoints.Length - 1) continue;

                if (waypoints[next] != null)
                {
                    Gizmos.DrawLine(waypoints[i].position, waypoints[next].position);
                }
            }
        }
    }
}
