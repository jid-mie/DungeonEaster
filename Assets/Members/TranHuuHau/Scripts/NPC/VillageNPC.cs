using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using DungeonEater.TranHuuHau.Data;
using DungeonEater.TranHuuHau.UI;

namespace DungeonEater.TranHuuHau.NPC
{
    /// <summary>
    /// Script đại diện cho 1 trong 10 NPC làng Londo.
    /// Xử lý:
    /// - Quét khoảng cách với nhân vật người chơi.
    /// - Hiển thị gợi ý phím [E] tương tác.
    /// - Kích hoạt giao diện hội thoại VillageDialogueUI khi bấm [E].
    /// - Quay mặt hướng về phía người chơi & hiệu ứng idle nhấp nhô nhẹ.
    /// - Đi lại ngẫu nhiên quanh vị trí nhà (dừng lại khi người chơi tới gần hoặc đang hội thoại).
    /// </summary>
    public class VillageNPC : MonoBehaviour
    {
        [Header("Thông tin NPC")]
        [SerializeField] private string npcName = "Dân làng";
        [SerializeField] private string roleTitle = "Cư dân làng Londo";
        [SerializeField] private Sprite portraitSprite;
        [SerializeField] [TextArea(2, 4)] private string[] dialogueLines;

        [Header("Tương tác")]
        [SerializeField] private float interactRange = 2.2f;

        public enum RouteLoopMode
        {
            Loop = 0,     // Đi tới điểm cuối rồi vòng về điểm đầu (1 -> 2 -> 3 -> 1)
            PingPong = 1  // Đi tới điểm cuối rồi quay ngược lại (1 -> 2 -> 3 -> 2 -> 1)
        }

        [Header("Đi lại quanh nhà")]
        [Tooltip("Bỏ tích để NPC đứng yên một chỗ (ví dụ Trưởng làng đứng trông tiệm)")]
        [SerializeField] private bool canWander = true;
        [Tooltip("Bán kính đi lại theo trục X / Y tính từ vị trí ban đầu (dùng khi tắt Follow Fixed Route)")]
        [SerializeField] private float wanderRadiusX = 2.2f;
        [SerializeField] private float wanderRadiusY = 0.6f;
        [SerializeField] private float walkSpeed = 1.1f;
        [SerializeField] private float idleTimeMin = 1.5f;
        [SerializeField] private float idleTimeMax = 4.5f;

        [Header("Lộ trình cố định (Waypoints)")]
        [Tooltip("Tích chọn để NPC đi theo đúng lộ trình Waypoints bên dưới thay vì đi ngẫu nhiên")]
        [SerializeField] private bool followFixedRoute = false;
        [Tooltip("Kéo các Empty GameObject đánh dấu điểm dừng theo thứ tự vào đây")]
        [SerializeField] private List<Transform> waypoints = new List<Transform>();
        [Tooltip("Loop: vòng lại điểm đầu | PingPong: đi ngược lại khi tới cuối")]
        [SerializeField] private RouteLoopMode routeLoopMode = RouteLoopMode.Loop;
        [Tooltip("Thời gian NPC đứng nghỉ tại mỗi điểm dừng (giây)")]
        [SerializeField] private float waypointWaitTime = 1.2f;

        [Header("Animation đi lại (procedural, không cần sprite sheet)")]
        [Tooltip("Độ dài 1 bước chân (đơn vị thế giới) — càng nhỏ bước càng dày")]
        [SerializeField] private float strideLength = 0.42f;
        [Tooltip("Độ nhún lên xuống mỗi bước (đơn vị thế giới)")]
        [SerializeField] private float stepHopHeight = 0.07f;
        [Tooltip("Góc nghiêng người qua lại khi bước (độ)")]
        [SerializeField] private float stepTiltAngle = 3.5f;
        [Tooltip("Gia tốc tăng/giảm tốc để bắt đầu và dừng lại mượt")]
        [SerializeField] private float acceleration = 4f;
        [Tooltip("Thời gian quay người sang hướng khác (giây)")]
        [SerializeField] private float turnDuration = 0.12f;

        [Header("Sprite sheet đi bộ (Resources/NPCWalk/NPC_<Key>_Walk_Sheet)")]
        [Tooltip("Tên nhân vật trong sheet, ví dụ Farmer, Villager... Để trống = tự đoán từ tên sprite đứng (Customer_<Key>_idle). Ghi 'none' để giữ hình đứng cũ")]
        [SerializeField] private string walkSheetKey = "";
        [Tooltip("Frame hàng đi ngang trong sheet đang nhìn sang TRÁI (lật hình khi đi sang phải)")]
        [SerializeField] private bool sideFramesFaceLeft = true;

        private Transform playerTransform;
        private SpriteRenderer spriteRenderer;
        private Vector3 initialScale;
        private float bobTimer = 0f;
        private bool isPlayerInRange = false;
        private TextMesh nameplate;
        private TextMesh nameplateShadow;

        private Rigidbody2D body;
        private Vector2 homePosition;
        private Vector2 wanderTarget;
        private bool isWalking;
        private float idleTimer;
        private int currentWaypointIndex = 0;
        private int waypointStepDir = 1;
        private Vector2 walkDirection;
        private ContactFilter2D obstacleFilter;
        private readonly RaycastHit2D[] castHits = new RaycastHit2D[4];

        // Rig hiển thị: VisualPivot đặt ở chân để nghiêng/nhún quanh bàn chân, Body chứa sprite
        private Transform visualPivot;
        private Vector3 visualPivotBase;
        private Transform shadow;
        private Vector3 shadowBaseScale;
        private float currentSpeed;
        private float walkBlend;
        private float stepPhase;
        private float facing = 1f;        // +1 nhìn phải (hướng gốc của sprite), -1 nhìn trái
        private float targetFacing = 1f;
        private Vector3 lastVisualPosition;
        private static Sprite shadowSprite;

        // Frame đi bộ thật (nếu có sheet): 0 = Down, 1 = Up, 2 = Side
        private const int DirDown = 0, DirUp = 1, DirSide = 2;
        private Sprite[][] walkFrames;
        private int currentDir = DirDown;
        private float walkFrameCursor;
        private bool HasWalkFrames => walkFrames != null;

        public string NpcName => npcName;
        public string RoleTitle => roleTitle;
        public Sprite Portrait => portraitSprite;
        public string[] DialogueLines => dialogueLines;
        public bool IsPlayerInRange => isPlayerInRange;
        public bool IsWalking => isWalking;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            initialScale = transform.localScale;
            bobTimer = Random.Range(0f, Mathf.PI * 2f);

            BuildVisualRig();

            // Đảm bảo hiển thị trên layer 'Entities' và đúng độ sâu Y-Sort để không bị chìm dưới map/sàn nhà
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingLayerName = "Entities";
                spriteRenderer.sortingOrder = 5000 + Mathf.RoundToInt(-transform.position.y * 100);
            }

            SetupWandering();
        }

        /// <summary>
        /// Tách sprite ra 1 object con để animate (nhún, nghiêng, quay người) mà không làm lệch
        /// collider và bảng tên. Pivot xoay đặt ở chân nên NPC nghiêng quanh bàn chân như đang bước.
        /// </summary>
        private void BuildVisualRig()
        {
            var rootRenderer = spriteRenderer;
            if (rootRenderer == null || rootRenderer.sprite == null) return;

            float feetY = rootRenderer.sprite.bounds.min.y;

            visualPivot = new GameObject("VisualPivot").transform;
            visualPivot.SetParent(transform, false);
            visualPivot.localPosition = new Vector3(0f, feetY, 0f);
            visualPivotBase = visualPivot.localPosition;

            var body = new GameObject("Body").transform;
            body.SetParent(visualPivot, false);
            body.localPosition = new Vector3(0f, -feetY, 0f);

            // Nếu có sprite sheet đi bộ: dùng frame thật (pivot các frame đặt ở chân nên Body nằm ngay tại VisualPivot)
            walkFrames = LoadWalkFrames(rootRenderer.sprite);
            if (HasWalkFrames)
            {
                body.localPosition = Vector3.zero;
                lastMoveSample = transform.position;
            }

            var bodyRenderer = body.gameObject.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = HasWalkFrames ? walkFrames[DirDown][0] : rootRenderer.sprite;
            bodyRenderer.color = rootRenderer.color;
            bodyRenderer.sharedMaterial = rootRenderer.sharedMaterial;
            bodyRenderer.sortingLayerID = rootRenderer.sortingLayerID;
            bodyRenderer.sortingOrder = rootRenderer.sortingOrder;
            bodyRenderer.flipX = false;
            facing = targetFacing = rootRenderer.flipX ? -1f : 1f;

            rootRenderer.enabled = false;
            spriteRenderer = bodyRenderer;

            // Bóng mờ dưới chân giúp NPC "bám đất" khi nhún
            shadow = new GameObject("Shadow").transform;
            shadow.SetParent(transform, false);
            shadow.localPosition = new Vector3(0f, feetY + 0.04f / Mathf.Max(0.01f, Mathf.Abs(initialScale.y)), 0f);
            float sx = Mathf.Max(0.01f, Mathf.Abs(initialScale.x));
            float sy = Mathf.Max(0.01f, Mathf.Abs(initialScale.y));
            shadowBaseScale = new Vector3(0.95f / sx, 0.62f / sy, 1f);
            shadow.localScale = shadowBaseScale;
            var shadowRenderer = shadow.gameObject.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = GetShadowSprite();
            shadowRenderer.color = new Color(0f, 0f, 0f, 0.28f);
            shadowRenderer.sortingLayerID = rootRenderer.sortingLayerID;
            shadowRenderer.sortingOrder = rootRenderer.sortingOrder - 1;

            lastVisualPosition = transform.position;
        }

        /// <summary>
        /// Nạp các frame đi bộ từ Resources/NPCWalk/NPC_{key}_Walk_Sheet (tên frame NPC_{key}_Walk_{Down|Up|Side}_{i}).
        /// Không có sheet thì trả về null và NPC dùng animation procedural như cũ.
        /// </summary>
        private Sprite[][] LoadWalkFrames(Sprite idleSprite)
        {
            string key = walkSheetKey;
            if (string.Equals(key, "none", System.StringComparison.OrdinalIgnoreCase)) return null;
            if (string.IsNullOrEmpty(key) && idleSprite != null)
            {
                // Customer_Farmer_idle -> Farmer
                var m = Regex.Match(idleSprite.name, @"^Customer_(\w+?)_idle");
                if (m.Success) key = m.Groups[1].Value;
            }
            if (string.IsNullOrEmpty(key)) return null;

            var all = Resources.LoadAll<Sprite>("NPCWalk/NPC_" + key + "_Walk_Sheet");
            if (all == null || all.Length == 0) return null;

            string[] dirNames = { "Down", "Up", "Side" };
            var result = new Sprite[3][];
            for (int d = 0; d < 3; d++)
            {
                var list = new System.Collections.Generic.List<Sprite>();
                for (int i = 0; ; i++)
                {
                    Sprite found = null;
                    string name = "NPC_" + key + "_Walk_" + dirNames[d] + "_" + i;
                    foreach (var sp in all) if (sp.name == name) { found = sp; break; }
                    if (found == null) break;
                    list.Add(found);
                }
                if (list.Count == 0) return null;
                result[d] = list.ToArray();
            }
            return result;
        }

        private static Sprite GetShadowSprite()
        {
            if (shadowSprite != null) return shadowSprite;

            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f;
                    float dy = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01(1f - Mathf.SmoothStep(0.55f, 1f, d)) * 255f);
                    pixels[y * w + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            shadowSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
            shadowSprite.name = "VillageNPC_Shadow";
            return shadowSprite;
        }

        private void SetupWandering()
        {
            homePosition = transform.position;
            idleTimer = Random.Range(0.5f, idleTimeMax);

            if (!canWander) return;

            // Rigidbody2D Kinematic: NPC tự di chuyển bằng MovePosition, vẫn chặn được người chơi
            body = GetComponent<Rigidbody2D>();
            if (body == null) body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.freezeRotation = true;

            obstacleFilter = new ContactFilter2D();
            obstacleFilter.NoFilter();
            obstacleFilter.useTriggers = false;
        }

        private void Start()
        {
            FindPlayer();
            SetupNameplate();
        }

        private void SetupNameplate()
        {
            var npGo = transform.Find("Nameplate");
            if (npGo == null)
            {
                var go = new GameObject("Nameplate");
                go.transform.SetParent(transform, false);
                nameplate = go.AddComponent<TextMesh>();

                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sortingLayerName = "Entities";
                    mr.sortingOrder = 6500;
                }
            }
            else
            {
                nameplate = npGo.GetComponent<TextMesh>();
            }

            if (nameplate != null)
            {
                // Font size lớn + characterSize nhỏ để chữ to hơn mà vẫn nét (không bị nhoè khi phóng to)
                nameplate.characterSize = 0.04f;
                nameplate.fontSize = 48;
                nameplate.alignment = TextAlignment.Center;
                nameplate.anchor = TextAnchor.LowerCenter;
                nameplate.color = Color.white;

                // Bù tỷ lệ scale để chữ TextMesh không bị méo theo tỷ lệ scale của NPC
                float invX = transform.localScale.x != 0 ? 1f / Mathf.Abs(transform.localScale.x) : 1f;
                float invY = transform.localScale.y != 0 ? 1f / Mathf.Abs(transform.localScale.y) : 1f;
                nameplate.transform.localScale = new Vector3(invX, invY, 1f);

                // Căn chiều cao bảng tên nằm ngay trên đầu của NPC
                float headY = 1.9f;
                if (spriteRenderer != null && spriteRenderer.sprite != null)
                {
                    // Mép trên của sprite tính trong không gian local của NPC (đúng cả khi Body đã tách ra VisualPivot)
                    Vector3 bodyOffset = transform.InverseTransformPoint(spriteRenderer.transform.position);
                    // Ô frame đi bộ đã có sẵn khoảng trống trên đầu nên cộng ít hơn
                    headY = bodyOffset.y + spriteRenderer.sprite.bounds.max.y + (HasWalkFrames ? 0.05f : 0.35f);
                }
                nameplate.transform.localPosition = new Vector3(0f, headY, 0f);

                SetupNameplateShadow();
            }

            // Đưa bảng tên sang layer UI để camera Minimap không vẽ chữ lên bản đồ
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0 && nameplate != null)
            {
                nameplate.gameObject.layer = uiLayer;
                if (nameplateShadow != null) nameplateShadow.gameObject.layer = uiLayer;
            }

            UpdateNameplateVisual();
        }

        private void UpdateNameplateVisual()
        {
            if (nameplate == null) return;

            if (isPlayerInRange)
            {
                nameplate.text = $"<b>{npcName}</b>\n<color=#86efac><b>[E] Trò chuyện</b></color>";
            }
            else
            {
                nameplate.text = $"<b>{npcName}</b>\n<color=#fef08a><size=38>{roleTitle}</size></color>";
            }

            if (nameplateShadow != null)
            {
                // Bóng chữ dùng cùng nội dung nhưng bỏ tag màu để luôn là màu đen
                nameplateShadow.text = Regex.Replace(nameplate.text, @"</?color[^>]*>", string.Empty);
            }
        }

        /// <summary>
        /// Tạo bóng chữ màu đen phía sau bảng tên để đọc được trên nền cây/cỏ sáng.
        /// </summary>
        private void SetupNameplateShadow()
        {
            if (nameplateShadow != null) return;

            var shadowGo = new GameObject("NameplateShadow");
            shadowGo.transform.SetParent(nameplate.transform, false);
            shadowGo.transform.localPosition = new Vector3(0.035f, -0.035f, 0.01f);
            nameplateShadow = shadowGo.AddComponent<TextMesh>();
            nameplateShadow.font = nameplate.font;
            nameplateShadow.characterSize = nameplate.characterSize;
            nameplateShadow.fontSize = nameplate.fontSize;
            nameplateShadow.alignment = nameplate.alignment;
            nameplateShadow.anchor = nameplate.anchor;
            nameplateShadow.color = new Color(0f, 0f, 0f, 0.85f);

            var srcMr = nameplate.GetComponent<MeshRenderer>();
            var mr = shadowGo.GetComponent<MeshRenderer>();
            if (srcMr != null && mr != null)
            {
                if (srcMr.sharedMaterial != null) mr.sharedMaterial = srcMr.sharedMaterial;
                mr.sortingLayerID = srcMr.sortingLayerID;
                mr.sortingOrder = srcMr.sortingOrder - 1;
            }
        }

        private void FindPlayer()
        {
            var pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null)
            {
                playerTransform = pObj.transform;
            }
            else
            {
                var p = FindObjectOfType<Player.VillagePlayerController>();
                if (p != null) playerTransform = p.transform;
            }
        }

        private void Update()
        {
            if (playerTransform == null)
            {
                FindPlayer();
                return;
            }

            float dist = Vector2.Distance(transform.position, playerTransform.position);
            bool inRange = dist <= interactRange;

            if (inRange != isPlayerInRange)
            {
                isPlayerInRange = inRange;
                UpdateNameplateVisual();
            }

            if (isPlayerInRange && !isWalking)
            {
                // Quay mặt về phía người chơi
                if (visualPivot != null)
                {
                    targetFacing = playerTransform.position.x < transform.position.x ? -1f : 1f;
                    if (HasWalkFrames)
                    {
                        currentDir = DirectionFrom(playerTransform.position - transform.position);
                    }
                }
                else if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = playerTransform.position.x < transform.position.x;
                }

                // Tương tác khi bấm E (chỉ khi không có UI nào đang mở)
                if (Input.GetKeyDown(KeyCode.E))
                {
                    if (VillageDialogueUI.Instance != null && !VillageDialogueUI.Instance.IsOpen
                        && (VillageShopUI.Instance == null || !VillageShopUI.Instance.IsOpen)
                        && (Upgrade.UpgradeWorkshopUI.Instance == null || !Upgrade.UpgradeWorkshopUI.Instance.IsOpen))
                    {
                        Interact();
                    }
                }
            }

            AnimateVisual();
        }

        /// <summary>
        /// Animation đi lại bằng code: nhún theo từng bước (nhịp tính theo quãng đường thật nên không bị "trượt"),
        /// nghiêng người qua lại, co giãn nhẹ, chuyển mượt giữa đứng và đi, quay người có chuyển tiếp.
        /// </summary>
        private void AnimateVisual()
        {
            float dt = Time.deltaTime;

            if (visualPivot == null)
            {
                // Fallback khi không tạo được rig: nhấp nhô thở như cũ
                bobTimer += dt * 2.5f;
                transform.localScale = new Vector3(initialScale.x, initialScale.y + Mathf.Sin(bobTimer) * 0.03f, initialScale.z);
                return;
            }

            Vector3 pos = transform.position;
            float moved = Vector2.Distance(pos, lastVisualPosition);
            lastVisualPosition = pos;

            bool moving = moved > 0.0005f;
            walkBlend = Mathf.MoveTowards(walkBlend, moving ? 1f : 0f, dt * 6f);

            // Nhịp bước theo quãng đường: mỗi strideLength là 1 bước (nửa chu kỳ sin)
            if (moving) stepPhase += moved / Mathf.Max(0.05f, strideLength) * Mathf.PI;
            else if (walkBlend <= 0f) stepPhase = 0f;

            float step = Mathf.Sin(stepPhase);
            float stepAbs = Mathf.Abs(step);

            // Thở nhẹ khi đứng yên
            bobTimer += dt * 2.2f;
            float breath = Mathf.Sin(bobTimer) * 0.012f;

            float sy = Mathf.Max(0.01f, Mathf.Abs(initialScale.y));

            if (HasWalkFrames)
            {
                AnimateWalkFrames(moved);
            }

            // Khi đã có frame chân bước thật thì chỉ giữ nhún rất nhẹ, bỏ nghiêng người
            float hopScale = HasWalkFrames ? 0.3f : 1f;
            float tiltScale = HasWalkFrames ? 0f : 1f;
            float hop = stepAbs * stepHopHeight * hopScale * walkBlend / sy;
            float stretch = (stepAbs - 0.5f) * 0.06f * hopScale * walkBlend + breath * (1f - walkBlend);
            float scaleY = 1f + stretch;
            float scaleX = 1f - stretch * 0.6f;

            // Quay người: scale X đi qua 0 trong turnDuration giây thay vì lật ngay lập tức
            facing = Mathf.MoveTowards(facing, targetFacing, dt * 2f / Mathf.Max(0.01f, turnDuration));
            float facingScale = Mathf.Abs(facing) < 0.15f ? 0.15f * Mathf.Sign(facing == 0f ? targetFacing : facing) : facing;
            if (HasWalkFrames)
            {
                // Hướng đã nằm trong frame (Down/Up/Side + lật hình), không cần lật bằng scale
                facingScale = 1f;
                facing = targetFacing;
            }

            visualPivot.localPosition = visualPivotBase + new Vector3(0f, hop, 0f);
            visualPivot.localRotation = Quaternion.Euler(0f, 0f, -step * stepTiltAngle * tiltScale * walkBlend * Mathf.Sign(facingScale));
            visualPivot.localScale = new Vector3(facingScale * scaleX, scaleY, 1f);

            if (shadow != null)
            {
                // Bóng thu nhỏ khi nhún lên cao
                float shrink = 1f - stepAbs * 0.18f * walkBlend;
                shadow.localScale = new Vector3(shadowBaseScale.x * shrink, shadowBaseScale.y * shrink, 1f);
            }
        }

        /// <summary>
        /// Chọn hàng frame theo hướng di chuyển và đổi frame theo quãng đường đi được
        /// (7 frame = 1 chu kỳ 2 bước), nên tốc độ chân luôn khớp tốc độ di chuyển.
        /// </summary>
        private void AnimateWalkFrames(float moved)
        {
            Vector3 pos = transform.position;
            bool moving = moved > 0.0005f;

            if (moving)
            {
                Vector2 delta = pos - (Vector3)lastMoveSample;
                if (delta.sqrMagnitude > 0.000001f) currentDir = DirectionFrom(delta);
                var frames = walkFrames[currentDir];
                walkFrameCursor += moved / Mathf.Max(0.05f, strideLength * 2f) * frames.Length;
                walkFrameCursor %= frames.Length;
            }
            else
            {
                walkFrameCursor = 0f;   // đứng yên: về frame 0 (tư thế đứng)
            }
            lastMoveSample = pos;

            var row = walkFrames[currentDir];
            spriteRenderer.sprite = row[Mathf.Clamp((int)walkFrameCursor, 0, row.Length - 1)];
            spriteRenderer.flipX = currentDir == DirSide && ((targetFacing > 0f) == sideFramesFaceLeft);
        }

        private Vector2 lastMoveSample;

        private static int DirectionFrom(Vector2 v)
        {
            // Ưu tiên đi ngang (làng chủ yếu đi dọc đường ngang), chỉ dùng Up/Down khi đi dọc rõ rệt
            if (Mathf.Abs(v.x) >= Mathf.Abs(v.y) * 0.8f) return DirSide;
            return v.y > 0f ? DirUp : DirDown;
        }

        private void FixedUpdate()
        {
            if (!canWander || body == null) return;

            // Đứng lại khi người chơi tới gần hoặc khi đang mở hội thoại / cửa hàng
            bool uiOpen = (VillageDialogueUI.Instance != null && VillageDialogueUI.Instance.IsOpen)
                          || (VillageShopUI.Instance != null && VillageShopUI.Instance.IsOpen);
            if (isPlayerInRange || uiOpen)
            {
                isWalking = false;
                currentSpeed = 0f;
                return;
            }

            if (!isWalking)
            {
                idleTimer -= Time.fixedDeltaTime;
                if (idleTimer <= 0f) PickWanderTarget();
                return;
            }

            Vector2 pos = body.position;
            Vector2 toTarget = wanderTarget - pos;
            float dist = toTarget.magnitude;
            if (dist < 0.05f)
            {
                StopWalking(idleTimeMin, idleTimeMax);
                return;
            }

            walkDirection = toTarget / dist;

            // Tăng tốc khi bắt đầu đi, giảm tốc dần khi sắp tới đích
            float desiredSpeed = Mathf.Min(walkSpeed, dist * 2.5f + 0.15f);
            currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed, acceleration * Time.fixedDeltaTime);
            float step = Mathf.Min(currentSpeed * Time.fixedDeltaTime, dist);

            // Kiểm tra vật cản phía trước (nhà, cây, hàng rào, người chơi...) để không đi xuyên qua
            if (body.Cast(walkDirection, obstacleFilter, castHits, step + 0.03f) > 0)
            {
                currentSpeed = 0f;
                if (followFixedRoute)
                {
                    // Khi đi theo lộ trình cố định mà bị kẹt ngắn, đứng chờ 0.5s rồi đi tiếp tới đúng điểm đang nhắm
                    isWalking = false;
                    idleTimer = 0.5f;
                }
                else
                {
                    StopWalking(0.4f, 1.2f);
                }
                return;
            }

            body.MovePosition(pos + walkDirection * step);

            if (Mathf.Abs(walkDirection.x) > 0.05f)
            {
                if (visualPivot != null) targetFacing = walkDirection.x < 0f ? -1f : 1f;
                else if (spriteRenderer != null) spriteRenderer.flipX = walkDirection.x < 0f;
            }
        }

        private void LateUpdate()
        {
            // NPC di chuyển nên cần cập nhật lại độ sâu Y-Sort liên tục
            if ((canWander || followFixedRoute) && spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 5000 + Mathf.RoundToInt(-transform.position.y * 100);
                if (shadow != null)
                {
                    var shadowRenderer = shadow.GetComponent<SpriteRenderer>();
                    if (shadowRenderer != null) shadowRenderer.sortingOrder = spriteRenderer.sortingOrder - 1;
                }
            }
        }

        private void PickWanderTarget()
        {
            if (followFixedRoute && HasValidWaypoints())
            {
                AdvanceAndPickWaypoint();
                return;
            }

            Vector2 offset = Random.insideUnitCircle;
            wanderTarget = homePosition + new Vector2(offset.x * wanderRadiusX, offset.y * wanderRadiusY);
            isWalking = true;
            currentSpeed = 0f;
        }

        private bool HasValidWaypoints()
        {
            if (waypoints == null || waypoints.Count == 0) return false;
            for (int i = 0; i < waypoints.Count; i++)
            {
                if (waypoints[i] != null) return true;
            }
            return false;
        }

        private void AdvanceAndPickWaypoint()
        {
            int count = waypoints.Count;
            if (count == 0) return;

            currentWaypointIndex = Mathf.Clamp(currentWaypointIndex, 0, count - 1);

            // Nếu đã đứng ngay tại điểm hiện tại -> chuyển sang điểm kế tiếp
            Transform cur = waypoints[currentWaypointIndex];
            if (cur == null || Vector2.Distance(body != null ? body.position : (Vector2)transform.position, cur.position) <= 0.12f)
            {
                for (int step = 0; step < count; step++)
                {
                    if (routeLoopMode == RouteLoopMode.Loop)
                    {
                        currentWaypointIndex = (currentWaypointIndex + 1) % count;
                    }
                    else
                    {
                        if (count > 1)
                        {
                            currentWaypointIndex += waypointStepDir;
                            if (currentWaypointIndex >= count)
                            {
                                currentWaypointIndex = count - 2;
                                waypointStepDir = -1;
                            }
                            else if (currentWaypointIndex < 0)
                            {
                                currentWaypointIndex = 1;
                                waypointStepDir = 1;
                            }
                        }
                    }

                    if (waypoints[currentWaypointIndex] != null) break;
                }
            }

            Transform targetWp = waypoints[currentWaypointIndex];
            if (targetWp == null) return;

            wanderTarget = targetWp.position;
            isWalking = true;
            currentSpeed = 0f;
        }

        private void StopWalking(float minIdle, float maxIdle)
        {
            isWalking = false;
            idleTimer = followFixedRoute ? Mathf.Max(0f, waypointWaitTime) : Random.Range(minIdle, maxIdle);
        }

        public void Setup(string name, string role, string[] lines, Sprite portrait = null)
        {
            npcName = name;
            roleTitle = role;
            dialogueLines = lines;
            if (portrait != null) portraitSprite = portrait;
        }

        /// <summary>Cho phép cutscene (PrologueDirector) thay lời thoại mặc định. Trả về true nếu đã xử lý.</summary>
        public static System.Func<VillageNPC, bool> InteractOverride;

        public void Interact()
        {
            if (InteractOverride != null && InteractOverride(this)) return;

            if (dialogueLines == null || dialogueLines.Length == 0) return;

            if (VillageDialogueUI.Instance != null)
            {
                VillageDialogueUI.Instance.StartDialogue(npcName, roleTitle, portraitSprite, dialogueLines);
            }
            else
            {
                Debug.Log($"[VillageNPC] {npcName}: {dialogueLines[0]}");
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, interactRange);

            if (followFixedRoute && waypoints != null && waypoints.Count > 0)
            {
                Gizmos.color = new Color(0.25f, 1f, 0.45f, 0.9f);
                Transform firstValid = null;
                Transform prevValid = null;

                for (int i = 0; i < waypoints.Count; i++)
                {
                    var wp = waypoints[i];
                    if (wp == null) continue;
                    Gizmos.DrawWireSphere(wp.position, 0.22f);

                    if (firstValid == null) firstValid = wp;
                    if (prevValid != null) Gizmos.DrawLine(prevValid.position, wp.position);
                    prevValid = wp;
                }

                if (routeLoopMode == RouteLoopMode.Loop && firstValid != null && prevValid != null && firstValid != prevValid)
                {
                    Gizmos.DrawLine(prevValid.position, firstValid.position);
                }
            }
            else if (canWander)
            {
                Vector3 home = Application.isPlaying ? (Vector3)homePosition : transform.position;
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(home, new Vector3(wanderRadiusX * 2f, wanderRadiusY * 2f, 0f));
            }
        }
    }
}
