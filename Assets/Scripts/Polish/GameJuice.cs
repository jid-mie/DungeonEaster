using System.Collections;
using UnityEngine;
using NguyenVanHai.Enemies;
using DungeonEater.Core;

namespace DungeonEater.Polish
{
    /// <summary>
    /// "Game feel" cho chiến đấu: âm thanh từng đòn (pitch ngẫu nhiên để không nhàm), rung màn hình,
    /// khựng hình (hit-stop) khi chém trúng, số damage bay lên, tia lửa, chớp đỏ khi bị đánh,
    /// slow-motion khi hạ Boss. Gọi qua các hàm static — an toàn kể cả khi chưa khởi tạo.
    /// Tôn trọng cài đặt "Rung màn hình" và "Hiện số damage" trong Settings.
    /// </summary>
    public class GameJuice : MonoBehaviour
    {
        private static GameJuice I;

        private AudioSource[] pool;
        private int poolIndex;

        // Rung màn hình kiểu "trauma": cộng dồn, giảm dần, độ lệch = trauma^2
        private float trauma;
        private Camera shakenCam;
        private Vector3 shakeOffset;
        private bool offsetApplied;

        // Hit-stop
        private bool hitStopping;
        private float hitStopEnd;
        private float hitStopScale = 1f;

        private void Awake()
        {
            I = this;
            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                pool[i] = src;
            }
            Camera.onPreCull += ApplyShake;
            Camera.onPostRender += RestoreShake;
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= ApplyShake;
            Camera.onPostRender -= RestoreShake;
            if (I == this) I = null;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            trauma = Mathf.Max(0f, trauma - dt * 1.8f);

            if (hitStopping)
            {
                if (Mathf.Abs(Time.timeScale - hitStopScale) > 0.001f)
                {
                    hitStopping = false; // game đã tự đổi timeScale (Pause...) → nhường quyền
                }
                else if (Time.unscaledTime >= hitStopEnd)
                {
                    Time.timeScale = 1f;
                    hitStopping = false;
                }
            }
        }

        // ================================================================== rung camera

        private void ApplyShake(Camera cam)
        {
            if (cam != Camera.main || trauma <= 0.001f || offsetApplied) return;
            float t = Time.unscaledTime * 28f;
            float amount = trauma * trauma * 0.45f * PolishKit.ShakeScale;
            if (amount <= 0.0005f) return;
            shakeOffset = new Vector3(
                (Mathf.PerlinNoise(t, 0.3f) * 2f - 1f) * amount,
                (Mathf.PerlinNoise(0.7f, t) * 2f - 1f) * amount,
                0f);
            shakenCam = cam;
            cam.transform.position += shakeOffset;
            offsetApplied = true;
        }

        private void RestoreShake(Camera cam)
        {
            if (!offsetApplied || cam != shakenCam) return;
            if (cam != null) cam.transform.position -= shakeOffset;
            offsetApplied = false;
        }

        public static void Shake(float amount)
        {
            if (I == null) return;
            I.trauma = Mathf.Clamp01(I.trauma + amount);
        }

        // ================================================================== hit-stop

        public static void HitStop(float realSeconds, float scale = 0.05f)
        {
            if (I == null || realSeconds <= 0f) return;
            if (!I.hitStopping && Time.timeScale < 0.99f) return; // đang pause / đang slow-mo của người khác
            I.hitStopEnd = Mathf.Max(I.hitStopEnd, Time.unscaledTime + realSeconds);
            I.hitStopScale = I.hitStopping ? Mathf.Min(I.hitStopScale, scale) : scale;
            Time.timeScale = I.hitStopScale;
            I.hitStopping = true;
        }

        // ================================================================== âm thanh

        public static void Sfx(AudioClip clip, float volume = 1f, float pitchMin = 0.92f, float pitchMax = 1.08f)
        {
            if (I == null || clip == null) return;
            var src = I.pool[I.poolIndex];
            I.poolIndex = (I.poolIndex + 1) % I.pool.Length;
            src.pitch = Random.Range(pitchMin, pitchMax);
            src.volume = Mathf.Clamp01(volume * PolishKit.SfxVolume);
            src.clip = clip;
            src.Play();
        }

        private static SoundManager SM => SoundManager.Instance;

        // ================================================================== sự kiện người chơi

        public static void PlayerSwing(bool heavy)
        {
            if (SM == null) return;
            if (heavy) Sfx(SM.swordHeavyClip, 0.9f, 0.85f, 0.95f);
            else Sfx(SM.swordSlashClip, 0.75f, 0.95f, 1.15f);
        }

        public static void PlayerSpin()
        {
            if (SM != null) Sfx(SM.swordHeavyClip, 1f, 0.75f, 0.8f);
            Shake(0.25f);
        }

        public static void PlayerShoot(bool strong)
        {
            if (SM != null) Sfx(SM.bowShootClip, strong ? 1f : 0.75f, strong ? 0.8f : 1f, strong ? 0.9f : 1.15f);
            if (strong) Shake(0.15f);
        }

        public static void PlayerDash(Vector3 pos, Vector2 dir)
        {
            if (SM != null) Sfx(SM.dashClip, 0.7f, 0.95f, 1.1f);
            if (I == null) return;
            var ps = PolishKit.NewParticles("Juice_DashDust", pos + new Vector3(0f, -0.35f, 0f), "Projectiles_VFX", 5900);
            var main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
            main.startColor = new Color(0.85f, 0.8f, 0.72f, 0.55f);
            main.stopAction = ParticleSystemStopAction.Destroy;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(0f, 0f, 0f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-dir.x * 1.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-dir.y * 1.5f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = PolishKit.FadeGradient(Color.white, 0.05f, 0.3f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
            ps.gameObject.SetActive(true);
            ps.Play();
        }

        public static void PlayerHurt(Vector3 pos, float damage)
        {
            if (SM != null) Sfx(SM.hitClip, 1f, 0.7f, 0.8f);
            Shake(Mathf.Clamp(0.3f + damage * 0.012f, 0.3f, 0.6f));
            HitStop(0.06f, 0.1f);
            AtmosphereDirector.Flash(new Color(0.85f, 0.05f, 0.05f, 0.28f), 0.35f);
            DamageNumber(pos, damage, new Color(1f, 0.32f, 0.3f), false);
        }

        public static void PlayerHealed(Vector3 pos, float amount)
        {
            if (amount <= 0f) return;
            if (SM != null) Sfx(SM.pickupClip, 0.8f, 1.2f, 1.3f);
            MusicDirector.Jingle("jingle_level_up", 0.6f);
            AtmosphereDirector.Flash(new Color(0.3f, 1f, 0.45f, 0.12f), 0.4f);
            Popup(pos + Vector3.up * 0.9f, "+" + Mathf.RoundToInt(amount), new Color(0.45f, 1f, 0.5f), 1.1f);
            Sparkle(pos, new Color(0.5f, 1f, 0.6f, 0.9f), 16, 1.2f);
        }

        public static void PlayerDied(Vector3 pos)
        {
            Shake(0.7f);
            AtmosphereDirector.Flash(new Color(0.5f, 0f, 0f, 0.55f), 1.2f);
            if (I != null) I.StartCoroutine(I.SlowMo(0.25f, 0.9f));
            if (MusicDirector.Instance != null) MusicDirector.Instance.OnPlayerDefeated();
        }

        // ================================================================== sự kiện quái

        public static void EnemyHit(EnemyBase enemy, float damage, bool killed)
        {
            if (enemy == null) return;
            Vector3 pos = enemy.transform.position;
            bool big = damage >= 30f;

            if (SM != null) Sfx(SM.hitClip, big ? 1f : 0.8f, big ? 0.8f : 0.95f, big ? 0.9f : 1.15f);
            Sparks(pos, big ? 16 : 9, big ? new Color(1f, 0.75f, 0.3f) : new Color(1f, 0.95f, 0.75f));
            DamageNumber(pos, damage, big ? new Color(1f, 0.6f, 0.15f) : new Color(1f, 0.97f, 0.85f), big);

            if (!killed)
            {
                HitStop(big ? 0.07f : 0.035f);
                Shake(enemy.IsBoss ? 0.12f : (big ? 0.14f : 0.06f));
            }
        }

        public static void EnemyDied(EnemyBase enemy)
        {
            if (enemy == null) return;
            Vector3 pos = enemy.transform.position;
            if (enemy.IsBoss)
            {
                Shake(1f);
                AtmosphereDirector.Flash(new Color(1f, 0.95f, 0.8f, 0.6f), 0.9f);
                if (SM != null) Sfx(SM.explosionClip, 1f, 0.7f, 0.75f);
                Sparkle(pos, new Color(1f, 0.85f, 0.35f, 1f), 60, 3.5f);
                Sparks(pos, 40, new Color(1f, 0.7f, 0.25f));
                if (I != null) I.StartCoroutine(I.SlowMo(0.2f, 1.4f));
                if (MusicDirector.Instance != null) MusicDirector.Instance.OnBossKilled(enemy);
                AtmosphereDirector.Banner("ĐÃ HẠ GỤC BOSS!", new Color(1f, 0.85f, 0.35f));
            }
            else
            {
                HitStop(0.08f);
                Shake(0.18f);
                if (SM != null) Sfx(SM.explosionClip, 0.35f, 1.3f, 1.5f);
                Sparkle(pos, new Color(0.75f, 0.6f, 1f, 0.85f), 18, 1.6f);
            }
        }

        /// <summary>Boss vừa nhập trận (gọi từ MusicDirector).</summary>
        public static void BossIntro(EnemyBase boss)
        {
            Shake(0.8f);
            AtmosphereDirector.Flash(new Color(0.6f, 0.05f, 0.05f, 0.35f), 0.8f);
            AtmosphereDirector.Letterbox(2.6f);
            AtmosphereDirector.Banner(BossTitle(boss), new Color(1f, 0.35f, 0.25f));
        }

        private static string BossTitle(EnemyBase boss)
        {
            switch (boss)
            {
                case BossGiantSnakeAI _: return "RẮN KHỔNG LỒ\n<size=30>Chúa Tể Hang Tối</size>";
                case BossKingBoarAI _: return "KING BOAR\n<size=30>Bá Chủ Đầm Lầy</size>";
                case BossStoneGolemAI _: return "NGƯỜI ĐÁ KHỔNG LỒ\n<size=30>Hộ Vệ Băng Nguyên</size>";
                case BossGwynAI _: return "GWYN\n<size=30>Thần Sáng Tạo</size>";
                case BossSwordKnightAI _:
                case BossSpearKnightAI _: return "ĐÔI HIỆP SĨ\n<size=30>Song Kiếm Cấm Vệ</size>";
                default: return "BOSS";
            }
        }

        // ================================================================== hiệu ứng hình

        private IEnumerator SlowMo(float scale, float realSeconds)
        {
            if (Time.timeScale < 0.99f && !hitStopping) yield break;
            hitStopping = false;
            Time.timeScale = scale;
            float end = Time.unscaledTime + realSeconds;
            while (Time.unscaledTime < end)
            {
                if (Mathf.Abs(Time.timeScale - scale) > 0.001f) yield break; // bị Pause chen ngang
                yield return null;
            }
            // trả dần về 1 cho mượt
            float t = 0f;
            while (t < 1f)
            {
                if (Time.timeScale < scale - 0.001f) yield break;
                t += Time.unscaledDeltaTime / 0.35f;
                Time.timeScale = Mathf.Lerp(scale, 1f, t);
                yield return null;
            }
            Time.timeScale = 1f;
        }

        public static void Sparks(Vector3 pos, int count, Color color)
        {
            if (I == null) return;
            var ps = PolishKit.NewParticles("Juice_Sparks", pos, "Projectiles_VFX", 6500);
            var main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = color;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.1f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = PolishKit.FadeGradient(Color.white, 0.01f, 0.4f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 6f;
            limit.dampen = 0.2f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 1.5f;
            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ps.gameObject.SetActive(true);
            ps.Play();
        }

        /// <summary>Bụi sáng lấp lánh bay tỏa ra (chết, hồi máu, nhặt đồ).</summary>
        public static void Sparkle(Vector3 pos, Color color, int count, float spread)
        {
            if (I == null) return;
            var ps = PolishKit.NewParticles("Juice_Sparkle", pos, "Projectiles_VFX", 6400);
            var main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(spread * 0.4f, spread);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.28f);
            main.startColor = color;
            main.gravityModifier = -0.05f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = PolishKit.FadeGradient(Color.white, 0.05f, 0.5f);
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 3.5f;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.8f;
            ps.emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ps.gameObject.SetActive(true);
            ps.Play();
        }

        public static void DamageNumber(Vector3 pos, float damage, Color color, bool big)
        {
            if (!PolishKit.ShowDamageNumbers || damage <= 0f) return;
            Popup(pos + new Vector3(Random.Range(-0.25f, 0.25f), 0.6f, 0f), Mathf.RoundToInt(damage).ToString(), color, big ? 1.45f : 1f);
        }

        public static void Popup(Vector3 pos, string text, Color color, float scale)
        {
            if (I == null) return;
            var go = new GameObject("Juice_Popup");
            go.transform.position = pos;
            var popup = go.AddComponent<FloatingText>();
            popup.Init(text, color, scale);
        }
    }

    /// <summary>Chữ bay lên (damage / hồi máu): nảy to ra rồi thu lại, trôi lên và mờ dần.</summary>
    public class FloatingText : MonoBehaviour
    {
        private TextMesh main;
        private TextMesh shadow;
        private Color color;
        private float baseScale;
        private float age;
        private const float Life = 0.85f;
        private Vector3 velocity;

        public void Init(string text, Color c, float scale)
        {
            color = c;
            baseScale = scale;
            velocity = new Vector3(Random.Range(-0.4f, 0.4f), 2.4f, 0f);
            shadow = Make("Shadow", text, new Color(0f, 0f, 0f, 0.8f), 9000, new Vector3(0.035f, -0.035f, 0f));
            main = Make("Text", text, c, 9001, Vector3.zero);
            transform.localScale = Vector3.zero;
        }

        private TextMesh Make(string n, string text, Color c, int order, Vector3 offset)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = offset;
            var tm = go.AddComponent<TextMesh>();
            tm.font = PolishKit.UIFont;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = c;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = tm.font.material;
            mr.sortingLayerName = "UI_World";
            mr.sortingOrder = order;
            return tm;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            age += dt;
            float k = age / Life;
            if (k >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            // nảy: 0 → 1.35 → 1
            float pop = k < 0.12f ? Mathf.Lerp(0f, 1.35f, k / 0.12f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((k - 0.12f) / 0.15f));
            transform.localScale = Vector3.one * pop * baseScale;
            velocity.y = Mathf.Max(0.3f, velocity.y - 5f * dt);
            transform.position += velocity * dt;
            float a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
            main.color = new Color(color.r, color.g, color.b, a);
            shadow.color = new Color(0f, 0f, 0f, 0.8f * a);
        }
    }
}
