using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using Worlzz.Race;

namespace Worlzz.SceneManagement
{
    /// <summary>
    /// Quản lý luồng tải Scene đồng bộ trong Netcode for GameObjects (NGO):
    /// - Server kích hoạt LoadScene qua NetworkSceneManager cho cả 8 Client.
    /// - Lắng nghe OnSceneEvent để đợi toàn bộ 8 máy tải xong hoàn toàn.
    /// - Khi tất cả máy sẵn sàng: Tự động Spawn 8 xe vào vạch xuất phát và kích hoạt đếm ngược 3-2-1.
    /// </summary>
    public class GameSceneLoader : MonoBehaviour
    {
        public static GameSceneLoader Instance { get; private set; }

        [Header("Car Prefab")]
        [Tooltip("Prefab của xe đua (phải có NetworkObject và nằm trong NetworkPrefabs List của NetworkManager).")]
        [SerializeField] private GameObject carPrefab;

        [Header("AI Bots Fill")]
        [Tooltip("Tự động sinh xe AI Bot để lấp đầy các vị trí còn trống tới 8 người.")]
        [SerializeField] private bool fillEmptySlotsWithBots = true;
        [SerializeField] private int maxRacers = 8;

        public bool FillEmptySlotsWithBots { get => fillEmptySlotsWithBots; set => fillEmptySlotsWithBots = value; }
        public GameObject CarPrefab { get => carPrefab; set => carPrefab = value; }

        [Header("Scene Names")]
        public const string SCENE_MAIN_MENU = "MainMenu_Scene";
        public const string SCENE_CITY_CIRCUIT = "Track01_CityCircuit";
        public const string SCENE_INDUSTRIAL = "Track02_Industrial";
        public const string SCENE_GRAND_PRIX = "Track03_GrandPrix";

        [Header("State")]
        public bool isLoadingScene = false;
        public int loadedClientsCount = 0;

        [Header("Debug IMGUI")]
        [SerializeField] private bool showDebugLoadingGUI = false;

        private string currentLoadedSceneName = SCENE_MAIN_MENU;
        private readonly HashSet<ulong> clientsCompletedLoading = new HashSet<ulong>();

        public string CurrentLoadedScene => currentLoadedSceneName;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleLocalSceneLoaded;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleLocalSceneLoaded;
        }

        private void HandleLocalSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == SCENE_CITY_CIRCUIT || scene.name == SCENE_INDUSTRIAL || scene.name == SCENE_GRAND_PRIX)
            {
                currentLoadedSceneName = scene.name;
                isLoadingScene = false;
                Time.timeScale = 1.0f;
                if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
                {
                    StartCoroutine(SetupRaceAfterAllLoaded());
                }
            }
        }

        private void Start()
        {
            SubscribeToSceneManager();
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnSceneEvent -= HandleSceneEvent;
            }
        }

        private void SubscribeToSceneManager()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnSceneEvent -= HandleSceneEvent;
                NetworkManager.Singleton.SceneManager.OnSceneEvent += HandleSceneEvent;
            }
        }

        /// <summary>
        /// Server kích hoạt chuyển sang bản đồ đua (City Circuit hoặc Industrial).
        /// Hỗ trợ cả chế độ NGO Multiplayer và Offline/Direct Singleplayer.
        /// </summary>
        /// <param name="sceneName">Tên Scene cần load</param>
        public void LoadRaceTrack(string sceneName)
        {
            StartCoroutine(LoadRaceTrackRoutine(sceneName));
        }

        private IEnumerator LoadRaceTrackRoutine(string sceneName)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                // Chờ tối đa 2.5 giây cho Server/Host sẵn sàng
                float timeout = 2.5f;
                while (!(NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsHost) && timeout > 0f)
                {
                    yield return new WaitForSeconds(0.1f);
                    timeout -= 0.1f;
                }
            }

            bool hasNet = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening);
            bool isServer = (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsServer || NetworkManager.Singleton.IsHost));

            // Nếu chạy Offline hoặc Singleplayer chưa bật NGO
            if (!hasNet)
            {
                Debug.Log($"[GameSceneLoader] Chạy chế độ Offline/Direct, nạp Scene [{sceneName}] qua UnityEngine.SceneManagement.");
                currentLoadedSceneName = sceneName;
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
                yield break;
            }

            if (!isServer)
            {
                Debug.LogWarning("[GameSceneLoader] Server chưa sẵn sàng, nạp trực tiếp qua SceneManager.");
                currentLoadedSceneName = sceneName;
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
                yield break;
            }

            if (NetworkManager.Singleton.SceneManager == null)
            {
                Debug.LogWarning("[GameSceneLoader] NetworkSceneManager chưa được kích hoạt trong NetworkManager! Fallback về SceneManager.");
                currentLoadedSceneName = sceneName;
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
                yield break;
            }

            SubscribeToSceneManager();

            currentLoadedSceneName = sceneName;
            isLoadingScene = true;
            loadedClientsCount = 0;
            clientsCompletedLoading.Clear();

            Debug.Log($"[GameSceneLoader] Server đang đồng bộ tải Scene [{sceneName}] cho tất cả người chơi...");

            // Kích hoạt đồng bộ tải Scene trong NGO ở chế độ Single
            SceneEventProgressStatus status = NetworkManager.Singleton.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);

            if (status != SceneEventProgressStatus.Started)
            {
                Debug.LogError($"[GameSceneLoader] Lỗi kích hoạt tải cảnh ({status}), fallback nạp trực tiếp qua SceneManager.");
                isLoadingScene = false;
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            }
        }

        /// <summary>
        /// Lắng nghe các giai đoạn tải Scene của toàn bộ các Client qua OnSceneEvent.
        /// </summary>
        private void HandleSceneEvent(SceneEvent sceneEvent)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;

            switch (sceneEvent.SceneEventType)
            {
                // Khi một Client bất kỳ tải xong Scene trên máy của họ
                case SceneEventType.LoadComplete:
                    ulong completedClientId = sceneEvent.ClientId;
                    clientsCompletedLoading.Add(completedClientId);
                    loadedClientsCount = clientsCompletedLoading.Count;
                    Debug.Log($"[GameSceneLoader] Client [{completedClientId}] đã tải xong cảnh [{sceneEvent.SceneName}] ({loadedClientsCount}/{NetworkManager.Singleton.ConnectedClientsIds.Count}).");
                    break;

                // Khi TẤT CẢ các Client trong phòng đều đã tải xong hoàn toàn
                case SceneEventType.LoadEventCompleted:
                    Debug.Log($"[GameSceneLoader] TẤT CẢ ({sceneEvent.ClientsThatCompleted.Count}) người chơi đã tải xong Scene [{sceneEvent.SceneName}]!");
                    isLoadingScene = false;

                    // Chỉ spawn xe nếu đang tải vào Scene bản đồ đua
                    if (sceneEvent.SceneName == SCENE_CITY_CIRCUIT || sceneEvent.SceneName == SCENE_INDUSTRIAL || sceneEvent.SceneName == SCENE_GRAND_PRIX)
                    {
                        StartCoroutine(SetupRaceAfterAllLoaded());
                    }
                    break;
            }
        }

        /// <summary>
        /// Tiến hành Spawn 8 xe tại 8 vị trí xuất phát và kích hoạt đếm ngược 3-2-1.
        /// </summary>
        private IEnumerator SetupRaceAfterAllLoaded()
        {
            // Chờ 1 frame để các GameObject trong Scene mới khởi tạo hoàn toàn
            yield return null;

            if (carPrefab == null)
            {
                Debug.LogError("[GameSceneLoader] Chưa gán carPrefab trong GameSceneLoader!");
                yield break;
            }

            // Tìm điểm xuất phát trong Scene mới tải
            Transform[] spawnPoints = null;
            if (TrackSpawnPoints.Instance != null)
            {
                spawnPoints = TrackSpawnPoints.Instance.SpawnPoints;
            }

            int index = 0;
            bool isNetListening = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening);

            if (isNetListening)
            {
                foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
                {
                    Vector3 spawnPos = Vector3.zero;
                    Quaternion spawnRot = Quaternion.identity;

                    // Lấy vị trí từ TrackSpawnPoints nếu có
                    if (spawnPoints != null && spawnPoints.Length > 0 && index < spawnPoints.Length)
                    {
                        Transform pt = spawnPoints[index];
                        if (pt != null)
                        {
                            spawnPos = pt.position;
                            spawnRot = pt.rotation;
                        }
                    }
                    else
                    {
                        // Fallback tính toán vị trí lưới xuất phát F1
                        int col = index % 2;
                        int row = index / 2;
                        spawnPos = new Vector3((col == 0 ? -2.2f : 2.2f), -(row * 4.5f) - (col * 2.0f), 0f);
                        spawnRot = Quaternion.identity;
                    }

                    // Sinh xe trên Server và cấp quyền sở hữu
                    GameObject carInstance = Instantiate(carPrefab, spawnPos, spawnRot);
                    NetworkObject netObj = carInstance.GetComponent<NetworkObject>();

                    if (netObj != null)
                    {
                        netObj.SpawnAsPlayerObject(clientId, true);
                        Debug.Log($"[GameSceneLoader] Đã spawn xe cho Client [{clientId}] tại ô #{index + 1} ({spawnPos}).");
                    }

                    if (carInstance.TryGetComponent<Worlzz.Network.CarHealthAndCombat>(out var humanHealth))
                    {
                        humanHealth.SetAssignedRacerId(clientId);
                    }

                    if (carInstance.TryGetComponent<Worlzz.Car.CarVisuals>(out var visuals))
                    {
                        int chosenVariant = (Worlzz.Network.LobbyManager.Instance != null)
                            ? Worlzz.Network.LobbyManager.Instance.GetPlayerCarVariant(clientId)
                            : (int)clientId % 9;
                        visuals.SetVariant(chosenVariant);
                    }

                    index++;
                }
            }
            else
            {
                // Chế độ Offline / Solo
                Vector3 spawnPos = (spawnPoints != null && spawnPoints.Length > 0 && spawnPoints[0] != null) ? spawnPoints[0].position : Vector3.zero;
                Quaternion spawnRot = (spawnPoints != null && spawnPoints.Length > 0 && spawnPoints[0] != null) ? spawnPoints[0].rotation : Quaternion.identity;
                GameObject carInstance = Instantiate(carPrefab, spawnPos, spawnRot);
                carInstance.name = "Player_Car";
                if (carInstance.TryGetComponent<Worlzz.Network.CarHealthAndCombat>(out var soloHealth))
                {
                    soloHealth.SetAssignedRacerId(0UL);
                }
                if (carInstance.TryGetComponent<Worlzz.Car.CarVisuals>(out var pVisuals))
                {
                    pVisuals.SetVariant(PlayerPrefs.GetInt("SelectedCarVariant", 0));
                }
                index = 1;
            }

            // Sinh thêm AI Bots nếu bật chế độ lấp đầy chỗ trống
            bool shouldFillBots = fillEmptySlotsWithBots;
            if (Worlzz.Network.LobbyManager.Instance != null)
            {
                shouldFillBots = Worlzz.Network.LobbyManager.Instance.fillEmptyWithBots;
            }

            if (shouldFillBots)
            {
                int botNumber = 1;
                while (index < maxRacers)
                {
                    Vector3 spawnPos = Vector3.zero;
                    Quaternion spawnRot = Quaternion.identity;

                    if (spawnPoints != null && spawnPoints.Length > 0 && index < spawnPoints.Length)
                    {
                        Transform pt = spawnPoints[index];
                        if (pt != null)
                        {
                            spawnPos = pt.position;
                            spawnRot = pt.rotation;
                        }
                    }
                    else
                    {
                        int col = index % 2;
                        int row = index / 2;
                        spawnPos = new Vector3((col == 0 ? -2.2f : 2.2f), -(row * 4.5f) - (col * 2.0f), 0f);
                        spawnRot = Quaternion.identity;
                    }

                    GameObject botInstance = Instantiate(carPrefab, spawnPos, spawnRot);
                    botInstance.name = $"Car_Bot_{botNumber}";

                    // Tắt input handler trên bot
                    if (botInstance.TryGetComponent<Worlzz.Car.CarInputHandler>(out var inputHandler))
                    {
                        inputHandler.enabled = false;
                    }

                    // Đảm bảo có CarAIController
                    if (!botInstance.TryGetComponent<Worlzz.AI.CarAIController>(out var aiController))
                    {
                        aiController = botInstance.AddComponent<Worlzz.AI.CarAIController>();
                    }
                    aiController.enabled = true;

                    NetworkObject netObj = botInstance.GetComponent<NetworkObject>();
                    if (netObj != null && isNetListening)
                    {
                        netObj.Spawn(true);
                    }

                    if (botInstance.TryGetComponent<Worlzz.Network.CarHealthAndCombat>(out var botHealth))
                    {
                        botHealth.SetAssignedRacerId(100UL + (ulong)botNumber);
                    }

                    if (botInstance.TryGetComponent<Worlzz.Car.CarVisuals>(out var botVisuals))
                    {
                        botVisuals.SetVariant(botNumber);
                    }

                    Debug.Log($"[GameSceneLoader] Đã sinh AI Bot #{botNumber} tại ô #{index + 1} ({spawnPos}).");

                    index++;
                    botNumber++;
                }
            }

            // Liên kết ngay lập tức HUD, Camera và Minimap với xe vừa sinh
            Worlzz.UI.PlayerHUDController.Instance?.FindLocalPlayerCar();
            Camera.SmoothFollowCamera2D.Instance?.FindLocalPlayerCar();

            // Chờ 0.25s ổn định kết nối, sau đó kích hoạt đếm ngược 3-2-1
            yield return new WaitForSeconds(0.25f);

            // Đảm bảo quét lại lần nữa trước khi đếm ngược
            Worlzz.UI.PlayerHUDController.Instance?.FindLocalPlayerCar();
            Camera.SmoothFollowCamera2D.Instance?.FindLocalPlayerCar();

            if (RaceManager.Instance != null)
            {
                Debug.Log("[GameSceneLoader] Kích hoạt đếm ngược xuất phát 3-2-1-GO!");
                RaceManager.Instance.StartCountdown();
            }
            else
            {
                Debug.LogWarning("[GameSceneLoader] Không tìm thấy RaceManager trong Scene đua!");
            }
        }

        #region Màn hình tải cảnh (Loading Screen UI)
        private void OnGUI()
        {
            if (!showDebugLoadingGUI || !isLoadingScene) return;

            // Màn hình đen mờ che phủ toàn màn hình khi đang tải
            GUI.color = new Color(0.05f, 0.05f, 0.08f, 0.95f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float boxWidth = 450f;
            float boxHeight = 120f;
            float x = (Screen.width - boxWidth) / 2f;
            float y = (Screen.height - boxHeight) / 2f;

            GUI.Box(new Rect(x, y, boxWidth, boxHeight), string.Empty);
            GUILayout.BeginArea(new Rect(x + 20, y + 15, boxWidth - 40, boxHeight - 30));

            GUILayout.Label("<size=20><b>🔄 ĐANG ĐỒNG BỘ TẢI BẢN ĐỒ...</b></size>",
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            GUILayout.Space(8);

            int total = (NetworkManager.Singleton != null) ? NetworkManager.Singleton.ConnectedClientsIds.Count : 1;
            int loaded = loadedClientsCount;

            GUILayout.Label($"Bản đồ: <b><color=yellow>{currentLoadedSceneName}</color></b>",
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            GUILayout.Label($"Tiến độ đồng bộ: <b><color=cyan>{loaded} / {total} Người chơi đã sẵn sàng</color></b>",
                new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });

            GUILayout.EndArea();
        }
        #endregion
    }
}
