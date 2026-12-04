using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DungeonEater.Session;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.Prologue;

namespace DungeonEater.Tutorial
{
    /// <summary>
    /// Hướng dẫn nấu ăn &amp; phục vụ, tự chạy ở Quán vào Ngày 1 (ngay sau phần mở đầu):
    ///  0. Trưởng làng tặng gói nguyên liệu đủ cho cả ngày đầu.
    ///  1. Mở hòm đồ [I]  →  2. Tới bếp bấm [F]  →  3. Nấu 2 món (minigame canh kim)
    ///  4. Mở quán ở quầy thu ngân  →  5. Giao món cho vị khách đầu tiên  →  hết ca thì lên giường ngủ.
    /// Có mũi tên nảy phía trên đồ vật cần tới, bảng nhiệm vụ ở trên màn hình, giữ [Tab] để bỏ qua.
    /// Tiến độ lưu trong save (tavernTutorialDone / tavernTutorialItemsGiven).
    /// </summary>
    public class TavernTutorial : MonoBehaviour
    {
        private const string Godwin = "Trưởng làng Godwin";
        private const int TotalSteps = 5;
        private const int DishesToCook = 2;

        // Gói nguyên liệu ngày đầu (nguyên liệu Tầng 1, GDD Mục 7.1): đủ 7 Xúp Nấm Dạ Quang (2 Nấm + 1 Xương)
        // và 5 Thạch Slime Mềm (3 Chất nhầy) = 12 món
        private static readonly (string id, string name, int count)[] StarterPack =
        {
            ("cave_mushroom", "Nấm hang phát quang", 5), ("cave_mushroom", "Nấm hang phát quang", 5), ("cave_mushroom", "Nấm hang phát quang", 4),
            ("bone_fragment", "Mẩu xương vụn", 5), ("bone_fragment", "Mẩu xương vụn", 2),
            ("slime_gel", "Chất nhầy dẻo", 5), ("slime_gel", "Chất nhầy dẻo", 5), ("slime_gel", "Chất nhầy dẻo", 5),
        };

        private Coroutine routine;
        private GameObject panel;
        private Text stepText;
        private Text bodyText;
        private Text skipText;
        private Transform arrow;
        private Transform arrowTarget;
        private float arrowHeight = 1.35f;
        private float skipHold;
        private bool skipped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("[TavernTutorial]");
            DontDestroyOnLoad(go);
            go.AddComponent<TavernTutorial>();
        }

        private void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private static bool IsTavern(string scene) => !string.IsNullOrEmpty(scene) && scene.ToLowerInvariant().Contains("restaurant");

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            if (routine != null) StopCoroutine(routine);
            routine = null;
            HideUI();

            var session = GameSessionManager.Instance;
            if (!IsTavern(scene.name) || session == null || session.Data == null) return;
            var d = session.Data;
            if (!d.prologueCompleted || d.tavernTutorialDone || d.currentDay != 1) return;

            // Tặng nguyên liệu ngay trong frame này: TavernSessionBridge nạp hòm đồ Quán ở frame sau
            if (!d.tavernTutorialItemsGiven)
            {
                GiveStarterPack(session);
                d.tavernTutorialItemsGiven = true;
            }
            routine = StartCoroutine(Run());
        }

        private static void GiveStarterPack(GameSessionManager session)
        {
            var bag = session.Data.bagSlots;
            foreach (var (id, name, count) in StarterPack)
            {
                var slot = bag.Find(s => s.IsEmpty);
                if (slot == null)
                {
                    slot = new SessionItemSlot();
                    bag.Add(slot);
                }
                slot.itemId = id;
                slot.displayName = name;
                slot.count = count;
            }
        }

        // ================================================================== kịch bản

        private IEnumerator Run()
        {
            skipped = false;
            yield return new WaitForSecondsRealtime(1.4f); // chờ fade-in + hòm đồ được nạp
            var ui = PrologueOverlayUI.Ensure();
            var player = FindObjectOfType<ChiefPlayer>();

            SetPlayerControl(player, false);
            yield return ui.Say(Godwin,
                "Chào mừng tới QUÁN ĂN của cậu! Từ hôm nay nơi này giao cho cậu đấy.",
                "Ta đã để sẵn trong hòm đồ ít Nấm hang phát quang, Mẩu xương vụn và Chất nhầy dẻo — đủ nấu Xúp Nấm Dạ Quang và Thạch Slime Mềm để cậu bán cả ngày hôm nay.",
                "Để ta chỉ cậu cách nấu ăn và phục vụ thực khách nhé!");
            SetPlayerControl(player, true);
            BuildUI();

            // 1. Hòm đồ
            Show(1, "Bấm <b>[I]</b> để mở <b>Hòm đồ</b> và xem nguyên liệu vừa được tặng.");
            yield return WaitFor(() => TavernUI.Instance != null && TavernUI.Instance.IsInventoryOpen, 25f);
            if (skipped) { Finish(false); yield break; }

            // 2. Bếp
            var stove = FindObjectOfType<CookingStation>();
            Point(stove != null ? stove.transform : null);
            Show(2, "Đóng hòm đồ, đi tới <b>BẾP</b> (theo mũi tên), quay mặt vào bếp và bấm <b>[F]</b>.");
            yield return WaitFor(() => TavernUI.Instance != null && TavernUI.Instance.IsCookingOpen);
            if (skipped) { Finish(false); yield break; }
            Point(null);

            // 3. Nấu
            int startDishes = CountDishes();
            while (!skipped)
            {
                int made = Mathf.Max(0, CountDishes() - startDishes);
                Show(3, $"Nấu <b>{DishesToCook} món</b> bất kỳ  <color=#FFD54A><b>({Mathf.Min(made, DishesToCook)}/{DishesToCook})</b></color>\n\n" +
                        "• Chọn món ở cột trái\n• Bấm nút <b>NẤU</b>\n" +
                        "• Kim chạy qua lại: bấm <b>[Space]</b> khi kim nằm trong <b>vùng giữa</b> để được món <b>HOÀN HẢO</b> (bán đắt hơn).");
                if (made >= DishesToCook) break;
                if (TavernUI.Instance != null && !TavernUI.Instance.IsCookingOpen && made == 0 && stove != null)
                {
                    Point(stove.transform); // lỡ đóng bảng nấu → chỉ lại bếp
                }
                else Point(null);
                yield return null;
            }
            if (skipped) { Finish(false); yield break; }

            // 4. Mở quán
            var register = FindObjectOfType<DungeonEater.Session.CashRegisterTrigger>();
            Point(register != null ? register.transform : null);
            Show(4, "Ngon tuyệt! Món nấu xong nằm ở thanh <b>ô nhanh 1–5</b> dưới màn hình.\n\n" +
                    "Bấm <b>[Esc]</b> đóng bảng nấu, đi tới <b>QUẦY THU NGÂN</b> (theo mũi tên) và bấm <b>[F]</b> để <b>mở quán</b>.");
            yield return WaitFor(() => TavernShift.Instance != null && TavernShift.Instance.IsRunning);
            if (skipped) { Finish(false); yield break; }
            Point(null);

            // 5. Phục vụ
            while (!skipped && TavernShift.Instance != null && TavernShift.Instance.ServedCount < 1)
            {
                var waiting = FindWaitingCustomer();
                Point(waiting != null ? waiting.transform : null, 2.6f); // cao hơn bong bóng gọi món
                Show(5, "Khách vào chọn bàn và gọi món (bong bóng trên đầu khách). Đừng để khách chờ lâu!\n\n" +
                        "Đến bàn khách (theo mũi tên), quay mặt vào khách và bấm <b>[F]</b> để giao món, hoặc bấm phím <b>1–5</b> giao nhanh món ở ô đó.");
                yield return new WaitForSecondsRealtime(0.25f);
            }
            if (skipped) { Finish(false); yield break; }
            Point(null);

            Finish(true);
            yield return ui.Say(Godwin,
                "Tuyệt vời! Cậu đã phục vụ vị khách đầu tiên!",
                "Cứ thế phục vụ hết ca. Hết ca (hoặc muốn nghỉ sớm) thì tới quầy thu ngân đóng quán, rồi lên GIƯỜNG ngủ để lưu game.",
                "Ngày mai: buổi sáng vào HẦM NGỤC săn thêm nguyên liệu, buổi chiều về mở quán. Chúc cậu buôn may bán đắt!");

            // Nhắc ngủ sau khi hết ca
            var shift = TavernShift.Instance;
            while (shift != null && shift.IsRunning) yield return new WaitForSecondsRealtime(0.5f);
            var session = GameSessionManager.Instance;
            if (session != null && session.Data.currentDay == 1)
            {
                var bed = FindObjectOfType<DungeonEater.Session.BedSleepTrigger>();
                BuildUI();
                Point(bed != null ? bed.transform : null);
                ShowFree("Hết ca!", "Lên <b>GIƯỜNG</b> (theo mũi tên) và bấm <b>[F]</b> để ngủ, lưu game và sang <b>Ngày 2</b>.");
                while (session != null && session.Data.currentDay == 1) yield return new WaitForSecondsRealtime(0.5f);
                HideUI();
            }
            routine = null;
        }

        private void Finish(bool completed)
        {
            var session = GameSessionManager.Instance;
            if (session != null) session.Data.tavernTutorialDone = true;
            Point(null);
            HideUI();
            if (!completed && PrologueOverlayUI.Instance != null)
            {
                PrologueOverlayUI.Instance.Toast(Godwin, "Đã bỏ qua hướng dẫn. Bếp: [F] để nấu · Quầy thu ngân: [F] mở quán · Giường: ngủ & lưu game.", 6f);
            }
        }

        private IEnumerator WaitFor(System.Func<bool> condition, float autoSkipAfter = -1f)
        {
            float t = 0f;
            while (!skipped && !condition())
            {
                t += Time.unscaledDeltaTime;
                if (autoSkipAfter > 0f && t >= autoSkipAfter) yield break; // bước phụ, không bắt buộc
                yield return null;
            }
        }

        private static int CountDishes()
        {
            var inv = PlayerInventory.Instance;
            if (inv == null) return 0;
            int n = 0;
            foreach (var s in inv.Slots) if (!s.IsEmpty && s.item.IsDish) n += s.count;
            // món đã giao cho khách cũng tính là đã nấu
            if (TavernShift.Instance != null) n += TavernShift.Instance.ServedCount;
            return n;
        }

        private static TavernCustomer FindWaitingCustomer()
        {
            var shift = TavernShift.Instance;
            if (shift == null) return null;
            foreach (var c in shift.ActiveCustomers)
            {
                if (c != null && c.State == CustomerState.Waiting) return c;
            }
            return null;
        }

        private static void SetPlayerControl(ChiefPlayer player, bool enabled)
        {
            if (player == null) return;
            player.enabled = enabled;
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;
        }

        // ================================================================== UI

        private void Update()
        {
            // Giữ [Tab] 1 giây để bỏ qua hướng dẫn
            if (panel != null && panel.activeSelf && routine != null && !skipped)
            {
                skipHold = Input.GetKey(KeyCode.Tab) ? skipHold + Time.unscaledDeltaTime : 0f;
                if (skipText != null) skipText.text = skipHold > 0f ? $"Đang bỏ qua... {Mathf.CeilToInt((1f - skipHold) * 10f) / 10f:0.0}s" : "Giữ [Tab] để bỏ qua hướng dẫn";
                if (skipHold >= 1f) skipped = true;
            }

            if (arrow != null)
            {
                bool show = arrowTarget != null && arrowTarget.gameObject.activeInHierarchy;
                arrow.gameObject.SetActive(show);
                if (show)
                {
                    float bob = Mathf.Sin(Time.unscaledTime * 5f) * 0.18f;
                    arrow.position = arrowTarget.position + new Vector3(0f, arrowHeight + bob, 0f);
                }
            }
        }

        private void BuildUI()
        {
            if (panel != null) { panel.SetActive(true); return; }
            var root = UIKit.Canvas(transform, "TavernTutorial_Canvas", 850);
            var bg = UIKit.Panel(root, "TutorialPanel", UIKit.Wood);
            bg.raycastTarget = false;
            // Cột trái dưới khung HP: không đè bảng "Ca phục vụ" ở giữa trên, không che bảng Bếp / Hòm đồ ở giữa
            UIKit.Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -168f), new Vector2(400f, 250f));
            panel = bg.gameObject;

            stepText = UIKit.Label(bg.transform, "Step", "", 19, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(stepText.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(364f, 26f));
            bodyText = UIKit.Label(bg.transform, "Body", "", 19, UIKit.Text, TextAnchor.UpperLeft);
            bodyText.supportRichText = true;
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyText.verticalOverflow = VerticalWrapMode.Overflow;
            UIKit.Place(bodyText.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -48f), new Vector2(364f, 210f));
            skipText = UIKit.Label(bg.transform, "Skip", "Giữ [Tab] để bỏ qua hướng dẫn", 15, UIKit.TextDim, TextAnchor.LowerLeft);
            UIKit.Place(skipText.rectTransform, new Vector2(0f, 0f), new Vector2(18f, 10f), new Vector2(364f, 22f));

            // Mũi tên chỉ đường (trong thế giới)
            var ago = new GameObject("TutorialArrow");
            ago.transform.SetParent(transform, false);
            var sr = ago.AddComponent<SpriteRenderer>();
            sr.sprite = ArrowSprite();
            sr.color = new Color(1f, 0.85f, 0.25f);
            sr.sortingLayerName = "UI_World";
            sr.sortingOrder = 9500;
            ago.transform.localScale = Vector3.one * 0.6f;
            arrow = ago.transform;
            ago.SetActive(false);
        }

        private void Show(int step, string text)
        {
            if (panel == null) BuildUI();
            panel.SetActive(true);
            stepText.text = $"HƯỚNG DẪN NẤU ĂN · BƯỚC {step}/{TotalSteps}";
            bodyText.text = text;
            skipText.gameObject.SetActive(true);
        }

        private void ShowFree(string title, string text)
        {
            if (panel == null) BuildUI();
            panel.SetActive(true);
            stepText.text = title;
            bodyText.text = text;
            skipText.gameObject.SetActive(false);
        }

        private void Point(Transform target, float height = 1.35f)
        {
            arrowTarget = target;
            arrowHeight = height;
        }

        private void HideUI()
        {
            arrowTarget = null;
            if (panel != null) panel.SetActive(false);
            if (arrow != null) arrow.gameObject.SetActive(false);
        }

        private static Sprite arrowSprite;

        private static Sprite ArrowSprite()
        {
            if (arrowSprite != null) return arrowSprite;
            const int w = 48, h = 48;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // tam giác chĩa xuống + viền tối
                    float fy = y / (float)(h - 1);           // 0 = đáy (mũi nhọn), 1 = đỉnh
                    float half = fy * 0.5f;                   // nửa bề rộng tại độ cao này
                    float dx = Mathf.Abs((x + 0.5f) / w - 0.5f);
                    bool inside = dx <= half && fy > 0.02f && fy < 0.98f;
                    bool core = dx <= half - 0.07f && fy > 0.14f && fy < 0.9f;
                    px[y * w + x] = core ? new Color32(255, 255, 255, 255) : inside ? new Color32(40, 20, 0, 255) : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            arrowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 48f);
            return arrowSprite;
        }
    }
}
