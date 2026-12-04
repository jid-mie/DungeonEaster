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
using NguyenMinhHiep.Data;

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
        public DishQuality quality = DishQuality.Good;

        public bool IsEmpty => string.IsNullOrEmpty(itemId) || count <= 0;

        public void Clear()
        {
            itemId = "";
            displayName = "";
            count = 0;
            quality = DishQuality.Good;
        }
    }

    [Serializable]
    public class SessionSaveData
    {
        public int formatVersion;
        public int currentDay = 1;
        public GameDayPhase currentPhase = GameDayPhase.MorningBreak;
        public int gold = 10000;
        public int reputation = 1000;
        public int unlockedFloor = 1;
        public int bagSlotCapacity = 10;
        public int swordLevel = 1;
        public int bowLevel = 1;
        public int restaurantLevel = 1;
        public string ending = "";
        public List<string> unlockedRecipes = new List<string>();

        public List<SessionItemSlot> bagSlots = new List<SessionItemSlot>();
        public List<SessionItemSlot> quickSlots = new List<SessionItemSlot>();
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

        [Header("--- Cấu hình mặc định khi chơi mới ---")]
        [SerializeField] private int startingGold = 10000;
        [SerializeField] private int startingReputation = 1000;
        [SerializeField] private bool autoLoadSaveOnStart = true;

        [Header("--- Hiển thị thẻ Ngày / Buổi trên HUD ---")]
        [SerializeField] private bool showDayPhaseBadge = true;

        public SessionSaveData Data { get; private set; } = new SessionSaveData();
        public SharedItemIconCatalog IconCatalog => iconCatalog;
        public string PendingSpawnPointId { get; private set; } = "";
        public bool HasInitializedInventory { get; private set; } = false;

        public event Action OnSessionChanged;

        private GameObject dayBadgePanel;
        private Text dayBadgeText;
        private readonly Dictionary<string, int> dungeonEntryIngredients =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private bool dungeonDeathApplied;

        private static string SaveFilePath => Path.Combine(Application.persistentDataPath, "dungeon_eater_save.json");
        public static bool HasSaveFile => File.Exists(SaveFilePath);
        public bool CanContinue { get; private set; }

        // Các ID nguyên liệu có thể bị mất 50% khi chết trong Dungeon (không trừ Bình máu / Lựu đạn)
        private static readonly HashSet<string> ConsumableIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "health_potion", "grenade_explo", "grenade_ice", "grenade_poison"
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);

            if (!autoLoadSaveOnStart || !LoadFromDisk())
            {
                InitializeNewSessionData();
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

        private void InitializeNewSessionData()
        {
            Data = new SessionSaveData
            {
                currentDay = 1,
                currentPhase = GameDayPhase.MorningBreak,
                gold = startingGold,
                reputation = startingReputation,
                unlockedFloor = 1,
                bagSlotCapacity = 10
            };
            EnsureSlotArrays();
            // Khởi đầu có 3 bình máu ở Quick Slot 1
            Data.quickSlots[0] = new SessionItemSlot { itemId = "health_potion", displayName = "Bình Máu Hồi Phục", count = 3 };
            HasInitializedInventory = true;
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
            Data.unlockedFloor = Mathf.Clamp(Data.unlockedFloor, 1, 5);
            Data.bagSlotCapacity = Mathf.Max(10, Data.bagSlotCapacity);
            Data.swordLevel = Mathf.Max(1, Data.swordLevel);
            Data.bowLevel = Mathf.Max(1, Data.bowLevel);
            Data.restaurantLevel = Mathf.Max(1, Data.restaurantLevel);
            if (Data.unlockedRecipes == null) Data.unlockedRecipes = new List<string>();
            for (int i = 0; i < Data.bagSlots.Count; i++)
                if (Data.bagSlots[i] == null) Data.bagSlots[i] = new SessionItemSlot();
            for (int i = 0; i < Data.quickSlots.Count; i++)
                if (Data.quickSlots[i] == null) Data.quickSlots[i] = new SessionItemSlot();
        }

        public void UnlockDungeonFloor(int nextFloor)
        {
            nextFloor = Mathf.Clamp(nextFloor, 1, 5);
            if (nextFloor <= Data.unlockedFloor) return;
            Data.bagSlotCapacity += (nextFloor - Data.unlockedFloor) * 5;
            Data.unlockedFloor = nextFloor;
            EnsureSlotArrays();
            OnSessionChanged?.Invoke();
        }

        public bool IsRecipeUnlocked(string recipeId) =>
            Data.unlockedRecipes.Contains(recipeId);

        public bool TryUnlockRecipe(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId) || IsRecipeUnlocked(recipeId)) return false;
            Data.unlockedRecipes.Add(recipeId);
            OnSessionChanged?.Invoke();
            return true;
        }

        public bool TrySetEnding(string ending)
        {
            if (!string.IsNullOrEmpty(Data.ending) || (ending != "destroyed" && ending != "sealed")) return false;
            Data.ending = ending;
            OnSessionChanged?.Invoke();
            return true;
        }

        // ========================== CHUYỂN SCENE & ĐỊNH VỊ SPAWN ==========================

        public void TransitionToScene(string sceneName, string targetSpawnId = "", GameDayPhase? nextPhase = null)
        {
            if (string.IsNullOrEmpty(sceneName)) return;

            if (sceneName == "Dungeon")
            {
                CaptureDungeonEntryIngredients();
            }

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
            int lostTotal = ApplyDungeonDeathPenalty();
            DungeonBannerToast.Show(
                lostTotal > 0
                    ? $"Bạn đã gục ngã! Mất {lostTotal} nguyên liệu, tỉnh dậy trước cổng Dungeon..."
                    : "Bạn đã gục ngã! Tỉnh dậy trước cổng Dungeon vào buổi chiều...",
                UIKit.Bad, 3.2f);

            TransitionToScene(villageSceneName, spawnId, GameDayPhase.AfternoonBreak);
        }

        public int ApplyDungeonDeathPenalty()
        {
            if (dungeonDeathApplied) return 0;
            dungeonDeathApplied = true;
            EnsureSlotArrays();
            var carried = CountIngredients();
            int lostTotal = 0;
            foreach (var pair in carried)
            {
                dungeonEntryIngredients.TryGetValue(pair.Key, out int before);
                int loss = Mathf.CeilToInt(Mathf.Max(0, pair.Value - before) * 0.5f);
                int removedFromBag = RemoveIngredients(Data.bagSlots, pair.Key, loss);
                lostTotal += removedFromBag + RemoveIngredients(Data.quickSlots, pair.Key, loss - removedFromBag);
            }
            OnSessionChanged?.Invoke();
            return lostTotal;
        }

        private void CaptureDungeonEntryIngredients()
        {
            dungeonEntryIngredients.Clear();
            foreach (var pair in CountIngredients())
                dungeonEntryIngredients.Add(pair.Key, pair.Value);
            dungeonDeathApplied = false;
        }

        private Dictionary<string, int> CountIngredients()
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            CountIngredients(Data.bagSlots, counts);
            CountIngredients(Data.quickSlots, counts);
            return counts;
        }

        private static void CountIngredients(List<SessionItemSlot> slots, Dictionary<string, int> counts)
        {
            foreach (var slot in slots)
            {
                if (slot == null || slot.IsEmpty || ConsumableIds.Contains(slot.itemId) ||
                    slot.itemId.StartsWith("dish_", StringComparison.OrdinalIgnoreCase)) continue;
                counts.TryGetValue(slot.itemId, out int count);
                counts[slot.itemId] = count + slot.count;
            }
        }

        private static int RemoveIngredients(List<SessionItemSlot> slots, string itemId, int amount)
        {
            int remaining = amount;
            for (int i = slots.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var slot = slots[i];
                if (slot == null || slot.IsEmpty ||
                    !string.Equals(slot.itemId, itemId, StringComparison.OrdinalIgnoreCase)) continue;
                int removed = Mathf.Min(slot.count, remaining);
                slot.count -= removed;
                remaining -= removed;
                if (slot.count == 0) slot.Clear();
            }
            return amount - remaining;
        }

        /// <summary>
        /// Ngủ tại Giường ở Giai đoạn 5 (Buổi Tối):
        /// Tăng ngày mới, reset về Giai đoạn 1 (Buổi Sáng), ghi file JSON save_game xuống ổ cứng.
        /// </summary>
        public void SleepAndSaveGame()
        {
            if (Data.currentPhase != GameDayPhase.NightBreak || (TavernShift.Instance != null &&
                (TavernShift.Instance.IsRunning || TavernShift.Instance.ActiveCustomers.Count > 0)))
            {
                DungeonBannerToast.Show("Hãy kết thúc ca và đợi khách rời quán trước khi ngủ.", UIKit.Highlight, 2.6f);
                return;
            }

            Data.currentDay++;
            Data.currentPhase = GameDayPhase.MorningBreak;
            if (!SaveToDisk())
            {
                Data.currentDay--;
                Data.currentPhase = GameDayPhase.NightBreak;
                DungeonBannerToast.Show("Chưa lưu được tiến trình. Hãy thử ngủ lại.", UIKit.Bad, 3.2f);
                return;
            }
            RefreshDayPhaseBadge();
            OnSessionChanged?.Invoke();

            DungeonBannerToast.FlashTeleport(new Color(0.05f, 0.05f, 0.1f, 0.92f), 0.7f);
            DungeonBannerToast.Show($"Đã lưu tiến trình! Chào buổi sáng Ngày {Data.currentDay}.", UIKit.Good, 3.2f);
        }

        public bool SaveToDisk()
        {
            try
            {
                EnsureSlotArrays();
                Data.formatVersion = 1;
                string json = JsonUtility.ToJson(Data, true);
                string tempPath = SaveFilePath + ".tmp";
                File.WriteAllText(tempPath, json);
                if (File.Exists(SaveFilePath)) File.Replace(tempPath, SaveFilePath, null);
                else File.Move(tempPath, SaveFilePath);
                CanContinue = true;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSessionManager] Lỗi lưu file save: {ex.Message}");
                return false;
            }
        }

        public bool LoadFromDisk()
        {
            CanContinue = false;
            try
            {
                if (!File.Exists(SaveFilePath)) return false;
                string json = File.ReadAllText(SaveFilePath);
                var loaded = JsonUtility.FromJson<SessionSaveData>(json);
                if (loaded != null && loaded.currentDay >= 1 && Enum.IsDefined(typeof(GameDayPhase), loaded.currentPhase))
                {
                    Data = loaded;
                    EnsureSlotArrays();
                    if (Data.formatVersion == 0)
                    {
                        foreach (var slot in Data.bagSlots) slot.quality = DishQuality.Good;
                        foreach (var slot in Data.quickSlots) slot.quality = DishQuality.Good;
                    }
                    HasInitializedInventory = true;
                    CanContinue = true;
                    RefreshDayPhaseBadge();
                    OnSessionChanged?.Invoke();
                    return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSessionManager] Lỗi đọc file save: {ex.Message}");
            }
            return false;
        }

        // ========================== API ĐỒNG BỘ WALLET & INVENTORY ==========================

        public void SetWallet(int gold, int reputation)
        {
            Data.gold = Mathf.Max(0, gold);
            Data.reputation = Mathf.Max(0, reputation);
            OnSessionChanged?.Invoke();
        }

        public WeaponLevelDto GetWeaponStats(bool sword, bool next = false)
        {
            int level = sword ? Data.swordLevel : Data.bowLevel;
            var weapon = GameItemDatabase.GetWeapon(sword ? "weapon_sword" : "weapon_bow");
            return weapon?.GetLevelStats(level + (next ? 1 : 0));
        }

        public bool TryUpgradeWeapon(bool sword, out string feedback)
        {
            var next = GetWeaponStats(sword, true);
            int current = sword ? Data.swordLevel : Data.bowLevel;
            if (next == null || next.level <= current)
            {
                feedback = "Vũ khí đã đạt cấp tối đa.";
                return false;
            }
            if (Data.unlockedFloor <= next.requiredBossFloor || Data.gold < next.upgradeCostGold)
            {
                feedback = next.upgradeRequirement;
                return false;
            }

            var costs = new Dictionary<string, int>();
            foreach (var material in next.upgradeMaterials)
            {
                string id = WeaponMaterialId(material.itemId);
                costs.TryGetValue(id, out int count);
                costs[id] = count + material.count;
            }
            var carried = CountIngredients();
            foreach (var cost in costs)
            {
                if (!carried.TryGetValue(cost.Key, out int count) || count < cost.Value)
                {
                    feedback = next.upgradeRequirement;
                    return false;
                }
            }
            foreach (var cost in costs)
            {
                int taken = RemoveIngredients(Data.bagSlots, cost.Key, cost.Value);
                RemoveIngredients(Data.quickSlots, cost.Key, cost.Value - taken);
            }
            Data.gold -= next.upgradeCostGold;
            if (sword) Data.swordLevel = next.level;
            else Data.bowLevel = next.level;
            feedback = $"Đã nâng {(sword ? "kiếm" : "cung")} lên cấp {next.level}.";
            OnSessionChanged?.Invoke();
            return true;
        }

        private static string WeaponMaterialId(string catalogId)
        {
            switch (catalogId)
            {
                case "ing_giant_snake_meat": return "snake_meat";
                case "ing_bone_shard": return "bone_fragment";
                case "ing_glow_mushroom": return "cave_mushroom";
                case "ing_boar_shoulder": return "boar_shoulder";
                case "ing_detox_moss_root": return "poison_moss";
                case "ing_golem_marrow": return "golem_core";
                case "ing_snow_crystal": return "snow_crystal";
                default: return catalogId;
            }
        }

        public bool TryUpgradeRestaurant(out string feedback)
        {
            if (Data.restaurantLevel >= 3)
            {
                feedback = "Bàn ghế đã đạt cấp tối đa.";
                return false;
            }
            int requiredFloor = Data.restaurantLevel == 1 ? 1 : 3;
            int cost = Data.restaurantLevel == 1 ? 250 : 650;
            if (Data.unlockedFloor <= requiredFloor || Data.gold < cost)
            {
                feedback = $"Cần {cost} vàng và hạ boss tầng {requiredFloor}.";
                return false;
            }
            Data.restaurantLevel++;
            Data.gold -= cost;
            feedback = $"Đã nâng bàn ghế lên cấp {Data.restaurantLevel}.";
            OnSessionChanged?.Invoke();
            return true;
        }

        public void SetBagSlot(int index, string itemId, string displayName, int count, DishQuality quality = DishQuality.Good)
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
                Data.bagSlots[index].quality = quality;
            }
            HasInitializedInventory = true;
        }

        public void SetQuickSlot(int index, string itemId, string displayName, int count, DishQuality quality = DishQuality.Good)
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
                Data.quickSlots[index].quality = quality;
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
            try
            {
                if (File.Exists(SaveFilePath)) File.Delete(SaveFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSessionManager] Không thể xóa save cũ: {ex.Message}");
                DungeonBannerToast.Show("Chưa thể thay thế lượt chơi cũ.", UIKit.Bad, 3.2f);
                return;
            }

            InitializeNewSessionData();
            CanContinue = false;
            RefreshDayPhaseBadge();
            OnSessionChanged?.Invoke();
            TransitionToScene(firstSceneName, spawnId, GameDayPhase.MorningBreak);
        }

        public void ContinueSavedGame(string firstSceneName = "Restaurant_Hien", string spawnId = "Bed")
        {
            if (!LoadFromDisk())
            {
                DungeonBannerToast.Show("Không đọc được dữ liệu đã lưu.", UIKit.Bad, 3.2f);
                return;
            }
            if (Data.ending == "destroyed") return;
            TransitionToScene(firstSceneName, spawnId, null);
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

