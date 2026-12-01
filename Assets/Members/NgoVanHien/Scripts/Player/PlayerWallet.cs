using System;
using UnityEngine;
using DungeonEater.Session;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Vàng (Gold) và Danh tiếng (Reputation) của người chơi.
    /// Theo GDD: Gold nhận từ bán món, Reputation nhận từ kết quả phục vụ, cả hai KHÔNG mất khi chết
    /// -> object này sống xuyên scene (DontDestroyOnLoad).
    /// Nguồn dữ liệu thật là GameSessionManager.Data (save chung của cả game, Làng cũng tiêu vàng ở đó).
    /// PlayerWallet chỉ là "cửa sổ" cho scene Quán: đọc số từ Session trước mỗi lần đọc/ghi (PullFromSession),
    /// thay đổi xong thì ghi ngược bằng GameSessionManager.SetWallet. TavernSessionBridge gọi RefreshFromSession khi vào quán.
    /// Người gọi chính: TavernCustomer (cộng vàng + danh tiếng khi phục vụ, trừ danh tiếng khi khách bỏ về), InventoryPanel (hiển thị).
    /// </summary>
    // Hỏi đáp: Vì sao không giữ vàng riêng trong PlayerWallet? → nếu Quán và Làng mỗi bên giữ 1 bản sẽ ghi đè lẫn nhau; chỉ 1 nguồn sự thật (Session) thì mua ở Làng xong vào Quán vẫn đúng số.
    // Hỏi đáp: Vì sao vẫn giữ biến gold/reputation cục bộ? → để Quán chạy độc lập được khi test riêng scene (không có GameSessionManager), lúc đó dùng số khởi đầu trong JSON.
    [DefaultExecutionOrder(-100)]
    public class PlayerWallet : MonoBehaviour
    {
        public static PlayerWallet Instance { get; private set; }


        private int gold;
        private int reputation;

        // Vàng/danh tiếng thật nằm trong GameSessionManager (Làng cũng tiêu vàng khi mua / nâng cấp),
        // nên luôn đọc lại từ Session trước khi hiển thị hay thay đổi để không ghi đè số cũ.
        public int Gold { get { PullFromSession(); return gold; } }
        public int Reputation { get { PullFromSession(); return reputation; } }

        /// <summary>Chép vàng/danh tiếng từ Session vào biến cục bộ; không có Session (test riêng scene Quán) thì giữ số hiện tại.</summary>
        private void PullFromSession()
        {
            var session = GameSessionManager.Instance;
            if (session == null || session.Data == null) return;
            gold = session.Data.gold;
            reputation = session.Data.reputation;
        }

        /// <summary>Đọc lại số từ Session và báo cho UI vẽ lại (gọi khi vào lại scene quán).</summary>
        public void RefreshFromSession()
        {
            PullFromSession();
            OnChanged?.Invoke();
        }

        /// <summary>Gọi mỗi khi vàng hoặc danh tiếng thay đổi.</summary>
        public event Action OnChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            // DontDestroyOnLoad chỉ có tác dụng với object gốc nên kiểm tra parent trước
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            // Giá trị khởi đầu từ JSON, rồi ghi đè bằng số trong Session nếu có (Session luôn được ưu tiên)
            var cfg = RestaurantDatabase.Wallet;
            gold = cfg.startingGold;
            reputation = cfg.startingReputation;

            if (GameSessionManager.Instance != null)
            {
                gold = GameSessionManager.Instance.Data.gold;
                reputation = GameSessionManager.Instance.Data.reputation;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Đưa vàng/danh tiếng về giá trị khởi đầu trong restaurant_config.json.</summary>
        public void ResetToStart()
        {
            var cfg = RestaurantDatabase.Wallet;
            gold = cfg.startingGold;
            reputation = cfg.startingReputation;
            OnChanged?.Invoke();
        }

        /// <summary>Cộng vàng (bỏ qua số &lt;= 0) và ghi ngay vào Session.</summary>
        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            // Đọc lại số mới nhất trước khi cộng (mẫu đọc → sửa → ghi), tránh ghi đè vàng mà Làng vừa tiêu
            PullFromSession();
            gold += amount;
            if (GameSessionManager.Instance != null) GameSessionManager.Instance.SetWallet(gold, reputation);
            OnChanged?.Invoke();
        }

        /// <summary>Trừ vàng nếu đủ; trả false và không trừ gì nếu thiếu tiền hoặc amount âm.</summary>
        public bool TrySpendGold(int amount)
        {
            PullFromSession();
            if (amount < 0 || gold < amount) return false;
            gold -= amount;
            if (GameSessionManager.Instance != null) GameSessionManager.Instance.SetWallet(gold, reputation);
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>Cộng (delta &gt; 0) hoặc trừ (delta &lt; 0) danh tiếng, không xuống dưới 0.</summary>
        public void AddReputation(int delta)
        {
            if (delta == 0) return;
            PullFromSession();
            reputation = Mathf.Max(0, reputation + delta);
            if (GameSessionManager.Instance != null) GameSessionManager.Instance.SetWallet(gold, reputation);
            OnChanged?.Invoke();
        }
    }
}
