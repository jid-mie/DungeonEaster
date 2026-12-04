using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DungeonEater.Polish
{
    /// <summary>
    /// Không khí cho từng khu vực (tự gắn mỗi khi vào scene):
    ///  - Vignette màu theo khu vực; trong Hầm ngục là "vùng sáng ngọn đuốc" bám theo người chơi, chập chờn nhẹ.
    ///  - Hạt bay lơ lửng theo camera: bụi + tàn lửa (Hầm ngục), phấn hoa + lá rơi (Làng), bụi nắng ấm (Quán),
    ///    tàn lửa + ánh sao (Màn hình chính).
    ///  - Lớp chớp màn hình, khung điện ảnh (letterbox) và băng-rôn tên Boss dùng chung cho GameJuice.
    /// </summary>
    public class AtmosphereDirector : MonoBehaviour
    {
        private static AtmosphereDirector I;

        private Canvas canvas;
        private RawImage vignette;
        private Image flash;
        private RectTransform barTop, barBottom;
        private Text banner;
        private CanvasGroup bannerGroup;

        private AreaKind area;
        private Transform followTarget;
        private bool torchMode;
        private float vignetteAlpha;
        private float flashAlpha;
        private float flashFade = 1f;
        private Color flashColor;
        private float letterboxUntil;
        private float letterbox;
        private Coroutine bannerRoutine;

        private GameObject ambientRoot;
        private UIEmbers uiEmbers;

        private void Awake()
        {
            I = this;
            BuildOverlay();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (I == this) I = null;
        }

        // ================================================================== overlay UI

        private void BuildOverlay()
        {
            var go = new GameObject("Polish_Overlay");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -50; // nằm dưới HUD của game nhưng trên thế giới
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // Vignette (ảnh lớn hơn màn hình để tâm có thể di chuyển theo người chơi)
            var vgo = new GameObject("Vignette");
            vgo.transform.SetParent(go.transform, false);
            vignette = vgo.AddComponent<RawImage>();
            vignette.raycastTarget = false;
            vignette.texture = PolishKit.RadialTexture(0.16f, 0.58f);
            var vrt = vignette.rectTransform;
            vrt.anchorMin = vrt.anchorMax = new Vector2(0.5f, 0.5f);
            vrt.sizeDelta = new Vector2(4400, 4400);
            vignette.color = new Color(0, 0, 0, 0);

            flash = MakeImage(go.transform, "Flash", Vector2.zero, Vector2.one);
            flash.color = Color.clear;

            barTop = MakeImage(go.transform, "LetterboxTop", new Vector2(0, 1), new Vector2(1, 1)).rectTransform;
            barBottom = MakeImage(go.transform, "LetterboxBottom", new Vector2(0, 0), new Vector2(1, 0)).rectTransform;
            barTop.GetComponent<Image>().color = Color.black;
            barBottom.GetComponent<Image>().color = Color.black;
            barTop.pivot = new Vector2(0.5f, 1f);
            barBottom.pivot = new Vector2(0.5f, 0f);
            barTop.sizeDelta = barBottom.sizeDelta = new Vector2(0, 0);

            // Băng-rôn (canvas riêng, nằm trên HUD)
            var bgo = new GameObject("Polish_Banner");
            bgo.transform.SetParent(transform, false);
            var bc = bgo.AddComponent<Canvas>();
            bc.renderMode = RenderMode.ScreenSpaceOverlay;
            bc.sortingOrder = 900;
            var bs = bgo.AddComponent<CanvasScaler>();
            bs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bs.referenceResolution = new Vector2(1920, 1080);
            bs.matchWidthOrHeight = 0.5f;
            bannerGroup = bgo.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;

            var tgo = new GameObject("BannerText");
            tgo.transform.SetParent(bgo.transform, false);
            banner = tgo.AddComponent<Text>();
            banner.font = PolishKit.UIFont;
            banner.fontSize = 72;
            banner.fontStyle = FontStyle.Bold;
            banner.alignment = TextAnchor.MiddleCenter;
            banner.supportRichText = true;
            banner.raycastTarget = false;
            banner.horizontalOverflow = HorizontalWrapMode.Overflow;
            banner.verticalOverflow = VerticalWrapMode.Overflow;
            var trt = banner.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.68f);
            trt.sizeDelta = new Vector2(1600, 220);
            var outline = tgo.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.9f);
            outline.effectDistance = new Vector2(3, -3);
            var shadow = tgo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.6f);
            shadow.effectDistance = new Vector2(0, -8);
        }

        private static Image MakeImage(Transform parent, string name, Vector2 aMin, Vector2 aMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return img;
        }

        // ================================================================== theo scene

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            area = PolishKit.AreaOf(scene.name);
            followTarget = null;
            torchMode = area == AreaKind.Dungeon;
            letterboxUntil = 0f;
            flashAlpha = 0f;

            switch (area)
            {
                case AreaKind.Dungeon:
                    vignette.color = new Color(0.02f, 0.01f, 0.06f, 0f);
                    vignetteAlpha = 0.78f;
                    break;
                case AreaKind.Village:
                    vignette.color = new Color(0.18f, 0.08f, 0.02f, 0f);
                    vignetteAlpha = 0.42f;
                    break;
                case AreaKind.Restaurant:
                    vignette.color = new Color(0.16f, 0.06f, 0.02f, 0f);
                    vignetteAlpha = 0.45f;
                    break;
                default:
                    vignetteAlpha = 0f;
                    break;
            }

            if (ambientRoot != null) Destroy(ambientRoot);
            ambientRoot = null;
            if (uiEmbers != null) Destroy(uiEmbers.gameObject);
            uiEmbers = null;
            StartCoroutine(SpawnAmbientNextFrame());
        }

        private IEnumerator SpawnAmbientNextFrame()
        {
            yield return null; // chờ camera / player của scene mới khởi tạo
            if (area == AreaKind.Title)
            {
                // Màn hình chính vẽ ảnh nền bằng Canvas nên hạt trong thế giới bị che: dùng hạt UI đặt ngay trên canvas đó
                uiEmbers = UIEmbers.Create(SceneManager.GetActiveScene());
            }
            else
            {
                BuildAmbient(area);
            }
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var cam = Camera.main;

            // ---- vignette / vùng sáng đuốc
            var vrt = vignette.rectTransform;
            Vector2 center = Vector2.zero;
            float flicker = 1f;
            if (torchMode && cam != null)
            {
                if (followTarget == null)
                {
                    var hunter = FindObjectOfType<HunterPlayer>();
                    if (hunter != null) followTarget = hunter.transform;
                }
                if (followTarget != null)
                {
                    Vector3 vp = cam.WorldToViewportPoint(followTarget.position);
                    var canvasRt = (RectTransform)canvas.transform;
                    center = new Vector2((vp.x - 0.5f) * canvasRt.rect.width, (vp.y - 0.5f) * canvasRt.rect.height);
                }
                flicker = 1f + (Mathf.PerlinNoise(Time.unscaledTime * 3.1f, 0.4f) - 0.5f) * 0.05f;
            }
            vrt.anchoredPosition = Vector2.Lerp(vrt.anchoredPosition, center, 1f - Mathf.Exp(-dt * 12f));
            vrt.localScale = Vector3.one * flicker;
            var vc = vignette.color;
            vc.a = Mathf.MoveTowards(vc.a, vignetteAlpha, dt * 0.8f);
            vignette.color = vc;

            // ---- chớp màn hình
            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.Max(0f, flashAlpha - dt / flashFade);
                flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, flashColor.a * flashAlpha);
            }
            else if (flash.color.a > 0f)
            {
                flash.color = Color.clear;
            }

            // ---- letterbox
            float lbTarget = Time.unscaledTime < letterboxUntil ? 1f : 0f;
            letterbox = Mathf.MoveTowards(letterbox, lbTarget, dt / 0.35f);
            float h = Mathf.SmoothStep(0f, 1f, letterbox) * 120f;
            barTop.sizeDelta = new Vector2(0, h);
            barBottom.sizeDelta = new Vector2(0, h);

            // ---- hạt môi trường bám theo camera
            if (ambientRoot != null && cam != null)
            {
                Vector3 p = cam.transform.position;
                ambientRoot.transform.position = new Vector3(p.x, p.y, 0f);
            }
        }

        // ================================================================== API cho GameJuice

        public static void Flash(Color color, float seconds)
        {
            if (I == null) return;
            // chớp mạnh hơn sẽ đè chớp yếu
            float current = I.flashColor.a * I.flashAlpha;
            if (color.a < current) return;
            I.flashColor = color;
            I.flashAlpha = 1f;
            I.flashFade = Mathf.Max(0.05f, seconds);
        }

        public static void Letterbox(float seconds)
        {
            if (I == null) return;
            I.letterboxUntil = Time.unscaledTime + seconds;
        }

        public static void Banner(string text, Color color)
        {
            if (I == null) return;
            if (I.bannerRoutine != null) I.StopCoroutine(I.bannerRoutine);
            I.bannerRoutine = I.StartCoroutine(I.BannerRoutine(text, color));
        }

        private IEnumerator BannerRoutine(string text, Color color)
        {
            banner.text = text;
            banner.color = color;
            var rt = banner.rectTransform;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.35f;
                float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
                bannerGroup.alpha = e;
                rt.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, e);
                yield return null;
            }
            float hold = Time.unscaledTime + 1.8f;
            while (Time.unscaledTime < hold)
            {
                rt.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.015f);
                yield return null;
            }
            t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.5f;
                bannerGroup.alpha = 1f - t;
                yield return null;
            }
            bannerGroup.alpha = 0f;
            bannerRoutine = null;
        }

        // ================================================================== hạt môi trường

        private void BuildAmbient(AreaKind kind)
        {
            var cam = Camera.main;
            if (cam == null || kind == AreaKind.Other) return;

            ambientRoot = new GameObject("Polish_Ambient");
            float halfH = cam.orthographic ? cam.orthographicSize : 5f;
            float halfW = halfH * cam.aspect;
            var box = new Vector3(halfW * 2.4f, halfH * 2.4f, 0.1f);

            switch (kind)
            {
                case AreaKind.Dungeon:
                    Motes(box, new Color(0.7f, 0.78f, 1f, 0.55f), 16f, 0.07f, 0.16f, 0.15f, -0.05f);
                    Embers(box, new Color(1f, 0.55f, 0.2f, 0.95f), 5f);
                    break;
                case AreaKind.Village:
                    Motes(box, new Color(1f, 0.97f, 0.75f, 0.7f), 12f, 0.07f, 0.15f, 0.25f, 0.05f);
                    Leaves(box);
                    break;
                case AreaKind.Restaurant:
                    Motes(box, new Color(1f, 0.88f, 0.62f, 0.55f), 10f, 0.06f, 0.13f, 0.12f, 0.03f);
                    break;
                case AreaKind.Title:
                    Embers(box, new Color(1f, 0.6f, 0.25f, 0.9f), 9f);
                    Motes(box, new Color(1f, 0.95f, 0.8f, 0.6f), 8f, 0.04f, 0.1f, 0.2f, 0.1f);
                    break;
            }
        }

        private ParticleSystem AmbientPS(string name, Vector3 box, int order)
        {
            var ps = PolishKit.NewParticles(name, ambientRoot.transform.position, "Overhead", order);
            ps.transform.SetParent(ambientRoot.transform, true);
            var main = ps.main;
            main.loop = true;
            main.duration = 10f;
            main.maxParticles = 300;
            main.prewarm = true;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            return ps;
        }

        /// <summary>Bụi/phấn sáng trôi chậm, nhấp nháy nhẹ.</summary>
        private void Motes(Vector3 box, Color c, float rate, float minSize, float maxSize, float drift, float rise)
        {
            var ps = AmbientPS("Motes", box, 50);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, drift);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = c;
            var em = ps.emission;
            em.rateOverTime = rate;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = PolishKit.FadeGradient(Color.white, 0.25f, 0.7f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.1f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(rise);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(0.55f, 0.75f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0.5f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);
            ps.gameObject.SetActive(true);
            ps.Play();
        }

        /// <summary>Tàn lửa bay lên, uốn lượn.</summary>
        private void Embers(Vector3 box, Color c, float rate)
        {
            var ps = AmbientPS("Embers", box, 60);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(c, new Color(1f, 0.85f, 0.4f, c.a));
            var em = ps.emission;
            em.rateOverTime = rate;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.5f;
            noise.scrollSpeed = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = PolishKit.FadeGradient(Color.white, 0.1f, 0.5f);
            ps.gameObject.SetActive(true);
            ps.Play();
        }

        /// <summary>Lá rơi chao nghiêng trong làng.</summary>
        private void Leaves(Vector3 box)
        {
            var ps = AmbientPS("Leaves", box, 55);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.05f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.16f, 0.24f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.08f, 0.12f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(1f, 1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.78f, 0.3f, 0.85f), new Color(0.95f, 0.6f, 0.2f, 0.85f));
            var em = ps.emission;
            em.rateOverTime = 2.2f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.2f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.4f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = PolishKit.FadeGradient(Color.white, 0.1f, 0.8f);
            ps.gameObject.SetActive(true);
            ps.Play();
        }
    }

    /// <summary>Tàn lửa bay lên trên nền màn hình chính (dạng UI, không chặn chuột).</summary>
    public class UIEmbers : MonoBehaviour
    {
        private struct Ember { public RectTransform rt; public Image img; public Vector2 vel; public float life, age, phase, size; }
        private readonly Ember[] embers = new Ember[90];
        private RectTransform area;

        public static UIEmbers Create(Scene scene)
        {
            int order = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var c in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) order = Mathf.Max(order, c.sortingOrder);
                }
            }
            var go = new GameObject("Polish_TitleEmbers");
            SceneManager.MoveGameObjectToScene(go, scene);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order + 1;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var fx = go.AddComponent<UIEmbers>();
            fx.area = (RectTransform)go.transform;
            return fx;
        }

        private void Start()
        {
            for (int i = 0; i < embers.Length; i++)
            {
                var g = new GameObject("e");
                g.transform.SetParent(transform, false);
                var img = g.AddComponent<Image>();
                img.sprite = PolishKit.SoftDot;
                img.raycastTarget = false;
                embers[i] = new Ember { rt = img.rectTransform, img = img };
                Respawn(ref embers[i], true);
            }
        }

        private void Respawn(ref Ember e, bool anywhere)
        {
            var r = area.rect;
            float x = Random.Range(r.xMin, r.xMax);
            float y = anywhere ? Random.Range(r.yMin, r.yMax) : r.yMin - 20f;
            e.rt.anchoredPosition = new Vector2(x, y);
            e.vel = new Vector2(Random.Range(-15f, 25f), Random.Range(40f, 110f));
            e.life = Random.Range(5f, 10f);
            e.age = anywhere ? Random.Range(0f, e.life) : 0f;
            e.phase = Random.Range(0f, 10f);
            e.size = Random.Range(12f, 26f);
            bool gold = Random.value < 0.35f;
            e.img.color = gold ? new Color(1f, 0.85f, 0.45f, 0f) : new Color(1f, 0.5f, 0.15f, 0f);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            for (int i = 0; i < embers.Length; i++)
            {
                ref Ember e = ref embers[i];
                if (e.rt == null) continue;
                e.age += dt;
                if (e.age >= e.life)
                {
                    Respawn(ref e, false);
                    continue;
                }
                float wobble = Mathf.Sin(t * 1.3f + e.phase) * 22f;
                e.rt.anchoredPosition += new Vector2(e.vel.x + wobble, e.vel.y) * dt;
                float k = e.age / e.life;
                float a = Mathf.Clamp01(k / 0.15f) * Mathf.Clamp01((1f - k) / 0.4f);
                a *= 0.55f + 0.45f * Mathf.Sin(t * 7f + e.phase * 3f);
                var c = e.img.color;
                c.a = a;
                e.img.color = c;
                e.rt.sizeDelta = Vector2.one * e.size * (1f - k * 0.5f);
            }
        }
    }
}
