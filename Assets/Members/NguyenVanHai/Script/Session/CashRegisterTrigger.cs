using UnityEngine;
using DungeonEater.Tavern;
using NguyenVanHai.Dungeon;

namespace DungeonEater.Session
{
    /// <summary>
    /// Quầy thanh toán quản lý Mở cửa / Đóng cửa Nhà hàng (theo đúng Dungeon Eater.md Mục 3.1):
    /// - Gắn lên GameObject Quầy thanh toán trong Restaurant_Hien.unity.
    /// - Khi quán đang ĐÓNG: nhấn [F] để Mở cửa (bắt đầu ca phục vụ 10 phút / 20 khách -> Giai đoạn 4).
    /// - Khi quán đang MỞ: nhấn [F] để Đóng cửa sớm (kết thúc ca -> Giai đoạn 5 Buổi Tối để đi ngủ lưu game).
    /// </summary>
    public class CashRegisterTrigger : MonoBehaviour, IInteractable
    {
        [Header("--- Tương tác ---")]
        [SerializeField] private float interactRadius = 1.6f;
        [SerializeField] private KeyCode interactKey = KeyCode.F;

        [Header("--- Luật Vòng lặp Ngày (Dungeon Eater.md Mục 3.1) ---")]
        [Tooltip("Chỉ cho mở quán vào Giai đoạn 3 (Buổi Chiều sau khi đi Dungeon về). Bỏ tick nếu muốn test mở quán cả Buổi Sáng.")]
        [SerializeField] private bool requireAfternoonToOpen = true;
        [Tooltip("Cho phép bấm [F] lần nữa tại quầy để đóng cửa quán sớm khi đang mở")]
        [SerializeField] private bool allowCloseEarly = true;

        private Transform cachedPlayer;
        private bool isPlayerNearby = false;
        private int lastInteractFrame = -10;

        private void Update()
        {
            if (TavernUI.Instance != null && TavernUI.Instance.IsModalOpen)
            {
                isPlayerNearby = false;
                return;
            }

            if (cachedPlayer == null || !cachedPlayer.gameObject.activeInHierarchy)
            {
                var chief = FindObjectOfType<ChiefPlayer>();
                cachedPlayer = chief != null ? chief.transform : null;
                if (cachedPlayer == null) return;
            }

            isPlayerNearby = Vector2.Distance(transform.position, cachedPlayer.position) <= interactRadius;

            if (isPlayerNearby && Input.GetKeyDown(interactKey))
            {
                TriggerRegisterInteraction();
            }
        }

        // Hỗ trợ tương thích với hệ thống IInteractable của ChiefPlayer / InteractPrompt (Hiến)
        public void Interact(ChiefPlayer player)
        {
            TriggerRegisterInteraction();
        }

        public string GetInteractPrompt()
        {
            var shift = TavernShift.Instance;
            if (shift != null && shift.IsRunning)
            {
                return allowCloseEarly ? "Đóng cửa quán sớm" : "Quán đang mở cửa";
            }
            return "Mở cửa quán (Bắt đầu ca)";
        }

        private void TriggerRegisterInteraction()
        {
            // Chống gọi 2 lần trong cùng 1 frame nếu vừa kích hoạt qua ChiefPlayer.Interact vừa qua Update
            if (Time.frameCount == lastInteractFrame) return;
            lastInteractFrame = Time.frameCount;

            var shift = TavernShift.Instance;
            if (shift == null)
            {
                ShowFeedback("Không tìm thấy TavernShift trong scene!", UIKit.Bad);
                return;
            }

            // 1. Quán ĐANG MỞ -> Đóng cửa sớm
            if (shift.IsRunning)
            {
                if (!allowCloseEarly)
                {
                    ShowFeedback("Quán đang mở cửa! Hãy phục vụ hết khách hoặc chờ hết giờ.", UIKit.Highlight);
                    return;
                }

                shift.CloseShopEarly();
                return;
            }

            // 2. Quán ĐANG ĐÓNG -> Kiểm tra giai đoạn ngày rồi Mở cửa
            var session = GameSessionManager.Instance;
            if (session != null)
            {
                if (session.Data.currentPhase == GameDayPhase.NightBreak)
                {
                    ShowFeedback("Đã hết ca phục vụ hôm nay! Hãy lên giường ngủ để lưu game sang ngày mới.", UIKit.Highlight);
                    return;
                }

                if (requireAfternoonToOpen && session.Data.currentPhase == GameDayPhase.MorningBreak)
                {
                    ShowFeedback("Hãy ra Làng & vào Hầm Ngục kiếm nguyên liệu trước, buổi chiều về mở quán!", UIKit.Highlight);
                    return;
                }
            }

            // 3. Không còn món nào giao được (hết nguyên liệu + không có món nấu sẵn) -> cảnh báo, bấm lần nữa để vẫn mở
            //    (quán sẽ tự đóng ngay vì không đón được khách, chuyển sang Buổi Tối)
            if (!shift.HasServableMenu() && Time.unscaledTime - emptyStockWarnTime > EmptyStockConfirmWindow)
            {
                emptyStockWarnTime = Time.unscaledTime;
                ShowFeedback("Không đủ nguyên liệu nấu món nào! Hãy vào Hầm Ngục / Làng kiếm nguyên liệu. Bấm [F] lần nữa nếu vẫn muốn mở quán.", UIKit.Bad);
                return;
            }
            emptyStockWarnTime = -999f;

            shift.StartShift();
        }

        private const float EmptyStockConfirmWindow = 4f;
        private float emptyStockWarnTime = -999f;

        private static void ShowFeedback(string msg, Color color)
        {
            if (TavernUI.Instance != null)
                TavernUI.Instance.ShowToast(msg, color, 3.0f);
            else
                DungeonBannerToast.Show(msg, color, 3.0f);
        }

        private void OnGUI()
        {
            if (!isPlayerNearby || Camera.main == null) return;
            if (TavernUI.Instance != null && TavernUI.Instance.IsModalOpen) return;

            // Nếu object đang nằm trên layer Interactable thì InteractPrompt của Hiến đã tự hiện đẹp rồi -> khỏi vẽ đè
            if (gameObject.layer == LayerMask.NameToLayer("Interactable")) return;

            Vector3 screenPos = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.0f);
            if (screenPos.z <= 0f) return;

            string label = $"Nhấn [{interactKey}] {GetInteractPrompt()}";
            float width = Mathf.Max(220f, label.Length * 8.5f);
            GUI.backgroundColor = new Color(0.14f, 0.09f, 0.05f, 0.92f);
            GUI.contentColor = new Color(1f, 0.88f, 0.42f, 1f);
            GUI.Box(new Rect(screenPos.x - width * 0.5f, Screen.height - screenPos.y - 16f, width, 30f), label);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.85f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}

