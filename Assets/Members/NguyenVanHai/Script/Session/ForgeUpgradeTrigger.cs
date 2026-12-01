using UnityEngine;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.Upgrade;

namespace DungeonEater.Session
{
    /// <summary>
    /// Lò Rèn Nâng Cấp đặt trong Restaurant_Hien.unity:
    /// - Gắn lên GameObject Lò Rèn (có hoặc không có Collider2D đều hoạt động).
    /// - Khi ChiefPlayer lại gần và nhấn [F] (hoặc tương tác IInteractable):
    ///   Tự động khởi tạo (nếu chưa có) và mở giao diện UpgradeWorkshopUI (Xưởng Nâng Cấp).
    /// </summary>
    public class ForgeUpgradeTrigger : MonoBehaviour, IInteractable
    {
        [Header("--- Tương tác Lò Rèn ---")]
        [SerializeField] private float interactRadius = 1.8f;
        [SerializeField] private KeyCode interactKey = KeyCode.F;

        private Transform cachedPlayer;
        private bool isPlayerNearby = false;
        private int lastInteractFrame = -10;

        private void Update()
        {
            bool workshopOpen = UpgradeWorkshopUI.Instance != null && UpgradeWorkshopUI.Instance.IsOpen;
            if (workshopOpen || (TavernUI.Instance != null && TavernUI.Instance.IsModalOpen))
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
                OpenForgeUI();
            }
        }

        // Hỗ trợ hệ thống IInteractable của ChiefPlayer / InteractPrompt (Hiến)
        public void Interact(ChiefPlayer player)
        {
            OpenForgeUI();
        }

        public string GetInteractPrompt()
        {
            return "Mở Lò Rèn (Nâng Cấp)";
        }

        public void OpenForgeUI()
        {
            if (Time.frameCount == lastInteractFrame) return;
            lastInteractFrame = Time.frameCount;

            if (UpgradeWorkshopUI.Instance == null)
            {
                var canvasRoot = UIKit.Canvas(null, "Restaurant_UpgradeWorkshop_Canvas", 140);
                UpgradeWorkshopUI.Create(canvasRoot);
            }

            if (UpgradeWorkshopUI.Instance != null)
            {
                UpgradeWorkshopUI.Instance.Open();
            }
        }

        private void OnGUI()
        {
            if (!isPlayerNearby || Camera.main == null) return;
            if (UpgradeWorkshopUI.Instance != null && UpgradeWorkshopUI.Instance.IsOpen) return;
            if (TavernUI.Instance != null && TavernUI.Instance.IsModalOpen) return;

            Vector3 screenPos = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.0f);
            if (screenPos.z <= 0f) return;

            string label = $"Nhấn [{interactKey}] Mở Lò Rèn (Nâng Cấp)";
            float width = Mathf.Max(240f, label.Length * 8.5f);
            GUI.backgroundColor = new Color(0.14f, 0.08f, 0.04f, 0.92f);
            GUI.contentColor = new Color(1f, 0.85f, 0.35f, 1f);
            GUI.Box(new Rect(screenPos.x - width * 0.5f, Screen.height - screenPos.y - 16f, width, 30f), label);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.55f, 0.15f, 0.85f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}

