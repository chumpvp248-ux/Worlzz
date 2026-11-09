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

            // TH1: Tìm trong mạng Netcode
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                ulong localId = NetworkManager.Singleton.LocalClientId;
                NetworkCarController[] cars = FindObjectsByType<NetworkCarController>(FindObjectsSortMode.None);
                for (int i = 0; i < cars.Length; i++)
                {
                    NetworkCarController carNet = cars[i];
                    if (carNet == null) continue;

                    if (!carNet.IsOwner && carNet.OwnerClientId != localId) continue;
                    if (carNet.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;

                    localCarTransform = carNet.transform;
                    Vector3 initPos = localCarTransform.position;
                    initPos.z = -15f;
                    transform.position = initPos;
                    return;
                }
            }

            // TH2: Fallback khi test offline
            Worlzz.Car.TopDownCarController[] offlineCars = FindObjectsByType<Worlzz.Car.TopDownCarController>(FindObjectsSortMode.None);
            for (int i = 0; i < offlineCars.Length; i++)
            {
                Worlzz.Car.TopDownCarController offlineCar = offlineCars[i];
                if (offlineCar == null) continue;
                if (offlineCar.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;

                if (offlineCar.TryGetComponent<Unity.Netcode.NetworkObject>(out var netObj) && netObj.IsSpawned)
                {
                    if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !netObj.IsOwner) continue;
                }

                localCarTransform = offlineCar.transform;
                Vector3 initPos = localCarTransform.position;
                initPos.z = -15f;
                transform.position = initPos;
                return;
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

        private void OnGUI()
        {
            if (minimapRawImage != null || minimapRenderTexture == null) return;

            // Hiển thị radar bản đồ thu nhỏ ở góc dưới bên phải màn hình (tránh đè lên HUD xếp hạng góc trên)
            float size = 190f;
            float margin = 20f;
            float mapX = Screen.width - size - margin;
            float mapY = Screen.height - size - margin;

            Color oldCol = GUI.color;

            // Viền ngoài neon Cyan phong cách Mario Kart Arcade
            Color borderColor = new Color(0.1f, 0.85f, 1f, 0.92f);
            GUI.color = borderColor;
            GUI.DrawTexture(new Rect(mapX - 3, mapY - 3, size + 6, size + 6), Texture2D.whiteTexture);

            // Nền đen mờ dưới bản đồ
            GUI.color = new Color(0.04f, 0.06f, 0.12f, 0.95f);
            GUI.DrawTexture(new Rect(mapX, mapY, size, size), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // RenderTexture bản đồ
            GUI.DrawTexture(new Rect(mapX, mapY, size, size), minimapRenderTexture, ScaleMode.StretchToFill);

            // Header badge: BẢN ĐỒ [M]
            float badgeW = 105f;
            float badgeH = 20f;
            GUI.color = new Color(0.06f, 0.08f, 0.14f, 0.88f);
            GUI.DrawTexture(new Rect(mapX + 4, mapY + 4, badgeW, badgeH), Texture2D.whiteTexture);
            GUI.color = borderColor;
            GUI.DrawTexture(new Rect(mapX + 4, mapY + 4, badgeW, 2), Texture2D.whiteTexture);

            GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.color = Color.black;
            GUI.Label(new Rect(mapX + 5, mapY + 5, badgeW, badgeH), "BẢN ĐỒ [M]", labelStyle);
            GUI.color = new Color(1f, 0.9f, 0.2f, 1f);
            GUI.Label(new Rect(mapX + 4, mapY + 4, badgeW, badgeH), "BẢN ĐỒ [M]", labelStyle);

            GUI.color = oldCol;
        }
    }
}
