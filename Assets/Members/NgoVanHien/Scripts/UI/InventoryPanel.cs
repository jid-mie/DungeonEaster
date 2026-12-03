using UnityEngine;

namespace DungeonEater.Tavern
{
    // Hỏi đáp: Vì sao tách InventoryPanel (logic) và HudInventoryWindow (hiển thị)? — 3 scene có hòm đồ khác nhau nhưng nhìn giống hệt nhau,
    // sửa giao diện 1 chỗ là cả 3 scene đổi theo.
    /// <summary>
    /// Bảng hòm đồ của quán (giao diện dùng chung HudInventoryWindow): ô túi + ô quick item. 2 chế độ:
    /// - Xem (phím I): bấm 1 ô rồi bấm ô khác để chuyển / gộp / đổi chỗ (vd đưa món xuống quick item).
    /// - Phục vụ (F tại bàn khách): ô chứa món khách gọi được viền vàng, bấm vào món để giao cho khách.
    /// Lớp này chỉ xử lý luật (đọc PlayerInventory, gọi Move / TryServe); phần vẽ giao cho HudInventoryWindow trong thư mục Shared,
    /// nên VillageInventoryUI và DungeonInventoryUI dùng lại cùng cửa sổ chỉ bằng cách đẩy dữ liệu của scene mình.
    /// </summary>
    public class InventoryPanel : MonoBehaviour
    {
        private TavernUI owner;
        private HudInventoryWindow view;

        private TavernCustomer serveTarget;
        private int selectedIndex = -1;

        /// <summary>Cửa sổ đang mở (xem hoặc phục vụ).</summary>
        public bool IsOpen => view != null && view.IsOpen;
        /// <summary>Khách đang được phục vụ; null = chế độ xem. TavernUI dùng để phím số giao đúng cho khách này.</summary>
        public TavernCustomer ServeTarget => serveTarget;

        /// <summary>Dựng cửa sổ dùng chung với đúng số ô túi / quick item của PlayerInventory (chưa có thì lấy cấu hình RestaurantDatabase).</summary>
        public void Build(TavernUI ui)
        {
            owner = ui;
            var inv = PlayerInventory.Instance;
            var cfg = RestaurantDatabase.Inventory;
            int bagCount = inv != null ? inv.BagSlotCount : cfg.bagSlotCount;
            int quickCount = inv != null ? inv.QuickSlotCount : cfg.quickSlotCount;

            view = HudInventoryWindow.Create(transform, bagCount, quickCount, $"phím 1-{quickCount} để giao nhanh",
                true, owner.GoldIcon, owner.ReputationIcon, OnSlotClicked, Close);
        }

        /// <summary>Mở chế độ xem (phím I).</summary>
        public void Open()
        {
            serveTarget = null;
            Show();
        }

        /// <summary>Mở chế độ phục vụ cho khách ở bàn (TavernUI.OpenServe).</summary>
        public void OpenForServing(TavernCustomer customer)
        {
            serveTarget = customer;
            Show();
        }

        private void Show()
        {
            selectedIndex = -1;
            view.Show();
            Refresh();
            owner.NotifyModalChanged();
        }

        public void Close()
        {
            serveTarget = null;
            selectedIndex = -1;
            view.Hide();
            owner.NotifyModalChanged();
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (serveTarget != null && serveTarget.State != CustomerState.Waiting)
            {
                // khách hết kiên nhẫn bỏ về trong lúc đang chọn món
                Close();
                return;
            }
            // Refresh mỗi frame khi mở: thanh kiên nhẫn và viền nhấp nháy đổi liên tục nên polling đơn giản hơn nghe event.
            Refresh();
        }

        /// <summary>Đẩy dữ liệu hòm đồ sang HudInventoryWindow: tiêu đề, banner (hướng dẫn hoặc món khách gọi + thanh kiên nhẫn),
        /// từng ô, khung thông tin, ví tiền.</summary>
        private void Refresh()
        {
            var inv = PlayerInventory.Instance;
            if (inv == null) return;

            bool serving = serveTarget != null;
            ItemData wanted = serving ? serveTarget.Order.dish : null;

            view.SetHeader(serving ? $"PHỤC VỤ BÀN {serveTarget.Table.TableNumber}" : "HÒM ĐỒ",
                $"Đã dùng {inv.UsedSlots}/{inv.SlotCount} ô · mỗi ô tối đa {RestaurantDatabase.Inventory.defaultMaxStack}");

            if (!serving)
            {
                view.SetBanner(null,
                    $"<color=#{UIKit.Hex(UIKit.TextDim)}>Món nấu xong tự vào ô quick item.\nTrước bàn khách: bấm <b>F</b> hoặc phím <b>1-{inv.QuickSlotCount}</b> để giao.</color>");
            }
            else
            {
                int have = inv.Count(wanted);
                string haveLine = have > 0
                    ? $"<color=#{UIKit.Hex(UIKit.Good)}>Có {have} phần — bấm ô viền vàng để giao.</color>"
                    : $"<color=#{UIKit.Hex(UIKit.Bad)}>Chưa có món này — ra bếp nấu trước.</color>";
                view.SetBanner(wanted.icon,
                    $"{serveTarget.Profile.displayName} gọi: <b>{wanted.displayName}</b>\n{haveLine}", serveTarget.PatienceRatio);
            }

            Color pulse = HudInventoryWindow.PulseColor;
            for (int i = 0; i < view.SlotCount; i++)
            {
                var slot = i < inv.Slots.Count ? inv.Slots[i] : null;
                bool empty = slot == null || slot.IsEmpty;
                view.SetSlot(i, empty ? null : slot.item.icon, empty ? 0 : slot.count, empty ? null : slot.item.displayName);

                // Phục vụ: ô có đúng món khách gọi -> viền vàng nhấp nháy, các ô khác bị làm mờ. Chế độ xem: chỉ viền ô đang chọn.
                bool isWanted = serving && !empty && slot.item == wanted;
                view.SetSlotState(i, isWanted || i == selectedIndex, isWanted ? pulse : UIKit.Text, serving && !isWanted);
            }

            view.SetInfo(BuildInfo(inv, serving));
            bool canDiscard = !serving && selectedIndex >= 0 && selectedIndex < inv.Slots.Count && !inv.Slots[selectedIndex].IsEmpty;
            view.SetDiscardActions(canDiscard, () => DiscardSelected(inv, false), () => DiscardSelected(inv, true));
            if (PlayerWallet.Instance != null) view.SetWallet(PlayerWallet.Instance.Gold, PlayerWallet.Instance.Reputation);
        }

        private void DiscardSelected(PlayerInventory inv, bool dropAll)
        {
            if (inv == null || selectedIndex < 0 || selectedIndex >= inv.Slots.Count) return;
            var slot = inv.Slots[selectedIndex];
            if (slot == null || slot.IsEmpty) return;

            int amount = dropAll ? slot.count : 1;
            if (inv.TryRemoveAt(selectedIndex, amount))
            {
                if (inv.Slots[selectedIndex].IsEmpty) selectedIndex = -1;
                DungeonEater.Core.SoundManager.Instance?.PlayPickup();
                Refresh();
            }
        }

        /// <summary>Khung thông tin: chi tiết vật phẩm đang chọn (kèm nhãn chất lượng nếu là món ăn) hoặc câu hướng dẫn theo chế độ.</summary>
        private string BuildInfo(PlayerInventory inv, bool serving)
        {
            var slot = selectedIndex >= 0 && selectedIndex < inv.Slots.Count ? inv.Slots[selectedIndex] : null;
            if (slot != null && !slot.IsEmpty)
            {
                var item = slot.item;
                string qualBadge = item.IsDish
                    ? $"  <color=#{UIKit.Hex(DishQualityHelper.Color(slot.quality))}>[{DishQualityHelper.Label(slot.quality)}]</color>"
                    : "";
                return $"<b>{item.displayName}</b>{qualBadge}  <color=#{UIKit.Hex(UIKit.TextDim)}>· {item.CategoryLabel} · có {inv.Count(item)}</color>\n" +
                       $"{item.description}\n<color=#{UIKit.Hex(UIKit.Highlight)}>Bấm ô khác để chuyển / đổi chỗ.</color>";
            }
            if (serving) return "Chọn đúng món khách gọi. Các ô mờ là nguyên liệu/món khác, khách không nhận.";
            return "Bấm 1 ô để chọn, rồi bấm ô khác để chuyển, gộp hoặc đổi chỗ (vd đưa món xuống quick item).";
        }

        /// <summary>Callback khi bấm 1 ô (HudInventoryWindow gọi kèm chỉ số ô).</summary>
        private void OnSlotClicked(int index)
        {
            var inv = PlayerInventory.Instance;
            if (inv == null || index >= inv.Slots.Count) return;
            var slot = inv.Slots[index];

            if (serveTarget != null)
            {
                if (slot.IsEmpty) return;
                var customer = serveTarget;
                var item = slot.item;
                var outcome = customer.TryServe(item, index);
                owner.ReportServe(outcome, customer, item);
                // Giao xong hoặc khách không còn chờ thì đóng bảng; giao sai món thì giữ bảng mở để chọn lại.
                if (outcome.result == ServeResult.Served || outcome.result == ServeResult.NotWaiting) Close();
                return;
            }

            // chế độ xem: chọn ô nguồn -> bấm ô đích để chuyển / gộp / đổi chỗ
            if (selectedIndex < 0)
            {
                selectedIndex = slot.IsEmpty ? -1 : index;
            }
            else if (selectedIndex == index)
            {
                selectedIndex = -1;
            }
            else
            {
                inv.Move(selectedIndex, index);
                selectedIndex = -1;
            }
            Refresh();
        }
    }
}
