using System;
using UnityEngine;

namespace DungeonEater.TranHuuHau.Prologue
{
    /// <summary>
    /// Vật phẩm nằm dưới đất trong cutscene mở đầu (Kiếm, Cung, Túi đồ ăn):
    /// lơ lửng nhấp nhô, có vầng sáng và tên ở trên; người chơi đi tới gần là tự nhặt.
    /// </summary>
    public class ProloguePickup : MonoBehaviour
    {
        private Transform target;
        private Action onPicked;
        private float radius;
        private Transform visual;
        private SpriteRenderer glow;
        private float phase;
        private bool picked;

        public static ProloguePickup Spawn(Vector3 position, Sprite icon, string label, float worldSize, Transform player, Action onPicked, float radius = 0.9f)
        {
            var go = new GameObject("ProloguePickup_" + label);
            go.transform.position = position;
            var p = go.AddComponent<ProloguePickup>();
            p.target = player;
            p.onPicked = onPicked;
            p.radius = radius;
            p.Build(icon, label, worldSize);
            return p;
        }

        private void Build(Sprite icon, string label, float worldSize)
        {
            int layer = SortingLayer.NameToID("Entities");

            // Vầng sáng mờ dưới vật phẩm
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(transform, false);
            glow = glowGo.AddComponent<SpriteRenderer>();
            glow.sprite = MakeGlowSprite();
            glow.color = new Color(1f, 0.85f, 0.35f, 0.55f);
            glow.sortingLayerID = layer;
            glow.sortingOrder = 6400;
            glowGo.transform.localScale = Vector3.one * worldSize * 1.9f;

            visual = new GameObject("Icon").transform;
            visual.SetParent(transform, false);
            var sr = visual.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = icon;
            sr.sortingLayerID = layer;
            sr.sortingOrder = 6401;
            if (icon != null)
            {
                float size = Mathf.Max(icon.bounds.size.x, icon.bounds.size.y);
                visual.localScale = Vector3.one * (worldSize / Mathf.Max(0.01f, size));
            }

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(transform, false);
            textGo.transform.localPosition = new Vector3(0f, worldSize * 0.75f + 0.1f, 0f);
            var tm = textGo.AddComponent<TextMesh>();
            tm.text = label;
            tm.anchor = TextAnchor.LowerCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 48;
            tm.characterSize = 0.035f;
            tm.color = new Color(1f, 0.9f, 0.55f);
            var mr = textGo.GetComponent<MeshRenderer>();
            mr.sortingLayerID = layer;
            mr.sortingOrder = 6402;

            phase = UnityEngine.Random.value * 6f;
        }

        private static Sprite glowSprite;

        private static Sprite MakeGlowSprite()
        {
            if (glowSprite != null) return glowSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            glowSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return glowSprite;
        }

        private void Update()
        {
            if (picked) return;

            phase += Time.deltaTime;
            visual.localPosition = new Vector3(0f, Mathf.Sin(phase * 3f) * 0.08f, 0f);
            glow.color = new Color(1f, 0.85f, 0.35f, 0.4f + Mathf.Sin(phase * 4f) * 0.15f);

            if (target != null && Vector2.Distance(target.position, transform.position) <= radius)
            {
                picked = true;
                onPicked?.Invoke();
                Destroy(gameObject);
            }
        }
    }
}
