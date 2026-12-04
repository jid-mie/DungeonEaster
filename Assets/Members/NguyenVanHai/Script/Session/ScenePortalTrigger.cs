using UnityEngine;
using UnityEngine.SceneManagement;
using DungeonEater.Core;
using DungeonEater.Tavern;
using NguyenVanHai.Dungeon;

namespace DungeonEater.Session
{
    /// <summary>
    /// Cổng / Cửa chuyển Scene gắn lên DungeonGate, cửa Restaurant hoặc cửa thoát đầu Dungeon.
    /// - Khi Player lại gần trong interactRadius và nhấn phím tương tác:
    ///   Kiểm tra điều kiện giai đoạn trong ngày (nếu bật) rồi chuyển Scene kèm hiệu ứng Fade và đặt đúng SpawnPoint.
    /// </summary>
    public class ScenePortalTrigger : MonoBehaviour
    {
        [Header("--- Đích chuyển Scene ---")]
        [Tooltip("Tên Scene đích (phải đã thêm vào File -> Build Settings). VD: Restaurant_Hien, Village_Hau, Dungeon")]
        [SerializeField] private string targetSceneName = "Village_Hau";
        [Tooltip("Mã SpawnPoint ở Scene đích (VD: FromRestaurant, FromVillage, FromDungeon, Floor1_Start)")]
        [SerializeField] private string targetSpawnId = "FromRestaurant";

        [Header("--- Tương tác ---")]
        [SerializeField] private float interactRadius = 1.8f;
        [SerializeField] private KeyCode interactKey = KeyCode.F;
        [SerializeField] private string promptText = "Chuyển khu vực";

        [Header("--- Luật Vòng lặp Ngày (Theo Dungeon Eater.md) ---")]
        [Tooltip("Bật cho DungeonGate: chỉ cho vào Dungeon ở Giai đoạn 1 (Buổi Sáng)")]
        [SerializeField] private bool restrictByPhase = false;
        [SerializeField] private GameDayPhase requiredPhase = GameDayPhase.MorningBreak;
        [SerializeField] private string blockedMessage = "Hôm nay đã đi hầm ngục rồi! Hãy về mở quán hoặc đi ngủ.";

        [Tooltip("Tự chuyển sang giai đoạn mới khi đi qua cổng này (VD: vào Dungeon -> DungeonRun, ra khỏi Dungeon -> AfternoonBreak)")]
        [SerializeField] private bool changePhaseOnEnter = false;
        [SerializeField] private GameDayPhase nextPhaseOnEnter = GameDayPhase.DungeonRun;
        [Tooltip("Chặn không cho ra khỏi Nhà hàng trong lúc quán đang mở cửa đón khách")]
        [SerializeField] private bool blockDuringRestaurantShift = true;

        private Transform cachedPlayer;
        private bool isPlayerNearby = false;
        private bool isTransitioning = false;
        private int selectedDungeonFloor;

        private bool IsDungeonEntrance => targetSceneName == "Dungeon";
        private int MaxDungeonFloor => Mathf.Clamp(GameSessionManager.Instance?.Data.unlockedFloor ?? 1, 1, 5);

        private void Update()
        {
            if (isTransitioning || Time.timeScale == 0f ||
                (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning)) return;

            if (cachedPlayer == null || !cachedPlayer.gameObject.activeInHierarchy)
            {
                cachedPlayer = FindPlayer();
                if (cachedPlayer == null) return;
            }

            float dist = Vector2.Distance(transform.position, cachedPlayer.position);
            isPlayerNearby = dist <= interactRadius;
            if (!isPlayerNearby) return;

            if (IsDungeonEntrance)
            {
                int maxFloor = MaxDungeonFloor;
                if (selectedDungeonFloor == 0) selectedDungeonFloor = maxFloor;
                if (Input.GetKeyDown(KeyCode.R)) selectedDungeonFloor = selectedDungeonFloor % maxFloor + 1;
            }

            if (Input.GetKeyDown(interactKey))
            {
                TryTriggerTransition();
            }
        }

        private void TryTriggerTransition()
        {
            if (string.IsNullOrEmpty(targetSceneName))
            {
                Debug.LogWarning($"[ScenePortalTrigger] '{name}' chưa điền Target Scene Name!");
                return;
            }

            var session = GameSessionManager.Instance;
            if (IsDungeonEntrance && session?.Data.ending == "destroyed")
            {
                DungeonBannerToast.Show("Hầm ngục đã sụp đổ cùng Gwyn.", UIKit.Highlight, 2.8f);
                return;
            }
            if (blockDuringRestaurantShift && TavernShift.Instance != null && TavernShift.Instance.IsRunning)
            {
                DungeonBannerToast.Show("Quán đang mở cửa đón khách! Hãy đóng cửa tại Quầy thanh toán trước khi ra ngoài.", UIKit.Bad, 2.8f);
                return;
            }

            if (restrictByPhase && session != null && session.Data.currentPhase != requiredPhase)
            {
                DungeonBannerToast.Show(blockedMessage, UIKit.Bad, 2.8f);
                return;
            }

            isTransitioning = true;
            isPlayerNearby = false;

            if (session != null)
            {
                GameDayPhase? next = changePhaseOnEnter ? nextPhaseOnEnter : (GameDayPhase?)null;
                string spawn = IsDungeonEntrance ? $"Floor{Mathf.Clamp(selectedDungeonFloor, 1, MaxDungeonFloor)}_Start" : targetSpawnId;
                session.TransitionToScene(targetSceneName, spawn, next);
            }
            else if (SceneTransitionManager.Instance != null)
            {
                SceneTransitionManager.Instance.LoadScene(targetSceneName);
            }
            else
            {
                SceneManager.LoadScene(targetSceneName);
            }
        }

        private static Transform FindPlayer()
        {
            var hunter = FindObjectOfType<HunterPlayer>();
            if (hunter != null) return hunter.transform;

            var chief = FindObjectOfType<ChiefPlayer>();
            if (chief != null) return chief.transform;

            var tagged = GameObject.FindGameObjectWithTag("Player");
            return tagged != null ? tagged.transform : null;
        }

        private void OnGUI()
        {
            if (!isPlayerNearby || isTransitioning || Time.timeScale == 0f || Camera.main == null) return;

            Vector3 screenPos = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.1f);
            if (screenPos.z <= 0f) return;

            string label = $"Nhấn [{interactKey}] {promptText}";
            if (IsDungeonEntrance && MaxDungeonFloor > 1)
                label = $"{label} · Tầng {selectedDungeonFloor}   [R] Đổi tầng";
            float width = Mathf.Max(190f, label.Length * 8.5f);
            GUI.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.92f);
            GUI.contentColor = new Color(1f, 0.88f, 0.42f, 1f);
            GUI.Box(new Rect(screenPos.x - width * 0.5f, Screen.height - screenPos.y - 16f, width, 30f), label);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.78f, 0.25f, 0.85f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}

