using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DungeonEater.Session;
using DungeonEater.Tavern;

namespace DungeonEater.TranHuuHau.Upgrade
{
    /// <summary>
    /// Giao diện "Xưởng Nâng Cấp" ở Làng (mở bằng phím [U] hoặc nút trên HUD):
    /// - Tab Trang bị: Kiếm, Cung (Lv.1 → Lv.4) — Bảng 7.5.
    /// - Tab Nội thất quán: Bàn ghế, Lò nướng, Quầy thu ngân, Không gian quán (Lv.1 → Lv.3) — Bảng 7.6.
    /// - Mỗi dòng hiện chỉ số trước → sau, chi phí Vàng + nguyên liệu (đủ/thiếu), điều kiện mở khóa và nút Nâng cấp.
    /// Icon lấy từ Resources/UpgradeIcons (cắt từ Assets/Sprites: UI_Panel_UpgradeForge, RestaurantMap_Clean).
    /// </summary>
    public class UpgradeWorkshopUI : MonoBehaviour
    {
        public static UpgradeWorkshopUI Instance { get; private set; }

        private const float PanelWidth = 1180f;
        private const float PanelHeight = 860f;
        private const float RowHeight = 138f;
        private const float RowGap = 10f;

        private RectTransform root;
        private RectTransform listArea;
        private Button weaponTabButton;
        private Button furnitureTabButton;
        private Text goldText;
        private Text reputationText;
        private Text messageText;
        private bool showWeapons = true;
        private float messageTimer;

        private Sprite goldIcon;
        private Sprite reputationIcon;
        private readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public static UpgradeWorkshopUI Create(RectTransform hudRoot)
        {
            var go = UIKit.Rect("UpgradeWorkshop", hudRoot);
            UIKit.Stretch(go, 0, 0, 0, 0);
            var ui = go.gameObject.AddComponent<UpgradeWorkshopUI>();
            ui.Build(go);
            return ui;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable() => UpgradeSystem.OnChanged += HandleChanged;
        private void OnDisable() => UpgradeSystem.OnChanged -= HandleChanged;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void HandleChanged()
        {
            if (IsOpen) Refresh();
        }

        // ============================== DỰNG GIAO DIỆN ==============================

        private void Build(RectTransform host)
        {
            var catalog = GameSessionManager.Instance != null ? GameSessionManager.Instance.IconCatalog : null;
            goldIcon = catalog != null ? catalog.goldIcon : null;
            reputationIcon = catalog != null ? catalog.reputationIcon : null;

            root = UIKit.Rect("Root", host);
            UIKit.Stretch(root, 0, 0, 0, 0);

            // Nền tối phủ toàn màn hình, chặn click xuống thế giới phía sau
            var dim = UIKit.Box(root, "Dim", new Color(0f, 0f, 0f, 0.6f));
            UIKit.Stretch(dim.rectTransform, 0, 0, 0, 0);
            dim.raycastTarget = true;

            var panel = UIKit.Panel(root, "Panel", UIKit.Wood);
            UIKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelWidth, PanelHeight));
            var p = panel.rectTransform;

            // --- Tiêu đề ---
            var hammer = UIKit.Icon(p, "HammerIcon", LoadIcon("Upgrade_Hammer"));
            UIKit.Place(hammer.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -18f), new Vector2(70f, 70f));
            var anvil = UIKit.Icon(p, "AnvilIcon", LoadIcon("Upgrade_Anvil"));
            UIKit.Place(anvil.rectTransform, new Vector2(1f, 1f), new Vector2(-96f, -14f), new Vector2(76f, 76f));

            var title = UIKit.Label(p, "Title", "XƯỞNG NÂNG CẤP", 36, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(110f, -18f), new Vector2(700f, 44f));
            var subtitle = UIKit.Label(p, "Subtitle", "Rèn trang bị & sửa sang quán ăn bằng Vàng và nguyên liệu săn được", 19, UIKit.TextDim, TextAnchor.UpperLeft);
            UIKit.Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(112f, -62f), new Vector2(800f, 28f));

            var close = UIKit.Button(p, "CloseBtn", "X", 24, UIKit.ButtonRed, Close);
            UIKit.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(54f, 54f));

            // --- Tab ---
            weaponTabButton = UIKit.Button(p, "TabWeapons", "TRANG BỊ", 21, UIKit.ButtonBrown, () => SwitchTab(true));
            UIKit.Place((RectTransform)weaponTabButton.transform, new Vector2(0f, 1f), new Vector2(30f, -104f), new Vector2(260f, 52f));
            furnitureTabButton = UIKit.Button(p, "TabFurniture", "NỘI THẤT QUÁN", 21, UIKit.ButtonBrown, () => SwitchTab(false));
            UIKit.Place((RectTransform)furnitureTabButton.transform, new Vector2(0f, 1f), new Vector2(302f, -104f), new Vector2(260f, 52f));

            // --- Danh sách ---
            listArea = UIKit.Rect("List", p);
            listArea.anchorMin = new Vector2(0f, 0f);
            listArea.anchorMax = new Vector2(1f, 1f);
            listArea.offsetMin = new Vector2(30f, 92f);
            listArea.offsetMax = new Vector2(-30f, -170f);

            // --- Chân trang: ví + thông báo + nhắc phím ---
            var footer = UIKit.Panel(p, "Footer", UIKit.WoodDark);
            footer.raycastTarget = false;
            UIKit.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(PanelWidth - 60f, 62f));
            var f = footer.rectTransform;

            var gIcon = UIKit.Icon(f, "GoldIcon", goldIcon);
            UIKit.Place(gIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(36f, 36f));
            goldText = UIKit.Label(f, "Gold", "", 24, UIKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(goldText.rectTransform, new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(170f, 40f));

            var rIcon = UIKit.Icon(f, "RepIcon", reputationIcon);
            UIKit.Place(rIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(230f, 0f), new Vector2(36f, 36f));
            reputationText = UIKit.Label(f, "Rep", "", 24, UIKit.Rep, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(reputationText.rectTransform, new Vector2(0f, 0.5f), new Vector2(272f, 0f), new Vector2(170f, 40f));

            messageText = UIKit.Label(f, "Message", "", 20, UIKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(messageText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(90f, 0f), new Vector2(560f, 50f));

            string hintText = "<b>[U]</b> / <b>[Esc]</b> Đóng";
            if (Application.isEditor || Debug.isDebugBuild) hintText = "<size=14>[F9] Mở khóa Boss · [F10] +Nguyên liệu</size>\n" + hintText;
            var hint = UIKit.Label(f, "Hint", hintText, 17, UIKit.TextDim, TextAnchor.MiddleRight);
            UIKit.Place(hint.rectTransform, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(300f, 56f));

            root.gameObject.SetActive(false);
        }

        private Sprite LoadIcon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!iconCache.TryGetValue(name, out var sprite))
            {
                sprite = Resources.Load<Sprite>("UpgradeIcons/" + name);
                iconCache[name] = sprite;
            }
            return sprite;
        }

        // ============================== MỞ / ĐÓNG ==============================

        public void Open()
        {
            if (root == null) return;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            messageText.text = "";
            Refresh();
        }

        public void Close()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (IsOpen) Close(); else Open();
        }

        public void SwitchTab(bool weapons)
        {
            showWeapons = weapons;
            Refresh();
        }

        private void Update()
        {
            bool otherUiOpen = (UI.VillageDialogueUI.Instance != null && UI.VillageDialogueUI.Instance.IsOpen)
                               || (UI.VillageShopUI.Instance != null && UI.VillageShopUI.Instance.IsOpen)
                               || (UI.VillageInventoryUI.Instance != null && UI.VillageInventoryUI.Instance.IsOpen);

            if (Input.GetKeyDown(KeyCode.U) && !otherUiOpen && !Prologue.PrologueDirector.IsActive) Toggle();
            else if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();

            if (!IsOpen) return;

            if (Application.isEditor || Debug.isDebugBuild)
            {
                if (Input.GetKeyDown(KeyCode.F9)) { UpgradeSystem.DebugClearAllFloors(); ShowMessage("[Test] Đã đánh dấu hạ toàn bộ Boss Tầng 1 → 5.", UIKit.Rep); }
                if (Input.GetKeyDown(KeyCode.F10)) { UpgradeSystem.DebugGiveMaterials(); ShowMessage("[Test] Đã thêm nguyên liệu nâng cấp vào hòm đồ.", UIKit.Rep); }
            }

            if (messageTimer > 0f)
            {
                messageTimer -= Time.unscaledDeltaTime;
                if (messageTimer <= 0f) messageText.text = "";
            }
        }

        private void ShowMessage(string text, Color color)
        {
            messageText.text = text;
            messageText.color = color;
            messageTimer = 3.5f;
        }

        // ============================== DANH SÁCH ==============================

        public void Refresh()
        {
            if (listArea == null) return;

            weaponTabButton.GetComponent<Image>().color = showWeapons ? UIKit.ButtonGreen : UIKit.ButtonBrown;
            furnitureTabButton.GetComponent<Image>().color = showWeapons ? UIKit.ButtonBrown : UIKit.ButtonGreen;

            goldText.text = UIKit.FormatNumber(UpgradeSystem.Gold);
            reputationText.text = UIKit.FormatNumber(UpgradeSystem.Reputation);

            for (int i = listArea.childCount - 1; i >= 0; i--) Destroy(listArea.GetChild(i).gameObject);

            var ids = showWeapons ? UpgradeCatalog.WeaponIds : UpgradeCatalog.FurnitureIds;
            int index = 0;
            foreach (var id in ids)
            {
                BuildRow(UpgradeSystem.Check(id), index++);
            }
        }

        private void BuildRow(UpgradeCheck check, int index)
        {
            var def = check.def;
            var row = UIKit.Panel(listArea, "Row_" + def.id, UIKit.WoodDark);
            row.raycastTarget = false;
            var rt = row.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -index * (RowHeight + RowGap));
            rt.sizeDelta = new Vector2(0f, RowHeight);

            // Icon
            var slot = UIKit.Box(rt, "IconSlot", UIKit.Slot);
            slot.raycastTarget = false;
            UIKit.Place(slot.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(112f, 112f));
            var icon = UIKit.Icon(slot.rectTransform, "Icon", LoadIcon(def.iconName));
            UIKit.Stretch(icon.rectTransform, 6, 6, 6, 6);

            // Tên + cấp độ
            var name = UIKit.Label(rt, "Name", def.displayName, 26, UIKit.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(142f, -10f), new Vector2(330f, 34f));
            string pips = "";
            for (int lv = 1; lv <= def.MaxLevel; lv++) pips += lv <= check.currentLevel ? "■" : "□";
            var level = UIKit.Label(rt, "Level", $"Lv.{check.currentLevel}/{def.MaxLevel}  <color={UIKit.Hex(UIKit.Highlight)}>{pips}</color>",
                22, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(level.rectTransform, new Vector2(0f, 1f), new Vector2(470f, -12f), new Vector2(260f, 32f));

            // Chỉ số trước → sau
            var stats = UIKit.Label(rt, "Stats", BuildStatText(check), 19, UIKit.Text, TextAnchor.UpperLeft);
            UIKit.Place(stats.rectTransform, new Vector2(0f, 1f), new Vector2(142f, -46f), new Vector2(760f, 28f));

            // Chi phí + điều kiện
            if (check.isMax)
            {
                var done = UIKit.Label(rt, "Done", "Đã đạt cấp tối đa.", 19, UIKit.Good, TextAnchor.UpperLeft, FontStyle.Bold);
                UIKit.Place(done.rectTransform, new Vector2(0f, 1f), new Vector2(142f, -80f), new Vector2(700f, 28f));
            }
            else
            {
                BuildCostLine(rt, check);
                string condition = check.unlocked
                    ? $"<color={UIKit.Hex(UIKit.Good)}>Đã mở khóa · {check.next.unlockText}</color>"
                    : $"<color={UIKit.Hex(UIKit.Bad)}>Khóa: {check.lockReason}</color>";
                var cond = UIKit.Label(rt, "Condition", condition, 17, UIKit.TextDim, TextAnchor.UpperLeft);
                UIKit.Place(cond.rectTransform, new Vector2(0f, 1f), new Vector2(142f, -108f), new Vector2(760f, 24f));
            }

            // Nút nâng cấp
            string btnLabel = check.isMax ? "TỐI ĐA" : (check.unlocked ? $"NÂNG CẤP\n<size=16>→ Lv.{check.next.level}</size>" : "CHƯA MỞ");
            Color btnColor = check.CanUpgrade ? UIKit.ButtonGreen : new Color(0.32f, 0.27f, 0.22f, 1f);
            var id = def.id;
            var btn = UIKit.Button(rt, "UpgradeBtn", btnLabel, 21, btnColor, () => OnUpgradeClicked(id));
            UIKit.Place((RectTransform)btn.transform, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(200f, 78f));
            btn.interactable = !check.isMax;
        }

        private static string Arrow(float from, float to, string unit = "")
        {
            return $"{Fmt(from)}{unit} → <color={UIKit.Hex(UIKit.Good)}><b>{Fmt(to)}{unit}</b></color>";
        }

        private static string Fmt(float v) => Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.##");

        private static string BuildStatText(UpgradeCheck check)
        {
            var def = check.def;
            var cur = def.GetLevel(check.currentLevel);
            var nxt = check.isMax ? cur : check.next;

            if (def.isWeapon)
            {
                var parts = new List<string>();
                if (cur.lightDamage > 0) parts.Add("Đánh thường " + (check.isMax ? Fmt(cur.lightDamage) : Arrow(cur.lightDamage, nxt.lightDamage)));
                if (cur.heavyDamage > 0) parts.Add("Đòn mạnh " + (check.isMax ? Fmt(cur.heavyDamage) : Arrow(cur.heavyDamage, nxt.heavyDamage)));
                if (cur.skillDamage > 0) parts.Add("Kỹ năng " + (check.isMax ? Fmt(cur.skillDamage) : Arrow(cur.skillDamage, nxt.skillDamage)) + $" <size=15>(hồi {nxt.skillCooldown})</size>");
                return string.Join("   ·   ", parts);
            }

            if (def.id == UpgradeId.Space)
            {
                return "Thương nhân mất Danh tiếng khi chờ: " + (check.isMax ? Fmt(cur.merchantDrainPerSecond) + " điểm/s" : Arrow(cur.merchantDrainPerSecond, nxt.merchantDrainPerSecond, " điểm/s"));
            }

            string what = def.id == UpgradeId.Table ? "Giảm trừ Danh tiếng khi khách chờ món"
                        : def.id == UpgradeId.Oven ? "Giảm Danh tiếng mất khi khách bỏ về"
                        : "Giảm thêm trừ Danh tiếng toàn quán";
            return what + ": " + (check.isMax ? Fmt(cur.reductionPercent) + "%" : Arrow(cur.reductionPercent, nxt.reductionPercent, "%"));
        }

        private void BuildCostLine(RectTransform row, UpgradeCheck check)
        {
            var line = UIKit.Rect("Cost", row);
            UIKit.Place(line, new Vector2(0f, 1f), new Vector2(142f, -78f), new Vector2(780f, 28f));
            var layout = line.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            AddCostText(line, "Chi phí:", UIKit.TextDim);
            AddCostIcon(line, goldIcon);
            AddCostText(line, UIKit.FormatNumber(check.next.goldCost) + (goldIcon == null ? " Vàng" : ""), check.goldOk ? UIKit.Gold : UIKit.Bad, true);

            foreach (var pair in check.materialHave)
            {
                AddCostText(line, "  +", UIKit.TextDim);
                AddCostIcon(line, UpgradeSystem.GetItemIcon(pair.Key.itemId));
                bool ok = pair.Value >= pair.Key.count;
                AddCostText(line, $"{pair.Value}/{pair.Key.count} {pair.Key.displayName}", ok ? UIKit.Good : UIKit.Bad, true);
            }
        }

        private static void AddCostText(RectTransform parent, string text, Color color, bool bold = false)
        {
            var t = UIKit.Label(parent, "T", text, 18, color, TextAnchor.MiddleLeft, bold ? FontStyle.Bold : FontStyle.Normal);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private static void AddCostIcon(RectTransform parent, Sprite sprite)
        {
            if (sprite == null) return;
            var img = UIKit.Icon(parent, "I", sprite);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 26f;
            le.preferredHeight = 26f;
        }

        private void OnUpgradeClicked(UpgradeId id)
        {
            if (UpgradeSystem.TryUpgrade(id, out string msg))
            {
                ShowMessage(msg, UIKit.Good);
                var sound = DungeonEater.Core.SoundManager.Instance;
                if (sound != null) sound.PlayCoin();
            }
            else
            {
                ShowMessage(msg, UIKit.Bad);
            }
            Refresh();
        }
    }
}
