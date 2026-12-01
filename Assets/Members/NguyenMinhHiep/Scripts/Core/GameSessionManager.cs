using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DungeonEater.Core;
using DungeonEater.Shared;
using DungeonEater.Tavern;
using NguyenVanHai.Dungeon;

namespace DungeonEater.Session
{
    /// <summary>
    /// 5 giai đoạn trong 1 ngày theo đúng đặc tả Dungeon Eater.md (Mục 3.1):
    /// 1. MorningBreak    : Sáng — Tỉnh dậy ở Quán, đi quanh Làng mua đồ / nâng cấp.
    /// 2. DungeonRun      : Vào Hầm Ngục chiến đấu săn nguyên liệu.
    /// 3. AfternoonBreak  : Chiều — Trở về Làng sau khi ra/chết ở Dungeon.
    /// 4. RestaurantShift : Mở Quán nấu ăn & phục vụ khách (10 phút / 20 khách).
    /// 5. NightBreak      : Tối — Mua sắm / Nâng cấp rồi ngủ tại Giường để LƯU GAME -> Ngày mới.
    /// </summary>
    public enum GameDayPhase
    {
        MorningBreak = 1,
        DungeonRun = 2,
        AfternoonBreak = 3,
        RestaurantShift = 4,
        NightBreak = 5
    }

    [Serializable]
    public class SessionItemSlot
    {
        public string itemId = "";
        public string displayName = "";
        public int count = 0;
        /// <summary>Chất lượng món ăn (DishQuality: 0 Tệ, 1 Tốt, 2 Hoàn hảo) khi đồ là món đã nấu ở quán.</summary>
        public int quality = 1;

        public bool IsEmpty => string.IsNullOrEmpty(itemId) || count <= 0;

        public void Clear()
        {
            itemId = "";
            displayName = "";
            count = 0;
            quality = 1;
        }
    }

    [Serializable]
    public class SessionSaveData
    {
        public int currentDay = 1;
        public GameDayPhase currentPhase = GameDayPhase.MorningBreak;
        public int gold = 0;
        public int reputation = 0;
        public int unlockedFloor = 1;
        public int bagSlotCapacity = 10;

        // Máu xuyên suốt các scene (chỉ hồi đầy 100% khi ngủ dậy tại Giường; chết ở Dungeon dậy còn 20 HP)
        public float currentHealth = 100f;
        public float maxHealth = 100f;

        public List<SessionItemSlot> bagSlots = new List<SessionItemSlot>();
        public List<SessionItemSlot> quickSlots = new List<SessionItemSlot>();

        // Hệ thống nâng cấp (Dungeon Eater.md mục 7.5 & 7.6) — đọc/ghi qua TranHuuHau.Upgrade.UpgradeSystem
        public int swordLevel = 1;
        public int bowLevel = 1;
        public int tableLevel = 1;
        public int ovenLevel = 1;
        public int cashierLevel = 1;
        public int spaceLevel = 1;
        public List<int> defeatedBossFloors = new List<int>();

        // Tiến trình công thức & rương công thức cố định trong Dungeon
        public List<string> unlockedRecipeIds = new List<string>();
        public List<string> openedChestIds = new List<string>();

        // Cutscene mở đầu (TranHuuHau.Prologue.PrologueDirector). Mặc định true để save cũ không phải xem lại.
        public bool prologueCompleted = true;
        public int prologueStage = 0;

        // Hệ thống nhiều file save (3 Slot) & Kết thúc Boss cuối Gwyn
        public int slotIndex = 1;
        public string savedTimestamp = "";
        public long savedUnixSeconds = 0;
        public bool isGameEnded = false;
        public string endingTitle = "";
        public int gwynSealedCount = 0;
        /// <summary>Đã xong hướng dẫn nấu ăn &amp; phục vụ ở quán (ngày đầu tiên).</summary>
        public bool tavernTutorialDone = false;
        /// <summary>Đã tặng gói nguyên liệu cho ngày hướng dẫn (chỉ tặng 1 lần).</summary>
        public bool tavernTutorialItemsGiven = false;
    }

    public class SaveSlotSummary
    {
        public int slotIndex;
        public bool exists;
        public bool isGameEnded;
        public string endingTitle;
        public int currentDay;
        public int gold;
        public int reputation;
        public int unlockedFloor;
        public int gwynSealedCount;
        public string savedTimestamp;
        public long savedUnixSeconds;
    }

    /// <summary>
    /// Bộ quản lý phiên chơi trung tâm xuyên suốt 3 Scene (Restaurant_Hien / Village_Hau / Dungeon).
    /// - Gắn lên GameObject GameCore (DontDestroyOnLoad).
    /// - Lưu toàn bộ dữ liệu chơi chung trong RAM khi chuyển cảnh và ghi ra file JSON khi ngủ tại Giường.
    /// - Tự đặt nhân vật vào đúng SceneSpawnPoint khi sang cảnh mới.
    /// - Hiển thị thẻ nhỏ "NGÀY X · BUỔI ..." đồng bộ phong cách UIKit của Hiến.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameSessionManager : MonoBehaviour
    {
        public static GameSessionManager Instance { get; private set; }

        [Header("--- Kho Icon dùng chung 3 Scene ---")]
        [SerializeField] private SharedItemIconCatalog iconCatalog;

        [Header("--- Cấu hình mặc định khi chơi mới (New Game trắng tinh) ---")]
        [SerializeField] private int startingGold = 0;
        [SerializeField] private int startingReputation = 0;
        [SerializeField] private bool autoLoadSaveOnStart = true;

        [Header("--- Hiển thị thẻ Ngày / Buổi trên HUD ---")]
        [SerializeField] private bool showDayPhaseBadge = true;

        public const int MaxSaveSlots = 3;

        public SessionSaveData Data { get; private set; } = new SessionSaveData();
        public SharedItemIconCatalog IconCatalog => iconCatalog;
        public string PendingSpawnPointId { get; private set; } = "";
        public bool HasInitializedInventory { get; private set; } = false;
        public int ActiveSlotIndex { get; private set; } = 1;

        public event Action OnSessionChanged;

        private GameObject dayBadgePanel;
        private Text dayBadgeText;

        private static string LegacySaveFilePath => Path.Combine(Application.persistentDataPath, "dungeon_eater_save.json");
        public static string GetSlotFilePath(int slotIndex) =>
            Path.Combine(Application.persistentDataPath, $"dungeon_eater_slot_{Mathf.Clamp(slotIndex, 1, MaxSaveSlots)}.json");
        private string ActiveSaveFilePath => GetSlotFilePath(ActiveSlotIndex);

        public static bool HasAnyPlayableSave => GetLatestPlayableSlot() > 0;
        public static bool HasAnySaveFile
        {
            get
            {
                MigrateLegacySaveIfNeeded();
                for (int i = 1; i <= MaxSaveSlots; i++)
                {
                    if (File.Exists(GetSlotFilePath(i))) return true;
                }
                return false;
            }
        }
        public static bool HasSaveFile => HasAnyPlayableSave;

        // Các ID nguyên liệu có thể bị mất 50% khi chết trong Dungeon (không trừ Bình máu / Lựu đạn)
        private static readonly HashSet<string> ConsumableIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "health_potion", "grenade_explo", "grenade_ice", "grenade_poison"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void HookBossRecipeDrops()
        {
            NguyenVanHai.Enemies.BossGiantSnakeAI.OnBossDefeated += () => UnlockBossRecipeFromJson("boss_giant_snake");
            NguyenVanHai.Enemies.BossKingBoarAI.OnBossDefeated += () => UnlockBossRecipeFromJson("boss_king_boar");
            NguyenVanHai.Enemies.BossStoneGolemAI.OnBossDefeated += () => UnlockBossRecipeFromJson("boss_stone_golem");
            NguyenVanHai.Enemies.BossSwordKnightAI.OnDualBossDefeated += () => UnlockBossRecipeFromJson("boss_sword_knight");
            NguyenVanHai.Enemies.BossGwynAI.OnBossDefeated += () => UnlockBossRecipeFromJson("boss_gwyn");
        }

        private static void UnlockBossRecipeFromJson(string bossId)
        {
            if (Instance == null) return;
            var cfg = NguyenVanHai.Data.DungeonCombatDatabase.GetBoss(bossId);
            if (cfg != null && !string.IsNullOrEmpty(cfg.dropRecipeId))
            {
                Instance.UnlockRecipe(cfg.dropRecipeId, cfg.dropRecipeName);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);

            MigrateLegacySaveIfNeeded();

            int latestSlot = GetLatestPlayableSlot();
            if (autoLoadSaveOnStart && latestSlot > 0)
            {
                LoadFromSlot(latestSlot);
            }
            else
            {
                InitializeNewSessionData(1);
            }

            if (showDayPhaseBadge)
            {
                BuildDayPhaseBadgeUI();
                RefreshDayPhaseBadge();
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (Instance == this) Instance = null;
        }

        private void InitializeNewSessionData(int slotIndex = 1)
        {
            ActiveSlotIndex = Mathf.Clamp(slotIndex, 1, MaxSaveSlots);
            var playerCfg = NguyenVanHai.Data.DungeonCombatDatabase.GetPlayerConfig();
            float maxHp = playerCfg != null && playerCfg.maxHealth > 0f ? playerCfg.maxHealth : 100f;

            Data = new SessionSaveData
            {
                slotIndex = ActiveSlotIndex,
                currentDay = 1,
                currentPhase = GameDayPhase.MorningBreak,
                gold = startingGold,
                reputation = startingReputation,
                unlockedFloor = 1,
                bagSlotCapacity = 10,
                currentHealth = maxHp,
                maxHealth = maxHp,
                isGameEnded = false,
                endingTitle = "",
                gwynSealedCount = 0
            };
            EnsureSlotArrays();
            // New Game trắng tinh: không có bất kỳ vật phẩm init nào
            HasInitializedInventory = true;
            SyncHealthToSharedHud();
        }

        private void EnsureSlotArrays()
        {
            if (Data.bagSlots == null) Data.bagSlots = new List<SessionItemSlot>();
            while (Data.bagSlots.Count < Mathf.Max(10, Data.bagSlotCapacity))
            {
                Data.bagSlots.Add(new SessionItemSlot());
            }

            if (Data.quickSlots == null) Data.quickSlots = new List<SessionItemSlot>();
            while (Data.quickSlots.Count < 4)
            {
                Data.quickSlots.Add(new SessionItemSlot());
            }

            if (Data.defeatedBossFloors == null) Data.defeatedBossFloors = new List<int>();
            if (Data.unlockedRecipeIds == null) Data.unlockedRecipeIds = new List<string>();
            if (Data.openedChestIds == null) Data.openedChestIds = new List<string>();
            if (Data.maxHealth <= 0f) Data.maxHealth = 100f;
            if (Data.currentHealth <= 0f) Data.currentHealth = 20f;
        }

        // ========================== CHUYỂN SCENE & ĐỊNH VỊ SPAWN ==========================

        /// <returns>false nếu không chuyển được (đang có 1 lần chuyển cảnh khác) - khi đó không đổi buổi / điểm spawn.</returns>
        public bool TransitionToScene(string sceneName, string targetSpawnId = "", GameDayPhase? nextPhase = null)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning) return false;

            PendingSpawnPointId = targetSpawnId ?? "";
            if (nextPhase.HasValue)
            {
                SetPhase(nextPhase.Value);
            }

            Time.timeScale = 1f;

            if (SceneTransitionManager.Instance != null)
            {
                SceneTransitionManager.Instance.LoadScene(sceneName);
            }
            else
            {
                SceneManager.LoadScene(sceneName);
            }
            return true;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshDayPhaseBadge();
            if (!string.IsNullOrEmpty(PendingSpawnPointId))
            {
                StartCoroutine(PlacePlayerAtSpawnNextFrame(PendingSpawnPointId));
                PendingSpawnPointId = "";
            }
        }

        private IEnumerator PlacePlayerAtSpawnNextFrame(string spawnId)
        {
            yield return null; // Chờ 1 frame để mọi Awake/Start trong scene mới hoàn tất

            var points = FindObjectsOfType<SceneSpawnPoint>();
            SceneSpawnPoint matched = null;
            for (int i = 0; i < points.Length; i++)
            {
                if (points[i] != null && string.Equals(points[i].SpawnId, spawnId, StringComparison.OrdinalIgnoreCase))
                {
                    matched = points[i];
                    break;
                }
            }

            if (matched == null) yield break;

            Transform playerTr = FindActivePlayerTransform();
            if (playerTr == null) yield break;

            Vector3 target = new Vector3(matched.transform.position.x, matched.transform.position.y, playerTr.position.z);
            var rb = playerTr.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.position = new Vector2(target.x, target.y);
            }
            playerTr.position = target;
            Physics2D.SyncTransforms();
        }

        private static Transform FindActivePlayerTransform()
        {
            var hunter = FindObjectOfType<HunterPlayer>();
            if (hunter != null) return hunter.transform;

            var chief = FindObjectOfType<ChiefPlayer>();
            if (chief != null) return chief.transform;

            var tagged = GameObject.FindGameObjectWithTag("Player");
            return tagged != null ? tagged.transform : null;
        }

        // ========================== VÒNG LẶP NGÀY & LƯU GAME ==========================

        public void SetPhase(GameDayPhase newPhase)
        {
            if (Data.currentPhase == newPhase) return;
            Data.currentPhase = newPhase;
            RefreshDayPhaseBadge();
            OnSessionChanged?.Invoke();
        }

        /// <summary>
        /// Chết trong Dungeon theo GDD Mục 3.2.1:
        /// - Mất 50% nguyên liệu trong Balo, giữ nguyên Vàng & Danh tiếng.
        /// - Chuyển sang Giai đoạn 3 (Buổi Chiều) và đưa về cửa DungeonGate ở Làng.
        /// </summary>
        public void HandleDungeonDeath(string villageSceneName = "Village_Hau", string spawnId = "FromDungeon")
        {
            // Phạt chết: trừ 50% nguyên liệu ở cả Balo lẫn Quick Slot (xem ApplyDeathPenalty)
            int lostTotal = ApplyDeathPenalty();

            // Chết trong Dungeon: tỉnh dậy ở Làng buổi chiều với đúng 20 HP (chỉ ngủ dậy mới hồi đầy 100%)
            Data.currentHealth = Mathf.Min(20f, Data.maxHealth);
            SyncHealthToSharedHud();
            OnSessionChanged?.Invoke();
            DungeonBannerToast.Show(
                lostTotal > 0
                    ? $"Bạn đã gục ngã! Mất {lostTotal} nguyên liệu, tỉnh dậy trước cổng Dungeon (20 HP)..."
                    : "Bạn đã gục ngã! Tỉnh dậy trước cổng Dungeon vào buổi chiều (20 HP)...",
                UIKit.Bad, 3.2f);

            TransitionToScene(villageSceneName, spawnId, GameDayPhase.AfternoonBreak);
        }

        /// <summary>
        /// Trừ 50% mỗi ô nguyên liệu (cả Balo lẫn Quick Slot, trừ bình máu / lựu đạn). Trả về tổng số đã mất.
        /// Trước đây chỉ trừ Balo nên để nguyên liệu ở Quick Slot là né được hình phạt.
        /// </summary>
        public int ApplyDeathPenalty()
        {
            EnsureSlotArrays();
            int lostTotal = 0;
            foreach (var list in new[] { Data.bagSlots, Data.quickSlots })
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var slot = list[i];
                    if (slot == null || slot.IsEmpty) continue;
                    if (ConsumableIds.Contains(slot.itemId)) continue;

                    int lose = Mathf.CeilToInt(slot.count * 0.5f);
                    slot.count -= lose;
                    lostTotal += lose;
                    if (slot.count <= 0) slot.Clear();
                }
            }
            OnSessionChanged?.Invoke();
            return lostTotal;
        }

        /// <summary>
        /// Ngủ tại Giường ở Giai đoạn 5 (Buổi Tối):
        /// Tăng ngày mới, hồi đầy 100% HP, reset về Giai đoạn 1 (Buổi Sáng), ghi file JSON save_game xuống ổ cứng.
        /// </summary>
        public void SleepAndSaveGame()
        {
            Data.currentDay++;
            Data.currentPhase = GameDayPhase.MorningBreak;
            Data.currentHealth = Data.maxHealth > 0f ? Data.maxHealth : 100f;
            SyncHealthToSharedHud();
            SaveToDisk();
            RefreshDayPhaseBadge();
            OnSessionChanged?.Invoke();

            DungeonBannerToast.FlashTeleport(new Color(0.05f, 0.05f, 0.1f, 0.92f), 0.7f);
            DungeonBannerToast.Show($"Đã lưu tiến trình & hồi đầy máu! Chào buổi sáng Ngày {Data.currentDay}.", UIKit.Good, 3.2f);
        }

        public void SetPlayerHealth(float current, float max)
        {
            if (max > 0f) Data.maxHealth = max;
            Data.currentHealth = Mathf.Clamp(current, 0f, Data.maxHealth);
            SyncHealthToSharedHud();
        }

        private void SyncHealthToSharedHud()
        {
            var status = FindObjectOfType<HudStatusPanel>();
            if (status != null)
            {
                status.SetHealth(Data.currentHealth, Data.maxHealth);
            }
        }

        // ========================== TIẾN TRÌNH CÔNG THỨC & RƯƠNG ==========================

        public bool IsRecipeUnlocked(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId)) return false;
            EnsureSlotArrays();
            string key = recipeId.Trim();
            for (int i = 0; i < Data.unlockedRecipeIds.Count; i++)
            {
                if (string.Equals(Data.unlockedRecipeIds[i], key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool UnlockRecipe(string recipeId, string displayName = null)
        {
            if (string.IsNullOrEmpty(recipeId)) return false;
            EnsureSlotArrays();
            string key = recipeId.Trim();
            if (IsRecipeUnlocked(key)) return false;

            Data.unlockedRecipeIds.Add(key);
            OnSessionChanged?.Invoke();

            string shown = string.IsNullOrEmpty(displayName) ? key : displayName;
            DungeonBannerToast.Show($"Đã mở khóa Công thức mới: {shown}!", UIKit.Highlight, 3.5f);
            return true;
        }

        public bool IsChestOpened(string chestId)
        {
            if (string.IsNullOrEmpty(chestId)) return false;
            EnsureSlotArrays();
            string key = chestId.Trim();
            for (int i = 0; i < Data.openedChestIds.Count; i++)
            {
                if (string.Equals(Data.openedChestIds[i], key, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public void MarkChestOpened(string chestId)
        {
            if (string.IsNullOrEmpty(chestId) || IsChestOpened(chestId)) return;
            EnsureSlotArrays();
            Data.openedChestIds.Add(chestId.Trim());
            OnSessionChanged?.Invoke();
        }

        public static void MigrateLegacySaveIfNeeded()
        {
            try
            {
                string slot1 = GetSlotFilePath(1);
                if (File.Exists(LegacySaveFilePath) && !File.Exists(slot1))
                {
                    File.Move(LegacySaveFilePath, slot1);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSessionManager] Không thể chuyển save cũ sang Slot 1: {ex.Message}");
            }
        }

        public static List<SaveSlotSummary> GetAllSlotSummaries()
        {
            MigrateLegacySaveIfNeeded();
            var list = new List<SaveSlotSummary>(MaxSaveSlots);

            for (int i = 1; i <= MaxSaveSlots; i++)
            {
                var summary = new SaveSlotSummary { slotIndex = i, exists = false };
                string path = GetSlotFilePath(i);

                if (File.Exists(path))
                {
                    try
                    {
                        string json = File.ReadAllText(path);
                        var loaded = JsonUtility.FromJson<SessionSaveData>(json);
                        if (loaded != null)
                        {
                            summary.exists = true;
                            summary.isGameEnded = loaded.isGameEnded;
                            summary.endingTitle = loaded.endingTitle;
                            summary.currentDay = Mathf.Max(1, loaded.currentDay);
                            summary.gold = loaded.gold;
                            summary.reputation = loaded.reputation;
                            summary.unlockedFloor = Mathf.Max(1, loaded.unlockedFloor);
                            summary.gwynSealedCount = loaded.gwynSealedCount;
                            summary.savedTimestamp = string.IsNullOrEmpty(loaded.savedTimestamp)
                                ? File.GetLastWriteTime(path).ToString("dd/MM/yyyy HH:mm")
                                : loaded.savedTimestamp;
                            summary.savedUnixSeconds = loaded.savedUnixSeconds > 0
                                ? loaded.savedUnixSeconds
                                : new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeSeconds();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[GameSessionManager] Lỗi đọc tóm tắt Slot {i}: {ex.Message}");
                    }
                }

                list.Add(summary);
            }

            return list;
        }

        public static int GetLatestPlayableSlot()
        {
            var summaries = GetAllSlotSummaries();
            int bestSlot = 0;
            long bestTime = -1;

            for (int i = 0; i < summaries.Count; i++)
            {
                var s = summaries[i];
                if (!s.exists || s.isGameEnded) continue;
                if (s.savedUnixSeconds >= bestTime)
                {
                    bestTime = s.savedUnixSeconds;
                    bestSlot = s.slotIndex;
                }
            }

            return bestSlot;
        }

        public void SetActiveSlot(int slotIndex)
        {
            ActiveSlotIndex = Mathf.Clamp(slotIndex, 1, MaxSaveSlots);
            if (Data != null) Data.slotIndex = ActiveSlotIndex;
        }

        public void SaveToDisk()
        {
            try
            {
                EnsureSlotArrays();
                Data.slotIndex = ActiveSlotIndex;
                Data.savedTimestamp = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                Data.savedUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string json = JsonUtility.ToJson(Data, true);
                File.WriteAllText(ActiveSaveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSessionManager] Lỗi lưu file save Slot {ActiveSlotIndex}: {ex.Message}");
            }
        }

        public bool LoadFromDisk()
        {
            return LoadFromSlot(ActiveSlotIndex);
        }

        public bool LoadFromSlot(int slotIndex)
        {
            try
            {
                int targetSlot = Mathf.Clamp(slotIndex, 1, MaxSaveSlots);
                string path = GetSlotFilePath(targetSlot);
                if (!File.Exists(path)) return false;

                string json = File.ReadAllText(path);
                var loaded = JsonUtility.FromJson<SessionSaveData>(json);
                if (loaded != null)
                {
                    ActiveSlotIndex = targetSlot;
                    Data = loaded;
                    Data.slotIndex = targetSlot;
                    EnsureSlotArrays();
                    HasInitializedInventory = true;
                    RefreshDayPhaseBadge();
                    OnSessionChanged?.Invoke();
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSessionManager] Lỗi đọc file save Slot {slotIndex}: {ex.Message}");
            }
            return false;
        }

        public void DeleteSlot(int slotIndex)
        {
            try
            {
                string path = GetSlotFilePath(slotIndex);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSessionManager] Không thể xóa Slot {slotIndex}: {ex.Message}");
            }
        }

        // ========================== KẾT THÚC BOSS CUỐI GWYN (TIÊU DIỆT / PHONG ẤN) ==========================

        /// <summary>
        /// Lựa chọn 1 sau khi hạ Gwyn: TIÊU DIỆT GWYN -> Kết thúc game, khóa vĩnh viễn file save này và quay về Main Menu.
        /// </summary>
        public void CompleteGameByKillingGwyn(string titleSceneName = "TitleScreen")
        {
            Time.timeScale = 1f;
            Data.isGameEnded = true;
            Data.endingTitle = "ĐÃ KẾT THÚC — TIÊU DIỆT GWYN";
            SaveToDisk();
            OnSessionChanged?.Invoke();
            TransitionToScene(titleSceneName, "", null);
        }

        /// <summary>
        /// Lựa chọn 2 sau khi hạ Gwyn: PHONG ẤN GWYN -> Lưu tiến trình & đưa về Làng tiếp tục vòng lặp game.
        /// </summary>
        public void SealGwynAndContinue(string villageSceneName = "Village_Hau", string spawnId = "FromDungeon")
        {
            Time.timeScale = 1f;
            Data.gwynSealedCount++;
            Data.isGameEnded = false;
            SaveToDisk();
            OnSessionChanged?.Invoke();
            TransitionToScene(villageSceneName, spawnId, GameDayPhase.AfternoonBreak);
        }

        // ========================== API ĐỒNG BỘ WALLET & INVENTORY ==========================

        public void SetWallet(int gold, int reputation)
        {
            Data.gold = Mathf.Max(0, gold);
            Data.reputation = Mathf.Max(0, reputation);
            OnSessionChanged?.Invoke();
        }

        public void SetBagSlot(int index, string itemId, string displayName, int count)
        {
            EnsureSlotArrays();
            if (index < 0 || index >= Data.bagSlots.Count) return;
            if (string.IsNullOrEmpty(itemId) || count <= 0)
            {
                Data.bagSlots[index].Clear();
            }
            else
            {
                Data.bagSlots[index].itemId = itemId;
                Data.bagSlots[index].displayName = displayName;
                Data.bagSlots[index].count = count;
            }
            HasInitializedInventory = true;
        }

        public void SetQuickSlot(int index, string itemId, string displayName, int count)
        {
            EnsureSlotArrays();
            if (index < 0 || index >= Data.quickSlots.Count) return;
            if (string.IsNullOrEmpty(itemId) || count <= 0)
            {
                Data.quickSlots[index].Clear();
            }
            else
            {
                Data.quickSlots[index].itemId = itemId;
                Data.quickSlots[index].displayName = displayName;
                Data.quickSlots[index].count = count;
            }
            HasInitializedInventory = true;
        }

        public Sprite GetIcon(string itemId)
        {
            return iconCatalog != null ? iconCatalog.GetIcon(itemId) : null;
        }

        public static string GetPhaseDisplayName(GameDayPhase phase)
        {
            switch (phase)
            {
                case GameDayPhase.MorningBreak: return "Buổi Sáng (Chuẩn bị)";
                case GameDayPhase.DungeonRun: return "Trong Hầm Ngục";
                case GameDayPhase.AfternoonBreak: return "Buổi Chiều (Nghỉ ngơi)";
                case GameDayPhase.RestaurantShift: return "Mở Quán Phục Vụ";
                case GameDayPhase.NightBreak: return "Buổi Tối (Nghỉ & Ngủ)";
                default: return "";
            }
        }

        // ========================== THẺ NGÀY / BUỔI NHỎ GỌN (UIKIT) ==========================

        public void StartNewGame(string firstSceneName = "Restaurant_Hien", string spawnId = "Bed")
        {
            StartNewGameInSlot(ActiveSlotIndex, firstSceneName, spawnId);
        }

        public void StartNewGameInSlot(int slotIndex, string firstSceneName = "Restaurant_Hien", string spawnId = "Bed")
        {
            int targetSlot = Mathf.Clamp(slotIndex, 1, MaxSaveSlots);
            DeleteSlot(targetSlot);
            InitializeNewSessionData(targetSlot);
            SaveToDisk();
            RefreshDayPhaseBadge();
            OnSessionChanged?.Invoke();
            TransitionToScene(firstSceneName, spawnId, GameDayPhase.MorningBreak);
        }

        public void ContinueSavedGame(string firstSceneName = "Restaurant_Hien", string spawnId = "Bed")
        {
            int latest = GetLatestPlayableSlot();
            if (latest > 0)
            {
                ContinueSavedGameFromSlot(latest, firstSceneName, spawnId);
                return;
            }

            InitializeNewSessionData(1);
            TransitionToScene(firstSceneName, spawnId, GameDayPhase.MorningBreak);
        }

        public bool ContinueSavedGameFromSlot(int slotIndex, string firstSceneName = "Restaurant_Hien", string spawnId = "Bed")
        {
            if (!LoadFromSlot(slotIndex)) return false;
            if (Data.isGameEnded)
            {
                Debug.LogWarning($"[GameSessionManager] Slot {slotIndex} đã kết thúc game (Tiêu diệt Gwyn), không thể chơi tiếp.");
                return false;
            }
            TransitionToScene(firstSceneName, spawnId, null);
            return true;
        }

        private void BuildDayPhaseBadgeUI()
        {
            var root = UIKit.Canvas(transform, "SessionBadge_Canvas", 95);
            var panel = UIKit.Panel(root, "DayPhaseBadge", UIKit.WoodDark);
            panel.raycastTarget = false;
            UIKit.Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(340f, 38f));
            dayBadgePanel = panel.gameObject;

            dayBadgeText = UIKit.Label(panel.transform, "Text", "", 18, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(dayBadgeText.rectTransform, 10, 2, 10, 2);
        }

        private void RefreshDayPhaseBadge()
        {
            if (dayBadgePanel != null)
            {
                string activeScene = SceneManager.GetActiveScene().name;
                bool isTitle = activeScene.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0;
                dayBadgePanel.SetActive(!isTitle);
            }

            if (dayBadgeText == null) return;
            dayBadgeText.text = $"NGÀY {Data.currentDay}  ·  {GetPhaseDisplayName(Data.currentPhase)}";
        }
    }
}

