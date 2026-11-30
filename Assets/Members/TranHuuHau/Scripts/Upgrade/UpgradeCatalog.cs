using System.Collections.Generic;

namespace DungeonEater.TranHuuHau.Upgrade
{
    public enum UpgradeId
    {
        Sword,
        Bow,
        Table,
        Oven,
        Cashier,
        Space
    }

    public class UpgradeMaterial
    {
        public readonly string itemId;
        public readonly string displayName;
        public readonly int count;

        public UpgradeMaterial(string itemId, string displayName, int count)
        {
            this.itemId = itemId;
            this.displayName = displayName;
            this.count = count;
        }
    }

    /// <summary>Dữ liệu 1 cấp độ: chi phí để LÊN cấp này, điều kiện mở khóa và chỉ số sau khi lên cấp.</summary>
    public class UpgradeLevelDef
    {
        public int level;
        public int goldCost;
        public UpgradeMaterial[] materials = new UpgradeMaterial[0];
        public int requiredBossFloor;      // 0 = không yêu cầu
        public int requiredReputation;     // 0 = không yêu cầu
        public string unlockText = "";

        // Trang bị: sát thương đánh thường / đòn mạnh / kỹ năng (0 = vũ khí không có đòn đó)
        public float lightDamage;
        public float heavyDamage;
        public float skillDamage;
        public string skillCooldown = "";

        // Nội thất: % giảm tốc độ trừ Reputation, hoặc tốc độ trừ của Thương nhân (điểm/s)
        public float reductionPercent;
        public float merchantDrainPerSecond;
    }

    public class UpgradeDef
    {
        public UpgradeId id;
        public string displayName;
        public string description;
        public string iconName;
        public bool isWeapon;
        public UpgradeLevelDef[] levels;   // levels[0] = Lv.1 (gốc)

        public int MaxLevel => levels.Length;
        public UpgradeLevelDef GetLevel(int level) => levels[UnityEngine.Mathf.Clamp(level, 1, levels.Length) - 1];
    }

    /// <summary>
    /// Bảng nâng cấp lấy nguyên từ báo cáo "Dungeon Eater.md":
    /// - Mục 7.5 Bảng ma trận trang bị (Kiếm, Cung: Lv.1 → Lv.4, mở khóa theo Boss Tầng 1/2/3).
    /// - Mục 7.6 Bảng ma trận nội thất (Bàn ghế, Lò nướng, Quầy thu ngân, Không gian quán: Lv.1 → Lv.3).
    /// Mã nguyên liệu dùng đúng mã của hòm đồ chung (GameSessionManager / VillageItemData).
    /// </summary>
    public static class UpgradeCatalog
    {
        public const string SnakeMeat = "snake_meat";
        public const string BoneFragment = "bone_fragment";
        public const string CaveMushroom = "cave_mushroom";
        public const string BoarShoulder = "boar_shoulder";
        public const string PoisonMoss = "poison_moss";
        public const string GolemCore = "golem_core";
        public const string SnowCrystal = "snow_crystal";

        /// <summary>Thương nhân mất -0.5 điểm/s khi chờ (Mục 7.6), Dân làng -0.2 điểm/s.</summary>
        public const float BaseMerchantDrain = 0.5f;

        private static Dictionary<UpgradeId, UpgradeDef> defs;

        public static IEnumerable<UpgradeId> WeaponIds => new[] { UpgradeId.Sword, UpgradeId.Bow };
        public static IEnumerable<UpgradeId> FurnitureIds => new[] { UpgradeId.Table, UpgradeId.Oven, UpgradeId.Cashier, UpgradeId.Space };

        public static UpgradeDef Get(UpgradeId id)
        {
            if (defs == null) Build();
            return defs[id];
        }

        private static UpgradeMaterial M(string id, string name, int count) => new UpgradeMaterial(id, name, count);

        private static void Build()
        {
            defs = new Dictionary<UpgradeId, UpgradeDef>();

            // ---------------- 7.5 TRANG BỊ ----------------
            defs[UpgradeId.Sword] = new UpgradeDef
            {
                id = UpgradeId.Sword,
                displayName = "Kiếm Thợ Săn",
                description = "Mỗi cấp tăng sát thương đánh thường, đòn mạnh và kỹ năng.",
                iconName = "Upgrade_Sword",
                isWeapon = true,
                levels = new[]
                {
                    new UpgradeLevelDef { level = 1, lightDamage = 20, heavyDamage = 40, skillDamage = 60, skillCooldown = "60s", unlockText = "Mặc định đầu game" },
                    new UpgradeLevelDef { level = 2, goldCost = 150, requiredBossFloor = 1, lightDamage = 30, heavyDamage = 55, skillDamage = 85, skillCooldown = "60s",
                        materials = new[] { M(SnakeMeat, "Thịt nạc Rắn khổng lồ", 1), M(BoneFragment, "Mẩu xương vụn", 3) }, unlockText = "Hạ Boss Tầng 1" },
                    new UpgradeLevelDef { level = 3, goldCost = 450, requiredBossFloor = 2, lightDamage = 40, heavyDamage = 80, skillDamage = 125, skillCooldown = "2 phút",
                        materials = new[] { M(BoarShoulder, "Nạc vai heo rừng", 1), M(PoisonMoss, "Củ rêu lọc độc", 4) }, unlockText = "Hạ Boss Tầng 2" },
                    new UpgradeLevelDef { level = 4, goldCost = 950, requiredBossFloor = 3, lightDamage = 50, heavyDamage = 120, skillDamage = 180, skillCooldown = "2 phút",
                        materials = new[] { M(GolemCore, "Tủy đá nguyên khối", 1), M(SnowCrystal, "Tinh thể tuyết vụn", 5) }, unlockText = "Hạ Boss Tầng 3" },
                }
            };

            defs[UpgradeId.Bow] = new UpgradeDef
            {
                id = UpgradeId.Bow,
                displayName = "Cung Tầm Xa",
                description = "Mỗi cấp tăng sát thương bắn nhanh và mũi tên kỹ năng (bắn tụ lực tăng theo kỹ năng).",
                iconName = "Upgrade_Bow",
                isWeapon = true,
                levels = new[]
                {
                    new UpgradeLevelDef { level = 1, lightDamage = 5, skillDamage = 45, skillCooldown = "60s", unlockText = "Mặc định đầu game" },
                    new UpgradeLevelDef { level = 2, goldCost = 150, requiredBossFloor = 1, lightDamage = 10, skillDamage = 65, skillCooldown = "60s",
                        materials = new[] { M(SnakeMeat, "Thịt nạc Rắn khổng lồ", 1), M(CaveMushroom, "Nấm hang phát quang", 3) }, unlockText = "Hạ Boss Tầng 1" },
                    new UpgradeLevelDef { level = 3, goldCost = 450, requiredBossFloor = 2, lightDamage = 15, skillDamage = 100, skillCooldown = "2 phút",
                        materials = new[] { M(BoarShoulder, "Nạc vai heo rừng", 1), M(PoisonMoss, "Củ rêu lọc độc", 4) }, unlockText = "Hạ Boss Tầng 2" },
                    new UpgradeLevelDef { level = 4, goldCost = 950, requiredBossFloor = 3, lightDamage = 20, skillDamage = 150, skillCooldown = "2 phút",
                        materials = new[] { M(GolemCore, "Tủy đá nguyên khối", 1), M(SnowCrystal, "Tinh thể tuyết vụn", 5) }, unlockText = "Hạ Boss Tầng 3" },
                }
            };

            // ---------------- 7.6 NỘI THẤT ----------------
            defs[UpgradeId.Table] = new UpgradeDef
            {
                id = UpgradeId.Table,
                displayName = "Bàn ghế ăn",
                description = "Giảm tốc độ trừ Danh tiếng khi khách ngồi chờ món.",
                iconName = "Upgrade_Table",
                levels = new[]
                {
                    new UpgradeLevelDef { level = 1, unlockText = "Có sẵn 4 bộ ban đầu" },
                    new UpgradeLevelDef { level = 2, goldCost = 250, requiredBossFloor = 1, reductionPercent = 15, unlockText = "Vượt qua Tầng 1 Dungeon" },
                    new UpgradeLevelDef { level = 3, goldCost = 650, requiredBossFloor = 3, reductionPercent = 30, unlockText = "Vượt qua Tầng 3 Dungeon" },
                }
            };

            defs[UpgradeId.Oven] = new UpgradeDef
            {
                id = UpgradeId.Oven,
                displayName = "Lò nướng",
                description = "Giảm Danh tiếng bị trừ khi khách chờ quá lâu rồi bỏ về.",
                iconName = "Upgrade_Oven",
                levels = new[]
                {
                    new UpgradeLevelDef { level = 1, unlockText = "Có sẵn 1" },
                    new UpgradeLevelDef { level = 2, goldCost = 200, requiredBossFloor = 1, reductionPercent = 15, unlockText = "Vượt qua Tầng 1 Dungeon" },
                    new UpgradeLevelDef { level = 3, goldCost = 550, requiredBossFloor = 2, reductionPercent = 30, unlockText = "Vượt qua Tầng 2 Dungeon" },
                }
            };

            defs[UpgradeId.Cashier] = new UpgradeDef
            {
                id = UpgradeId.Cashier,
                displayName = "Quầy thu ngân",
                description = "Giảm thêm tốc độ trừ Danh tiếng toàn quán.",
                iconName = "Upgrade_Counter",
                levels = new[]
                {
                    new UpgradeLevelDef { level = 1, unlockText = "Mặc định đầu game" },
                    new UpgradeLevelDef { level = 2, goldCost = 300, requiredBossFloor = 2, reductionPercent = 10, unlockText = "Vượt qua Tầng 2 Dungeon" },
                    new UpgradeLevelDef { level = 3, goldCost = 850, requiredBossFloor = 4, reductionPercent = 20, unlockText = "Vượt qua Tầng 4 Dungeon" },
                }
            };

            defs[UpgradeId.Space] = new UpgradeDef
            {
                id = UpgradeId.Space,
                displayName = "Không gian quán",
                description = "Thương nhân bớt khó tính: giảm tốc độ trừ Danh tiếng khi Thương nhân chờ.",
                iconName = "Upgrade_Space",
                levels = new[]
                {
                    new UpgradeLevelDef { level = 1, merchantDrainPerSecond = 0.5f, unlockText = "Mặc định đầu game" },
                    new UpgradeLevelDef { level = 2, goldCost = 400, requiredReputation = 200, merchantDrainPerSecond = 0.35f, unlockText = "Tích lũy đạt 200 Danh tiếng" },
                    new UpgradeLevelDef { level = 3, goldCost = 900, requiredReputation = 400, merchantDrainPerSecond = 0.25f, unlockText = "Tích lũy đạt 400 Danh tiếng" },
                }
            };
        }
    }
}
