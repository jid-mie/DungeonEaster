using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Cặp (vật phẩm, số lượng): dùng cho danh sách nguyên liệu của công thức, đồ khởi đầu của PlayerInventory
    /// và tham số của PlayerInventory.TryExchange (trừ nguyên liệu / thêm món).
    /// Là struct [Serializable] nên hiện được trong Inspector và truyền theo giá trị, không tạo rác GC.
    /// </summary>
    [Serializable]
    public struct ItemAmount
    {
        public ItemData item;
        [Min(1)] public int amount;

        public ItemAmount(ItemData item, int amount)
        {
            this.item = item;
            this.amount = amount;
        }
    }

    /// <summary>
    /// Công thức nấu: nguyên liệu tiêu hao -> 1 món ăn, kèm giá bán và danh tiếng (README mục 5).
    /// Danh sách công thức được gán vào Kitchen; Kitchen.ApplyConfig gọi RestaurantDatabase.ApplyRecipe để ghi đè
    /// số liệu theo restaurant_config.json, CookingPanel hiển thị và Kitchen dùng để nấu (TryExchange trên hòm đồ).
    /// TavernCustomer gọi món theo RecipeData và tính tiền dựa trên goldPrice và danh tiếng dựa trên reputation (nhân thêm hệ số theo chất lượng món).
    /// </summary>
    // Hỏi đáp: Vì sao asset rồi lại ghi đè bằng JSON? → asset giữ liên kết tới ItemData (icon, món), còn số liệu cân bằng game để trong JSON cho dễ chỉnh mà không phải mở Unity.
    [CreateAssetMenu(menuName = "Dungeon Eater/Tavern/Recipe", fileName = "Recipe_")]
    public class RecipeData : ScriptableObject
    {
        [Tooltip("Món ăn tạo ra (ItemData loại Dish)")]
        public ItemData dish;
        public List<ItemAmount> ingredients = new List<ItemAmount>();
        [Tooltip("Số món tạo ra cho mỗi lần nấu")]
        [Min(1)] public int outputAmount = 1;
        // Giá bán + danh tiếng: ghi đè từ restaurant_config.json lúc chạy (RestaurantDatabase.ApplyRecipe)
        [Min(0)] public int goldPrice;
        [Min(0)] public int reputation;
        [Tooltip("Recipe đã mở khóa chưa (mock: mở hết để debug)")]
        public bool unlocked = true;

        // Phòng trường hợp quên gán dish: dùng tên asset thay vì để UI báo lỗi null
        public string DisplayName => dish != null ? dish.displayName : name;
        public Sprite Icon => dish != null ? dish.icon : null;
    }
}
