using UnityEngine;

namespace Worlzz.Race
{
    /// <summary>
    /// Checkpoint đặt dọc đường đua để kiểm tra thứ tự xe chạy qua.
    /// Có index tăng dần từ 0 (Vạch xuất phát/đích) đến N-1.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class TrackCheckpoint : MonoBehaviour
    {
        [Tooltip("Số thứ tự của Checkpoint trên đường đua (0 là vạch xuất phát).")]
        [SerializeField] private int checkpointIndex;

        private Collider2D triggerCollider;

        public int CheckpointIndex => checkpointIndex;

        private void Awake()
        {
            triggerCollider = GetComponent<Collider2D>();
            triggerCollider.isTrigger = true;
        }

        public void SetIndex(int index)
        {
            checkpointIndex = index;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            // Chỉ bắt tín hiệu cho các xe có component RaceProgressTracker
            RaceProgressTracker tracker = other.GetComponentInParent<RaceProgressTracker>();
            if (tracker != null)
            {
                tracker.OnPassCheckpoint(this);
            }
        }

        private void OnDrawGizmos()
        {
            // Vẽ hộp đánh dấu trực quan trong Scene View để dễ dàng xếp đường đua
            Gizmos.color = (checkpointIndex == 0) ? Color.yellow : new Color(0.2f, 0.8f, 1f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(8f, 1.5f, 0.1f));

            // Vẽ mũi tên chỉ hướng tiến đúng
            Gizmos.color = Color.green;
            Vector3 forward = transform.up * 2f;
            Gizmos.DrawLine(Vector3.zero, forward);
            Gizmos.DrawSphere(forward, 0.3f);

#if UNITY_EDITOR
            UnityEditor.Handles.color = Color.white;
            UnityEditor.Handles.Label(transform.position + Vector3.up * 1.5f, $"CP {checkpointIndex}");
#endif
        }
    }
}
