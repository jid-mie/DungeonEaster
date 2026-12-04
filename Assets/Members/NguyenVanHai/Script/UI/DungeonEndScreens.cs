using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using DungeonEater.Session;
using NguyenVanHai.Dungeon;
using NguyenVanHai.Enemies;

namespace NguyenVanHai.UI
{
    /// <summary>
    /// Màn hình Kết thúc trận đấu trong Dungeon:
    /// 1. Màn hình Thua trận (Game Over): Khi Player HP = 0, thông báo mất 50% nguyên liệu theo TaiLieu.md, có nút Chơi lại.
    /// 2. Sau khi hạ Gwyn, cổng cuối mở lựa chọn kết cục.
    /// </summary>
    public class DungeonEndScreens : MonoBehaviour
    {
        [Header("Sprites màn hình kết thúc (nếu có)")]
        [SerializeField] private Sprite gameOverSprite;
        [SerializeField] private Sprite victorySprite;

        private GameObject gameOverPanel;
        private GameObject victoryPanel;
        private GameObject endingChoices;
        private Button endingContinueButton;
        private Text endingContinueLabel;
        private Text endingTitle;
        private Text endingDescription;
        private string chosenEnding;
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

            BossGwynAI.OnBossDefeated += UnlockFinalRecipe;
        }

        private void OnDestroy()
        {
            if (player != null)
            {
                player.OnHealthChanged -= CheckPlayerDeath;
            }

            BossGwynAI.OnBossDefeated -= UnlockFinalRecipe;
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
            if (gameOverPanel == null) return;
            gameOverPanel.SetActive(true);
            Time.timeScale = 0f;
        }

        public void ShowVictoryScreen()
        {
            if (victoryPanel == null || victoryPanel.activeSelf || gameOverPanel.activeSelf) return;

            chosenEnding = GameSessionManager.Instance?.Data.ending;
            endingTitle.text = "GWYN ĐÃ GỤC NGÃ";
            endingDescription.text = "Gwyn đã rút sinh khí của Londo để tạo ra bạn. Bạn sẽ giải phóng ngôi làng hay giữ hầm ngục tồn tại?";
            endingChoices.SetActive(string.IsNullOrEmpty(chosenEnding));
            endingContinueButton.gameObject.SetActive(false);
            if (!string.IsNullOrEmpty(chosenEnding)) ShowEndingResult();
            victoryPanel.SetActive(true);
            Time.timeScale = 0f;
        }

        private static void UnlockFinalRecipe()
        {
            GameSessionManager.Instance?.TryUnlockRecipe("recipe_origin_soup");
        }

        private void ChooseEnding(string ending)
        {
            var session = GameSessionManager.Instance;
            if (session != null && !session.TrySetEnding(ending)) return;
            chosenEnding = ending;
            ShowEndingResult();
        }

        private void ShowEndingResult()
        {
            bool destroyed = chosenEnding == "destroyed";
            endingTitle.text = destroyed ? "ÁM KHÍ TAN BIẾN" : "PHONG ẤN GWYN";
            endingDescription.text = destroyed
                ? "Hầm ngục sụp đổ và sinh khí trở về với Londo. Khi Gwyn tan biến, bạn cũng biến mất cùng vị thần đã tạo ra mình."
                : "Gwyn bị phong ấn. Bạn tiếp tục vận hành quán ăn và người dân Londo vẫn tin bạn là vị cứu tinh của họ.";
            endingContinueLabel.text = destroyed ? "LƯU VÀ VỀ TRANG CHÍNH" : "VỀ LÀNG";
            endingChoices.SetActive(false);
            endingContinueButton.gameObject.SetActive(true);
        }

        private void LeaveEnding()
        {
            if (chosenEnding != "destroyed")
            {
                ReturnToVillage();
                return;
            }

            var session = GameSessionManager.Instance;
            if (session != null)
            {
                if (!session.SaveToDisk())
                {
                    endingDescription.text = "Chưa thể lưu kết cục. Kiểm tra quyền ghi và dung lượng ổ đĩa, sau đó thử lại.";
                    return;
                }
                session.TransitionToScene("TitleScreen");
                return;
            }
            Time.timeScale = 1f;
            SceneManager.LoadScene("TitleScreen");
        }

        public void RestartScene()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void RetryAfterDeath()
        {
            var session = GameSessionManager.Instance;
            if (session == null)
            {
                RestartScene();
                return;
            }
            session.ApplyDungeonDeathPenalty();
            int floor = DungeonGameManager.Instance?.ActiveFloor ?? session.Data.unlockedFloor;
            session.TransitionToScene("Dungeon", $"Floor{floor}_Start", GameDayPhase.DungeonRun);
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
            {
                SceneManager.LoadScene("Village_Hau");
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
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
            var canvasGo = new GameObject("Dungeon_EndScreens_Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // --- 1. Màn hình Game Over ---
            gameOverPanel = CreateRect("GameOverPanel", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var goBg = gameOverPanel.AddComponent<Image>();
            goBg.color = new Color(0.05f, 0.02f, 0.02f, 0.9f);

            var goCard = CreateRect("Card", gameOverPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 400f));
            var cardImg = goCard.AddComponent<Image>();
            cardImg.color = new Color(0.15f, 0.05f, 0.05f, 0.95f);

            var goTitle = CreateRect("Title", goCard.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -40f), new Vector2(0f, 60f));
            AddText(goTitle, "BẠN ĐÃ TỬ TRẬN", font, 36, new Color(1f, 0.25f, 0.25f), TextAnchor.MiddleCenter);

            var goDesc = CreateRect("Desc", goCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(500f, 80f));
            AddText(goDesc, "Bạn đã kiệt sức trong ngục tối.\n<size=15>50% số nguyên liệu thu thập được trong lượt thám hiểm này đã bị thất lạc.</size>", font, 18, new Color(0.85f, 0.85f, 0.85f), TextAnchor.MiddleCenter);

            var retryBtnGo = CreateRect("RetryBtn", goCard.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-120f, 50f), new Vector2(200f, 55f));
            var retryImg = retryBtnGo.AddComponent<Image>();
            retryImg.color = new Color(0.65f, 0.15f, 0.15f, 1f);
            var retryBtn = retryBtnGo.AddComponent<Button>();
            retryBtn.onClick.AddListener(RetryAfterDeath);
            var retryTxtGo = CreateRect("Text", retryBtnGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddText(retryTxtGo, "Thử lại màn", font, 20, Color.white, TextAnchor.MiddleCenter);

            var wakeVillageBtnGo = CreateRect("WakeVillageBtn", goCard.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(120f, 50f), new Vector2(210f, 55f));
            var wakeImg = wakeVillageBtnGo.AddComponent<Image>();
            wakeImg.color = new Color(0.2f, 0.45f, 0.75f, 1f);
            var wakeBtn = wakeVillageBtnGo.AddComponent<Button>();
            wakeBtn.onClick.AddListener(ReturnToVillageAfterDeath);
            var wakeTxtGo = CreateRect("Text", wakeVillageBtnGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddText(wakeTxtGo, "Tỉnh dậy ở Làng", font, 19, Color.white, TextAnchor.MiddleCenter);

            gameOverPanel.SetActive(false);

            // --- 2. Màn hình Victory ---
            victoryPanel = CreateRect("VictoryPanel", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var vicBg = victoryPanel.AddComponent<Image>();
            vicBg.color = new Color(0.02f, 0.05f, 0.02f, 0.9f);

            var vicCard = CreateRect("Card", victoryPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(650f, 440f));
            var vicCardImg = vicCard.AddComponent<Image>();
            vicCardImg.color = new Color(0.08f, 0.18f, 0.1f, 0.95f);

            var vicTitle = CreateRect("Title", vicCard.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -40f), new Vector2(0f, 60f));
            AddText(vicTitle, "", font, 30, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter);
            endingTitle = vicTitle.GetComponent<Text>();

            var vicDesc = CreateRect("Desc", vicCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 35f), new Vector2(530f, 155f));
            AddText(vicDesc, "", font, 20, Color.white, TextAnchor.MiddleCenter);
            endingDescription = vicDesc.GetComponent<Text>();

            endingChoices = CreateRect("EndingChoices", vicCard.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            CreateEndingButton(endingChoices.transform, font, "TIÊU DIỆT GWYN", -128f, 50f,
                new Color(0.62f, 0.19f, 0.13f), () => ChooseEnding("destroyed"));
            CreateEndingButton(endingChoices.transform, font, "PHONG ẤN GWYN", 128f, 50f,
                new Color(0.18f, 0.46f, 0.65f), () => ChooseEnding("sealed"));
            CreateEndingButton(endingChoices.transform, font, "QUAY LẠI", 0f, 110f,
                new Color(0.31f, 0.28f, 0.23f), () =>
                {
                    victoryPanel.SetActive(false);
                    Time.timeScale = 1f;
                });

            endingContinueButton = CreateEndingButton(vicCard.transform, font, "", 0f, 50f,
                new Color(0.22f, 0.49f, 0.27f), LeaveEnding);
            endingContinueLabel = endingContinueButton.GetComponentInChildren<Text>();

            victoryPanel.SetActive(false);
        }

        private Button CreateEndingButton(Transform parent, Font font, string label, float x, float y,
            Color color, UnityEngine.Events.UnityAction action)
        {
            var button = CreateRect("EndingButton", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(x, y), new Vector2(240f, 48f));
            button.AddComponent<Image>().color = color;
            var component = button.AddComponent<Button>();
            component.onClick.AddListener(action);
            var text = CreateRect("Text", button.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddText(text, label, font, 17, Color.white, TextAnchor.MiddleCenter);
            return component;
        }

        private GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private Text AddText(GameObject go, string text, Font font, int size, Color color, TextAnchor align)
        {
            var txt = go.AddComponent<Text>();
            txt.text = text;
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = align;
            txt.supportRichText = true;
            return txt;
        }
    }
}
