using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Worlzz.Combat
{
    /// <summary>
    /// Hộp vật phẩm (Item Box) phong cách Mario Kart đặt dọc đường đua:
    /// - Tự động lơ lửng và xoay tròn thu hút người chơi.
    /// - Nhận diện va chạm vật lý 2D nhạy bén (OnTriggerEnter2D & OnTriggerStay2D).
    /// - Hỗ trợ cả chế độ Offline Singleplayer lẫn Wi-Fi Multiplayer Netcode.
    /// - Khi xe cán qua: vỡ hộp tạo hiệu ứng âm thanh và kích hoạt vòng quay roulette vật phẩm.
    /// - Tự động hồi sinh sau 5 giây với hiệu ứng nảy phóng to (Pop-in).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ItemBoxSpawner : NetworkBehaviour
    {
        [Header("Respawn Settings")]
        [Tooltip("Thời gian chờ hộp quà xuất hiện lại (giây).")]
        [SerializeField] private float respawnDuration = 5.0f;
        public float RespawnDuration { get => respawnDuration; set => respawnDuration = value; }

        [Header("Animation Settings")]
        [Tooltip("Tốc độ tự xoay góc hộp quà tạo hiệu ứng sinh động.")]
        [SerializeField] private float rotationSpeed = 90f;

        [Tooltip("Biên độ nhấp nhô lơ lửng.")]
        [SerializeField] private float bobbingAmplitude = 0.12f;
        [SerializeField] private float bobbingFrequency = 3.5f;

        [Header("VFX (Optional)")]
        [SerializeField] private GameObject pickupVfxPrefab;

        private Collider2D boxCollider;
        private SpriteRenderer[] boxRenderers;
        private Rigidbody2D rb2d;
        private bool isAvailable = true;
        private Vector3 initialLocalPos;
        private float bobbingOffset;
        private Coroutine respawnCoroutine;

        public bool IsAvailable => isAvailable;

        private void Awake()
        {
            boxCollider = GetComponent<Collider2D>();
            boxRenderers = GetComponentsInChildren<SpriteRenderer>();

            // Đảm bảo có Rigidbody2D Kinematic để Box2D luôn kích hoạt trigger 100% tin cậy khi xe chạm vào
            rb2d = GetComponent<Rigidbody2D>();
            if (rb2d == null)
            {
                rb2d = gameObject.AddComponent<Rigidbody2D>();
            }
            rb2d.bodyType = RigidbodyType2D.Kinematic;
            rb2d.simulated = true;
            rb2d.useFullKinematicContacts = true;

            initialLocalPos = transform.localPosition;
            bobbingOffset = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Start()
        {
            // Chế độ Đấu trường Battle Arena: hộp quà hồi sinh cực nhanh (3s)
            if (Worlzz.GameModes.BattleArenaManager.Instance != null && Worlzz.GameModes.BattleArenaManager.Instance.IsArenaActive)
            {
                respawnDuration = 3.0f;
            }
            // Chế độ Đua tính giờ Time Trial: tắt hộp vật phẩm để đường đua công bằng tuyệt đối
            else if (Worlzz.GameModes.TimeTrialManager.Instance != null && Worlzz.GameModes.TimeTrialManager.Instance.IsTimeTrialActive)
            {
                isAvailable = false;
                SetVisualAndCollider(false);
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            isAvailable = true;
            SetVisualAndCollider(true);
        }

        private void Update()
        {
            if (!isAvailable) return;

            // 1. Hiệu ứng xoay tròn nhẹ hộp quà
            transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);

            // 2. Hiệu ứng nhấp nhô lơ lửng phong cách Mario Kart
            float yOffset = Mathf.Sin(Time.time * bobbingFrequency + bobbingOffset) * bobbingAmplitude;
            transform.localPosition = initialLocalPos + new Vector3(0f, yOffset, 0f);
        }

        private void OnTriggerEnter2D(Collider2D other) => ProcessCarContact(other);
        private void OnTriggerStay2D(Collider2D other) => ProcessCarContact(other);

        private void ProcessCarContact(Collider2D other)
        {
            if (!isAvailable) return;

            CarWeaponController weapon = other.GetComponentInParent<CarWeaponController>();
            if (weapon == null) return;

            // Kiểm tra xem xe này có thể nhận item không (chưa có item và không đang quay roulette)
            if (!weapon.CanCollectItem()) return;

            ExecutePickup(weapon);
        }

        /// <summary>
        /// Cho phép CarWeaponController chủ động kích hoạt nhặt hộp quà (Cơ chế dự phòng 2 chiều).
        /// </summary>
        public void CollectByCar(CarWeaponController weapon)
        {
            if (!isAvailable || weapon == null) return;
            if (!weapon.CanCollectItem()) return;

            ExecutePickup(weapon);
        }

        private void ExecutePickup(CarWeaponController weapon)
        {
            if (!isAvailable) return;

            bool isNetworked = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening);

            if (isNetworked && IsSpawned)
            {
                if (IsServer)
                {
                    isAvailable = false;
                    weapon.CollectFromItemBox();
                    SetBoxActiveClientRpc(false, transform.position);

                    if (respawnCoroutine != null) StopCoroutine(respawnCoroutine);
                    respawnCoroutine = StartCoroutine(RespawnRoutine());
                }
                else if (weapon.IsOwner)
                {
                    // Dự đoán cục bộ trên Client (Local Prediction) cho cảm giác mượt mà tức thì
                    isAvailable = false;
                    SetVisualAndCollider(false);
                    weapon.CollectFromItemBox();

                    Worlzz.Audio.AudioManager.Instance?.PlayPickup(transform.position);
                    if (pickupVfxPrefab != null)
                    {
                        Instantiate(pickupVfxPrefab, transform.position, Quaternion.identity);
                    }

                    // Gửi yêu cầu lên Server để Server phát ClientRpc đồng bộ cho tất cả và kích hoạt hồi sinh
                    RequestPickupServerRpc(weapon.NetworkObjectId);
                }
            }
            else
            {
                // Chế độ Offline Singleplayer
                isAvailable = false;
                weapon.CollectFromItemBox();
                SetVisualAndCollider(false);

                Worlzz.Audio.AudioManager.Instance?.PlayPickup(transform.position);
                if (pickupVfxPrefab != null)
                {
                    Instantiate(pickupVfxPrefab, transform.position, Quaternion.identity);
                }

                if (respawnCoroutine != null) StopCoroutine(respawnCoroutine);
                respawnCoroutine = StartCoroutine(RespawnRoutine());
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestPickupServerRpc(ulong carNetId)
        {
            if (!isAvailable) return;
            isAvailable = false;

            // Đồng bộ ẩn hộp quà tới mọi người chơi
            SetBoxActiveClientRpc(false, transform.position);

            if (respawnCoroutine != null) StopCoroutine(respawnCoroutine);
            respawnCoroutine = StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnDuration);

            isAvailable = true;

            bool isNetworked = (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening);
            if (isNetworked && IsSpawned)
            {
                if (IsServer)
                {
                    SetBoxActiveClientRpc(true, transform.position);
                }
            }
            else
            {
                SetVisualAndCollider(true);
                StartCoroutine(PopInAnimation());
            }
        }

        private IEnumerator PopInAnimation()
        {
            Vector3 originalScale = Vector3.one;
            float duration = 0.35f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                // Hiệu ứng nảy Elastic / Overshoot
                float scale = Mathf.Sin(t * Mathf.PI * 0.5f);
                if (t > 0.8f) scale = 1.0f + Mathf.Sin((t - 0.8f) * Mathf.PI * 5f) * 0.15f;
                transform.localScale = originalScale * Mathf.Clamp01(scale);
                yield return null;
            }
            transform.localScale = originalScale;
        }

        [ClientRpc]
        private void SetBoxActiveClientRpc(bool active, Vector3 pos)
        {
            isAvailable = active;
            SetVisualAndCollider(active);

            if (!active)
            {
                if (pickupVfxPrefab != null)
                {
                    Instantiate(pickupVfxPrefab, pos, Quaternion.identity);
                }
                Worlzz.Audio.AudioManager.Instance?.PlayPickup(pos);
            }
            else
            {
                StartCoroutine(PopInAnimation());
            }
        }

        private void SetVisualAndCollider(bool active)
        {
            if (boxCollider != null) boxCollider.enabled = active;

            if (boxRenderers != null)
            {
                for (int i = 0; i < boxRenderers.Length; i++)
                {
                    if (boxRenderers[i] != null) boxRenderers[i].enabled = active;
                }
            }
        }
    }
}
