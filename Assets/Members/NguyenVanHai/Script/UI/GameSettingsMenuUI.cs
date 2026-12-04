using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DungeonEater.Core;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.UI;

namespace NguyenVanHai.UI
{
    /// <summary>
    /// Dữ liệu cài đặt game theo đúng đặc tả Dungeon Eater.md (Mục 3.3):
    /// - Âm thanh: Master, BGM, SFX.
    /// - Lối chơi: Damage Numbers, Screen Shake (0-100%), Aim Assist.
    /// - Hiển thị: Fullscreen.
    /// Được lưu bền vững ra file JSON (Application.persistentDataPath/game_settings.json).
    /// </summary>
    [Serializable]
    public class GameSettingsData
    {
        public float masterVolume = 1.0f;
        public float bgmVolume = 0.5f;
        public float sfxVolume = 0.85f;
        public bool showDamageNumbers = true;
        public float screenShake = 0.7f;
        public bool aimAssist = true;
        public bool fullscreen = true;

        public static GameSettingsData CreateDefault() => new GameSettingsData();
    }

    /// <summary>
    /// Bảng Menu Tạm dừng & Cài đặt (Game Settings) dùng chung cho cả 3 Scene (Dungeon / Village / Restaurant).
    /// - Phong cách 100% đồng bộ với UIKit của Hiến (khung 9-slice nâu gỗ, chữ kem có bóng đổ, Canvas 1920x1080).
    /// - Nhấn [Esc] để mở/đóng (tự tránh xung đột khi đang mở Hòm đồ / Shop / Bếp / Hội thoại).
    /// - Lưu cấu hình tự động vào file JSON và áp dụng ngay lập tức cho AudioListener / Screen.
    /// </summary>
    public class GameSettingsMenuUI : MonoBehaviour
    {
        public static GameSettingsMenuUI Instance { get; private set; }
        public static GameSettingsData CurrentSettings { get; private set; } = GameSettingsData.CreateDefault();
        public static event Action<GameSettingsData> OnSettingsChanged;

        [Header("--- Cấu hình Menu ---")]
        [Tooltip("Giữ Menu tồn tại xuyên suốt khi chuyển giữa 3 Scene (DontDestroyOnLoad)")]
        [SerializeField] private bool persistAcrossScenes = true;
        [Tooltip("Phím mở/đóng bảng Cài đặt")]
        [SerializeField] private KeyCode toggleKey = KeyCode.Escape;
        [Tooltip("Tạm dừng thời gian game (Time.timeScale = 0) khi mở bảng cài đặt")]
        [SerializeField] private bool pauseTimeWhenOpen = true;
        [Tooltip("Tên Scene Menu chính khi bấm nút 'Về Menu chính' (mặc định: TitleScreen)")]
        [SerializeField] private string mainMenuSceneName = "TitleScreen";

        private enum SettingsTab { Audio, Gameplay, Controls }

        private RectTransform canvasRoot;
        private GameObject overlayGo;
        private GameObject tabAudioRoot;
        private GameObject tabGameplayRoot;
        private GameObject tabControlsRoot;

        private Image tabAudioBg;
        private Image tabGameplayBg;
        private Image tabControlsBg;

        // Controls trong tab Âm thanh
        private Slider masterSlider;
        private Text masterValueText;
        private Slider bgmSlider;
        private Text bgmValueText;
        private Slider sfxSlider;
        private Text sfxValueText;

        // Controls trong tab Lối chơi
        private Button damageNumBtn;
        private Text damageNumBtnText;
        private Slider shakeSlider;
        private Text shakeValueText;
        private Button aimAssistBtn;
        private Text aimAssistBtnText;
        private Button fullscreenBtn;
        private Text fullscreenBtnText;

        private Text statusFooterText;
        private SettingsTab currentTab = SettingsTab.Audio;
        private bool isOpen = false;
        private bool suppressEvents = false;
        private int lastFrameOtherModalWasOpen = -10;

        public bool IsOpen => isOpen;

        private static string SettingsFilePath => Path.Combine(Application.persistentDataPath, "game_settings.json");

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (persistAcrossScenes && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            LoadSettingsFromDisk();
            ApplySettingsRuntime(false);
            BuildUI();
            Close();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                if (isOpen && pauseTimeWhenOpen) Time.timeScale = 1f;
                Instance = null;
            }
        }

        private void Update()
        {
            if (IsAnyOtherModalOpen())
            {
                lastFrameOtherModalWasOpen = Time.frameCount;
                return;
            }

            if (Input.GetKeyDown(toggleKey))
            {
                // Nếu vừa mới bấm Esc để đóng 1 bảng khác (Inventory/Shop/Cooking) ở cùng frame hoặc frame ngay trước -> không bật Menu đè lên
                if (Time.frameCount - lastFrameOtherModalWasOpen <= 1) return;

                if (isOpen) Close();
                else Open();
            }
        }

        private bool IsAnyOtherModalOpen()
        {
            if (TavernUI.Instance != null && TavernUI.Instance.IsModalOpen) return true;
            if (VillageShopUI.Instance != null && VillageShopUI.Instance.IsOpen) return true;
            if (VillageInventoryUI.Instance != null && VillageInventoryUI.Instance.IsOpen) return true;
            if (VillageDialogueUI.Instance != null && VillageDialogueUI.Instance.IsOpen) return true;

            var dungeonInv = FindObjectOfType<DungeonInventoryUI>();
            if (dungeonInv != null && dungeonInv.IsOpen) return true;

            return false;
        }

        public void Open()
        {
            if (isOpen) return;
            isOpen = true;
            if (overlayGo != null) overlayGo.SetActive(true);
            SyncUIFromData();
            SwitchTab(currentTab);

            if (pauseTimeWhenOpen)
            {
                Time.timeScale = 0f;
            }
        }

        public void Close()
        {
            isOpen = false;
            if (overlayGo != null) overlayGo.SetActive(false);

            if (pauseTimeWhenOpen)
            {
                Time.timeScale = 1f;
            }
        }

        public void Toggle()
        {
            if (isOpen) Close();
            else Open();
        }

        // ========================== LƯU / NẠP / ÁP DỤNG SETTINGS ==========================

        private void LoadSettingsFromDisk()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    var loaded = JsonUtility.FromJson<GameSettingsData>(json);
                    if (loaded != null)
                    {
                        CurrentSettings = loaded;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSettingsMenuUI] Không thể đọc file cài đặt: {ex.Message}");
            }

            CurrentSettings = GameSettingsData.CreateDefault();
        }

        private void SaveSettingsToDisk()
        {
            try
            {
                string json = JsonUtility.ToJson(CurrentSettings, true);
                File.WriteAllText(SettingsFilePath, json);
                SetStatusMessage("Đã lưu cài đặt!");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameSettingsMenuUI] Không thể lưu file cài đặt: {ex.Message}");
            }
        }

        private void ApplySettingsRuntime(bool saveToDisk)
        {
            AudioListener.volume = Mathf.Clamp01(CurrentSettings.masterVolume);
            // Không dùng Screen.fullScreen = ... vì nó giữ độ phân giải cũ (có thể rất thấp) -> hình bị kéo giãn, nhòe
            if (Application.isEditor) Screen.fullScreen = CurrentSettings.fullscreen;
            else DisplayResolution.Apply(CurrentSettings.fullscreen);

            // Áp dụng BGM volume cho SoundManager nếu đang có trong scene
            if (SoundManager.Instance != null)
            {
                var sources = SoundManager.Instance.GetComponents<AudioSource>();
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i].loop)
                        sources[i].volume = Mathf.Clamp01(CurrentSettings.bgmVolume);
                    else
                        sources[i].volume = Mathf.Clamp01(CurrentSettings.sfxVolume);
                }
            }

            if (saveToDisk) SaveSettingsToDisk();
            OnSettingsChanged?.Invoke(CurrentSettings);
        }

        private void ResetToDefaults()
        {
            CurrentSettings = GameSettingsData.CreateDefault();
            SyncUIFromData();
            ApplySettingsRuntime(true);
            SetStatusMessage("Đã khôi phục cài đặt mặc định.");
        }

        private void OnQuitOrMainMenuClicked()
        {
            SaveSettingsToDisk();
            if (pauseTimeWhenOpen) Time.timeScale = 1f;
            isOpen = false;
            if (overlayGo != null) overlayGo.SetActive(false);

            if (!string.IsNullOrEmpty(mainMenuSceneName))
            {
                if (SceneTransitionManager.Instance != null)
                    SceneTransitionManager.Instance.LoadScene(mainMenuSceneName);
                else
                    SceneManager.LoadScene(mainMenuSceneName);
            }
            else
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        // ========================== DỰNG GIAO DIỆN CHUẨN UIKIT HIẾN ==========================

        private void BuildUI()
        {
            canvasRoot = UIKit.Canvas(transform, "GameSettings_Canvas", 200);

            // 1. Nền tối mờ toàn màn hình
            var overlay = UIKit.Box(canvasRoot, "SettingsOverlay", new Color(0f, 0f, 0f, 0.65f));
            overlay.raycastTarget = true;
            UIKit.Stretch(overlay.rectTransform, 0, 0, 0, 0);
            overlayGo = overlay.gameObject;

            // 2. Cửa sổ chính nâu gỗ (920 x 650)
            const float winW = 920f;
            const float winH = 650f;
            var window = UIKit.Panel(overlay.transform, "SettingsWindow", UIKit.Wood).rectTransform;
            window.GetComponent<Image>().raycastTarget = true;
            UIKit.Place(window, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(winW, winH));

            // 3. Header
            var header = UIKit.Panel(window, "Header", UIKit.WoodDark);
            header.raycastTarget = false;
            UIKit.Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(winW - 32f, 72f));

            var title = UIKit.Label(header.transform, "Title", "CÀI ĐẶT & TẠM DỪNG", 28, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -10f), new Vector2(560f, 34f));

            var sub = UIKit.Label(header.transform, "Subtitle", "Dungeon Eater  ·  Cấu hình được tự động lưu và dùng chung cho cả 3 màn", 16, UIKit.TextDim, TextAnchor.UpperLeft);
            UIKit.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -44f), new Vector2(680f, 22f));

            var closeBtn = UIKit.Button(header.transform, "CloseBtn", "X", 24, UIKit.ButtonRed, Close);
            UIKit.Place((RectTransform)closeBtn.transform, new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(48f, 48f));

            // 4. Hàng 3 Tab (Âm thanh / Lối chơi / Phím tắt)
            const float tabY = -102f;
            const float tabW = 284f;
            const float tabH = 44f;

            var bAudio = UIKit.Button(window, "TabAudio", "ÂM THANH", 19, UIKit.ButtonBrown, () => SwitchTab(SettingsTab.Audio));
            UIKit.Place((RectTransform)bAudio.transform, new Vector2(0f, 1f), new Vector2(24f, tabY), new Vector2(tabW, tabH));
            tabAudioBg = bAudio.GetComponent<Image>();

            var bGameplay = UIKit.Button(window, "TabGameplay", "LỐI CHƠI & HIỂN THỊ", 19, UIKit.ButtonBrown, () => SwitchTab(SettingsTab.Gameplay));
            UIKit.Place((RectTransform)bGameplay.transform, new Vector2(0.5f, 1f), new Vector2(0f, tabY), new Vector2(tabW, tabH));
            tabGameplayBg = bGameplay.GetComponent<Image>();

            var bControls = UIKit.Button(window, "TabControls", "BẢNG PHÍM TẮT", 19, UIKit.ButtonBrown, () => SwitchTab(SettingsTab.Controls));
            UIKit.Place((RectTransform)bControls.transform, new Vector2(1f, 1f), new Vector2(-24f, tabY), new Vector2(tabW, tabH));
            tabControlsBg = bControls.GetComponent<Image>();

            // 5. Khung nội dung giữa
            var body = UIKit.Panel(window, "BodyPanel", UIKit.WoodDark).rectTransform;
            UIKit.Place(body, new Vector2(0.5f, 1f), new Vector2(0f, -158f), new Vector2(winW - 48f, 392f));

            BuildAudioTab(body);
            BuildGameplayTab(body);
            BuildControlsTab(body);

            // 6. Footer (3 nút + trạng thái lưu)
            statusFooterText = UIKit.Label(window, "StatusText", "", 16, UIKit.Good, TextAnchor.MiddleLeft);
            UIKit.Place(statusFooterText.rectTransform, new Vector2(0f, 0f), new Vector2(28f, 70f), new Vector2(520f, 24f));

            var resetBtn = UIKit.Button(window, "ResetBtn", "MẶC ĐỊNH", 18, UIKit.ButtonBrown, ResetToDefaults);
            UIKit.Place((RectTransform)resetBtn.transform, new Vector2(0f, 0f), new Vector2(24f, 18f), new Vector2(180f, 46f));

            string quitLabel = string.IsNullOrEmpty(mainMenuSceneName) ? "THOÁT GAME" : "VỀ MENU CHÍNH";
            var quitBtn = UIKit.Button(window, "QuitBtn", quitLabel, 18, UIKit.ButtonRed, OnQuitOrMainMenuClicked);
            UIKit.Place((RectTransform)quitBtn.transform, new Vector2(1f, 0f), new Vector2(-244f, 18f), new Vector2(200f, 46f));

            var resumeBtn = UIKit.Button(window, "ResumeBtn", "TIẾP TỤC [ESC]", 19, UIKit.ButtonGreen, Close);
            UIKit.Place((RectTransform)resumeBtn.transform, new Vector2(1f, 0f), new Vector2(-24f, 18f), new Vector2(208f, 46f));
        }

        private void BuildAudioTab(RectTransform parent)
        {
            var rt = UIKit.Rect("Tab_Audio", parent);
            UIKit.Stretch(rt, 24, 20, 24, 20);
            tabAudioRoot = rt.gameObject;

            masterSlider = CreateSliderRow(rt, "Âm lượng Tổng (Master)", "Điều chỉnh toàn bộ âm thanh trong game", -14f,
                UIKit.Highlight, out masterValueText, v =>
                {
                    if (suppressEvents) return;
                    CurrentSettings.masterVolume = v;
                    masterValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                    ApplySettingsRuntime(true);
                });

            bgmSlider = CreateSliderRow(rt, "Nhạc nền (BGM)", "Âm lượng nhạc nền ở Làng, Quán ăn và Hầm ngục", -122f,
                UIKit.Rep, out bgmValueText, v =>
                {
                    if (suppressEvents) return;
                    CurrentSettings.bgmVolume = v;
                    bgmValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                    ApplySettingsRuntime(true);
                });

            sfxSlider = CreateSliderRow(rt, "Hiệu ứng (SFX)", "Âm thanh chém kiếm, bắn cung, tụ chiêu Boss và nấu ăn", -230f,
                UIKit.Good, out sfxValueText, v =>
                {
                    if (suppressEvents) return;
                    CurrentSettings.sfxVolume = v;
                    sfxValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                    ApplySettingsRuntime(true);
                });
        }

        private void BuildGameplayTab(RectTransform parent)
        {
            var rt = UIKit.Rect("Tab_Gameplay", parent);
            UIKit.Stretch(rt, 24, 20, 24, 20);
            tabGameplayRoot = rt.gameObject;

            damageNumBtn = CreateToggleRow(rt, "Hiển thị số sát thương (Damage Numbers)",
                "Hiện con số sát thương nhảy lên khi đánh trúng quái và Boss", -10f,
                out damageNumBtnText, () =>
                {
                    CurrentSettings.showDamageNumbers = !CurrentSettings.showDamageNumbers;
                    SyncUIFromData();
                    ApplySettingsRuntime(true);
                });

            shakeSlider = CreateSliderRow(rt, "Độ rung màn hình (Screen Shake)",
                "Điều chỉnh chấn động khi trúng đòn nặng hoặc Boss dậm đất (0% - 100%)", -92f,
                UIKit.Highlight, out shakeValueText, v =>
                {
                    if (suppressEvents) return;
                    CurrentSettings.screenShake = v;
                    shakeValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                    ApplySettingsRuntime(true);
                });

            aimAssistBtn = CreateToggleRow(rt, "Hỗ trợ ngắm cung (Aim Assist)",
                "Tự động căn nhẹ góc bắn ±10° về phía quái gần nhất khi dùng cung", -200f,
                out aimAssistBtnText, () =>
                {
                    CurrentSettings.aimAssist = !CurrentSettings.aimAssist;
                    SyncUIFromData();
                    ApplySettingsRuntime(true);
                });

            fullscreenBtn = CreateToggleRow(rt, "Chế độ Toàn màn hình (Fullscreen)",
                "Chuyển đổi giữa chế độ toàn màn hình và cửa sổ", -282f,
                out fullscreenBtnText, () =>
                {
                    CurrentSettings.fullscreen = !CurrentSettings.fullscreen;
                    SyncUIFromData();
                    ApplySettingsRuntime(true);
                });
        }

        private void BuildControlsTab(RectTransform parent)
        {
            var rt = UIKit.Rect("Tab_Controls", parent);
            UIKit.Stretch(rt, 24, 18, 24, 18);
            tabControlsRoot = rt.gameObject;

            var leftCol = UIKit.Panel(rt, "LeftCol", UIKit.Slot).rectTransform;
            UIKit.Place(leftCol, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(400f, 352f));

            var leftTitle = UIKit.Label(leftCol, "Title", "CHIẾN ĐẤU (DUNGEON)", 20, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(leftTitle.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(368f, 28f));

            var leftBody = UIKit.Label(leftCol, "Body",
                "<b>[W A S D]</b>   Di chuyển 8 hướng\n" +
                "<b>[Chuột trái / J]</b>   Đánh thường / Bắn cung\n" +
                "<b>[Chuột phải / K]</b>   Đánh mạnh / Gồng cung\n" +
                "<b>[E]</b>   Kỹ năng vũ khí\n" +
                "<b>[Space]</b>   Lướt né đòn (Dash)\n" +
                "<b>[Q]</b>   Đổi Kiếm / Cung\n" +
                "<b>[Tab] / [R]</b>   Chọn ô Quick Item / Dùng - Ném\n" +
                "<b>[1 - 4]</b>   Dùng nhanh Quick Item",
                18, UIKit.Text, TextAnchor.UpperLeft);
            UIKit.Place(leftBody.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -50f), new Vector2(368f, 290f));

            var rightCol = UIKit.Panel(rt, "RightCol", UIKit.Slot).rectTransform;
            UIKit.Place(rightCol, new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(400f, 352f));

            var rightTitle = UIKit.Label(rightCol, "Title", "LÀNG & NHÀ HÀNG", 20, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(rightTitle.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(368f, 28f));

            var rightBody = UIKit.Label(rightCol, "Body",
                "<b>[W A S D]</b>   Di chuyển quanh Làng / Quán\n" +
                "<b>[F]</b>   Tương tác (Dungeon & Quán ăn)\n" +
                "<b>[E]</b>   Nói chuyện NPC / Vào Tiệm (Làng)\n" +
                "<b>[I]</b>   Mở / Đóng Hòm đồ (Balo)\n" +
                "<b>[1 - 5]</b>   Giao món nhanh cho khách\n" +
                "<b>[Esc]</b>   Đóng bảng / Mở Cài đặt\n\n" +
                $"<color=#{UIKit.Hex(UIKit.TextDim)}>Mẹo: Lưu tiến trình trò chơi bằng cách ngủ tại giường trong Nhà hàng.</color>",
                18, UIKit.Text, TextAnchor.UpperLeft);
            UIKit.Place(rightBody.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -50f), new Vector2(368f, 290f));
        }

        private Slider CreateSliderRow(RectTransform parent, string titleText, string descText, float y,
            Color fillColor, out Text valueLabel, Action<float> onChanged)
        {
            var row = UIKit.Panel(parent, "Row_" + titleText, UIKit.Slot).rectTransform;
            UIKit.Place(row, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(824f, 94f));

            var title = UIKit.Label(row, "Title", titleText, 20, UIKit.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(540f, 26f));

            var desc = UIKit.Label(row, "Desc", descText, 15, UIKit.TextDim, TextAnchor.UpperLeft);
            UIKit.Place(desc.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -38f), new Vector2(680f, 22f));

            valueLabel = UIKit.Label(row, "Val", "100%", 22, fillColor, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(valueLabel.rectTransform, new Vector2(1f, 1f), new Vector2(-18f, -10f), new Vector2(100f, 30f));

            // Dựng Slider bằng UIKit (nền tối + fill màu + tay cầm pixel sắc nét)
            var sliderRt = UIKit.Rect("Slider", row);
            UIKit.Place(sliderRt, new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(788f, 24f));

            var bg = UIKit.Box(sliderRt, "Background", UIKit.BarBack);
            UIKit.Stretch(bg.rectTransform, 0, 5, 0, 5);

            var fillArea = UIKit.Rect("FillArea", sliderRt);
            UIKit.Stretch(fillArea, 0, 5, 0, 5);
            var fillImg = UIKit.Box(fillArea, "Fill", fillColor);
            UIKit.Stretch(fillImg.rectTransform, 0, 0, 0, 0);

            var handleArea = UIKit.Rect("HandleArea", sliderRt);
            UIKit.Stretch(handleArea, 10, 0, 10, 0);
            var handleImg = UIKit.Panel(handleArea, "Handle", UIKit.Text);
            handleImg.rectTransform.sizeDelta = new Vector2(20f, 24f);

            var slider = sliderRt.gameObject.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fillImg.rectTransform;
            slider.handleRect = handleImg.rectTransform;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));

            return slider;
        }

        private Button CreateToggleRow(RectTransform parent, string titleText, string descText, float y,
            out Text btnLabel, Action onToggle)
        {
            var row = UIKit.Panel(parent, "Toggle_" + titleText, UIKit.Slot).rectTransform;
            UIKit.Place(row, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(824f, 70f));

            var title = UIKit.Label(row, "Title", titleText, 20, UIKit.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(610f, 26f));

            var desc = UIKit.Label(row, "Desc", descText, 15, UIKit.TextDim, TextAnchor.UpperLeft);
            UIKit.Place(desc.rectTransform, new Vector2(0f, 1f), new Vector2(18f, -40f), new Vector2(610f, 22f));

            var btn = UIKit.Button(row, "ToggleBtn", "BẬT", 18, UIKit.ButtonGreen, onToggle, out btnLabel);
            UIKit.Place((RectTransform)btn.transform, new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(130f, 42f));
            return btn;
        }

        private void SwitchTab(SettingsTab tab)
        {
            currentTab = tab;
            if (tabAudioRoot != null) tabAudioRoot.SetActive(tab == SettingsTab.Audio);
            if (tabGameplayRoot != null) tabGameplayRoot.SetActive(tab == SettingsTab.Gameplay);
            if (tabControlsRoot != null) tabControlsRoot.SetActive(tab == SettingsTab.Controls);

            if (tabAudioBg != null) tabAudioBg.color = tab == SettingsTab.Audio ? UIKit.WoodLight : UIKit.ButtonBrown;
            if (tabGameplayBg != null) tabGameplayBg.color = tab == SettingsTab.Gameplay ? UIKit.WoodLight : UIKit.ButtonBrown;
            if (tabControlsBg != null) tabControlsBg.color = tab == SettingsTab.Controls ? UIKit.WoodLight : UIKit.ButtonBrown;
        }

        private void SyncUIFromData()
        {
            suppressEvents = true;

            if (masterSlider != null) masterSlider.value = CurrentSettings.masterVolume;
            if (masterValueText != null) masterValueText.text = $"{Mathf.RoundToInt(CurrentSettings.masterVolume * 100f)}%";

            if (bgmSlider != null) bgmSlider.value = CurrentSettings.bgmVolume;
            if (bgmValueText != null) bgmValueText.text = $"{Mathf.RoundToInt(CurrentSettings.bgmVolume * 100f)}%";

            if (sfxSlider != null) sfxSlider.value = CurrentSettings.sfxVolume;
            if (sfxValueText != null) sfxValueText.text = $"{Mathf.RoundToInt(CurrentSettings.sfxVolume * 100f)}%";

            if (shakeSlider != null) shakeSlider.value = CurrentSettings.screenShake;
            if (shakeValueText != null) shakeValueText.text = $"{Mathf.RoundToInt(CurrentSettings.screenShake * 100f)}%";

            ApplyToggleVisual(damageNumBtn, damageNumBtnText, CurrentSettings.showDamageNumbers);
            ApplyToggleVisual(aimAssistBtn, aimAssistBtnText, CurrentSettings.aimAssist);
            ApplyToggleVisual(fullscreenBtn, fullscreenBtnText, CurrentSettings.fullscreen);

            suppressEvents = false;
        }

        private static void ApplyToggleVisual(Button btn, Text label, bool isOn)
        {
            if (btn == null || label == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = isOn ? UIKit.ButtonGreen : UIKit.ButtonRed;
            label.text = isOn ? "ĐANG BẬT" : "ĐANG TẮT";
        }

        private void SetStatusMessage(string msg)
        {
            if (statusFooterText != null) statusFooterText.text = msg;
        }
    }
}

