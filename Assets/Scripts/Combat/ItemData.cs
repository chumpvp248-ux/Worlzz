using UnityEngine;

namespace Worlzz.Combat
{
    /// <summary>
    /// Định danh các loại vật phẩm/vũ khí trong game đua xe chiến đấu.
    /// </summary>
    public enum ItemType : byte
    {
        None = 0,
        Rocket = 1,       // Tên lửa tầm nhiệt
        OilSlick = 2,     // Vũng dầu làm xoay mất lái
        Nitro = 3,        // Tăng tốc tức thì
        Star = 4,         // Ngôi sao bất tử (Super Star)
        Shield = 5,       // Khiên năng lượng chặn 1 đòn sát thương / Tên lửa
        EmpShockwave = 6  // Sóng xung kích EMP làm chậm đối thủ gần & phá tên lửa đang đuổi
    }

    /// <summary>
    /// ScriptableObject định nghĩa thông số và asset cho từng loại vật phẩm.
    /// </summary>
    [CreateAssetMenu(fileName = "NewItemData", menuName = "Worlzz/Combat/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Header("Item Info")]
        public ItemType itemType;
        public string itemName;
        [TextArea] public string description;
        public Sprite icon;

        [Header("Prefab (If Spawnable)")]
        [Tooltip("Prefab đạn hoặc bẫy tương ứng (phải có NetworkObject).")]
        public GameObject prefab;
    }
}
