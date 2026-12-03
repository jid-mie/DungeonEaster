using UnityEngine;
using UnityEngine.UI;
using DungeonEater.Shared;
using DungeonEater.Tavern;
using NguyenVanHai.Data;
using NguyenVanHai.Enemies;

namespace NguyenVanHai.UI
{
    /// <summary>
    /// HUD chiến đấu của Dungeon — đồng bộ hoàn toàn theo phong cách UIKit & Shared HUD của Hiến:
    /// 1. Góc trên trái: HudStatusPanel (Thanh Máu & Thể lực co giãn mượt, lưu xuyên scene).
    /// 2. Góc dưới trái: Khung Vũ khí (Kiếm / Cung) + Bình máu dùng UIKit nâu gỗ.
    /// 3. Đỉnh giữa màn hình: Thanh máu Boss (hỗ trợ cả Boss đơn & Dual Boss Tầng 4).
    /// 4. Góc trên phải: Dòng nhắc phím tắt đồng bộ với TavernHUD.
    /// Toàn bộ icon PNG lấy từ 1 file SharedItemIconCatalog duy nhất kéo vào Inspector.
    /// </summary>
    public class DungeonHUD : MonoBehaviour
    {
        [Header("--- Kho Icon dùng chung 3 Scene ---")]
        [Tooltip("Kéo file SharedItemIconCatalog.asset vào đây (1 ô duy nhất)")]
        [SerializeField] private SharedItemIconCatalog iconCatalog;

        private Sprite SwordIcon => iconCatalog != null ? iconCatalog.swordIcon : null;
        private Sprite BowIcon => iconCatalog != null ? iconCatalog.bowIcon : null;
        private Sprite HealthPotionIcon => iconCatalog != null ? iconCatalog.healthPotion : null;

        private HunterPlayer player;
        private float maxHealthFallback = 100f;
        private float maxStaminaFallback = 100f;

        // Shared UI References (theo UIKit của Hiến)
        private RectTransform canvasRoot;
        private HudStatusPanel statusPanel;

        // Cụm Vũ khí & Bình máu
        private Image weaponIconImg;
        private Text weaponIconFallback;
        private Text weaponTitleText;
        private Text weaponControlsText;
        private Image potionIconImg;
        private Text potionText;

        // Thanh máu Boss
        private GameObject bossBarPanel;
        private Image bossBarFill;
        private Text bossNameText;
        private Text bossPercentText;
        private EnemyBase activeBoss;
        private EnemyBase secondaryBoss;
        private float displayedBossRatio = 1f;

        private void Awake()
        {
            var cfg = DungeonCombatDatabase.GetPlayerConfig();
            if (cfg != null)
            {
                maxHealthFallback = cfg.maxHealth > 0f ? cfg.maxHealth : 100f;
                maxStaminaFallback = cfg.maxStamina > 0f ? cfg.maxStamina : 100f;
            }

            BuildHUDUI();
        }

        private void Start()
        {
            player = FindObjectOfType<HunterPlayer>();
            if (player != null)
            {
                player.OnHealthChanged += UpdateHealth;
                player.OnStaminaChanged += UpdateStamina;
                player.OnWeaponSwapped += UpdateWeapon;
                player.OnPotionCountChanged += UpdatePotion;

                UpdateHealth(player.CurrentHealth, maxHealthFallback);
                UpdateStamina(player.CurrentStamina, maxStaminaFallback);
                UpdateWeapon(player.CurrentWeapon);
                UpdatePotion(player.PotionCount);
            }

            BossGiantSnakeAI.OnBossSpawned += HandleSnakeSpawned;
            BossGiantSnakeAI.OnBossDefeated += HideBossBar;

            BossKingBoarAI.OnBossSpawned += HandleBoarSpawned;
            BossKingBoarAI.OnBossDefeated += HideBossBar;

            BossStoneGolemAI.OnBossSpawned += HandleGolemSpawned;
            BossStoneGolemAI.OnBossDefeated += HideBossBar;

            BossSwordKnightAI.OnBossSpawned += HandleSwordKnightSpawned;
            BossSpearKnightAI.OnBossSpawned += HandleSpearKnightSpawned;
            BossSwordKnightAI.OnDualBossDefeated += HideBossBar;

            BossGwynAI.OnBossSpawned += HandleGwynSpawned;
            BossGwynAI.OnBossDefeated += HideBossBar;
        }

        private void OnDestroy()
        {
            if (player != null)
            {
                player.OnHealthChanged -= UpdateHealth;
                player.OnStaminaChanged -= UpdateStamina;
                player.OnWeaponSwapped -= UpdateWeapon;
                player.OnPotionCountChanged -= UpdatePotion;
            }

            BossGiantSnakeAI.OnBossSpawned -= HandleSnakeSpawned;
            BossGiantSnakeAI.OnBossDefeated -= HideBossBar;

            BossKingBoarAI.OnBossSpawned -= HandleBoarSpawned;
            BossKingBoarAI.OnBossDefeated -= HideBossBar;

            BossStoneGolemAI.OnBossSpawned -= HandleGolemSpawned;
            BossStoneGolemAI.OnBossDefeated -= HideBossBar;

            BossSwordKnightAI.OnBossSpawned -= HandleSwordKnightSpawned;
            BossSpearKnightAI.OnBossSpawned -= HandleSpearKnightSpawned;
            BossSwordKnightAI.OnDualBossDefeated -= HideBossBar;

            BossGwynAI.OnBossSpawned -= HandleGwynSpawned;
            BossGwynAI.OnBossDefeated -= HideBossBar;
        }

        private void Update()
        {
            if (bossBarFill == null || bossBarPanel == null || !bossBarPanel.activeSelf) return;

            float targetRatio = 0f;
            if (activeBoss != null && secondaryBoss != null)
            {
                if (!activeBoss.IsAlive && !secondaryBoss.IsAlive)
                {
                    HideBossBar();
                    return;
                }
                float p1 = activeBoss.IsAlive ? activeBoss.HealthPercent : 0f;
                float p2 = secondaryBoss.IsAlive ? secondaryBoss.HealthPercent : 0f;
                targetRatio = (p1 + p2) * 0.5f;
            }
            else if (activeBoss != null)
            {
                if (!activeBoss.IsAlive)
                {
                    HideBossBar();
                    return;
                }
                targetRatio = activeBoss.HealthPercent;
            }
            else
            {
                HideBossBar();
                return;
            }

            displayedBossRatio = Mathf.Lerp(displayedBossRatio, targetRatio, Time.deltaTime * 8f);
            UIKit.SetBar(bossBarFill, displayedBossRatio);
            if (bossPercentText != null)
            {
                bossPercentText.text = $"{Mathf.CeilToInt(targetRatio * 100f)}%";
            }
        }

        private void UpdateHealth(float current, float max)
        {
            if (statusPanel != null)
            {
                statusPanel.SetHealth(current, max > 0f ? max : maxHealthFallback);
            }
        }

        private void UpdateStamina(float current, float max)
        {
            if (statusPanel != null)
            {
                statusPanel.SetStamina(current, max > 0f ? max : maxStaminaFallback);
            }
        }

        private void UpdateWeapon(HunterPlayer.WeaponType weapon)
        {
            bool isSword = weapon == HunterPlayer.WeaponType.Sword;
            Sprite chosenSprite = isSword ? SwordIcon : BowIcon;

            if (weaponIconImg != null)
            {
                weaponIconImg.sprite = chosenSprite;
                weaponIconImg.enabled = chosenSprite != null;
            }

            if (weaponIconFallback != null)
            {
                weaponIconFallback.text = chosenSprite == null ? (isSword ? "KIẾM" : "CUNG") : "";
            }

            if (weaponTitleText != null)
            {
                weaponTitleText.text = isSword ? "KIẾM CẬN CHIẾN" : "CUNG TẦM XA";
            }

            if (weaponControlsText != null)
            {
                weaponControlsText.text = isSword
                    ? "<b>[LMB]</b> Combo 3 hit   <b>[RMB]</b> Cleave   <b>[E]</b> Whirlwind\n<b>[Q]</b> Đổi sang Cung"
                    : "<b>[LMB]</b> Bắn nhanh   <b>[Giữ LMB]</b> Gồng lực   <b>[E]</b> Xuyên thấu\n<b>[Q]</b> Đổi sang Kiếm";
            }
        }

        private void UpdatePotion(int count)
        {
            if (potionIconImg != null)
            {
                potionIconImg.sprite = HealthPotionIcon;
                potionIconImg.enabled = HealthPotionIcon != null;
            }

            if (potionText != null)
            {
                Color countColor = count > 0 ? UIKit.Good : UIKit.Bad;
                potionText.text = $"Bình máu: <color=#{UIKit.Hex(countColor)}>x{count}</color>   <color=#{UIKit.Hex(UIKit.TextDim)}>([R] dùng ô chọn)</color>";
            }
        }

        private void HandleSnakeSpawned(BossGiantSnakeAI boss) => ActivateSingleBossBar(boss, "RẮN KHỔNG LỒ - CHÚA TỂ HANG TỐI");
        private void HandleBoarSpawned(BossKingBoarAI boss) => ActivateSingleBossBar(boss, "KING BOAR - BÁ CHỦ ĐẦM LẦY");
        private void HandleGolemSpawned(BossStoneGolemAI boss) => ActivateSingleBossBar(boss, "NGƯỜI ĐÁ KHỔNG LỒ - HỘ VỆ BĂNG NGUYÊN");
        private void HandleGwynSpawned(BossGwynAI boss) => ActivateSingleBossBar(boss, "GWYN - THẦN SÁNG TẠO");

        private void HandleSwordKnightSpawned(BossSwordKnightAI sword)
        {
            var spear = FindObjectOfType<BossSpearKnightAI>();
            ActivateDualBossBar(sword, spear, "ĐÔI HIỆP SĨ - SONG KIẾM CẤM VỆ");
        }

        private void HandleSpearKnightSpawned(BossSpearKnightAI spear)
        {
            var sword = FindObjectOfType<BossSwordKnightAI>();
            ActivateDualBossBar(sword != null ? (EnemyBase)sword : spear, sword != null ? spear : null, "ĐÔI HIỆP SĨ - SONG KIẾM CẤM VỆ");
        }

        private void ActivateSingleBossBar(EnemyBase boss, string title)
        {
            activeBoss = boss;
            secondaryBoss = null;
            displayedBossRatio = boss != null ? boss.HealthPercent : 1f;
            if (bossNameText != null) bossNameText.text = title;
            if (bossBarFill != null) UIKit.SetBar(bossBarFill, displayedBossRatio);
            if (bossBarPanel != null) bossBarPanel.SetActive(true);
        }

        private void ActivateDualBossBar(EnemyBase primary, EnemyBase secondary, string title)
        {
            activeBoss = primary;
            secondaryBoss = secondary;
            displayedBossRatio = 1f;
            if (bossNameText != null) bossNameText.text = title;
            if (bossBarFill != null) UIKit.SetBar(bossBarFill, 1f);
            if (bossBarPanel != null) bossBarPanel.SetActive(true);
        }

        private void HideBossBar()
        {
            activeBoss = null;
            secondaryBoss = null;
            if (bossBarPanel != null) bossBarPanel.SetActive(false);
        }

        /// <summary>
        /// Dựng toàn bộ HUD bằng UIKit & HudStatusPanel chuẩn 1920x1080 dùng chung với Restaurant_Hien.
        /// </summary>
        private void BuildHUDUI()
        {
            canvasRoot = UIKit.Canvas(transform, "Dungeon_HUD_Canvas", 100);

            // 1. Góc trên trái: Khung Máu & Thể lực dùng chung (HudStatusPanel)
            statusPanel = HudStatusPanel.Create(canvasRoot, false);

            // 2. Ngay dưới khung Máu/Thể lực: Thanh Bình máu gọn đẹp
            var potionPanel = UIKit.Panel(canvasRoot, "PotionBar", UIKit.Wood);
            potionPanel.raycastTarget = false;
            UIKit.Place(potionPanel.rectTransform, new Vector2(0f, 1f),
                new Vector2(HudStatusPanel.Margin, -(statusPanel.Bottom + 10f)),
                new Vector2(HudStatusPanel.Width, 46f));

            potionIconImg = UIKit.Icon(potionPanel.transform, "PotionIcon", HealthPotionIcon);
            UIKit.Place(potionIconImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(30f, 30f));

            float potTextX = HealthPotionIcon != null ? 50f : 16f;
            potionText = UIKit.Label(potionPanel.transform, "PotionText", "Bình máu: x3  ([R] dùng ô chọn)", 19, UIKit.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(potionText.rectTransform, new Vector2(0f, 0.5f), new Vector2(potTextX, 0f), new Vector2(HudStatusPanel.Width - potTextX - 14f, 34f));

            // 3. Góc dưới trái: Khung Vũ khí đang trang bị
            var weaponPanel = UIKit.Panel(canvasRoot, "WeaponPanel", UIKit.Wood);
            weaponPanel.raycastTarget = false;
            UIKit.Place(weaponPanel.rectTransform, new Vector2(0f, 0f), new Vector2(24f, 18f), new Vector2(450f, 94f));

            var iconSlot = UIKit.Panel(weaponPanel.transform, "WeaponIconSlot", UIKit.Slot);
            iconSlot.raycastTarget = false;
            UIKit.Place(iconSlot.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(68f, 68f));

            weaponIconImg = UIKit.Icon(iconSlot.transform, "WeaponIcon", SwordIcon);
            UIKit.Stretch(weaponIconImg.rectTransform, 8, 8, 8, 8);

            weaponIconFallback = UIKit.Label(iconSlot.transform, "Fallback", SwordIcon == null ? "KIẾM" : "", 16, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(weaponIconFallback.rectTransform, 4, 4, 4, 4);

            weaponTitleText = UIKit.Label(weaponPanel.transform, "WeaponTitle", "KIẾM CẬN CHIẾN", 20, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(weaponTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(94f, -12f), new Vector2(342f, 26f));

            weaponControlsText = UIKit.Label(weaponPanel.transform, "WeaponControls",
                "<b>[LMB]</b> Combo 3 hit   <b>[RMB]</b> Cleave   <b>[E]</b> Whirlwind\n<b>[Q]</b> Đổi sang Cung",
                15, UIKit.Text, TextAnchor.UpperLeft);
            UIKit.Place(weaponControlsText.rectTransform, new Vector2(0f, 1f), new Vector2(94f, -40f), new Vector2(344f, 44f));

            // 4. Góc trên phải: Dòng nhắc phím tắt (cùng style TavernHUD)
            var hint = UIKit.Label(canvasRoot, "Hint",
                "<b>[WASD]</b> Di chuyển   <b>[Space]</b> Lướt   <b>[Q]</b> Đổi vũ khí   <b>[F]</b> Tương tác   <b>[I]</b> Hòm đồ   <b>[Tab]</b> Chọn ô   <b>[R]</b> Dùng/Ném",
                19, UIKit.Text, TextAnchor.UpperRight);
            UIKit.Place(hint.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(980f, 30f));

            // 5. Đỉnh giữa màn hình: Thanh máu Boss
            var bossPanelImg = UIKit.Panel(canvasRoot, "BossBarPanel", UIKit.WoodDark);
            bossPanelImg.raycastTarget = false;
            UIKit.Place(bossPanelImg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(680f, 76f));
            bossBarPanel = bossPanelImg.gameObject;

            bossNameText = UIKit.Label(bossBarPanel.transform, "BossName", "BOSS", 22, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(bossNameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(640f, 28f));

            bossBarFill = UIKit.Bar(bossBarPanel.transform, "BossHPBar", UIKit.Health, out var bossBarBack);
            UIKit.Place(bossBarBack, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(636f, 24f));

            bossPercentText = UIKit.Label(bossBarBack, "Percent", "100%", 15, UIKit.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(bossPercentText.rectTransform, 0, 0, 0, 0);

            bossBarPanel.SetActive(false);
        }
    }
}
