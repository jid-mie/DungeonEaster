using System.Collections;
using System.Collections.Generic;
using DungeonEater.Session;
using UnityEngine;
using NguyenVanHai.Enemies;

namespace NguyenVanHai.Dungeon
{
    /// <summary>
    /// Cổng / Cửa chuyển tầng sau khi tiêu diệt Boss trong Dungeon:
    /// - Ban đầu ẩn hình ảnh cổng.
    /// - Khi toàn bộ Boss trong danh sách `bossesToDefeat` (1 Boss ở Tầng 1-3, 2 Boss ở Tầng 4) bị tiêu diệt:
    ///   Tự động hiện cổng và thông báo cho người chơi.
    /// - Khi người chơi lại gần cổng và nhấn phím [F]:
    ///   Dịch chuyển sang `nextFloorSpawnPoint` (điểm bắt đầu của tầng kế tiếp).
    /// </summary>
    public class BossFloorExitPortal : MonoBehaviour
    {
        [Header("--- Boss cần đánh bại để mở cổng ---")]
        [Tooltip("Tầng 1-3: kéo 1 Boss của tầng đó. Tầng 4: kéo cả Boss_SwordKnight và Boss_SpearKnight.")]
        [SerializeField] private List<EnemyBase> bossesToDefeat = new List<EnemyBase>();

        [Header("--- Đích đến (Tầng tiếp theo) ---")]
        [Tooltip("Kéo 1 Empty GameObject đánh dấu vị trí bắt đầu ở Tầng kế tiếp")]
        [SerializeField] private Transform nextFloorSpawnPoint;
        [SerializeField] private string nextFloorName = "Tầng 2";
        [SerializeField, Range(2, 5)] private int nextFloorNumber = 2;
        [SerializeField, Min(1)] private int requiredRestaurantLevel = 1;
        [SerializeField] private bool opensEnding;

        [Header("--- Hiển thị Cổng (Tùy chọn) ---")]
        [Tooltip("Nếu hình cánh cửa/cổng nằm ở GameObject con thì kéo vào đây. Nếu để trống sẽ tự ẩn/hiện SpriteRenderer trên chính object này.")]
        [SerializeField] private GameObject portalVisualObject;

        [Header("--- Tương tác ---")]
        [SerializeField] private float interactRadius = 1.6f;
        [SerializeField] private KeyCode interactKey = KeyCode.F;
        [SerializeField] private float teleportCooldown = 0.8f;

        private SpriteRenderer[] ownRenderers;
        private Collider2D[] ownColliders;
        private HunterPlayer hunter;
        private readonly HashSet<EnemyBase> remainingBosses = new HashSet<EnemyBase>();

        private bool isPortalUnlocked = false;
        private bool isPlayerNearby = false;
        private float nextAllowedUseTime = -99f;

        public bool IsPortalUnlocked => isPortalUnlocked;

        private void Awake()
        {
            if (portalVisualObject == null || portalVisualObject == gameObject)
            {
                portalVisualObject = null;
                ownRenderers = GetComponentsInChildren<SpriteRenderer>(true);
                ownColliders = GetComponentsInChildren<Collider2D>(true);
            }
        }

        private void Start()
        {
            SetPortalVisible(false);

            if (bossesToDefeat.Count == 0 || bossesToDefeat.Exists(boss => boss == null))
            {
                Debug.LogError($"[BossFloorExitPortal] '{name}' chưa được gán đầy đủ boss.");
                return;
            }

            foreach (var boss in bossesToDefeat)
            {
                // Máu bằng 0 trước khi Awake chạy chưa phải là trạng thái đã chết.
                if (!boss.IsDefeated && remainingBosses.Add(boss)) boss.OnDeath += HandleBossDeath;
            }

            if (remainingBosses.Count == 0) UnlockPortal(false);
        }

        private void OnDestroy()
        {
            foreach (var boss in remainingBosses)
                if (boss != null) boss.OnDeath -= HandleBossDeath;
        }

        private void Update()
        {
            if (Time.timeScale == 0f || !isPortalUnlocked) return;

            // 2. Khi cổng đã mở: kiểm tra Player lại gần nhấn [F]
            if (Time.time < nextAllowedUseTime)
            {
                isPlayerNearby = false;
                return;
            }

            if (hunter == null)
            {
                hunter = FindObjectOfType<HunterPlayer>();
                if (hunter == null) return;
            }

            float dist = Vector2.Distance(transform.position, hunter.transform.position);
            isPlayerNearby = dist <= interactRadius;

            if (isPlayerNearby && Input.GetKeyDown(interactKey))
            {
                TeleportToNextFloor();
            }
        }

        private void HandleBossDeath(EnemyBase deadBoss)
        {
            deadBoss.OnDeath -= HandleBossDeath;
            if (remainingBosses.Remove(deadBoss) && remainingBosses.Count == 0) UnlockPortal(true);
        }

        private void UnlockPortal(bool showToast)
        {
            if (isPortalUnlocked) return;
            isPortalUnlocked = true;
            SetPortalVisible(true);

            if (showToast)
            {
                DungeonBannerToast.Show(
                    opensEnding
                        ? "Đã hạ Gwyn! Hãy nhặt chiến lợi phẩm trước khi tới cổng để chọn kết cục."
                        : $"Đã tiêu diệt Boss! Cổng tiến sang {nextFloorName} đã xuất hiện!",
                    new Color(0.45f, 1f, 0.7f, 1f),
                    3.5f
                );
            }
        }

        private void TeleportToNextFloor()
        {
            if (!isPortalUnlocked || hunter == null || hunter.CurrentHealth <= 0f) return;
            if (opensEnding)
            {
                DungeonGameManager.Instance?.EndScreens?.ShowVictoryScreen();
                return;
            }
            if (nextFloorSpawnPoint == null)
            {
                Debug.LogWarning($"[BossFloorExitPortal] '{name}' chưa gán Next Floor Spawn Point trong Inspector!");
                return;
            }

            var session = GameSessionManager.Instance;
            if (session != null && session.Data.restaurantLevel < requiredRestaurantLevel)
            {
                DungeonBannerToast.Show($"Cần nhà hàng cấp {requiredRestaurantLevel} để tiến sang {nextFloorName}.",
                    new Color(1f, 0.75f, 0.35f), 3f);
                return;
            }

            var dungeon = DungeonGameManager.Instance;
            if (dungeon == null || !dungeon.CanActivateFloor(nextFloorNumber))
            {
                Debug.LogError($"[BossFloorExitPortal] Không tìm thấy cấu hình cho {nextFloorName}.");
                return;
            }
            nextAllowedUseTime = Time.time + teleportCooldown;
            isPlayerNearby = false;

            Vector3 targetPos = new Vector3(
                nextFloorSpawnPoint.position.x,
                nextFloorSpawnPoint.position.y,
                hunter.transform.position.z
            );

            // The old floor root disables this portal, so the Hunter owns the coroutine.
            hunter.StartCoroutine(TeleportRoutine(targetPos, dungeon, session));
        }

        private IEnumerator TeleportRoutine(Vector3 targetPos, DungeonGameManager dungeon, GameSessionManager session)
        {
            yield return hunter.TeleportTo(targetPos, () =>
            {
                dungeon.ActivateFloor(nextFloorNumber);
                session?.UnlockDungeonFloor(nextFloorNumber);
            });
            if (hunter == null || hunter.CurrentHealth <= 0f) yield break;
            DungeonBannerToast.FlashTeleport(new Color(0.45f, 0.9f, 1f, 0.35f), 0.12f);
            DungeonBannerToast.Show($"Đã tiến vào {nextFloorName}!", new Color(1f, 0.9f, 0.45f, 1f), 3.0f);
        }

        private void SetPortalVisible(bool visible)
        {
            if (portalVisualObject != null)
            {
                portalVisualObject.SetActive(visible);
                return;
            }

            if (ownRenderers != null)
            {
                for (int i = 0; i < ownRenderers.Length; i++)
                {
                    if (ownRenderers[i] != null) ownRenderers[i].enabled = visible;
                }
            }

            if (ownColliders != null)
            {
                for (int i = 0; i < ownColliders.Length; i++)
                {
                    if (ownColliders[i] != null) ownColliders[i].enabled = visible;
                }
            }
        }

        private void OnGUI()
        {
            if (!isPortalUnlocked || !isPlayerNearby || Camera.main == null) return;

            Vector3 screenPos = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.0f);
            if (screenPos.z <= 0f) return;

            string label = opensEnding ? "[F] Chọn kết cục" : $"[F] Sang {nextFloorName}";
            if (!opensEnding && GameSessionManager.Instance?.Data.restaurantLevel < requiredRestaurantLevel)
                label = $"{label} · Cần nhà hàng cấp {requiredRestaurantLevel}";
            float width = Mathf.Max(190f, label.Length * 8.5f);
            GUI.backgroundColor = new Color(0.06f, 0.14f, 0.12f, 0.92f);
            GUI.contentColor = new Color(0.45f, 1f, 0.72f, 1f);
            GUI.Box(new Rect(screenPos.x - width * 0.5f, Screen.height - screenPos.y - 16f, width, 30f), label);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = isPortalUnlocked ? Color.green : new Color(0.3f, 0.9f, 1f, 0.85f);
            Gizmos.DrawWireSphere(transform.position, 0.55f);

            if (nextFloorSpawnPoint != null)
            {
                Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.7f);
                Gizmos.DrawLine(transform.position, nextFloorSpawnPoint.position);
                Gizmos.DrawWireSphere(nextFloorSpawnPoint.position, 0.45f);
            }
        }
    }
}

