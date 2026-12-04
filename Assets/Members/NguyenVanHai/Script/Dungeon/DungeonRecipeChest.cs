using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DungeonEater.Core;
using DungeonEater.Session;
using DungeonEater.Tavern;
using NguyenVanHai.UI;

namespace NguyenVanHai.Dungeon
{
    public enum ChestContentType
    {
        Recipe = 0,
        LoreNote = 1
    }

    /// <summary>
    /// Rương báu đa năng trong Dungeon:
    /// 1. ContentType = Recipe   : Mở khóa Công thức nấu ăn cố định + hiện UI Mẩu Giấy Nhỏ (Tiêu đề + Icon).
    /// 2. ContentType = LoreNote : Hiện UI Trang Giấy Lớn ghi cốt truyện/lore game (cho phép nhấn [F] đọc lại).
    /// Hỗ trợ List Sprite animation Mở / Đóng rương và tự chuẩn hóa kích thước giữa các frame để không bị lỗi scale.
    /// </summary>
    public class DungeonRecipeChest : MonoBehaviour
    {
        [Header("--- 1. Loại Rương Báu ---")]
        [Tooltip("Recipe = Rương chứa Công thức nấu ăn | LoreNote = Rương chứa Trang giấy cốt truyện (Lore)")]
        [SerializeField] private ChestContentType contentType = ChestContentType.Recipe;

        [Tooltip("Mã duy nhất của rương để lưu trạng thái đã mở (VD: chest_f1_soup, chest_lore_f1_01)")]
        [SerializeField] private string chestId = "chest_f1_soup";

        [Header("--- 2A. Cấu hình Công thức (khi Content Type = Recipe) ---")]
        [Tooltip("Mã công thức sẽ mở khóa (khớp id trong restaurant_config.json)")]
        [SerializeField] private string recipeId = "recipe_mushroom_soup";
        [Tooltip("Tên công thức hiển thị trên Mẩu Giấy")]
        [SerializeField] private string recipeDisplayName = "Xúp Nấm Dạ Quang";
        [Tooltip("Dòng chú thích nhỏ dưới tên công thức")]
        [SerializeField] private string recipeSubtitle = "Đã ghi vào Sổ Công Thức Quán Ăn!";

        [Header("--- 2B. Thưởng thay thế nếu Công thức đã mở sẵn ---")]
        [Tooltip("Số vàng tặng thay thế khi công thức đã được mở sẵn (VD: 2 món Tầng 1)")]
        [SerializeField] private int fallbackGoldReward = 80;
        [Tooltip("Hồi đầy HP và Thể lực cho Player khi nhận thưởng thay thế")]
        [SerializeField] private bool fallbackFullHeal = true;

        [Header("--- 2B. Cấu hình Lore Game (khi Content Type = LoreNote) ---")]
        [Tooltip("Tiêu đề trang giấy Lore")]
        [SerializeField] private string loreTitle = "Nhật Ký Thợ Săn — Tầng 1";
        [Tooltip("Nội dung cốt truyện hiển thị trên Trang Giấy Lớn")]
        [TextArea(5, 12)]
        [SerializeField] private string loreBody = "Những kẻ bước vào hầm ngục này đều tìm kiếm kho báu...\nNhưng thứ thực sự nuôi sống thị trấn lại nằm trong nồi súp của kẻ sống sót.";

        [Header("--- 3. Animation Mở / Đóng Rương (List Sprite) ---")]
        [Tooltip("Kéo danh sách các frame Mở rương theo thứ tự từ Đóng -> Mở hẳn")]
        [SerializeField] private List<Sprite> openAnimationFrames = new List<Sprite>();
        [Tooltip("Danh sách các frame Đóng rương (để trống sẽ tự chạy ngược Open Animation Frames)")]
        [SerializeField] private List<Sprite> closeAnimationFrames = new List<Sprite>();
        [Tooltip("Tốc độ chạy animation (frame/giây)")]
        [SerializeField] private float animationFps = 10f;
        [Tooltip("Tự chuẩn hóa kích thước giữa các frame theo bề rộng của frame đầu tiên để tránh lỗi phình/nhỏ sprite")]
        [SerializeField] private bool normalizeFrameSize = true;

        [Header("--- Sprite dự phòng (nếu chưa kéo List ở trên) ---")]
        [SerializeField] private Sprite closedSprite;
        [SerializeField] private Sprite openedSprite;

        [Header("--- 4. Tương tác ---")]
        [SerializeField] private float interactRadius = 1.5f;
        [SerializeField] private KeyCode interactKey = KeyCode.F;

        private SpriteRenderer sr;
        private HunterPlayer hunter;
        private Vector3 initialLocalScale = Vector3.one;
        private float baseSpriteWorldWidth = 0f;

        private bool isOpened = false;
        private bool isAnimating = false;
        private bool isPlayerNearby = false;
        private Coroutine animCoroutine;

        public bool IsOpened => isOpened;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            initialLocalScale = transform.localScale;

            Sprite firstFrame = GetClosedFrame();
            if (sr != null)
            {
                if (firstFrame == null)
                {
                    firstFrame = sr.sprite;
                    closedSprite = firstFrame;
                }
                else
                {
                    sr.sprite = firstFrame;
                }

                if (firstFrame != null)
                {
                    baseSpriteWorldWidth = firstFrame.bounds.size.x;
                }
            }
        }

        private void Start()
        {
            var session = GameSessionManager.Instance;
            bool alreadyOpened = false;
            if (session != null)
            {
                alreadyOpened = session.IsChestOpened(chestId);
                if (contentType == ChestContentType.Recipe && !string.IsNullOrEmpty(recipeId))
                {
                    alreadyOpened = alreadyOpened || session.IsRecipeUnlocked(recipeId);
                }
            }

            if (alreadyOpened)
            {
                // Mỗi file save rương chỉ tồn tại 1 lần: đã mở rồi -> biến mất ngay khi vào Dungeon
                isOpened = true;
                gameObject.SetActive(false);
            }
            else
            {
                ApplyFrame(GetClosedFrame());
            }
        }

        private void Update()
        {
            if (isOpened || isAnimating || DungeonNoteViewerUI.IsOpen)
            {
                isPlayerNearby = false;
                return;
            }

            if (hunter == null)
            {
                hunter = FindObjectOfType<HunterPlayer>();
                if (hunter == null) return;
            }

            float dist = Vector2.Distance(transform.position, hunter.transform.position);
            isPlayerNearby = dist <= interactRadius;

            if (isPlayerNearby && Input.GetKeyDown(interactKey))
            {
                OpenChest();
            }
        }

        public void OpenChest()
        {
            if (isOpened || isAnimating) return;

            isOpened = true;
            isPlayerNearby = false;
            SoundManager.Instance?.PlayPickup();

            if (animCoroutine != null) StopCoroutine(animCoroutine);
            animCoroutine = StartCoroutine(PlayOpenSequence());
        }

        public void CloseChest()
        {
            if (!isOpened || isAnimating) return;

            isOpened = false;
            if (animCoroutine != null) StopCoroutine(animCoroutine);
            animCoroutine = StartCoroutine(PlayCloseSequence());
        }

        private IEnumerator PlayOpenSequence()
        {
            isAnimating = true;
            var frames = GetOpenSequenceFrames();

            if (frames.Count > 1)
            {
                float delay = 1f / Mathf.Max(1f, animationFps);
                for (int i = 0; i < frames.Count; i++)
                {
                    ApplyFrame(frames[i]);
                    yield return new WaitForSeconds(delay);
                }
            }
            else
            {
                ApplyFrame(GetOpenedFrame());
            }

            isAnimating = false;
            DeliverRewardAndShowNote();
        }

        private IEnumerator PlayCloseSequence()
        {
            isAnimating = true;
            var frames = GetCloseSequenceFrames();

            if (frames.Count > 1)
            {
                float delay = 1f / Mathf.Max(1f, animationFps);
                for (int i = 0; i < frames.Count; i++)
                {
                    ApplyFrame(frames[i]);
                    yield return new WaitForSeconds(delay);
                }
            }
            else
            {
                ApplyFrame(GetClosedFrame());
            }

            isAnimating = false;
        }

        private void DeliverRewardAndShowNote()
        {
            var session = GameSessionManager.Instance;
            if (session != null)
            {
                session.MarkChestOpened(chestId);
            }

            if (contentType == ChestContentType.Recipe)
            {
                bool alreadyUnlocked = IsRecipeAlreadyUnlocked();
                Sprite dishIcon = ResolveRecipeIcon();

                if (alreadyUnlocked)
                {
                    if (session != null && session.Data != null && fallbackGoldReward > 0)
                    {
                        session.SetWallet(session.Data.gold + fallbackGoldReward, session.Data.reputation);
                    }
                    if (fallbackFullHeal && hunter != null)
                    {
                        hunter.RestoreFullHealthAndStamina();
                    }

                    string rewardText = $"Công thức {recipeDisplayName} đã mở sẵn!\nNhận thay: +{fallbackGoldReward} Gold";
                    if (fallbackFullHeal) rewardText += " & Hồi đầy Máu / Thể lực";
                    rewardText += "!";

                    DungeonNoteViewerUI.ShowRecipe("Rương Tiếp Tế", rewardText, dishIcon, BeginDisappear);
                }
                else
                {
                    bool newlyUnlocked = true;
                    if (session != null && !string.IsNullOrEmpty(recipeId))
                    {
                        newlyUnlocked = session.UnlockRecipe(recipeId, recipeDisplayName);
                    }

                    string sub = newlyUnlocked
                        ? recipeSubtitle
                        : $"Bạn đã sở hữu công thức {recipeDisplayName}.";

                    DungeonNoteViewerUI.ShowRecipe(recipeDisplayName, sub, dishIcon, BeginDisappear);
                }
            }
            else
            {
                DungeonNoteViewerUI.ShowLore(loreTitle, loreBody, BeginDisappear);
            }
        }

        private void BeginDisappear()
        {
            if (!gameObject.activeInHierarchy) return;
            StartCoroutine(FadeOutAndHideRoutine());
        }

        private IEnumerator FadeOutAndHideRoutine()
        {
            // Tắt collider ngay để Player đi qua được luôn trong lúc rương mờ dần
            var cols = GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }

            if (sr != null)
            {
                Color c = sr.color;
                float duration = 0.3f;
                float t = 0f;
                while (t < duration)
                {
                    t += Time.deltaTime;
                    sr.color = new Color(c.r, c.g, c.b, Mathf.Lerp(c.a, 0f, t / duration));
                    yield return null;
                }
            }

            gameObject.SetActive(false);
        }

        private Sprite ResolveRecipeIcon()
        {
            var catalog = GameSessionManager.Instance != null ? GameSessionManager.Instance.IconCatalog : null;
            if (catalog == null) return null;

            Sprite s = catalog.GetIcon(recipeId);
            if (s != null) return s;

            // Thử map recipe_xxx -> dish_xxx nếu icon đặt theo dish id
            if (!string.IsNullOrEmpty(recipeId) && recipeId.StartsWith("recipe_"))
            {
                s = catalog.GetIcon("dish_" + recipeId.Substring("recipe_".Length));
            }
            return s;
        }

        private void SetOpenedVisualImmediate()
        {
            isOpened = true;
            isPlayerNearby = false;
            Sprite opened = GetOpenedFrame();
            if (opened != null)
            {
                ApplyFrame(opened);
            }
            else if (sr != null)
            {
                sr.color = new Color(0.65f, 0.65f, 0.65f, 1f);
            }
        }

        private void ApplyFrame(Sprite frame)
        {
            if (sr == null || frame == null) return;
            sr.sprite = frame;

            if (normalizeFrameSize && baseSpriteWorldWidth > 0.0001f)
            {
                float newWidth = frame.bounds.size.x;
                if (newWidth > 0.0001f)
                {
                    float factor = baseSpriteWorldWidth / newWidth;
                    transform.localScale = new Vector3(
                        initialLocalScale.x * factor,
                        initialLocalScale.y * factor,
                        initialLocalScale.z
                    );
                }
            }
        }

        private List<Sprite> GetOpenSequenceFrames()
        {
            var list = new List<Sprite>();
            if (openAnimationFrames != null && openAnimationFrames.Count > 0)
            {
                for (int i = 0; i < openAnimationFrames.Count; i++)
                {
                    if (openAnimationFrames[i] != null) list.Add(openAnimationFrames[i]);
                }
            }

            if (list.Count == 0)
            {
                if (closedSprite != null) list.Add(closedSprite);
                if (openedSprite != null) list.Add(openedSprite);
            }
            return list;
        }

        private List<Sprite> GetCloseSequenceFrames()
        {
            var list = new List<Sprite>();
            if (closeAnimationFrames != null && closeAnimationFrames.Count > 0)
            {
                for (int i = 0; i < closeAnimationFrames.Count; i++)
                {
                    if (closeAnimationFrames[i] != null) list.Add(closeAnimationFrames[i]);
                }
                return list;
            }

            // Mặc định chạy ngược Open Animation Frames
            var openFrames = GetOpenSequenceFrames();
            for (int i = openFrames.Count - 1; i >= 0; i--)
            {
                list.Add(openFrames[i]);
            }
            return list;
        }

        private Sprite GetClosedFrame()
        {
            if (openAnimationFrames != null)
            {
                for (int i = 0; i < openAnimationFrames.Count; i++)
                {
                    if (openAnimationFrames[i] != null) return openAnimationFrames[i];
                }
            }
            return closedSprite;
        }

        private Sprite GetOpenedFrame()
        {
            if (openAnimationFrames != null)
            {
                for (int i = openAnimationFrames.Count - 1; i >= 0; i--)
                {
                    if (openAnimationFrames[i] != null) return openAnimationFrames[i];
                }
            }
            return openedSprite;
        }

        private bool IsRecipeAlreadyUnlocked()
        {
            if (string.IsNullOrEmpty(recipeId)) return false;
            if (Kitchen.IsStarterRecipe(recipeId)) return true;
            var session = GameSessionManager.Instance;
            return session != null && session.IsRecipeUnlocked(recipeId);
        }

        private void OnGUI()
        {
            if (!isPlayerNearby || isAnimating || DungeonNoteViewerUI.IsOpen || Camera.main == null) return;
            if (isOpened && contentType == ChestContentType.Recipe) return;

            Vector3 screenPos = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 0.9f);
            if (screenPos.z <= 0f) return;

            string label;
            if (contentType == ChestContentType.Recipe)
                label = IsRecipeAlreadyUnlocked()
                    ? $"Nhấn [{interactKey}] Mở Rương Tiếp Tế"
                    : $"Nhấn [{interactKey}] Mở Rương Công Thức";
            else if (isOpened)
                label = $"Nhấn [{interactKey}] Đọc Lại Ghi Chép";
            else
                label = $"Nhấn [{interactKey}] Mở Rương Kho Báu";

            float width = Mathf.Max(220f, label.Length * 8.5f);
            GUI.backgroundColor = new Color(0.14f, 0.1f, 0.04f, 0.92f);
            GUI.contentColor = new Color(1f, 0.88f, 0.38f, 1f);
            GUI.Box(new Rect(screenPos.x - width * 0.5f, Screen.height - screenPos.y - 16f, width, 30f), label);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = contentType == ChestContentType.Recipe
                ? new Color(1f, 0.82f, 0.25f, 0.85f)
                : new Color(0.45f, 0.85f, 1f, 0.85f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}
