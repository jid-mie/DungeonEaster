using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DungeonEater.Core;
using DungeonEater.Session;
using DungeonEater.Tavern;
using NguyenVanHai.UI;

namespace DungeonEater.UI
{
    /// <summary>
    /// Màn hình Tiêu đề (TitleScreen) — đồng bộ phong cách UIKit của Hiến và kết nối thẳng vào Restaurant_Hien:
    /// - Tiếp Tục (hiện sáng nếu đã có file save) / Chơi Mới -> Fade vào Restaurant_Hien (tại Spawn_Bed).
    /// - Cài Đặt -> mở trực tiếp GameSettingsMenuUI.
    /// - Nhóm Tác Giả -> hiển thị thông tin nhóm 65CNTT.
    /// - Thoát game.
    /// </summary>
    public class TitleScreenController : MonoBehaviour
    {
        [Header("--- Cấu hình Chuyển Scene ---")]
        [Tooltip("Scene khởi đầu khi bấm Chơi Mới / Tiếp Tục (mặc định: Restaurant_Hien)")]
        [SerializeField] private string restaurantSceneName = "Restaurant_Hien";
        [Tooltip("Điểm Spawn trong Restaurant_Hien khi vào game (mặc định: Bed)")]
        [SerializeField] private string startSpawnId = "Bed";

        private GameObject creditsModal;
        private GameObject confirmNewGameModal;
        private Button continueButton;
        private Text promptLabel;

        private void Awake()
        {
            BuildTitleUI();
        }

        private void Start()
        {
            RefreshContinueButton();
        }

        private void Update()
        {
            if (promptLabel != null)
            {
                float alpha = 0.55f + 0.45f * Mathf.PingPong(Time.unscaledTime * 1.4f, 1f);
                var c = UIKit.Highlight;
                promptLabel.color = new Color(c.r, c.g, c.b, alpha);
            }

            if (Input.GetKeyDown(KeyCode.Escape) && creditsModal != null && creditsModal.activeSelf)
            {
                creditsModal.SetActive(false);
            }
            if (Input.GetKeyDown(KeyCode.Escape) && confirmNewGameModal != null && confirmNewGameModal.activeSelf)
            {
                confirmNewGameModal.SetActive(false);
            }
        }

        public void ContinueGame()
        {
            SoundManager.Instance?.PlayCoin();
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.ContinueSavedGame(restaurantSceneName, startSpawnId);
            }
            else
            {
                LoadRestaurantFallback();
            }
        }

        public void StartNewGame()
        {
            // Đã có save: hỏi lại trước khi xóa (trước đây bấm nhầm CHƠI MỚI là mất save ngay)
            if (GameSessionManager.HasSaveFile && confirmNewGameModal != null && !confirmNewGameModal.activeSelf)
            {
                SoundManager.Instance?.PlayCoin();
                confirmNewGameModal.SetActive(true);
                return;
            }
            if (confirmNewGameModal != null) confirmNewGameModal.SetActive(false);

            SoundManager.Instance?.PlayCook();
            if (GameSessionManager.Instance != null)
            {
                // Chơi mới: bắt đầu bằng cutscene mở đầu trong hầm ngục (tỉnh dậy → nhặt vũ khí → ra làng → nhận quán)
                DungeonEater.TranHuuHau.Prologue.PrologueDirector.StartNewGameWithPrologue();
            }
            else
            {
                LoadRestaurantFallback();
            }
        }

        public void OpenSettings()
        {
            SoundManager.Instance?.PlaySwordSlash();
            if (GameSettingsMenuUI.Instance != null)
            {
                GameSettingsMenuUI.Instance.Open();
            }
            else
            {
                Debug.LogWarning("[TitleScreenController] Chưa có GameSettingsMenuUI (GameCore) trong TitleScreen!");
            }
        }

        public void ToggleCredits()
        {
            SoundManager.Instance?.PlayCoin();
            if (creditsModal != null)
            {
                creditsModal.SetActive(!creditsModal.activeSelf);
            }
        }

        public void QuitGame()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void LoadRestaurantFallback()
        {
            if (SceneTransitionManager.Instance != null)
                SceneTransitionManager.Instance.LoadScene(restaurantSceneName);
            else
                SceneManager.LoadScene(restaurantSceneName);
        }

        private void RefreshContinueButton()
        {
            if (continueButton != null)
            {
                continueButton.interactable = GameSessionManager.HasSaveFile;
            }
        }

        // ========================== DỰNG GIAO DIỆN CHUẨN UIKIT HIẾN ==========================

        private void BuildTitleUI()
        {
            var root = UIKit.Canvas(transform, "TitleScreen_UI_Canvas", 100);

            // Dải gỗ tối che dòng "PRESS ANY KEY TO START" in sẵn trong ảnh nền (game dùng nút bấm, không phải "any key")
            // để dòng giới thiệu không bị chồng chữ.
            var promptStrip = UIKit.Panel(root, "PromptStrip", UIKit.WoodDark);
            UIKit.Place(promptStrip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(880f, 64f));

            // Dòng nhắc nhẹ phía trên thanh nút
            promptLabel = UIKit.Label(root, "Prompt", "SĂN QUÁI  ·  NẤU ĂN  ·  PHÁT TRIỂN NHÀ HÀNG", 22, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(promptLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(780f, 34f));

            // Thanh 5 nút ở dưới giữa màn hình
            var bar = UIKit.Panel(root, "ButtonBar", UIKit.Wood);
            UIKit.Place(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(960f, 72f));

            const float btnW = 176f;
            const float btnH = 48f;
            const float gap = 12f;
            float startX = 16f;

            continueButton = UIKit.Button(bar.transform, "ContinueBtn", "TIẾP TỤC", 19, UIKit.ButtonBlue, ContinueGame);
            UIKit.Place((RectTransform)continueButton.transform, new Vector2(0f, 0.5f), new Vector2(startX, 0f), new Vector2(btnW, btnH));

            var newGameBtn = UIKit.Button(bar.transform, "NewGameBtn", "CHƠI MỚI", 19, UIKit.ButtonGreen, StartNewGame);
            UIKit.Place((RectTransform)newGameBtn.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 1, 0f), new Vector2(btnW, btnH));

            var settingsBtn = UIKit.Button(bar.transform, "SettingsBtn", "CÀI ĐẶT", 19, UIKit.ButtonBrown, OpenSettings);
            UIKit.Place((RectTransform)settingsBtn.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 2, 0f), new Vector2(btnW, btnH));

            var creditsBtn = UIKit.Button(bar.transform, "CreditsBtn", "NHÓM TÁC GIẢ", 18, UIKit.ButtonBrown, ToggleCredits);
            UIKit.Place((RectTransform)creditsBtn.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 3, 0f), new Vector2(btnW, btnH));

            var quitBtn = UIKit.Button(bar.transform, "QuitBtn", "THOÁT", 19, UIKit.ButtonRed, QuitGame);
            UIKit.Place((RectTransform)quitBtn.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 4, 0f), new Vector2(btnW, btnH));

            // Modal Nhóm Tác Giả
            var overlay = UIKit.Box(root, "CreditsOverlay", new Color(0f, 0f, 0f, 0.65f));
            overlay.raycastTarget = true;
            UIKit.Stretch(overlay.rectTransform, 0, 0, 0, 0);
            creditsModal = overlay.gameObject;

            var card = UIKit.Panel(overlay.transform, "CreditsCard", UIKit.Wood).rectTransform;
            UIKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 390f));

            var header = UIKit.Panel(card, "Header", UIKit.WoodDark);
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(588f, 60f));
            var cTitle = UIKit.Label(header.transform, "Title", "NHÓM PHÁT TRIỂN DUNGEON EATER", 24, UIKit.Highlight, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(cTitle.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(480f, 34f));

            var closeBtn = UIKit.Button(header.transform, "CloseBtn", "X", 22, UIKit.ButtonRed, () => creditsModal.SetActive(false));
            UIKit.Place((RectTransform)closeBtn.transform, new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(42f, 42f));

            var body = UIKit.Panel(card, "Body", UIKit.WoodDark);
            UIKit.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(588f, 224f));

            var info = UIKit.Label(body.transform, "Info",
                "<b>TRƯỜNG ĐẠI HỌC THỦY LỢI - KHOA CÔNG NGHỆ THÔNG TIN</b>\n" +
                "Môn học: Thiết kế & Phát triển Game (Lớp 65CNTT)\n" +
                "GVHD: Trương Xuân Nam\n\n" +
                "• <b>Nguyễn Văn Hải</b> (2351060441) — Trưởng nhóm\n" +
                "• <b>Nguyễn Minh Hiệp</b> (2351060445) — Thành viên\n" +
                "• <b>Ngô Văn Hiến</b> (2351060444) — Thành viên\n" +
                "• <b>Trần Hữu Hậu</b> (2351060443) — Thành viên",
                18, UIKit.Text, TextAnchor.UpperLeft);
            UIKit.Stretch(info.rectTransform, 20, 14, 20, 16);

            var okBtn = UIKit.Button(card, "OkBtn", "ĐÓNG [ESC]", 18, UIKit.ButtonGreen, () => creditsModal.SetActive(false));
            UIKit.Place((RectTransform)okBtn.transform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(180f, 44f));

            creditsModal.SetActive(false);

            BuildConfirmNewGameModal(root);
        }

        private void BuildConfirmNewGameModal(Transform root)
        {
            var overlay = UIKit.Box(root, "ConfirmNewGameOverlay", new Color(0f, 0f, 0f, 0.65f));
            overlay.raycastTarget = true;
            UIKit.Stretch(overlay.rectTransform, 0, 0, 0, 0);
            confirmNewGameModal = overlay.gameObject;

            var card = UIKit.Panel(overlay.transform, "ConfirmCard", UIKit.Wood).rectTransform;
            UIKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 260f));

            var msg = UIKit.Label(card, "Message",
                "<b>BẮT ĐẦU CHƠI MỚI?</b>\n\nTiến trình đã lưu (ngày, vàng, đồ, nâng cấp) sẽ bị <b>xóa vĩnh viễn</b>.",
                21, UIKit.Text, TextAnchor.MiddleCenter);
            UIKit.Place(msg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(560f, 140f));

            var yesBtn = UIKit.Button(card, "YesBtn", "XÓA & CHƠI MỚI", 18, UIKit.ButtonRed, StartNewGame);
            UIKit.Place((RectTransform)yesBtn.transform, new Vector2(0.5f, 0f), new Vector2(-120f, 24f), new Vector2(220f, 48f));

            var noBtn = UIKit.Button(card, "NoBtn", "HỦY", 18, UIKit.ButtonGreen, () => confirmNewGameModal.SetActive(false));
            UIKit.Place((RectTransform)noBtn.transform, new Vector2(0.5f, 0f), new Vector2(120f, 24f), new Vector2(220f, 48f));

            confirmNewGameModal.SetActive(false);
        }
    }
}
