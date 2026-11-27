using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonEater.Shared
{
    /// <summary>
    /// Kho Icon PNG dùng chung DUY NHẤT cho cả 3 Scene (Dungeon / Village / Restaurant).
    /// - Tạo 1 file .asset duy nhất bằng menu: Chuột phải -> Create -> Dungeon Eater -> Shared Item Icon Catalog.
    /// - Kéo thả ảnh PNG 1 LẦN DUY NHẤT vào file .asset này, sau đó chỉ cần kéo file .asset vào ô Icon Catalog ở 3 scene.
    /// - Đổi icon ở đây -> cả 3 scene tự đồng bộ 100%, không cần kéo lặp lại.
    /// </summary>
    [CreateAssetMenu(menuName = "Dungeon Eater/Shared Item Icon Catalog", fileName = "SharedItemIconCatalog")]
    public class SharedItemIconCatalog : ScriptableObject
    {
        [Serializable]
        public struct ExtraIconEntry
        {
            public string itemId;
            public Sprite icon;
        }

        [Header("=== 1. HUD, Nhân vật & Vũ khí ===")]
        public Sprite goldIcon;
        public Sprite reputationIcon;
        public Sprite elderPortrait;
        public Sprite swordIcon;
        public Sprite bowIcon;

        [Header("=== 2. 4 Vật phẩm tiêu hao (Shop Trưởng Làng & Quick Item) ===")]
        [Tooltip("ID: health_potion — Bình Máu Hồi Phục")]
        public Sprite healthPotion;
        [Tooltip("ID: grenade_explo — Lựu Đạn Nổ")]
        public Sprite grenadeExplo;
        [Tooltip("ID: grenade_ice — Lựu Đạn Băng")]
        public Sprite grenadeIce;
        [Tooltip("ID: grenade_poison — Lựu Đạn Độc")]
        public Sprite grenadePoison;

        [Header("=== 3. 13 Nguyên liệu Dungeon (Tầng 1 -> Tầng 5) ===")]
        [Tooltip("Tầng 1 (Nấm) — ID: cave_mushroom")]
        public Sprite caveMushroom;
        [Tooltip("Tầng 1 (Slime) — ID: slime_gel")]
        public Sprite slimeGel;
        [Tooltip("Tầng 1, 2 (Bọ) — ID: bone_fragment")]
        public Sprite boneFragment;
        [Tooltip("Boss Tầng 1 (Rắn) — ID: snake_meat")]
        public Sprite snakeMeat;

        [Tooltip("Tầng 2, 4 (Bọ) — ID: dried_meat")]
        public Sprite driedMeat;
        [Tooltip("Tầng 2 (Slime) — ID: poison_moss")]
        public Sprite poisonMoss;
        [Tooltip("Boss Tầng 2 (Lợn Rừng) — ID: boar_shoulder")]
        public Sprite boarShoulder;

        [Tooltip("Tầng 3 (Nấm) — ID: snow_crystal")]
        public Sprite snowCrystal;
        [Tooltip("Tầng 3 (Slime) — ID: frozen_slime")]
        public Sprite frozenSlime;
        [Tooltip("Boss Tầng 3 (Người Đá) — ID: golem_core")]
        public Sprite golemCore;

        [Tooltip("Tầng 4 (Quái lửa) — ID: fire_shard")]
        public Sprite fireShard;
        [Tooltip("Boss Tầng 4 (Đôi Hiệp Sĩ) — ID: knight_egg")]
        public Sprite knightEgg;

        [Tooltip("Boss Cuối Tầng 5 (Gwyn) — ID: life_core")]
        public Sprite lifeCore;

        [Header("=== 4. 10 Món Ăn Nhà Hàng (GDD Mục 7.2) ===")]
        [Tooltip("Tầng 1 — ID: dish_mushroom_soup (Xúp Nấm Dạ Quang)")]
        public Sprite dishMushroomSoup;
        [Tooltip("Tầng 1 — ID: dish_slime_jelly (Thạch Slime Mềm)")]
        public Sprite dishSlimeJelly;
        [Tooltip("Boss T1 — ID: dish_snake_grill (Thịt Nướng Độc Mãng Xà)")]
        public Sprite dishSnakeGrill;
        [Tooltip("Tầng 2 — ID: dish_smoked_meat (Thịt Xông Khói Tro Tàn)")]
        public Sprite dishSmokedMeat;
        [Tooltip("Boss T2 — ID: dish_boar_stew (Thịt Heo Rừng Hầm Đầm Lầy)")]
        public Sprite dishBoarStew;
        [Tooltip("Tầng 3 — ID: dish_ice_cream (Kem Đá Pha Lê Băng)")]
        public Sprite dishIceCream;
        [Tooltip("Boss T3 — ID: dish_golem_marrow (Tủy Đá Hấp Rêu Cổ)")]
        public Sprite dishGolemMarrow;
        [Tooltip("Tầng 4 — ID: dish_flame_steak (Thịt Tái Bốc Lửa)")]
        public Sprite dishFlameSteak;
        [Tooltip("Boss T4 — ID: dish_royal_feast (Bữa Tiệc Thiết Kỵ Hoàng Gia)")]
        public Sprite dishRoyalFeast;
        [Tooltip("Boss T5 — ID: dish_origin_soup (Canh Khởi Nguyên)")]
        public Sprite dishOriginSoup;

        [Header("=== 5. Mở rộng thêm (Tùy chọn nếu sau này thêm món mới) ===")]
        public List<ExtraIconEntry> extraIcons = new List<ExtraIconEntry>();

        private Dictionary<string, Sprite> lookup;

        private void OnEnable()
        {
            lookup = null;
        }

        private void OnValidate()
        {
            lookup = null;
        }

        /// <summary>Tra cứu nhanh Sprite PNG theo Item Id chuẩn Dungeon.</summary>
        public Sprite GetIcon(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            EnsureLookup();
            return lookup.TryGetValue(itemId.Trim(), out var sp) ? sp : null;
        }

        /// <summary>Lặp qua toàn bộ cặp (itemId, Sprite) đã gán ảnh để đồng bộ sang database các scene.</summary>
        public void ForEachAssignedIcon(Action<string, Sprite> callback)
        {
            if (callback == null) return;
            EnsureLookup();
            foreach (var kv in lookup)
            {
                if (kv.Value != null)
                {
                    callback(kv.Key, kv.Value);
                }
            }
        }

        private void EnsureLookup()
        {
            if (lookup != null) return;
            lookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

            // 4 vật phẩm tiêu hao
            Put("health_potion", healthPotion);
            Put("grenade_explo", grenadeExplo);
            Put("grenade_ice", grenadeIce);
            Put("grenade_poison", grenadePoison);

            // 13 nguyên liệu Dungeon (chuẩn ID Dungeon)
            Put("cave_mushroom", caveMushroom);
            Put("slime_gel", slimeGel);
            Put("bone_fragment", boneFragment);
            Put("snake_meat", snakeMeat);
            Put("dried_meat", driedMeat);
            Put("poison_moss", poisonMoss);
            Put("boar_shoulder", boarShoulder);
            Put("snow_crystal", snowCrystal);
            Put("frozen_slime", frozenSlime);
            Put("golem_core", golemCore);
            Put("fire_shard", fireShard);
            Put("knight_egg", knightEgg);
            Put("life_core", lifeCore);

            // 10 món ăn GDD 7.2
            Put("dish_mushroom_soup", dishMushroomSoup);
            Put("dish_slime_jelly", dishSlimeJelly);
            Put("dish_snake_grill", dishSnakeGrill);
            Put("dish_smoked_meat", dishSmokedMeat);
            Put("dish_boar_stew", dishBoarStew);
            Put("dish_ice_cream", dishIceCream);
            Put("dish_golem_marrow", dishGolemMarrow);
            Put("dish_flame_steak", dishFlameSteak);
            Put("dish_royal_feast", dishRoyalFeast);
            Put("dish_origin_soup", dishOriginSoup);

            // Alias tương thích ngược cho 4 nguyên liệu & 4 món ăn cũ đang dùng sẵn trong Restaurant_Hien.unity
            Put("monster_meat", driedMeat != null ? driedMeat : snakeMeat);
            Put("bomb_core", fireShard != null ? fireShard : grenadeExplo);
            Put("boss_rib", boarShoulder);
            Put("dish_soup", dishMushroomSoup);
            Put("dish_skewer", dishSnakeGrill);
            Put("dish_steak", dishFlameSteak);
            Put("dish_feast", dishRoyalFeast);

            // Mở rộng thêm nếu có
            if (extraIcons != null)
            {
                for (int i = 0; i < extraIcons.Count; i++)
                {
                    Put(extraIcons[i].itemId, extraIcons[i].icon);
                }
            }
        }

        private void Put(string id, Sprite sp)
        {
            if (!string.IsNullOrEmpty(id) && sp != null)
            {
                lookup[id.Trim()] = sp;
            }
        }
    }
}

