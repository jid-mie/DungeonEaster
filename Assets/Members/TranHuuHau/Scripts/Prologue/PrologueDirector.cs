using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using DungeonEater.Session;
using DungeonEater.TranHuuHau.Inventory;
using DungeonEater.TranHuuHau.NPC;
using DungeonEater.TranHuuHau.Player;
using DungeonEater.TranHuuHau.UI;

namespace DungeonEater.TranHuuHau.Prologue
{
    /// <summary>
    /// Cutscene mở đầu khi bấm CHƠI MỚI (Dungeon Eater.md mục 2.3 + Story_Prologue_Comic):
    ///  [Dungeon] 1. Tỉnh dậy trong bóng tối  → 2. Nhặt Kiếm & Cung → 3. Nhặt đồ ăn trong hầm ngục → 4. Tìm lối ra (cổng "Thoát về Làng")
    ///  [Làng]    5. Mang đồ ăn cho 3 dân làng (không ai đủ tiền mua) → 6. Trưởng làng Godwin tới đề nghị đổi căn nhà hoang
    ///            → 7. Đồng ý → căn nhà thành quán ăn → sang Restaurant_Hien, Ngày 1 bắt đầu như bình thường.
    /// Tiến độ lưu trong GameSessionManager.Data (prologueCompleted / prologueStage) nên đi qua lại giữa scene vẫn đúng bước.
    /// </summary>
    public class PrologueDirector : MonoBehaviour
    {
        public const string DungeonScene = "Dungeon";
        public const string VillageScene = "Village_Hau";
        public const string RestaurantScene = "Restaurant_Hien";

        private enum Stage
        {
            WakeUp = 0,
            TakeWeapons = 1,
            TakeFood = 2,
            ExitDungeon = 3,
            FeedVillagers = 4,
            ElderOffer = 5,
        }

        private const int VillagersToFeed = 3;

        private static PrologueDirector instance;
        private readonly HashSet<string> fedVillagers = new HashSet<string>();
        private bool elderSceneRunning;

        private static readonly string[] FoodItemIds = { "monster_meat", "cave_mushroom" };

        // ============================== TRẠNG THÁI ==============================

        public static bool IsActive
        {
            get
            {
                var session = GameSessionManager.Instance;
                return session != null && !session.Data.prologueCompleted;
            }
        }

        private static Stage CurrentStage
        {
            get => (Stage)(GameSessionManager.Instance != null ? GameSessionManager.Instance.Data.prologueStage : 0);
            set { if (GameSessionManager.Instance != null) GameSessionManager.Instance.Data.prologueStage = (int)value; }
        }

        /// <summary>Gọi từ màn hình tiêu đề khi bấm CHƠI MỚI: bắt đầu game ở hầm ngục và chạy cutscene mở đầu.</summary>
        public static void StartNewGameWithPrologue()
        {
            var session = GameSessionManager.Instance;
            if (session == null) return;
            StartNewGameWithPrologue(session.ActiveSlotIndex);
        }

        public static void StartNewGameWithPrologue(int slotIndex)
        {
            var session = GameSessionManager.Instance;
            if (session == null) return;
            session.StartNewGameInSlot(slotIndex, DungeonScene, "Floor1_Start");
            session.Data.prologueCompleted = false;
            session.Data.prologueStage = (int)Stage.WakeUp;
            session.SaveToDisk();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject("PrologueDirector");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PrologueDirector>();
        }

        private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= HandleSceneLoaded;

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopAllCoroutines();
            VillageNPC.InteractOverride = null;
            elderSceneRunning = false;

            if (!IsActive)
            {
                // Đảm bảo không còn khóa vũ khí sót lại khi chơi bình thường
                HunterPlayer.SwordUnlocked = true;
                HunterPlayer.BowUnlocked = true;
                if (PrologueOverlayUI.Instance != null)
                {
                    PrologueOverlayUI.Instance.SetObjective("");
                    PrologueOverlayUI.Instance.FadeOutIfBlack(1.2f);
                }
                return;
            }

            if (scene.name == DungeonScene) StartCoroutine(RunDungeon());
            else if (scene.name == VillageScene) StartCoroutine(RunVillage());
        }

        // ============================== HẦM NGỤC ==============================

        private IEnumerator RunDungeon()
        {
            var ui = PrologueOverlayUI.Ensure();
            if (CurrentStage <= Stage.WakeUp) ui.SetBlack(1f);

            // Chờ GameSessionManager đặt nhân vật vào điểm Floor1_Start
            yield return new WaitForSeconds(0.4f);

            var hunter = FindObjectOfType<HunterPlayer>();
            if (hunter == null) yield break;

            var portals = FindObjectsOfType<ScenePortalTrigger>();
            SetPortalsEnabled(portals, CurrentStage >= Stage.ExitDungeon);

            // Tỉnh dậy dưới gốc cây giữa Tầng 1 thay vì ngay cổng ra (Floor1_Start nằm sát cổng "Thoát về Làng"),
            // rồi phải đi một mạch xuống phía Nam: hành lang (đồ ăn) → sảnh lớn → hành lang cổng ra.
            if (CurrentStage < Stage.ExitDungeon) TeleportHunter(hunter, WakePoint);
            Vector3 start = hunter.transform.position;

            if (CurrentStage <= Stage.WakeUp)
            {
                SetHunterControl(hunter, false);
                yield return ui.ShowStoryCard(LoadPanel(1),
                    "Bóng tối... Lạnh buốt...",
                    "Mình là ai? Tại sao lại nằm ở nơi này?",
                    "Bụng đói cồn cào, cổ họng khô khốc...");
                yield return ui.Fade(1f, 0f, 1.2f);
                yield return ui.Say("???", "Có thứ gì đó lấp lánh trên sàn... Một thanh kiếm và một cây cung?",
                    "Nơi này đầy quái vật. Phải cầm vũ khí lên trước đã!");
                SetHunterControl(hunter, true);
                CurrentStage = Stage.TakeWeapons;
            }
            else
            {
                ui.SetBlack(0f);
            }

            // --- Nhặt Kiếm & Cung ---
            if (CurrentStage == Stage.TakeWeapons)
            {
                HunterPlayer.SwordUnlocked = false;
                HunterPlayer.BowUnlocked = false;
                int taken = 0;
                ui.SetObjective("Nhặt vũ khí dưới sàn (0/2)");

                ProloguePickup.Spawn(start + new Vector3(-1.4f, 0.6f, 0f), LoadIcon("Upgrade_Sword"), "Kiếm", 0.9f, hunter.transform, () =>
                {
                    HunterPlayer.SwordUnlocked = true;
                    taken++;
                    ui.SetObjective($"Nhặt vũ khí dưới sàn ({taken}/2)");
                    ui.Toast("Đã nhặt KIẾM", "[Chuột trái]/[J] chém liên hoàn  ·  [Chuột phải]/[K] chém mạnh  ·  [E] lốc xoáy. Cảm giác quen tay lạ thường...");
                });
                ProloguePickup.Spawn(start + new Vector3(1.4f, 0.6f, 0f), LoadIcon("Upgrade_Bow"), "Cung", 0.9f, hunter.transform, () =>
                {
                    HunterPlayer.BowUnlocked = true;
                    taken++;
                    ui.SetObjective($"Nhặt vũ khí dưới sàn ({taken}/2)");
                    ui.Toast("Đã nhặt CUNG", "[Q] đổi sang cung  ·  [Chuột trái] bắn nhanh  ·  giữ [Chuột phải] để bắn tụ lực  ·  [E] tên xuyên thấu.");
                });

                while (taken < 2) yield return null;
                yield return new WaitForSeconds(1.5f);
                CurrentStage = Stage.TakeFood;
            }
            HunterPlayer.SwordUnlocked = true;
            HunterPlayer.BowUnlocked = true;

            // --- Nhặt đồ ăn trong hầm ngục ---
            if (CurrentStage == Stage.TakeFood)
            {
                bool gotFood = false;
                ui.SetObjective("Có mùi thơm lạ từ hành lang phía Nam... Đi xuống nhặt đồ ăn");
                yield return ui.Say("???", "Mùi gì thơm thế nhỉ? Hình như là thịt quái và nấm hang... ở hành lang phía dưới kia.");

                var foodIcon = GameSessionManager.Instance != null ? GameSessionManager.Instance.GetIcon("monster_meat") : null;
                ProloguePickup.Spawn(FoodPoint, foodIcon, "Đồ ăn hầm ngục", 0.8f, hunter.transform, () => gotFood = true);
                while (!gotFood) yield return null;

                GiveDungeonFood();
                SetHunterControl(hunter, false);
                yield return ui.Fade(0f, 1f, 0.6f);
                yield return ui.ShowStoryCard(LoadPanel(2),
                    "Thịt quái nướng trên lửa... thơm đến lạ!",
                    "Nguyên liệu trong hầm ngục ngon hơn mình tưởng. Phải mang chúng ra ngoài!");
                yield return ui.Fade(1f, 0f, 0.8f);
                SetHunterControl(hunter, true);
                CurrentStage = Stage.ExitDungeon;
            }

            // --- Tìm lối ra ---
            SetPortalsEnabled(portals, true);
            ui.SetObjective("Đi xuống phía Nam qua sảnh lớn, tới cổng \"Thoát về Làng\" nhấn [F]");
        }

        // Toạ độ trong scene Dungeon (Tầng 1): phòng có cây ở giữa bản đồ và hành lang dẫn xuống sảnh lớn.
        private static readonly Vector3 WakePoint = new Vector3(1.9f, 30.2f, 0f);
        private static readonly Vector3 FoodPoint = new Vector3(1.9f, 12f, 0f);

        private static void TeleportHunter(HunterPlayer hunter, Vector3 pos)
        {
            pos.z = hunter.transform.position.z;
            var rb = hunter.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.position = pos;
            }
            hunter.transform.position = pos;
            Physics2D.SyncTransforms();

            // Camera nhảy theo luôn, không trượt dài qua nửa bản đồ
            var cam = Camera.main;
            if (cam != null) cam.transform.position = new Vector3(pos.x, pos.y, cam.transform.position.z);
        }

        private static void GiveDungeonFood()
        {
            var session = GameSessionManager.Instance;
            var inv = FindObjectOfType<NguyenVanHai.UI.DungeonInventoryUI>();
            foreach (var id in FoodItemIds)
            {
                string name = id == "monster_meat" ? "Thịt quái dã thú" : "Nấm hang sâu";
                var icon = session != null ? session.GetIcon(id) : null;
                if (inv != null) inv.AddItem(id, name, 3, icon);
                else if (session != null) AddToSession(session, id, name, 3);
            }
        }

        private static void AddToSession(GameSessionManager session, string id, string name, int count)
        {
            var slots = session.Data.bagSlots;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == null || slots[i].IsEmpty)
                {
                    session.SetBagSlot(i, id, name, count);
                    return;
                }
            }
        }

        private static void SetPortalsEnabled(ScenePortalTrigger[] portals, bool enabled)
        {
            foreach (var p in portals) if (p != null) p.enabled = enabled;
        }

        private static void SetHunterControl(HunterPlayer hunter, bool enabled)
        {
            if (hunter == null) return;
            hunter.enabled = enabled;
            var rb = hunter.GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;
        }

        // ============================== LÀNG ==============================

        private IEnumerator RunVillage()
        {
            var ui = PrologueOverlayUI.Ensure();
            if (CurrentStage <= Stage.ExitDungeon) ui.SetBlack(1f);
            yield return new WaitForSeconds(0.4f);

            var player = FindObjectOfType<VillagePlayerController>();
            var portals = FindObjectsOfType<ScenePortalTrigger>();
            SetPortalsEnabled(portals, false);   // chưa cho quay lại hầm ngục / vào quán khi chưa xong mở đầu

            if (CurrentStage <= Stage.ExitDungeon)
            {
                SetVillageControl(player, false);
                yield return ui.ShowStoryCard(LoadPanel(3),
                    "Bước ra ánh sáng...",
                    "Ngay cạnh hầm ngục là một ngôi làng nhỏ hẻo lánh: làng Londo.");
                yield return ui.Fade(1f, 0f, 1.2f);
                yield return ui.Say("???", "Dân làng trông gầy gò quá... Có lẽ họ cần đồ ăn hơn ai hết.",
                    "Mình sẽ mang số nguyên liệu nhặt được trong hầm ngục cho họ xem.");
                SetVillageControl(player, true);
                CurrentStage = Stage.FeedVillagers;
            }
            else
            {
                ui.SetBlack(0f);
            }

            fedVillagers.Clear();
            UpdateVillageObjective(ui);
            VillageNPC.InteractOverride = HandleVillagerInteract;

            if (CurrentStage >= Stage.ElderOffer) StartCoroutine(RunElderScene());
        }

        private void UpdateVillageObjective(PrologueOverlayUI ui)
        {
            ui.SetObjective($"Mang đồ ăn từ hầm ngục cho dân làng ({fedVillagers.Count}/{VillagersToFeed})  ·  [E] nói chuyện");
        }

        private bool HandleVillagerInteract(VillageNPC npc)
        {
            var dialogue = VillageDialogueUI.Instance;
            if (dialogue == null || elderSceneRunning) return true;

            bool isElder = npc.NpcName.Contains("Godwin");
            if (isElder)
            {
                dialogue.StartDialogue(npc.NpcName, npc.RoleTitle, npc.Portrait, new[] { "Hửm? Một gương mặt lạ... Ta đang bận, cậu cứ đi chào hỏi dân làng trước đã." });
                return true;
            }

            if (CurrentStage != Stage.FeedVillagers || fedVillagers.Contains(npc.name))
            {
                dialogue.StartDialogue(npc.NpcName, npc.RoleTitle, npc.Portrait, new[] { "Cảm ơn cậu đã cho tôi ngửi thử... Tiếc là tôi thật sự không có tiền." });
                return true;
            }

            fedVillagers.Add(npc.name);
            dialogue.StartDialogue(npc.NpcName, npc.RoleTitle, npc.Portrait, VillagerLines(npc.NpcName));
            StartCoroutine(AfterVillagerDialogue());
            return true;
        }

        private IEnumerator AfterVillagerDialogue()
        {
            var dialogue = VillageDialogueUI.Instance;
            while (dialogue != null && dialogue.IsOpen) yield return null;

            var ui = PrologueOverlayUI.Ensure();
            UpdateVillageObjective(ui);
            if (fedVillagers.Count >= VillagersToFeed && CurrentStage == Stage.FeedVillagers)
            {
                CurrentStage = Stage.ElderOffer;
                yield return new WaitForSeconds(0.5f);
                yield return ui.Say("???", "Ai cũng thèm, nhưng chẳng ai đủ tiền mua... Ngôi làng này nghèo thật.");
                StartCoroutine(RunElderScene());
            }
        }

        private static string[] VillagerLines(string name)
        {
            if (name.Contains("Sam")) return new[] { "Thịt quái à? Thơm lừng thế này cơ!", "Nhưng cánh đồng nhà tôi chết khô cả rồi... tôi chẳng còn đồng nào để trả cậu đâu." };
            if (name.Contains("Nana")) return new[] { "Ôi chao, mùi nấm thơm quá cháu ơi!", "Tiếc là bà già này không có tiền mua đâu. Từ khi cái hầm ngục xuất hiện, làng ta đói khổ lắm." };
            if (name.Contains("Leaf")) return new[] { "Oaa! Anh ơi cho em ngửi tí... thơm quá!", "Mẹ bảo nhà mình hết tiền rồi... Em đói lắm." };
            if (name.Contains("Gam")) return new[] { "Nguyên liệu mang ra từ hầm ngục? Cậu gan thật đấy.", "Ta từng là thợ rèn, nhưng giờ chẳng ai đặt rèn gì nữa. Ta không trả nổi đâu." };
            if (name.Contains("Ana")) return new[] { "Ước gì tôi mua được để nấu cho thằng Vincent một bữa no...", "Nhưng túi tôi trống rỗng. Xin lỗi cậu." };
            if (name.Contains("Vincent")) return new[] { "Anh vừa từ hầm ngục ra thật à? Ngầu quá!", "Nhưng nhà em không có tiền đâu... Bố bảo phải tiết kiệm." };
            if (name.Contains("Dam")) return new[] { "Ta gác cổng làng bao năm, chưa thấy ai mang đồ ăn ngon thế này ra khỏi hầm ngục!", "Tiếc là ta không trả nổi. Cả làng này chẳng ai trả nổi đâu." };
            if (name.Contains("Sana")) return new[] { "Thứ nấm này... có thể sắc thành thuốc bổ đấy.", "Nhưng tôi chẳng có gì để đổi với cậu cả." };
            if (name.Contains("Vini")) return new[] { "(Nép sau lưng mẹ)... Thơm quá...", "...Nhưng nhà em không có tiền..." };
            return new[] { "Đồ ăn từ hầm ngục à? Thơm thật!", "Nhưng tôi không có tiền để mua đâu..." };
        }

        // ============================== TRƯỞNG LÀNG ==============================

        private IEnumerator RunElderScene()
        {
            if (elderSceneRunning) yield break;
            elderSceneRunning = true;

            var ui = PrologueOverlayUI.Ensure();
            ui.SetObjective("");
            var player = FindObjectOfType<VillagePlayerController>();
            VillageNPC elder = null;
            foreach (var npc in FindObjectsOfType<VillageNPC>()) if (npc.NpcName.Contains("Godwin")) elder = npc;

            SetVillageControl(player, false);

            Vector3 elderHome = elder != null ? elder.transform.position : Vector3.zero;
            if (elder != null && player != null)
            {
                // Trưởng làng tìm tới chỗ người chơi
                Vector3 p = player.transform.position;
                Vector3 from = p + new Vector3(4.8f, 0.1f, 0f);
                Vector3 to = p + new Vector3(1.4f, 0.1f, 0f);
                elder.transform.position = from;
                yield return ui.Say("???", "Có ai đang đi tới...");
                while (Vector3.Distance(elder.transform.position, to) > 0.02f)
                {
                    elder.transform.position = Vector3.MoveTowards(elder.transform.position, to, 1.6f * Time.deltaTime);
                    yield return null;
                }
            }

            var dialogue = VillageDialogueUI.Instance;
            string elderName = elder != null ? elder.NpcName : "Trưởng làng Godwin";
            string elderRole = elder != null ? elder.RoleTitle : "Lão trưởng làng Londo";
            Sprite portrait = elder != null ? elder.Portrait : null;

            yield return Talk(dialogue, elderName, elderRole, portrait, new[]
            {
                "Này chàng trai lạ mặt! Ta là Godwin, trưởng làng Londo.",
                "Dân làng kể cậu mang ra từ hầm ngục toàn những nguyên liệu thơm ngon chưa từng thấy.",
                "Từ khi hầm ngục xuất hiện, âm khí làm ruộng vườn chết khô. Chẳng ai trong làng còn tiền mà mua đâu.",
                "Thế này nhé: ở rìa làng có một căn nhà hoang. Ta đổi căn nhà đó lấy số nguyên liệu của cậu.",
                "Cậu có thể mở một quán ăn, nấu món từ hầm ngục để cứu đói cho dân làng. Cậu thấy sao?"
            });

            bool accepted = false;
            while (!accepted)
            {
                int choice = -1;
                yield return ui.Choose("Đổi toàn bộ nguyên liệu hầm ngục lấy căn nhà hoang của Trưởng làng?",
                    new[] { "ĐỒNG Ý", "ĐỂ TÔI NGHĨ ĐÃ" }, c => choice = c);
                if (choice == 0) accepted = true;
                else yield return Talk(dialogue, elderName, elderRole, portrait, new[] { "Ta hiểu... Nhưng trời sắp tối rồi, cậu cũng cần một chỗ để ngả lưng đấy." });
            }

            RemoveFoodFromVillageInventory();
            yield return Talk(dialogue, elderName, elderRole, portrait, new[]
            {
                "Tuyệt lắm! Đây là chìa khóa. Từ hôm nay, căn nhà hoang là quán ăn của cậu!",
                "Hãy nấu thật ngon nhé. Cả làng Londo trông cậy vào cậu đấy."
            });

            yield return ui.Fade(0f, 1f, 0.8f);
            if (elder != null) elder.transform.position = elderHome;
            yield return ui.ShowStoryCard(LoadPanel(4),
                "Một hành trình mới bắt đầu từ sự tin tưởng.",
                "Căn nhà hoang trở thành QUÁN ĂN của bạn.",
                "Săn nguyên liệu trong hầm ngục → Nấu món → Phục vụ thực khách → Nâng cấp quán!");

            Complete();
            ui.SetBlack(1f);   // giữ màn đen, sẽ tự mờ đi khi Restaurant_Hien tải xong (HandleSceneLoaded)
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.TransitionToScene(RestaurantScene, "Bed", GameDayPhase.AfternoonBreak);
            }
            else
            {
                yield return ui.Fade(1f, 0f, 1f);
            }
        }

        private static IEnumerator Talk(VillageDialogueUI dialogue, string name, string role, Sprite portrait, string[] lines)
        {
            if (dialogue == null)
            {
                yield return PrologueOverlayUI.Ensure().Say(name, lines);
                yield break;
            }
            dialogue.StartDialogue(name, role, portrait, lines);
            yield return null;
            while (dialogue.IsOpen) yield return null;
        }

        private static void RemoveFoodFromVillageInventory()
        {
            var inv = VillageInventory.Instance;
            if (inv == null) return;
            for (int i = 0; i < inv.Slots.Count; i++)
            {
                var slot = inv.Slots[i];
                if (slot == null || slot.IsEmpty) continue;
                if (System.Array.IndexOf(FoodItemIds, slot.item.id) >= 0) inv.RemoveItem(i, slot.count);
            }
        }

        private static void Complete()
        {
            var session = GameSessionManager.Instance;
            if (session != null)
            {
                session.Data.prologueCompleted = true;
                session.Data.prologueStage = 99;
                // Lưu ngay khi nhận quán: trước đây phải ngủ hết Ngày 1 mới có save,
                // thoát giữa chừng là "Tiếp tục" bị khóa và phải xem lại cả phần mở đầu.
                // Ngày 1 đã đi hầm ngục trong phần mở đầu → tới quán là buổi chiều, mở quán được ngay (hướng dẫn nấu ăn)
                session.Data.currentPhase = GameDayPhase.AfternoonBreak;
                session.SaveToDisk();
            }
            VillageNPC.InteractOverride = null;
            HunterPlayer.SwordUnlocked = true;
            HunterPlayer.BowUnlocked = true;
            if (PrologueOverlayUI.Instance != null) PrologueOverlayUI.Instance.SetObjective("");
        }

        private static void SetVillageControl(VillagePlayerController player, bool enabled)
        {
            if (player == null) return;
            player.enabled = enabled;
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;
            var anim = player.GetComponent<Animator>();
            if (anim != null && !enabled)
            {
                foreach (var p in anim.parameters)
                    if (p.type == AnimatorControllerParameterType.Bool && (p.name == "IsMoving" || p.name == "isMoving")) anim.SetBool(p.nameHash, false);
            }
        }

        // ============================== ASSET ==============================

        private static Sprite LoadPanel(int index) => Resources.Load<Sprite>("Prologue/Prologue_Panel_" + index);
        private static Sprite LoadIcon(string name) => Resources.Load<Sprite>("UpgradeIcons/" + name);
    }
}
