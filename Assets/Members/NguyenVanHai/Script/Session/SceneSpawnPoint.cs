using UnityEngine;

namespace DungeonEater.Session
{
    /// <summary>
    /// Đánh dấu điểm xuất hiện (Spawn Point) của nhân vật khi chuyển từ Scene khác sang.
    /// Đặt trên Empty GameObject tại cửa Quán, trước DungeonGate, cạnh Giường ngủ hoặc đầu Tầng 1 Dungeon.
    /// </summary>
    public class SceneSpawnPoint : MonoBehaviour
    {
        [Tooltip("Mã định danh điểm đáp (VD: Bed, FromVillage, FromRestaurant, FromDungeon, Floor1_Start)")]
        [SerializeField] private string spawnId = "Default";

        public string SpawnId => spawnId;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.25f, 1f, 0.45f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, 0.45f);
            Gizmos.DrawLine(transform.position + Vector3.left * 0.35f, transform.position + Vector3.right * 0.35f);
            Gizmos.DrawLine(transform.position + Vector3.down * 0.35f, transform.position + Vector3.up * 0.35f);
        }
    }
}

