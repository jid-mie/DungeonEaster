using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DungeonEater.Shared;

namespace DungeonEater.Tavern
{
    // Hỏi đáp: Sao dùng singleton Instance? — mỗi scene quán chỉ có 1 UI gốc; bếp, bàn, quầy thu ngân cần mở bảng/hiện toast
    // mà không phải kéo tham chiếu trong Inspector cho từng trạm.
    /// <summary>
    /// Gốc UI của quán: tự dựng Canvas, HUD, hòm đồ, bảng nấu ăn, thông báo và nhắc phím tương tác.
    /// Khi mở bảng (modal) thì khóa di chuyển của ChiefPlayer, đóng bằng Esc.
    /// Chỉ cần gắn component này vào scene Restaurant: Awake tự tạo các phần con (TavernHUD, InteractPrompt, QuickBar,
    /// InventoryPanel, CookingPanel, ToastView) rồi gọi Build(this) — mỗi phần giữ tham chiếu ngược về TavernUI để hỏi Player, icon, trạng thái modal.
    /// Script gameplay (CookingStation, TavernTable, TavernShift, CashRegisterTrigger...) chỉ gọi OpenCooking/OpenServe/ShowToast,
    /// không biết cấu trúc UI bên trong -> UI và logic quán tách rời nhau.
    /// </summary>
    public class TavernUI : MonoBehaviour
    {
        /// <summary>Singleton của scene quán: gán trong Awake, xoá trong OnDestroy để không giữ tham chiếu chết khi đổi scene.</summary>
        public static TavernUI Instance { get; private set; }

        // Màu chuẩn cho toast, để script gameplay ngoài thư mục UI không phụ thuộc trực tiếp vào UIKit.
        public static Color ColorInfo => UIKit.Text;
        public static Color ColorGood => UIKit.Good;
        public static Color ColorBad => UIKit.Bad;

        // Phím chỉnh được trong Inspector: I mở/đóng hòm đồ, Esc đóng mọi bảng đang mở.
        [SerializeField] private KeyCode inventoryKey = KeyCode.I;
        [SerializeField] private KeyCode closeKey = KeyCode.Escape;
        [Tooltip("Bán kính quét vật trước mặt, giống ChiefPlayer.interactionRadius")]
        [SerializeField] private float facingCheckRadius = 0.35f;
        [SerializeField] private Sprite goldIcon;
        [SerializeField] private Sprite reputationIcon;

        [Header("--- Kho Icon dùng chung 3 Scene ---")]
        [Tooltip("Kéo file SharedItemIconCatalog.asset vào đây (1 ô duy nhất). Ô nào để trống trong catalog sẽ giữ nguyên icon .asset cũ của Hiến.")]
        [SerializeField] private SharedItemIconCatalog iconCatalog;

        private RectTransform root;
        private TavernHUD hud;
        private InventoryPanel inventory;
        private CookingPanel cooking;
        private ToastView toast;
        private InteractPrompt prompt;
        private QuickBar quickBar;
        private ChiefPlayer player;
        private int interactableMask;

        public Sprite GoldIcon => goldIcon;
        public Sprite ReputationIcon => reputationIcon;
        /// <summary>Bảng nấu đang mở. Thêm cho TavernTutorial (Assets/Scripts/Tutorial): hướng dẫn chờ người chơi bấm F ở bếp rồi mới sang bước tiếp.</summary>
        public bool IsCookingOpen => cooking != null && cooking.IsOpen;
        /// <summary>Hòm đồ đang mở. Thêm cho TavernTutorial: hướng dẫn chờ người chơi bấm I mở hòm đồ.</summary>
        public bool IsInventoryOpen => inventory != null && inventory.IsOpen;
        /// <summary>Đang có bảng chặn gameplay (hòm đồ hoặc bếp). CashRegisterTrigger, GameSettingsMenuUI đọc cờ này để không mở chồng bảng.</summary>
        public bool IsModalOpen => (inventory != null && inventory.IsOpen) || (cooking != null && cooking.IsOpen);
        /// <summary>ChiefPlayer của quán: tìm 1 lần khi cần rồi cache lại.</summary>
        public ChiefPlayer Player
        {
            get
            {
                if (player == null) player = FindObjectOfType<ChiefPlayer>();
                return player;
            }
        }

        /// <summary>Dựng toàn bộ UI ngay trong Awake để script khác gọi Instance từ Start trở đi là đã có bảng sẵn
        /// (Kitchen, PlayerInventory có DefaultExecutionOrder(-100) nên đã sẵn sàng trước lúc này).</summary>
        private void Awake()
        {
            Instance = this;
            ApplyInspectorIconOverrides();
            // Chỉ quét layer "Interactable" (bàn, bếp, quầy...), bỏ qua tường và vật khác.
            interactableMask = LayerMask.GetMask("Interactable");
            BuildCanvas();
            EnsureEventSystem();

            // Thứ tự tạo = thứ tự vẽ (con sau đè con trước): HUD dưới cùng, bảng nấu đè hòm đồ, toast luôn trên cùng.
            hud = CreatePart<TavernHUD>("HUD");
            prompt = CreatePart<InteractPrompt>("InteractPrompt");
            quickBar = CreatePart<QuickBar>("QuickBar");
            inventory = CreatePart<InventoryPanel>("InventoryPanel");
            cooking = CreatePart<CookingPanel>("CookingPanel");
            toast = CreatePart<ToastView>("Toasts");

            // Tạo đủ các phần trước rồi mới Build để phần nào cần tham chiếu chéo qua owner cũng đã tồn tại.
            hud.Build(this);
            prompt.Build(this);
            quickBar.Build(this);
            inventory.Build(this);
            cooking.Build(this);
            toast.Build(this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Lấy icon vàng/danh tiếng và icon vật phẩm từ SharedItemIconCatalog (kho icon chung 3 scene); ô Inspector đã gán tay được ưu tiên.</summary>
        private void ApplyInspectorIconOverrides()
        {
            if (iconCatalog == null) return;
            if (goldIcon == null && iconCatalog.goldIcon != null) goldIcon = iconCatalog.goldIcon;
            if (reputationIcon == null && iconCatalog.reputationIcon != null) reputationIcon = iconCatalog.reputationIcon;
            iconCatalog.ForEachAssignedIcon(RestaurantDatabase.SetItemIconOverride);
        }

        /// <summary>Phím toàn cục của quán: Esc đóng bảng, I bật/tắt hòm đồ, phím số giao món ở ô quick item.</summary>
        private void Update()
        {
            // Esc xét trước; I bị khoá khi bảng nấu đang mở để không mở hòm đồ chồng lên bảng nấu / QTE.
            if (Input.GetKeyDown(closeKey) && IsModalOpen)
            {
                CloseAll();
            }
            else if (Input.GetKeyDown(inventoryKey) && !cooking.IsOpen)
            {
                if (inventory.IsOpen) inventory.Close();
                else inventory.Open();
            }

            // Không nhận phím số khi bảng nấu mở (tránh giao món giữa lúc đang canh QTE).
            if (cooking.IsOpen || PlayerInventory.Instance == null) return;
            // Hỗ trợ cả hàng số và numpad; KeyCode.Alpha1 + k dựa trên giá trị enum liên tiếp nên giới hạn tối đa 9 ô.
            for (int k = 0; k < PlayerInventory.Instance.QuickSlotCount && k < 9; k++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + k) || Input.GetKeyDown(KeyCode.Keypad1 + k))
                {
                    UseQuickSlot(k);
                }
            }
        }

        /// <summary>Phím 1-5: giao món ở ô quick item cho khách ở bàn trước mặt (hoặc bàn đang mở bảng phục vụ).</summary>
        private void UseQuickSlot(int k)
        {
            var inv = PlayerInventory.Instance;
            int index = inv.QuickSlotIndex(k);
            var slot = inv.Slots[index];
            quickBar.Flash(k);

            if (slot.IsEmpty)
            {
                ShowToast($"Ô quick item {k + 1} đang trống.", ColorInfo, 1.5f);
                return;
            }

            // Hòm đồ đang mở ở chế độ phục vụ -> giao cho khách đó; nếu không mở bảng nào thì tìm bàn ngay trước mặt người chơi.
            TavernCustomer customer = inventory.IsOpen ? inventory.ServeTarget : null;
            if (customer == null && !inventory.IsOpen)
            {
                var table = FindFacingInteractable(out _) as TavernTable;
                if (table != null) customer = table.Customer;
            }
            if (customer == null || customer.State != CustomerState.Waiting)
            {
                ShowToast($"Đứng trước bàn có khách đang chờ rồi bấm {k + 1} để giao {slot.item.displayName}.", ColorInfo, 2f);
                return;
            }

            var item = slot.item;
            // TavernCustomer.TryServe tự kiểm tra món, trừ hòm đồ, cộng vàng/danh tiếng; UI chỉ đọc kết quả để báo toast.
            var outcome = customer.TryServe(item, index);
            ReportServe(outcome, customer, item);
            if (outcome.result == ServeResult.Served && inventory.IsOpen) inventory.Close();
        }

        /// <summary>Thông báo kết quả giao món (dùng chung cho bấm ô trong hòm đồ và phím quick item).</summary>
        public void ReportServe(ServeOutcome outcome, TavernCustomer customer, ItemData item)
        {
            switch (outcome.result)
            {
                case ServeResult.Served:
                    string tip = outcome.tip > 0 ? $" (gồm {outcome.tip} tiền boa)" : "";
                    ShowToast($"Đã phục vụ {customer.Order.DisplayName} cho bàn {customer.Table.TableNumber}: +{outcome.gold + outcome.tip} vàng{tip}, +{outcome.reputation} danh tiếng.", ColorGood);
                    break;
                case ServeResult.WrongDish:
                    ShowToast($"Khách không gọi {item.displayName}! Khách muốn {customer.Order.DisplayName}.", ColorBad);
                    break;
                case ServeResult.DishNotInInventory:
                    ShowToast("Không còn món này trong hòm đồ.", ColorBad);
                    break;
            }
        }

        /// <summary>Vật tương tác ngay trước mặt ChiefPlayer (cùng vùng quét với ChiefPlayer.TryInteract).</summary>
        public IInteractable FindFacingInteractable(out Collider2D hit)
        {
            hit = null;
            if (Player == null) return null;
            // Cùng điểm quét + bán kính với ChiefPlayer nên nhắc [F] hiện đúng vật mà bấm F sẽ tương tác.
            hit = Physics2D.OverlapCircle(Player.GetInteractionCheckPosition(), facingCheckRadius, interactableMask);
            return hit != null ? hit.GetComponent<IInteractable>() : null;
        }

        /// <summary>Gọi từ CookingStation khi bấm F ở bếp. Đóng bảng khác trước để luôn chỉ có 1 bảng modal.</summary>
        public void OpenCooking()
        {
            CloseAll();
            cooking.Open();
        }

        /// <summary>Mở hòm đồ ở chế độ xem (không gắn khách).</summary>
        public void OpenInventory()
        {
            CloseAll();
            inventory.Open();
        }

        /// <summary>Gọi từ TavernTable khi bấm F ở bàn có khách đang chờ: mở hòm đồ ở chế độ phục vụ khách đó.</summary>
        public void OpenServe(TavernCustomer customer)
        {
            CloseAll();
            inventory.OpenForServing(customer);
        }

        /// <summary>Đóng mọi bảng modal (Esc, hoặc trước khi mở bảng khác).</summary>
        public void CloseAll()
        {
            if (inventory.IsOpen) inventory.Close();
            if (cooking.IsOpen) cooking.Close();
        }

        /// <summary>Cổng chung để mọi script hiện thông báo ngắn; null-check phòng khi gọi lúc UI chưa dựng xong.</summary>
        public void ShowToast(string message, Color color, float duration = 3f)
        {
            if (toast != null) toast.Show(message, color, duration);
        }

        /// <summary>Các panel gọi khi mở/đóng để khóa/mở di chuyển người chơi.</summary>
        public void NotifyModalChanged()
        {
            // Khoá di chuyển khi có bảng mở để WASD không làm nhân vật chạy sau lưng bảng.
            if (Player != null) Player.CanMove = !IsModalOpen;
        }

        /// <summary>Tạo 1 phần UI con phủ kín Canvas rồi gắn component T vào.</summary>
        private T CreatePart<T>(string partName) where T : Component
        {
            var rt = UIKit.Rect(partName, root);
            UIKit.Stretch(rt, 0, 0, 0, 0);
            return rt.gameObject.AddComponent<T>();
        }

        public RectTransform Root => root;

        private void BuildCanvas()
        {
            // sortingOrder 100: Canvas quán vẽ đè lên các Canvas có order thấp hơn.
            root = UIKit.Canvas(transform, "TavernCanvas", 100);
        }

        // Lưu ý: UIKit.Canvas đã gọi UIKit.EnsureEventSystem, hàm này chỉ là lớp bảo vệ trùng lặp (vô hại).
        private static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }
}
