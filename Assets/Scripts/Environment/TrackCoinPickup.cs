using UnityEngine;
using Worlzz.AI;
using Worlzz.Car;
using Worlzz.Gameplay;

namespace Worlzz.Environment
{
    /// <summary>
    /// Đồng Xu Vàng trên đường đua (Lấy cảm hứng từ Mario Kart 8 & Smashy Road):
    /// - Khi xe người chơi chạy cán qua: Thưởng +10 Coins, +6% N2O Gauge và +1% Top Speed (cộng dồn tối đa +10%).
    /// - Tự động xoay lấp lánh bằng hiệu ứng co giãn ngang 2D và hồi phục sau 14 giây (hoặc biến mất nếu là xu rơi ra từ xe nổ/thùng gỗ).
    /// </summary>
    public class TrackCoinPickup : MonoBehaviour
    {
        [SerializeField] private int coinValue = 10;
        [SerializeField] private float respawnDelay = 14f;
        [SerializeField] private bool allowRespawn = true;

        private SpriteRenderer sr;
        private CircleCollider2D col;
        private bool isAvailable = true;
        private float respawnTimer = 0f;
        private float animOffset;

        private static Sprite s_CoinSprite;

        public static TrackCoinPickup SpawnRuntimeCoin(Vector3 pos, Transform parent = null, bool respawnable = true)
        {
            GameObject go = new GameObject("TrackCoinPickup");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var coin = go.AddComponent<TrackCoinPickup>();
            coin.allowRespawn = respawnable;
            coin.InitializeVisuals();
            return coin;
        }

        private void Awake()
        {
            InitializeVisuals();
            animOffset = UnityEngine.Random.Range(0f, 6.28f);
        }

        public void InitializeVisuals()
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>() ?? gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = GetOrCreateCoinSprite();
            sr.sortingOrder = 4;

            if (col == null) col = GetComponent<CircleCollider2D>() ?? gameObject.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.7f;
        }

        private void Update()
        {
            if (!isAvailable)
            {
                if (allowRespawn)
                {
                    respawnTimer -= Time.deltaTime;
                    if (respawnTimer <= 0f)
                    {
                        isAvailable = true;
                        if (sr != null) sr.enabled = true;
                        if (col != null) col.enabled = true;
                    }
                }
                return;
            }

            float spinX = Mathf.Lerp(0.35f, 1.0f, (Mathf.Sin((Time.time + animOffset) * 5.0f) + 1f) * 0.5f);
            transform.localScale = new Vector3(spinX * 1.15f, 1.15f, 1f);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isAvailable) return;
            TopDownCarController car = other.GetComponentInParent<TopDownCarController>();
            if (car == null) return;

            bool isBot = car.TryGetComponent<CarAIController>(out var ai) && ai.enabled;
            if (!isBot)
            {
                RaceStyleAndComboSystem.EnsureInstance().NotifyCoinPickedUp(transform.position, coinValue);
            }

            if (allowRespawn)
            {
                isAvailable = false;
                respawnTimer = respawnDelay;
                if (sr != null) sr.enabled = false;
                if (col != null) col.enabled = false;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        public static Sprite GetOrCreateCoinSprite()
        {
            if (s_CoinSprite != null) return s_CoinSprite;

            int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 c = new Vector2(15.5f, 15.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), c);
                    if (dist > 13.5f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                    else if (dist > 10.5f)
                    {
                        tex.SetPixel(x, y, new Color(0.85f, 0.58f, 0.05f, 1f)); // Viền đồng tiền vàng sẫm
                    }
                    else if (Mathf.Abs(x - 15.5f) < 2.2f && Mathf.Abs(y - 15.5f) < 6.0f)
                    {
                        tex.SetPixel(x, y, new Color(1f, 0.96f, 0.72f, 1f)); // Khe sáng chữ I ở giữa
                    }
                    else
                    {
                        tex.SetPixel(x, y, new Color(1f, 0.84f, 0.14f, 1f)); // Vàng kim
                    }
                }
            }

            tex.Apply(false, false);
            tex.hideFlags = HideFlags.DontSave;
            s_CoinSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 28f);
            s_CoinSprite.hideFlags = HideFlags.DontSave;
            return s_CoinSprite;
        }
    }
}
