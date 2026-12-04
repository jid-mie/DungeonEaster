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

        // 2 món thường Tầng 1 trong GDD Mục 7.2 (Xúp Nấm Dạ Quang, Thạch Slime Mềm): luôn mở sẵn từ đầu game để hướng dẫn
        // nấu ăn Ngày 1 (TavernTutorial tặng đúng nguyên liệu cho 2 món này). 8 món còn lại phải mở bằng Rương / Boss.
        private static readonly HashSet<string> StarterRecipeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "recipe_mushroom_soup", "recipe_slime_jelly",
            "dish_mushroom_soup", "dish_slime_jelly"
        };

        public static bool IsStarterRecipe(string recipeOrDishId)
        {
            return !string.IsNullOrEmpty(recipeOrDishId) && StarterRecipeIds.Contains(recipeOrDishId.Trim());
        }

        /// <summary>
        /// Ghi đè số liệu của ItemData / RecipeData (tên, mô tả, stack, giá bán, danh tiếng, nguyên liệu)
        /// bằng dữ liệu trong restaurant_config.json, thay cho giá trị cũ đã lưu trong asset.
        /// Đồng thời tự động sinh runtime các công thức GDD từ JSON (10 món) nếu chưa có asset kéo sẵn.
        /// </summary>
        public void ApplyConfig()
        {
            if (configApplied) return; // chỉ áp dụng 1 lần dù được gọi nhiều nơi
            configApplied = true;

            // 1. Đăng ký hết asset món + nguyên liệu hiện có trong scene trước
            foreach (var recipe in recipes)
            {
                if (recipe == null) continue;
                RestaurantDatabase.RegisterItemAsset(recipe.dish);
                foreach (var ing in recipe.ingredients) RestaurantDatabase.RegisterItemAsset(ing.item);
            }

            // 2. Bỏ các ô recipe rỗng trong Inspector
            recipes.RemoveAll(r => r == null);

            // 2b. Thực đơn theo đúng restaurant_config.json (10 món GDD Mục 7.2): bỏ các recipe asset cũ còn gán trong scene
            //     (Xiên thịt, Súp, Bít tết, Đại tiệc) mà JSON không còn công thức tương ứng
            if (RestaurantDatabase.Catalog != null && RestaurantDatabase.Catalog.recipes != null && RestaurantDatabase.Catalog.recipes.Count > 0)
            {
                recipes.RemoveAll(r => r.dish == null || RestaurantDatabase.GetRecipe(r.dish.id) == null);
            }

            foreach (var recipe in recipes) RestaurantDatabase.ApplyRecipe(recipe);

            // 3. Tự động nạp bổ sung toàn bộ các công thức chuẩn từ restaurant_config.json chưa có trong danh sách
            var jsonRecipes = RestaurantDatabase.Catalog != null ? RestaurantDatabase.Catalog.recipes : null;
            if (jsonRecipes != null)
            {
                for (int i = 0; i < jsonRecipes.Count; i++)
                {
                    var dto = jsonRecipes[i];
                    if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                    bool exists = recipes.Exists(r => r != null && r.dish != null &&
                        (string.Equals(r.dish.id, dto.dishId, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(r.name, dto.id, StringComparison.OrdinalIgnoreCase)));
                    if (exists) continue;

                    var runtimeRecipe = BuildRuntimeRecipe(dto);
                    if (runtimeRecipe != null)
                    {
                        recipes.Add(runtimeRecipe);
                    }
                }
            }

            SyncUnlockedRecipesFromSession();
        }

        private static ItemData GetOrCreateRuntimeItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            string key = itemId.Trim();

            var existing = RestaurantDatabase.GetItemAsset(key);
            if (existing != null)
            {
                EnsureItemIcon(existing);
                return existing;
            }

            var item = ScriptableObject.CreateInstance<ItemData>();
            item.name = key;
            item.id = key;
            item.displayName = key;
            item.maxStack = 99;
            RestaurantDatabase.RegisterItemAsset(item);
            EnsureItemIcon(item);
            return item;
        }

        private static void EnsureItemIcon(ItemData item)
        {
            if (item == null || item.icon != null) return;
            var session = DungeonEater.Session.GameSessionManager.Instance;
            if (session != null)
            {
                item.icon = session.GetIcon(item.id);
            }
        }

        private static RecipeData BuildRuntimeRecipe(RestaurantRecipeConfigDto dto)
        {
            var dish = GetOrCreateRuntimeItem(dto.dishId);
            if (dish == null) return null;

            var recipe = ScriptableObject.CreateInstance<RecipeData>();
            recipe.name = dto.id;
            recipe.dish = dish;
            recipe.outputAmount = Mathf.Max(1, dto.outputAmount);
            recipe.goldPrice = Mathf.Max(0, dto.goldPrice);
            recipe.reputation = Mathf.Max(0, dto.reputation);
            recipe.unlocked = dto.unlocked;
            recipe.ingredients = new List<ItemAmount>();

            if (dto.ingredients != null)
            {
                for (int i = 0; i < dto.ingredients.Count; i++)
                {
                    var ingDto = dto.ingredients[i];
                    if (ingDto == null || string.IsNullOrEmpty(ingDto.itemId) || ingDto.amount <= 0) continue;
                    var ingItem = GetOrCreateRuntimeItem(ingDto.itemId);
                    if (ingItem != null)
                    {
                        recipe.ingredients.Add(new ItemAmount(ingItem, ingDto.amount));
                    }
                }
            }

            return recipe;
        }

        /// <summary>Đồng bộ trạng thái mở khóa công thức từ GameSessionManager: 4 món cơ bản luôn mở, còn lại chỉ mở các món đã nhặt từ Rương / Boss.</summary>
        public void SyncUnlockedRecipesFromSession()
        {
            var session = DungeonEater.Session.GameSessionManager.Instance;

            foreach (var recipe in recipes)
            {
                if (recipe == null || recipe.dish == null) continue;
                var dto = RestaurantDatabase.GetRecipe(recipe.dish.id);
                string recipeId = dto != null && !string.IsNullOrEmpty(dto.id) ? dto.id : recipe.dish.id;
                if (IsStarterRecipe(recipeId) || IsStarterRecipe(recipe.dish.id))
                {
                    recipe.unlocked = true;
                    continue;
                }
                if (session == null) continue;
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
        /// Số suất món này người chơi có thể giao = món đã nấu sẵn trong hòm đồ + số suất nấu thêm được từ nguyên liệu hiện có.
        /// Chỉ tính theo nguyên liệu (không xét chỗ trống hòm đồ) và tính riêng từng recipe, nên với các món dùng chung
        /// nguyên liệu đây là ước lượng lạc quan.
        /// </summary>
        public int ServingsAvailable(RecipeData recipe)
        {
            var inventory = PlayerInventory.Instance;
            if (recipe == null || recipe.dish == null || !recipe.unlocked || inventory == null) return 0;

            int byIngredients = int.MaxValue;
            foreach (var ing in recipe.ingredients)
            {
                if (ing.item == null || ing.amount <= 0) continue;
                byIngredients = Mathf.Min(byIngredients, inventory.Count(ing.item) / ing.amount);
            }
            // Recipe không cần nguyên liệu -> coi như nấu thoải mái
            if (byIngredients == int.MaxValue) byIngredients = 99;

            return inventory.Count(recipe.dish) + byIngredients * Mathf.Max(1, recipe.outputAmount);
        }

        /// <summary>
        /// Thực đơn khách được phép gọi lúc này: recipe đã mở khóa mà số suất còn giao được (ServingsAvailable)
        /// lớn hơn số khách đang chờ món đó (<paramref name="pendingOrders"/>). Tránh khách gọi món người chơi không thể làm.
        /// </summary>
        public List<RecipeData> GetServableRecipes(IEnumerable<RecipeData> pendingOrders = null)
        {
            var pending = new Dictionary<RecipeData, int>();
            if (pendingOrders != null)
            {
                foreach (var r in pendingOrders)
                {
                    if (r == null) continue;
                    pending.TryGetValue(r, out int n);
                    pending[r] = n + 1;
                }
            }

            return GetUnlockedRecipes().FindAll(r =>
            {
                pending.TryGetValue(r, out int waiting);
                return ServingsAvailable(r) > waiting;
            });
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
