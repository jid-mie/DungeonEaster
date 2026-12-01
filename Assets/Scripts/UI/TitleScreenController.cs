using System.Collections.Generic;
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
    /// Màn hình Tiêu đề (TitleScreen) — 100% đồng bộ phong cách UIKit của Hiến (Cách A — 6 nút):
    /// - TIẾP TỤC    : Vào thẳng file save chơi gần nhất còn chơi được (tự mờ nếu trống hoặc đã khóa).
    /// - TẢI GAME    : Mở Bảng 3 Ô Save (xem tiến trình, chọn ô chơi tiếp, xem ô Đã Kết Thúc Gwyn, xóa ô).
    /// - CHƠI MỚI    : Mở Bảng 3 Ô Save ở chế độ tạo mới (chọn ô trống hoặc ghi đè -> chạy Prologue).
    /// - CÀI ĐẶT     : Mở GameSettingsMenuUI.
    /// - NHÓM TÁC GIẢ: Thông tin nhóm 65CNTT.
    /// - THOÁT       : Thoát game.
    /// </summary>
    public class TitleScreenController : MonoBehaviour
    {
        private enum SaveModalMode
        {
            Load = 0,
            NewGame = 1
        }

        private class SlotRowUI
        {
            public Text titleLabel;
            public Text detailLabel;
            public Text statusBadge;
            public Button primaryBtn;
            public Text primaryBtnText;
            public Image primaryBtnImg;
            public Button deleteBtn;
        }

        [Header("--- Cấu hình Chuyển Scene ---")]
        [Tooltip("Scene khởi đầu khi bấm Tiếp Tục / Tải Game (mặc định: Restaurant_Hien)")]
        [SerializeField] private string restaurantSceneName = "Restaurant_Hien";
        [Tooltip("Điểm Spawn trong Restaurant_Hien khi vào game (mặc định: Bed)")]
        [SerializeField] private string startSpawnId = "Bed";

        private GameObject creditsModal;
        private GameObject saveSlotsModal;
        private Text saveModalTitleText;
        private Text saveModalHintText;
        private readonly List<SlotRowUI> slotRows = new List<SlotRowUI>();
        private SaveModalMode currentModalMode = SaveModalMode.Load;

        private Button continueButton;
        private Button loadButton;
        private Text promptLabel;

        private void Awake()
        {
            BuildTitleUI();
        }

        private void Start()
        {
            Time.timeScale = 1f;
            RefreshMainButtons();
        }

        private void Update()
        {
            if (promptLabel != null)
            {
                float alpha = 0.55f + 0.45f * Mathf.PingPong(Time.unscaledTime * 1.4f, 1f);
                var c = UIKit.Highlight;
                promptLabel.color = new Color(c.r, c.g, c.b, alpha);
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (saveSlotsModal != null && saveSlotsModal.activeSelf)
                {
                    saveSlotsModal.SetActive(false);
                }
                else if (creditsModal != null && creditsModal.activeSelf)
                {
                    creditsModal.SetActive(false);
                }
            }
        }

        public void ContinueGame()
        {
            int latest = GameSessionManager.GetLatestPlayableSlot();
            if (latest <= 0) return;

            SoundManager.Instance?.PlayCoin();
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.ContinueSavedGameFromSlot(latest, restaurantSceneName, startSpawnId);
            }
            else
            {
                LoadRestaurantFallback();
            }
        }

        public void OpenLoadGameModal()
        {
            SoundManager.Instance?.PlayCoin();
            OpenSaveModal(SaveModalMode.Load);
        }

        public void StartNewGame()
        {
            SoundManager.Instance?.PlayCook();
            OpenSaveModal(SaveModalMode.NewGame);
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

        private void RefreshMainButtons()
        {
            if (continueButton != null)
                continueButton.interactable = GameSessionManager.HasAnyPlayableSave;

            if (loadButton != null)
                loadButton.interactable = GameSessionManager.HasAnySaveFile;
        }

        private void OpenSaveModal(SaveModalMode mode)
        {
            currentModalMode = mode;
            if (creditsModal != null) creditsModal.SetActive(false);
            if (saveSlotsModal != null) saveSlotsModal.SetActive(true);
            RefreshSaveSlotsModal();
        }

        private void RefreshSaveSlotsModal()
        {
            if (saveModalTitleText != null)
            {
                saveModalTitleText.text = currentModalMode == SaveModalMode.Load
                    ? "TẢI GAME — CHỌN Ô LƯU (3 SLOT)"
                    : "CHƠI MỚI — CHỌN Ô LƯU ĐỂ BẮT ĐẦU";
            }

            if (saveModalHintText != null)
            {
                saveModalHintText.text = currentModalMode == SaveModalMode.Load
                    ? "Chọn một ô lưu đang chơi để tiếp tục. Các ô đã Tiêu diệt Gwyn bị khóa vĩnh viễn."
                    : "Chọn ô trống để bắt đầu hành trình mới, hoặc bấm Ghi Đè vào ô cũ.";
            }

            var summaries = GameSessionManager.GetAllSlotSummaries();
            for (int i = 0; i < slotRows.Count && i < summaries.Count; i++)
            {
                var row = slotRows[i];
                var s = summaries[i];
                int slotIdx = s.slotIndex;

                row.primaryBtn.onClick.RemoveAllListeners();
                row.deleteBtn.onClick.RemoveAllListeners();

                if (!s.exists)
                {
                    row.titleLabel.text = $"Ô LƯU #{slotIdx}  —  <color=#{UIKit.Hex(UIKit.TextDim)}>TRỐNG</color>";
                    row.detailLabel.text = "Chưa có dữ liệu lưu trong ô này.";
                    row.statusBadge.text = "";
                    row.deleteBtn.gameObject.SetActive(false);

                    if (currentModalMode == SaveModalMode.NewGame)
                    {
                        row.primaryBtn.interactable = true;
                        row.primaryBtnText.text = "TẠO MỚI";
                        row.primaryBtnImg.color = UIKit.ButtonGreen;
                        row.primaryBtn.onClick.AddListener(() => OnStartNewInSlot(slotIdx));
                    }
                    else
                    {
                        row.primaryBtn.interactable = false;
                        row.primaryBtnText.text = "TRỐNG";
                        row.primaryBtnImg.color = UIKit.Slot;
                    }
                }
                else
                {
                    string sealInfo = s.gwynSealedCount > 0 ? $"  ·  Đã phong ấn Gwyn x{s.gwynSealedCount}" : "";
                    row.titleLabel.text = $"Ô LƯU #{slotIdx}  ·  <color=#{UIKit.Hex(UIKit.Highlight)}>NGÀY {s.currentDay}</color>  ·  <color=#{UIKit.Hex(UIKit.Gold)}>{UIKit.FormatNumber(s.gold)} G</color>";
                    row.detailLabel.text = $"Danh tiếng: {s.reputation}  ·  Tầng: {s.unlockedFloor}{sealInfo}  ·  Lưu lúc: {s.savedTimestamp}";

                    row.deleteBtn.gameObject.SetActive(true);
                    row.deleteBtn.onClick.AddListener(() => OnDeleteSlot(slotIdx));

                    if (s.isGameEnded)
                    {
                        row.statusBadge.text = $"<color=#{UIKit.Hex(UIKit.Bad)}>[ ĐÃ KẾT THÚC — TIÊU DIỆT GWYN ]</color>";
                        if (currentModalMode == SaveModalMode.Load)
                        {
                            row.primaryBtn.interactable = false;
                            row.primaryBtnText.text = "ĐÃ KHÓA";
                            row.primaryBtnImg.color = UIKit.Slot;
                        }
                        else
                        {
                            row.primaryBtn.interactable = true;
                            row.primaryBtnText.text = "GHI ĐÈ MỚI";
                            row.primaryBtnImg.color = UIKit.ButtonBrown;
                            row.primaryBtn.onClick.AddListener(() => OnStartNewInSlot(slotIdx));
                        }
                    }
                    else
                    {
                        row.statusBadge.text = $"<color=#{UIKit.Hex(UIKit.Good)}>[ ĐANG CHƠI ]</color>";
                        if (currentModalMode == SaveModalMode.Load)
                        {
                            row.primaryBtn.interactable = true;
                            row.primaryBtnText.text = "CHƠI TIẾP";
                            row.primaryBtnImg.color = UIKit.ButtonBlue;
                            row.primaryBtn.onClick.AddListener(() => OnContinueSlot(slotIdx));
                        }
                        else
                        {
                            row.primaryBtn.interactable = true;
                            row.primaryBtnText.text = "GHI ĐÈ MỚI";
                            row.primaryBtnImg.color = UIKit.ButtonBrown;
                            row.primaryBtn.onClick.AddListener(() => OnStartNewInSlot(slotIdx));
                        }
                    }
                }
            }

            RefreshMainButtons();
        }

        private void OnContinueSlot(int slotIndex)
        {
            SoundManager.Instance?.PlayCoin();
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.ContinueSavedGameFromSlot(slotIndex, restaurantSceneName, startSpawnId);
            }
            else
            {
                LoadRestaurantFallback();
            }
        }

        private void OnStartNewInSlot(int slotIndex)
        {
            SoundManager.Instance?.PlayCook();
            if (GameSessionManager.Instance != null)
            {
                DungeonEater.TranHuuHau.Prologue.PrologueDirector.StartNewGameWithPrologue(slotIndex);
            }
            else
            {
                LoadRestaurantFallback();
            }
        }

        private void OnDeleteSlot(int slotIndex)
        {
            SoundManager.Instance?.PlaySwordSlash();
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.DeleteSlot(slotIndex);
            }
            else
            {
                string path = GameSessionManager.GetSlotFilePath(slotIndex);
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
            RefreshSaveSlotsModal();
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
            UIKit.Place(promptLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(820f, 34f));

            // Thanh 6 nút ở dưới giữa màn hình (Cách A: Tiếp Tục, Tải Game, Chơi Mới, Cài Đặt, Nhóm Tác Giả, Thoát)
            var bar = UIKit.Panel(root, "ButtonBar", UIKit.Wood);
            UIKit.Place(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1140f, 72f));

            const float btnW = 174f;
            const float btnH = 48f;
            const float gap = 12f;
            float startX = 18f;

            continueButton = UIKit.Button(bar.transform, "ContinueBtn", "TIẾP TỤC", 18, UIKit.ButtonGreen, ContinueGame);
            UIKit.Place((RectTransform)continueButton.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 0, 0f), new Vector2(btnW, btnH));

            loadButton = UIKit.Button(bar.transform, "LoadBtn", "TẢI GAME", 18, UIKit.ButtonBlue, OpenLoadGameModal);
            UIKit.Place((RectTransform)loadButton.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 1, 0f), new Vector2(btnW, btnH));

            var newGameBtn = UIKit.Button(bar.transform, "NewGameBtn", "CHƠI MỚI", 18, UIKit.ButtonBrown, StartNewGame);
            UIKit.Place((RectTransform)newGameBtn.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 2, 0f), new Vector2(btnW, btnH));

            var settingsBtn = UIKit.Button(bar.transform, "SettingsBtn", "CÀI ĐẶT", 18, UIKit.ButtonBrown, OpenSettings);
            UIKit.Place((RectTransform)settingsBtn.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 3, 0f), new Vector2(btnW, btnH));

            var creditsBtn = UIKit.Button(bar.transform, "CreditsBtn", "NHÓM TÁC GIẢ", 17, UIKit.ButtonBrown, ToggleCredits);
            UIKit.Place((RectTransform)creditsBtn.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 4, 0f), new Vector2(btnW, btnH));

            var quitBtn = UIKit.Button(bar.transform, "QuitBtn", "THOÁT", 18, UIKit.ButtonRed, QuitGame);
            UIKit.Place((RectTransform)quitBtn.transform, new Vector2(0f, 0.5f), new Vector2(startX + (btnW + gap) * 5, 0f), new Vector2(btnW, btnH));

            BuildSaveSlotsModal(root);
            BuildCreditsModal(root);
        }

        private void BuildSaveSlotsModal(RectTransform root)
        {
            var overlay = UIKit.Box(root, "SaveSlotsOverlay", new Color(0f, 0f, 0f, 0.72f));
            overlay.raycastTarget = true;
            UIKit.Stretch(overlay.rectTransform, 0, 0, 0, 0);
            saveSlotsModal = overlay.gameObject;

            var card = UIKit.Panel(overlay.transform, "SaveSlotsCard", UIKit.Wood).rectTransform;
            UIKit.Place(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 540f));

            var header = UIKit.Panel(card, "Header", UIKit.WoodDark);
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(848f, 60f));

            saveModalTitleText = UIKit.Label(header.transform, "Title", "CHỌN Ô LƯU", 23, UIKit.Highlight, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(saveModalTitleText.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(740f, 36f));

            var closeBtn = UIKit.Button(header.transform, "CloseBtn", "X", 22, UIKit.ButtonRed, () => saveSlotsModal.SetActive(false));
            UIKit.Place((RectTransform)closeBtn.transform, new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(42f, 42f));

            saveModalHintText = UIKit.Label(card, "Hint", "", 16, UIKit.TextDim, TextAnchor.MiddleLeft, FontStyle.Italic);
            UIKit.Place(saveModalHintText.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -84f), new Vector2(836f, 26f));

            slotRows.Clear();
            for (int i = 0; i < GameSessionManager.MaxSaveSlots; i++)
            {
                var rowPanel = UIKit.Panel(card, $"SlotRow_{i + 1}", UIKit.WoodDark);
                UIKit.Place(rowPanel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f - i * 116f), new Vector2(848f, 104f));

                var row = new SlotRowUI();
                row.titleLabel = UIKit.Label(rowPanel.transform, "Title", "", 21, UIKit.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.Place(row.titleLabel.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(560f, 30f));

                row.detailLabel = UIKit.Label(rowPanel.transform, "Detail", "", 16, UIKit.TextDim, TextAnchor.MiddleLeft);
                UIKit.Place(row.detailLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, -2f), new Vector2(560f, 26f));

                row.statusBadge = UIKit.Label(rowPanel.transform, "Badge", "", 15, UIKit.Highlight, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIKit.Place(row.statusBadge.rectTransform, new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(560f, 24f));

                row.primaryBtn = UIKit.Button(rowPanel.transform, "PrimaryBtn", "CHƠI TIẾP", 17, UIKit.ButtonBlue, null, out row.primaryBtnText);
                row.primaryBtnImg = row.primaryBtn.GetComponent<Image>();
                UIKit.Place((RectTransform)row.primaryBtn.transform, new Vector2(1f, 0.5f), new Vector2(-112f, 0f), new Vector2(150f, 46f));

                row.deleteBtn = UIKit.Button(rowPanel.transform, "DeleteBtn", "XÓA", 16, UIKit.ButtonRed, null);
                UIKit.Place((RectTransform)row.deleteBtn.transform, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(84f, 46f));

                slotRows.Add(row);
            }

            var backBtn = UIKit.Button(card, "BackBtn", "QUAY LẠI [ESC]", 18, UIKit.ButtonBrown, () => saveSlotsModal.SetActive(false));
            UIKit.Place((RectTransform)backBtn.transform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(210f, 44f));

            saveSlotsModal.SetActive(false);
        }

        private void BuildCreditsModal(RectTransform root)
        {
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
        }
    }
}
