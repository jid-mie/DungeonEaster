using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DungeonEater.Tavern;
using DungeonEater.TranHuuHau.NPC;
using DungeonEater.TranHuuHau.Player;

namespace DungeonEater.TranHuuHau.UI
{
    /// <summary>
    /// Bản đồ nhỏ (Minimap) góc trên phải màn hình Làng:
    /// - Camera phụ nhìn từ trên xuống, render vào RenderTexture và hiển thị bằng RawImage.
    /// - Đánh dấu vị trí Người chơi (vàng), NPC (xanh lá), Tiệm Trưởng Làng (cam), cổng chuyển cảnh (xanh dương).
    /// - Bấm [M] để chuyển giữa bản đồ nhỏ và bản đồ lớn toàn làng.
    /// </summary>
    public class VillageMinimap : MonoBehaviour
    {
        private const float SmallSize = 300f;
        private const float BigSize = 780f;
        private const float SmallViewRadius = 11f;   // orthographicSize khi thu nhỏ
        private const float BigViewRadius = 30f;     // orthographicSize khi mở bản đồ lớn
        private const int TextureSize = 512;

        private static readonly Color PlayerColor = new Color32(0xff, 0xd2, 0x4a, 0xff);
        private static readonly Color NpcColor = new Color32(0x86, 0xe0, 0x5e, 0xff);
        private static readonly Color ShopColor = new Color32(0xff, 0x8c, 0x2e, 0xff);
        private static readonly Color PortalColor = new Color32(0x5a, 0xb8, 0xff, 0xff);

        private RectTransform frame;
        private CanvasGroup canvasGroup;
        private RectTransform mapArea;
        private RectTransform markerLayer;
        private Text titleLabel;
        private Camera mapCamera;
        private RenderTexture renderTexture;
        private Transform player;
        private bool isBig;
        private Vector2 villageCenter;
        private float villageViewRadius = BigViewRadius;

        private readonly List<KeyValuePair<Transform, RectTransform>> markers = new List<KeyValuePair<Transform, RectTransform>>();
        private RectTransform playerMarker;

        /// <summary>
        /// Tạo Minimap gắn vào HUD làng. Vị trí mặc định: góc trên phải, ngay dưới 2 nút Hành trang / Tiệm.
        /// </summary>
        public static VillageMinimap Create(RectTransform hudRoot)
        {
            var root = UIKit.Rect("VillageMinimap", hudRoot);
            var minimap = root.gameObject.AddComponent<VillageMinimap>();
            minimap.Build(root);
            return minimap;
        }

        private void Build(RectTransform root)
        {
            frame = root;
            canvasGroup = root.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = TavernSprites.Frame;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 0.75f;
            bg.color = UIKit.Wood;
            bg.raycastTarget = false;

            titleLabel = UIKit.Label(root, "Title", "BẢN ĐỒ  <size=15>[M] Phóng to</size>", 18, UIKit.Highlight, TextAnchor.MiddleCenter, FontStyle.Bold);
            titleLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            titleLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            titleLabel.rectTransform.sizeDelta = new Vector2(0f, 30f);

            var border = UIKit.Panel(root, "MapBorder", UIKit.WoodDark);
            border.raycastTarget = false;
            UIKit.Stretch(border.rectTransform, 8, 8, 8, 36);

            mapArea = UIKit.Rect("MapArea", border.transform);
            UIKit.Stretch(mapArea, 3, 3, 3, 3);
            mapArea.gameObject.AddComponent<RectMask2D>();

            renderTexture = new RenderTexture(TextureSize, TextureSize, 16) { name = "VillageMinimapRT", filterMode = FilterMode.Bilinear };
            var raw = UIKit.Rect("MapImage", mapArea).gameObject.AddComponent<RawImage>();
            raw.texture = renderTexture;
            raw.raycastTarget = false;
            UIKit.Stretch(raw.rectTransform, 0, 0, 0, 0);

            markerLayer = UIKit.Rect("Markers", mapArea);
            UIKit.Stretch(markerLayer, 0, 0, 0, 0);

            CreateCamera();
            ApplyLayout();
        }

        private void CreateCamera()
        {
            var camGo = new GameObject("VillageMinimapCamera");
            mapCamera = camGo.AddComponent<Camera>();
            mapCamera.orthographic = true;
            mapCamera.orthographicSize = SmallViewRadius;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = new Color32(0x1d, 0x2b, 0x3a, 0xff);
            mapCamera.targetTexture = renderTexture;
            mapCamera.nearClipPlane = 0.1f;
            mapCamera.farClipPlane = 100f;

            // Không vẽ bảng tên NPC (layer UI) lên bản đồ cho đỡ rối
            int mask = ~0;
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) mask &= ~(1 << uiLayer);
            mapCamera.cullingMask = mask;

            if (Camera.main != null) mapCamera.depth = Camera.main.depth - 1f;
        }

        private void Start()
        {
            FindPlayer();
            CollectMarkers();
        }

        private void FindPlayer()
        {
            var p = FindObjectOfType<VillagePlayerController>();
            if (p != null)
            {
                player = p.transform;
            }
            else
            {
                var tagged = GameObject.FindGameObjectWithTag("Player");
                if (tagged != null) player = tagged.transform;
            }
        }

        private void CollectMarkers()
        {
            foreach (var npc in FindObjectsOfType<VillageNPC>())
            {
                AddMarker(npc.transform, NpcColor, 12f, "NPC_" + npc.NpcName);
            }

            foreach (var elder in FindObjectsOfType<ElderHouseTrigger>())
            {
                AddMarker(elder.transform, ShopColor, 18f, "Shop");
            }

            foreach (var portal in FindObjectsOfType<DungeonEater.Session.ScenePortalTrigger>())
            {
                AddMarker(portal.transform, PortalColor, 18f, "Portal");
            }

            // Người chơi vẽ sau cùng để luôn nằm trên các điểm khác
            playerMarker = CreateDot("Player", PlayerColor, 16f);

            ComputeVillageBounds();
        }

        /// <summary>
        /// Tính khung bao toàn làng (dựa trên các nhà/cây/NPC đã có) để bản đồ lớn hiển thị trọn ngôi làng.
        /// </summary>
        private void ComputeVillageBounds()
        {
            bool hasBounds = false;
            Bounds b = new Bounds();
            foreach (var sr in FindObjectsOfType<SpriteRenderer>())
            {
                if (!sr.enabled || sr.sprite == null) continue;
                if (sr.bounds.size.x > 80f || sr.bounds.size.y > 80f) continue; // bỏ qua nền phủ quá lớn
                if (!hasBounds) { b = sr.bounds; hasBounds = true; }
                else b.Encapsulate(sr.bounds);
            }

            if (!hasBounds)
            {
                villageCenter = player != null ? (Vector2)player.position : Vector2.zero;
                villageViewRadius = BigViewRadius;
                return;
            }

            villageCenter = b.center;
            villageViewRadius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.y) + 1f, SmallViewRadius, 60f);
        }

        private void AddMarker(Transform target, Color color, float size, string name)
        {
            markers.Add(new KeyValuePair<Transform, RectTransform>(target, CreateDot(name, color, size)));
        }

        private RectTransform CreateDot(string name, Color color, float size)
        {
            // Viền tối + lõi màu để điểm đánh dấu nổi bật trên nền bản đồ
            var outline = UIKit.Box(markerLayer, "Marker_" + name, new Color(0f, 0f, 0f, 0.85f));
            outline.raycastTarget = false;
            var rt = outline.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);

            var core = UIKit.Box(rt, "Core", color);
            core.raycastTarget = false;
            UIKit.Stretch(core.rectTransform, 3, 3, 3, 3);
            return rt;
        }

        private void Update()
        {
            bool blocked = IsBlockingUIOpen() || (VillageInventoryUI.Instance != null && VillageInventoryUI.Instance.IsOpen);

            // Ẩn bản đồ khi đang mở Hòm đồ / Tiệm / Hội thoại để không đè lên các cửa sổ đó
            if (canvasGroup != null) canvasGroup.alpha = blocked ? 0f : 1f;
            if (mapCamera != null) mapCamera.enabled = !blocked;

            if (Input.GetKeyDown(KeyCode.M) && !blocked)
            {
                SetBig(!isBig);
            }
        }

        private static bool IsBlockingUIOpen()
        {
            return (VillageDialogueUI.Instance != null && VillageDialogueUI.Instance.IsOpen)
                   || (VillageShopUI.Instance != null && VillageShopUI.Instance.IsOpen)
                   || (Upgrade.UpgradeWorkshopUI.Instance != null && Upgrade.UpgradeWorkshopUI.Instance.IsOpen);
        }

        public void SetBig(bool big)
        {
            isBig = big;
            ApplyLayout();
        }

        private void ApplyLayout()
        {
            if (frame == null) return;

            if (isBig)
            {
                UIKit.Place(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(BigSize, BigSize + 28f));
                titleLabel.text = "BẢN ĐỒ LÀNG LONDO  <size=15>[M] Thu nhỏ</size>";
            }
            else
            {
                // Ngay dưới khung nút Hành trang / Tiệm (khung đó kết thúc ở y = -124)
                UIKit.Place(frame, new Vector2(1f, 1f), new Vector2(-24f, -136f), new Vector2(SmallSize, SmallSize + 28f));
                titleLabel.text = "BẢN ĐỒ  <size=15>[M] Phóng to</size>";
            }

            if (mapCamera != null)
            {
                mapCamera.orthographicSize = isBig ? villageViewRadius : SmallViewRadius;
            }
        }

        private void LateUpdate()
        {
            if (mapCamera == null) return;
            if (player == null) FindPlayer();

            // Bản đồ nhỏ đi theo người chơi, bản đồ lớn cố định ở giữa làng để thấy toàn cảnh
            if (isBig)
            {
                mapCamera.transform.position = new Vector3(villageCenter.x, villageCenter.y, -10f);
            }
            else if (player != null)
            {
                mapCamera.transform.position = new Vector3(player.position.x, player.position.y, -10f);
            }

            Vector2 areaSize = mapArea.rect.size;
            for (int i = 0; i < markers.Count; i++)
            {
                PlaceMarker(markers[i].Key, markers[i].Value, areaSize);
            }
            if (player != null && playerMarker != null)
            {
                PlaceMarker(player, playerMarker, areaSize);
            }
        }

        private void PlaceMarker(Transform target, RectTransform marker, Vector2 areaSize)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                marker.gameObject.SetActive(false);
                return;
            }

            Vector3 vp = mapCamera.WorldToViewportPoint(target.position);
            bool inside = vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
            marker.gameObject.SetActive(inside);
            if (inside)
            {
                marker.anchoredPosition = new Vector2((vp.x - 0.5f) * areaSize.x, (vp.y - 0.5f) * areaSize.y);
            }
        }

        private void OnDestroy()
        {
            if (mapCamera != null) Destroy(mapCamera.gameObject);
            if (renderTexture != null)
            {
                renderTexture.Release();
                Destroy(renderTexture);
            }
        }
    }
}
