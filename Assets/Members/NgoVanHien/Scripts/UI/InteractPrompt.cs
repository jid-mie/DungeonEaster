using UnityEngine;
using UnityEngine.UI;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Nhắc "[F] ..." phía trên vật tương tác mà ChiefPlayer đang hướng tới
    /// (cùng vùng quét với ChiefPlayer.TryInteract).
    /// Vị trí: đỉnh collider của vật (toạ độ thế giới) -> WorldToScreenPoint -> đổi sang toạ độ local của Canvas.
    /// Câu nhắc lấy từ IInteractable.GetInteractPrompt() nên mỗi loại vật (bếp, bàn, quầy) tự quyết nội dung của mình.
    /// </summary>
    public class InteractPrompt : MonoBehaviour
    {
        private TavernUI owner;
        private RectTransform box;
        private Text label;

        /// <summary>Dựng khung nhắc (ẩn sẵn), neo góc trái dưới Canvas, pivot giữa đáy để khung nằm ngay trên vật.</summary>
        public void Build(TavernUI ui)
        {
            owner = ui;

            var bg = UIKit.Panel(transform, "Prompt", new Color(0.16f, 0.1f, 0.06f, 0.9f));
            box = bg.rectTransform;
            box.anchorMin = box.anchorMax = Vector2.zero;
            box.pivot = new Vector2(0.5f, 0f);
            box.sizeDelta = new Vector2(200f, 44f);
            label = UIKit.Label(box, "Text", "", 22, UIKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(label.rectTransform, 10, 2, 10, 2);
            box.gameObject.SetActive(false);
        }

        /// <summary>Dùng LateUpdate để chạy sau logic di chuyển trong Update, khung bám vị trí vật chính xác hơn.</summary>
        private void LateUpdate()
        {
            var player = owner.Player;
            var cam = Camera.main;
            // Ẩn khi đang mở bảng modal (ở bếp / hòm đồ thì không cần nhắc F).
            if (player == null || cam == null || owner.IsModalOpen)
            {
                box.gameObject.SetActive(false);
                return;
            }

            var interactable = owner.FindFacingInteractable(out Collider2D hit);
            if (interactable == null)
            {
                box.gameObject.SetActive(false);
                return;
            }

            label.text = $"<color=#{UIKit.Hex(UIKit.Highlight)}>[F]</color> {interactable.GetInteractPrompt()}";
            // Khung co giãn theo độ dài chữ + lề 28.
            box.sizeDelta = new Vector2(label.preferredWidth + 28f, 44f);

            // Đặt khung cao hơn đỉnh collider 0.2 đơn vị thế giới.
            Vector3 world = new Vector3(hit.bounds.center.x, hit.bounds.max.y + 0.2f, 0f);
            Vector3 screen = cam.WorldToScreenPoint(world);
            // Canvas Screen Space Overlay nên camera truyền vào là null.
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null, out Vector2 local);
            // local tính từ tâm -> đổi sang hệ anchor góc trái dưới
            var parentRect = ((RectTransform)transform).rect;
            box.anchoredPosition = local - parentRect.min;
            box.gameObject.SetActive(true);
        }
    }
}
