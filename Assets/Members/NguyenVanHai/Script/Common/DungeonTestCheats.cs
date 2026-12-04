using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using DungeonEater.Session;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.Inventory;
using NguyenVanHai.Dungeon;
using NguyenVanHai.UI;

namespace NguyenVanHai.Common
{
    /// <summary>
    /// Bộ Cheat hỗ trợ test nhanh (tự động khởi tạo, không cần gắn tay vào Scene):
    /// - Phím [F1]: Bật / Tắt chế độ One-Hit Kill (999,999 sát thương cho cả Kiếm & Cung, trong Dungeon).
    /// - Phím [F2]: Nhảy nhanh sang tầng Dungeon tiếp theo (1 -> 2 -> 3 -> 4 -> 5 -> 1, trong Dungeon).
    /// - Phím [F3]: Cộng +1,000 Vàng (hoạt động ở mọi scene: Quán ăn, Làng, Dungeon).
    /// - Phím [F4]: Cộng +1,000 Danh tiếng / Reputation (hoạt động ở mọi scene: Quán ăn, Làng, Dungeon).
    /// Đã tối ưu cache HunterPlayer và CameraBoundsFollow2D, không chạy FindObjectOfType mỗi frame.
    /// </summary>
    public class DungeonTestCheats : MonoBehaviour
    {
        private static DungeonTestCheats instance;

        private HunterPlayer cachedHunter;
        private CameraBoundsFollow2D cachedCamBounds;
        private float nextSearchTime = 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject("DungeonTestCheats");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DungeonTestCheats>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            cachedHunter = null;
            cachedCamBounds = null;
            nextSearchTime = 0f;
        }

        private void Update()
        {
            bool f1 = Input.GetKeyDown(KeyCode.F1);
            bool f2 = Input.GetKeyDown(KeyCode.F2);
            bool f3 = Input.GetKeyDown(KeyCode.F3);
            bool f4 = Input.GetKeyDown(KeyCode.F4);
            if (!f1 && !f2 && !f3 && !f4) return;
            if ((GameSettingsMenuUI.Instance != null && GameSettingsMenuUI.Instance.IsOpen) || DungeonNoteViewerUI.IsOpen) return;

            if (f3) AddCheatGold(1000);
            if (f4) AddCheatReputation(1000);

            if (!f1 && !f2) return;

            var hunter = GetCachedHunter();
            if (hunter == null || !hunter.isActiveAndEnabled) return;

            if (f1)
            {
                ToggleOneHitCheat();
            }

            if (f2)
            {
                JumpToNextDungeonFloor(hunter);
            }
        }

        private void AddCheatGold(int amount)
        {
            int newTotal = -1;
            if (VillageWallet.Instance != null)
            {
                VillageWallet.Instance.AddGold(amount);
                newTotal = VillageWallet.Instance.Gold;
            }
            else if (PlayerWallet.Instance != null)
            {
                PlayerWallet.Instance.AddGold(amount);
                newTotal = PlayerWallet.Instance.Gold;
            }
            else if (GameSessionManager.Instance != null && GameSessionManager.Instance.Data != null)
            {
                var session = GameSessionManager.Instance;
                newTotal = session.Data.gold + amount;
                session.SetWallet(newTotal, session.Data.reputation);
            }

            if (newTotal >= 0)
            {
                DungeonBannerToast.Show($"[CHEAT F3] +{amount} Vàng (Tổng: {newTotal:N0})!", new Color(1f, 0.85f, 0.25f, 1f), 2.5f);
            }
        }

        private void AddCheatReputation(int amount)
        {
            int newTotal = -1;
            if (VillageWallet.Instance != null)
            {
                VillageWallet.Instance.AddReputation(amount);
                newTotal = VillageWallet.Instance.Reputation;
            }
            else if (PlayerWallet.Instance != null)
            {
                PlayerWallet.Instance.AddReputation(amount);
                newTotal = PlayerWallet.Instance.Reputation;
            }
            else if (GameSessionManager.Instance != null && GameSessionManager.Instance.Data != null)
            {
                var session = GameSessionManager.Instance;
                newTotal = session.Data.reputation + amount;
                session.SetWallet(session.Data.gold, newTotal);
            }

            if (newTotal >= 0)
            {
                DungeonBannerToast.Show($"[CHEAT F4] +{amount} Danh tiếng (Tổng: {newTotal:N0})!", new Color(0.55f, 0.9f, 1f, 1f), 2.5f);
            }
        }

        private HunterPlayer GetCachedHunter()
        {
            if (cachedHunter != null && cachedHunter.isActiveAndEnabled) return cachedHunter;
            if (Time.unscaledTime < nextSearchTime) return null;

            nextSearchTime = Time.unscaledTime + 0.5f;
            cachedHunter = FindObjectOfType<HunterPlayer>();
            return cachedHunter;
        }

        private void ToggleOneHitCheat()
        {
            HunterPlayer.CheatOneHitKillEnabled = !HunterPlayer.CheatOneHitKillEnabled;
            if (HunterPlayer.CheatOneHitKillEnabled)
            {
                DungeonBannerToast.Show("[CHEAT F1] BẬT Sát thương 999,999 (1 phát chết luôn)!", new Color(1f, 0.35f, 0.35f, 1f), 2.8f);
            }
            else
            {
                DungeonBannerToast.Show("[CHEAT F1] TẮT One-Hit Kill (trở về sát thương gốc).", new Color(0.75f, 0.85f, 1f, 1f), 2.5f);
            }
        }

        private void JumpToNextDungeonFloor(HunterPlayer hunter)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();

            GameObject[] floors = new GameObject[5];
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                for (int f = 1; f <= 5; f++)
                {
                    if (string.Equals(roots[i].name, $"Dungeon{f}", StringComparison.OrdinalIgnoreCase))
                    {
                        floors[f - 1] = roots[i];
                    }
                }
            }

            int currentFloor = 1;
            for (int f = 1; f <= 5; f++)
            {
                if (floors[f - 1] != null && floors[f - 1].activeSelf)
                {
                    currentFloor = f;
                    break;
                }
            }

            int nextFloor = (currentFloor % 5) + 1;
            GameObject currentObj = floors[currentFloor - 1];
            GameObject nextObj = floors[nextFloor - 1];

            if (nextObj == null)
            {
                DungeonBannerToast.Show($"[CHEAT F2] Không tìm thấy tầng Dungeon{nextFloor} trong scene!", new Color(1f, 0.4f, 0.4f, 1f), 2.5f);
                return;
            }

            // 1. Bật tầng mới trước
            if (!nextObj.activeSelf) nextObj.SetActive(true);

            // 2. Tìm điểm Spawn tầng mới (ưu tiên Spawnpoint con của Dungeon{nextFloor})
            Transform spawnTr = FindFloorSpawnPoint(nextObj);
            Vector3 targetPos = spawnTr != null
                ? new Vector3(spawnTr.position.x, spawnTr.position.y, hunter.transform.position.z)
                : hunter.transform.position;

            var rb = hunter.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.position = new Vector2(targetPos.x, targetPos.y);
            }
            hunter.transform.position = targetPos;
            Physics2D.SyncTransforms();

            // 3. Chuyển giới hạn Camera sang đúng tầng mới
            if (cachedCamBounds == null) cachedCamBounds = FindObjectOfType<CameraBoundsFollow2D>();
            if (cachedCamBounds != null)
            {
                cachedCamBounds.SetActiveFloor(nextFloor);
            }

            // 4. Tắt tầng cũ
            if (currentObj != null && currentObj != nextObj && !hunter.transform.IsChildOf(currentObj.transform))
            {
                currentObj.SetActive(false);
            }

            DungeonBannerToast.FlashTeleport(new Color(0.45f, 0.9f, 1f, 0.8f), 0.3f);
            DungeonBannerToast.Show($"[CHEAT F2] Đã nhảy sang Tầng {nextFloor}!", new Color(1f, 0.9f, 0.4f, 1f), 2.5f);
        }

        private Transform FindFloorSpawnPoint(GameObject floorObj)
        {
            if (floorObj == null) return null;

            var spawnPoints = floorObj.GetComponentsInChildren<SceneSpawnPoint>(true);
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                return spawnPoints[0].transform;
            }

            var allTransforms = floorObj.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                if (allTransforms[i] != null && allTransforms[i].name.IndexOf("Spawnpoint", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return allTransforms[i];
                }
            }

            return floorObj.transform;
        }
    }
}
