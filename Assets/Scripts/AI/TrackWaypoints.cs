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
        public static TrackWaypoints Instance { get; private set; }

        [Header("Precomputed Track Arc Length Metrics")]
        private float[] segmentLengths;
        private float[] cumulativeDistances;
        private float totalTrackLength = 0f;
        private bool isTrackMetricsReady = false;

        public float TotalTrackLength
        {
            get
            {
                if (!isTrackMetricsReady || totalTrackLength <= 0.01f) PrecomputeTrackMetrics();
                return totalTrackLength;
            }
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            InitializeWaypoints();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
                if (waypoints.Count > 0)
                {
                    PrecomputeTrackMetrics();
                    return;
                }
            }

            // 2. Tự động gom các Transform con làm waypoints
            AutoCollectChildren();
            if (waypoints.Count > 0)
            {
                PrecomputeTrackMetrics();
                return;
            }

            // 3. Fallback: Nếu vẫn chưa có và bật fallbackToCheckpoints, lấy TrackCheckpoint trong Scene
            if (fallbackToCheckpoints)
            {
                SyncFromTrackCheckpoints();
                PrecomputeTrackMetrics();
            }
        }

        /// <summary>
        /// Tiền tính toán trước toàn bộ độ dài từng phân đoạn (segment) và khoảng cách tích luỹ (arc length)
        /// dọc theo tim đường đua để phục vụ thuật toán tính thứ hạng chính xác tuyệt đối.
        /// </summary>
        public void PrecomputeTrackMetrics()
        {
            if (waypoints == null || waypoints.Count < 2) return;

            int count = waypoints.Count;
            segmentLengths = new float[count];
            cumulativeDistances = new float[count];
            float accum = 0f;

            for (int i = 0; i < count; i++)
            {
                cumulativeDistances[i] = accum;
                int nextIdx = (i + 1) % count;
                if (!isLoop && i == count - 1)
                {
                    segmentLengths[i] = 0f;
                    break;
                }

                Transform curr = waypoints[i];
                Transform next = waypoints[nextIdx];
                float len = (curr != null && next != null) ? Vector2.Distance(curr.position, next.position) : 0f;
                segmentLengths[i] = len;
                accum += len;
            }

            totalTrackLength = accum;
            isTrackMetricsReady = true;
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

        /// <summary>
        /// Chiếu một toạ độ bất kỳ lên tim đường đua (đoạn nối giữa 2 waypoints gần nhất)
        /// và trả về toạ độ trên mặt đường cùng hướng tiếp tuyến xuôi chiều (forward direction).
        /// </summary>
        public bool GetNearestPointOnTrack(Vector3 queryPos, out Vector3 nearestPoint, out Vector3 forwardDirection)
        {
            if (waypoints == null || waypoints.Count < 2)
            {
                InitializeWaypoints();
                if (waypoints == null || waypoints.Count < 2)
                {
                    nearestPoint = queryPos;
                    forwardDirection = Vector3.up;
                    return false;
                }
            }

            float minDistanceSqr = float.MaxValue;
            Vector3 bestPoint = queryPos;
            Vector3 bestDirection = Vector3.up;

            int count = waypoints.Count;
            for (int i = 0; i < count; i++)
            {
                Transform current = waypoints[i];
                int nextIndex = (i + 1) % count;
                if (!isLoop && i == count - 1) break;

                Transform next = waypoints[nextIndex];
                if (current == null || next == null) continue;

                Vector3 a = current.position;
                Vector3 b = next.position;
                Vector3 ab = b - a;
                float abSqrMag = ab.sqrMagnitude;
                if (abSqrMag < 0.0001f) continue;

                float t = Mathf.Clamp01(Vector3.Dot(queryPos - a, ab) / abSqrMag);
                Vector3 projected = a + t * ab;
                float distSqr = (queryPos - projected).sqrMagnitude;

                if (distSqr < minDistanceSqr)
                {
                    minDistanceSqr = distSqr;
                    bestPoint = projected;
                    bestDirection = ab.normalized;
                }
            }

            nearestPoint = new Vector3(bestPoint.x, bestPoint.y, 0f);
            forwardDirection = bestDirection != Vector3.zero ? bestDirection : Vector3.up;
            return true;
        }

        /// <summary>
        /// Chiếu toạ độ xe lên đường cong Catmull-Rom mượt của mặt đường nhựa thực tế
        /// để tính chính xác khoảng cách từ xe tới tim mặt đường (phục vụ phát hiện lệch khỏi đường đua).
        /// </summary>
        public bool GetNearestPointOnSmoothRoad(Vector3 queryPos, out Vector3 nearestRoadPoint, out Vector3 forwardDirection, out float distanceFromRoadCenter)
        {
            if (waypoints == null || waypoints.Count < 2)
            {
                InitializeWaypoints();
                if (waypoints == null || waypoints.Count < 2)
                {
                    nearestRoadPoint = queryPos;
                    forwardDirection = Vector3.up;
                    distanceFromRoadCenter = 0f;
                    return false;
                }
            }

            int count = waypoints.Count;
            bool hasChord = GetNearestPointOnTrack(queryPos, out Vector3 chordPt, out Vector3 chordDir);
            float chordDist = hasChord ? Vector2.Distance(queryPos, chordPt) : float.MaxValue;

            if (count < 8 || !isLoop)
            {
                nearestRoadPoint = chordPt;
                forwardDirection = chordDir;
                distanceFromRoadCenter = hasChord ? chordDist : 0f;
                return hasChord;
            }

            const int subdivisions = 4;
            float minDistSqr = chordDist * chordDist;
            Vector3 bestPt = chordPt;
            Vector3 bestDir = chordDir;

            for (int i = 0; i < count; i++)
            {
                Transform t0 = waypoints[(i - 1 + count) % count];
                Transform t1 = waypoints[i];
                Transform t2 = waypoints[(i + 1) % count];
                Transform t3 = waypoints[(i + 2) % count];
                if (t0 == null || t1 == null || t2 == null || t3 == null) continue;

                Vector3 p0 = t0.position;
                Vector3 p1 = t1.position;
                Vector3 p2 = t2.position;
                Vector3 p3 = t3.position;

                Vector3 prevSplinePt = p1;
                for (int s = 1; s <= subdivisions; s++)
                {
                    float u = (float)s / subdivisions;
                    Vector3 curSplinePt = EvaluateCatmullRom(p0, p1, p2, p3, u);

                    Vector3 ab = curSplinePt - prevSplinePt;
                    float abSqr = ab.sqrMagnitude;
                    if (abSqr > 0.0001f)
                    {
                        float projT = Mathf.Clamp01(Vector3.Dot(queryPos - prevSplinePt, ab) / abSqr);
                        Vector3 projPt = prevSplinePt + projT * ab;
                        float dSqr = ((Vector2)queryPos - (Vector2)projPt).sqrMagnitude;
                        if (dSqr < minDistSqr)
                        {
                            minDistSqr = dSqr;
                            bestPt = projPt;
                            bestDir = ab.normalized;
                        }
                    }
                    prevSplinePt = curSplinePt;
                }
            }

            nearestRoadPoint = new Vector3(bestPt.x, bestPt.y, 0f);
            forwardDirection = bestDir != Vector3.zero ? bestDir : Vector3.up;
            distanceFromRoadCenter = Mathf.Sqrt(minDistSqr);
            return true;
        }

        private static Vector3 EvaluateCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }

        /// <summary>
        /// Tính toán khoảng cách tích luỹ dọc theo tim đường đua (mét từ vạch xuất phát)
        /// cho một toạ độ bất kỳ, có xét đến trạng thái vạch xuất phát / Checkpoint.
        /// </summary>
        public bool GetTrackProgress(Vector3 queryPos, int lastCheckpointIndex, out float trackDistance, out float lateralOffset, out Vector3 forwardDirection)
        {
            if (!isTrackMetricsReady || totalTrackLength <= 0.01f)
            {
                PrecomputeTrackMetrics();
                if (!isTrackMetricsReady || totalTrackLength <= 0.01f)
                {
                    trackDistance = 0f;
                    lateralOffset = 0f;
                    forwardDirection = Vector3.up;
                    return false;
                }
            }

            int count = waypoints.Count;

            // 1. Trường hợp xe trên lưới xuất phát trước khi vượt qua vạch đích vòng 1
            if (lastCheckpointIndex == -1)
            {
                Vector3 p0 = waypoints[0].position;
                Vector3 p1 = waypoints[Mathf.Min(1, count - 1)].position;
                Vector3 startForward = (p1 - p0).normalized;
                if (startForward == Vector3.zero) startForward = Vector3.up;

                Vector3 toCar = queryPos - p0;
                float projDist = Vector3.Dot(toCar, startForward);

                // Chiếu lên lưới xuất phát: xe đứng sau vạch đích -> projDist <= 0
                trackDistance = projDist; // vd: -4.5m
                Vector3 lateralVec = toCar - (projDist * startForward);
                lateralOffset = lateralVec.magnitude;
                forwardDirection = startForward;
                return true;
            }

            // 2. Trường hợp xe đang đua trên đường:
            // Tìm đoạn đường (segment) gần xe nhất trên tim đường
            float minDistanceSqr = float.MaxValue;
            Vector3 bestPoint = queryPos;
            Vector3 bestDirection = Vector3.up;
            int bestSegment = 0;
            float bestT = 0f;

            for (int i = 0; i < count; i++)
            {
                Transform current = waypoints[i];
                int nextIndex = (i + 1) % count;
                if (!isLoop && i == count - 1) break;

                Transform next = waypoints[nextIndex];
                if (current == null || next == null) continue;

                Vector3 a = current.position;
                Vector3 b = next.position;
                Vector3 ab = b - a;
                float abSqrMag = ab.sqrMagnitude;
                if (abSqrMag < 0.0001f) continue;

                float t = Mathf.Clamp01(Vector3.Dot(queryPos - a, ab) / abSqrMag);
                Vector3 projected = a + t * ab;
                float distSqr = (queryPos - projected).sqrMagnitude;

                if (distSqr < minDistanceSqr)
                {
                    minDistanceSqr = distSqr;
                    bestPoint = projected;
                    bestDirection = ab.normalized;
                    bestSegment = i;
                    bestT = t;
                }
            }

            // Tính quãng đường chạy được từ vạch xuất phát dọc theo tim đường
            float s = cumulativeDistances[bestSegment] + (bestT * segmentLengths[bestSegment]);
            trackDistance = Mathf.Clamp(s, 0f, totalTrackLength);
            lateralOffset = Mathf.Sqrt(minDistanceSqr);
            forwardDirection = bestDirection != Vector3.zero ? bestDirection : Vector3.up;
            return true;
        }

        /// <summary>
        /// Tính toán tổng điểm tiến độ cuộc đua liên tục (Continuous Total Progress):
        /// - Khi trên lưới xuất phát (Lap 1, CP -1): Trả về khoảng cách âm (càng gần vạch xuất phát càng lớn, -2m > -10m).
        /// - Khi đang đua: (CurrentLap - 1) * TotalTrackLength + DistanceAlongTrack.
        /// - Đảm bảo liên tục 100% không bị sụt điểm khi cán qua vạch xuất phát hoặc khi sang vòng mới.
        /// </summary>
        public float GetTotalProgress(int currentLap, int lastCheckpointIndex, Vector3 carPosition)
        {
            if (!isTrackMetricsReady || totalTrackLength <= 0.01f)
            {
                PrecomputeTrackMetrics();
                if (!isTrackMetricsReady || totalTrackLength <= 0.01f) return 0f;
            }

            // Xe trên lưới xuất phát trước khi bắt đầu vòng 1
            if (currentLap <= 1 && lastCheckpointIndex == -1)
            {
                if (GetTrackProgress(carPosition, -1, out float gridDist, out _, out _))
                {
                    return gridDist; // Khoảng cách âm, vd: -3.5m
                }
                return -10f;
            }

            // Xe đang chạy trên đường đua
            if (GetTrackProgress(carPosition, lastCheckpointIndex, out float trackDist, out _, out _))
            {
                int lapZeroBased = Mathf.Max(0, currentLap - 1);
                return (lapZeroBased * totalTrackLength) + trackDist;
            }

            return 0f;
        }

        /// <summary>
        /// Tìm đường hoặc Waypoints trong Scene để chiếu điểm chết lên tim đường gần nhất,
        /// trả về vị trí chuẩn và góc xoay hướng thẳng theo chiều đường đua.
        /// </summary>
        public static bool GetNearestTrackPose(Vector3 queryPos, out Vector3 trackPos, out Quaternion trackRotation)
        {
            TrackWaypoints tw = Instance;
            if (tw == null)
            {
                tw = Object.FindAnyObjectByType<TrackWaypoints>();
            }

            if (tw != null && tw.WaypointCount >= 2)
            {
                if (tw.GetNearestPointOnTrack(queryPos, out trackPos, out Vector3 fwd))
                {
                    float angle = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg - 90f;
                    trackRotation = Quaternion.Euler(0f, 0f, angle);
                    return true;
                }
            }

            // Fallback: Tìm TrackCheckpoint nếu chưa có TrackWaypoints
            TrackCheckpoint[] cps = Object.FindObjectsByType<TrackCheckpoint>(FindObjectsInactive.Exclude);
            if (cps != null && cps.Length >= 2)
            {
                System.Array.Sort(cps, (a, b) => a.CheckpointIndex.CompareTo(b.CheckpointIndex));
                float minDistanceSqr = float.MaxValue;
                Vector3 bestPoint = queryPos;
                Vector3 bestDirection = Vector3.up;

                int count = cps.Length;
                for (int i = 0; i < count; i++)
                {
                    if (cps[i] == null) continue;
                    int nextIdx = (i + 1) % count;
                    if (cps[nextIdx] == null) continue;

                    Vector3 a = cps[i].transform.position;
                    Vector3 b = cps[nextIdx].transform.position;
                    Vector3 ab = b - a;
                    float abSqrMag = ab.sqrMagnitude;
                    if (abSqrMag < 0.0001f) continue;

                    float t = Mathf.Clamp01(Vector3.Dot(queryPos - a, ab) / abSqrMag);
                    Vector3 projected = a + t * ab;
                    float distSqr = (queryPos - projected).sqrMagnitude;

                    if (distSqr < minDistanceSqr)
                    {
                        minDistanceSqr = distSqr;
                        bestPoint = projected;
                        bestDirection = ab.normalized;
                    }
                }

                trackPos = new Vector3(bestPoint.x, bestPoint.y, 0f);
                float angle = Mathf.Atan2(bestDirection.y, bestDirection.x) * Mathf.Rad2Deg - 90f;
                trackRotation = Quaternion.Euler(0f, 0f, angle);
                return true;
            }

            trackPos = queryPos;
            trackRotation = Quaternion.identity;
            return false;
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
