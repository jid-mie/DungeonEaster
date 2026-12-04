using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Phân loại vật phẩm trong hòm đồ theo GDD (mục 3.2.2 Inventory / Economy):
    /// Common Ingredient, Elite Material, Boss Material thu thập trong dungeon + món ăn đã nấu.
    /// Chuỗi "category" trong restaurant_config.json được parse thẳng sang enum này (RestaurantDatabase.RegisterItemAsset),
    /// nên tên các giá trị phải khớp chính xác với JSON.
    /// </summary>
    public enum ItemCategory
    {
        CommonIngredient,
        EliteMaterial,
        BossMaterial,
        Dish
    }

    /// <summary>
    /// Phân loại gộp Nguyên liệu / Món ăn, dùng bởi SharedGameDataManager (NguyenMinhHiep)
    /// khi tạo ItemData lúc chạy từ items_catalog.json.
    /// </summary>
    public enum ItemKind
    {
        Ingredient,
        Dish
    }

    /// <summary>
    /// Dữ liệu 1 loại vật phẩm (nguyên liệu hoặc món ăn). Tạo bằng menu
    /// Create > Dungeon Eater > Tavern > Item, hoặc chạy tool Setup để sinh tự động.
    /// Là "định nghĩa" dùng chung: InventorySlot chỉ giữ tham chiếu tới asset này + số lượng,
    /// nên 100 củ cà rốt vẫn chỉ là 1 ItemData. RecipeData, Kitchen, TavernCustomer, UI đều trỏ tới cùng asset.
    /// Lúc chạy, RestaurantDatabase.RegisterItemAsset ghi đè tên/mô tả/loại/stack/giá theo restaurant_config.json;
    /// asset trong project thực chất chỉ còn giữ id + icon.
    /// </summary>
    // Hỏi đáp: Vì sao dùng ScriptableObject? → dữ liệu tách khỏi logic, nhiều script tham chiếu chung 1 asset mà không nhân bản, và kéo thả icon trực tiếp trong Inspector.
    [CreateAssetMenu(menuName = "Dungeon Eater/Tavern/Item", fileName = "Item_")]
    public class ItemData : ScriptableObject
    {
        // id là khóa duy nhất để nối asset ↔ JSON ↔ save (GameSessionManager lưu itemId, không lưu tham chiếu asset)
        public string id;
        public string displayName;
        [TextArea] public string description;
        public ItemCategory category;
        public Sprite icon;
        [Tooltip("Số lượng tối đa xếp chồng trong 1 ô hòm đồ")]
        [Min(1)] public int maxStack = 5;
        [Tooltip("Giá bán lại (theo items_catalog.json)")]
        [Min(0)] public int sellPrice;

        /// <summary>true nếu là món đã nấu: món ăn xếp chồng theo chất lượng và ưu tiên vào ô quick item.</summary>
        public bool IsDish => category == ItemCategory.Dish;

        /// <summary>
        /// Cách gọi gộp của <see cref="category"/>: gán Dish/Ingredient sẽ đổi category tương ứng
        /// (nguyên liệu giữ nguyên loại Common/Elite/Boss nếu đã có).
        /// </summary>
        // Viết thường "kind" (không theo quy ước PascalCase) để khớp với code SharedGameDataManager đang gọi runtimeItem.kind
        public ItemKind kind
        {
            get => IsDish ? ItemKind.Dish : ItemKind.Ingredient;
            set
            {
                if (value == ItemKind.Dish) category = ItemCategory.Dish;
                // Đổi từ món ăn về nguyên liệu: không biết loại cụ thể nên mặc định CommonIngredient
                else if (category == ItemCategory.Dish) category = ItemCategory.CommonIngredient;
            }
        }

        /// <summary>Nhãn tiếng Việt của loại vật phẩm để hiển thị cho người chơi (hiện chưa có script nào gọi tới).</summary>
        public string CategoryLabel
        {
            get
            {
                switch (category)
                {
                    case ItemCategory.CommonIngredient: return "Nguyên liệu thường";
                    case ItemCategory.EliteMaterial: return "Nguyên liệu tinh anh";
                    case ItemCategory.BossMaterial: return "Nguyên liệu Boss";
                    case ItemCategory.Dish: return "Món ăn";
                    default: return category.ToString();
                }
            }
        }
    }
}
