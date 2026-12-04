using System;
using UnityEngine;
using UnityEngine.UI;
using DungeonEater.Core;
using DungeonEater.Tavern;

namespace NguyenVanHai.UI
{
    /// <summary>
    /// Popup hiển thị giấy khi mở Rương trong Dungeon (100% dựng bằng UIKit của Hiến):
    /// 1. ShowRecipe(...) : Mẩu giấy nhỏ gọn + icon + tiêu đề Công thức nấu ăn.
    /// 2. ShowLore(...)   : Trang giấy lớn có khung viền + tiêu đề + nội dung cốt truyện có thanh cuộn.
    /// Tự động tạm dừng Time.timeScale = 0 khi người chơi đang đọc, nhấn [F] / [Esc] hoặc bấm nút Đóng để đóng.
    /// </summary>
    public class DungeonNoteViewerUI : MonoBehaviour
    {
        private static DungeonNoteViewerUI instance;

        // Tông giấy da ấm lấy từ bảng màu UIKit của Hiến (UIKit.Text = #F3E2C0)
        private static readonly Color PaperCream = new Color32(0xf3, 0xe2, 0xc0, 0xff);
        private static readonly Color PaperBorder = new Color32(0x8a, 0x5a, 0x34, 0xff);
        private static readonly Color InkDark = new Color32(0x2d, 0x1a, 0x0e, 0xff);
        private static readonly Color InkSubtle = new Color32(0x5c, 0x3d, 0x24, 0xff);

        private Canvas rootCanvas;
        private GameObject backdrop;

        // Recipe Slip (Mẩu giấy nhỏ)
        private GameObject recipeSlipRoot;
        private Image recipeIconImage;
        private Text recipeTitleText;
        private Text recipeSubtitleText;

        // Lore Page (Trang giấy lớn)
        private GameObject lorePageRoot;
        private Text loreTitleText;
        private Text loreBodyText;
        private ScrollRect loreScrollRect;

        private bool isShowing = false;
        private float openedRealtime = 0f;
        private float previousTimeScale = 1f;
        private Action onClosedCallback;

        public static bool IsOpen => instance != null && instance.isShowing;

        private static DungeonNoteViewerUI EnsureInstance()
        {
            if (instance != null) return instance;

            var go = new GameObject("DungeonNoteViewerUI");
            instance = go.AddComponent<DungeonNoteViewerUI>();
            return instance;
        }

        public static void ShowRecipe(string recipeTitle, string subtitle = "Đã mở khóa trong Sổ Công Thức Quán Ăn!", Sprite icon = null, Action onClosed = null)
        {
            EnsureInstance().OpenRecipeInternal(recipeTitle, subtitle, icon, onClosed);
        }

        public static void ShowLore(string loreTitle, string loreBody, Action onClosed = null)
        {
            EnsureInstance().OpenLoreInternal(loreTitle, loreBody, onClosed);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            BuildUI();
        }

        private void OnDestroy()
        {
            if (isShowing)
            {
                Time.timeScale = previousTimeScale;
                isShowing = false;
            }
            if (instance == this) instance = null;
        }

        private void Update()
        {
            if (!isShowing) return;

            // Tránh bấm [F] mở rương xong đóng ngay lập tức trong cùng 1 frame
            if (Time.unscaledTime - openedRealtime < 0.22f) return;

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
            {
                Close();
            }
        }

        private void OpenRecipeInternal(string title, string subtitle, Sprite icon, Action onClosed)
        {
            PrepareOpen(onClosed);

            if (lorePageRoot != null) lorePageRoot.SetActive(false);
            if (recipeSlipRoot != null) recipeSlipRoot.SetActive(true);

            if (recipeTitleText != null)
                recipeTitleText.text = string.IsNullOrWhiteSpace(title) ? "Công Thức Bí Truyền" : title;

            if (recipeSubtitleText != null)
                recipeSubtitleText.text = string.IsNullOrWhiteSpace(subtitle) ? "Đã lưu vào Sổ Công Thức Quán Ăn." : subtitle;

            if (recipeIconImage != null)
            {
                recipeIconImage.sprite = icon;
                recipeIconImage.enabled = icon != null;
                if (recipeIconImage.transform.parent != null)
                    recipeIconImage.transform.parent.gameObject.SetActive(icon != null);
            }
        }

        private void OpenLoreInternal(string title, string body, Action onClosed)
        {
            PrepareOpen(onClosed);

            if (recipeSlipRoot != null) recipeSlipRoot.SetActive(false);
            if (lorePageRoot != null) lorePageRoot.SetActive(true);

            if (loreTitleText != null)
                loreTitleText.text = string.IsNullOrWhiteSpace(title) ? "Trang Nhật Ký Cũ" : title;

            if (loreBodyText != null)
                loreBodyText.text = string.IsNullOrWhiteSpace(body) ? "(Trang giấy đã phai mờ theo thời gian...)" : body;

            if (loreScrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                loreScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void PrepareOpen(Action onClosed)
        {
            if (!isShowing)
            {
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }

            isShowing = true;
            openedRealtime = Time.unscaledTime;
            onClosedCallback = onClosed;

            if (backdrop != null) backdrop.SetActive(true);
            SoundManager.Instance?.PlayPickup();
        }

        public void Close()
        {
            if (!isShowing) return;

            isShowing = false;
            if (backdrop != null) backdrop.SetActive(false);
            if (recipeSlipRoot != null) recipeSlipRoot.SetActive(false);
            if (lorePageRoot != null) lorePageRoot.SetActive(false);

            Time.timeScale = previousTimeScale > 0.01f ? previousTimeScale : 1f;

            var cb = onClosedCallback;
            onClosedCallback = null;
            cb?.Invoke();
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("DungeonNote_Canvas");
            canvasGo.transform.SetParent(transform, false);
            rootCanvas = canvasGo.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 220;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Nền tối mờ chặn click xuyên
            var bgImg = UIKit.Box(canvasGo.transform, "Backdrop", new Color(0.04f, 0.02f, 0.01f, 0.72f));
            UIKit.Stretch(bgImg.rectTransform, 0, 0, 0, 0);
            bgImg.raycastTarget = true;
            backdrop = bgImg.gameObject;

            BuildRecipeSlip(backdrop.transform);
            BuildLorePage(backdrop.transform);

            backdrop.SetActive(false);
        }

        private void BuildRecipeSlip(Transform parent)
        {
            // Mẩu giấy nhỏ gọn (540 x 300) dùng UIKit.Panel 9-slice của Hiến
            var outer = UIKit.Panel(parent, "RecipeSlip_Outer", PaperBorder);
            UIKit.Place(outer.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 310f));
            recipeSlipRoot = outer.gameObject;

            var paper = UIKit.Panel(outer.transform, "PaperInner", PaperCream);
            UIKit.Stretch(paper.rectTransform, 10, 10, 10, 10);

            // Nhãn nhỏ đầu trang
            var headerBadge = UIKit.Label(paper.transform, "Tag", "CÔNG THỨC MỚI", 18, InkSubtle, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(headerBadge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(480f, 28f));

            // Đường kẻ trang trí
            var line = UIKit.Box(paper.transform, "Divider", new Color(0.54f, 0.35f, 0.20f, 0.45f));
            UIKit.Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(360f, 2f));

            // Khung icon món ăn (tự ẩn nếu chưa có icon)
            var iconFrame = UIKit.Panel(paper.transform, "IconFrame", UIKit.Slot);
            UIKit.Place(iconFrame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(76f, 76f));
            recipeIconImage = UIKit.Icon(iconFrame.transform, "Icon", null);
            UIKit.Stretch(recipeIconImage.rectTransform, 8, 8, 8, 8);

            // Tiêu đề công thức
            recipeTitleText = UIKit.Label(paper.transform, "RecipeTitle", "Tên Công Thức", 28, InkDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(recipeTitleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(490f, 44f));

            // Dòng chú thích nhỏ
            recipeSubtitleText = UIKit.Label(paper.transform, "RecipeSubtitle", "Đã lưu vào Sổ Công Thức Quán Ăn.", 17, InkSubtle, TextAnchor.MiddleCenter, FontStyle.Italic);
            UIKit.Place(recipeSubtitleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -74f), new Vector2(490f, 30f));

            // Nút đóng bằng UIKit.Button của Hiến
            var closeBtn = UIKit.Button(paper.transform, "CloseBtn", "Nhận & Đóng [F]", 18, UIKit.ButtonBrown, Close);
            UIKit.Place((RectTransform)closeBtn.transform, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(210f, 42f));

            recipeSlipRoot.SetActive(false);
        }

        private void BuildLorePage(Transform parent)
        {
            // Trang giấy lớn (680 x 760) dùng UIKit.Panel 9-slice của Hiến
            var outer = UIKit.Panel(parent, "LorePage_Outer", PaperBorder);
            UIKit.Place(outer.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 760f));
            lorePageRoot = outer.gameObject;

            var paper = UIKit.Panel(outer.transform, "PaperInner", PaperCream);
            UIKit.Stretch(paper.rectTransform, 14, 14, 14, 14);

            // Nhãn trang ghi chép
            var tag = UIKit.Label(paper.transform, "Tag", "GHI CHÉP HẦM NGỤC", 16, InkSubtle, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(600f, 24f));

            // Tiêu đề trang Lore
            loreTitleText = UIKit.Label(paper.transform, "LoreTitle", "Nhật Ký Cổ", 28, InkDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(loreTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(620f, 44f));

            var line = UIKit.Box(paper.transform, "Divider", new Color(0.54f, 0.35f, 0.20f, 0.5f));
            UIKit.Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(540f, 2f));

            // Vùng nội dung có thanh cuộn (ScrollRect)
            var scrollGo = UIKit.Rect("LoreScrollView", paper.transform);
            UIKit.Stretch(scrollGo, 36, 92, 36, 114);
            var scrollImg = scrollGo.gameObject.AddComponent<Image>();
            scrollImg.color = new Color(0.35f, 0.22f, 0.12f, 0.06f);
            scrollGo.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            loreScrollRect = scrollGo.gameObject.AddComponent<ScrollRect>();
            loreScrollRect.horizontal = false;
            loreScrollRect.vertical = true;
            loreScrollRect.movementType = ScrollRect.MovementType.Clamped;
            loreScrollRect.scrollSensitivity = 28f;

            var content = UIKit.Rect("Content", scrollGo);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = new Vector2(14f, 0f);
            content.offsetMax = new Vector2(-14f, 0f);

            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 12, 16);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            loreBodyText = UIKit.Label(content, "LoreBody", "", 21, InkDark, TextAnchor.UpperLeft, FontStyle.Normal);
            loreBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            loreBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            loreBodyText.lineSpacing = 1.32f;

            loreScrollRect.content = content;
            loreScrollRect.viewport = scrollGo;

            // Gợi ý phím + Nút Đóng
            var hint = UIKit.Label(paper.transform, "Hint", "Lăn chuột để đọc tiếp · Nhấn [F] hoặc [Esc] để đóng", 15, InkSubtle, TextAnchor.MiddleCenter, FontStyle.Italic);
            UIKit.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 68f), new Vector2(580f, 24f));

            var closeBtn = UIKit.Button(paper.transform, "CloseBtn", "Đóng Trang Giấy", 18, UIKit.ButtonBrown, Close);
            UIKit.Place((RectTransform)closeBtn.transform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(220f, 42f));

            lorePageRoot.SetActive(false);
        }
    }
}
