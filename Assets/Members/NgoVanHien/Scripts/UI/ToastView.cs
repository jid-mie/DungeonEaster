using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonEater.Tavern
{
    // TavernUI.ShowToast là cổng chung để TavernShift, CookingPanel, CashRegisterTrigger... báo kết quả cho người chơi.
    // Toast mới nhất nằm dưới cùng; đủ MaxToasts thì xoá cái cũ nhất; dùng thời gian unscaled nên vẫn mờ dần khi timeScale = 0.
    /// <summary>Thông báo ngắn ở giữa dưới màn hình, tự mờ dần. Tối đa vài dòng cùng lúc.</summary>
    public class ToastView : MonoBehaviour
    {
        // Tối đa 4 dòng cùng lúc, mỗi dòng cao 52 (+6 khoảng cách khi xếp).
        private const int MaxToasts = 4;
        private const float RowHeight = 52f;

        private RectTransform container;
        private readonly List<Entry> entries = new List<Entry>();

        private class Entry
        {
            public RectTransform rt;
            public Image bg;
            public Text text;
            public Color color;
            public float timeLeft;
            public float duration;
        }

        /// <summary>Tạo vùng chứa toast neo giữa đáy, đặt cao 136 để nằm trên thanh quick item.</summary>
        public void Build(TavernUI ui)
        {
            container = UIKit.Rect("Container", transform);
            UIKit.Place(container, new Vector2(0.5f, 0f), new Vector2(0f, 136f), new Vector2(980f, RowHeight * MaxToasts));
        }

        /// <summary>Thêm 1 toast; đã đủ MaxToasts thì xoá toast cũ nhất trước.</summary>
        public void Show(string message, Color color, float duration)
        {
            if (entries.Count >= MaxToasts)
            {
                Destroy(entries[0].rt.gameObject);
                entries.RemoveAt(0);
            }

            var bg = UIKit.Panel(container, "Toast", new Color(0.16f, 0.1f, 0.06f, 0.92f));
            var text = UIKit.Label(bg.transform, "Text", message, 22, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(text.rectTransform, 16, 4, 16, 4);
            entries.Add(new Entry { rt = bg.rectTransform, bg = bg, text = text, color = color, timeLeft = duration, duration = duration });
            Layout();
        }

        private void Update()
        {
            bool changed = false;
            // Duyệt ngược để RemoveAt(i) không làm lệch chỉ số các phần tử chưa duyệt.
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                e.timeLeft -= Time.unscaledDeltaTime;
                // Chỉ mờ dần trong 0.5s cuối (timeLeft/0.5 > 1 thì Clamp01 giữ alpha = 1).
                float alpha = Mathf.Clamp01(e.timeLeft / 0.5f);
                var c = e.color;
                c.a = alpha;
                e.text.color = c;
                var bgc = e.bg.color;
                bgc.a = 0.92f * alpha;
                e.bg.color = bgc;
                if (e.timeLeft <= 0f)
                {
                    Destroy(e.rt.gameObject);
                    entries.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed) Layout();
        }

        private void Layout()
        {
            // mới nhất ở dưới cùng
            for (int i = 0; i < entries.Count; i++)
            {
                int fromBottom = entries.Count - 1 - i;
                // Bề rộng ôm theo chữ (preferredWidth + lề 48), tối đa 980.
                float width = Mathf.Min(980f, entries[i].text.preferredWidth + 48f);
                UIKit.Place(entries[i].rt, new Vector2(0.5f, 0f), new Vector2(0f, fromBottom * (RowHeight + 6f)), new Vector2(width, RowHeight));
            }
        }
    }
}
