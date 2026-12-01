using System;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonEater.Tavern
{
    // Hỏi đáp: Sao không dùng prefab? — UI dựng từ code thì review được qua diff, không conflict file .prefab/.unity khi cả nhóm merge git,
    // và Village/Dungeon tái dùng cùng style chỉ bằng 1 lời gọi Create().
    /// <summary>
    /// Bảng màu + hàm dựng uGUI bằng code. Tông nâu gỗ, chữ kem, theo guideline "Nhà hàng: nâu gỗ, màu ấm".
    /// Toàn bộ UI của quán (HUD, hòm đồ, bảng nấu, QTE, toast) và các khung HUD dùng chung 3 scene đều dựng qua các hàm static ở đây:
    /// đổi 1 màu / 1 font tại đây là đồng bộ mọi nơi. Mỗi hàm trả về component vừa tạo để nơi gọi giữ tham chiếu,
    /// lúc chạy cập nhật trực tiếp, không cần GetComponent/Find.
    /// </summary>
    public static class UIKit
    {
        // Bảng màu chung (Color32 viết theo mã hex RGBA): nâu gỗ cho khung, kem cho chữ, vàng/xanh/đỏ cho trạng thái.
        public static readonly Color Wood = new Color32(0x5a, 0x3a, 0x22, 0xf5);
        public static readonly Color WoodDark = new Color32(0x3a, 0x24, 0x14, 0xff);
        public static readonly Color WoodLight = new Color32(0x8a, 0x5a, 0x34, 0xff);
        public static readonly Color Slot = new Color32(0x4a, 0x2e, 0x1a, 0xff);
        public static readonly Color Text = new Color32(0xf3, 0xe2, 0xc0, 0xff);
        public static readonly Color TextDim = new Color32(0xb8, 0x9f, 0x80, 0xff);
        public static readonly Color Gold = new Color32(0xff, 0xd2, 0x4a, 0xff);
        public static readonly Color Rep = new Color32(0x7f, 0xd8, 0xff, 0xff);
        public static readonly Color Good = new Color32(0x86, 0xe0, 0x5e, 0xff);
        public static readonly Color Bad = new Color32(0xf0, 0x6a, 0x58, 0xff);
        public static readonly Color Highlight = new Color32(0xff, 0xc8, 0x3d, 0xff);
        public static readonly Color ButtonGreen = new Color32(0x4f, 0x8a, 0x34, 0xff);
        public static readonly Color ButtonBrown = new Color32(0x7a, 0x4e, 0x2c, 0xff);
        public static readonly Color ButtonRed = new Color32(0x9a, 0x3a, 0x2c, 0xff);
        public static readonly Color ButtonBlue = new Color32(0x2f, 0x6a, 0x9a, 0xff);
        public static readonly Color Health = new Color32(0xd8, 0x3a, 0x34, 0xff);
        public static readonly Color Stamina = new Color32(0x58, 0xc2, 0x4a, 0xff);
        public static readonly Color BarBack = new Color32(0x21, 0x14, 0x0d, 0xff);

        /// <summary>Tạo GameObject rỗng có RectTransform làm con của parent (SetParent(..., false) để giữ đúng toạ độ UI cục bộ).</summary>
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Đặt theo 1 điểm neo (anchor = pivot), pos tính từ điểm neo.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            // anchor trùng pivot: pos là khoảng cách tính từ đúng góc/cạnh đã chọn, vd (0,1) = góc trên trái, (0.5,0.5) = tâm.
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Kéo giãn theo cha với lề left/bottom/right/top.</summary>
        public static RectTransform Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            // offsetMax tính từ góc trên phải vào trong nên right/top phải đổi dấu.
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Khung bo góc kiểu pixel (9-slice).</summary>
        public static Image Panel(Transform parent, string name, Color color)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = TavernSprites.Frame;
            img.type = Image.Type.Sliced;
            // Hệ số < 1 làm viền 9-slice vẽ dày hơn -> viền pixel-art rõ hơn trên màn 1920x1080.
            img.pixelsPerUnitMultiplier = 0.75f;
            img.color = color;
            return img;
        }

        /// <summary>Khối màu trơn (sprite trắng tô màu): dùng cho nền thanh, vùng QTE, overlay tối.</summary>
        public static Image Box(Transform parent, string name, Color color)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = TavernSprites.White;
            img.color = color;
            return img;
        }

        /// <summary>Ảnh icon giữ tỉ lệ, tự ẩn khi sprite null; raycastTarget = false để không chặn click của ô/nút bên dưới.</summary>
        public static Image Icon(Transform parent, string name, Sprite sprite)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.enabled = sprite != null;
            return img;
        }

        /// <summary>Text chuẩn của quán: font chung, bật rich text (tô màu từng đoạn bằng thẻ color), bóng đổ cho dễ đọc trên nền gỗ.</summary>
        public static Text Label(Transform parent, string name, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var t = Rect(name, parent).gameObject.AddComponent<Text>();
            t.font = TavernSprites.Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            // Label chỉ để hiển thị: không nhận raycast nên click đi xuyên xuống nút/ô phía dưới.
            t.raycastTarget = false;
            var shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        /// <summary>Nút bấm = Panel gỗ + Button + Label giữa nút. Trả Text qua out để đổi chữ nút lúc chạy (vd nút "NẤU 3 PHẦN").</summary>
        public static Button Button(Transform parent, string name, string label, int fontSize, Color color, Action onClick, out Text text)
        {
            var img = Panel(parent, name, color);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            // ColorBlock nhân với màu Panel: sáng lên khi hover, tối khi nhấn, xám khi interactable = false.
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.8f);
            colors.colorMultiplier = 1.2f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            text = Label(img.transform, "Label", label, fontSize, Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(text.rectTransform, 4, 2, 4, 2);
            return btn;
        }

        /// <summary>Bản rút gọn khi không cần đổi chữ nút về sau.</summary>
        public static Button Button(Transform parent, string name, string label, int fontSize, Color color, Action onClick)
        {
            return Button(parent, name, label, fontSize, color, onClick, out _);
        }

        /// <summary>Canvas overlay chuẩn 1920x1080 dùng chung cho cả 3 scene (Restaurant / Village / Dungeon).</summary>
        public static RectTransform Canvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            // Scale theo màn hình, match 0.5 = cân bằng rộng/cao -> mọi toạ độ thiết kế tính theo 1920x1080 dù chạy độ phân giải nào.
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return (RectTransform)go.transform;
        }

        /// <summary>uGUI cần 1 EventSystem trong scene để bấm được nút / ô đồ.</summary>
        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        /// <summary>Thanh tiến độ: nền tối + phần fill co giãn theo anchorMax.x. Trả về Image fill.</summary>
        public static Image Bar(Transform parent, string name, Color fillColor, out RectTransform back)
        {
            var backImg = Box(parent, name, BarBack);
            back = backImg.rectTransform;
            var fill = Box(back, "Fill", fillColor);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            // Pivot trái + co anchorMax.x (xem SetBar) => thanh rút từ phải sang trái, không cần Image.Type.Filled.
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            fill.raycastTarget = false;
            return fill;
        }

        /// <summary>Đặt tỉ lệ 0..1 cho thanh tạo bởi Bar() (Clamp01 để không tràn khung).</summary>
        public static void SetBar(Image fill, float ratio)
        {
            if (fill == null) return;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
        }

        /// <summary>Định dạng số kiểu Việt Nam: 12345 -> "12.345" (dấu chấm ngăn cách hàng nghìn).</summary>
        public static string FormatNumber(int value)
        {
            return value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');
        }

        /// <summary>Mã hex RRGGBB của màu, dùng trong thẻ rich text color=#RRGGBB.</summary>
        public static string Hex(Color c)
        {
            return ColorUtility.ToHtmlStringRGB(c);
        }
    }
}
