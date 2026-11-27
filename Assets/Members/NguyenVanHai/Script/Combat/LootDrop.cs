using System.Collections;
using UnityEngine;
using DungeonEater.Core;
using DungeonEater.Tavern;
using NguyenVanHai.Dungeon;
using NguyenVanHai.UI;

namespace NguyenVanHai.Combat
{
    /// <summary>
    /// Vật phẩm rơi ra trên sàn khi tiêu diệt quái/Boss theo bảng Ma trận Nguyên liệu 7.1:
    /// - Nảy nhẹ parabol khi xuất hiện, hiển thị đúng Sprite từ SharedItemIconCatalog.
    /// - Tự hút về phía Player khi lại gần — nhưng KHÔNG hút/mất đồ nếu Balo đã đầy!
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(CircleCollider2D))]
    public class LootDrop : MonoBehaviour
    {
        [Header("Thông tin vật phẩm")]
        [SerializeField] private string itemId = "slime_gel";
        [SerializeField] private string itemName = "Chất nhầy dẻo";
        [SerializeField] private int amount = 1;
        [SerializeField] private Sprite itemIcon;

        [Header("Khoảng cách nhặt")]
        [SerializeField] private float magnetDistance = 2.0f;
        [SerializeField] private float pickupDistance = 0.75f;
        [SerializeField] private float flySpeed = 7.5f;
        [SerializeField] private float targetWorldSize = 0.55f;

        private Transform playerTarget;
        private DungeonInventoryUI cachedInvUI;
        private SpriteRenderer sr;
        private bool isCollected = false;
        private bool isBouncing = true;
        private static float nextFullBagWarningTime = -99f;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            var col = GetComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = pickupDistance;
        }

        private void Start()
        {
            StartCoroutine(SpawnBounceRoutine());
        }

        public void Setup(string id, string name, int count, Sprite icon = null)
        {
            itemId = id;
            itemName = name;
            amount = Mathf.Max(1, count);

            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (icon != null)
            {
                itemIcon = icon;
                if (sr != null)
                {
                    sr.sprite = icon;
                    FitVisualScale(icon);
                }
            }
        }

        private void FitVisualScale(Sprite sp)
        {
            if (sp == null) return;
            float maxDim = Mathf.Max(sp.bounds.size.x, sp.bounds.size.y);
            if (maxDim > 0.001f)
            {
                float s = targetWorldSize / maxDim;
                transform.localScale = new Vector3(s, s, 1f);
            }
        }

        private IEnumerator SpawnBounceRoutine()
        {
            isBouncing = true;
            Vector3 startPos = transform.position;
            Vector3 targetOffset = (Vector3)(Random.insideUnitCircle * 0.7f);
            Vector3 peakPos = startPos + targetOffset * 0.5f + Vector3.up * 0.6f;
            Vector3 landPos = startPos + targetOffset;

            float elapsed = 0f;
            const float duration = 0.35f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 m1 = Vector3.Lerp(startPos, peakPos, t);
                Vector3 m2 = Vector3.Lerp(peakPos, landPos, t);
                transform.position = Vector3.Lerp(m1, m2, t);
                yield return null;
            }

            transform.position = landPos;
            isBouncing = false;
        }

        private void Update()
        {
            if (isCollected || isBouncing) return;

            if (playerTarget == null)
            {
                var p = FindObjectOfType<HunterPlayer>();
                if (p != null) playerTarget = p.transform;
                else return;
            }

            float dist = Vector2.Distance(transform.position, playerTarget.position);
            if (dist > magnetDistance) return;

            if (cachedInvUI == null) cachedInvUI = FindObjectOfType<DungeonInventoryUI>();

            // Nếu Balo đã đầy -> KHÔNG hút và KHÔNG hủy đồ trên sàn
            if (cachedInvUI != null && !cachedInvUI.CanAddItem(itemId, amount))
            {
                if (dist <= pickupDistance && Time.time >= nextFullBagWarningTime)
                {
                    nextFullBagWarningTime = Time.time + 3.0f;
                    DungeonBannerToast.Show("Balo đã đầy! Hãy mở [I] để kiểm tra hành trang.", UIKit.Bad, 2.2f);
                }
                return;
            }

            transform.position = Vector2.MoveTowards(transform.position, playerTarget.position, flySpeed * Time.deltaTime);

            if (dist <= pickupDistance)
            {
                Collect();
            }
        }

        private void Collect()
        {
            if (isCollected) return;

            if (cachedInvUI == null) cachedInvUI = FindObjectOfType<DungeonInventoryUI>();
            if (cachedInvUI != null)
            {
                bool added = cachedInvUI.AddItem(itemId, itemName, amount, itemIcon);
                if (!added) return; // Giữ lại trên sàn nếu không nhét vừa
            }

            isCollected = true;
            SoundManager.Instance?.PlayPickup();
            Destroy(gameObject);
        }
    }
}
