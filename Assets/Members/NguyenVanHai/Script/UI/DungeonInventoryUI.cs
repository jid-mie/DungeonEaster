using System;
using UnityEngine;
using DungeonEater.Core;
using DungeonEater.Session;
using DungeonEater.Shared;
using DungeonEater.Tavern;
using DungeonEater.Tavern.Combat;
using NguyenVanHai.Dungeon;
using NguyenVanHai.Enemies;

namespace NguyenVanHai.UI
{
    /// <summary>
    /// Hòm đồ (Balo 10 ô + Quick Bar 4 ô) trong Dungeon — đồng bộ hoàn toàn theo UIKit & Shared UI của Hiến:
    /// - Thanh Quick Bar giữa dưới màn hình: dùng HudQuickBarView (phím 1-4, nháy sáng khi dùng).
    /// - Cửa sổ Hòm đồ lệch phải (phím [I]): dùng HudInventoryWindow.
    /// - Quy tắc Dungeon: không thể mở Hòm đồ khi đang bị quái vật truy đuổi gần.
    /// - Click 1 ô để xem thông tin chi tiết; click ô thứ 2 để hoán đổi / gán giữa Túi và Quick Slot.
    /// - Toàn bộ icon PNG lấy từ 1 file SharedItemIconCatalog duy nhất kéo vào Inspector.
    /// </summary>
    public class DungeonInventoryUI : MonoBehaviour
    {
        [Serializable]
        public class InventoryItemEntry
        {
            public string id;
            public string name;
            public int count;
            public int maxStack = 5;
            public Sprite icon;
            public string description;

            public bool IsEmpty => string.IsNullOrEmpty(id) || count <= 0;
            public void Clear() { id = ""; name = ""; count = 0; icon = null; description = ""; }
        }

        [Header("--- Kho Icon dùng chung 3 Scene ---")]
        [Tooltip("Kéo file SharedItemIconCatalog.asset vào đây (1 ô duy nhất)")]
        [SerializeField] private SharedItemIconCatalog iconCatalog;

        private const int BagSlotsCount = 10;
        private const int QuickSlotsCount = 4;
        private const int TotalSlotsCount = BagSlotsCount + QuickSlotsCount;

        // [0..BagSlotsCount-1]: Túi đồ; [BagSlotsCount..TotalSlotsCount-1]: Quick Slots
        private readonly InventoryItemEntry[] allSlots = new InventoryItemEntry[TotalSlotsCount];

        private RectTransform canvasRoot;
        private HudQuickBarView quickBarView;
        private HudInventoryWindow inventoryWindow;
        private HunterPlayer cachedPlayer;
        private int selectedIndex = -1;
        // Ô Quick Item đang chọn: [Tab] đổi ô, [R] dùng ô này (theo báo cáo mục 7.7)
        private int selectedQuick = 0;

        /// <summary>true khi hòm đồ Dungeon đang quản lý phím R (HunterPlayer khi đó không tự uống bình máu nữa).</summary>
        public static bool HandlesUseKey { get; private set; }

        public bool IsOpen => inventoryWindow != null && inventoryWindow.IsOpen;

        private void Awake()
        {
            InitializeData();
            BuildInventoryUI();
        }

        private void InitializeData()
        {
            for (int i = 0; i < TotalSlotsCount; i++)
            {
                allSlots[i] = new InventoryItemEntry();
            }
            // New Game trắng tinh: không bơm sẵn bình máu init
        }

        private void Start()
        {
            PullSlotsFromSession();

            cachedPlayer = FindObjectOfType<HunterPlayer>();
            if (cachedPlayer != null)
            {
                if (GameSessionManager.Instance != null)
                {
                    // Số bình máu thật lấy từ túi đồ trong save (mua ở làng / dùng dở từ lần trước)
                    int sessionPotions = 0;
                    for (int i = 0; i < TotalSlotsCount; i++)
                    {
                        if (!allSlots[i].IsEmpty && allSlots[i].id == "health_potion") sessionPotions += allSlots[i].count;
                    }
                    cachedPlayer.SetPotionCount(sessionPotions);
                }
                cachedPlayer.OnPotionCountChanged += SyncPotionCountFromPlayer;
                if (GameSessionManager.Instance == null)
                {
                    SyncPotionCountFromPlayer(cachedPlayer.PotionCount);
                }
            }

            RefreshUI();
        }

        private void PullSlotsFromSession()
        {
            var session = GameSessionManager.Instance;
            if (session == null || !session.HasInitializedInventory) return;

            for (int i = 0; i < BagSlotsCount; i++)
            {
                allSlots[i].Clear();
                if (i < session.Data.bagSlots.Count && !session.Data.bagSlots[i].IsEmpty)
                {
                    var s = session.Data.bagSlots[i];
                    allSlots[i].id = s.itemId;
                    allSlots[i].name = string.IsNullOrEmpty(s.displayName) ? s.itemId : s.displayName;
                    allSlots[i].count = s.count;
                    allSlots[i].maxStack = GetMaxStack(s.itemId);
                    allSlots[i].icon = ResolveIcon(s.itemId, null);
                    allSlots[i].description = "Vật phẩm mang theo trong hành trang.";
                }
            }

            for (int k = 0; k < QuickSlotsCount; k++)
            {
                int idx = BagSlotsCount + k;
                allSlots[idx].Clear();
                if (k < session.Data.quickSlots.Count && !session.Data.quickSlots[k].IsEmpty)
                {
                    var s = session.Data.quickSlots[k];
                    allSlots[idx].id = s.itemId;
                    allSlots[idx].name = string.IsNullOrEmpty(s.displayName) ? s.itemId : s.displayName;
                    allSlots[idx].count = s.count;
                    allSlots[idx].maxStack = GetMaxStack(s.itemId);
                    allSlots[idx].icon = ResolveIcon(s.itemId, null);
                    allSlots[idx].description = "Vật phẩm dùng nhanh (phím 1-4 hoặc R).";
                }
            }
        }

        private void PushSlotsToSession()
        {
            var session = GameSessionManager.Instance;
            if (session == null) return;

            for (int i = 0; i < BagSlotsCount; i++)
            {
                var s = allSlots[i];
                session.SetBagSlot(i, s.id, s.name, s.count);
            }
            for (int k = 0; k < QuickSlotsCount; k++)
            {
                var s = allSlots[BagSlotsCount + k];
                session.SetQuickSlot(k, s.id, s.name, s.count);
            }
        }

        private void OnEnable() => HandlesUseKey = true;
        private void OnDisable() => HandlesUseKey = false;

        private void OnDestroy()
        {
            if (cachedPlayer != null)
            {
                cachedPlayer.OnPotionCountChanged -= SyncPotionCountFromPlayer;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.I))
            {
                if (IsOpen) Close();
                else TryOpen();
            }

            if (Input.GetKeyDown(KeyCode.Escape) && IsOpen)
            {
                Close();
            }

            // Phím 1-4 dùng Quick Item
            for (int k = 0; k < QuickSlotsCount; k++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + k) || Input.GetKeyDown(KeyCode.Keypad1 + k))
                {
                    UseQuickItem(k);
                }
            }

            // [Tab] chuyển ô Quick Item đang chọn, [R] dùng / ném vật phẩm ở ô đó
            if (Input.GetKeyDown(KeyCode.Tab) && !IsOpen)
            {
                selectedQuick = (selectedQuick + 1) % QuickSlotsCount;
                if (quickBarView != null) quickBarView.SetSelected(selectedQuick);
                var sel = allSlots[BagSlotsCount + selectedQuick];
                DungeonBannerToast.Show(sel.IsEmpty ? $"Ô nhanh {selectedQuick + 1}: trống" : $"Ô nhanh {selectedQuick + 1}: {sel.name} x{sel.count}", UIKit.Text, 1.0f);
            }
            if (Input.GetKeyDown(KeyCode.R) && !IsOpen)
            {
                UseQuickItem(selectedQuick);
            }
        }

        public bool TryOpen()
        {
            if (IsPlayerTargetedByEnemy())
            {
                DungeonBannerToast.Show("Không thể mở hòm đồ khi đang bị quái vật truy đuổi!", UIKit.Bad, 2.2f);
                return false;
            }

            selectedIndex = -1;
            if (inventoryWindow != null)
            {
                inventoryWindow.Show();
                RefreshUI();
            }
            return true;
        }

        public void Close()
        {
            selectedIndex = -1;
            if (inventoryWindow != null)
            {
                inventoryWindow.Hide();
            }
        }

        private bool IsPlayerTargetedByEnemy()
        {
            var enemies = FindObjectsOfType<EnemyBase>();
            var player = cachedPlayer != null ? cachedPlayer : FindObjectOfType<HunterPlayer>();
            if (player == null) return false;

            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e != null && e.IsAlive)
                {
                    float dist = Vector2.Distance(e.transform.position, player.transform.position);
                    if (dist <= 7.0f) return true;
                }
            }
            return false;
        }

        public Sprite GetItemIcon(string id)
        {
            return ResolveIcon(id, null);
        }

        /// <summary>Số tối đa mỗi ô theo items_catalog.json (GDD 7.1: nguyên liệu 10, Hạt nhân Sinh Mệnh 1); không có dữ liệu thì 5.</summary>
        private static int GetMaxStack(string id)
        {
            var def = string.IsNullOrEmpty(id) ? null : NguyenMinhHiep.Data.GameItemDatabase.GetItem(id);
            return def != null && def.maxStack > 0 ? def.maxStack : 5;
        }

        public bool CanAddItem(string id, int amount)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0) return false;

            int remaining = amount;
            for (int i = 0; i < TotalSlotsCount; i++)
            {
                var slot = allSlots[i];
                if (!slot.IsEmpty && slot.id == id && slot.count < slot.maxStack)
                {
                    remaining -= (slot.maxStack - slot.count);
                    if (remaining <= 0) return true;
                }
            }

            for (int i = 0; i < BagSlotsCount; i++)
            {
                if (allSlots[i].IsEmpty)
                {
                    remaining -= GetMaxStack(id);
                    if (remaining <= 0) return true;
                }
            }

            return false;
        }

        public bool AddItem(string id, string displayName, int amount, Sprite icon = null)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0) return false;
            if (!CanAddItem(id, amount))
            {
                DungeonBannerToast.Show("Hòm đồ đã đầy! Hãy mở [I] dọn bớt ô để nhặt vật phẩm.", UIKit.Bad, 2.2f);
                return false;
            }

            Sprite finalIcon = ResolveIcon(id, icon);

            // 1. Gộp vào ô đã có trong Túi (hoặc Quick Slot nếu cùng loại)
            for (int i = 0; i < TotalSlotsCount; i++)
            {
                var slot = allSlots[i];
                if (!slot.IsEmpty && slot.id == id && slot.count < slot.maxStack)
                {
                    int add = Mathf.Min(slot.maxStack - slot.count, amount);
                    slot.count += add;
                    if (slot.icon == null && finalIcon != null) slot.icon = finalIcon;
                    amount -= add;
                    if (amount <= 0)
                    {
                        RefreshUI();
                        return true;
                    }
                }
            }

            // 2. Đặt vào ô trống đầu tiên trong Túi đồ
            for (int i = 0; i < BagSlotsCount && amount > 0; i++)
            {
                var slot = allSlots[i];
                if (slot.IsEmpty)
                {
                    slot.maxStack = GetMaxStack(id);
                    int add = Mathf.Min(slot.maxStack, amount);
                    slot.id = id;
                    slot.name = displayName;
                    slot.count = add;
                    slot.icon = finalIcon;
                    slot.description = "Nguyên liệu thu thập từ ngục tối, dùng để nấu ăn tại nhà hàng hoặc bán tại làng.";
                    amount -= add;
                }
            }

            RefreshUI();
            return true;
        }

        private void UseQuickItem(int quickIndex)
        {
            if (quickIndex < 0 || quickIndex >= QuickSlotsCount) return;

            if (quickBarView != null) quickBarView.Flash(quickIndex);

            var slot = allSlots[BagSlotsCount + quickIndex];
            if (slot.IsEmpty) return;

            if (ThrowableItems.IsThrowable(slot.id))
            {
                // Lựu đạn: chỉ ném khi đang đứng bình thường (không giữa đòn đánh / lướt / đang chết) và không mở hòm đồ
                var thrower = cachedPlayer != null ? cachedPlayer : FindObjectOfType<HunterPlayer>();
                if (thrower == null || !thrower.CanUseItems || IsOpen) return;
                if (ThrowableItems.TryThrow(slot.id, thrower, slot.icon))
                {
                    slot.count--;
                    if (slot.count <= 0) slot.Clear();
                    RefreshUI(); // RefreshUI ghi luôn hòm đồ về save chung (PushSlotsToSession)
                }
                return;
            }

            if (slot.id == "health_potion")
            {
                var player = cachedPlayer != null ? cachedPlayer : FindObjectOfType<HunterPlayer>();
                if (player != null)
                {
                    player.UseHealthPotion();
                    // SyncPotionCountFromPlayer sẽ tự đồng bộ số bình máu qua OnPotionCountChanged
                }
            }
        }

        private void SyncPotionCountFromPlayer(int newCount)
        {
            int targetIdx = -1;
            for (int i = 0; i < TotalSlotsCount; i++)
            {
                if (!allSlots[i].IsEmpty && allSlots[i].id == "health_potion")
                {
                    targetIdx = i;
                    break;
                }
            }

            if (newCount <= 0)
            {
                if (targetIdx >= 0) allSlots[targetIdx].Clear();
            }
            else
            {
                if (targetIdx < 0) targetIdx = BagSlotsCount; // Ưu tiên Quick Slot 1
                var slot = allSlots[targetIdx];
                slot.id = "health_potion";
                slot.name = "Bình máu hồi phục";
                slot.count = newCount;
                slot.maxStack = Mathf.Max(5, newCount);
                slot.icon = ResolveIcon("health_potion", slot.icon);
                slot.description = "Hồi phục 20 điểm máu khi sử dụng (nhấn phím [R] hoặc phím số tương ứng).";
            }

            RefreshUI();
        }

        private void OnSlotClicked(int index)
        {
            if (index < 0 || index >= TotalSlotsCount) return;

            if (selectedIndex < 0)
            {
                if (allSlots[index].IsEmpty) return;
                selectedIndex = index;
            }
            else if (selectedIndex == index)
            {
                selectedIndex = -1;
            }
            else
            {
                // Hoán đổi 2 ô (cho phép kéo/gán qua lại giữa Túi đồ và Quick Slot)
                var tmp = allSlots[selectedIndex];
                allSlots[selectedIndex] = allSlots[index];
                allSlots[index] = tmp;
                selectedIndex = -1;
            }

            RefreshUI();
        }

        private void RefreshUI()
        {
            PushSlotsToSession();

            int usedBag = 0;
            for (int i = 0; i < BagSlotsCount; i++)
            {
                if (!allSlots[i].IsEmpty) usedBag++;
            }

            // 1. Cập nhật Quick Bar giữa dưới màn hình
            if (quickBarView != null)
            {
                for (int k = 0; k < QuickSlotsCount; k++)
                {
                    var slot = allSlots[BagSlotsCount + k];
                    if (slot.IsEmpty)
                        quickBarView.ClearSlot(k);
                    else
                        quickBarView.SetSlot(k, slot.icon, slot.count, slot.name);
                }
            }

            // 2. Cập nhật Cửa sổ Hòm đồ
            if (inventoryWindow == null) return;

            inventoryWindow.SetHeader("HÒM ĐỒ DUNGEON", $"Đã dùng {usedBag}/{BagSlotsCount} ô túi  ·  tối đa 5 vật phẩm/ô");

            if (selectedIndex >= 0 && selectedIndex < TotalSlotsCount && !allSlots[selectedIndex].IsEmpty)
            {
                var sel = allSlots[selectedIndex];
                inventoryWindow.SetBanner(sel.icon,
                    $"Đang chọn <b>{sel.name}</b>\n<color=#{UIKit.Hex(UIKit.TextDim)}>Bấm ô khác để chuyển / gán vào Quick Item, bấm lại để hủy.</color>");
                inventoryWindow.SetInfo(
                    $"<b>{sel.name}</b>  <color=#{UIKit.Hex(UIKit.Gold)}>(x{sel.count}/{sel.maxStack})</color>\n{sel.description}");
                inventoryWindow.SetDiscardActions(true, () => DropSelectedItem(false), () => DropSelectedItem(true));
            }
            else
            {
                inventoryWindow.SetBanner(null,
                    "<b>Hành trang thám hiểm</b>\n<color=#" + UIKit.Hex(UIKit.TextDim) + ">Bấm 1 ô rồi bấm ô khác để sắp xếp hoặc gán vào Quick Item [1-4].</color>");
                inventoryWindow.SetInfo(
                    "Thu thập nguyên liệu từ quái vật và Boss để mang về nấu ăn tại Nhà hàng hoặc bán ở Làng.\nKhông thể mở hòm đồ khi đang bị quái truy đuổi.");
                inventoryWindow.SetDiscardActions(false);
            }

            for (int i = 0; i < TotalSlotsCount; i++)
            {
                var slot = allSlots[i];
                if (slot.IsEmpty)
                    inventoryWindow.SetSlot(i, null, 0, null);
                else
                    inventoryWindow.SetSlot(i, slot.icon, slot.count, slot.name);

                bool isSelected = i == selectedIndex;
                inventoryWindow.SetSlotState(i, isSelected, UIKit.Highlight, false);
            }
        }

        private void DropSelectedItem(bool dropAll)
        {
            if (selectedIndex < 0 || selectedIndex >= TotalSlotsCount) return;
            var slot = allSlots[selectedIndex];
            if (slot.IsEmpty) return;

            bool isPotion = slot.id == "health_potion";
            int removeCount = dropAll ? slot.count : 1;
            slot.count -= removeCount;
            if (slot.count <= 0)
            {
                slot.Clear();
                selectedIndex = -1;
            }

            if (isPotion && cachedPlayer != null)
            {
                int totalPotions = 0;
                for (int i = 0; i < TotalSlotsCount; i++)
                {
                    if (!allSlots[i].IsEmpty && allSlots[i].id == "health_potion")
                        totalPotions += allSlots[i].count;
                }
                cachedPlayer.SetPotionCount(totalPotions);
            }

            SoundManager.Instance?.PlayPickup();
            RefreshUI();
        }

        private Sprite ResolveIcon(string id, Sprite providedIcon)
        {
            if (providedIcon != null) return providedIcon;
            if (iconCatalog == null || string.IsNullOrEmpty(id)) return null;
            return iconCatalog.GetIcon(id);
        }

        private void BuildInventoryUI()
        {
            canvasRoot = UIKit.Canvas(transform, "Dungeon_Inventory_Canvas", 110);

            // 1. Thanh Quick Bar 4 ô giữa dưới màn hình (dùng chung HudQuickBarView của Hiến)
            quickBarView = HudQuickBarView.Create(canvasRoot, QuickSlotsCount);
            quickBarView.SetSelected(selectedQuick);

            // 2. Cửa sổ Hòm đồ lệch phải (dùng chung HudInventoryWindow của Hiến)
            inventoryWindow = HudInventoryWindow.Create(
                canvasRoot,
                BagSlotsCount,
                QuickSlotsCount,
                "Phím 1-4 dùng nhanh",
                false,
                null,
                null,
                OnSlotClicked,
                Close
            );
        }
    }
}
