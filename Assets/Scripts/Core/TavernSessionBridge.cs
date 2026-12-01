using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using DungeonEater.Session;
using DungeonEater.Tavern;

namespace DungeonEater.Core
{
    /// <summary>
    /// Cầu nối hòm đồ Quán (PlayerInventory) với save chung (GameSessionManager).
    /// Trước đây hai bên không nói chuyện với nhau: nguyên liệu săn được trong Dungeon không vào được bếp,
    /// món nấu xong biến mất khi thoát game, và mỗi lần mở game lại được tặng lại đồ khởi đầu.
    ///  - Vào scene Quán: nạp hòm đồ từ Session (Session là nguồn dữ liệu thật).
    ///  - Mỗi khi hòm đồ Quán thay đổi: ghi ngược lại Session.
    ///  - Đồ mà Quán không có ItemData (vd bình máu, lựu đạn) được giữ nguyên chỗ cũ, không bao giờ bị xóa.
    /// </summary>
    public class TavernSessionBridge : MonoBehaviour
    {
        private struct Unmapped
        {
            public bool quick;
            public int index;
            public SessionItemSlot slot;
        }

        private readonly List<Unmapped> unmapped = new List<Unmapped>();
        private PlayerInventory boundInventory;
        private bool active;
        private bool applying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("[TavernSessionBridge]");
            DontDestroyOnLoad(go);
            go.AddComponent<TavernSessionBridge>();
        }

        private void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Unbind();
        }

        private static bool IsTavernScene(string sceneName) =>
            !string.IsNullOrEmpty(sceneName) && sceneName.ToLowerInvariant().Contains("restaurant");

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            active = false;
            if (IsTavernScene(scene.name)) StartCoroutine(PullNextFrame());
        }

        private IEnumerator PullNextFrame()
        {
            // chờ Kitchen/PlayerInventory của scene đăng ký xong ItemData
            yield return null;
            Pull();
        }

        private void Bind(PlayerInventory inv)
        {
            if (boundInventory == inv) return;
            Unbind();
            boundInventory = inv;
            if (inv != null) inv.OnChanged += Push;
        }

        private void Unbind()
        {
            if (boundInventory != null) boundInventory.OnChanged -= Push;
            boundInventory = null;
        }

        // ------------------------------------------------------------------ Session -> Quán

        private void Pull()
        {
            var session = GameSessionManager.Instance;
            var inv = PlayerInventory.Instance;
            if (session == null || session.Data == null || inv == null) return;
            Bind(inv);

            unmapped.Clear();
            int bagCount = inv.BagSlotCount;
            var result = new InventorySlot[inv.SlotCount];
            for (int i = 0; i < result.Length; i++) result[i] = new InventorySlot();
            var overflow = new List<SessionItemSlot>();

            var bag = session.Data.bagSlots;
            for (int i = 0; bag != null && i < bag.Count; i++)
            {
                Place(bag[i], false, i, i < bagCount ? i : -1, result, overflow);
            }
            var quick = session.Data.quickSlots;
            for (int k = 0; quick != null && k < quick.Count; k++)
            {
                Place(quick[k], true, k, k < inv.QuickSlotCount ? bagCount + k : -1, result, overflow);
            }

            // Đồ không vừa đúng vị trí: nhét vào ô trống bất kỳ, không vừa nữa thì giữ lại trong Session
            foreach (var s in overflow)
            {
                var item = RestaurantDatabase.GetItemAsset(s.itemId);
                int left = s.count;
                for (int i = 0; i < result.Length && left > 0; i++)
                {
                    if (!result[i].IsEmpty) continue;
                    int put = Mathf.Min(left, item.maxStack);
                    result[i].item = item;
                    result[i].count = put;
                    result[i].quality = item.IsDish ? (DishQuality)Mathf.Clamp(s.quality, 0, 2) : DishQuality.Good;
                    left -= put;
                }
                if (left > 0)
                {
                    unmapped.Add(new Unmapped { quick = false, index = -1, slot = new SessionItemSlot { itemId = s.itemId, displayName = s.displayName, count = left, quality = s.quality } });
                }
            }

            applying = true;
            inv.ReplaceAllSlots(result);
            applying = false;
            active = true;

            if (PlayerWallet.Instance != null) PlayerWallet.Instance.RefreshFromSession();
        }

        private void Place(SessionItemSlot s, bool quick, int sessionIndex, int target, InventorySlot[] result, List<SessionItemSlot> overflow)
        {
            if (s == null || s.IsEmpty) return;
            var item = RestaurantDatabase.GetItemAsset(s.itemId);
            if (item == null)
            {
                unmapped.Add(new Unmapped { quick = quick, index = sessionIndex, slot = Copy(s) });
                return;
            }
            if (target < 0 || !result[target].IsEmpty)
            {
                overflow.Add(Copy(s));
                return;
            }
            int put = Mathf.Min(s.count, item.maxStack);
            result[target].item = item;
            result[target].count = put;
            result[target].quality = item.IsDish ? (DishQuality)Mathf.Clamp(s.quality, 0, 2) : DishQuality.Good;
            if (s.count > put)
            {
                var rest = Copy(s);
                rest.count = s.count - put;
                overflow.Add(rest);
            }
        }

        private static SessionItemSlot Copy(SessionItemSlot s) =>
            new SessionItemSlot { itemId = s.itemId, displayName = s.displayName, count = s.count, quality = s.quality };

        // ------------------------------------------------------------------ Quán -> Session

        private void Push()
        {
            if (applying || !active) return;
            if (!IsTavernScene(SceneManager.GetActiveScene().name)) return;
            var session = GameSessionManager.Instance;
            var inv = PlayerInventory.Instance;
            if (session == null || session.Data == null || inv == null) return;

            var bag = session.Data.bagSlots;
            var quick = session.Data.quickSlots;
            foreach (var b in bag) b.Clear();
            foreach (var q in quick) q.Clear();

            // 1. Đồ Quán không quản lý: trả về đúng chỗ cũ
            var homeless = new List<SessionItemSlot>();
            foreach (var u in unmapped)
            {
                var list = u.quick ? quick : bag;
                if (u.index >= 0 && u.index < list.Count && list[u.index].IsEmpty) Write(list[u.index], u.slot);
                else homeless.Add(u.slot);
            }

            // 2. Đồ trong hòm Quán theo vị trí tương ứng
            int bagCount = inv.BagSlotCount;
            var slots = inv.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.IsEmpty) continue;
                var data = new SessionItemSlot { itemId = s.item.id, displayName = s.item.displayName, count = s.count, quality = (int)s.quality };
                bool isQuick = i >= bagCount;
                int idx = isQuick ? i - bagCount : i;
                var list = isQuick ? quick : bag;
                if (idx < list.Count && list[idx].IsEmpty) Write(list[idx], data);
                else homeless.Add(data);
            }

            // 3. Phần còn lại: ô túi trống → ô nhanh trống → mở thêm ô (không bao giờ làm mất đồ)
            foreach (var h in homeless)
            {
                var free = bag.Find(x => x.IsEmpty) ?? quick.Find(x => x.IsEmpty);
                if (free == null)
                {
                    free = new SessionItemSlot();
                    bag.Add(free);
                }
                Write(free, h);
            }
        }

        private static void Write(SessionItemSlot dst, SessionItemSlot src)
        {
            dst.itemId = src.itemId;
            dst.displayName = src.displayName;
            dst.count = src.count;
            dst.quality = src.quality;
        }
    }
}
