using System.Collections.Generic;
using UnityEngine;
using Worlzz.Race;

namespace Worlzz.AI
{
    /// <summary>
    /// Hệ thống quản lý chuỗi điểm Waypoints dọc theo tim đường đua (Racing Line).
    /// Hỗ trợ cả danh sách Transform tuỳ biến trong Scene hoặc tự động đồng bộ
    /// với hệ thống TrackCheckpoint từ RaceManager / Checkpoint có sẵn.
    /// </summary>
    public class TrackWaypoints : MonoBehaviour
    {
        [Header("Waypoints Configuration")]
        [Tooltip("Chuỗi các điểm Transform liên tiếp dọc theo tim đường đua.")]
        [SerializeField] private List<Transform> waypoints = new List<Transform>();

        [Tooltip("Đường đua khép kín tạo thành vòng lặp (vòng tròn).")]
        [SerializeField] private bool isLoop = true;

        [Tooltip("Tự động sử dụng TrackCheckpoint trong Scene nếu danh sách waypoints đang trống.")]
        [SerializeField] private bool fallbackToCheckpoints = true;

        [Header("Visual Gizmos Debug")]
        [Tooltip("Hiển thị đường đua và các nút trong Scene View.")]
        [SerializeField] private bool showGizmos = true;
        [SerializeField] private Color pathColor = new Color(0.2f, 0.9f, 0.4f, 0.9f);
        [SerializeField] private Color nodeColor = new Color(1.0f, 0.8f, 0.2f, 0.9f);
        [SerializeField] private Color startNodeColor = new Color(0.2f, 0.6f, 1.0f, 1.0f);
        [SerializeField] private float nodeRadius = 0.5f;
        [SerializeField] private bool showDirectionArrows = true;

        public int WaypointCount => waypoints != null ? waypoints.Count : 0;
        public bool IsLoop => isLoop;

        private void Awake()
        {
            InitializeWaypoints();
        }

        private void OnValidate()
        {
            if (waypoints == null || waypoints.Count == 0)
            {
                AutoCollectChildren();
            }
        }

        /// <summary>
        /// Khởi tạo và đồng bộ danh sách Waypoints nếu chưa được gán thủ công.
        /// </summary>
        public void InitializeWaypoints()
        {
            // 1. Nếu đã có waypoints được gán sẵn trong Inspector, loại bỏ phần tử null
            if (waypoints != null && waypoints.Count > 0)
            {
                waypoints.RemoveAll(item => item == null);
                if (waypoints.Count > 0) return;
            }

            // 2. Tự động gom các Transform con làm waypoints
            AutoCollectChildren();
            if (waypoints.Count > 0) return;

            // 3. Fallback: Nếu vẫn chưa có và bật fallbackToCheckpoints, lấy TrackCheckpoint trong Scene
            if (fallbackToCheckpoints)
            {
                SyncFromTrackCheckpoints();
            }
        }

        /// <summary>
        /// Gom toàn bộ Transform con trực tiếp làm danh sách waypoints theo thứ tự.
        /// </summary>
        [ContextMenu("Auto Collect Children As Waypoints")]
        public void AutoCollectChildren()
        {
            if (waypoints == null) waypoints = new List<Transform>();
            waypoints.Clear();

            int childCount = transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                waypoints.Add(transform.GetChild(i));
            }
        }

        /// <summary>
        /// Đồng bộ waypoints từ hệ thống TrackCheckpoint của đường đua.
        /// </summary>
        [ContextMenu("Sync From Scene Checkpoints")]
        public void SyncFromTrackCheckpoints()
        {
            if (waypoints == null) waypoints = new List<Transform>();
            waypoints.Clear();

            TrackCheckpoint[] checkpoints = FindObjectsByType<TrackCheckpoint>();
            if (checkpoints != null && checkpoints.Length > 0)
            {
                System.Array.Sort(checkpoints, (a, b) => a.CheckpointIndex.CompareTo(b.CheckpointIndex));
                for (int i = 0; i < checkpoints.Length; i++)
                {
                    if (checkpoints[i] != null)
                    {
                        waypoints.Add(checkpoints[i].transform);
                    }
                }
            }
        }

        /// <summary>
        /// Lấy Transform waypoint theo chỉ số index.
        /// </summary>
        public Transform GetWaypoint(int index)
        {
            if (waypoints == null || waypoints.Count == 0) return null;
            if (index < 0 || index >= waypoints.Count) return null;
            return waypoints[index];
        }

        /// <summary>
        /// Lấy toạ độ Vector3 thế giới của waypoint theo index.
        /// </summary>
        public Vector3 GetWaypointPosition(int index)
        {
            Transform wp = GetWaypoint(index);
            return wp != null ? wp.position : transform.position;
        }

        /// <summary>
        /// Tính toán index waypoint tiếp theo (xử lý vòng lặp nếu là isLoop).
        /// </summary>
        public int GetNextWaypointIndex(int currentIndex)
        {
            if (waypoints == null || waypoints.Count == 0) return 0;

            int next = currentIndex + 1;
            if (next >= waypoints.Count)
            {
                return isLoop ? 0 : waypoints.Count - 1;
            }
            return next;
        }

        /// <summary>
        /// Tính toán index waypoint phía trước.
        /// </summary>
        public int GetPreviousWaypointIndex(int currentIndex)
        {
            if (waypoints == null || waypoints.Count == 0) return 0;

            int prev = currentIndex - 1;
            if (prev < 0)
            {
                return isLoop ? waypoints.Count - 1 : 0;
            }
            return prev;
        }

        /// <summary>
        /// Tìm chỉ số index của waypoint gần nhất so với vị trí xe hiện tại.
        /// </summary>
        public int GetClosestWaypointIndex(Vector3 position)
        {
            if (waypoints == null || waypoints.Count == 0)
            {
                InitializeWaypoints();
                if (waypoints == null || waypoints.Count == 0) return 0;
            }

            int closestIndex = 0;
            float minDistanceSqr = float.MaxValue;

            for (int i = 0; i < waypoints.Count; i++)
            {
                if (waypoints[i] == null) continue;

                float distSqr = (waypoints[i].position - position).sqrMagnitude;
                if (distSqr < minDistanceSqr)
                {
                    minDistanceSqr = distSqr;
                    closestIndex = i;
                }
            }

            return closestIndex;
        }

        /// <summary>
        /// Tính toán vị trí nhắm tới (Lookahead Target) mượt mà giữa waypoint hiện tại và waypoint kế tiếp.
        /// </summary>
        public Vector3 GetLookaheadPosition(int currentIndex, float lookaheadRatio = 0.25f)
        {
            if (waypoints == null || waypoints.Count == 0) return transform.position;

            Vector3 currentPos = GetWaypointPosition(currentIndex);
            int nextIndex = GetNextWaypointIndex(currentIndex);
            Vector3 nextPos = GetWaypointPosition(nextIndex);

            return Vector3.Lerp(currentPos, nextPos, Mathf.Clamp01(lookaheadRatio));
        }

        #region Scene View Visuals (Gizmos)
        private void OnDrawGizmos()
        {
            if (!showGizmos) return;

            // Nếu đang trong Editor mà chưa có waypoints, thử preview bằng children hoặc checkpoints
            List<Transform> previewList = waypoints;
            if (previewList == null || previewList.Count == 0)
            {
                if (transform.childCount > 0)
                {
                    previewList = new List<Transform>();
                    for (int i = 0; i < transform.childCount; i++) previewList.Add(transform.GetChild(i));
                }
            }

            if (previewList == null || previewList.Count == 0) return;

            for (int i = 0; i < previewList.Count; i++)
            {
                Transform current = previewList[i];
                if (current == null) continue;

                // 1. Vẽ điểm nút waypoint
                Gizmos.color = (i == 0) ? startNodeColor : nodeColor;
                Gizmos.DrawSphere(current.position, nodeRadius);

                // 2. Vẽ đường nối sang điểm tiếp theo
                int nextIndex = i + 1;
                if (nextIndex >= previewList.Count)
                {
                    if (isLoop) nextIndex = 0;
                    else continue;
                }

                Transform next = previewList[nextIndex];
                if (next != null)
                {
                    Gizmos.color = pathColor;
                    Gizmos.DrawLine(current.position, next.position);

                    // 3. Vẽ mũi tên chỉ hướng đi của đường đua
                    if (showDirectionArrows)
                    {
                        DrawArrow(current.position, next.position);
                    }
                }

#if UNITY_EDITOR
                // Nhãn số thứ tự Waypoint trong Scene View
                GUIStyle style = new GUIStyle();
                style.normal.textColor = Color.white;
                style.fontSize = 11;
                style.fontStyle = FontStyle.Bold;
                UnityEditor.Handles.Label(current.position + Vector3.up * (nodeRadius + 0.3f), $"WP {i}", style);
#endif
            }
        }

        private void DrawArrow(Vector3 from, Vector3 to)
        {
            Vector3 midPoint = Vector3.Lerp(from, to, 0.5f);
            Vector3 direction = (to - from).normalized;
            if (direction == Vector3.zero) return;

            Vector3 right = Vector3.Cross(direction, Vector3.forward).normalized * 0.4f;
            Vector3 arrowTip = midPoint + direction * 0.4f;
            Vector3 arrowLeft = midPoint - direction * 0.3f + right;
            Vector3 arrowRight = midPoint - direction * 0.3f - right;

            Gizmos.color = Color.white;
            Gizmos.DrawLine(arrowTip, arrowLeft);
            Gizmos.DrawLine(arrowTip, arrowRight);
            Gizmos.DrawLine(arrowLeft, arrowRight);
        }
        #endregion
    }
}
