using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using Worlzz.Network;

namespace Worlzz.Minimap
{
    /// <summary>
    /// Điều khiển Camera bản đồ thu nhỏ (Minimap 2D):
    /// - Quản lý Camera phụ Orthographic chiếu từ trên cao xuống toàn bộ Map hoặc bám theo xe.
    /// - Tự động tạo và gán RenderTexture lên UI RawImage ở góc màn hình.
    /// - Cho phép chuyển đổi giữa chế độ bao quát toàn bản đồ (Full Track) và theo dõi cục bộ.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public class MinimapController : MonoBehaviour
    {
        public static MinimapController Instance { get; private set; }

        [Header("Minimap Camera Settings")]
        [Tooltip("Bám theo xe của người chơi hay cố định bao quát toàn bộ đường đua.")]
        [SerializeField] private bool followLocalPlayer = true;

        [Tooltip("Độ cao tầm nhìn Orthographic khi bám theo xe.")]
        [SerializeField] private float followOrthoSize = 40f;

        [Tooltip("Độ cao tầm nhìn Orthographic khi bao quát toàn bộ bản đồ.")]
        [SerializeField] private float fullTrackOrthoSize = 85f;

        [Tooltip("Tốc độ bám theo xe (Lerp rate).")]
        [SerializeField] private float followSmoothSpeed = 8f;

        [Tooltip("Cho phép bản đồ thu nhỏ (Minimap) xoay đồng bộ theo góc nhìn Camera / hướng xe.")]
        [SerializeField] private bool rotateWithView = true;

        public bool RotateWithView
        {
            get => rotateWithView;
            set => rotateWithView = value;
        }

        [Header("Render Texture & UI Display")]
        [SerializeField] private RawImage minimapRawImage;
        [SerializeField] private RenderTexture minimapRenderTexture;
        [SerializeField] private int textureResolution = 512;

        private UnityEngine.Camera minimapCam;
        private Transform localCarTransform;
        private float nextFindCarTime = 0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            minimapCam = GetComponent<UnityEngine.Camera>();
            minimapCam.orthographic = true;
            minimapCam.orthographicSize = followLocalPlayer ? followOrthoSize : fullTrackOrthoSize;

            int minimapLayer = LayerMask.NameToLayer("Minimap");
            if (minimapLayer != -1)
            {
                minimapCam.cullingMask |= (1 << minimapLayer);
            }

            SetupRenderTexture();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void SetupRenderTexture()
        {
            // Tự động tạo RenderTexture nếu chưa gán asset thủ công
            if (minimapRenderTexture == null)
            {
                minimapRenderTexture = new RenderTexture(textureResolution, textureResolution, 16, RenderTextureFormat.ARGB32)
                {
                    name = "RT_Minimap_Runtime",
                    filterMode = FilterMode.Bilinear
                };
            }

            minimapCam.targetTexture = minimapRenderTexture;

            if (minimapRawImage == null)
            {
                RawImage[] rawImages = FindObjectsByType<RawImage>();
                for (int i = 0; i < rawImages.Length; i++)
                {
                    if (rawImages[i] != null && rawImages[i].name.ToLower().Contains("minimap"))
                    {
                        minimapRawImage = rawImages[i];
                        break;
                    }
                }
            }

            if (minimapRawImage != null)
            {
                minimapRawImage.texture = minimapRenderTexture;
            }
        }

        private void LateUpdate()
        {
            if (!followLocalPlayer)
            {
                transform.rotation = Quaternion.identity;
                return;
            }

            // 1. Tìm xe của người chơi cục bộ nếu chưa có (chu kỳ 0.25s để tránh cấp phát bộ nhớ rác GC)
            if (localCarTransform == null)
            {
                if (Time.time >= nextFindCarTime)
                {
                    nextFindCarTime = Time.time + 0.25f;
                    FindLocalCar();
                }
            }

            // 2. Di chuyển camera phụ theo vị trí xe
            if (localCarTransform != null)
            {
                Vector3 targetPos = localCarTransform.position;
                targetPos.z = -15f; // Đảm bảo Camera phụ luôn nằm trên toàn bộ sprite và Tilemap
                transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * followSmoothSpeed);
            }

            // 3. Xoay bản đồ Minimap đồng bộ theo góc nhìn của Camera chính (hoặc hướng mũi xe)
            SyncRotationWithView();
        }

        public void SyncRotationWithView()
        {
            if (!followLocalPlayer || !rotateWithView)
            {
                transform.rotation = Quaternion.identity;
                return;
            }

            if (Worlzz.Camera.SmoothFollowCamera2D.Instance != null)
            {
                transform.rotation = Worlzz.Camera.SmoothFollowCamera2D.Instance.transform.rotation;
            }
            else if (UnityEngine.Camera.main != null && UnityEngine.Camera.main != minimapCam)
            {
                transform.rotation = UnityEngine.Camera.main.transform.rotation;
            }
            else if (localCarTransform != null)
            {
                transform.rotation = Quaternion.Euler(0f, 0f, localCarTransform.eulerAngles.z);
            }
        }

        public void FindLocalCar()
        {
            if (localCarTransform != null) return;
            var foundCar = Worlzz.Car.TopDownCarController.FindLocalPlayerCar();
            if (foundCar != null)
            {
                localCarTransform = foundCar.transform;
                Vector3 initPos = localCarTransform.position;
                initPos.z = -15f;
                transform.position = initPos;
            }
        }

        /// <summary>
        /// Cho phép người chơi nhấn phím M để chuyển đổi giữa bám theo xe và xem toàn bản đồ.
        /// </summary>
        public void ToggleViewMode()
        {
            followLocalPlayer = !followLocalPlayer;
            minimapCam.orthographicSize = followLocalPlayer ? followOrthoSize : fullTrackOrthoSize;
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.mKey.wasPressedThisFrame)
            {
                ToggleViewMode();
            }
#else
            if (Input.GetKeyDown(KeyCode.M))
            {
                ToggleViewMode();
            }
#endif
        }

        private GUIStyle cachedMinimapBadgeStyle;

        private void OnGUI()
        {
            if (minimapRawImage != null || minimapRenderTexture == null) return;

            // Hiển thị radar bản đồ thu nhỏ bo góc hiện đại ở góc dưới bên phải màn hình
            float size = 192f;
            float margin = 20f;
            float mapX = Screen.width - size - margin;
            float mapY = Screen.height - size - margin;

            Color oldCol = GUI.color;
            Color borderColor = new Color(0.12f, 0.86f, 1f, 0.88f);

            // Khung kính bo góc dưới nền + RenderTexture bản đồ
            Rect outerRect = new Rect(mapX - 4f, mapY - 4f, size + 8f, size + 8f);
            Worlzz.UI.ModernUITheme.DrawGlassCardGUI(outerRect, new Color(0.04f, 0.06f, 0.12f, 0.95f), borderColor, 14f, 2.0f, null);

            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(mapX, mapY, size, size), minimapRenderTexture, ScaleMode.StretchToFill);

            // Viền bo góc đè lên mép RenderTexture để giữ góc bo sắc nét
            GUI.DrawTexture(outerRect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, borderColor, 2.2f, 14f);

            // Header Pill Badge: BẢN ĐỒ [M]
            if (cachedMinimapBadgeStyle == null)
            {
                cachedMinimapBadgeStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 10,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }

            Rect badgeRect = new Rect(mapX + 6f, mapY + 6f, 102f, 22f);
            Worlzz.UI.ModernUITheme.DrawPillBadgeGUI(
                badgeRect,
                "BẢN ĐỒ [M]",
                cachedMinimapBadgeStyle,
                new Color(0.05f, 0.08f, 0.15f, 0.90f),
                new Color(0.12f, 0.86f, 1f, 0.65f),
                new Color(1f, 0.88f, 0.25f, 1f));

            GUI.color = oldCol;
        }
    }
}
