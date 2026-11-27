using UnityEngine;
using DungeonEater.Tavern;
using NguyenVanHai.Dungeon;

namespace DungeonEater.Session
{
    /// <summary>
    /// Giường ngủ trong Nhà hàng (Restaurant_Hien) — thực hiện cơ chế Lưu game & Qua ngày mới
    /// theo đúng Dungeon Eater.md (Mục 3.1 & 3.4: chỉ lưu game khi ngủ, không có quicksave).
    /// </summary>
    public class BedSleepTrigger : MonoBehaviour
    {
        [Header("--- Tương tác ---")]
        [SerializeField] private float interactRadius = 1.6f;
        [SerializeField] private KeyCode interactKey = KeyCode.F;

        [Header("--- Điều kiện đi ngủ ---")]
        [Tooltip("Chỉ cho đi ngủ vào Giai đoạn 5 (Buổi Tối). Bỏ tick nếu muốn test ngủ bất kỳ lúc nào.")]
        [SerializeField] private bool onlyAllowAtNight = true;

        private Transform cachedPlayer;
        private bool isPlayerNearby = false;
        private float nextUseTime = -99f;

        private void Update()
        {
            if (Time.time < nextUseTime)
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
                TrySleep();
            }
        }

        private void TrySleep()
        {
            var session = GameSessionManager.Instance;
            if (session == null)
            {
                DungeonBannerToast.Show("Chưa có GameSessionManager (GameCore) trong scene để lưu game!", UIKit.Bad, 2.5f);
                return;
            }

            if (onlyAllowAtNight && session.Data.currentPhase != GameDayPhase.NightBreak)
            {
                DungeonBannerToast.Show("Chưa đến tối! Hãy hoàn thành ca phục vụ trước khi đi ngủ.", UIKit.Highlight, 2.6f);
                return;
            }

            nextUseTime = Time.time + 1.5f;
            session.SleepAndSaveGame();
        }

        private void OnGUI()
        {
            if (!isPlayerNearby || Camera.main == null) return;

            Vector3 screenPos = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.0f);
            if (screenPos.z <= 0f) return;

            string label = $"Nhấn [{interactKey}] Ngủ & Lưu Game";
            float width = Mathf.Max(210f, label.Length * 8.5f);
            GUI.backgroundColor = new Color(0.1f, 0.08f, 0.14f, 0.92f);
            GUI.contentColor = new Color(0.75f, 0.9f, 1f, 1f);
            GUI.Box(new Rect(screenPos.x - width * 0.5f, Screen.height - screenPos.y - 16f, width, 30f), label);
        }
    }
}

