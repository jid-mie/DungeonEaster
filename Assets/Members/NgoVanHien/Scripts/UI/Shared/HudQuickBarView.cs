using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Thanh quick item giữa dưới màn hình dùng chung cho 3 scene. Chỉ lo phần hiển thị:
    /// mỗi scene tự đẩy dữ liệu ô (icon, số lượng) từ hòm đồ của mình qua SetSlot.
    /// Không phụ thuộc kiểu hòm đồ của scene nên được dùng ở QuickBar (quán), VillageHUD (làng) và DungeonInventoryUI (dungeon).
    /// Hiệu ứng (nháy khi bấm phím, viền vàng ô cần giao) tự chạy trong Update bằng Time.unscaledTime, scene chỉ cần bật cờ.
    /// </summary>
    public class HudQuickBarView : MonoBehaviour
    {
        // Kích thước ô / thanh (đơn vị toạ độ thiết kế 1920x1080).
        public const float SlotSize = 76f;
        public const float SlotGap = 8f;
        public const float BottomMargin = 14f;
        public const float BarHeight = SlotSize + 28f;

        private readonly List<HudSlotView> views = new List<HudSlotView>();
        private readonly List<float> flashUntil = new List<float>();
        private readonly List<bool> wanted = new List<bool>();
        private readonly List<bool> empty = new List<bool>();

        public int Count => views.Count;

        /// <summary>Tạo thanh có count ô, neo giữa đáy màn hình.</summary>
        public static HudQuickBarView Create(Transform parent, int count)
        {
            var bar = UIKit.Panel(parent, "QuickBar", UIKit.Wood);
            bar.raycastTarget = false;
            var view = bar.gameObject.AddComponent<HudQuickBarView>();
            view.Build(count);
            return view;
        }

        private void Build(int count)
        {
            // Rộng = count ô + (count-1) khoảng cách + lề 14 mỗi bên.
            float width = count * SlotSize + Mathf.Max(0, count - 1) * SlotGap + 28f;
            UIKit.Place((RectTransform)transform, new Vector2(0.5f, 0f), new Vector2(0f, BottomMargin), new Vector2(width, BarHeight));

            for (int k = 0; k < count; k++)
            {
                var rt = UIKit.Rect("Quick" + k, transform);
                UIKit.Place(rt, new Vector2(0f, 0.5f), new Vector2(14f + k * (SlotSize + SlotGap), 0f), new Vector2(SlotSize, SlotSize));
                views.Add(HudSlotView.Create(rt, UIKit.WoodLight, (k + 1).ToString(), 5f, 9f, 20, null));
                flashUntil.Add(0f);
                wanted.Add(false);
                empty.Add(true);
            }
        }

        /// <param name="fallbackName">Tên hiện thay icon khi vật phẩm chưa có sprite.</param>
        public void SetSlot(int k, Sprite icon, int count, string fallbackName = null)
        {
            if (k < 0 || k >= views.Count) return;
            empty[k] = count <= 0;
            views[k].SetContent(icon, count, fallbackName);
        }

        /// <summary>Xoá hiển thị ô k (về trống).</summary>
        public void ClearSlot(int k)
        {
            SetSlot(k, null, 0);
        }

        /// <summary>Viền vàng nhấp nháy (vd ô chứa món khách trước mặt đang gọi).</summary>
        public void SetWanted(int k, bool on)
        {
            if (k >= 0 && k < wanted.Count) wanted[k] = on;
        }

        // Ô đang được chọn để dùng bằng phím [R] (Dungeon: [Tab] đổi ô). -1 = không hiển thị ô chọn (vd ở Quán).
        private int selected = -1;

        /// <summary>Đánh dấu ô k là ô đang chọn (viền trắng cố định); -1 để tắt.</summary>
        public void SetSelected(int k) => selected = k;

        /// <summary>Nháy sáng ô k khi người chơi bấm phím tương ứng.</summary>
        public void Flash(int k)
        {
            // Nháy 0.25s tính theo thời gian thực.
            if (k >= 0 && k < flashUntil.Count) flashUntil[k] = Time.unscaledTime + 0.25f;
        }

        private void Update()
        {
            // Alpha viền vàng dao động 0.65..1.0, chu kỳ 1s -> nhấp nháy mà không cần Animator.
            float pulse = 0.65f + 0.35f * Mathf.PingPong(Time.unscaledTime * 2f, 1f);
            for (int k = 0; k < views.Count; k++)
            {
                bool flashing = Time.unscaledTime < flashUntil[k];
                bool isWanted = wanted[k] && !empty[k];
                // Nháy do bấm phím ưu tiên hơn viền vàng; ô trống thì khung mờ đi (alpha 0.55).
                bool isSelected = k == selected;
                // Thứ tự ưu tiên màu viền: nháy do bấm phím > ô đang chọn (trắng xanh) > viền vàng "khách đang gọi"
                views[k].SetHighlight(flashing || isSelected || isWanted,
                    flashing ? UIKit.Text
                    : isSelected ? new Color(0.75f, 0.95f, 1f, 0.95f)
                    : new Color(UIKit.Highlight.r, UIKit.Highlight.g, UIKit.Highlight.b, pulse));
                views[k].SetFrameColor(UIKit.WoodLight, empty[k] ? 0.55f : 1f);
            }
        }
    }

    // HudSlotView là class C# thường (không phải MonoBehaviour): chỉ gom tham chiếu Image/Text của 1 ô, không cần Update riêng.
    /// <summary>1 ô vật phẩm (khung, viền sáng, icon, số lượng, nhãn phím) dùng chung cho quick bar và hòm đồ.</summary>
    public class HudSlotView
    {
        public Image frame;
        public Image highlight;
        public Image icon;
        public Text count;
        public Text fallback;

        /// <summary>Dựng 1 ô theo thứ tự vẽ: viền sáng (nằm dưới, to hơn ô) -> khung -> icon -> tên dự phòng -> số lượng -> nhãn phím.
        /// onClick null = ô chỉ hiển thị, không nhận click.</summary>
        public static HudSlotView Create(RectTransform rt, Color frameColor, string keyLabel, float highlightPad, float iconPad,
            int countFontSize, System.Action onClick)
        {
            var view = new HudSlotView();

            view.highlight = UIKit.Panel(rt, "Highlight", UIKit.Highlight);
            // Lề âm: viền sáng tràn ra ngoài khung highlightPad px, lộ ra như một đường viền.
            UIKit.Stretch(view.highlight.rectTransform, -highlightPad, -highlightPad, -highlightPad, -highlightPad);
            view.highlight.raycastTarget = false;
            view.highlight.enabled = false;

            view.frame = UIKit.Panel(rt, "Frame", frameColor);
            UIKit.Stretch(view.frame.rectTransform, 0, 0, 0, 0);
            if (onClick != null)
            {
                var button = view.frame.gameObject.AddComponent<Button>();
                button.targetGraphic = view.frame;
                button.onClick.AddListener(() => onClick());
            }
            else
            {
                view.frame.raycastTarget = false;
            }

            view.icon = UIKit.Icon(rt, "Icon", null);
            UIKit.Stretch(view.icon.rectTransform, iconPad, iconPad, iconPad, iconPad);

            view.fallback = UIKit.Label(rt, "Name", "", 13, UIKit.Text, TextAnchor.MiddleCenter);
            UIKit.Stretch(view.fallback.rectTransform, 5, 14, 5, 14);

            view.count = UIKit.Label(rt, "Count", "", countFontSize, UIKit.Text, TextAnchor.LowerRight, FontStyle.Bold);
            UIKit.Stretch(view.count.rectTransform, 4, 2, 7, 3);

            if (keyLabel != null)
            {
                var key = UIKit.Label(rt, "Key", keyLabel, 18, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.Stretch(key.rectTransform, 7, 3, 4, 3);
            }
            return view;
        }

        /// <summary>Đổi nội dung ô: trống thì ẩn icon và số; có vật phẩm nhưng thiếu sprite thì hiện tên thay icon.</summary>
        public void SetContent(Sprite sprite, int amount, string fallbackName)
        {
            bool isEmpty = amount <= 0;
            icon.enabled = !isEmpty && sprite != null;
            if (icon.enabled) icon.sprite = sprite;
            fallback.text = !isEmpty && sprite == null && !string.IsNullOrEmpty(fallbackName) ? fallbackName : "";
            count.text = isEmpty ? "" : amount.ToString();
        }

        public void SetHighlight(bool on, Color color)
        {
            highlight.enabled = on;
            if (on) highlight.color = color;
        }

        public void SetFrameColor(Color color, float alpha)
        {
            frame.color = new Color(color.r, color.g, color.b, alpha);
        }

        /// <summary>Làm mờ icon (alpha 0.35) cho vật phẩm không dùng được trong ngữ cảnh hiện tại.</summary>
        public void SetDimmed(bool dimmed)
        {
            icon.color = dimmed ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
        }
    }
}
