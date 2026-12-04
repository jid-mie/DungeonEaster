using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DungeonEater.Shared;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.Data;
using DungeonEater.TranHuuHau.Inventory;
using DungeonEater.TranHuuHau.Upgrade;

namespace DungeonEater.TranHuuHau.UI
{
    /// <summary>
    /// Giao diện Mua & Bán đồ tại Nhà Trưởng Làng — thiết kế lại hoàn toàn theo chuẩn UIKit & HudSlotView của Hiến:
    /// - Header: Chân dung Trưởng Làng (NPC_Elder_Portrait) + Tiêu đề + Nút đóng X.
    /// - Cột Trái: Danh sách vật phẩm Trưởng Làng bán (có ScrollRect, icon PNG thật, giá vàng, nút MUA tự mờ khi thiếu tiền/đầy túi).
    /// - Cột Phải: Hành trang người chơi (Vàng + Danh tiếng, lưới 10 ô + 4 ô Quick Item dùng HudSlotView, khung chi tiết, nút GÁN QUICK và BÁN).
    /// - Toàn bộ hình ảnh & icon lấy từ 1 file SharedItemIconCatalog duy nhất kéo vào Inspector.
    /// </summary>
    public class VillageShopUI : MonoBehaviour
    {
        public static VillageShopUI Instance { get; private set; }

        [Header("--- Kho Icon dùng chung 3 Scene ---")]
        [Tooltip("Kéo file SharedItemIconCatalog.asset vào đây (1 ô duy nhất)")]
        [SerializeField] private SharedItemIconCatalog iconCatalog;

        private Sprite ElderPortrait => iconCatalog != null ? iconCatalog.elderPortrait : null;
        private Sprite GoldIcon => iconCatalog != null ? iconCatalog.goldIcon : null;
        private Sprite ReputationIcon => iconCatalog != null ? iconCatalog.reputationIcon : null;

        private RectTransform rootPanel;
        private RectTransform window;

        // Cột trái (Danh sách Shop)
        private readonly List<ShopRowView> shopRows = new List<ShopRowView>();

        // Cột phải (Hành trang + Quick + Chi tiết)
        private Text walletGoldText;
        private Text walletRepText;
        private Text capacityText;
        private readonly List<HudSlotView> bagSlotViews = new List<HudSlotView>();
        private readonly List<HudSlotView> quickSlotViews = new List<HudSlotView>();

        private Image detailIcon;
        private Text detailIconFallback;
        private Text detailNameText;
        private Text detailDescText;
        private Text detailSellPriceText;
        private Button sellButton;
        private Text sellButtonText;
        private Button assignQuickButton;

        private RectTransform toastBanner;
        private Text toastMessageText;
        private float toastTimer = 0f;

        private int selectedBackpackIndex = -1;

        public bool IsOpen => rootPanel != null && rootPanel.gameObject.activeSelf;
        public event Action OnShopClosed;

        private class ShopRowView
        {
            public VillageItemData item;
            public Image iconImg;
            public Text iconFallback;
            public Text descLbl;
            public Button buyButton;
            public Text buyButtonText;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            ApplyInspectorIconsToCatalog();
            BuildUI();
            CloseShop();
        }

        private void OnDestroy()
        {
            if (VillageWallet.Instance != null)
            {
                VillageWallet.Instance.OnChanged -= RefreshAll;
            }
            if (VillageInventory.Instance != null)
            {
                VillageInventory.Instance.OnInventoryChanged -= RefreshAll;
            }
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (VillageWallet.Instance != null)
            {
                VillageWallet.Instance.OnChanged += RefreshAll;
            }
            if (VillageInventory.Instance != null)
            {
                VillageInventory.Instance.OnInventoryChanged += RefreshAll;
            }

            // Đồng bộ lại HUD QuickBar nếu VillageHUD khởi tạo trước
            if (VillageHUD.Instance != null) VillageHUD.Instance.RefreshQuickBar();
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E))
            {
                CloseShop();
            }

            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f && toastBanner != null)
                {
                    toastBanner.gameObject.SetActive(false);
                }
            }
        }

        private void ApplyInspectorIconsToCatalog()
        {
            if (iconCatalog == null) return;
            iconCatalog.ForEachAssignedIcon(VillageItemData.SetItemIcon);
        }

        // ========================== DỰNG GIAO DIỆN CHUẨN UIKIT HIẾN ==========================

        private void BuildUI()
        {
            RectTransform canvasParent;
            var existingCanvas = GetComponentInParent<Canvas>();
            if (existingCanvas != null)
            {
                var scaler = existingCanvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                canvasParent = UIKit.Rect("VillageShopRoot", transform);
                UIKit.Stretch(canvasParent, 0, 0, 0, 0);
            }
            else
            {
                canvasParent = UIKit.Canvas(transform, "Village_Shop_Canvas", 120);
            }

            // 1. Nền tối mờ chặn click ra ngoài
            var overlay = UIKit.Box(canvasParent, "ShopOverlay", new Color(0f, 0f, 0f, 0.62f));
            overlay.raycastTarget = true;
            rootPanel = overlay.rectTransform;
            UIKit.Stretch(rootPanel, 0, 0, 0, 0);

            // 2. Cửa sổ chính nâu gỗ (1280 x 760)
            const float winW = 1280f;
            const float winH = 760f;
            var winImg = UIKit.Panel(rootPanel, "ShopWindow", UIKit.Wood);
            winImg.raycastTarget = true;
            window = winImg.rectTransform;
            UIKit.Place(window, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(winW, winH));

            // 3. Header với chân dung Trưởng Làng
            BuildHeader(window, winW);

            // Đường phân cách dọc giữa 2 cột
            var divider = UIKit.Box(window, "ColumnDivider", UIKit.WoodDark);
            divider.raycastTarget = false;
            UIKit.Place(divider.rectTransform, new Vector2(0f, 1f), new Vector2(656f, -104f), new Vector2(4f, winH - 128f));

            // 4. Cột trái: Gian hàng Trưởng Làng (Mua đồ)
            BuildLeftShopColumn(window, winH);

            // 5. Cột phải: Hành trang người chơi (Bán đồ & Gán Quick)
            BuildRightInventoryColumn(window, winW, winH);

            // 6. Thanh Toast phản hồi ở mép dưới cửa sổ
            toastBanner = UIKit.Panel(rootPanel, "ShopToast", UIKit.WoodDark).rectTransform;
            toastBanner.GetComponent<Image>().raycastTarget = false;
            UIKit.Place(toastBanner, new Vector2(0.5f, 0.5f), new Vector2(0f, -(winH * 0.5f + 34f)), new Vector2(720f, 44f));
            toastMessageText = UIKit.Label(toastBanner, "ToastText", "", 20, UIKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(toastMessageText.rectTransform, 14, 4, 14, 4);
            toastBanner.gameObject.SetActive(false);
        }

        private void BuildHeader(RectTransform parent, float winW)
        {
            var header = UIKit.Panel(parent, "Header", UIKit.WoodDark);
            header.raycastTarget = false;
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(winW - 32f, 80f));

            // Chân dung Trưởng Làng
            var portraitSlot = UIKit.Panel(header.transform, "ElderPortraitSlot", UIKit.Slot);
            portraitSlot.raycastTarget = false;
            UIKit.Place(portraitSlot.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(64f, 64f));

            var portraitImg = UIKit.Icon(portraitSlot.transform, "Portrait", ElderPortrait);
            UIKit.Stretch(portraitImg.rectTransform, 4, 4, 4, 4);
            if (ElderPortrait == null)
            {
                var fb = UIKit.Label(portraitSlot.transform, "Fb", "NPC", 16, UIKit.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(fb.rectTransform, 2, 2, 2, 2);
            }

            var titleLbl = UIKit.Label(header.transform, "Title", "TIỆM TIẾP TẾ TRƯỞNG LÀNG", 30, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(titleLbl.rectTransform, new Vector2(0f, 1f), new Vector2(92f, -10f), new Vector2(700f, 36f));

            var subLbl = UIKit.Label(header.transform, "Subtitle", "Mua trang bị chuẩn bị xuống hầm ngục hoặc bán lại nguyên liệu thu thập được", 18, UIKit.TextDim, TextAnchor.UpperLeft);
            UIKit.Place(subLbl.rectTransform, new Vector2(0f, 1f), new Vector2(92f, -46f), new Vector2(820f, 24f));

            var closeBtn = UIKit.Button(header.transform, "CloseBtn", "X", 26, UIKit.ButtonRed, CloseShop);
            UIKit.Place((RectTransform)closeBtn.transform, new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(52f, 52f));
        }

        private void BuildLeftShopColumn(RectTransform parent, float winH)
        {
            const float colX = 24f;
            const float colW = 620f;
            const float topY = -108f;

            var colTitle = UIKit.Label(parent, "ShopColTitle", "GIAN HÀNG TRƯỞNG LÀNG", 21, UIKit.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(colTitle.rectTransform, new Vector2(0f, 1f), new Vector2(colX, topY), new Vector2(colW, 28f));

            float scrollH = winH - 160f;
            var scrollBg = UIKit.Panel(parent, "ShopScrollArea", UIKit.WoodDark);
            UIKit.Place(scrollBg.rectTransform, new Vector2(0f, 1f), new Vector2(colX, topY - 32f), new Vector2(colW, scrollH));

            // Viewport có RectMask2D để cuộn mượt không tràn khung
            var viewport = UIKit.Rect("Viewport", scrollBg.transform);
            UIKit.Stretch(viewport, 10, 10, 10, 10);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = UIKit.Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;

            var scroll = scrollBg.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;

            // Sinh từng dòng vật phẩm
            shopRows.Clear();
            var catalog = VillageItemData.GetShopCatalog();
            const float rowH = 96f;
            const float rowGap = 10f;

            for (int i = 0; i < catalog.Count; i++)
            {
                var item = catalog[i];
                float y = -i * (rowH + rowGap);

                var rowImg = UIKit.Panel(content, $"ShopRow_{item.id}", UIKit.Slot);
                UIKit.Place(rowImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(colW - 24f, rowH));
                rowImg.rectTransform.anchorMin = new Vector2(0f, 1f);
                rowImg.rectTransform.anchorMax = new Vector2(1f, 1f);
                rowImg.rectTransform.pivot = new Vector2(0.5f, 1f);
                rowImg.rectTransform.offsetMin = new Vector2(0f, y - rowH);
                rowImg.rectTransform.offsetMax = new Vector2(0f, y);

                // Khung Icon 68x68
                var iconBox = UIKit.Panel(rowImg.transform, "IconBox", UIKit.Wood);
                iconBox.raycastTarget = false;
                UIKit.Place(iconBox.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(68f, 68f));

                var iconImg = UIKit.Icon(iconBox.transform, "Icon", item.icon);
                UIKit.Stretch(iconImg.rectTransform, 8, 8, 8, 8);

                var iconFb = UIKit.Label(iconBox.transform, "Fallback", item.icon == null ? item.displayName : "", 12, UIKit.TextDim, TextAnchor.MiddleCenter);
                UIKit.Stretch(iconFb.rectTransform, 4, 4, 4, 4);

                // Tên & loại vật phẩm
                var nameLbl = UIKit.Label(rowImg.transform, "Name",
                    $"<b>{item.displayName}</b>  <color=#{UIKit.Hex(UIKit.Rep)}>[{item.category}]</color>",
                    19, UIKit.Text, TextAnchor.UpperLeft);
                UIKit.Place(nameLbl.rectTransform, new Vector2(0f, 1f), new Vector2(92f, -10f), new Vector2(360f, 26f));

                // Mô tả
                var descLbl = UIKit.Label(rowImg.transform, "Desc", item.description, 15, UIKit.TextDim, TextAnchor.UpperLeft);
                UIKit.Place(descLbl.rectTransform, new Vector2(0f, 1f), new Vector2(92f, -38f), new Vector2(356f, 48f));

                // Giá tiền + icon vàng
                var gIcon = UIKit.Icon(rowImg.transform, "GoldIcon", GoldIcon);
                UIKit.Place(gIcon.rectTransform, new Vector2(1f, 1f), new Vector2(-114f, -12f), new Vector2(24f, 24f));

                var priceLbl = UIKit.Label(rowImg.transform, "Price", UIKit.FormatNumber(item.buyPrice), 21, UIKit.Gold, TextAnchor.MiddleRight, FontStyle.Bold);
                UIKit.Place(priceLbl.rectTransform, new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(96f, 28f));

                // Nút MUA chuẩn UIKit (không bị nhân đôi màu)
                var captured = item;
                var buyBtn = UIKit.Button(rowImg.transform, "BuyBtn", "MUA", 18, UIKit.ButtonGreen, () => BuyItem(captured), out var buyBtnTxt);
                UIKit.Place((RectTransform)buyBtn.transform, new Vector2(1f, 0f), new Vector2(-14f, 12f), new Vector2(118f, 40f));

                shopRows.Add(new ShopRowView
                {
                    item = item,
                    iconImg = iconImg,
                    iconFallback = iconFb,
                    descLbl = descLbl,
                    buyButton = buyBtn,
                    buyButtonText = buyBtnTxt
                });
            }

            float totalHeight = catalog.Count * rowH + Mathf.Max(0, catalog.Count - 1) * rowGap;
            content.sizeDelta = new Vector2(0f, totalHeight);
        }

        private void BuildRightInventoryColumn(RectTransform parent, float winW, float winH)
        {
            const float colX = 676f;
            float colW = winW - colX - 24f; // 580px
            const float topY = -108f;

            // 1. Thanh Vàng + Danh tiếng + Sức chứa
            var statsBar = UIKit.Panel(parent, "WalletBar", UIKit.WoodDark);
            statsBar.raycastTarget = false;
            UIKit.Place(statsBar.rectTransform, new Vector2(0f, 1f), new Vector2(colX, topY), new Vector2(colW, 52f));

            var gImg = UIKit.Icon(statsBar.transform, "GoldIcon", GoldIcon);
            UIKit.Place(gImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(32f, 32f));
            walletGoldText = UIKit.Label(statsBar.transform, "GoldVal", "0", 24, UIKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(walletGoldText.rectTransform, new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(165f, 36f));

            var rImg = UIKit.Icon(statsBar.transform, "RepIcon", ReputationIcon);
            UIKit.Place(rImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(226f, 0f), new Vector2(32f, 32f));
            walletRepText = UIKit.Label(statsBar.transform, "RepVal", "0", 24, UIKit.Rep, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(walletRepText.rectTransform, new Vector2(0f, 0.5f), new Vector2(266f, 0f), new Vector2(150f, 36f));

            capacityText = UIKit.Label(statsBar.transform, "CapVal", "0/10 Ô", 18, UIKit.TextDim, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(capacityText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(130f, 34f));

            // 2. Lưới 10 ô Hành trang (5x2) dùng HudSlotView
            var bagLabel = UIKit.Label(parent, "BagLabel", "TÚI ĐỒ (Bấm ô để xem chi tiết / bán / gán Quick)", 18, UIKit.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(bagLabel.rectTransform, new Vector2(0f, 1f), new Vector2(colX, topY - 62f), new Vector2(colW, 24f));

            const float slotSize = 86f;
            const float slotGap = 10f;
            float gridW = 5 * slotSize + 4 * slotGap; // 470
            float gridH = 2 * slotSize + slotGap;     // 182

            var bagGridBg = UIKit.Panel(parent, "BagGridBg", UIKit.WoodDark);
            bagGridBg.raycastTarget = false;
            UIKit.Place(bagGridBg.rectTransform, new Vector2(0f, 1f), new Vector2(colX, topY - 90f), new Vector2(colW, gridH + 24f));

            var bagGrid = UIKit.Rect("BagGrid", bagGridBg.transform);
            UIKit.Place(bagGrid, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(gridW, gridH));
            var bagLayout = bagGrid.gameObject.AddComponent<GridLayoutGroup>();
            bagLayout.cellSize = new Vector2(slotSize, slotSize);
            bagLayout.spacing = new Vector2(slotGap, slotGap);
            bagLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            bagLayout.constraintCount = 5;

            bagSlotViews.Clear();
            for (int i = 0; i < VillageInventory.DefaultSlotCount; i++)
            {
                int capturedIdx = i;
                var rt = UIKit.Rect("BagSlot_" + i, bagGrid);
                bagSlotViews.Add(HudSlotView.Create(rt, UIKit.Slot, null, 5f, 9f, 20, () => OnSelectBackpackSlot(capturedIdx)));
            }

            // 3. Hàng 4 ô Quick Item dùng HudSlotView
            float quickLabelY = topY - 90f - (gridH + 24f) - 12f;
            var quickLabel = UIKit.Label(parent, "QuickLabel",
                $"QUICK ITEM  <color=#{UIKit.Hex(UIKit.TextDim)}>· Bấm ô Quick để tháo nhanh</color>",
                18, UIKit.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(quickLabel.rectTransform, new Vector2(0f, 1f), new Vector2(colX, quickLabelY), new Vector2(colW, 24f));

            const float qSize = 76f;
            float qGridW = 4 * qSize + 3 * 14f;
            var quickBg = UIKit.Panel(parent, "QuickBg", UIKit.WoodDark);
            quickBg.raycastTarget = false;
            UIKit.Place(quickBg.rectTransform, new Vector2(0f, 1f), new Vector2(colX, quickLabelY - 28f), new Vector2(colW, qSize + 20f));

            var quickGrid = UIKit.Rect("QuickGrid", quickBg.transform);
            UIKit.Place(quickGrid, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(qGridW, qSize));
            var qLayout = quickGrid.gameObject.AddComponent<GridLayoutGroup>();
            qLayout.cellSize = new Vector2(qSize, qSize);
            qLayout.spacing = new Vector2(14f, 0f);
            qLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            qLayout.constraintCount = 4;

            quickSlotViews.Clear();
            for (int q = 0; q < VillageInventory.QuickSlotCount; q++)
            {
                int capturedQ = q;
                var rt = UIKit.Rect("QuickSlot_" + q, quickGrid);
                quickSlotViews.Add(HudSlotView.Create(rt, UIKit.WoodLight, (q + 1).ToString(), 5f, 8f, 19, () => OnClickQuickSlot(capturedQ)));
            }

            // 4. Khung Chi tiết & Nút Bán / Gán Quick ở đáy cột phải
            float detailY = quickLabelY - 28f - (qSize + 20f) - 12f;
            float detailH = winH + detailY - 20f; // lấp khít tới đáy cửa sổ
            var detailBox = UIKit.Panel(parent, "DetailPanel", UIKit.WoodDark);
            detailBox.raycastTarget = false;
            UIKit.Place(detailBox.rectTransform, new Vector2(0f, 1f), new Vector2(colX, detailY), new Vector2(colW, Mathf.Max(148f, detailH)));

            var dIconSlot = UIKit.Panel(detailBox.transform, "DetailIconSlot", UIKit.Slot);
            dIconSlot.raycastTarget = false;
            UIKit.Place(dIconSlot.rectTransform, new Vector2(0f, 1f), new Vector2(14f, -14f), new Vector2(68f, 68f));

            detailIcon = UIKit.Icon(dIconSlot.transform, "Icon", null);
            UIKit.Stretch(detailIcon.rectTransform, 8, 8, 8, 8);
            detailIconFallback = UIKit.Label(dIconSlot.transform, "Fallback", "", 12, UIKit.TextDim, TextAnchor.MiddleCenter);
            UIKit.Stretch(detailIconFallback.rectTransform, 4, 4, 4, 4);

            detailNameText = UIKit.Label(detailBox.transform, "DetailName", "Chọn 1 ô trong túi đồ", 20, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(detailNameText.rectTransform, new Vector2(0f, 1f), new Vector2(94f, -12f), new Vector2(colW - 108f, 26f));

            detailDescText = UIKit.Label(detailBox.transform, "DetailDesc", "Bấm vào vật phẩm bất kỳ trong Túi đồ để bán hoặc gán vào thanh Quick Item.", 16, UIKit.Text, TextAnchor.UpperLeft);
            UIKit.Place(detailDescText.rectTransform, new Vector2(0f, 1f), new Vector2(94f, -40f), new Vector2(colW - 108f, 54f));

            detailSellPriceText = UIKit.Label(detailBox.transform, "SellPrice", "", 18, UIKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(detailSellPriceText.rectTransform, new Vector2(0f, 0f), new Vector2(16f, 14f), new Vector2(240f, 38f));

            assignQuickButton = UIKit.Button(detailBox.transform, "AssignQuickBtn", "GÁN QUICK", 17, UIKit.ButtonBlue, OnAssignToQuick);
            UIKit.Place((RectTransform)assignQuickButton.transform, new Vector2(1f, 0f), new Vector2(-176f, 12f), new Vector2(146f, 40f));
            assignQuickButton.gameObject.SetActive(false);

            sellButton = UIKit.Button(detailBox.transform, "SellBtn", "BÁN 1 CÁI", 17, UIKit.ButtonBrown, OnSellSelectedSlot, out sellButtonText);
            UIKit.Place((RectTransform)sellButton.transform, new Vector2(1f, 0f), new Vector2(-14f, 12f), new Vector2(150f, 40f));
            sellButton.gameObject.SetActive(false);
        }

        // ========================== LOGIC GIAO DỊCH MUA / BÁN ==========================

        public void OpenShop()
        {
            if (rootPanel != null) rootPanel.gameObject.SetActive(true);
            selectedBackpackIndex = -1;
            RefreshAll();
        }

        public void CloseShop()
        {
            if (rootPanel != null) rootPanel.gameObject.SetActive(false);
            if (toastBanner != null) toastBanner.gameObject.SetActive(false);
            OnShopClosed?.Invoke();
        }

        private void BuyItem(VillageItemData item)
        {
            var wallet = VillageWallet.Instance;
            var inv = VillageInventory.Instance;
            if (wallet == null || inv == null || item == null) return;

            if (item.requiredBossFloor > 0 && !UpgradeSystem.IsFloorCleared(item.requiredBossFloor))
            {
                ShowToast($"Chưa mở bán! Cần hạ Boss Tầng {item.requiredBossFloor} để mở khóa {item.displayName}.", UIKit.Bad);
                return;
            }

            if (wallet.Gold < item.buyPrice)
            {
                ShowToast($"Không đủ vàng! Cần {UIKit.FormatNumber(item.buyPrice)} vàng (hiện có {UIKit.FormatNumber(wallet.Gold)}).", UIKit.Bad);
                return;
            }

            if (!inv.CanAddItem(item, 1))
            {
                ShowToast("Hành trang đã đầy (10 ô, tối đa 5 stack mỗi ô)!", UIKit.Bad);
                return;
            }

            wallet.SpendGold(item.buyPrice);
            inv.AddItem(item, 1);
            ShowToast($"Đã mua 1x {item.displayName} (-{UIKit.FormatNumber(item.buyPrice)} Vàng).", UIKit.Good);
            RefreshAll();
        }

        private void OnSelectBackpackSlot(int index)
        {
            selectedBackpackIndex = (selectedBackpackIndex == index) ? -1 : index;
            RefreshRightPanel();
            UpdateDetailPanel();
        }

        private void OnSellSelectedSlot()
        {
            var inv = VillageInventory.Instance;
            var wallet = VillageWallet.Instance;
            if (inv == null || wallet == null || selectedBackpackIndex < 0 || selectedBackpackIndex >= inv.Slots.Count) return;

            var slot = inv.Slots[selectedBackpackIndex];
            if (slot.IsEmpty) return;

            int price = slot.item.sellPrice;
            string itemName = slot.item.displayName;

            inv.RemoveItem(selectedBackpackIndex, 1);
            wallet.AddGold(price);

            ShowToast($"Đã bán 1x {itemName} (+{UIKit.FormatNumber(price)} Vàng).", UIKit.Good);
            RefreshAll();
        }

        private void OnAssignToQuick()
        {
            var inv = VillageInventory.Instance;
            if (inv == null || selectedBackpackIndex < 0 || selectedBackpackIndex >= inv.Slots.Count) return;
            var slot = inv.Slots[selectedBackpackIndex];
            if (slot.IsEmpty) return;

            int targetQuick = 0;
            for (int q = 0; q < VillageInventory.QuickSlotCount; q++)
            {
                if (inv.QuickSlotIndices[q] == -1)
                {
                    targetQuick = q;
                    break;
                }
            }

            inv.SetQuickSlot(targetQuick, selectedBackpackIndex);
            ShowToast($"Đã gán {slot.item.displayName} vào Quick Item [{targetQuick + 1}].", UIKit.Rep);
            RefreshRightPanel();
        }

        private void OnClickQuickSlot(int quickIndex)
        {
            var inv = VillageInventory.Instance;
            if (inv == null) return;

            if (inv.QuickSlotIndices[quickIndex] != -1)
            {
                inv.ClearQuickSlot(quickIndex);
                ShowToast($"Đã tháo vật phẩm khỏi Quick Item [{quickIndex + 1}].", UIKit.Text);
                RefreshRightPanel();
            }
        }

        private void RefreshAll()
        {
            RefreshShopRows();
            RefreshRightPanel();
            UpdateDetailPanel();
        }

        private void RefreshShopRows()
        {
            var wallet = VillageWallet.Instance;
            var inv = VillageInventory.Instance;

            for (int i = 0; i < shopRows.Count; i++)
            {
                var r = shopRows[i];
                if (r.iconImg != null)
                {
                    r.iconImg.sprite = r.item.icon;
                    r.iconImg.enabled = r.item.icon != null;
                }
                if (r.iconFallback != null)
                {
                    r.iconFallback.text = r.item.icon == null ? r.item.displayName : "";
                }

                bool isUnlocked = r.item.requiredBossFloor <= 0 || UpgradeSystem.IsFloorCleared(r.item.requiredBossFloor);

                if (r.descLbl != null)
                {
                    r.descLbl.text = isUnlocked
                        ? r.item.description
                        : $"<color=#{UIKit.Hex(UIKit.Bad)}>Chưa mở bán — Cần hạ Boss Tầng {r.item.requiredBossFloor}</color>";
                }

                if (r.buyButton != null)
                {
                    bool canBuy = isUnlocked && wallet != null && inv != null
                        && wallet.Gold >= r.item.buyPrice
                        && inv.CanAddItem(r.item, 1);
                    r.buyButton.interactable = canBuy;
                    if (r.buyButtonText != null)
                    {
                        r.buyButtonText.text = isUnlocked ? "MUA" : $"KHÓA (T{r.item.requiredBossFloor})";
                    }
                }
            }
        }

        private void RefreshRightPanel()
        {
            var wallet = VillageWallet.Instance;
            var inv = VillageInventory.Instance;

            if (wallet != null)
            {
                if (walletGoldText != null) walletGoldText.text = UIKit.FormatNumber(wallet.Gold);
                if (walletRepText != null) walletRepText.text = UIKit.FormatNumber(wallet.Reputation);
            }

            if (inv == null) return;

            if (capacityText != null)
            {
                capacityText.text = $"{inv.GetUsedSlotCount()}/{VillageInventory.DefaultSlotCount} Ô";
            }

            for (int i = 0; i < bagSlotViews.Count; i++)
            {
                var slot = inv.Slots[i];
                var view = bagSlotViews[i];

                if (slot.IsEmpty)
                    view.SetContent(null, 0, null);
                else
                    view.SetContent(slot.item.icon, slot.count, slot.item.displayName);

                view.SetFrameColor(UIKit.Slot, slot.IsEmpty ? 0.6f : 1f);
                view.SetHighlight(i == selectedBackpackIndex && !slot.IsEmpty, UIKit.Highlight);
            }

            for (int q = 0; q < quickSlotViews.Count; q++)
            {
                var qSlot = inv.GetQuickSlotItem(q);
                var view = quickSlotViews[q];

                bool isEmpty = qSlot == null || qSlot.IsEmpty;
                if (isEmpty)
                    view.SetContent(null, 0, null);
                else
                    view.SetContent(qSlot.item.icon, qSlot.count, qSlot.item.displayName);

                view.SetFrameColor(UIKit.WoodLight, isEmpty ? 0.55f : 1f);
                view.SetHighlight(false, UIKit.Highlight);
            }
        }

        private void UpdateDetailPanel()
        {
            var inv = VillageInventory.Instance;
            if (inv == null || selectedBackpackIndex < 0 || selectedBackpackIndex >= inv.Slots.Count || inv.Slots[selectedBackpackIndex].IsEmpty)
            {
                detailNameText.text = "Chọn 1 ô trong túi đồ";
                detailDescText.text = "Bấm vào vật phẩm bất kỳ trong Túi đồ để xem thông tin, bán lại lấy vàng hoặc gán vào thanh Quick Item.";
                detailSellPriceText.text = "";
                detailIcon.enabled = false;
                detailIconFallback.text = "";
                sellButton.gameObject.SetActive(false);
                assignQuickButton.gameObject.SetActive(false);
                return;
            }

            var slot = inv.Slots[selectedBackpackIndex];
            var it = slot.item;

            detailNameText.text = $"{it.displayName}  <color=#{UIKit.Hex(UIKit.Rep)}>[{it.category}]</color>";
            detailDescText.text = $"{it.description}\nĐang có: <b>{slot.count}/{it.maxStack}</b> trong ô này.";
            detailSellPriceText.text = $"Giá bán: +{UIKit.FormatNumber(it.sellPrice)} Vàng";

            detailIcon.sprite = it.icon;
            detailIcon.enabled = it.icon != null;
            detailIconFallback.text = it.icon == null ? it.displayName : "";

            if (sellButtonText != null) sellButtonText.text = $"BÁN (+{UIKit.FormatNumber(it.sellPrice)})";
            sellButton.gameObject.SetActive(true);
            assignQuickButton.gameObject.SetActive(true);
        }

        private void ShowToast(string message, Color color)
        {
            if (toastBanner == null || toastMessageText == null) return;
            toastMessageText.text = message;
            toastMessageText.color = color;
            toastBanner.gameObject.SetActive(true);
            toastTimer = 2.6f;
        }
    }
}
