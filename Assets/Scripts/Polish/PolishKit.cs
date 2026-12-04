using UnityEngine;
using UnityEngine.SceneManagement;
using NguyenVanHai.UI;

namespace DungeonEater.Polish
{
    /// <summary>Loại khu vực hiện tại, suy ra từ tên scene (Title / Village_Hau / Restaurant_Hien / Dungeon ...).</summary>
    public enum AreaKind { Other, Title, Village, Restaurant, Dungeon }

    /// <summary>
    /// Tiện ích dùng chung cho lớp "Polish": tạo texture/material/font lúc chạy để không cần asset thủ công,
    /// đọc cài đặt người chơi (âm lượng, rung màn hình, số damage).
    /// </summary>
    public static class PolishKit
    {
        private static Sprite softDot;
        private static Material particleMat;
        private static Font font;

        public static AreaKind CurrentArea => AreaOf(SceneManager.GetActiveScene().name);

        public static AreaKind AreaOf(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return AreaKind.Other;
            string s = sceneName.ToLowerInvariant();
            if (s.Contains("title")) return AreaKind.Title;
            if (s.Contains("village")) return AreaKind.Village;
            if (s.Contains("restaurant")) return AreaKind.Restaurant;
            if (s.Contains("dungeon")) return AreaKind.Dungeon;
            return AreaKind.Other;
        }

        // ------------------------------------------------------------------ cài đặt người chơi

        private static GameSettingsData Settings => GameSettingsMenuUI.CurrentSettings ?? GameSettingsData.CreateDefault();
        public static float MusicVolume => Mathf.Clamp01(Settings.bgmVolume);
        public static float SfxVolume => Mathf.Clamp01(Settings.sfxVolume);
        public static bool ShowDamageNumbers => Settings.showDamageNumbers;
        /// <summary>Hệ số rung: 0 = tắt, 1 = mặc định (thanh trượt Settings mặc định 0.7).</summary>
        public static float ShakeScale => Mathf.Clamp(Settings.screenShake / 0.7f, 0f, 1.6f);

        // ------------------------------------------------------------------ asset tạo lúc chạy

        /// <summary>Chấm tròn mềm (gradient) dùng cho particle và đom đóm.</summary>
        public static Sprite SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * (3f - 2f * a);
                        px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                softDot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                softDot.name = "Polish_SoftDot";
                return softDot;
            }
        }

        public static Material ParticleMaterial
        {
            get
            {
                if (particleMat != null) return particleMat;
                var shader = Shader.Find("Sprites/Default");
                particleMat = new Material(shader) { name = "Polish_Particle", mainTexture = SoftDot.texture };
                return particleMat;
            }
        }

        public static Font UIFont
        {
            get
            {
                if (font != null) return font;
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return font;
            }
        }

        /// <summary>
        /// Texture vignette tròn: trong suốt ở giữa, tối dần ra mép. inner/outer tính theo bán kính 0..1.
        /// </summary>
        public static Texture2D RadialTexture(float inner, float outer, int size = 256)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.InverseLerp(inner, outer, r);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Tạo ParticleSystem trống (đã dừng) với material mềm, sẵn sàng cấu hình.</summary>
        public static ParticleSystem NewParticles(string name, Vector3 pos, string sortingLayer, int order)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            go.SetActive(false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = false;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial;
            r.sortingLayerName = sortingLayer;
            r.sortingOrder = order;
            return ps;
        }

        public static Gradient FadeGradient(Color c, float fadeIn = 0.1f, float fadeOut = 0.6f)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(c.a, fadeIn), new GradientAlphaKey(c.a, fadeOut), new GradientAlphaKey(0f, 1f) });
            return g;
        }
    }
}
