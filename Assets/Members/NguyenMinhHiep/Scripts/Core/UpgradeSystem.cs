using System;
using System.Collections.Generic;
using UnityEngine;
using DungeonEater.Session;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.Data;
using DungeonEater.TranHuuHau.Inventory;

namespace DungeonEater.TranHuuHau.Upgrade
{
    /// <summary>
    /// Trạng thái 1 lựa chọn nâng cấp tại thời điểm hiện tại (để UI hiển thị và để kiểm tra trước khi mua).
    /// </summary>
    public class UpgradeCheck
    {
        public UpgradeDef def;
        public int currentLevel;
        public bool isMax;
        public UpgradeLevelDef next;           // null nếu đã tối đa
        public bool unlocked;                  // đã đạt điều kiện Boss / Danh tiếng
        public string lockReason = "";
        public bool goldOk;
        public bool materialsOk;
        public readonly List<KeyValuePair<UpgradeMaterial, int>> materialHave = new List<KeyValuePair<UpgradeMaterial, int>>();

        public bool CanUpgrade => !isMax && unlocked && goldOk && materialsOk;
    }

    /// <summary>
    /// Hệ thống nâng cấp Trang bị & Nội thất theo báo cáo (mục 7.5, 7.6):
    /// - Cấp độ + danh sách Boss đã hạ được lưu trong GameSessionManager.Data (ghi ra file save khi ngủ).
    /// - Trừ Vàng / Nguyên liệu qua VillageWallet / VillageInventory nếu đang ở Làng (giữ đồng bộ UI), ngược lại trừ thẳng vào Session.
    /// - Tự ghi nhận Boss đã hạ bằng cách nghe sự kiện OnBossDefeated của 5 Boss (Tầng 1 → 5).
    /// - Cung cấp hệ số hiệu ứng cho HunterPlayer (sát thương) và TavernCustomer (tốc độ trừ Danh tiếng).
    /// </summary>
    public static class UpgradeSystem
    {
        public static event Action OnChanged;

        // Dùng khi chạy thẳng 1 scene trong Editor mà chưa có GameSessionManager
        private static readonly SessionSaveData fallbackData = new SessionSaveData();

        private static SessionSaveData Data
        {
            get
            {
                var data = GameSessionManager.Instance != null ? GameSessionManager.Instance.Data : fallbackData;
                if (data.defeatedBossFloors == null) data.defeatedBossFloors = new List<int>();
                return data;
            }
        }

        // ============================== CẤP ĐỘ ==============================

        public static int GetLevel(UpgradeId id)
        {
            var d = Data;
            int lv;
            switch (id)
            {
                case UpgradeId.Sword: lv = d.swordLevel; break;
                case UpgradeId.Bow: lv = d.bowLevel; break;
                case UpgradeId.Table: lv = d.tableLevel; break;
                case UpgradeId.Oven: lv = d.ovenLevel; break;
                case UpgradeId.Cashier: lv = d.cashierLevel; break;
                default: lv = d.spaceLevel; break;
            }
            return Mathf.Clamp(lv, 1, UpgradeCatalog.Get(id).MaxLevel);
        }

        private static void SetLevel(UpgradeId id, int level)
        {
            var d = Data;
            switch (id)
            {
                case UpgradeId.Sword: d.swordLevel = level; break;
                case UpgradeId.Bow: d.bowLevel = level; break;
                case UpgradeId.Table: d.tableLevel = level; break;
                case UpgradeId.Oven: d.ovenLevel = level; break;
                case UpgradeId.Cashier: d.cashierLevel = level; break;
                default: d.spaceLevel = level; break;
            }
        }

        // ============================== BOSS ĐÃ HẠ ==============================

        public static bool IsFloorCleared(int floor) => Data.defeatedBossFloors.Contains(floor);

        public static void MarkFloorCleared(int floor)
        {
            if (floor <= 0 || IsFloorCleared(floor)) return;
            Data.defeatedBossFloors.Add(floor);
            Data.defeatedBossFloors.Sort();
            Debug.Log($"[UpgradeSystem] Ghi nhận đã hạ Boss Tầng {floor} → mở khóa nâng cấp tương ứng.");
            OnChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void HookBossEvents()
        {
            // Bảng 7.4: Tầng 1 Rắn Khổng Lồ, Tầng 2 Lợn Rừng, Tầng 3 Người Đá, Tầng 4 Đôi Hiệp Sĩ, Tầng 5 Gwyn
            NguyenVanHai.Enemies.BossGiantSnakeAI.OnBossDefeated += () => MarkFloorCleared(1);
            NguyenVanHai.Enemies.BossKingBoarAI.OnBossDefeated += () => MarkFloorCleared(2);
            NguyenVanHai.Enemies.BossStoneGolemAI.OnBossDefeated += () => MarkFloorCleared(3);
            NguyenVanHai.Enemies.BossSwordKnightAI.OnDualBossDefeated += () => MarkFloorCleared(4);
            NguyenVanHai.Enemies.BossGwynAI.OnBossDefeated += () => MarkFloorCleared(5);
        }

        // ============================== VÍ & HÒM ĐỒ ==============================

        public static int Gold =>
            PlayerWallet.Instance != null ? PlayerWallet.Instance.Gold :
            (VillageWallet.Instance != null ? VillageWallet.Instance.Gold : Data.gold);

        public static int Reputation =>
            PlayerWallet.Instance != null ? PlayerWallet.Instance.Reputation :
            (VillageWallet.Instance != null ? VillageWallet.Instance.Reputation : Data.reputation);

        public static int CountItem(string itemId)
        {
            int total = 0;

            if (PlayerInventory.Instance != null)
            {
                foreach (var slot in PlayerInventory.Instance.Slots)
                {
                    if (slot != null && !slot.IsEmpty && slot.item != null &&
                        string.Equals(slot.item.id, itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        total += slot.count;
                    }
                }
                return total;
            }

            if (VillageInventory.Instance != null)
            {
                foreach (var slot in VillageInventory.Instance.Slots)
                {
                    if (slot != null && !slot.IsEmpty && slot.item.id == itemId) total += slot.count;
                }
                return total;
            }

            foreach (var slot in Data.bagSlots) if (slot != null && !slot.IsEmpty && slot.itemId == itemId) total += slot.count;
            foreach (var slot in Data.quickSlots) if (slot != null && !slot.IsEmpty && slot.itemId == itemId) total += slot.count;
            return total;
        }

        private static bool SpendGold(int amount)
        {
            if (amount <= 0) return true;
            if (PlayerWallet.Instance != null) return PlayerWallet.Instance.TrySpendGold(amount);
            if (VillageWallet.Instance != null) return VillageWallet.Instance.SpendGold(amount);

            var d = Data;
            if (d.gold < amount) return false;
            d.gold -= amount;
            return true;
        }

        private static void RemoveItems(string itemId, int amount)
        {
            if (amount <= 0) return;

            if (PlayerInventory.Instance != null)
            {
                var inv = PlayerInventory.Instance;
                for (int i = 0; i < inv.Slots.Count && amount > 0; i++)
                {
                    var slot = inv.Slots[i];
                    if (slot == null || slot.IsEmpty || slot.item == null ||
                        !string.Equals(slot.item.id, itemId, StringComparison.OrdinalIgnoreCase)) continue;
                    int take = Mathf.Min(amount, slot.count);
                    if (inv.TryRemoveAt(i, take)) amount -= take;
                }
                return;
            }

            if (VillageInventory.Instance != null)
            {
                var inv = VillageInventory.Instance;
                for (int i = 0; i < inv.Slots.Count && amount > 0; i++)
                {
                    var slot = inv.Slots[i];
                    if (slot == null || slot.IsEmpty || slot.item.id != itemId) continue;
                    int take = Mathf.Min(amount, slot.count);
                    if (inv.RemoveItem(i, take)) amount -= take;
                }
                return;
            }

            amount = RemoveFrom(Data.bagSlots, itemId, amount);
            RemoveFrom(Data.quickSlots, itemId, amount);
        }

        private static int RemoveFrom(List<SessionItemSlot> slots, string itemId, int amount)
        {
            for (int i = 0; i < slots.Count && amount > 0; i++)
            {
                var slot = slots[i];
                if (slot == null || slot.IsEmpty || slot.itemId != itemId) continue;
                int take = Mathf.Min(amount, slot.count);
                slot.count -= take;
                amount -= take;
                if (slot.count <= 0) slot.Clear();
            }
            return amount;
        }

        public static Sprite GetItemIcon(string itemId)
        {
            var item = VillageItemData.GetItem(itemId);
            if (item != null && item.icon != null) return item.icon;
            return GameSessionManager.Instance != null ? GameSessionManager.Instance.GetIcon(itemId) : null;
        }

        // ============================== KIỂM TRA & MUA ==============================

        public static UpgradeCheck Check(UpgradeId id)
        {
            var def = UpgradeCatalog.Get(id);
            var check = new UpgradeCheck { def = def, currentLevel = GetLevel(id) };
            check.isMax = check.currentLevel >= def.MaxLevel;
            if (check.isMax) return check;

            var next = def.GetLevel(check.currentLevel + 1);
            check.next = next;

            check.unlocked = true;
            if (next.requiredBossFloor > 0 && !IsFloorCleared(next.requiredBossFloor))
            {
                check.unlocked = false;
                check.lockReason = $"Cần hạ Boss Tầng {next.requiredBossFloor}";
            }
            else if (next.requiredReputation > 0 && Reputation < next.requiredReputation)
            {
                check.unlocked = false;
                check.lockReason = $"Cần {next.requiredReputation} Danh tiếng (đang có {Reputation})";
            }

            check.goldOk = Gold >= next.goldCost;
            check.materialsOk = true;
            foreach (var mat in next.materials)
            {
                int have = CountItem(mat.itemId);
                check.materialHave.Add(new KeyValuePair<UpgradeMaterial, int>(mat, have));
                if (have < mat.count) check.materialsOk = false;
            }
            return check;
        }

        public static bool TryUpgrade(UpgradeId id, out string message)
        {
            var check = Check(id);
            var def = check.def;

            if (check.isMax) { message = $"{def.displayName} đã đạt cấp tối đa (Lv.{def.MaxLevel})!"; return false; }
            if (!check.unlocked) { message = $"Chưa mở khóa: {check.lockReason}."; return false; }
            if (!check.materialsOk)
            {
                foreach (var pair in check.materialHave)
                {
                    if (pair.Value < pair.Key.count)
                    {
                        message = $"Thiếu nguyên liệu: cần {pair.Key.count}x {pair.Key.displayName} (đang có {pair.Value}).";
                        return false;
                    }
                }
            }
            if (!check.goldOk) { message = $"Không đủ Vàng: cần {check.next.goldCost}, đang có {Gold}."; return false; }

            if (!SpendGold(check.next.goldCost)) { message = "Không đủ Vàng!"; return false; }
            foreach (var mat in check.next.materials) RemoveItems(mat.itemId, mat.count);

            SetLevel(id, check.next.level);
            message = $"Nâng cấp {def.displayName} lên Lv.{check.next.level} thành công!";
            Debug.Log($"[UpgradeSystem] {message}");
            OnChanged?.Invoke();
            return true;
        }

        // ============================== HIỆU ỨNG ==============================

        private static float Ratio(UpgradeId id, Func<UpgradeLevelDef, float> stat)
        {
            var def = UpgradeCatalog.Get(id);
            float baseValue = stat(def.GetLevel(1));
            if (baseValue <= 0f) return 1f;
            return stat(def.GetLevel(GetLevel(id))) / baseValue;
        }

        // Sát thương trong game = chỉ số gốc của HunterPlayer (dungeon_combat_config.json) × tỉ lệ tăng theo bảng 7.5,
        // để Lv.1 giữ nguyên cân bằng hiện tại và mỗi cấp tăng đúng tỉ lệ báo cáo.
        public static float SwordLightMultiplier => Ratio(UpgradeId.Sword, l => l.lightDamage);
        public static float SwordHeavyMultiplier => Ratio(UpgradeId.Sword, l => l.heavyDamage);
        public static float SwordSkillMultiplier => Ratio(UpgradeId.Sword, l => l.skillDamage);
        public static float BowLightMultiplier => Ratio(UpgradeId.Bow, l => l.lightDamage);
        public static float BowSkillMultiplier => Ratio(UpgradeId.Bow, l => l.skillDamage);
        /// <summary>Báo cáo không có cột đòn mạnh cho Cung → bắn tụ lực tăng theo tỉ lệ của kỹ năng.</summary>
        public static float BowChargeMultiplier => BowSkillMultiplier;

        private static float Reduction(UpgradeId id) => UpgradeCatalog.Get(id).GetLevel(GetLevel(id)).reductionPercent / 100f;

        /// <summary>
        /// Hệ số tốc độ tụt thanh kiên nhẫn khi khách ngồi chờ món (thanh kiên nhẫn hết → khách bỏ về, trừ Danh tiếng).
        /// Bàn ghế (giảm khi chờ món) × Quầy thu ngân (giảm toàn quán) × Không gian quán (riêng Thương nhân).
        /// </summary>
        public static float WaitingPatienceDrainMultiplier(bool isMerchant)
        {
            float mult = (1f - Reduction(UpgradeId.Table)) * (1f - Reduction(UpgradeId.Cashier));
            if (isMerchant)
            {
                float drain = UpgradeCatalog.Get(UpgradeId.Space).GetLevel(GetLevel(UpgradeId.Space)).merchantDrainPerSecond;
                mult *= drain / UpgradeCatalog.BaseMerchantDrain;
            }
            return Mathf.Clamp(mult, 0.05f, 1f);
        }

        /// <summary>Hệ số Danh tiếng bị trừ khi khách bực mình bỏ về: Lò nướng × Quầy thu ngân.</summary>
        public static float AngryPenaltyMultiplier =>
            Mathf.Clamp01((1f - Reduction(UpgradeId.Oven)) * (1f - Reduction(UpgradeId.Cashier)));

        // ============================== HỖ TRỢ TEST ==============================

        /// <summary>Chỉ dùng khi test (Editor / Development Build): đánh dấu đã hạ toàn bộ Boss.</summary>
        public static void DebugClearAllFloors()
        {
            for (int f = 1; f <= 5; f++) if (!IsFloorCleared(f)) Data.defeatedBossFloors.Add(f);
            OnChanged?.Invoke();
        }

        /// <summary>Chỉ dùng khi test: thêm đủ nguyên liệu nâng cấp vào hòm đồ Làng.</summary>
        public static void DebugGiveMaterials()
        {
            var inv = VillageInventory.Instance;
            if (inv == null) return;
            string[] ids = { UpgradeCatalog.SnakeMeat, UpgradeCatalog.BoneFragment, UpgradeCatalog.CaveMushroom, UpgradeCatalog.BoarShoulder,
                             UpgradeCatalog.PoisonMoss, UpgradeCatalog.GolemCore, UpgradeCatalog.SnowCrystal };
            foreach (var id in ids)
            {
                var item = VillageItemData.GetItem(id);
                if (item != null) inv.AddItem(item, 5);
            }
            OnChanged?.Invoke();
        }
    }
}
