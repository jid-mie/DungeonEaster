using UnityEngine;
using DungeonEater.Polish;
using NguyenVanHai.Enemies;

namespace DungeonEater.Tavern.Combat
{
    /// <summary>
    /// Hiệu ứng khống chế từ lựu đạn gắn thêm lúc chạy lên con quái bị trúng (không cần sửa prefab quái):
    ///  - Slow (Lựu Đạn Độc): giảm tốc độ di chuyển theo %.
    ///  - Root (Lựu Đạn Băng với Boss): trói chân, đứng yên nhưng vẫn ra chiêu.
    ///  - Hiển thị lớp băng / bong bóng độc quanh quái khi đang bị hiệu ứng.
    /// (Đóng băng hẳn quái thường nằm trong EnemyBase.Freeze vì phải chặn cả AI tấn công.)
    /// </summary>
    // Hỏi đáp: Vì sao xử lý tốc độ trong LateUpdate? → AI của từng loại quái tự đặt rb.velocity trong Update;
    // LateUpdate chạy sau tất cả Update nên chỉ cần chỉnh vận tốc ở một chỗ, áp dụng được cho mọi loại quái
    // mà không phải sửa 9 file AI của Hải.
    [DisallowMultipleComponent]
    public class EnemyStatusEffects : MonoBehaviour
    {
        private EnemyBase enemy;
        private Rigidbody2D rb;

        private float slowUntil = -1f;
        private float slowFactor;        // 0.4 = chậm 40%
        private Vector2 lastWritten;     // vận tốc mình vừa ghi ở frame trước
        private float rootUntil = -1f;

        private SpriteRenderer iceOverlay;
        private float iceUntil = -1f;
        private float nextPoisonFx;

        /// <summary>Lấy (hoặc gắn mới) component hiệu ứng trên con quái.</summary>
        public static EnemyStatusEffects Of(EnemyBase e)
        {
            var s = e.GetComponent<EnemyStatusEffects>();
            if (s == null) s = e.gameObject.AddComponent<EnemyStatusEffects>();
            return s;
        }

        private void Awake()
        {
            enemy = GetComponent<EnemyBase>();
            rb = GetComponent<Rigidbody2D>();
        }

        /// <summary>Làm chậm theo tỉ lệ (0..1) trong số giây cho trước. Gọi lại thì gia hạn, lấy mức chậm mạnh hơn.</summary>
        public void Slow(float factor, float seconds)
        {
            if (Time.time >= slowUntil) slowFactor = 0f;
            slowFactor = Mathf.Max(slowFactor, Mathf.Clamp01(factor));
            slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
        }

        /// <summary>Trói chân: giữ đứng yên tại chỗ (dùng cho Boss trúng Lựu Đạn Băng).</summary>
        public void Root(float seconds) => rootUntil = Mathf.Max(rootUntil, Time.time + seconds);

        /// <summary>Hiện lớp băng xanh mờ bao quanh quái trong thời gian bị đóng băng / trói chân.</summary>
        public void ShowIce(float seconds)
        {
            iceUntil = Mathf.Max(iceUntil, Time.time + seconds);
            if (iceOverlay == null)
            {
                var go = new GameObject("IceOverlay");
                go.transform.SetParent(transform, false);
                iceOverlay = go.AddComponent<SpriteRenderer>();
                iceOverlay.sprite = PolishKit.SoftDot;
                iceOverlay.sortingLayerName = "Projectiles_VFX";
                iceOverlay.sortingOrder = 20;
                // Kích thước lớp băng theo khung hình con quái
                var body = GetComponentInChildren<SpriteRenderer>();
                float size = body != null && body != iceOverlay ? Mathf.Max(body.bounds.size.x, body.bounds.size.y) * 1.3f : 1.5f;
                float s = size / Mathf.Max(0.01f, iceOverlay.sprite.bounds.size.x) / Mathf.Max(0.01f, transform.lossyScale.x);
                go.transform.localScale = Vector3.one * s;
            }
            iceOverlay.enabled = true;
        }

        private void LateUpdate()
        {
            if (enemy == null || !enemy.IsAlive)
            {
                if (iceOverlay != null) iceOverlay.enabled = false;
                return;
            }

            float now = Time.time;
            if (rb != null)
            {
                if (now < rootUntil)
                {
                    // Trói chân: xóa vận tốc AI vừa đặt (đặt về 0 nhiều lần vẫn là 0, không bị cộng dồn)
                    rb.velocity = Vector2.zero;
                    lastWritten = Vector2.zero;
                }
                else if (now < slowUntil && slowFactor > 0f)
                {
                    // Chỉ giảm tốc khi AI vừa đặt vận tốc mới. Nếu vận tốc vẫn là con số mình ghi ở frame trước
                    // thì không nhân tiếp, tránh việc chậm dồn 0.6 × 0.6 × ... tới đứng yên.
                    Vector2 v = rb.velocity;
                    if ((v - lastWritten).sqrMagnitude > 0.0004f)
                    {
                        v *= 1f - slowFactor;
                        rb.velocity = v;
                    }
                    lastWritten = v;

                    if (now >= nextPoisonFx)
                    {
                        nextPoisonFx = now + 0.35f;
                        GameJuice.Sparkle(transform.position + Vector3.up * 0.4f, new Color(0.62f, 0.35f, 0.95f), 2, 0.3f);
                    }
                }
            }

            if (iceOverlay != null)
            {
                bool on = now < iceUntil;
                iceOverlay.enabled = on;
                if (on)
                {
                    // Sắp tan băng (0.4s cuối) thì nhấp nháy để người chơi biết
                    float left = iceUntil - now;
                    float a = left < 0.4f ? 0.25f + 0.25f * Mathf.PingPong(now * 12f, 1f) : 0.5f;
                    iceOverlay.color = new Color(0.55f, 0.9f, 1f, a);
                }
            }
        }
    }
}
