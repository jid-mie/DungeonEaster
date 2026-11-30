using UnityEngine;
using UnityEngine.UI;
using DungeonEater.Shared;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.Inventory;
using DungeonEater.TranHuuHau.NPC;
using DungeonEater.TranHuuHau.Upgrade;

namespace DungeonEater.TranHuuHau.UI
{
    /// <summary>
    /// HUD màn hình Làng — đồng bộ hoàn toàn theo UIKit & Shared UI của Hiến (Restaurant_Hien):
    /// - Góc trên trái: HudStatusPanel (Thanh Máu, Thể lực, Vàng, Danh tiếng) dùng icon PNG thật.
    /// - Góc trên phải: Nút mở Hành trang [I], Tiệm Trưởng Làng + dòng nhắc phím.
    /// - Giữa dưới màn hình: HudQuickBarView (4 ô Quick Item).
    /// - Phía trên Quick Bar: Thanh gợi ý tương tác phím [E] khi lại gần NPC / Nhà Trưởng Làng.
    /// </summary>
    public class VillageHUD : MonoBehaviour
    {
        public static VillageHUD Instance { get; private set; }

        [Header("--- Kho Icon dùng chung 3 Scene ---")]
        [Tooltip("Kéo file SharedItemIconCatalog.asset vào đây (1 ô duy nhất)")]
        [SerializeField] private SharedItemIconCatalog iconCatalog;

        private RectTransform hudRoot;
        private HudStatusPanel statusPanel;
        private HudQuickBarView quickBarView;
        private RectTransform interactPromptBox;
        private Text interactPromptText;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildHUD();
        }

        private void OnDestroy()
        {
            if (VillageWallet.Instance != null)
            {
                VillageWallet.Instance.OnChanged -= UpdateWalletDisplay;
            }
            if (VillageInventory.Instance != null)
            {
                VillageInventory.Instance.OnInventoryChanged -= RefreshQuickBar;
            }
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (VillageWallet.Instance != null)
            {
                VillageWallet.Instance.OnChanged += UpdateWalletDisplay;
            }
            if (VillageInventory.Instance != null)
            {
                VillageInventory.Instance.OnInventoryChanged += RefreshQuickBar;
            }

            UpdateWalletDisplay();
            RefreshQuickBar();
        }

        private void BuildHUD()
        {
            var existingCanvas = GetComponentInParent<Canvas>();
            if (existingCanvas != null)
            {
                // Đảm bảo CanvasScaler đồng bộ 1920x1080 để các kích thước UIKit khớp 100%
                var scaler = existingCanvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                hudRoot = UIKit.Rect("VillageHUDRoot", transform);
                UIKit.Stretch(hudRoot, 0, 0, 0, 0);
            }
            else
            {
                hudRoot = UIKit.Canvas(transform, "Village_HUD_Canvas", 100);
            }

            // 1. Góc trên trái: HudStatusPanel dùng chung 3 scene (HP + TL + Vàng + Danh tiếng)
            Sprite gIcon = iconCatalog != null ? iconCatalog.goldIcon : null;
            Sprite rIcon = iconCatalog != null ? iconCatalog.reputationIcon : null;
            statusPanel = HudStatusPanel.Create(hudRoot, true, gIcon, rIcon);

            // Thẻ tên khu vực gọn đẹp ngay dưới StatusPanel
            var areaBanner = UIKit.Panel(hudRoot, "AreaBanner", UIKit.Wood);
            areaBanner.raycastTarget = false;
            UIKit.Place(areaBanner.rectTransform, new Vector2(0f, 1f),
                new Vector2(HudStatusPanel.Margin, -(statusPanel.Bottom + 10f)),
                new Vector2(HudStatusPanel.Width, 40f));
            var areaLabel = UIKit.Label(areaBanner.transform, "AreaLabel", "NGÔI LÀNG LONDO", 19, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(areaLabel.rectTransform, 10, 4, 10, 4);

            // 2. Góc trên phải: Nhắc phím tắt + 2 nút Hành trang / Tiệm Trưởng Làng
            var hint = UIKit.Label(hudRoot, "Hint",
                "<b>[WASD]</b> Di chuyển   <b>[E]</b> Tương tác   <b>[I]</b> Hòm đồ   <b>[U]</b> Nâng cấp   <b>[M]</b> Bản đồ   <b>[Esc]</b> Đóng",
                19, UIKit.Text, TextAnchor.UpperRight);
            UIKit.Place(hint.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(900f, 28f));

            var actionPanel = UIKit.Panel(hudRoot, "TopRightActions", UIKit.Wood);
            UIKit.Place(actionPanel.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -60f), new Vector2(612f, 64f));

            var invBtn = UIKit.Button(actionPanel.transform, "InventoryBtn", "HÀNH TRANG [I]", 18, UIKit.ButtonBrown, () =>
            {
                if (VillageInventoryUI.Instance != null) VillageInventoryUI.Instance.ToggleInventory();
            });
            UIKit.Place((RectTransform)invBtn.transform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(186f, 44f));

            var shopBtn = UIKit.Button(actionPanel.transform, "ShopBtn", "TIỆM TRƯỞNG LÀNG", 17, UIKit.ButtonGreen, () =>
            {
                if (VillageShopUI.Instance != null) VillageShopUI.Instance.OpenShop();
            });
            UIKit.Place((RectTransform)shopBtn.transform, new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(190f, 44f));

            var upgradeBtn = UIKit.Button(actionPanel.transform, "UpgradeBtn", "NÂNG CẤP [U]", 18, UIKit.ButtonBlue, () =>
            {
                if (UpgradeWorkshopUI.Instance != null) UpgradeWorkshopUI.Instance.Toggle();
            });
            UIKit.Place((RectTransform)upgradeBtn.transform, new Vector2(0f, 0.5f), new Vector2(210f, 0f), new Vector2(186f, 44f));

            // 3. Giữa dưới màn hình: Thanh Quick Bar 4 ô dùng chung HudQuickBarView
            quickBarView = HudQuickBarView.Create(hudRoot, VillageInventory.QuickSlotCount);

            // 4. Phía trên Quick Bar: Gợi ý tương tác phím [E]
            interactPromptBox = UIKit.Panel(hudRoot, "InteractPromptBox", UIKit.WoodDark).rectTransform;
            interactPromptBox.GetComponent<Image>().raycastTarget = false;
            UIKit.Place(interactPromptBox, new Vector2(0.5f, 0f),
                new Vector2(0f, HudQuickBarView.BottomMargin + HudQuickBarView.BarHeight + 14f),
                new Vector2(480f, 48f));

            interactPromptText = UIKit.Label(interactPromptBox, "PromptText", "[E] Nói chuyện", 21, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(interactPromptText.rectTransform, 14, 4, 14, 4);
            interactPromptBox.gameObject.SetActive(false);

            // 5. Góc trên phải, dưới 3 nút: Bản đồ nhỏ của làng ([M] để phóng to)
            VillageMinimap.Create(hudRoot);

            // 6. Xưởng nâng cấp Trang bị & Nội thất ([U]) — vẽ sau cùng để nằm trên mọi thành phần HUD
            UpgradeWorkshopUI.Create(hudRoot);
        }

        private void Update()
        {
            UpdateInteractionPrompt();
        }

        private void UpdateInteractionPrompt()
        {
            if (interactPromptBox == null) return;

            if ((VillageShopUI.Instance != null && VillageShopUI.Instance.IsOpen) ||
                (VillageDialogueUI.Instance != null && VillageDialogueUI.Instance.IsOpen) ||
                (VillageInventoryUI.Instance != null && VillageInventoryUI.Instance.IsOpen) ||
                (UpgradeWorkshopUI.Instance != null && UpgradeWorkshopUI.Instance.IsOpen))
            {
                interactPromptBox.gameObject.SetActive(false);
                return;
            }

            var elderTrigger = ElderHouseTrigger.FindInRange();
            if (elderTrigger != null && elderTrigger.IsPlayerInRange)
            {
                interactPromptText.text = $"<b>[E]</b> {elderTrigger.PromptText}";
                interactPromptBox.gameObject.SetActive(true);
                return;
            }

            var npcs = FindObjectsOfType<VillageNPC>();
            VillageNPC nearest = null;
            float minDist = float.MaxValue;
            var player = GameObject.FindGameObjectWithTag("Player");
            Vector3 pPos = player != null ? player.transform.position : Vector3.zero;

            for (int i = 0; i < npcs.Length; i++)
            {
                var npc = npcs[i];
                if (npc != null && npc.IsPlayerInRange)
                {
                    float d = Vector3.Distance(pPos, npc.transform.position);
                    if (d < minDist)
                    {
                        minDist = d;
                        nearest = npc;
                    }
                }
            }

            if (nearest != null)
            {
                interactPromptText.text = $"<b>[E]</b> Nói chuyện với {nearest.NpcName}";
                interactPromptBox.gameObject.SetActive(true);
            }
            else
            {
                interactPromptBox.gameObject.SetActive(false);
            }
        }

        private void UpdateWalletDisplay()
        {
            if (statusPanel == null || VillageWallet.Instance == null) return;
            statusPanel.SetWallet(VillageWallet.Instance.Gold, VillageWallet.Instance.Reputation);
        }

        public void RefreshQuickBar()
        {
            if (quickBarView == null || VillageInventory.Instance == null) return;

            var inv = VillageInventory.Instance;
            for (int q = 0; q < VillageInventory.QuickSlotCount; q++)
            {
                var slot = inv.GetQuickSlotItem(q);
                if (slot != null && !slot.IsEmpty)
                {
                    quickBarView.SetSlot(q, slot.item.icon, slot.count, slot.item.displayName);
                }
                else
                {
                    quickBarView.ClearSlot(q);
                }
            }
        }
    }
}
