using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DungeonEater.Core;
using DungeonEater.Session;
using DungeonEater.Tavern;
using NguyenVanHai.Enemies;

namespace NguyenVanHai.UI
{
    /// <summary>
    /// Màn hình Kết thúc trong Dungeon (100% dựng bằng UIKit của Hiến):
    /// 1. Game Over: Khi Player HP = 0 -> mất 50% nguyên liệu, tỉnh dậy ở Làng với 20 HP.
    /// 2. Phán Quyết Boss Cuối Gwyn (khi BossGwynAI.OnBossDefeated):
    ///    - TIÊU DIỆT GWYN : Hiện màn hình Kết thúc hành trình -> Khóa vĩnh viễn file save hiện tại -> Về TitleScreen.
    ///    - PHONG ẤN GWYN  : Lưu tiến trình & đưa Player trở về Village_Hau tiếp tục vòng lặp game.
    /// </summary>
    public class DungeonEndScreens : MonoBehaviour
    {
        [Header("Sprites màn hình kết thúc (tùy chọn)")]
        [SerializeField] private Sprite gameOverSprite;
        [SerializeField] private Sprite victorySprite;

        private GameObject gameOverPanel;
        private GameObject gwynChoicePanel;
        private GameObject gwynKillEpiloguePanel;
        private HunterPlayer player;

        private void Awake()
        {
            BuildEndScreensUI();
        }

        private void Start()
        {
            player = FindObjectOfType<HunterPlayer>();
            if (player != null)
            {
                player.OnHealthChanged += CheckPlayerDeath;
            }

            BossGwynAI.OnBossDefeated += ShowVictoryScreen;
        }

        private void OnDestroy()
        {
            if (player != null)
            {
                player.OnHealthChanged -= CheckPlayerDeath;
            }

            BossGwynAI.OnBossDefeated -= ShowVictoryScreen;
        }

        private void CheckPlayerDeath(float current, float max)
        {
            if (current <= 0f)
            {
                ShowGameOverScreen();
            }
        }

        public void ShowGameOverScreen()
        {
            Time.timeScale = 0f;
            if (gwynChoicePanel != null) gwynChoicePanel.SetActive(false);
            if (gwynKillEpiloguePanel != null) gwynKillEpiloguePanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(true);
        }

        public void ShowVictoryScreen()
        {
            Time.timeScale = 0f;
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (gwynKillEpiloguePanel != null) gwynKillEpiloguePanel.SetActive(false);
            if (gwynChoicePanel != null) gwynChoicePanel.SetActive(true);
        }

        public void ChooseKillGwyn()
        {
            SoundManager.Instance?.PlaySwordSlash();
            if (gwynChoicePanel != null) gwynChoicePanel.SetActive(false);
            if (gwynKillEpiloguePanel != null) gwynKillEpiloguePanel.SetActive(true);
        }

        public void ConfirmEndGameToTitle()
        {
            Time.timeScale = 1f;
            SoundManager.Instance?.PlayCoin();
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.CompleteGameByKillingGwyn("TitleScreen");
                return;
            }
            SceneManager.LoadScene("TitleScreen");
        }

        public void ChooseSealGwyn()
        {
            Time.timeScale = 1f;
            SoundManager.Instance?.PlayCook();
            if (GameSessionManager.Instance != null && Application.CanStreamedLevelBeLoaded("Village_Hau"))
            {
                GameSessionManager.Instance.SealGwynAndContinue("Village_Hau", "FromDungeon");
                return;
            }
            ReturnToVillage();
        }

        public void RestartScene()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>
        /// "Thử lại màn" sau khi gục: vẫn chịu hình phạt mất 50% nguyên liệu như GDD (trước đây thử lại là
        /// không mất gì, máu đầy và bình máu được nạp lại miễn phí).
        /// </summary>
        public void RetryAfterDeath()
        {
            Time.timeScale = 1f;
            var session = GameSessionManager.Instance;
            if (session != null)
            {
                int lost = session.ApplyDeathPenalty();
                if (lost > 0) NguyenVanHai.Dungeon.DungeonBannerToast.Show($"Bạn đã gục ngã! Mất {lost} nguyên liệu, thử lại từ đầu tầng...", DungeonEater.Tavern.UIKit.Bad, 3.2f);
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void ReturnToVillage()
        {
            Time.timeScale = 1f;
            if (GameSessionManager.Instance != null && Application.CanStreamedLevelBeLoaded("Village_Hau"))
            {
                GameSessionManager.Instance.TransitionToScene("Village_Hau", "FromDungeon", GameDayPhase.AfternoonBreak);
                return;
            }

            if (Application.CanStreamedLevelBeLoaded("Village_Hau"))
                SceneManager.LoadScene("Village_Hau");
            else
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void ReturnToVillageAfterDeath()
        {
            Time.timeScale = 1f;
            if (GameSessionManager.Instance != null && Application.CanStreamedLevelBeLoaded("Village_Hau"))
            {
                GameSessionManager.Instance.HandleDungeonDeath("Village_Hau", "FromDungeon");
                return;
            }
            ReturnToVillage();
        }

        private void BuildEndScreensUI()
        {
            var root = UIKit.Canvas(transform, "Dungeon_EndScreens_Canvas", 210);

            BuildGameOverPanel(root);
            BuildGwynChoicePanel(root);
            BuildGwynKillEpiloguePanel(root);
        }

        private void BuildGameOverPanel(RectTransform root)
        {
            var overlay = UIKit.Box(root, "GameOver_Overlay", new Color(0.10f, 0.02f, 0.02f, 0.82f));
            overlay.raycastTarget = true;
            UIKit.Stretch(overlay.rectTransform, 0, 0, 0, 0);
            gameOverPanel = overlay.gameObject;

            var card = UIKit.Panel(overlay.transform, "GameOver_Card", UIKit.Wood).rectTransform;
            UIKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 380f));

            var header = UIKit.Panel(card, "Header", UIKit.WoodDark);
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(648f, 68f));

            var title = UIKit.Label(header.transform, "Title", "BẠN ĐÃ GỤC NGÃ", 32, UIKit.Bad, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(title.rectTransform, 16, 4, 16, 4);

            var body = UIKit.Panel(card, "Body", UIKit.WoodDark);
            UIKit.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -94f), new Vector2(648f, 186f));

            var desc = UIKit.Label(body.transform, "Desc",
                "Sức lực đã cạn kiệt trong Hầm Ngục...\n\n" +
                "• Bạn sẽ mất <b>50% nguyên liệu</b> trong Balo và ô nhanh.\n" +
                "• Vàng, Danh tiếng và Công thức vẫn được giữ nguyên.\n" +
                "• Tỉnh dậy trước cổng Dungeon tại Làng với <b>20 HP</b>.",
                20, UIKit.Text, TextAnchor.MiddleCenter);
            UIKit.Stretch(desc.rectTransform, 24, 12, 24, 12);

            var villageBtn = UIKit.Button(card, "VillageBtn", "TỈNH DẬY TẠI LÀNG", 20, UIKit.ButtonRed, ReturnToVillageAfterDeath);
            UIKit.Place((RectTransform)villageBtn.transform, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(280f, 52f));

            gameOverPanel.SetActive(false);
        }

        private void BuildGwynChoicePanel(RectTransform root)
        {
            var overlay = UIKit.Box(root, "GwynChoice_Overlay", new Color(0.03f, 0.02f, 0.05f, 0.85f));
            overlay.raycastTarget = true;
            UIKit.Stretch(overlay.rectTransform, 0, 0, 0, 0);
            gwynChoicePanel = overlay.gameObject;

            var card = UIKit.Panel(overlay.transform, "GwynChoice_Card", UIKit.Wood).rectTransform;
            UIKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 500f));

            var header = UIKit.Panel(card, "Header", UIKit.WoodDark);
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(788f, 70f));

            var title = UIKit.Label(header.transform, "Title", "PHÁN QUYẾT CHÚA TỂ GWYN", 30, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(title.rectTransform, 16, 4, 16, 4);

            var body = UIKit.Panel(card, "Body", UIKit.WoodDark);
            UIKit.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(788f, 210f));

            var desc = UIKit.Label(body.transform, "Desc",
                "Chúa Tể <b>Gwyn</b> đã gục xuống trước lưỡi kiếm của bạn.\n" +
                "Ngọn lửa cổ đại đang run rẩy — định mệnh của Hầm Ngục và Thị Trấn Londo nằm trong tay bạn:\n\n" +
                $"• <color=#{UIKit.Hex(UIKit.Bad)}><b>TIÊU DIỆT GWYN:</b></color> Chấm dứt hoàn toàn lời nguyền Hầm Ngục và kết thúc game.\n" +
                $"  <i>(File lưu này sẽ đóng lại vĩnh viễn và không thể chơi tiếp)</i>\n\n" +
                $"• <color=#{UIKit.Hex(UIKit.Rep)}><b>PHONG ẤN GWYN:</b></color> Khóa tạm sức mạnh của Gwyn, giữ toàn bộ chiến lợi phẩm\n" +
                $"  và trở về Làng tiếp tục phát triển quán ăn.",
                19, UIKit.Text, TextAnchor.MiddleLeft);
            UIKit.Stretch(desc.rectTransform, 26, 14, 26, 14);

            // 2 Nút lựa chọn lớn
            var killBtn = UIKit.Button(card, "KillGwynBtn", "TIÊU DIỆT GWYN\n<size=14>(Kết thúc game)</size>", 21, UIKit.ButtonRed, ChooseKillGwyn);
            UIKit.Place((RectTransform)killBtn.transform, new Vector2(0.5f, 0f), new Vector2(-190f, 34f), new Vector2(340f, 88f));

            var sealBtn = UIKit.Button(card, "SealGwynBtn", "PHONG ẤN GWYN\n<size=14>(Về Làng chơi tiếp)</size>", 21, UIKit.ButtonBlue, ChooseSealGwyn);
            UIKit.Place((RectTransform)sealBtn.transform, new Vector2(0.5f, 0f), new Vector2(190f, 34f), new Vector2(340f, 88f));

            gwynChoicePanel.SetActive(false);
        }

        private void BuildGwynKillEpiloguePanel(RectTransform root)
        {
            var overlay = UIKit.Box(root, "Epilogue_Overlay", new Color(0.02f, 0.01f, 0.02f, 0.92f));
            overlay.raycastTarget = true;
            UIKit.Stretch(overlay.rectTransform, 0, 0, 0, 0);
            gwynKillEpiloguePanel = overlay.gameObject;

            var card = UIKit.Panel(overlay.transform, "Epilogue_Card", UIKit.Wood).rectTransform;
            UIKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 430f));

            var header = UIKit.Panel(card, "Header", UIKit.WoodDark);
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(728f, 68f));

            var title = UIKit.Label(header.transform, "Title", "HÀNH TRÌNH KẾT THÚC", 32, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(title.rectTransform, 16, 4, 16, 4);

            var body = UIKit.Panel(card, "Body", UIKit.WoodDark);
            UIKit.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -94f), new Vector2(728f, 224f));

            var desc = UIKit.Label(body.transform, "Desc",
                "Ngọn lửa cuối cùng của <b>Gwyn</b> đã tắt lịm.\n\n" +
                "Hầm Ngục sụp đổ vào quên lãng, và câu chuyện về người Đầu Bếp Thợ Săn\n" +
                "của Thị Trấn Londo sẽ còn được kể mãi về sau.\n\n" +
                $"<color=#{UIKit.Hex(UIKit.Highlight)}><b>Cảm ơn bạn đã hoàn thành DUNGEON EATER!</b></color>\n" +
                $"<color=#{UIKit.Hex(UIKit.TextDim)}><i>(File lưu của hành trình này đã được ghi nhận hoàn tất và khóa lại)</i></color>",
                20, UIKit.Text, TextAnchor.MiddleCenter);
            UIKit.Stretch(desc.rectTransform, 26, 14, 26, 14);

            var menuBtn = UIKit.Button(card, "MainMenuBtn", "VỀ MÀN HÌNH CHÍNH", 20, UIKit.ButtonGreen, ConfirmEndGameToTitle);
            UIKit.Place((RectTransform)menuBtn.transform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(280f, 54f));

            gwynKillEpiloguePanel.SetActive(false);
        }
    }
}
