using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Kết quả kiểm tra trước khi nấu. Trả về enum thay vì bool để UI hiển thị đúng lý do không nấu được (xem Kitchen.Describe).
    /// </summary>
    public enum CookCheck
    {
        Ok,
        Locked,
        InvalidQuantity,
        NotEnoughIngredients,
        InventoryFull
    }

    /// <summary>
    /// Sổ công thức + logic nấu. GDD 3.2.2: chọn recipe đã mở và đủ nguyên liệu, chọn số lượng,
    /// xem trước nguyên liệu tiêu hao và doanh thu dự kiến, tạo món ngay (minigame mở rộng sau).
    /// Món nấu xong được cho thẳng vào hòm đồ.
    /// Luồng: CookingStation (F) -> CookingPanel (chọn món, số lượng, minigame QTE ra DishQuality) -> Kitchen.Cook
    /// -> PlayerInventory.TryExchange (trừ nguyên liệu + thêm món kèm chất lượng). TavernShift cũng hỏi Kitchen
    /// danh sách recipe đã mở khóa để chọn món khách gọi.
    /// Singleton (Instance) vì mỗi scene quán chỉ có 1 bếp và nhiều hệ thống (UI, ca phục vụ) cần truy cập.
    /// </summary>
    // Hỏi đáp: Vì sao DefaultExecutionOrder(-100)? → Awake của Kitchen chạy trước các script khác nên Instance và số liệu
    // từ restaurant_config.json đã sẵn sàng khi TavernShift/UI đọc recipe trong Awake/Start của chúng.
    [DefaultExecutionOrder(-100)]
    public class Kitchen : MonoBehaviour
    {
        public static Kitchen Instance { get; private set; }

        // Danh sách RecipeData (ScriptableObject) gán trong Inspector; số liệu thật bị ghi đè từ JSON trong ApplyConfig
        [SerializeField] private List<RecipeData> recipes = new List<RecipeData>();

        public IReadOnlyList<RecipeData> Recipes => recipes;

        /// <summary>(recipe, số lần nấu)</summary>
        public event Action<RecipeData, int> OnCooked;

        private bool configApplied;

        private void Awake()
        {
            Instance = this;
            ApplyConfig();
        }

        /// <summary>
        /// Ghi đè số liệu của ItemData / RecipeData (tên, mô tả, stack, giá bán, danh tiếng, nguyên liệu)
        /// bằng dữ liệu trong restaurant_config.json, thay cho giá trị cũ đã lưu trong asset.
        /// </summary>
        public void ApplyConfig()
        {
            if (configApplied) return; // chỉ áp dụng 1 lần dù được gọi nhiều nơi
            configApplied = true;

            // 2 vòng lặp: đăng ký hết asset món + nguyên liệu trước, sau đó mới ApplyRecipe
            // (để khi áp dụng recipe, các item mà nó tham chiếu đều đã được database biết tới)
            foreach (var recipe in recipes)
            {
                if (recipe == null) continue;
                RestaurantDatabase.RegisterItemAsset(recipe.dish);
                foreach (var ing in recipe.ingredients) RestaurantDatabase.RegisterItemAsset(ing.item);
            }
            foreach (var recipe in recipes) RestaurantDatabase.ApplyRecipe(recipe);
            SyncUnlockedRecipesFromSession();
        }

        /// <summary>Đồng bộ trạng thái mở khóa công thức từ GameSessionManager (chỉ mở các món đã nhặt từ Rương / Boss).</summary>
        public void SyncUnlockedRecipesFromSession()
        {
            var session = DungeonEater.Session.GameSessionManager.Instance;
            if (session == null) return;

            foreach (var recipe in recipes)
            {
                if (recipe == null || recipe.dish == null) continue;
                var dto = RestaurantDatabase.GetRecipe(recipe.dish.id);
                string recipeId = dto != null && !string.IsNullOrEmpty(dto.id) ? dto.id : recipe.dish.id;
                recipe.unlocked = session.IsRecipeUnlocked(recipeId) || session.IsRecipeUnlocked(recipe.dish.id);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Các recipe đã mở khóa và có món đầu ra hợp lệ = thực đơn hiện tại (TavernShift chọn order từ đây).</summary>
        public List<RecipeData> GetUnlockedRecipes()
        {
            return recipes.FindAll(r => r != null && r.unlocked && r.dish != null);
        }

        /// <summary>
        /// Kiểm tra có nấu được <paramref name="quantity"/> lần recipe không, theo thứ tự:
        /// dữ liệu hợp lệ -> đã mở khóa -> số lượng > 0 -> đủ nguyên liệu -> hòm đồ còn chỗ cho món ra.
        /// Không thay đổi gì, chỉ đọc, nên UI có thể gọi liên tục để bật/tắt nút "Nấu".
        /// </summary>
        public CookCheck Check(RecipeData recipe, int quantity)
        {
            if (recipe == null || recipe.dish == null) return CookCheck.InvalidQuantity;
            if (!recipe.unlocked) return CookCheck.Locked;
            if (quantity <= 0) return CookCheck.InvalidQuantity;

            var inventory = PlayerInventory.Instance;
            if (inventory == null) return CookCheck.NotEnoughIngredients;

            foreach (var ing in recipe.ingredients)
            {
                if (ing.item == null) continue;
                if (inventory.Count(ing.item) < ing.amount * quantity) return CookCheck.NotEnoughIngredients;
            }

            // Mô phỏng đổi "nguyên liệu -> món": tính cả chỗ trống được giải phóng sau khi trừ nguyên liệu
            if (!inventory.CanExchange(ScaledIngredients(recipe, quantity), new ItemAmount(recipe.dish, recipe.outputAmount * quantity)))
            {
                return CookCheck.InventoryFull;
            }
            return CookCheck.Ok;
        }

        /// <summary>Số lần nấu tối đa với nguyên liệu và chỗ trống hiện có.</summary>
        public int MaxCookable(RecipeData recipe)
        {
            if (recipe == null || !recipe.unlocked || PlayerInventory.Instance == null) return 0;

            // Bước 1: giới hạn theo nguyên liệu = min(số đang có / số cần mỗi lần) trên mọi nguyên liệu (chia nguyên)
            int byIngredients = int.MaxValue;
            foreach (var ing in recipe.ingredients)
            {
                if (ing.item == null || ing.amount <= 0) continue;
                byIngredients = Mathf.Min(byIngredients, PlayerInventory.Instance.Count(ing.item) / ing.amount);
            }
            // Recipe không cần nguyên liệu nào -> đặt trần 99 để vòng lặp dưới không chạy vô hạn
            if (byIngredients == int.MaxValue) byIngredients = 99;

            // Bước 2: giảm dần tới khi hòm đồ đủ chỗ (Check cũng kiểm tra chỗ trống) -> số lớn nhất nấu được
            for (int q = byIngredients; q > 0; q--)
            {
                if (Check(recipe, q) == CookCheck.Ok) return q;
            }
            return 0;
        }

        /// <summary>
        /// Nấu thật: trừ nguyên liệu và thêm (outputAmount × quantity) món vào hòm đồ với chất lượng <paramref name="quality"/>
        /// (do minigame QTE trong CookingPanel quyết định; mặc định Good nếu không có minigame).
        /// Trả về false nếu không qua Check hoặc trao đổi thất bại.
        /// </summary>
        public bool Cook(RecipeData recipe, int quantity, DishQuality quality = DishQuality.Good)
        {
            // Kiểm tra lại ở đây dù UI đã kiểm tra: không tin dữ liệu từ UI, tránh nấu khi trạng thái hòm đồ đã đổi
            if (Check(recipe, quantity) != CookCheck.Ok) return false;

            // TryExchange làm trừ nguyên liệu + thêm món trong 1 bước (nguyên tử): không có trường hợp mất nguyên liệu mà không ra món
            bool ok = PlayerInventory.Instance.TryExchange(
                ScaledIngredients(recipe, quantity),
                new ItemAmount(recipe.dish, recipe.outputAmount * quantity),
                quality);
            if (!ok) return false;

            if (DungeonEater.Core.SoundManager.Instance != null) DungeonEater.Core.SoundManager.Instance.PlayCook();
            OnCooked?.Invoke(recipe, quantity);
            return true;
        }

        /// <summary>Danh sách nguyên liệu đã nhân với số lần nấu (bỏ qua ô nguyên liệu null).</summary>
        public static List<ItemAmount> ScaledIngredients(RecipeData recipe, int quantity)
        {
            var list = new List<ItemAmount>();
            foreach (var ing in recipe.ingredients)
            {
                if (ing.item == null) continue;
                list.Add(new ItemAmount(ing.item, ing.amount * quantity));
            }
            return list;
        }

        /// <summary>Chuyển kết quả CookCheck thành câu tiếng Việt để hiện toast/nút trên UI.</summary>
        public static string Describe(CookCheck check)
        {
            switch (check)
            {
                case CookCheck.Ok: return "Có thể nấu";
                case CookCheck.Locked: return "Chưa mở khóa";
                case CookCheck.NotEnoughIngredients: return "Thiếu nguyên liệu";
                case CookCheck.InventoryFull: return "Hòm đồ không đủ chỗ";
                default: return "Số lượng không hợp lệ";
            }
        }
    }
}
