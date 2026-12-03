using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// WallFade - Tự động làm mờ Cây cối, Nhà cửa, Tường hoặc Cột khi che khuất Player ở mọi scene (Village / Restaurant / Dungeon).
/// - Nhận diện tất cả Player: VillagePlayerController, ChiefPlayer, HunterPlayer và tag "Player".
/// - Hoạt động được cả 2 cách:
///   1) Gắn thẳng lên Cây/Nhà (tự kiểm tra vùng Sprite/Tilemap mà KHÔNG cần thêm Trigger Collider).
///   2) Hoặc dùng BoxCollider2D (Is Trigger = true) nếu bạn muốn khoanh vùng mờ tùy ý.
/// - Có tùy chọn `Fade Only When Behind`: chỉ làm mờ khi Player đi ra PHÍA SAU (trên trục Y) vật thể.
/// </summary>
public class WallFade : MonoBehaviour
{
    [Header("Cài đặt độ mờ")]
    [Tooltip("Độ trong suốt khi Player bị che khuất (0 = tàng hình, 1 = đặc). Mặc định 0.35")]
    [Range(0f, 1f)]
    [SerializeField] private float fadeAlpha = 0.35f;

    [Tooltip("Tốc độ chuyển đổi độ mờ")]
    [SerializeField] private float fadeSpeed = 8f;

    [Tooltip("Làm mờ luôn các SpriteRenderer / Tilemap con bên trong (rất tiện cho Nhà có tường + mái ghép lại)")]
    [SerializeField] private bool includeChildren = true;

    [Header("Điều kiện che khuất (Top-Down)")]
    [Tooltip("Bật: chỉ mờ khi Player đứng PHÍA SAU vật thể (player.y > mốc Y). Tắt: cứ chạm vùng vật thể là mờ.")]
    [SerializeField] private bool fadeOnlyWhenBehind = true;

    [Tooltip("Độ lệch mốc Y so với tâm vật thể (hoặc đáy Sprite) để tính 'phía sau'. Dùng 0 nếu Pivot đã đặt ở gốc cây/chân tường.")]
    [SerializeField] private float behindYOffset = 0f;

    [Tooltip("Nới rộng/thu hẹp nhẹ vùng kiểm tra theo Sprite Bounds (khi không dùng Trigger Collider)")]
    [SerializeField] private Vector2 boundsPadding = new Vector2(-0.15f, -0.1f);

    private SpriteRenderer[] spriteRenderers;
    private Tilemap[] tilemaps;
    private bool hasTriggerCollider = false;

    private float targetAlpha = 1f;
    private float currentAlpha = 1f;
    private int triggerInsideCount = 0;

    private static Transform cachedPlayer;
    private static int cachedSearchFrame = -1;

    private void Awake()
    {
        if (includeChildren)
        {
            spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            tilemaps = GetComponentsInChildren<Tilemap>(true);
        }
        else
        {
            var sr = GetComponent<SpriteRenderer>();
            spriteRenderers = sr != null ? new[] { sr } : new SpriteRenderer[0];

            var tm = GetComponent<Tilemap>();
            tilemaps = tm != null ? new[] { tm } : new Tilemap[0];
        }

        var cols = GetComponents<Collider2D>();
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null && cols[i].isTrigger)
            {
                hasTriggerCollider = true;
                break;
            }
        }
    }

    private void Update()
    {
        bool shouldFade = false;

        if (hasTriggerCollider)
        {
            if (triggerInsideCount > 0)
            {
                shouldFade = !fadeOnlyWhenBehind || IsPlayerBehindObject();
            }
        }
        else
        {
            shouldFade = CheckPlayerInsideRendererBounds();
        }

        targetAlpha = shouldFade ? fadeAlpha : 1f;

        if (!Mathf.Approximately(currentAlpha, targetAlpha))
        {
            currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, fadeSpeed * Time.deltaTime);
            SetAlpha(currentAlpha);
        }
    }

    private bool CheckPlayerInsideRendererBounds()
    {
        Transform player = GetPlayerTransform();
        if (player == null) return false;

        if (!TryGetCombinedBounds(out Bounds b)) return false;

        b.Expand(new Vector3(boundsPadding.x * 2f, boundsPadding.y * 2f, 10f));
        Vector3 p = player.position;
        if (!b.Contains(new Vector3(p.x, p.y, b.center.z))) return false;

        return !fadeOnlyWhenBehind || IsPlayerBehindObject();
    }

    private bool IsPlayerBehindObject()
    {
        Transform player = GetPlayerTransform();
        if (player == null) return true;

        float referenceY = transform.position.y + behindYOffset;
        return player.position.y > referenceY;
    }

    private bool TryGetCombinedBounds(out Bounds combined)
    {
        combined = default;
        bool hasAny = false;

        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            var sr = spriteRenderers[i];
            if (sr == null || !sr.enabled) continue;
            if (!hasAny) { combined = sr.bounds; hasAny = true; }
            else combined.Encapsulate(sr.bounds);
        }

        for (int i = 0; i < tilemaps.Length; i++)
        {
            var tm = tilemaps[i];
            if (tm == null) continue;
            var tr = tm.GetComponent<TilemapRenderer>();
            if (tr == null || !tr.enabled) continue;
            if (!hasAny) { combined = tr.bounds; hasAny = true; }
            else combined.Encapsulate(tr.bounds);
        }

        return hasAny;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!hasTriggerCollider) return;
        if (IsPlayerCollider(collision))
        {
            triggerInsideCount++;
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!hasTriggerCollider) return;
        if (IsPlayerCollider(collision))
        {
            triggerInsideCount = Mathf.Max(0, triggerInsideCount - 1);
        }
    }

    private static bool IsPlayerCollider(Collider2D col)
    {
        if (col == null) return false;
        if (col.CompareTag("Player")) return true;
        if (col.GetComponentInParent<HunterPlayer>() != null) return true;
        if (col.GetComponentInParent<ChiefPlayer>() != null) return true;
        if (col.GetComponentInParent<DungeonEater.TranHuuHau.Player.VillagePlayerController>() != null) return true;
        return false;
    }

    private static Transform GetPlayerTransform()
    {
        if (cachedPlayer != null && cachedPlayer.gameObject.activeInHierarchy)
            return cachedPlayer;

        if (cachedSearchFrame == Time.frameCount) return null;
        cachedSearchFrame = Time.frameCount;

        var tagged = GameObject.FindGameObjectWithTag("Player");
        if (tagged != null && tagged.activeInHierarchy) { cachedPlayer = tagged.transform; return cachedPlayer; }

        var village = FindObjectOfType<DungeonEater.TranHuuHau.Player.VillagePlayerController>();
        if (village != null) { cachedPlayer = village.transform; return cachedPlayer; }

        var chief = FindObjectOfType<ChiefPlayer>();
        if (chief != null) { cachedPlayer = chief.transform; return cachedPlayer; }

        var hunter = FindObjectOfType<HunterPlayer>();
        if (hunter != null) { cachedPlayer = hunter.transform; return cachedPlayer; }

        return null;
    }

    private void SetAlpha(float alpha)
    {
        if (spriteRenderers != null)
        {
            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                var sr = spriteRenderers[i];
                if (sr == null) continue;
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }
        }

        if (tilemaps != null)
        {
            for (int i = 0; i < tilemaps.Length; i++)
            {
                var tm = tilemaps[i];
                if (tm == null) continue;
                Color c = tm.color;
                c.a = alpha;
                tm.color = c;
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (fadeOnlyWhenBehind)
        {
            float y = transform.position.y + behindYOffset;
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(new Vector3(transform.position.x - 1.2f, y, 0f), new Vector3(transform.position.x + 1.2f, y, 0f));
        }

        var sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            Bounds b = sr.bounds;
            b.Expand(new Vector3(boundsPadding.x * 2f, boundsPadding.y * 2f, 0f));
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.7f);
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
