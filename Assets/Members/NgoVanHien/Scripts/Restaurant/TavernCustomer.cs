using System.Collections.Generic;
using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Các trạng thái của state machine khách. Vòng đời chỉ đi một chiều:
    /// Entering -> Waiting -> (Eating | hết kiên nhẫn) -> Leaving -> Destroy.
    /// </summary>
    public enum CustomerState
    {
        Entering,   // đi từ cửa tới bàn
        Waiting,    // đứng chờ tại bàn, hiện icon món + thanh kiên nhẫn
        Eating,     // đã nhận món, đĩa hiện trên bàn
        Leaving     // đi ra cửa (vui vẻ hoặc giận dữ)
    }

    /// <summary>Kết quả một lần giao món, để UI báo đúng lý do khi giao thất bại.</summary>
    public enum ServeResult
    {
        Served,
        NotWaiting,         // khách không ở trạng thái chờ món (đang đi tới / đang ăn / đang về)
        WrongDish,          // món đưa không phải món khách gọi
        DishNotInInventory  // hòm đồ không còn món đó (hoặc không có PlayerInventory)
    }

    /// <summary>
    /// Gói kết quả giao món (trạng thái + vàng + tip + danh tiếng) trả về cho UI và TavernShift.
    /// Dùng struct vì chỉ là dữ liệu nhỏ, trả theo giá trị, không cần cấp phát trên heap.
    /// </summary>
    public struct ServeOutcome
    {
        public ServeResult result;
        public int gold;
        public int tip;
        public int reputation;
    }

    /// <summary>
    /// Thực khách: vào quán -> tới bàn trống -> đứng chờ với order icon và patience timer ->
    /// nhận món (trả vàng + danh tiếng, tip nếu phục vụ nhanh) -> ăn -> ra về.
    /// Hết kiên nhẫn: giận dữ bỏ về và trừ danh tiếng (README mục 5).
    /// Liên kết: được TavernShift tạo (Create) và giữ chỗ TavernTable ngay lúc spawn; hiển thị order qua OrderBubble;
    /// khi giao món thì lấy món khỏi PlayerInventory, cộng vàng/danh tiếng vào PlayerWallet, rồi báo lại TavernShift
    /// (NotifyServed / NotifyAngry / NotifyCustomerGone). Tốc độ tụt kiên nhẫn và mức phạt chịu ảnh hưởng của
    /// UpgradeSystem (nâng cấp nội thất). Mọi số liệu lấy từ restaurant_config.json qua RestaurantDatabase.
    /// Toàn bộ khách (sprite, bong bóng, collider) được dựng bằng code nên không cần prefab.
    /// </summary>
    // Hỏi đáp: Vì sao khách là state machine (enum + switch trong Update)? → mỗi trạng thái (đi vào, chờ, ăn, ra về) có hành vi
    // riêng mỗi frame, tại một thời điểm chỉ chạy đúng một nhánh nên không bị lẫn logic, và thêm trạng thái mới chỉ cần thêm một case.
    public class TavernCustomer : MonoBehaviour, IInteractable
    {
        // Cùng công thức với YSortOrder (base 5000, precision 100) để đứng đúng lớp với bàn/người chơi
        private const int SortBase = 5000;
        private const int SortPrecision = 100;

        // Tốc độ, thời gian ăn, thưởng / phạt: lấy từ restaurant_config.json (customer)
        private float moveSpeed;
        private float eatDuration;
        private float tipPatienceThreshold;
        private float tipPercent;
        private int angryReputationPenalty;

        private CustomerProfile profile;
        private RecipeData order;
        private TavernTable table;
        private TavernShift shift;

        private SpriteRenderer body;
        private OrderBubble bubble;
        private float bodyBaseY;

        private readonly List<Vector3> path = new List<Vector3>(); // đường đang đi (đường vào hoặc đường ra)
        private List<Vector3> exitPath;                            // đường ra = đường vào đảo ngược, tính sẵn lúc Setup
        private int pathIndex;                                     // waypoint đang hướng tới
        private float patienceLeft;                                // giây kiên nhẫn còn lại
        private float eatTimer;                                    // giây ăn còn lại

        public CustomerState State { get; private set; }
        public CustomerProfile Profile => profile;
        public RecipeData Order => order;
        public TavernTable Table => table;
        /// <summary>Tỉ lệ kiên nhẫn còn lại 0..1 (dùng cho thanh trên bong bóng và điều kiện nhận tip).</summary>
        public float PatienceRatio => profile == null ? 0f : Mathf.Clamp01(patienceLeft / profile.patience);

        /// <summary>
        /// Factory tạo khách mới (gọi từ TavernShift): tạo GameObject ở điểm đầu đường vào, gắn component và Setup.
        /// Dùng factory tĩnh thay cho Instantiate prefab vì MonoBehaviour không có constructor nhận tham số.
        /// </summary>
        /// <param name="visualScale">Scale sprite cho khớp tỉ lệ map quán.</param>
        public static TavernCustomer Create(CustomerProfile profile, RecipeData order, TavernTable table,
            List<Vector3> entryPath, TavernShift shift, float visualScale)
        {
            var go = new GameObject($"Customer_{profile.displayName}");
            go.transform.position = entryPath.Count > 0 ? entryPath[0] : table.SeatPosition;
            var customer = go.AddComponent<TavernCustomer>();
            customer.Setup(profile, order, table, entryPath, shift, visualScale);
            return customer;
        }

        /// <summary>Khởi tạo số liệu từ config, dựng sprite + bong bóng + collider, tính đường đi và giữ bàn.</summary>
        private void Setup(CustomerProfile p, RecipeData o, TavernTable t, List<Vector3> entryPath, TavernShift s, float visualScale)
        {
            profile = p;
            order = o;
            table = t;
            shift = s;

            var cfg = RestaurantDatabase.Customer;
            moveSpeed = cfg.moveSpeed;
            eatDuration = cfg.eatDuration;
            // Clamp/Max để file JSON nhập sai (số âm, > 1) cũng không phá công thức thưởng/phạt
            tipPatienceThreshold = Mathf.Clamp01(cfg.tipPatienceThreshold);
            tipPercent = Mathf.Max(0f, cfg.tipPercent);
            angryReputationPenalty = Mathf.Max(0, cfg.angryReputationPenalty);
            // Kiên nhẫn <= 0 sẽ làm khách bỏ về ngay và chia 0 trong PatienceRatio -> dùng defaultPatience
            if (p.patience <= 0f) p.patience = cfg.defaultPatience;
            patienceLeft = p.patience;

            // Cùng sorting layer với bàn để Y-sort giữa khách và bàn so sánh được với nhau
            int sortingLayer = t.TableRenderer != null ? t.TableRenderer.sortingLayerID : TavernSprites.SortingLayerOrDefault("Entities");

            // Body con, dịch lên nửa chiều cao để transform gốc = chân nhân vật (pivot sprite đang ở giữa)
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            body = bodyGo.AddComponent<SpriteRenderer>();
            body.sprite = p.idleSprite;
            body.sortingLayerID = sortingLayer;
            bodyGo.transform.localScale = Vector3.one * visualScale;
            // 1.5 / 0.75: kích thước dự phòng khi profile thiếu sprite
            float bodyHeight = p.idleSprite != null ? p.idleSprite.bounds.size.y * visualScale : 1.5f;
            bodyBaseY = p.idleSprite != null ? -p.idleSprite.bounds.min.y * visualScale : 0.75f;
            bodyGo.transform.localPosition = new Vector3(0f, bodyBaseY, 0f);

            // Bong bóng order đặt trên đầu (cao hơn đỉnh sprite 0.6), vẽ ở layer "Overhead" để không bị bàn/tường che
            var bubbleGo = new GameObject("OrderBubble");
            bubbleGo.transform.SetParent(transform, false);
            bubbleGo.transform.localPosition = new Vector3(0f, bodyHeight + 0.6f, 0f);
            bubbleGo.transform.localScale = Vector3.one * 0.85f;
            bubble = bubbleGo.AddComponent<OrderBubble>();
            bubble.Build(TavernSprites.SortingLayerOrDefault("Overhead"), 100);

            // cửa -> lối đi chung -> cạnh bàn -> chỗ ngồi; ra về đi ngược lại
            var route = new List<Vector3>(entryPath);
            t.AppendApproachPath(route);
            exitPath = new List<Vector3>(route);
            exitPath.Reverse();

            path.Clear();
            path.AddRange(route);
            path.Add(t.SeatPosition);
            pathIndex = 0;

            // Giữ bàn ngay từ lúc xuất hiện ở cửa, để TavernShift không xếp khách khác vào bàn này khi khách còn đang đi tới
            t.Reserve(this);
            State = CustomerState.Entering;
            UpdateSorting();

            // Collider trigger ở layer Interactable -> ChiefPlayer bấm F khi quay mặt vào khách
            int layer = LayerMask.NameToLayer("Interactable");
            if (layer >= 0) gameObject.layer = layer;
            // Rigidbody2D Kinematic: collider di chuyển theo transform được cập nhật đúng trong physics nhưng không bị lực/va chạm đẩy
            var rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = gameObject.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            float width = p.idleSprite != null ? p.idleSprite.bounds.size.x * visualScale * 0.6f : 0.6f;
            col.size = new Vector2(width, bodyHeight * 0.8f);
            col.offset = new Vector2(0f, bodyHeight * 0.45f);
        }

        /// <summary>Bấm F vào khách = bấm F vào bàn của khách (dùng chung một logic giao món ở TavernTable).</summary>
        public void Interact(ChiefPlayer player)
        {
            if (table != null && State != CustomerState.Leaving) table.Interact(player);
        }

        /// <summary>Chữ gợi ý tương tác: lấy theo bàn của khách.</summary>
        public string GetInteractPrompt()
        {
            return table != null ? table.GetInteractPrompt() : "";
        }

        /// <summary>Bộ máy trạng thái: mỗi frame chỉ chạy hành vi của trạng thái hiện tại.</summary>
        private void Update()
        {
            switch (State)
            {
                case CustomerState.Entering:
                    if (FollowPath()) Sit();
                    break;

                case CustomerState.Waiting:
                    // Kiên nhẫn chỉ tụt khi đang chờ món (không tụt lúc đi tới bàn hay lúc ăn).
                    // Hệ số nhân <= 1 (kẹp 0.05..1 trong UpgradeSystem): nâng cấp càng cao thì tụt càng chậm.
                    // Nâng cấp nội thất (Bảng 7.6): Bàn ghế / Quầy thu ngân / Không gian quán làm kiên nhẫn tụt chậm hơn
                    patienceLeft -= Time.deltaTime * DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.WaitingPatienceDrainMultiplier(IsMerchant);
                    bubble.SetPatience(PatienceRatio);
                    if (patienceLeft <= 0f) LeaveAngry();
                    break;

                case CustomerState.Eating:
                    eatTimer -= Time.deltaTime;
                    if (eatTimer <= 0f)
                    {
                        table.HideDish();
                        StartLeaving();
                    }
                    break;

                case CustomerState.Leaving:
                    if (FollowPath())
                    {
                        // Ra tới cửa: báo Shift bỏ khỏi danh sách rồi hủy GameObject
                        if (shift != null) shift.NotifyCustomerGone(this);
                        Destroy(gameObject);
                    }
                    break;
            }
        }

        // LateUpdate: tính thứ tự vẽ sau khi vị trí đã cập nhật xong trong Update của frame này
        private void LateUpdate()
        {
            UpdateSorting();
        }

        /// <summary>Đi theo path, trả về true khi tới điểm cuối.</summary>
        private bool FollowPath()
        {
            if (pathIndex >= path.Count) return true;

            Vector3 target = path[pathIndex];
            Vector3 pos = transform.position;
            Vector3 next = Vector3.MoveTowards(pos, target, moveSpeed * Time.deltaTime);
            transform.position = next;

            // Lật sprite theo hướng đi ngang; ngưỡng 0.01 để khi đi thẳng đứng không bị lật qua lật lại
            float dx = target.x - pos.x;
            if (Mathf.Abs(dx) > 0.01f) body.flipX = dx < 0f;

            // nhún nhẹ khi đi bộ
            body.transform.localPosition = new Vector3(0f, bodyBaseY + Mathf.Abs(Mathf.Sin(Time.time * 10f)) * 0.06f, 0f);

            // Coi như tới waypoint khi cách < 0.02 (0.0004 = 0.02²; so bình phương để khỏi tính căn)
            if ((next - target).sqrMagnitude < 0.0004f)
            {
                pathIndex++;
                if (pathIndex >= path.Count)
                {
                    body.transform.localPosition = new Vector3(0f, bodyBaseY, 0f);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Tới chỗ ngồi: chuyển sang Waiting, nạp đầy kiên nhẫn và hiện bong bóng order.</summary>
        private void Sit()
        {
            State = CustomerState.Waiting;
            // Kiên nhẫn đầy lại khi ngồi: thời gian đi bộ từ cửa không bị tính vào thời gian chờ
            patienceLeft = profile.patience;
            body.flipX = false;
            bubble.Show(order.Icon);
            bubble.SetPatience(1f);
        }

        /// <summary>
        /// Giao món cho khách (gọi từ TavernUI / InventoryPanel khi người chơi chọn ô hòm đồ hoặc bấm phím giao nhanh).
        /// Kiểm tra: khách đang chờ -> đúng món -> còn món trong hòm đồ. Thành công thì tính vàng/tip/danh tiếng theo
        /// loại khách và chất lượng món, cộng vào PlayerWallet, chuyển khách sang Eating và báo TavernShift.
        /// </summary>
        /// <param name="dish">Món người chơi đưa.</param>
        /// <param name="fromSlot">Ô hòm đồ lấy món ra (-1: lấy ở bất kỳ ô nào có món).</param>
        /// <returns>Kết quả + số vàng, tip, danh tiếng (0 nếu thất bại).</returns>
        // Hỏi đáp: Công thức tiền thưởng? → vàng = max(1, round(giá món × 1.5 nếu Thương nhân × chất lượng [Perfect 1.25 / Good 1 / Worst 0.5])),
        // tip = vàng × tipPercent (20%) nếu món không Worst và kiên nhẫn còn >= tipPatienceThreshold (50%), tức phục vụ nhanh được thưởng.
        public ServeOutcome TryServe(ItemData dish, int fromSlot = -1)
        {
            var outcome = new ServeOutcome();
            if (State != CustomerState.Waiting)
            {
                outcome.result = ServeResult.NotWaiting;
                return outcome;
            }
            if (dish != order.dish)
            {
                outcome.result = ServeResult.WrongDish;
                return outcome;
            }
            // Đọc chất lượng món TRƯỚC khi lấy ra khỏi hòm đồ (sau khi lấy, ô có thể đã trống)
            var inventory = PlayerInventory.Instance;
            DishQuality dishQuality = DishQuality.Good;
            if (inventory != null)
            {
                if (fromSlot >= 0 && fromSlot < inventory.SlotCount && !inventory.Slots[fromSlot].IsEmpty)
                {
                    dishQuality = inventory.Slots[fromSlot].quality;
                }
                else
                {
                    // Không chỉ định ô: lấy chất lượng của ô đầu tiên chứa món này
                    for (int i = 0; i < inventory.SlotCount; i++)
                    {
                        if (!inventory.Slots[i].IsEmpty && inventory.Slots[i].item == dish)
                        {
                            dishQuality = inventory.Slots[i].quality;
                            break;
                        }
                    }
                }
            }

            // Trừ món khỏi hòm đồ trước khi trả tiền: không có món thì không có tiền (tránh nhận vàng "ảo")
            bool removed = inventory != null && (fromSlot >= 0 ? inventory.TryRemoveAt(fromSlot, 1) : inventory.TryRemove(dish, 1));
            if (!removed)
            {
                outcome.result = ServeResult.DishNotInInventory;
                return outcome;
            }

            // Áp dụng quy tắc GDD Mục 3.2.2: Thương nhân trả x1.5 giá và +/-5 Rep; Dân làng +/-3 Rep
            bool isMerchant = profile != null && !string.IsNullOrEmpty(profile.displayName)
                && (profile.displayName.IndexOf("Thương nhân", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || profile.displayName.IndexOf("Merchant", System.StringComparison.OrdinalIgnoreCase) >= 0);

            // Hệ số vàng: Thương nhân x1.5; chất lượng Perfect x1.25, Good x1, Worst x0.5
            float merchantMult = isMerchant ? 1.5f : 1.0f;
            float qualityGoldMult = dishQuality == DishQuality.Perfect ? 1.25f : (dishQuality == DishQuality.Worst ? 0.5f : 1.0f);
            // Danh tiếng cộng/trừ thêm theo chất lượng: Perfect +5/+3, Worst -5/-3 (Thương nhân/Dân làng), Good 0
            int qualityRepDelta = dishQuality == DishQuality.Perfect
                ? (isMerchant ? 5 : 3)
                : (dishQuality == DishQuality.Worst ? (isMerchant ? -5 : -3) : 0);

            outcome.result = ServeResult.Served;
            // Ít nhất 1 vàng để món giá thấp + Worst không bị làm tròn về 0
            outcome.gold = Mathf.Max(1, Mathf.RoundToInt(order.goldPrice * merchantMult * qualityGoldMult));
            outcome.tip = (dishQuality != DishQuality.Worst && PatienceRatio >= tipPatienceThreshold)
                ? Mathf.RoundToInt(outcome.gold * tipPercent)
                : 0;
            // Món Worst: mất phần danh tiếng gốc của món, chỉ còn phần bị trừ; món khác: danh tiếng gốc + phần thưởng chất lượng
            outcome.reputation = dishQuality == DishQuality.Worst
                ? qualityRepDelta
                : order.reputation + qualityRepDelta;

            if (PlayerWallet.Instance != null)
            {
                PlayerWallet.Instance.AddGold(outcome.gold + outcome.tip);
                PlayerWallet.Instance.AddReputation(outcome.reputation);
            }

            var sound = DungeonEater.Core.SoundManager.Instance;
            if (sound != null)
            {
                if (dishQuality == DishQuality.Worst) sound.PlayCustomerAngry();
                else sound.PlayServeSuccess();
                sound.PlayCoin();
            }

            // Chuyển trạng thái Waiting -> Eating: ăn trong eatDuration giây (config 4s) rồi tự ra về
            State = CustomerState.Eating;
            eatTimer = eatDuration;
            bubble.Hide();
            table.ShowDish(dish);
            if (profile.eatingSprite != null) body.sprite = profile.eatingSprite;

            string qualTag = DishQualityHelper.Label(dishQuality).ToUpperInvariant();
            string tipText = outcome.tip > 0 ? $" (+{outcome.tip} boa)" : "";
            string repText = outcome.reputation >= 0 ? $"+{outcome.reputation}" : outcome.reputation.ToString();
            FloatingText.Spawn(
                bubble.transform.position,
                $"[{qualTag}] +{outcome.gold + outcome.tip} vàng{tipText}\n{repText} danh tiếng",
                DishQualityHelper.Color(dishQuality));

            if (shift != null) shift.NotifyServed(this, outcome);
            return outcome;
        }

        // Nhận diện Thương nhân theo tên hiển thị (tiếng Việt hoặc tiếng Anh); dùng cho hệ số tụt kiên nhẫn của nâng cấp "Không gian quán"
        private bool IsMerchant => profile != null && !string.IsNullOrEmpty(profile.displayName)
            && (profile.displayName.IndexOf("Thương nhân", System.StringComparison.OrdinalIgnoreCase) >= 0
                || profile.displayName.IndexOf("Merchant", System.StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary>Hết kiên nhẫn: trừ danh tiếng (đã giảm theo nâng cấp), đổi màu đỏ, hiện chữ "Bực mình!", báo Shift rồi ra về.</summary>
        private void LeaveAngry()
        {
            // Nâng cấp nội thất (Bảng 7.6): Lò nướng / Quầy thu ngân giảm Danh tiếng bị trừ khi khách bỏ về
            // Phạt thực = round(phạt gốc (config 3) × hệ số nâng cấp 0..1); hàm chỉ chạy 1 lần/khách vì sau đó chuyển sang Leaving
            int basePenalty = angryReputationPenalty;
            angryReputationPenalty = Mathf.RoundToInt(basePenalty * DungeonEater.TranHuuHau.Upgrade.UpgradeSystem.AngryPenaltyMultiplier);
            if (PlayerWallet.Instance != null) PlayerWallet.Instance.AddReputation(-angryReputationPenalty);

            var sound = DungeonEater.Core.SoundManager.Instance;
            if (sound != null) sound.PlayCustomerAngry();

            body.color = new Color(1f, 0.65f, 0.6f);
            FloatingText.Spawn(bubble.transform.position, $"Bực mình!\n-{angryReputationPenalty} danh tiếng", new Color(1f, 0.4f, 0.35f));
            if (shift != null) shift.NotifyAngry(this, angryReputationPenalty);
            StartLeaving();
        }

        /// <summary>Chuyển sang Leaving: ẩn bong bóng, trả bàn ngay (khách mới có thể được xếp vào) và đi theo đường ra.</summary>
        private void StartLeaving()
        {
            State = CustomerState.Leaving;
            bubble.Hide();
            table.Release(this);

            path.Clear();
            path.AddRange(exitPath);
            pathIndex = 0;
        }

        private void UpdateSorting()
        {
            if (body == null) return;
            // Y-sort: y càng thấp (càng gần màn hình) thì order càng lớn -> vẽ đè lên vật ở phía sau
            body.sortingOrder = SortBase + Mathf.RoundToInt(-transform.position.y * SortPrecision);
        }

        private void OnDestroy()
        {
            // Phòng trường hợp khách bị hủy giữa chừng (đổi scene...) mà chưa StartLeaving: không để bàn bị giữ mãi
            if (table != null) table.Release(this);
        }
    }
}
