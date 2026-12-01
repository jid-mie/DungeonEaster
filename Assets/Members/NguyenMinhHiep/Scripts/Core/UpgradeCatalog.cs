using System;
using System.Collections.Generic;
using DungeonEater.TranHuuHau.Data;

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

        public float lightDamage;
        public float heavyDamage;
        public float skillDamage;
        public string skillCooldown = "";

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

        public int MaxLevel => levels != null && levels.Length > 0 ? levels.Length : 1;
        public UpgradeLevelDef GetLevel(int level) => levels[UnityEngine.Mathf.Clamp(level, 1, levels.Length) - 1];
    }

    /// <summary>
    /// Bảng nâng cấp Trang bị (7.5) & Nội thất (7.6) — đọc 100% từ village_upgrade_config.json qua VillageConfigDatabase.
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

        public const float BaseMerchantDrain = 0.5f;

        private static Dictionary<UpgradeId, UpgradeDef> defs;

        public static IEnumerable<UpgradeId> WeaponIds => new[] { UpgradeId.Sword, UpgradeId.Bow };
        public static IEnumerable<UpgradeId> FurnitureIds => new[] { UpgradeId.Table, UpgradeId.Oven, UpgradeId.Cashier, UpgradeId.Space };

        public static UpgradeDef Get(UpgradeId id)
        {
            if (defs == null) BuildFromJson();
            if (defs.TryGetValue(id, out var def)) return def;

            // Fallback an toàn tối thiểu nếu JSON thiếu nhánh
            return new UpgradeDef
            {
                id = id,
                displayName = id.ToString(),
                levels = new[] { new UpgradeLevelDef { level = 1, lightDamage = 1, heavyDamage = 1, skillDamage = 1, merchantDrainPerSecond = BaseMerchantDrain } }
            };
        }

        private static void BuildFromJson()
        {
            defs = new Dictionary<UpgradeId, UpgradeDef>();
            var root = VillageConfigDatabase.Catalog;
            if (root == null || root.upgrades == null) return;

            for (int i = 0; i < root.upgrades.Count; i++)
            {
                var dto = root.upgrades[i];
                if (dto == null || !Enum.TryParse(dto.id, true, out UpgradeId uid)) continue;

                var levelList = new List<UpgradeLevelDef>();
                if (dto.levels != null)
                {
                    for (int j = 0; j < dto.levels.Count; j++)
                    {
                        var l = dto.levels[j];
                        if (l == null) continue;

                        var mats = new List<UpgradeMaterial>();
                        if (l.materials != null)
                        {
                            for (int m = 0; m < l.materials.Count; m++)
                            {
                                var md = l.materials[m];
                                if (md != null && !string.IsNullOrEmpty(md.itemId))
                                    mats.Add(new UpgradeMaterial(md.itemId, md.displayName, md.count));
                            }
                        }

                        levelList.Add(new UpgradeLevelDef
                        {
                            level = l.level,
                            goldCost = l.goldCost,
                            requiredBossFloor = l.requiredBossFloor,
                            requiredReputation = l.requiredReputation,
                            unlockText = l.unlockText ?? "",
                            lightDamage = l.lightDamage,
                            heavyDamage = l.heavyDamage,
                            skillDamage = l.skillDamage,
                            skillCooldown = l.skillCooldown ?? "",
                            reductionPercent = l.reductionPercent,
                            merchantDrainPerSecond = l.merchantDrainPerSecond,
                            materials = mats.ToArray()
                        });
                    }
                }

                if (levelList.Count == 0)
                    levelList.Add(new UpgradeLevelDef { level = 1 });

                defs[uid] = new UpgradeDef
                {
                    id = uid,
                    displayName = dto.displayName,
                    description = dto.description,
                    iconName = dto.iconName,
                    isWeapon = dto.isWeapon,
                    levels = levelList.ToArray()
                };
            }
        }
    }
}
