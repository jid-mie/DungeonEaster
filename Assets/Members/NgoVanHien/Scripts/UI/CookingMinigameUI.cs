using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DungeonEater.Tavern
{
    // Hỏi đáp: Vì sao kim dùng Time.unscaledDeltaTime? — để tốc độ kim không phụ thuộc Time.timeScale (slow-mo/pause của game),
    // QTE luôn chạy đều như nhau với người chơi.
    /// <summary>
    /// Minigame QTE Nấu Ăn theo đúng đặc tả Dungeon Eater.md (Mục 3.2.2 & 5.1):
    /// - Thanh đo 3 vùng: Tệ (Đỏ - 2 bên), Tốt (Xanh lá - vùng giữa), Hoàn hảo (Vàng kim - tâm).
    /// - Cây kim di chuyển qua lại, người chơi nhấn [Space] hoặc click nút "CHỐT LỬA" để quyết định chất lượng món.
    /// - Dựng 100% bằng UIKit nâu gỗ của Hiến.
    /// Cách chấm điểm: kim chạy PingPong 0..1 trên thanh; khi chốt lấy khoảng cách tới tâm |x - 0.5|:
    /// ≤ perfectHalfWidth -> Perfect, ≤ goodHalfWidth -> Good, còn lại -> Worst. Kết quả trả về CookingPanel qua callback.
    /// Chất lượng được lưu vào ô hòm đồ (Kitchen.Cook -> PlayerInventory); khi giao, TavernCustomer.TryServe
    /// nhân vàng x1.25 (Perfect) / x0.5 (Worst) và cộng/trừ danh tiếng theo chất lượng.
    /// </summary>
    public class CookingMinigameUI : MonoBehaviour
    {
        // Kích thước thanh đo (đơn vị toạ độ thiết kế 1920x1080).
        private const float BarWidth = 580f;
        private const float BarHeight = 42f;

        private GameObject overlayGo;
        private Image dishIcon;
        private Text titleText;
        private Text hintText;
        private Text resultText;
        private Button stopButton;

        private RectTransform goodZoneRt;
        private RectTransform perfectZoneRt;
        private RectTransform needleRt;

        // isPlaying: kim đang chạy; isResolving: đã chốt, đang hiện kết quả 0.55s.
        // Hai cờ chặn chốt 2 lần (vd bấm Space và click nút cùng lúc).
        private bool isPlaying = false;
        private bool isResolving = false;
        private float cursorPos = 0f; // 0..1
        // Giá trị mặc định; StartMinigame tính lại theo giá món.
        private float needleSpeed = 1.25f;
        private float goodHalfWidth = 0.23f;    // vùng Tốt: [0.27 .. 0.73] (46% chiều dài thanh)
        private float perfectHalfWidth = 0.075f; // vùng Hoàn hảo: [0.425 .. 0.575] (15% chiều dài thanh)
        private Action<DishQuality> onCompleted;

        /// <summary>QTE đang hiển thị (CookingPanel dùng để chặn bấm NẤU lần nữa và huỷ QTE khi đóng bảng).</summary>
        public bool IsActive => overlayGo != null && overlayGo.activeSelf;

        /// <summary>Dựng overlay QTE (ẩn sẵn) làm con của CookingPanel. Overlay tối phủ kín màn hình và chặn click xuống bảng nấu phía sau.</summary>
        public void Build(Transform parent)
        {
            var overlay = UIKit.Box(parent, "CookingQTE_Overlay", new Color(0f, 0f, 0f, 0.58f));
            overlay.raycastTarget = true;
            UIKit.Stretch(overlay.rectTransform, 0, 0, 0, 0);
            overlayGo = overlay.gameObject;

            var card = UIKit.Panel(overlay.transform, "QTECard", UIKit.Wood).rectTransform;
            card.GetComponent<Image>().raycastTarget = true;
            UIKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 300f));

            // Header
            var header = UIKit.Panel(card, "Header", UIKit.WoodDark);
            header.raycastTarget = false;
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(648f, 70f));

            var iconBox = UIKit.Panel(header.transform, "IconSlot", UIKit.Slot);
            iconBox.raycastTarget = false;
            UIKit.Place(iconBox.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(54f, 54f));

            dishIcon = UIKit.Icon(iconBox.transform, "Icon", null);
            UIKit.Stretch(dishIcon.rectTransform, 6, 6, 6, 6);

            titleText = UIKit.Label(header.transform, "Title", "CANH LỬA NẤU ĂN", 24, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(78f, -10f), new Vector2(550f, 30f));

            hintText = UIKit.Label(header.transform, "Hint", "Nhấn [SPACE] hoặc bấm nút khi cây kim vào vùng VÀNG (Hoàn hảo) hoặc XANH (Tốt)", 15, UIKit.TextDim, TextAnchor.UpperLeft);
            UIKit.Place(hintText.rectTransform, new Vector2(0f, 1f), new Vector2(78f, -40f), new Vector2(556f, 22f));

            // Thanh đo QTE 3 vùng (Tệ -> Tốt -> Hoàn hảo)
            var barFrame = UIKit.Panel(card, "BarFrame", UIKit.WoodDark).rectTransform;
            UIKit.Place(barFrame, new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(BarWidth + 16f, BarHeight + 16f));

            var barRoot = UIKit.Rect("BarTrack", barFrame);
            UIKit.Place(barRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BarWidth, BarHeight));

            // Thứ tự vẽ: đỏ (nền) -> xanh -> vàng -> kim; vùng sau đè vùng trước, mỗi vùng chỉ cần đặt anchor đối xứng quanh tâm 0.5.
            // 1. Nền Đỏ (Vùng Tệ)
            var worstBg = UIKit.Box(barRoot, "WorstZone", new Color32(0xc8, 0x38, 0x30, 0xff));
            UIKit.Stretch(worstBg.rectTransform, 0, 0, 0, 0);

            // 2. Vùng Xanh lá (Tốt)
            var goodImg = UIKit.Box(barRoot, "GoodZone", new Color32(0x4f, 0x9e, 0x3b, 0xff));
            goodZoneRt = goodImg.rectTransform;

            // 3. Vùng Vàng kim (Hoàn hảo)
            var perfectImg = UIKit.Box(barRoot, "PerfectZone", UIKit.Highlight);
            perfectZoneRt = perfectImg.rectTransform;

            // 4. Cây kim di chuyển
            var needleImg = UIKit.Panel(barRoot, "Needle", Color.white);
            needleRt = needleImg.rectTransform;
            // Kim neo ở mép trái, giữa chiều cao thanh: anchoredPosition.x = tỉ lệ 0..1 * BarWidth.
            needleRt.anchorMin = new Vector2(0f, 0.5f);
            needleRt.anchorMax = new Vector2(0f, 0.5f);
            needleRt.pivot = new Vector2(0.5f, 0.5f);
            needleRt.sizeDelta = new Vector2(12f, BarHeight + 14f);

            // Chú thích 3 màu ngay dưới thanh đo
            var legend = UIKit.Label(card, "Legend",
                $"<color=#{UIKit.Hex(UIKit.Bad)}>■ Tệ (-Rep)</color>     " +
                $"<color=#{UIKit.Hex(UIKit.Good)}>■ Tốt (Chuẩn)</color>     " +
                $"<color=#{UIKit.Hex(UIKit.Highlight)}>■ Hoàn hảo (+Rep & +Vàng)</color>",
                16, UIKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(legend.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(600f, 24f));

            // Nhãn kết quả khi chốt
            resultText = UIKit.Label(card, "Result", "", 24, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(resultText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(560f, 32f));

            // Nút Chốt Lửa
            stopButton = UIKit.Button(card, "StopBtn", "CHỐT LỬA  [SPACE]", 22, UIKit.ButtonGreen, TryStopNeedle);
            UIKit.Place((RectTransform)stopButton.transform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(300f, 52f));

            overlayGo.SetActive(false);
        }

        /// <summary>Bắt đầu QTE cho recipe x quantity; onCompleteCallback nhận DishQuality khi người chơi chốt.</summary>
        public void StartMinigame(RecipeData recipe, int quantity, Action<DishQuality> onCompleteCallback)
        {
            if (recipe == null || overlayGo == null) return;

            onCompleted = onCompleteCallback;
            isPlaying = true;
            isResolving = false;
            cursorPos = 0f;

            // Món càng đắt (tầng cao) thì kim chạy nhanh hơn nhẹ cho có cảm giác thử thách
            // priceFactor 0..1: món 30 vàng -> 0 (dễ nhất), món ≥ 350 vàng -> 1 (khó nhất).
            // Khó hơn = kim nhanh hơn (1.15 -> 1.85 lượt/giây) + vùng Hoàn hảo (±0.085 -> ±0.055) và Tốt (±0.25 -> ±0.19) hẹp lại.
            float priceFactor = Mathf.Clamp01((recipe.goldPrice - 30f) / 320f);
            needleSpeed = Mathf.Lerp(1.15f, 1.85f, priceFactor);
            perfectHalfWidth = Mathf.Lerp(0.085f, 0.055f, priceFactor);
            goodHalfWidth = Mathf.Lerp(0.25f, 0.19f, priceFactor);

            ApplyZoneLayout();

            dishIcon.sprite = recipe.Icon;
            dishIcon.enabled = recipe.Icon != null;
            titleText.text = $"NẤU {quantity}x {recipe.DisplayName.ToUpperInvariant()}";
            resultText.text = "";
            if (stopButton != null) stopButton.interactable = true;

            overlayGo.SetActive(true);
            // Đưa overlay lên trên cùng trong CookingPanel để cửa sổ chọn món không che.
            overlayGo.transform.SetAsLastSibling();
        }

        /// <summary>Huỷ QTE giữa chừng (khi đóng bảng nấu): bỏ callback nên Kitchen.Cook không chạy, không mất nguyên liệu.</summary>
        public void Cancel()
        {
            StopAllCoroutines();
            isPlaying = false;
            isResolving = false;
            onCompleted = null;
            if (overlayGo != null) overlayGo.SetActive(false);
        }

        /// <summary>Chuyển nửa độ rộng vùng (tỉ lệ 0..1) thành anchorMin/Max đối xứng quanh tâm thanh.</summary>
        private void ApplyZoneLayout()
        {
            if (goodZoneRt != null)
            {
                goodZoneRt.anchorMin = new Vector2(0.5f - goodHalfWidth, 0f);
                goodZoneRt.anchorMax = new Vector2(0.5f + goodHalfWidth, 1f);
                goodZoneRt.offsetMin = Vector2.zero;
                goodZoneRt.offsetMax = Vector2.zero;
            }
            if (perfectZoneRt != null)
            {
                perfectZoneRt.anchorMin = new Vector2(0.5f - perfectHalfWidth, 0f);
                perfectZoneRt.anchorMax = new Vector2(0.5f + perfectHalfWidth, 1f);
                perfectZoneRt.offsetMin = Vector2.zero;
                perfectZoneRt.offsetMax = Vector2.zero;
            }
        }

        private void Update()
        {
            if (!isPlaying || isResolving) return;

            // cursorPos tăng liên tục; PingPong gập thành 0->1->0 nên kim chạy qua lại. needleSpeed = số lần đi hết chiều dài thanh mỗi giây.
            cursorPos += Time.unscaledDeltaTime * needleSpeed;
            float normalizedX = Mathf.PingPong(cursorPos, 1f);

            if (needleRt != null)
            {
                needleRt.anchoredPosition = new Vector2(normalizedX * BarWidth, 0f);
            }

            // Phím chốt: Space hoặc Enter (song song với nút CHỐT LỬA bấm chuột).
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            {
                TryStopNeedle();
            }
        }

        /// <summary>Chốt kim: chấm chất lượng theo khoảng cách tới tâm, phát âm thanh tương ứng rồi kết thúc sau 0.55s.</summary>
        private void TryStopNeedle()
        {
            if (!isPlaying || isResolving) return;
            isPlaying = false;
            isResolving = true;
            if (stopButton != null) stopButton.interactable = false;

            float normalizedX = Mathf.PingPong(cursorPos, 1f);
            // Xét vùng hẹp nhất (Hoàn hảo) trước, rồi tới Tốt; ngoài cả hai là Tệ.
            float distFromCenter = Mathf.Abs(normalizedX - 0.5f);

            DishQuality quality;
            if (distFromCenter <= perfectHalfWidth)
            {
                quality = DishQuality.Perfect;
                resultText.text = "HOÀN HẢO! (+Danh tiếng & +Vàng)";
                resultText.color = UIKit.Highlight;
                DungeonEater.Core.SoundManager.Instance?.PlayServeSuccess();
            }
            else if (distFromCenter <= goodHalfWidth)
            {
                quality = DishQuality.Good;
                resultText.text = "TỐT! (Đạt chuẩn)";
                resultText.color = UIKit.Good;
                DungeonEater.Core.SoundManager.Instance?.PlayCook();
            }
            else
            {
                quality = DishQuality.Worst;
                resultText.text = "TỆ... (Bị cháy / sống)";
                resultText.color = UIKit.Bad;
                DungeonEater.Core.SoundManager.Instance?.PlayCustomerAngry();
            }

            StartCoroutine(FinishAfterDelay(quality));
        }

        /// <summary>Chờ 0.55s (thời gian thực) cho người chơi đọc kết quả rồi ẩn overlay và gọi callback.</summary>
        private IEnumerator FinishAfterDelay(DishQuality quality)
        {
            yield return new WaitForSecondsRealtime(0.55f);
            isResolving = false;
            if (overlayGo != null) overlayGo.SetActive(false);

            // Lấy callback ra và xoá trước khi gọi, để callback có mở QTE mới cũng không bị gọi lặp.
            var cb = onCompleted;
            onCompleted = null;
            cb?.Invoke(quality);
        }
    }
}

