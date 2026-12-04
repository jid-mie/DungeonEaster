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
        public int maxStack = 5;
        public int requiredBossFloor = 0;
        public Sprite icon;

        public VillageItemData() { }

        public VillageItemData(string id, string displayName, string category, string description,
            int buyPrice, int sellPrice, int maxStack, Sprite icon = null, int requiredBossFloor = 0)
        {
            this.id = id;
            this.displayName = displayName;
            this.category = category;
            this.description = description;
            this.buyPrice = buyPrice;
            this.sellPrice = sellPrice;
            this.maxStack = maxStack;
            this.icon = icon;
            this.requiredBossFloor = requiredBossFloor;
        }

        // ================= ĐỌC 100% TỪ village_upgrade_config.json =================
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

            shopItems = new List<VillageItemData>();
            itemDatabase = new Dictionary<string, VillageItemData>(StringComparer.OrdinalIgnoreCase);

            var root = VillageConfigDatabase.Catalog;
            if (root != null)
            {
                if (root.shopItems != null)
                {
                    for (int i = 0; i < root.shopItems.Count; i++)
                    {
                        var dto = root.shopItems[i];
                        if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                        var item = FromDto(dto);
                        shopItems.Add(item);
                        itemDatabase[item.id] = item;
                    }
                }

                if (root.extraItems != null)
                {
                    for (int i = 0; i < root.extraItems.Count; i++)
                    {
                        var dto = root.extraItems[i];
                        if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                        var item = FromDto(dto);
                        itemDatabase[item.id] = item;
                    }
                }
            }
        }

        private static VillageItemData FromDto(VillageItemConfigDto dto)
        {
            return new VillageItemData(
                dto.id,
                dto.displayName,
                dto.category,
                dto.description,
                dto.buyPrice,
                dto.sellPrice,
                Mathf.Max(1, dto.maxStack),
                null,
                Mathf.Max(0, dto.requiredBossFloor)
            );
        }
    }
}
