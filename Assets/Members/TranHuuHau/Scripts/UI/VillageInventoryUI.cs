using UnityEngine;
using UnityEngine.UI;
using DungeonEater.Shared;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.Inventory;

namespace DungeonEater.TranHuuHau.UI
{
    /// <summary>
    /// Giao diện Hòm đồ (phím [I]) trong Làng — dùng chung hoàn toàn HudInventoryWindow của Hiến:
    /// - 10 ô hành trang + 4 ô Quick Item + khung chi tiết + Vàng & Danh tiếng với icon PNG thật.
    /// - Click ô Túi để xem chi tiết; click ô Quick [1-4] khi đang chọn ô Túi để gán nhanh;
    ///   hoặc click trực tiếp ô Quick khi chưa chọn gì để tháo.
    /// </summary>
    public class VillageInventoryUI : MonoBehaviour
    {
        public static VillageInventoryUI Instance { get; private set; }

        [Header("--- Kho Icon dùng chung 3 Scene ---")]
        [Tooltip("Kéo file SharedItemIconCatalog.asset vào đây (1 ô duy nhất)")]
        [SerializeField] private SharedItemIconCatalog iconCatalog;

        private HudInventoryWindow windowView;
        private int selectedBagIndex = -1;

        public bool IsOpen => windowView != null && windowView.IsOpen;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildUI();
            CloseInventory();
        }

        private void OnDestroy()
        {
            if (VillageWallet.Instance != null)
            {
                VillageWallet.Instance.OnChanged -= RefreshUI;
            }
            if (VillageInventory.Instance != null)
            {
                VillageInventory.Instance.OnInventoryChanged -= RefreshUI;
            }
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (VillageWallet.Instance != null)
            {
                VillageWallet.Instance.OnChanged += RefreshUI;
            }
            if (VillageInventory.Instance != null)
            {
                VillageInventory.Instance.OnInventoryChanged += RefreshUI;
            }
            RefreshUI();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.I))
            {
                if (VillageShopUI.Instance != null && VillageShopUI.Instance.IsOpen) return;
                if (VillageDialogueUI.Instance != null && VillageDialogueUI.Instance.IsOpen) return;

                ToggleInventory();
            }
            else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                CloseInventory();
            }
        }

        private void BuildUI()
        {
            RectTransform root;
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
                root = UIKit.Rect("VillageInventoryRoot", transform);
                UIKit.Stretch(root, 0, 0, 0, 0);
            }
            else
            {
                root = UIKit.Canvas(transform, "Village_Inventory_Canvas", 110);
            }

            Sprite gIcon = iconCatalog != null ? iconCatalog.goldIcon : null;
            Sprite rIcon = iconCatalog != null ? iconCatalog.reputationIcon : null;

            windowView = HudInventoryWindow.Create(
                root,
                VillageInventory.DefaultSlotCount,
                VillageInventory.QuickSlotCount,
                "Bấm ô túi rồi bấm ô Quick để gán",
                true,
                gIcon,
                rIcon,
                OnSlotClicked,
                CloseInventory
            );
        }

        public void OpenInventory()
        {
            selectedBagIndex = -1;
            if (windowView != null)
            {
                windowView.Show();
                RefreshUI();
            }
        }

        public void CloseInventory()
        {
            selectedBagIndex = -1;
            if (windowView != null)
            {
                windowView.Hide();
            }
        }

        public void ToggleInventory()
        {
            if (IsOpen) CloseInventory();
            else OpenInventory();
        }

        private void OnSlotClicked(int index)
        {
            var inv = VillageInventory.Instance;
            if (inv == null) return;

            int bagCount = VillageInventory.DefaultSlotCount;

            if (index < bagCount)
            {
                // Click vào ô Túi đồ
                if (inv.Slots[index].IsEmpty)
                {
                    selectedBagIndex = -1;
                }
                else
                {
                    selectedBagIndex = (selectedBagIndex == index) ? -1 : index;
                }
            }
            else
            {
                // Click vào ô Quick Item [0..3]
                int quickIdx = index - bagCount;
                if (selectedBagIndex >= 0 && selectedBagIndex < bagCount && !inv.Slots[selectedBagIndex].IsEmpty)
                {
                    inv.SetQuickSlot(quickIdx, selectedBagIndex);
                    selectedBagIndex = -1;
                }
                else if (inv.QuickSlotIndices[quickIdx] != -1)
                {
                    inv.ClearQuickSlot(quickIdx);
                }
            }

            RefreshUI();
        }

        public void RefreshUI()
        {
            if (windowView == null) return;

            var wallet = VillageWallet.Instance;
            var inv = VillageInventory.Instance;

            if (wallet != null)
            {
                windowView.SetWallet(wallet.Gold, wallet.Reputation);
            }

            if (inv == null) return;

            int bagCount = VillageInventory.DefaultSlotCount;
            windowView.SetHeader("HÒM ĐỒ", $"Đã dùng {inv.GetUsedSlotCount()}/{bagCount} ô  ·  nguyên liệu tối đa {VillageInventory.MaxStackLimit} mỗi ô");

            for (int i = 0; i < bagCount; i++)
            {
                var slot = inv.Slots[i];
                if (slot.IsEmpty)
                    windowView.SetSlot(i, null, 0, null);
                else
                    windowView.SetSlot(i, slot.item.icon, slot.count, slot.item.displayName);

                windowView.SetSlotState(i, i == selectedBagIndex, UIKit.Highlight, false);
            }

            for (int q = 0; q < VillageInventory.QuickSlotCount; q++)
            {
                int slotIdx = bagCount + q;
                var qSlot = inv.GetQuickSlotItem(q);
                if (qSlot != null && !qSlot.IsEmpty)
                    windowView.SetSlot(slotIdx, qSlot.item.icon, qSlot.count, qSlot.item.displayName);
                else
                    windowView.SetSlot(slotIdx, null, 0, null);

                bool highlightQuick = selectedBagIndex >= 0;
                windowView.SetSlotState(slotIdx, highlightQuick, UIKit.Good, false);
            }

            if (selectedBagIndex >= 0 && selectedBagIndex < bagCount && !inv.Slots[selectedBagIndex].IsEmpty)
            {
                var slot = inv.Slots[selectedBagIndex];
                var it = slot.item;
                windowView.SetBanner(it.icon,
                    $"Đang chọn <b>{it.displayName}</b>\n<color=#{UIKit.Hex(UIKit.TextDim)}>Bấm vào 1 ô Quick Item [1-4] bên dưới để gán nhanh.</color>");
                windowView.SetInfo(
                    $"<b>{it.displayName}</b>  <color=#{UIKit.Hex(UIKit.Rep)}>[{it.category}]</color>  ·  <color=#{UIKit.Hex(UIKit.Gold)}>Bán: {it.sellPrice} Vàng</color>\n{it.description}");
                windowView.SetDiscardActions(true, () => DiscardSelected(inv, false), () => DiscardSelected(inv, true));
            }
            else
            {
                windowView.SetBanner(null,
                    "<b>Hành trang trong Làng</b>\n<color=#" + UIKit.Hex(UIKit.TextDim) + ">Bấm vào 1 ô túi để xem chi tiết hoặc gán xuống Quick Item. Bấm ô Quick để tháo.</color>");
                windowView.SetInfo(
                    "Ghé thăm Tiệm Trưởng Làng để mua thêm Bình máu, Lựu đạn hoặc bán lại nguyên liệu thu thập từ hầm ngục.");
                windowView.SetDiscardActions(false);
            }
        }

        private void DiscardSelected(VillageInventory inv, bool dropAll)
        {
            if (inv == null || selectedBagIndex < 0 || selectedBagIndex >= VillageInventory.DefaultSlotCount) return;
            var slot = inv.Slots[selectedBagIndex];
            if (slot == null || slot.IsEmpty) return;

            int amount = dropAll ? slot.count : 1;
            if (inv.RemoveItem(selectedBagIndex, amount))
            {
                if (inv.Slots[selectedBagIndex].IsEmpty) selectedBagIndex = -1;
                DungeonEater.Core.SoundManager.Instance?.PlayPickup();
                RefreshUI();
            }
        }
    }
}
