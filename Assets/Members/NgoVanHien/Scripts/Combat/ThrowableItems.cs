using System.Collections.Generic;
using UnityEngine;
using DungeonEater.Core;
using DungeonEater.Polish;
using NguyenVanHai.Enemies;

namespace DungeonEater.Tavern.Combat
{
    /// <summary>Ba loại lựu đạn bán ở tiệm Trưởng làng Godwin (Báo cáo mục 7.7 – Bảng ma trận item).</summary>
    public enum ThrowableKind { None, Frag, Ice, Poison }

    /// <summary>
    /// Vật phẩm ném (lựu đạn) dùng trong Dungeon.
    /// Luồng chơi: mua ở tiệm Trưởng làng (VillageShopUI, khóa theo Boss) → gán vào Quick Item →
    /// trong Dungeon bấm [Tab] chọn ô, [R] (hoặc phím số 1-4) để ném về phía con trỏ chuột.
    /// Class này chỉ chứa luật chơi + chỉ số; phần hòm đồ (trừ số lượng, lưu save) vẫn do DungeonInventoryUI làm.
    /// </summary>
    // Hỏi đáp: Vì sao chỉ số ghi bằng hằng số ở đây? → khớp 1-1 với bảng 7.7 trong báo cáo và items_catalog.json,
    // gom về một chỗ nên khi cân bằng game chỉ cần sửa đúng một file.
    public static class ThrowableItems
    {
        // ---------------- Chỉ số theo báo cáo (mục 7.7) ----------------
        public const float MaxThrowRange = 7f;     // ném theo vòng cung tối đa 7m
        public const float FlightTime = 0.45f;     // thời gian bay của quả lựu đạn (giây)
        public const float ThrowCooldown = 0.35f;  // chống bấm liên tục ném cả chồng trong 1 frame

        public const float FragDamage = 50f;       // Lựu Đạn Nổ: 50 sát thương vật lý
        public const float FragRadius = 2.5f;      // bán kính nổ 2.5m
        public const float FragKnockback = 80f;    // lực đẩy lùi quái nhỏ (boss miễn nhiễm, xem EnemyBase.TakeDamage)

        public const float IceDamage = 15f;        // Lựu Đạn Băng: 15 sát thương
        public const float IceRadius = 2.5f;       // bán kính 2.5m
        public const float IceFreeze = 2.0f;       // quái thường đóng băng bất động 2.0s
        public const float IceBossRoot = 1.0f;     // Boss chỉ bị trói chân 1.0s

        public const float PoisonRadius = 3.0f;    // Lựu Đạn Độc: vùng khói bán kính 3m
        public const float PoisonDuration = 4.0f;  // tồn tại 4s
        public const float PoisonTick = 0.5f;      // mỗi 0.5s gây độc một lần
        public const float PoisonTickDamage = 8f;  // 8 sát thương/lần → tối đa 8 lần = 64
        public const float PoisonSlow = 0.40f;     // làm chậm 40% tốc độ di chuyển

        private static float lastThrowTime = -99f;

        /// <summary>
        /// Đổi itemId trong save thành loại lựu đạn. Nhận cả id của tiệm làng (grenade_explo) lẫn id của
        /// catalog chung (item_frag_grenade, frag_grenade) vì các thành viên trong nhóm dùng hai kiểu đặt tên.
        /// </summary>
        public static ThrowableKind KindOf(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return ThrowableKind.None;
            switch (itemId.Trim().ToLowerInvariant())
            {
                case "grenade_explo":
                case "frag_grenade":
                case "item_frag_grenade":
                    return ThrowableKind.Frag;
                case "grenade_ice":
                case "ice_grenade":
                case "item_ice_grenade":
                    return ThrowableKind.Ice;
                case "grenade_poison":
                case "poison_grenade":
                case "item_poison_grenade":
                    return ThrowableKind.Poison;
                default:
                    return ThrowableKind.None;
            }
        }

        public static bool IsThrowable(string itemId) => KindOf(itemId) != ThrowableKind.None;

        /// <summary>
        /// Ném 1 quả lựu đạn từ vị trí người chơi về phía con trỏ chuột (tối đa 7m).
        /// Trả về true nếu đã ném → bên gọi mới trừ 1 vật phẩm (không ném được thì không mất đồ).
        /// </summary>
        public static bool TryThrow(string itemId, HunterPlayer player, Sprite icon)
        {
            var kind = KindOf(itemId);
            if (kind == ThrowableKind.None || player == null) return false;
            if (Time.time - lastThrowTime < ThrowCooldown) return false;
            lastThrowTime = Time.time;

            Vector2 from = player.transform.position;
            Vector2 to = AimPoint(from);
            GrenadeProjectile.Launch(kind, from, to, icon, player);
            GameJuice.PlayerShoot(false);
            return true;
        }

        /// <summary>Điểm rơi: vị trí chuột trong thế giới, kẹp trong tầm 7m quanh người chơi.</summary>
        private static Vector2 AimPoint(Vector2 from)
        {
            var cam = Camera.main;
            Vector2 target = from + Vector2.right * 3f; // không có camera thì ném thẳng 3m sang phải
            if (cam != null)
            {
                Vector3 m = Input.mousePosition;
                m.z = Mathf.Abs(cam.transform.position.z);
                target = cam.ScreenToWorldPoint(m);
            }
            Vector2 d = target - from;
            if (d.magnitude > MaxThrowRange) target = from + d.normalized * MaxThrowRange;
            return target;
        }

        /// <summary>Danh sách quái (không trùng) có collider nằm trong vòng tròn.</summary>
        public static List<EnemyBase> EnemiesInRadius(Vector2 center, float radius)
        {
            var result = new List<EnemyBase>();
            // Quái có thể có nhiều collider (thân + hitbox) → dùng HashSet để mỗi con chỉ bị tính 1 lần
            var seen = new HashSet<EnemyBase>();
            foreach (var c in Physics2D.OverlapCircleAll(center, radius))
            {
                var e = c != null ? c.GetComponentInParent<EnemyBase>() : null;
                if (e != null && e.IsAlive && seen.Add(e)) result.Add(e);
            }
            return result;
        }

        public static Color ColorOf(ThrowableKind kind)
        {
            switch (kind)
            {
                case ThrowableKind.Ice: return new Color(0.45f, 0.85f, 1f);
                case ThrowableKind.Poison: return new Color(0.62f, 0.35f, 0.95f);
                default: return new Color(1f, 0.55f, 0.15f);
            }
        }
    }

    /// <summary>
    /// Quả lựu đạn đang bay. Bay theo đường vòng cung (cộng thêm độ cao parabol 4h·t·(1−t) lên trục Y),
    /// có bóng đổ dưới đất để người chơi nhìn ra điểm rơi; chạm đất thì nổ theo loại.
    /// </summary>
    public class GrenadeProjectile : MonoBehaviour
    {
        private const float ArcHeight = 1.4f; // độ cao đỉnh vòng cung (đơn vị thế giới)

        private ThrowableKind kind;
        private Vector2 from, to;
        private float t;
        private Transform body, shadow;

        public static void Launch(ThrowableKind kind, Vector2 from, Vector2 to, Sprite icon, HunterPlayer player)
        {
            var go = new GameObject("Grenade_" + kind);
            var p = go.AddComponent<GrenadeProjectile>();
            p.kind = kind;
            p.from = from;
            p.to = to;
            go.transform.position = from;

            // Bóng đổ: chấm tối mờ đi theo đường thẳng dưới đất
            p.shadow = NewSprite("Shadow", go.transform, PolishKit.SoftDot, new Color(0f, 0f, 0f, 0.45f), 0.35f, 40);
            // Thân lựu đạn: dùng icon vật phẩm (nếu có), không có thì là chấm màu theo loại
            var tint = icon != null ? Color.white : ThrowableItems.ColorOf(kind);
            p.body = NewSprite("Body", go.transform, icon != null ? icon : PolishKit.SoftDot, tint, icon != null ? 0.55f : 0.35f, 41);
        }

        private static Transform NewSprite(string name, Transform parent, Sprite sprite, Color color, float worldSize, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = "Projectiles_VFX"; // cùng lớp với tia lửa/hiệu ứng của GameJuice
            sr.sortingOrder = order;
            if (sprite != null)
            {
                float s = worldSize / Mathf.Max(0.01f, sprite.bounds.size.x);
                go.transform.localScale = Vector3.one * s;
            }
            return go.transform;
        }

        private void Update()
        {
            t += Time.deltaTime / ThrowableItems.FlightTime;
            float k = Mathf.Clamp01(t);
            Vector2 ground = Vector2.Lerp(from, to, k);
            transform.position = ground;
            if (body != null)
            {
                body.localPosition = new Vector3(0f, 4f * ArcHeight * k * (1f - k), 0f);
                body.Rotate(0f, 0f, -720f * Time.deltaTime); // xoay tròn khi bay cho sinh động
            }
            if (k >= 1f)
            {
                Explode(ground);
                Destroy(gameObject);
            }
        }

        private void Explode(Vector2 at)
        {
            var color = ThrowableItems.ColorOf(kind);
            switch (kind)
            {
                case ThrowableKind.Frag:
                    foreach (var e in ThrowableItems.EnemiesInRadius(at, ThrowableItems.FragRadius))
                    {
                        // Đẩy lùi ra xa tâm nổ (quái nhỏ); EnemyBase tự bỏ qua knockback với Boss
                        Vector2 dir = ((Vector2)e.transform.position - at);
                        dir = dir.sqrMagnitude < 0.0001f ? Vector2.up : dir.normalized;
                        e.TakeDamage(ThrowableItems.FragDamage, dir * ThrowableItems.FragKnockback);
                    }
                    BlastRing.Spawn(at, ThrowableItems.FragRadius, color);
                    GameJuice.Sparks(at, 26, color);
                    GameJuice.Shake(0.45f);
                    SoundManager.Instance?.PlayExplosion();
                    break;

                case ThrowableKind.Ice:
                    foreach (var e in ThrowableItems.EnemiesInRadius(at, ThrowableItems.IceRadius))
                    {
                        e.TakeDamage(ThrowableItems.IceDamage);
                        if (!e.IsAlive) continue;
                        // Quái thường: đóng băng hẳn (đứng im, không đánh). Boss: chỉ trói chân, vẫn ra chiêu.
                        if (e.IsBoss) EnemyStatusEffects.Of(e).Root(ThrowableItems.IceBossRoot);
                        else e.Freeze(ThrowableItems.IceFreeze);
                        EnemyStatusEffects.Of(e).ShowIce(e.IsBoss ? ThrowableItems.IceBossRoot : ThrowableItems.IceFreeze);
                    }
                    BlastRing.Spawn(at, ThrowableItems.IceRadius, color);
                    GameJuice.Sparkle(at, color, 30, ThrowableItems.IceRadius * 0.8f);
                    GameJuice.Shake(0.25f);
                    SoundManager.Instance?.PlayExplosion();
                    break;

                case ThrowableKind.Poison:
                    PoisonCloud.Spawn(at);
                    GameJuice.Sparkle(at, color, 18, 1f);
                    SoundManager.Instance?.PlayHit();
                    break;
            }
        }
    }

    /// <summary>
    /// Vùng khói độc: tồn tại 4s, cứ 0.5s gây 8 sát thương và làm chậm 40% mọi quái đứng trong bán kính 3m.
    /// Dùng bộ đếm tick thay vì coroutine để dừng ngay khi hết giờ và dễ đọc.
    /// </summary>
    public class PoisonCloud : MonoBehaviour
    {
        private float life;
        private float tickTimer;
        private SpriteRenderer sr;

        public static void Spawn(Vector2 at)
        {
            var go = new GameObject("PoisonCloud");
            go.transform.position = at;
            var c = go.AddComponent<PoisonCloud>();
            c.sr = go.AddComponent<SpriteRenderer>();
            c.sr.sprite = PolishKit.SoftDot;
            c.sr.sortingLayerName = "Projectiles_VFX";
            c.sr.sortingOrder = 30;
            var col = ThrowableItems.ColorOf(ThrowableKind.Poison);
            c.sr.color = new Color(col.r, col.g, col.b, 0f);
            // SoftDot là chấm tròn mờ: phóng to để đường kính ≈ 2 × bán kính vùng độc
            float s = ThrowableItems.PoisonRadius * 2.2f / Mathf.Max(0.01f, c.sr.sprite.bounds.size.x);
            go.transform.localScale = Vector3.one * s;
        }

        private void Update()
        {
            life += Time.deltaTime;
            tickTimer += Time.deltaTime;

            // Hiện dần 0.3s đầu, mờ dần 0.6s cuối, giữa chừng "thở" nhẹ
            float a = Mathf.Min(1f, life / 0.3f) * Mathf.Clamp01((ThrowableItems.PoisonDuration - life) / 0.6f);
            a *= 0.42f + 0.08f * Mathf.Sin(life * 6f);
            var c = sr.color; c.a = a; sr.color = c;

            while (tickTimer >= ThrowableItems.PoisonTick && life <= ThrowableItems.PoisonDuration + 0.01f)
            {
                tickTimer -= ThrowableItems.PoisonTick;
                foreach (var e in ThrowableItems.EnemiesInRadius(transform.position, ThrowableItems.PoisonRadius))
                {
                    e.TakeDamage(ThrowableItems.PoisonTickDamage);
                    // Làm chậm kéo dài hơn 1 tick một chút → đứng trong khói là bị chậm liên tục, ra khỏi khói thì hết ngay
                    if (e.IsAlive) EnemyStatusEffects.Of(e).Slow(ThrowableItems.PoisonSlow, ThrowableItems.PoisonTick + 0.15f);
                }
                GameJuice.Sparkle((Vector2)transform.position + Random.insideUnitCircle * ThrowableItems.PoisonRadius * 0.6f,
                    ThrowableItems.ColorOf(ThrowableKind.Poison), 4, 0.4f);
            }

            if (life >= ThrowableItems.PoisonDuration) Destroy(gameObject);
        }
    }

    /// <summary>Vòng tròn sóng nổ lan ra tới đúng bán kính ảnh hưởng → người chơi thấy rõ vùng trúng.</summary>
    public class BlastRing : MonoBehaviour
    {
        private const float Duration = 0.35f;
        private float t;
        private float radius;
        private SpriteRenderer sr;
        private Color color;
        private static Sprite ringSprite;

        public static void Spawn(Vector2 at, float radius, Color color)
        {
            if (ringSprite == null)
            {
                // Vành tròn tạo bằng code (không cần file ảnh): trong suốt ở giữa và ngoài mép, sáng nhất ở r ≈ 0.9
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.9f) / 0.1f);
                        px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                ringSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width / 2f);
            }
            var go = new GameObject("BlastRing");
            go.transform.position = at;
            var ring = go.AddComponent<BlastRing>();
            ring.radius = radius;
            ring.color = color;
            ring.sr = go.AddComponent<SpriteRenderer>();
            ring.sr.sprite = ringSprite;
            ring.sr.sortingLayerName = "Projectiles_VFX";
            ring.sr.sortingOrder = 35;
        }

        private void Update()
        {
            t += Time.deltaTime / Duration;
            float k = Mathf.Clamp01(t);
            // ringSprite rộng 2 đơn vị (pixelsPerUnit = nửa chiều rộng) → scale = bán kính
            transform.localScale = Vector3.one * Mathf.Lerp(0.3f, radius, 1f - (1f - k) * (1f - k));
            sr.color = new Color(color.r, color.g, color.b, 0.9f * (1f - k));
            if (k >= 1f) Destroy(gameObject);
        }
    }
}
