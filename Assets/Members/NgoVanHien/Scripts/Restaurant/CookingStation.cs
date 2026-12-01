using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Quầy nấu ăn (bếp lò). Người chơi đứng trước quầy bấm F -> mở UI chọn món.
    /// Gắn lên GameObject bếp có Collider2D ở layer Interactable.
    /// Lớp này cố ý rất mỏng: chỉ là "điểm chạm" trong thế giới game, còn logic nấu nằm ở Kitchen
    /// và giao diện nằm ở TavernUI/CookingPanel -> tách biệt world object / logic / UI.
    /// </summary>
    // Hỏi đáp: Vì sao dùng interface IInteractable? → ChiefPlayer chỉ cần gọi Interact() trên vật thể đang quay mặt vào
    // (bếp, bàn, khách...) mà không cần biết loại cụ thể, thêm vật thể tương tác mới không phải sửa code người chơi.
    public class CookingStation : MonoBehaviour, IInteractable
    {
        /// <summary>Được ChiefPlayer gọi khi bấm F trước quầy: mở bảng nấu ăn của TavernUI.</summary>
        public void Interact(ChiefPlayer player)
        {
            var ui = TavernUI.Instance;
            // Không mở nếu chưa có UI hoặc đang có cửa sổ khác mở (tránh chồng 2 bảng modal lên nhau)
            if (ui == null || ui.IsModalOpen) return;
            ui.OpenCooking();
        }

        /// <summary>Chữ gợi ý hiện trên HUD khi người chơi đứng trước quầy.</summary>
        public string GetInteractPrompt()
        {
            return "Nấu ăn";
        }
    }
}
