using UnityEngine;
using NguyenVanHai.UI;
using DungeonEater.Session;

namespace NguyenVanHai.Dungeon
{
    /// <summary>
    /// Điều phối viên trung tâm cho Scene Dungeon:
    /// Quản lý hệ thống UI (HUD, Hòm đồ balo 10 ô + 4 quick slot, Màn hình Thắng/Thua).
    /// </summary>
    public class DungeonGameManager : MonoBehaviour
    {
        public static DungeonGameManager Instance { get; private set; }

        [Header("Tham chiếu Hệ thống UI (Gắn trên cùng GameObject hoặc con)")]
        [SerializeField] private DungeonHUD hud;
        [SerializeField] private DungeonInventoryUI inventoryUI;
        [SerializeField] private DungeonEndScreens endScreens;
        [SerializeField] private GameObject[] floorRoots;

        public DungeonHUD HUD => hud;
        public DungeonInventoryUI InventoryUI => inventoryUI;
        public DungeonEndScreens EndScreens => endScreens;
        public int ActiveFloor { get; private set; } = 1;
        public Transform ActiveFloorRoot => floorRoots != null && ActiveFloor <= floorRoots.Length &&
            floorRoots[ActiveFloor - 1] != null ? floorRoots[ActiveFloor - 1].transform : null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            EnsureUISystems();

            string spawnId = GameSessionManager.Instance?.PendingSpawnPointId;
            if (!string.IsNullOrEmpty(spawnId) && spawnId.Length == "Floor1_Start".Length &&
                spawnId.StartsWith("Floor", System.StringComparison.Ordinal) &&
                spawnId.EndsWith("_Start", System.StringComparison.Ordinal) &&
                int.TryParse(spawnId.Substring(5, 1), out int checkpoint))
            {
                ActivateFloor(checkpoint);
            }
        }

        public bool CanActivateFloor(int floor)
        {
            return floorRoots != null && floor >= 1 && floor <= floorRoots.Length && floorRoots[floor - 1] != null;
        }

        public bool ActivateFloor(int floor)
        {
            if (!CanActivateFloor(floor))
                return false;

            ActiveFloor = floor;
            for (int i = 0; i < floorRoots.Length; i++)
            {
                if (floorRoots[i] != null && i != floor - 1) floorRoots[i].SetActive(false);
            }
            floorRoots[floor - 1].SetActive(true);
            return true;
        }

        private void EnsureUISystems()
        {
            if (hud == null) hud = GetComponentInChildren<DungeonHUD>();
            if (hud == null) hud = gameObject.AddComponent<DungeonHUD>();

            if (inventoryUI == null) inventoryUI = GetComponentInChildren<DungeonInventoryUI>();
            if (inventoryUI == null) inventoryUI = gameObject.AddComponent<DungeonInventoryUI>();

            if (endScreens == null) endScreens = GetComponentInChildren<DungeonEndScreens>();
            if (endScreens == null) endScreens = gameObject.AddComponent<DungeonEndScreens>();
        }
    }
}
