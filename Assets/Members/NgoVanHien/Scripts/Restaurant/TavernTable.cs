using System.Collections.Generic;
using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Bàn ăn: giữ chỗ cho 1 khách, hiển thị đĩa món lên mặt bàn khi phục vụ (README mục 5),
    /// và là điểm tương tác (phím F) để mở hòm đồ chọn món giao cho khách.
    /// Gắn lên GameObject bàn có Collider2D ở layer Interactable.
    /// Liên kết: TavernShift chỉ spawn khách khi có bàn IsFree; TavernCustomer gọi Reserve khi được tạo
    /// và Release khi bắt đầu ra về / bị hủy; tương tác F theo trạng thái khách sẽ mở TavernUI.OpenServe.
    /// </summary>
    // Hỏi đáp: Vì sao mỗi bàn chỉ giữ 1 khách (Customer) mà không dùng hàng đợi? → bàn là "tài nguyên" giới hạn số khách
    // cùng lúc; khách được Reserve ngay lúc spawn (trước khi đi tới) nên 2 khách không bao giờ tranh cùng một bàn.
    public class TavernTable : MonoBehaviour, IInteractable
    {
        [SerializeField] private int tableNumber = 1;
        [Tooltip("Chỗ khách đứng/ngồi chờ. Để trống sẽ tự đặt phía trên bàn.")]
        [SerializeField] private Transform seatPoint;
        [Tooltip("Vị trí đặt đĩa món trên mặt bàn. Để trống sẽ dùng tâm bàn.")]
        [SerializeField] private Transform dishPoint;
        [Tooltip("Các điểm khách đi qua từ lối đi chung tới chỗ ngồi (tránh đi xuyên bàn), theo thứ tự")]
        [SerializeField] private List<Transform> approachPath = new List<Transform>();
        [SerializeField] private float dishSize = 0.7f;

        private SpriteRenderer dishRenderer;
        private SpriteRenderer tableRenderer;

        public int TableNumber => tableNumber;
        /// <summary>Khách đang giữ bàn (null = bàn trống).</summary>
        public TavernCustomer Customer { get; private set; }
        public bool IsFree => Customer == null;

        /// <summary>Vị trí world khách đứng chờ: seatPoint nếu có, nếu không thì ngay trên mép trên collider của bàn.</summary>
        public Vector3 SeatPosition
        {
            get
            {
                if (seatPoint != null) return seatPoint.position;
                // Fallback để scene vẫn chạy khi quên gán seatPoint: tâm ngang bàn, cao hơn mép trên 0.1
                // (không có collider thì lấy vị trí bàn + 1 đơn vị lên trên)
                var col = GetComponent<Collider2D>();
                return col != null ? new Vector3(col.bounds.center.x, col.bounds.max.y + 0.1f, 0f) : transform.position + Vector3.up;
            }
        }

        /// <summary>Thứ tự vẽ của bàn, dùng để đặt đĩa món ngay trên mặt bàn.</summary>
        public SpriteRenderer TableRenderer => tableRenderer;

        private void Awake()
        {
            tableRenderer = GetComponent<SpriteRenderer>();
        }

        /// <summary>Thêm các điểm tiếp cận bàn (từ lối đi chung tới cạnh bàn) vào path.</summary>
        public void AppendApproachPath(List<Vector3> path)
        {
            foreach (var p in approachPath)
            {
                if (p != null) path.Add(p.position);
            }
        }

        /// <summary>Giữ bàn cho khách (gọi lúc khách vừa được tạo ở cửa, trước khi đi tới bàn).</summary>
        public void Reserve(TavernCustomer customer)
        {
            Customer = customer;
        }

        /// <summary>Trả bàn. Chỉ giải phóng nếu đúng khách đang giữ bàn.</summary>
        public void Release(TavernCustomer customer)
        {
            // So khớp khách: Release được gọi 2 lần (StartLeaving và OnDestroy của khách), kiểm tra này giúp gọi lặp
            // vẫn an toàn và không vô tình đá khách mới đã Reserve bàn sau đó
            if (Customer == customer) Customer = null;
        }

        /// <summary>Hiện đĩa món lên mặt bàn khi khách bắt đầu ăn (tạo SpriteRenderer lần đầu, các lần sau dùng lại).</summary>
        public void ShowDish(ItemData dish)
        {
            if (dish == null || dish.icon == null) return;
            if (dishRenderer == null)
            {
                var go = new GameObject("DishOnTable");
                go.transform.SetParent(transform, false);
                dishRenderer = go.AddComponent<SpriteRenderer>();
            }

            dishRenderer.transform.position = dishPoint != null ? dishPoint.position : transform.position;
            // bỏ scale của bàn (bàn trong map scale 4) để đĩa có kích thước world cố định
            Vector2 size = dish.icon.bounds.size;
            float worldScale = dishSize / Mathf.Max(0.01f, Mathf.Max(size.x, size.y));
            Vector3 parentScale = transform.lossyScale;
            dishRenderer.transform.localScale = new Vector3(worldScale / parentScale.x, worldScale / parentScale.y, 1f);

            dishRenderer.sprite = dish.icon;
            // Cùng sorting layer với bàn, order +1 -> đĩa luôn vẽ ngay trên mặt bàn
            if (tableRenderer != null)
            {
                dishRenderer.sortingLayerID = tableRenderer.sortingLayerID;
                dishRenderer.sortingOrder = tableRenderer.sortingOrder + 1;
            }
            dishRenderer.enabled = true;
        }

        /// <summary>Ẩn đĩa (khách ăn xong). Chỉ tắt renderer, không hủy, để lần phục vụ sau dùng lại.</summary>
        public void HideDish()
        {
            if (dishRenderer != null) dishRenderer.enabled = false;
        }

        private void LateUpdate()
        {
            // YSortOrder của bàn có thể cập nhật order mỗi frame -> giữ đĩa luôn trên mặt bàn
            if (dishRenderer != null && dishRenderer.enabled && tableRenderer != null)
            {
                dishRenderer.sortingOrder = tableRenderer.sortingOrder + 1;
            }
        }

        /// <summary>
        /// Người chơi bấm F vào bàn (hoặc vào khách, TavernCustomer chuyển tiếp sang đây).
        /// Chỉ mở bảng giao món khi khách đang Waiting; các trạng thái khác chỉ hiện thông báo.
        /// </summary>
        public void Interact(ChiefPlayer player)
        {
            var ui = TavernUI.Instance;
            if (ui == null || ui.IsModalOpen) return;

            if (Customer == null)
            {
                ui.ShowToast($"Bàn {tableNumber} đang trống.", TavernUI.ColorInfo);
                return;
            }

            switch (Customer.State)
            {
                case CustomerState.Waiting:
                    ui.OpenServe(Customer);
                    break;
                case CustomerState.Entering:
                    ui.ShowToast("Khách đang đi tới bàn, chờ khách ngồi đã.", TavernUI.ColorInfo);
                    break;
                case CustomerState.Eating:
                    ui.ShowToast($"Khách bàn {tableNumber} đang thưởng thức món ăn.", TavernUI.ColorInfo);
                    break;
                // Leaving không cần xử lý: khách đã Release bàn khi bắt đầu ra về nên Customer lúc đó là null
            }
        }

        /// <summary>Gợi ý trên HUD; khi khách đang chờ thì nhắc thêm phím số 1..N để giao nhanh từ ô hòm đồ.</summary>
        public string GetInteractPrompt()
        {
            if (Customer != null && Customer.State == CustomerState.Waiting) return $"Phục vụ món  ·  1-{RestaurantDatabase.Inventory.quickSlotCount} giao nhanh";
            return $"Bàn {tableNumber}";
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(SeatPosition, 0.2f);
            if (dishPoint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(dishPoint.position, Vector3.one * dishSize);
            }
        }
    }
}
