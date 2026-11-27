using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>3 nấc chất lượng món ăn theo GDD Mục 3.2.2 (kết quả từ Minigame QTE nấu ăn).</summary>
    public enum DishQuality
    {
        Worst = 0,
        Good = 1,
        Perfect = 2
    }

    public static class DishQualityHelper
    {
        public static string Label(DishQuality q)
        {
            switch (q)
            {
                case DishQuality.Perfect: return "Hoàn hảo";
                case DishQuality.Worst: return "Tệ";
                default: return "Tốt";
            }
        }

        public static Color Color(DishQuality q)
        {
            switch (q)
            {
                case DishQuality.Perfect: return UIKit.Highlight;
                case DishQuality.Worst: return UIKit.Bad;
                default: return UIKit.Good;
            }
        }
    }

    [Serializable]
    public class InventorySlot
    {
        public ItemData item;
        public int count;
        public DishQuality quality = DishQuality.Good;

        public bool IsEmpty => item == null || count <= 0;

        public void Clear()
        {
            item = null;
            count = 0;
            quality = DishQuality.Good;
        }
    }

    /// <summary>
    /// Hòm đồ (Balo) dạng ô: mỗi ô chứa 1 loại vật phẩm, xếp chồng tới ItemData.maxStack.
    /// GDD: "Balo có giới hạn slot; người chơi phải bỏ hoặc ưu tiên loot khi đầy" -> mọi thao tác thêm
    /// đều all-or-nothing, không bao giờ âm thầm xóa đồ.
    /// Chứa cả nguyên liệu lẫn món đã nấu (món nấu xong vào hòm đồ, mang ra bàn phục vụ).
    /// Gồm các ô túi + ô quick item (số ô theo restaurant_config.json). Mảng Slots: [0..bag-1] là túi, sau đó là quick item.
    /// Món ăn ưu tiên vào ô quick item, nguyên liệu ưu tiên vào túi.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInventory : MonoBehaviour
    {
        public static PlayerInventory Instance { get; private set; }

        // Số ô túi / quick item và đồ khởi đầu: lấy từ restaurant_config.json (RestaurantDatabase)
        private int bagSlotCount;
        private int quickSlotCount;

        [Header("Asset ItemData để tra theo id (số lượng khởi đầu lấy từ JSON, bỏ qua amount ở đây)")]
        [SerializeField] private List<ItemAmount> startingItems = new List<ItemAmount>();

        private InventorySlot[] slots;

        public int BagSlotCount => bagSlotCount;
        public int QuickSlotCount => quickSlotCount;
        public int SlotCount => bagSlotCount + quickSlotCount;
        public bool IsQuickSlot(int index) => index >= bagSlotCount && index < SlotCount;
        /// <summary>Chỉ số trong Slots của ô quick item thứ k (0-based).</summary>
        public int QuickSlotIndex(int k) => bagSlotCount + k;
        public IReadOnlyList<InventorySlot> Slots => slots;
        public event Action OnChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);

            var cfg = RestaurantDatabase.Inventory;
            bagSlotCount = Mathf.Max(1, cfg.bagSlotCount);
            quickSlotCount = Mathf.Max(0, cfg.quickSlotCount);

            ResetToStart();
        }

        /// <summary>Xóa hòm đồ rồi nạp lại đồ khởi đầu theo inventory.startingItems trong restaurant_config.json.</summary>
        public void ResetToStart()
        {
            slots = CreateSlots(SlotCount);

            // Đăng ký các ItemData asset (đồng thời ghi đè số liệu từ JSON) để tra theo id
            foreach (var known in startingItems) RestaurantDatabase.RegisterItemAsset(known.item);
            var kitchen = Kitchen.Instance != null ? Kitchen.Instance : FindObjectOfType<Kitchen>();
            if (kitchen != null) kitchen.ApplyConfig();

            foreach (var start in RestaurantDatabase.Inventory.startingItems)
            {
                if (start == null || start.amount <= 0) continue;
                var item = RestaurantDatabase.GetItemAsset(start.itemId);
                if (item == null)
                {
                    Debug.LogWarning($"[PlayerInventory] Đồ khởi đầu '{start.itemId}' không có ItemData asset tương ứng trong scene.");
                    continue;
                }
                if (!TryAdd(item, start.amount))
                {
                    Debug.LogWarning($"[PlayerInventory] Không đủ ô để thêm đồ khởi đầu {start.amount}x {item.displayName}.");
                }
            }
            OnChanged?.Invoke();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public int UsedSlots
        {
            get
            {
                int used = 0;
                foreach (var s in slots) if (!s.IsEmpty) used++;
                return used;
            }
        }

        public int Count(ItemData item)
        {
            int total = 0;
            foreach (var s in slots)
            {
                if (s.item == item) total += s.count;
            }
            return total;
        }

        /// <summary>Số lượng tối đa của item còn nhét vừa hòm đồ.</summary>
        public int SpaceFor(ItemData item)
        {
            return SpaceFor(slots, item);
        }

        public bool TryAdd(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return false;
            if (SpaceFor(item) < amount) return false;
            Add(slots, item, amount, bagSlotCount);
            OnChanged?.Invoke();
            return true;
        }

        public bool TryRemove(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return false;
            if (Count(item) < amount) return false;
            Remove(slots, item, amount, bagSlotCount);
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>Lấy đồ từ đúng 1 ô (vd bấm vào ô để giao món).</summary>
        public bool TryRemoveAt(int index, int amount)
        {
            if (index < 0 || index >= slots.Length || amount <= 0) return false;
            var s = slots[index];
            if (s.IsEmpty || s.count < amount) return false;
            s.count -= amount;
            if (s.count <= 0) s.Clear();
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Chuyển đồ giữa 2 ô: ô đích trống -> chuyển sang; cùng loại -> gộp tới maxStack (dư giữ lại ô cũ);
        /// khác loại -> đổi chỗ.
        /// </summary>
        public bool Move(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= slots.Length || to >= slots.Length) return false;
            var a = slots[from];
            var b = slots[to];
            if (a.IsEmpty) return false;

            if (b.IsEmpty)
            {
                b.item = a.item;
                b.count = a.count;
                b.quality = a.quality;
                a.Clear();
            }
            else if (b.item == a.item && (!a.item.IsDish || b.quality == a.quality))
            {
                int put = Mathf.Min(a.count, a.item.maxStack - b.count);
                if (put <= 0) return false;
                b.count += put;
                a.count -= put;
                if (a.count <= 0) a.Clear();
            }
            else
            {
                var item = a.item;
                int count = a.count;
                var qual = a.quality;
                a.item = b.item;
                a.count = b.count;
                a.quality = b.quality;
                b.item = item;
                b.count = count;
                b.quality = qual;
            }
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Kiểm tra đổi đồ (vd nấu ăn: trừ nguyên liệu, thêm món). Tính trên bản sao vì nguyên liệu
        /// dùng hết có thể giải phóng ô cho món mới.
        /// </summary>
        public bool CanExchange(IList<ItemAmount> remove, ItemAmount add, DishQuality quality = DishQuality.Good)
        {
            return Simulate(remove, add, quality) != null;
        }

        public bool TryExchange(IList<ItemAmount> remove, ItemAmount add, DishQuality quality = DishQuality.Good)
        {
            var result = Simulate(remove, add, quality);
            if (result == null) return false;
            slots = result;
            OnChanged?.Invoke();
            return true;
        }

        private InventorySlot[] Simulate(IList<ItemAmount> remove, ItemAmount add, DishQuality addQuality)
        {
            var copy = CreateSlots(slots.Length);
            for (int i = 0; i < slots.Length; i++)
            {
                copy[i].item = slots[i].item;
                copy[i].count = slots[i].count;
                copy[i].quality = slots[i].quality;
            }

            foreach (var r in remove)
            {
                if (r.item == null) continue;
                int have = 0;
                foreach (var s in copy) if (s.item == r.item) have += s.count;
                if (have < r.amount) return null;
                Remove(copy, r.item, r.amount, bagSlotCount);
            }

            if (add.item != null && add.amount > 0)
            {
                if (SpaceFor(copy, add.item, addQuality) < add.amount) return null;
                Add(copy, add.item, add.amount, bagSlotCount, addQuality);
            }
            return copy;
        }

        private static InventorySlot[] CreateSlots(int count)
        {
            var result = new InventorySlot[count];
            for (int i = 0; i < count; i++) result[i] = new InventorySlot();
            return result;
        }

        private static int SpaceFor(InventorySlot[] target, ItemData item, DishQuality quality = DishQuality.Good)
        {
            if (item == null) return 0;
            int space = 0;
            foreach (var s in target)
            {
                if (s.IsEmpty) space += item.maxStack;
                else if (s.item == item && (!item.IsDish || s.quality == quality)) space += Mathf.Max(0, item.maxStack - s.count);
            }
            return space;
        }

        private static void Add(InventorySlot[] target, ItemData item, int amount, int bagCount, DishQuality quality = DishQuality.Good)
        {
            // Lấp các ô đang chứa cùng loại (và cùng chất lượng nếu là món ăn) trước, sau đó mới mở ô trống
            foreach (var s in target)
            {
                if (amount <= 0) return;
                if (s.IsEmpty || s.item != item) continue;
                if (item.IsDish && s.quality != quality) continue;
                int put = Mathf.Min(amount, item.maxStack - s.count);
                s.count += put;
                amount -= put;
            }
            // Món ăn vào quick item trước (mang ra bàn giao nhanh), nguyên liệu vào túi trước
            foreach (int i in SlotOrder(target.Length, bagCount, item.IsDish))
            {
                if (amount <= 0) return;
                var s = target[i];
                if (!s.IsEmpty) continue;
                int put = Mathf.Min(amount, item.maxStack);
                s.item = item;
                s.count = put;
                s.quality = item.IsDish ? quality : DishQuality.Good;
                amount -= put;
            }
        }

        private static IEnumerable<int> SlotOrder(int total, int bagCount, bool quickFirst)
        {
            if (quickFirst)
            {
                for (int i = bagCount; i < total; i++) yield return i;
                for (int i = 0; i < bagCount; i++) yield return i;
            }
            else
            {
                for (int i = 0; i < total; i++) yield return i;
            }
        }

        private static void Remove(InventorySlot[] target, ItemData item, int amount, int bagCount)
        {
            // Lấy trong túi trước (từ ô cuối lên), đồ đã xếp ở quick item lấy sau cùng
            for (int pass = 0; pass < 2 && amount > 0; pass++)
            {
                int from = pass == 0 ? bagCount - 1 : target.Length - 1;
                int to = pass == 0 ? 0 : bagCount;
                for (int i = from; i >= to && amount > 0; i--)
                {
                    var s = target[i];
                    if (s.item != item) continue;
                    int take = Mathf.Min(amount, s.count);
                    s.count -= take;
                    amount -= take;
                    if (s.count <= 0) s.Clear();
                }
            }
        }
    }
}
