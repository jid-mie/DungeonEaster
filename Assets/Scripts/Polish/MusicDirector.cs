using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using NguyenVanHai.Enemies;
using DungeonEater.TranHuuHau.Prologue;

namespace DungeonEater.Polish
{
    /// <summary>
    /// Đạo diễn âm nhạc toàn game (tự khởi tạo, không cần đặt vào scene):
    ///  - Mỗi khu vực một bản nhạc riêng (Title / Làng / Quán / Hầm ngục / Mở đầu), chuyển cảnh bằng crossfade.
    ///  - Lớp âm thanh môi trường (gió hang, chim hót, tiếng quán xá) chạy song song dưới nhạc.
    ///  - Gặp Boss: tắt nhạc → tiếng trống mở màn → nhạc Boss. Hạ Boss: kèn chiến thắng → về nhạc hầm ngục.
    ///  - Âm lượng đọc trực tiếp từ GameSettingsMenuUI (thanh BGM/SFX) nên chỉnh là có hiệu lực ngay.
    /// Nhạc nằm ở Resources/Audio/Music, tạo bằng Tools/MusicGen/music_gen.py — thay file cùng tên là đổi nhạc.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        public static MusicDirector Instance { get; private set; }

        private const float CrossfadeTime = 1.6f;
        private const float MusicBaseGain = 0.85f;
        private const float AmbienceGain = 0.55f;

        private readonly AudioSource[] music = new AudioSource[2];
        private readonly float[] musicWeight = new float[2];
        private int activeIndex;
        private AudioSource ambience;
        private AudioSource jingle;
        private readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        private string currentTrack = "";
        private string currentAmbience = "";
        private float ambienceWeight;
        private float duck = 1f;
        private float duckTarget = 1f;
        private float duckUntil;
        private float holdMusicUntil;

        // Boss
        private readonly List<EnemyBase> engagedBosses = new List<EnemyBase>();
        private bool bossMode;
        private float bossPollTimer;
        private float bossFarTimer;

        public bool InBossFight => bossMode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("[Polish]");
            DontDestroyOnLoad(go);
            go.AddComponent<MusicDirector>();
            go.AddComponent<GameJuice>();
            go.AddComponent<AtmosphereDirector>();
        }

        private void Awake()
        {
            Instance = this;
            for (int i = 0; i < 2; i++)
            {
                music[i] = NewSource(true);
            }
            ambience = NewSource(true);
            jingle = NewSource(false);

            SceneManager.sceneLoaded += OnSceneLoaded;

            BossGiantSnakeAI.OnBossSpawned += b => OnBossEngaged(b);
            BossKingBoarAI.OnBossSpawned += b => OnBossEngaged(b);
            BossStoneGolemAI.OnBossSpawned += b => OnBossEngaged(b);
            BossGwynAI.OnBossSpawned += b => OnBossEngaged(b);
            BossSwordKnightAI.OnBossSpawned += b => OnBossEngaged(b);
            BossSpearKnightAI.OnBossSpawned += b => OnBossEngaged(b);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        private AudioSource NewSource(bool loop)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.volume = 0f;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            return src;
        }

        private AudioClip Load(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (cache.TryGetValue(path, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(path);
            cache[path] = clip;
            return clip;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            engagedBosses.Clear();
            bossMode = false;
            bossFarTimer = 0f;
            SilenceLegacyBgm();
        }

        /// <summary>Tắt nguồn BGM cũ trong SoundManager (bản loop 4 giây) để không chồng tiếng với nhạc mới.</summary>
        private static void SilenceLegacyBgm()
        {
            var sm = Core.SoundManager.Instance;
            if (sm == null) return;
            foreach (var src in sm.GetComponents<AudioSource>())
            {
                if (src.loop && src.isPlaying) src.Stop();
            }
        }

        // ------------------------------------------------------------------ chọn nhạc

        private string DesiredTrack()
        {
            var area = PolishKit.CurrentArea;
            if (area == AreaKind.Title) return "Audio/Music/bgm_title";
            if (bossMode) return "Audio/Music/bgm_boss";
            if (PrologueDirector.IsActive) return "Audio/Music/bgm_prologue";
            switch (area)
            {
                case AreaKind.Village: return "Audio/Music/bgm_village";
                case AreaKind.Restaurant: return "Audio/Music/bgm_restaurant";
                case AreaKind.Dungeon: return "Audio/Music/bgm_dungeon";
                default: return currentTrack;
            }
        }

        private static string DesiredAmbience()
        {
            switch (PolishKit.CurrentArea)
            {
                case AreaKind.Village: return "Audio/Ambience/amb_village";
                case AreaKind.Restaurant: return "Audio/Ambience/amb_restaurant";
                case AreaKind.Dungeon: return "Audio/Ambience/amb_dungeon";
                default: return "";
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (PolishKit.CurrentArea == AreaKind.Dungeon) UpdateBossState(dt);

            // Nhạc chính
            if (Time.unscaledTime >= holdMusicUntil)
            {
                string want = DesiredTrack();
                if (want != currentTrack) SwitchTo(want);
            }

            // Ambience
            string amb = DesiredAmbience();
            if (amb != currentAmbience)
            {
                ambienceWeight = Mathf.MoveTowards(ambienceWeight, 0f, dt / 1.0f);
                if (ambienceWeight <= 0.001f)
                {
                    currentAmbience = amb;
                    ambience.clip = Load(amb);
                    if (ambience.clip != null) ambience.Play(); else ambience.Stop();
                }
            }
            else if (ambience.clip != null)
            {
                ambienceWeight = Mathf.MoveTowards(ambienceWeight, 1f, dt / 2.0f);
            }

            // Duck (hạ nhạc khi phát jingle)
            if (Time.unscaledTime >= duckUntil) duckTarget = 1f;
            duck = Mathf.MoveTowards(duck, duckTarget, dt * (duckTarget < duck ? 4f : 0.8f));

            for (int i = 0; i < 2; i++)
            {
                float target = i == activeIndex ? 1f : 0f;
                musicWeight[i] = Mathf.MoveTowards(musicWeight[i], target, dt / CrossfadeTime);
                if (music[i].clip == null) musicWeight[i] = 0f;
                // đường cong equal-power cho crossfade mượt
                music[i].volume = Mathf.Sin(musicWeight[i] * Mathf.PI * 0.5f) * duck * PolishKit.MusicVolume * MusicBaseGain;
                if (i != activeIndex && musicWeight[i] <= 0f && music[i].isPlaying) music[i].Stop();
            }

            ambience.volume = ambienceWeight * PolishKit.SfxVolume * AmbienceGain * Mathf.Lerp(0.6f, 1f, duck);
            jingle.volume = PolishKit.MusicVolume * 1.15f;
        }

        private void SwitchTo(string track)
        {
            currentTrack = track;
            var clip = Load(track);
            if (clip == null) return;

            activeIndex = 1 - activeIndex;
            var src = music[activeIndex];
            src.clip = clip;
            src.time = 0f;
            src.Play();
        }

        // ------------------------------------------------------------------ jingles

        /// <summary>Phát đoạn nhạc ngắn (thắng / thua / mở màn boss), hạ nhạc nền trong lúc phát.</summary>
        public void PlayJingle(string name, float duckTo = 0.15f)
        {
            var clip = Load("Audio/Music/" + name);
            if (clip == null) return;
            jingle.Stop();
            jingle.PlayOneShot(clip);
            duckTarget = duckTo;
            duckUntil = Time.unscaledTime + clip.length * 0.85f;
        }

        public static void Jingle(string name, float duckTo = 0.15f)
        {
            if (Instance != null) Instance.PlayJingle(name, duckTo);
        }

        // ------------------------------------------------------------------ boss

        private void OnBossEngaged(EnemyBase boss)
        {
            if (boss == null || engagedBosses.Contains(boss)) return;
            engagedBosses.Add(boss);
            bossFarTimer = 0f;
            if (bossMode) return;

            bossMode = true;
            // Tắt hẳn nhạc hầm ngục, nổ trống mở màn, 1.6s sau mới vào nhạc Boss
            PlayJingle("jingle_boss_intro", 0f);
            holdMusicUntil = Time.unscaledTime + 1.6f;
            duckUntil = holdMusicUntil;
            GameJuice.BossIntro(boss);
        }

        /// <summary>Gọi khi một Boss chết (từ GameJuice).</summary>
        public void OnBossKilled(EnemyBase boss)
        {
            engagedBosses.Remove(boss);
            engagedBosses.RemoveAll(b => b == null || !b.IsAlive);
            if (!bossMode || engagedBosses.Count > 0) return;
            EndBossMode(true);
        }

        private void EndBossMode(bool victory)
        {
            bossMode = false;
            engagedBosses.Clear();
            if (victory)
            {
                PlayJingle("jingle_victory", 0f);
                holdMusicUntil = Time.unscaledTime + 4.5f;
            }
        }

        private void UpdateBossState(float dt)
        {
            if (!bossMode) return;
            bossPollTimer -= dt;
            if (bossPollTimer > 0f) return;
            bossPollTimer = 0.5f;

            engagedBosses.RemoveAll(b => b == null || !b.IsAlive);
            if (engagedBosses.Count == 0)
            {
                EndBossMode(false);
                return;
            }

            // Người chơi bỏ chạy thật xa (hoặc bị đưa về cổng sau khi gục) → trả lại nhạc hầm ngục
            var player = FindObjectOfType<HunterPlayer>();
            bool far = player == null;
            if (player != null)
            {
                far = true;
                foreach (var b in engagedBosses)
                {
                    if (Vector2.Distance(b.transform.position, player.transform.position) < 22f) { far = false; break; }
                }
            }
            bossFarTimer = far ? bossFarTimer + 0.5f : 0f;
            if (bossFarTimer >= 3f) EndBossMode(false);
        }

        /// <summary>Người chơi gục: nhạc buồn ngắn, thoát nhạc boss.</summary>
        public void OnPlayerDefeated()
        {
            if (bossMode) EndBossMode(false);
            PlayJingle("jingle_defeat", 0.05f);
            holdMusicUntil = Time.unscaledTime + 5f;
        }
    }
}
