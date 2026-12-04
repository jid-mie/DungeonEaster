using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DungeonEater.Tavern;

namespace DungeonEater.TranHuuHau.Prologue
{
    /// <summary>
    /// Lớp giao diện dùng chung cho cutscene mở đầu (dùng được cả ở Dungeon lẫn Làng):
    /// - Thẻ truyện: nền đen + 1 khung truyện tranh (Story_Prologue_Comic) + lời dẫn, bấm để qua.
    /// - Độc thoại: dòng chữ phụ đề phía dưới màn hình (nhân vật tự nói), bấm để qua.
    /// - Dòng nhiệm vụ: khung nhỏ trên giữa màn hình ("Nhặt vũ khí 1/2"...).
    /// - Màn đen chuyển cảnh (fade) và hộp lựa chọn có nút.
    /// </summary>
    public class PrologueOverlayUI : MonoBehaviour
    {
        public static PrologueOverlayUI Instance { get; private set; }

        private RectTransform root;
        private Image blackout;
        private RectTransform cardRoot;
        private Image cardImage;
        private Text cardCaption;
        private Text cardHint;
        private RectTransform subtitleRoot;
        private Text subtitleSpeaker;
        private Text subtitleText;
        private RectTransform objectiveRoot;
        private Text objectiveText;
        private RectTransform choiceRoot;
        private Text choiceQuestion;
        private RectTransform choiceButtons;

        private bool advanceRequested;
        private int choiceResult = -1;

        public static PrologueOverlayUI Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("PrologueOverlayUI");
            DontDestroyOnLoad(go);
            return go.AddComponent<PrologueOverlayUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Build()
        {
            root = UIKit.Canvas(transform, "Prologue_Canvas", 900);

            // --- Dòng nhiệm vụ (trên giữa, dưới thẻ NGÀY) ---
            var obj = UIKit.Panel(root, "Objective", UIKit.WoodDark);
            obj.raycastTarget = false;
            objectiveRoot = obj.rectTransform;
            UIKit.Place(objectiveRoot, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(720f, 54f));
            objectiveText = UIKit.Label(objectiveRoot, "Text", "", 22, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(objectiveText.rectTransform, 14, 4, 14, 4);
            objectiveRoot.gameObject.SetActive(false);

            // --- Phụ đề độc thoại (dưới màn hình) ---
            var sub = UIKit.Panel(root, "Subtitle", new Color(0.08f, 0.05f, 0.03f, 0.92f));
            sub.raycastTarget = false;
            subtitleRoot = sub.rectTransform;
            UIKit.Place(subtitleRoot, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1180f, 130f));
            subtitleSpeaker = UIKit.Label(subtitleRoot, "Speaker", "", 22, UIKit.Highlight, TextAnchor.UpperLeft, FontStyle.Bold);
            UIKit.Place(subtitleSpeaker.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(800f, 30f));
            subtitleText = UIKit.Label(subtitleRoot, "Line", "", 24, UIKit.Text, TextAnchor.UpperLeft);
            UIKit.Place(subtitleText.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -46f), new Vector2(1130f, 70f));
            var subHint = UIKit.Label(subtitleRoot, "Hint", "[Space] / [E] / Click ▶", 16, UIKit.TextDim, TextAnchor.LowerRight);
            UIKit.Place(subHint.rectTransform, new Vector2(1f, 0f), new Vector2(-16f, 8f), new Vector2(300f, 24f));
            subtitleRoot.gameObject.SetActive(false);

            // --- Màn đen ---
            blackout = UIKit.Box(root, "Blackout", Color.black);
            UIKit.Stretch(blackout.rectTransform, 0, 0, 0, 0);
            blackout.raycastTarget = true;
            SetBlack(0f);

            // --- Thẻ truyện tranh ---
            cardRoot = UIKit.Rect("StoryCard", root);
            UIKit.Stretch(cardRoot, 0, 0, 0, 0);
            var frame = UIKit.Panel(cardRoot, "Frame", UIKit.Wood);
            frame.raycastTarget = false;
            UIKit.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(1240f, 700f));
            cardImage = UIKit.Icon(frame.rectTransform, "Panel", null);
            UIKit.Stretch(cardImage.rectTransform, 16, 16, 16, 16);
            cardCaption = UIKit.Label(cardRoot, "Caption", "", 30, UIKit.Text, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.Place(cardCaption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1500f, 130f));
            cardHint = UIKit.Label(cardRoot, "Hint", "Nhấn [Space] / [E] / Click để tiếp tục", 18, UIKit.TextDim, TextAnchor.LowerCenter);
            UIKit.Place(cardHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(700f, 30f));
            cardRoot.gameObject.SetActive(false);

            // --- Hộp lựa chọn ---
            var choice = UIKit.Panel(root, "Choice", UIKit.Wood);
            choiceRoot = choice.rectTransform;
            UIKit.Place(choiceRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(760f, 230f));
            choiceQuestion = UIKit.Label(choiceRoot, "Question", "", 24, UIKit.Text, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.Place(choiceQuestion.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(700f, 90f));
            choiceButtons = UIKit.Rect("Buttons", choiceRoot);
            UIKit.Place(choiceButtons, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(700f, 70f));
            choiceRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                advanceRequested = true;
            }
        }

        // ============================== API ==============================

        /// <summary>Qua dòng/khung tiếp theo (giống bấm Space). Dùng cho nút bấm hoặc test tự động.</summary>
        public void Advance() => advanceRequested = true;

        public bool ChoiceOpen => choiceRoot.gameObject.activeSelf;

        /// <summary>Chọn phương án thứ index trong hộp lựa chọn đang mở.</summary>
        public void PickChoice(int index) { if (ChoiceOpen) choiceResult = index; }

        public bool IsBusy => cardRoot.gameObject.activeSelf || subtitleRoot.gameObject.activeSelf || choiceRoot.gameObject.activeSelf;

        public void SetBlack(float alpha)
        {
            blackout.color = new Color(0f, 0f, 0f, alpha);
            blackout.gameObject.SetActive(alpha > 0.001f);
        }

        public IEnumerator Fade(float from, float to, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                SetBlack(Mathf.Lerp(from, to, Mathf.Clamp01(t / duration)));
                yield return null;
            }
            SetBlack(to);
        }

        /// <summary>Nếu màn hình đang đen (vừa chuyển cảnh) thì mờ dần về trong suốt.</summary>
        public void FadeOutIfBlack(float duration = 1f)
        {
            if (blackout.gameObject.activeSelf) StartCoroutine(Fade(blackout.color.a, 0f, duration));
        }

        public void SetObjective(string text)
        {
            objectiveRoot.gameObject.SetActive(!string.IsNullOrEmpty(text));
            objectiveText.text = text ?? "";
        }

        private IEnumerator WaitAdvance(float minDelay = 0.25f)
        {
            yield return new WaitForSecondsRealtime(minDelay);
            advanceRequested = false;
            while (!advanceRequested) yield return null;
            advanceRequested = false;
        }

        /// <summary>Hiện 1 khung truyện tranh trên nền đen kèm các dòng lời dẫn, mỗi lần bấm qua 1 dòng.</summary>
        public IEnumerator ShowStoryCard(Sprite panel, params string[] captions)
        {
            SetBlack(1f);
            cardRoot.gameObject.SetActive(true);
            cardRoot.SetAsLastSibling();
            cardImage.sprite = panel;
            cardImage.enabled = panel != null;

            var group = cardRoot.GetComponent<CanvasGroup>();
            if (group == null) group = cardRoot.gameObject.AddComponent<CanvasGroup>();
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime) { group.alpha = t / 0.6f; yield return null; }
            group.alpha = 1f;

            foreach (var line in captions)
            {
                cardCaption.text = line;
                yield return WaitAdvance();
            }

            for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime) { group.alpha = 1f - t / 0.4f; yield return null; }
            cardRoot.gameObject.SetActive(false);
        }

        /// <summary>Phụ đề hội thoại/độc thoại phía dưới màn hình (không che cảnh), mỗi lần bấm qua 1 dòng.</summary>
        public IEnumerator Say(string speaker, params string[] lines)
        {
            subtitleRoot.gameObject.SetActive(true);
            subtitleSpeaker.text = speaker;
            foreach (var line in lines)
            {
                subtitleText.text = line;
                yield return WaitAdvance();
            }
            subtitleRoot.gameObject.SetActive(false);
        }

        /// <summary>Hiện phụ đề tự tắt sau vài giây (không chặn người chơi).</summary>
        public void Toast(string speaker, string line, float seconds = 3.5f)
        {
            StopCoroutine(nameof(ToastRoutine));
            StartCoroutine(ToastRoutine(speaker, line, seconds));
        }

        private IEnumerator ToastRoutine(string speaker, string line, float seconds)
        {
            subtitleRoot.gameObject.SetActive(true);
            subtitleSpeaker.text = speaker;
            subtitleText.text = line;
            yield return new WaitForSecondsRealtime(seconds);
            subtitleRoot.gameObject.SetActive(false);
        }

        /// <summary>Hộp lựa chọn với các nút. Kết quả trả qua callback (chỉ số nút được bấm).</summary>
        public IEnumerator Choose(string question, string[] options, Action<int> onChosen)
        {
            for (int i = choiceButtons.childCount - 1; i >= 0; i--) Destroy(choiceButtons.GetChild(i).gameObject);
            choiceQuestion.text = question;
            choiceResult = -1;
            float w = 300f, gap = 30f;
            float total = options.Length * w + (options.Length - 1) * gap;
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var btn = UIKit.Button(choiceButtons, "Option" + i, options[i], 22, i == 0 ? UIKit.ButtonGreen : UIKit.ButtonBrown, () => choiceResult = idx);
                UIKit.Place((RectTransform)btn.transform, new Vector2(0.5f, 0.5f), new Vector2(-total / 2f + w / 2f + i * (w + gap), 0f), new Vector2(w, 62f));
            }
            choiceRoot.gameObject.SetActive(true);
            choiceRoot.SetAsLastSibling();
            // Chờ 1 nhịp để phím E vừa dùng đóng hội thoại không bị tính là chọn luôn
            yield return new WaitForSecondsRealtime(0.35f);
            while (choiceResult < 0)
            {
                // Phím tắt: Enter / E chọn phương án đầu tiên
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E)) choiceResult = 0;
                yield return null;
            }
            choiceRoot.gameObject.SetActive(false);
            onChosen?.Invoke(choiceResult);
        }
    }
}
