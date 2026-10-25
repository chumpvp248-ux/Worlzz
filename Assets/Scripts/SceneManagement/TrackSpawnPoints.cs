using UnityEngine;

namespace Worlzz.SceneManagement
{
    /// <summary>
    /// Đặt trong mỗi Scene đường đua để xác định 8 vị trí xuất phát (Starting Grid).
    /// GameSceneLoader sẽ tự động truy vấn component này để xếp xe cho 8 người chơi.
    /// </summary>
    public class TrackSpawnPoints : MonoBehaviour
    {
        public static TrackSpawnPoints Instance { get; private set; }

        [Header("Starting Grid (8 Slots)")]
        [Tooltip("Kéo thả 8 Transform vị trí xuất phát theo thứ tự từ P1 (Pole position) đến P8.")]
        [SerializeField] private Transform[] spawnPoints = new Transform[8];

        public Transform[] SpawnPoints => spawnPoints;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDrawGizmos()
        {
            if (spawnPoints == null) return;

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                Transform pt = spawnPoints[i];
                if (pt == null) continue;

                // Vẽ ô xuất phát trong Scene View
                Gizmos.color = (i == 0) ? Color.yellow : new Color(0.2f, 0.8f, 1f, 0.7f);
                Gizmos.matrix = pt.localToWorldMatrix;
                Gizmos.DrawWireCube(Vector3.zero, new Vector3(2.5f, 4.5f, 0.1f));

                // Mũi tên hướng xuất phát
                Gizmos.color = Color.green;
                Gizmos.DrawLine(Vector3.zero, Vector3.up * 3f);
                Gizmos.DrawSphere(Vector3.up * 3f, 0.25f);

#if UNITY_EDITOR
                UnityEditor.Handles.color = Color.white;
                UnityEditor.Handles.Label(pt.position + Vector3.up * 2f, $"P{i + 1}");
#endif
            }
        }
    }
}
