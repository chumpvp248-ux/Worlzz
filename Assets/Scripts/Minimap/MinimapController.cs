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

        [Header("Render Texture & UI Display")]
        [SerializeField] private RawImage minimapRawImage;
        [SerializeField] private RenderTexture minimapRenderTexture;
        [SerializeField] private int textureResolution = 512;

        private UnityEngine.Camera minimapCam;
        private Transform localCarTransform;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            minimapCam = GetComponent<UnityEngine.Camera>();
            minimapCam.orthographic = true;
            minimapCam.orthographicSize = followLocalPlayer ? followOrthoSize : fullTrackOrthoSize;

            SetupRenderTexture();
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
            if (!followLocalPlayer) return;

            // 1. Tìm xe của người chơi cục bộ nếu chưa có
            if (localCarTransform == null)
            {
                FindLocalCar();
                return;
            }

            // 2. Di chuyển camera phụ theo vị trí xe
            Vector3 targetPos = localCarTransform.position;
            targetPos.z = -15f; // Đảm bảo Camera phụ luôn nằm trên toàn bộ sprite và Tilemap

            transform.position = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * followSmoothSpeed);
        }

        private void FindLocalCar()
        {
            NetworkCarController[] cars = FindObjectsByType<NetworkCarController>();
            for (int i = 0; i < cars.Length; i++)
            {
                NetworkCarController carNet = cars[i];
                if (carNet != null && carNet.IsSpawned && carNet.IsOwner)
                {
                    // Bỏ qua xe Bot
                    if (carNet.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;
                    if (carNet.TryGetComponent<Worlzz.Car.CarInputHandler>(out var input) && !input.enabled) continue;

                    localCarTransform = carNet.transform;
                    Vector3 initPos = localCarTransform.position;
                    initPos.z = -15f;
                    transform.position = initPos;
                    return;
                }
            }

            // Fallback khi test offline
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                Worlzz.Car.TopDownCarController[] offlineCars = FindObjectsByType<Worlzz.Car.TopDownCarController>();
                for (int i = 0; i < offlineCars.Length; i++)
                {
                    Worlzz.Car.TopDownCarController offlineCar = offlineCars[i];
                    if (offlineCar.TryGetComponent<Worlzz.AI.CarAIController>(out var ai) && ai.enabled) continue;
                    if (offlineCar.TryGetComponent<Worlzz.Car.CarInputHandler>(out var input) && !input.enabled) continue;

                    localCarTransform = offlineCar.transform;
                    Vector3 initPos = localCarTransform.position;
                    initPos.z = -15f;
                    transform.position = initPos;
                    return;
                }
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
            Rect bgRect = new Rect(Screen.width - size - margin - 3, Screen.height - size - margin - 3, size + 6, size + 6);
            Rect mapRect = new Rect(Screen.width - size - margin, Screen.height - size - margin, size, size);

            GUI.color = new Color(0.1f, 0.8f, 1f, 0.85f);
            GUI.Box(bgRect, string.Empty);
            GUI.color = Color.white;

            GUI.DrawTexture(mapRect, minimapRenderTexture, ScaleMode.StretchToFill);

            GUI.color = Color.yellow;
            GUI.Label(new Rect(mapRect.x + 6, mapRect.y + 4, 150, 22), "<b>MINIMAP [M]</b>");
            GUI.color = Color.white;
        }
    }
}
