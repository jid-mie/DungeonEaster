using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonEater.TranHuuHau.Data
{
    [Serializable]
    public class VillageItemData
    {
        public string id;
        public string displayName;
        public string category;
        [TextArea] public string description;
        public int buyPrice;
        public int sellPrice;
        public int maxStack = 5; // Mặc định 5 stack theo GDD mục 3.2.1
        public Sprite icon;

        public VillageItemData() { }

        public VillageItemData(string id, string displayName, string category, string description, int buyPrice, int sellPrice, int maxStack, Sprite icon = null)
        {
            this.id = id;
            this.displayName = displayName;
            this.category = category;
            this.description = description;
            this.buyPrice = buyPrice;
            this.sellPrice = sellPrice;
            this.maxStack = maxStack;
            this.icon = icon;
        }

        // ================= CATALOG CHUẨN ID DUNGEON + GDD MỤC 7.1 & 7.7 =================
        // Lưu ý: Không tự vẽ icon bằng code — icon PNG thật được gán qua Inspector ở VillageShopUI.

        private static List<VillageItemData> shopItems;
        private static Dictionary<string, VillageItemData> itemDatabase;

        public static List<VillageItemData> GetShopCatalog()
        {
            EnsureInitialized();
            return shopItems;
        }

        public static VillageItemData GetItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EnsureInitialized();
            return itemDatabase.TryGetValue(id.Trim(), out var item) ? item : null;
        }

        /// <summary>
        /// Gán icon PNG thật (do người dùng kéo thả trong Inspector) cho vật phẩm theo id.
        /// </summary>
        public static void SetItemIcon(string id, Sprite sprite)
        {
            if (string.IsNullOrEmpty(id) || sprite == null) return;
            EnsureInitialized();
            if (itemDatabase.TryGetValue(id.Trim(), out var item))
            {
                item.icon = sprite;
            }
        }

        private static void EnsureInitialized()
        {
            if (shopItems != null && itemDatabase != null) return;

            // 1. Các vật phẩm bày bán tại Tiệm Trưởng Làng
            shopItems = new List<VillageItemData>
            {
                new VillageItemData(
                    "health_potion",
                    "Bình Máu Hồi Phục",
                    "Hồi phục",
                    "Hồi ngay 20 HP. Thời gian uống 0.3s. Vật phẩm thiết yếu khi xuống hầm ngục.",
                    25, 15, 5, null
                ),
                new VillageItemData(
                    "grenade_explo",
                    "Lựu Đạn Nổ",
                    "Sát thương AoE",
                    "Ném tối đa 7m. Gây 50 sát thương diện rộng bán kính 2.5m, đẩy lùi quái nhỏ.",
                    40, 25, 5, null
                ),
                new VillageItemData(
                    "grenade_ice",
                    "Lựu Đạn Băng",
                    "Khống chế",
                    "Phát tán khí lạnh bán kính 2.5m. Gây 15 sát thương và đóng băng quái trong 2.0s.",
                    50, 30, 5, null
                ),
                new VillageItemData(
                    "grenade_poison",
                    "Lựu Đạn Độc",
                    "DoT & Làm chậm",
                    "Tạo khói độc bán kính 3m trong 4s. Làm chậm quái 40%, gây 8 sát thương mỗi 0.5s.",
                    45, 25, 5, null
                ),
                new VillageItemData(
                    "cave_mushroom",
                    "Nấm Hang Phát Quang",
                    "Nguyên liệu T1",
                    "Nguyên liệu Tầng 1: Tỏa sáng xanh dịu, vị ngọt giòn thanh đạm, dùng nấu xúp.",
                    15, 10, 5, null
                ),
                new VillageItemData(
                    "bone_fragment",
                    "Mẩu Xương Vụn",
                    "Nguyên liệu T1-2",
                    "Nguyên liệu Tầng 1, 2: Đập dập ninh lấy tủy hầm xúp bồi bổ.",
                    15, 10, 5, null
                )
            };

            itemDatabase = new Dictionary<string, VillageItemData>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < shopItems.Count; i++)
            {
                itemDatabase[shopItems[i].id] = shopItems[i];
            }

            // 2. Các nguyên liệu còn lại rơi trong Dungeon (đầy đủ 13 loại theo GDD 7.1, dùng chuẩn ID Dungeon)
            RegisterExtra("slime_gel", "Chất Nhầy Dẻo", "Nguyên liệu T1",
                "Rơi từ Slime Tầng 1. Dai, đàn hồi, dùng làm chất tạo đông món Thạch Slime.", 20, 12, 5);

            RegisterExtra("snake_meat", "Thịt Nạc Rắn Khổng Lồ", "Nguyên liệu Boss T1",
                "Rơi từ Boss Rắn Khổng Lồ Tầng 1. Thớ thịt dày chắc thơm nồng.", 80, 50, 5);

            RegisterExtra("dried_meat", "Thớ Thịt Khô", "Nguyên liệu T2-4",
                "Rơi từ Bọ Tầng 2, 4. Thịt sấy tự nhiên trong ngục tối, vị mặn đậm đà.", 25, 15, 5);

            RegisterExtra("poison_moss", "Củ Rêu Lọc Độc", "Nguyên liệu T2",
                "Rơi từ Slime Tầng 2. Rễ thảo mộc đầm lầy giúp trung hòa ám khí độc hại.", 25, 15, 5);

            RegisterExtra("boar_shoulder", "Nạc Vai Heo Rừng", "Nguyên liệu Boss T2",
                "Rơi từ Boss Lợn Rừng Khổng Lồ Tầng 2. Tỷ lệ mỡ nạc đan xen béo ngậy.", 110, 70, 5);

            RegisterExtra("snow_crystal", "Tinh Thể Tuyết Vụn", "Nguyên liệu T3",
                "Rơi từ Nấm Tầng 3. Bụi băng vĩnh cửu, giữ nhiệt lạnh cực lâu.", 35, 22, 5);

            RegisterExtra("frozen_slime", "Dịch Slime Đông Lạnh", "Nguyên liệu T3",
                "Rơi từ Slime Tầng 3. Sền sệt, mát lạnh như kem tuyết.", 35, 22, 5);

            RegisterExtra("golem_core", "Tủy Đá Nguyên Khối", "Nguyên liệu Boss T3",
                "Rơi từ Boss Người Đá Khổng Lồ Tầng 3. Khoáng thạch mềm như bơ nằm trong ngực quái đá.", 150, 95, 5);

            RegisterExtra("fire_shard", "Hỏa Thạch Vụn", "Nguyên liệu T4",
                "Rơi từ quái rực lửa Tầng 4. Tỏa nhiệt lượng cao, dùng áp chảo tái món ăn.", 45, 30, 5);

            RegisterExtra("knight_egg", "Trứng Thiết Giáp Quái", "Nguyên liệu Boss T4",
                "Rơi từ Đôi Hiệp Sĩ Tầng 4. Vỏ cứng ánh kim, lòng đỏ bùi béo.", 220, 140, 5);

            RegisterExtra("life_core", "Hạt Nhân Sinh Mệnh", "Huyền thoại T5",
                "Rơi từ Boss Cuối Gwyn Tầng 5. Nguồn năng lượng tạo nên dungeon và ký ức nhân vật chính.", 600, 400, 1);
        }

        private static void RegisterExtra(string id, string name, string category, string desc, int buyPrice, int sellPrice, int maxStack)
        {
            itemDatabase[id] = new VillageItemData(id, name, category, desc, buyPrice, sellPrice, maxStack, null);
        }
    }
}
