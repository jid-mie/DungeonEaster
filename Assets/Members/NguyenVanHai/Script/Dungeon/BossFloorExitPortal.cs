using System.Collections.Generic;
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
        [Tooltip("Số tầng kế tiếp (2..5) để bật đúng giới hạn Camera của tầng đó. Để 0 sẽ tự đọc số từ Next Floor Name (vd: 'Tầng 2' -> 2).")]
        [Range(0, 5)]
        [SerializeField] private int nextFloorNumber = 0;

        [Header("--- Tự động Bật Tầng Mới / Tắt Tầng Cũ ---")]
        [Tooltip("Tự động SetActive(true) tầng kế tiếp và SetActive(false) tầng hiện tại khi qua cổng")]
        [SerializeField] private bool switchFloorObjectsOnTeleport = true;
        [Tooltip("Tùy chọn: Kéo root tầng hiện tại (VD: Dungeon1). Để trống sẽ tự lấy transform.root của cổng này.")]
        [SerializeField] private GameObject currentFloorObject;
        [Tooltip("Tùy chọn: Kéo root tầng kế tiếp (VD: Dungeon2). Để trống sẽ tự lấy nextFloorSpawnPoint.root.")]
        [SerializeField] private GameObject nextFloorObject;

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

        private bool isPortalUnlocked = false;
        private bool isPlayerNearby = false;
        private float nextPollTime = 0f;
        private float nextAllowedUseTime = -99f;

        public bool IsPortalUnlocked => isPortalUnlocked;

        private void Awake()
        {
            // Chống lỗi tự tắt chính mình nếu lỡ kéo chính GameObject Gate vào ô Portal Visual Object
            if (portalVisualObject == gameObject)
            {
                portalVisualObject = null;
            }

            if (portalVisualObject == null)
            {
                ownRenderers = GetComponentsInChildren<SpriteRenderer>(true);
                ownColliders = GetComponentsInChildren<Collider2D>(true);
            }
        }

        private void Start()
        {
            SetPortalVisible(false);

            int aliveCount = 0;
            for (int i = 0; i < bossesToDefeat.Count; i++)
            {
                var boss = bossesToDefeat[i];
                if (boss != null && boss.IsAlive)
                {
                    boss.OnDeath += HandleBossDeath;
                    aliveCount++;
                }
            }

            // Nếu người dùng không kéo Boss nào hoặc tất cả đã chết sẵn -> mở luôn tránh soft-lock
            if (bossesToDefeat.Count > 0 && aliveCount == 0)
            {
                UnlockPortal(false);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < bossesToDefeat.Count; i++)
            {
                if (bossesToDefeat[i] != null)
                {
                    bossesToDefeat[i].OnDeath -= HandleBossDeath;
                }
            }
        }

        private void Update()
        {
            // 1. Khi cổng chưa mở: kiểm tra dự phòng mỗi 0.3s phòng trường hợp Boss bị Destroy đột ngột
            if (!isPortalUnlocked)
            {
                if (bossesToDefeat.Count > 0 && Time.time >= nextPollTime)
                {
                    nextPollTime = Time.time + 0.3f;
                    CheckAllBossesDefeated();
                }
                return;
            }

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

            float dist = GetDistanceToPlayer(hunter.transform.position);
            isPlayerNearby = dist <= interactRadius;

            if (isPlayerNearby && Input.GetKeyDown(interactKey))
            {
                TeleportToNextFloor();
            }
        }

        private float GetDistanceToPlayer(Vector3 playerPos)
        {
            // Đo tới mép gần nhất của Collider trên Gate (nếu có) để Gate scale to (VD: 3x) không bị cản mất tầm tương tác
            if (ownColliders != null)
            {
                float minDist = float.MaxValue;
                for (int i = 0; i < ownColliders.Length; i++)
                {
                    var col = ownColliders[i];
                    if (col == null || !col.enabled) continue;
                    Vector2 closest = col.ClosestPoint(playerPos);
                    float d = Vector2.Distance(closest, playerPos);
                    if (d < minDist) minDist = d;
                }
                if (minDist < float.MaxValue) return minDist;
            }
            return Vector2.Distance(transform.position, playerPos);
        }

        private void HandleBossDeath(EnemyBase deadBoss)
        {
            if (deadBoss != null)
            {
                deadBoss.OnDeath -= HandleBossDeath;
            }
            CheckAllBossesDefeated();
        }

        private void CheckAllBossesDefeated()
        {
            if (isPortalUnlocked) return;

            for (int i = 0; i < bossesToDefeat.Count; i++)
            {
                var boss = bossesToDefeat[i];
                if (boss != null && boss.gameObject.activeInHierarchy && boss.IsAlive)
                {
                    return; // Vẫn còn ít nhất 1 Boss sống
                }
            }

            UnlockPortal(true);
        }

        private void UnlockPortal(bool showToast)
        {
            if (isPortalUnlocked) return;
            isPortalUnlocked = true;
            SetPortalVisible(true);

            // Đánh dấu đã vượt tầng hiện tại (VD: cổng sang Tầng 2 -> đã hạ Boss Tầng 1) để mở khóa nâng cấp & tiến trình chuẩn theo scene
            int nextFloor = ResolveNextFloorNumber();
            if (nextFloor >= 2 && nextFloor <= 5)
            {
                int clearedFloor = nextFloor - 1;
                DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.MarkFloorCleared(clearedFloor);
                if (DungeonEater.Session.GameSessionManager.Instance != null)
                {
                    var data = DungeonEater.Session.GameSessionManager.Instance.Data;
                    if (data.unlockedFloor < nextFloor) data.unlockedFloor = nextFloor;
                }
            }

            if (showToast)
            {
                DungeonBannerToast.Show(
                    $"Đã tiêu diệt Boss! Cổng tiến sang {nextFloorName} đã xuất hiện!",
                    new Color(0.45f, 1f, 0.7f, 1f),
                    3.5f
                );
            }
        }

        private void TeleportToNextFloor()
        {
            if (hunter == null) return;
            if (nextFloorSpawnPoint == null)
            {
                Debug.LogWarning($"[BossFloorExitPortal] '{name}' chưa gán Next Floor Spawn Point trong Inspector!");
                return;
            }

            nextAllowedUseTime = Time.time + teleportCooldown;
            isPlayerNearby = false;

            GameObject currentFloorRoot = currentFloorObject != null ? currentFloorObject : transform.root.gameObject;
            GameObject nextFloorRoot = nextFloorObject != null ? nextFloorObject : nextFloorSpawnPoint.root.gameObject;

            // 1. BẬT tầng kế tiếp TRƯỚC (VD: Dungeon2) để SpawnPoint, Tilemap, Quái và Controller tầng mới sẵn sàng
            if (switchFloorObjectsOnTeleport && nextFloorRoot != null && nextFloorRoot != currentFloorRoot)
            {
                if (!nextFloorRoot.activeSelf)
                {
                    nextFloorRoot.SetActive(true);
                }
            }

            // 2. Dịch chuyển HunterPlayer tới điểm Spawn của tầng kế tiếp
            Vector3 targetPos = new Vector3(
                nextFloorSpawnPoint.position.x,
                nextFloorSpawnPoint.position.y,
                hunter.transform.position.z
            );

            var rb = hunter.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.position = new Vector2(targetPos.x, targetPos.y);
            }

            hunter.PlayTeleportAnimation();
            hunter.transform.position = targetPos;
            Physics2D.SyncTransforms();

            // 3. Chuyển giới hạn Camera sang đúng tầng kế tiếp và snap ngay lập tức
            int resolvedFloor = ResolveNextFloorNumber();
            var camBounds = FindObjectOfType<NguyenVanHai.Common.CameraBoundsFollow2D>();
            if (camBounds != null && resolvedFloor >= 1 && resolvedFloor <= 5)
            {
                camBounds.SetActiveFloor(resolvedFloor);
            }

            // 4. Thông báo chuyển tầng
            DungeonBannerToast.FlashTeleport(new Color(0.45f, 0.9f, 1f, 0.8f), 0.35f);
            DungeonBannerToast.Show($"Đã tiến vào {nextFloorName}!", new Color(1f, 0.9f, 0.45f, 1f), 3.0f);

            // 5. TẮT tầng cũ (VD: Dungeon1) sau khi đã dịch chuyển xong (tránh tắt nhầm nếu Player là con của tầng cũ)
            if (switchFloorObjectsOnTeleport
                && currentFloorRoot != null
                && currentFloorRoot != nextFloorRoot
                && !hunter.transform.IsChildOf(currentFloorRoot.transform))
            {
                currentFloorRoot.SetActive(false);
            }
        }

        private int ResolveNextFloorNumber()
        {
            if (nextFloorNumber >= 1 && nextFloorNumber <= 5)
                return nextFloorNumber;

            if (!string.IsNullOrEmpty(nextFloorName))
            {
                for (int i = 0; i < nextFloorName.Length; i++)
                {
                    char c = nextFloorName[i];
                    if (c >= '1' && c <= '5')
                        return c - '0';
                }
            }

            return 0;
        }

        private void SetPortalVisible(bool visible)
        {
            if (portalVisualObject != null && portalVisualObject != gameObject)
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

            string label = $"Nhấn [F] Sang {nextFloorName}";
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

