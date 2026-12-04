using System;
using System.Collections.Generic;
using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Ca phục vụ (GDD 3.2.2): thời lượng + số khách tối đa theo restaurant_config.json. Spawn khách ở cửa, dẫn tới bàn trống,
    /// gán order ngẫu nhiên trong các recipe đã mở khóa.
    /// Vai trò "đạo diễn" của ca: đếm giờ, quyết định lúc nào tạo khách (TavernCustomer.Create), giữ danh sách khách
    /// đang trong quán và cộng dồn thống kê (khách đã phục vụ / bỏ về, vàng, danh tiếng) để báo cáo cuối ca.
    /// Khách tự báo ngược về qua NotifyServed / NotifyAngry / NotifyCustomerGone; Shift còn đổi phase ngày
    /// của GameSessionManager (RestaurantShift -> NightBreak) và hiện toast qua TavernUI.
    /// </summary>
    // Hỏi đáp: Vì sao spawn bằng bộ đếm trong Update mà không dùng coroutine? → chỉ cần 2 bộ đếm (timeLeft, spawnTimer)
    // giảm theo Time.deltaTime, dễ dừng ngay khi EndShift (IsRunning = false) và không phải quản lý StopCoroutine.
    public class TavernShift : MonoBehaviour
    {
        /// <summary>Singleton theo scene: UI/HUD/tutorial đọc thống kê và ActiveCustomers qua đây.</summary>
        public static TavernShift Instance { get; private set; }

        // Thông số ca phục vụ (thời lượng, số khách, nhịp spawn): lấy từ restaurant_config.json (shift)
        private RestaurantShiftConfigDto config = new RestaurantShiftConfigDto();

        [Header("Đường đi")]
        [Tooltip("Cửa quán: khách xuất hiện và biến mất ở đây")]
        [SerializeField] private Transform spawnPoint;
        [Tooltip("Các điểm khách đi qua sau khi vào cửa (lối đi chính), theo thứ tự")]
        [SerializeField] private List<Transform> entryWaypoints = new List<Transform>();

        [Header("Khách & bàn")]
        [SerializeField] private List<CustomerProfile> profiles = new List<CustomerProfile>();
        [Tooltip("Để trống sẽ tự tìm mọi TavernTable trong scene")]
        [SerializeField] private List<TavernTable> tables = new List<TavernTable>();
        // Hệ số scale sprite khách (khớp với tỉ lệ map quán), truyền vào TavernCustomer.Create
        [SerializeField] private float customerScale;

        private float timeLeft;   // thời gian còn lại của ca (giây)
        private float spawnTimer; // đếm ngược tới lần thử tạo khách tiếp theo
        private readonly List<TavernCustomer> activeCustomers = new List<TavernCustomer>();

        public bool IsRunning { get; private set; }
        public float TimeLeft => Mathf.Max(0f, timeLeft);
        public int MaxCustomers => config.maxCustomers;
        public int SpawnedCount { get; private set; }
        public int ServedCount { get; private set; }
        public int AngryCount { get; private set; }
        public int EarnedGold { get; private set; }
        public int EarnedReputation { get; private set; }
        /// <summary>Khách đang trong quán (chỉ đọc, bên ngoài không thêm/xóa được).</summary>
        public IReadOnlyList<TavernCustomer> ActiveCustomers => activeCustomers;

        /// <summary>Bắn khi bất kỳ số liệu ca nào đổi (khách mới, phục vụ, bỏ về, kết thúc) để UI có thể đăng ký cập nhật theo event thay vì poll.</summary>
        public event Action OnStatsChanged;
        /// <summary>Bắn một lần khi ca kết thúc (hết giờ hoặc đóng cửa sớm).</summary>
        public event Action OnShiftEnded;

        private void Awake()
        {
            Instance = this;

            config = RestaurantDatabase.Shift;
            // Độ kiên nhẫn từng loại khách: tra theo tên hiển thị của profile trong scene
            foreach (var profile in profiles)
            {
                if (profile == null) continue;
                var dto = RestaurantDatabase.GetCustomerProfile(profile.displayName);
                if (dto == null) Debug.LogWarning($"[TavernShift] Loại khách '{profile.displayName}' chưa có trong restaurant_config.json, dùng defaultPatience.");
                // Lưu ý: CustomerProfile là ScriptableObject -> giá trị được ghi thẳng lên asset dùng chung
                profile.patience = dto != null ? dto.patience : RestaurantDatabase.Customer.defaultPatience;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            // Làm ở Start (không phải Awake) để mọi TavernTable trong scene đã Awake xong
            if (tables.Count == 0) tables.AddRange(FindObjectsOfType<TavernTable>());
            tables.Sort((a, b) => a.TableNumber.CompareTo(b.TableNumber));
            // startOnPlay = false trong config: ca được mở khi người chơi tương tác Quầy thu ngân (CashRegisterTrigger), không tự chạy khi vào scene
            if (config.startOnPlay) StartShift();
        }

        /// <summary>Mở ca: reset thống kê, đặt đồng hồ ca và hẹn khách đầu tiên sau firstCustomerDelay giây.</summary>
        public void StartShift()
        {
            if (IsRunning) return; // chống mở ca 2 lần
            IsRunning = true;
            timeLeft = config.durationSeconds;
            spawnTimer = config.firstCustomerDelay;
            SpawnedCount = ServedCount = AngryCount = EarnedGold = EarnedReputation = 0;
            outOfStockWarned = false;
            if (DungeonEater.Session.GameSessionManager.Instance != null)
            {
                DungeonEater.Session.GameSessionManager.Instance.SetPhase(DungeonEater.Session.GameDayPhase.RestaurantShift);
            }
            if (TavernUI.Instance != null) TavernUI.Instance.ShowToast("Quán mở cửa! Ca phục vụ bắt đầu.", TavernUI.ColorGood);
            OnStatsChanged?.Invoke();
        }

        /// <summary>Đóng cửa quán sớm (gọi từ Quầy thanh toán): ngừng đón khách mới và kết thúc ca sang Buổi Tối.</summary>
        public void CloseShopEarly()
        {
            if (!IsRunning) return;
            EndShift();
        }

        /// <summary>Kết thúc ca: ngừng spawn, chuyển phase sang NightBreak, hiện tổng kết và bắn event.</summary>
        private void EndShift()
        {
            IsRunning = false;
            if (DungeonEater.Session.GameSessionManager.Instance != null)
            {
                DungeonEater.Session.GameSessionManager.Instance.SetPhase(DungeonEater.Session.GameDayPhase.NightBreak);
            }
            if (TavernUI.Instance != null)
            {
                TavernUI.Instance.ShowToast(
                    $"Hết ca! Phục vụ {ServedCount}/{SpawnedCount} khách, +{EarnedGold} vàng, {EarnedReputation:+#;-#;0} danh tiếng.",
                    TavernUI.ColorGood, 6f);
            }
            OnShiftEnded?.Invoke();
            OnStatsChanged?.Invoke();
        }

        private void Update()
        {
            if (!IsRunning) return;

            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
            {
                // Khách đang trong quán vẫn được phục vụ tiếp, chỉ dừng đón khách mới
                EndShift();
                return;
            }

            // Giới hạn tổng số khách của cả ca (không phải số khách cùng lúc; số cùng lúc bị giới hạn bởi số bàn)
            if (SpawnedCount >= config.maxCustomers) return;

            spawnTimer -= Time.deltaTime;
            if (spawnTimer > 0f) return;

            if (TrySpawnCustomer())
            {
                outOfStockWarned = false;
                // Khoảng cách ngẫu nhiên giữa 2 khách (config: 6..12 giây) để nhịp quán tự nhiên, không đều như máy
                spawnTimer = UnityEngine.Random.Range(config.spawnIntervalMin, config.spawnIntervalMax);
            }
            else
            {
                spawnTimer = config.retrySpawnDelay; // hết bàn trống / chưa có recipe -> thử lại sau
                if (IsOutOfStock()) HandleOutOfStock();
            }
        }

        // Đã báo "hết nguyên liệu" chưa (chỉ báo 1 lần cho tới khi lại đón được khách)
        private bool outOfStockWarned;

        /// <summary>Order của các khách chưa được giao món (đang đi vào hoặc đang chờ ở bàn).</summary>
        private List<RecipeData> PendingOrders()
        {
            var list = new List<RecipeData>();
            foreach (var c in activeCustomers)
            {
                if (c == null) continue;
                if (c.State == CustomerState.Entering || c.State == CustomerState.Waiting) list.Add(c.Order);
            }
            return list;
        }

        /// <summary>Còn ít nhất 1 món trong thực đơn mà người chơi giao được (món sẵn trong hòm đồ hoặc đủ nguyên liệu nấu).</summary>
        public bool HasServableMenu()
        {
            return Kitchen.Instance != null && Kitchen.Instance.GetServableRecipes(PendingOrders()).Count > 0;
        }

        /// <summary>Có thực đơn (recipe đã mở) nhưng không còn món nào giao thêm được cho khách mới.</summary>
        private bool IsOutOfStock()
        {
            return Kitchen.Instance != null && Kitchen.Instance.GetUnlockedRecipes().Count > 0 && !HasServableMenu();
        }

        /// <summary>
        /// Hết nguyên liệu: ngừng đón khách mới và báo cho người chơi. Khi không còn khách nào đang chờ món
        /// thì tự đóng quán (chuyển sang Buổi Tối) để người chơi không bị kẹt trong ca không làm được gì.
        /// </summary>
        private void HandleOutOfStock()
        {
            bool anyoneWaiting = PendingOrders().Count > 0;
            if (!anyoneWaiting)
            {
                if (TavernUI.Instance != null)
                {
                    TavernUI.Instance.ShowToast("Hết nguyên liệu và món ăn! Quán tự đóng cửa. Ngày mai vào Hầm Ngục kiếm thêm nguyên liệu nhé.",
                        TavernUI.ColorBad, 5f);
                }
                EndShift();
                return;
            }

            if (outOfStockWarned) return;
            outOfStockWarned = true;
            if (TavernUI.Instance != null)
            {
                TavernUI.Instance.ShowToast("Sắp hết nguyên liệu! Quán ngừng đón khách mới — phục vụ nốt khách đang chờ.",
                    TavernUI.ColorBad, 5f);
            }
        }

        /// <summary>
        /// Thử tạo 1 khách: cần có bàn trống, có loại khách và thực đơn không rỗng.
        /// Chọn ngẫu nhiên bàn trống, loại khách và món (trong recipe đã mở khóa) rồi dựng đường đi cửa -> lối đi chính.
        /// Trả về false nếu chưa đủ điều kiện (Update sẽ thử lại sau retrySpawnDelay).
        /// </summary>
        // Hỏi đáp: Vì sao khách chỉ gọi món đã mở khóa? → đảm bảo người chơi luôn có công thức để nấu được món khách gọi,
        // nên mở thêm recipe cũng chính là mở rộng thực đơn của quán.
        private bool TrySpawnCustomer()
        {
            var freeTables = tables.FindAll(t => t != null && t.IsFree);
            if (freeTables.Count == 0 || profiles.Count == 0 || Kitchen.Instance == null) return false;

            // Chỉ gọi món người chơi còn giao được (món sẵn trong hòm đồ hoặc đủ nguyên liệu nấu), trừ phần khách khác đang chờ
            var menu = Kitchen.Instance.GetServableRecipes(PendingOrders());
            if (menu.Count == 0) return false;

            // Random.Range(int, int) không lấy cận trên -> chỉ số luôn hợp lệ
            var table = freeTables[UnityEngine.Random.Range(0, freeTables.Count)];
            var profile = profiles[UnityEngine.Random.Range(0, profiles.Count)];
            var order = menu[UnityEngine.Random.Range(0, menu.Count)];

            // Đường vào chung cho mọi khách; phần đi tới từng bàn do TavernTable.AppendApproachPath nối thêm
            var entryPath = new List<Vector3>();
            entryPath.Add(spawnPoint != null ? spawnPoint.position : transform.position);
            foreach (var w in entryWaypoints)
            {
                if (w != null) entryPath.Add(w.position);
            }

            var customer = TavernCustomer.Create(profile, order, table, entryPath, this, customerScale);
            activeCustomers.Add(customer);
            SpawnedCount++;
            OnStatsChanged?.Invoke();
            return true;
        }

        /// <summary>Khách báo đã được phục vụ: cộng vàng (giá + tip) và danh tiếng vào thống kê ca.
        /// Tiền thật đã được cộng vào PlayerWallet trong TavernCustomer.TryServe, đây chỉ là số liệu báo cáo.</summary>
        public void NotifyServed(TavernCustomer customer, ServeOutcome outcome)
        {
            ServedCount++;
            EarnedGold += outcome.gold + outcome.tip;
            EarnedReputation += outcome.reputation;
            OnStatsChanged?.Invoke();
        }

        /// <summary>Khách báo bỏ về vì hết kiên nhẫn: tăng số khách giận, trừ danh tiếng trong thống kê và hiện cảnh báo.</summary>
        public void NotifyAngry(TavernCustomer customer, int penalty)
        {
            AngryCount++;
            EarnedReputation -= penalty;
            if (TavernUI.Instance != null)
            {
                TavernUI.Instance.ShowToast($"{customer.Profile.displayName} ở bàn {customer.Table.TableNumber} chờ quá lâu và bỏ về! (-{penalty} danh tiếng)", TavernUI.ColorBad);
            }
            OnStatsChanged?.Invoke();
        }

        /// <summary>Khách đã ra tới cửa và sắp bị Destroy: bỏ khỏi danh sách khách đang trong quán.</summary>
        public void NotifyCustomerGone(TavernCustomer customer)
        {
            activeCustomers.Remove(customer);
            OnStatsChanged?.Invoke();
        }

        // Chỉ vẽ trong Editor: vòng xanh ở cửa + đường nối các waypoint để kiểm tra lối đi của khách khi dựng scene
        private void OnDrawGizmos()
        {
            if (spawnPoint == null) return;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(spawnPoint.position, 0.3f);
            Vector3 prev = spawnPoint.position;
            foreach (var w in entryWaypoints)
            {
                if (w == null) continue;
                Gizmos.DrawLine(prev, w.position);
                prev = w.position;
            }
        }
    }
}
