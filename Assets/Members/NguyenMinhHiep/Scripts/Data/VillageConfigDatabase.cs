using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DungeonEater.TranHuuHau.Data
{
    [Serializable]
    public class VillageItemConfigDto
    {
        public string id = "";
        public string displayName = "";
        public string category = "";
        public string description = "";
        public int buyPrice = 0;
        public int sellPrice = 0;
        public int maxStack = 5;
        public int requiredBossFloor = 0;
    }

    [Serializable]
    public class UpgradeMaterialDto
    {
        public string itemId = "";
        public string displayName = "";
        public int count = 1;
    }

    [Serializable]
    public class UpgradeLevelDto
    {
        public int level = 1;
        public int goldCost = 0;
        public int requiredBossFloor = 0;
        public int requiredReputation = 0;
        public string unlockText = "";
        public float lightDamage = 0f;
        public float heavyDamage = 0f;
        public float skillDamage = 0f;
        public string skillCooldown = "";
        public float reductionPercent = 0f;
        public float merchantDrainPerSecond = 0f;
        public List<UpgradeMaterialDto> materials = new List<UpgradeMaterialDto>();
    }

    [Serializable]
    public class UpgradeDefDto
    {
        public string id = "";
        public string displayName = "";
        public string description = "";
        public string iconName = "";
        public bool isWeapon = false;
        public List<UpgradeLevelDto> levels = new List<UpgradeLevelDto>();
    }

    [Serializable]
    public class VillageUpgradeCatalogRoot
    {
        public string version = "1.0.0";
        public string description = "";
        public List<VillageItemConfigDto> shopItems = new List<VillageItemConfigDto>();
        public List<VillageItemConfigDto> extraItems = new List<VillageItemConfigDto>();
        public List<UpgradeDefDto> upgrades = new List<UpgradeDefDto>();
    }

    /// <summary>
    /// Bộ nạp dữ liệu JSON trung tâm cho Làng Londo & Hệ thống Nâng cấp (Backend NguyenMinhHiep):
    /// - Đọc từ: Assets/Members/NguyenMinhHiep/Resources/Data/village_upgrade_config.json
    /// - Fallback khi Build: Resources.Load("Data/village_upgrade_config")
    /// </summary>
    public static class VillageConfigDatabase
    {
        private const string DIRECT_JSON_RELATIVE_PATH = "Members/NguyenMinhHiep/Resources/Data/village_upgrade_config.json";
        private const string RESOURCES_JSON_PATH = "Data/village_upgrade_config";

        private static bool isLoaded = false;
        private static VillageUpgradeCatalogRoot catalog = new VillageUpgradeCatalogRoot();

        public static VillageUpgradeCatalogRoot Catalog
        {
            get
            {
                EnsureLoaded();
                return catalog;
            }
        }

        public static void EnsureLoaded(bool forceReload = false)
        {
            if (isLoaded && !forceReload) return;

            string jsonText = null;
            string fullPath = Path.Combine(Application.dataPath, DIRECT_JSON_RELATIVE_PATH);

            if (File.Exists(fullPath))
            {
                try
                {
                    jsonText = File.ReadAllText(fullPath);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[VillageConfigDatabase] Không thể đọc file {fullPath}: {ex.Message}");
                }
            }

            if (string.IsNullOrEmpty(jsonText))
            {
                TextAsset ta = Resources.Load<TextAsset>(RESOURCES_JSON_PATH);
                if (ta != null) jsonText = ta.text;
            }

            if (!string.IsNullOrEmpty(jsonText))
            {
                try
                {
                    var parsed = JsonUtility.FromJson<VillageUpgradeCatalogRoot>(jsonText);
                    if (parsed != null) catalog = parsed;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[VillageConfigDatabase] Lỗi phân tích JSON village_upgrade_config.json: {ex.Message}");
                }
            }
            else
            {
                Debug.LogWarning("[VillageConfigDatabase] Không tìm thấy village_upgrade_config.json!");
            }

            isLoaded = true;
        }
    }
}

