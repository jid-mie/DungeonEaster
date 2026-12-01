using System;
using UnityEngine;

namespace NguyenVanHai.Common
{
    /// <summary>
    /// Camera 2D đi theo Player mượt mà và kẹp tọa độ tâm Camera trong (minX, maxX, minY, maxY).
    /// Phân tách rõ ràng 3 chế độ:
    /// - None           : Không giới hạn.
    /// - SingleMap      : 1 bản đồ (Village / Restaurant).
    /// - Dungeon5Floors : Tách riêng rõ ràng 5 tầng Dungeon (Tầng 1 -> Tầng 5), mỗi tầng 1 bộ (minX, maxX, minY, maxY) độc lập.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(100)]
    public class CameraBoundsFollow2D : MonoBehaviour
    {
        public enum BoundsMode
        {
            None = 0,
            SingleMap = 1,
            Dungeon5Floors = 2
        }

        [Serializable]
        public struct AxisLimits
        {
            [Tooltip("Bật/tắt giới hạn của khu vực này")]
            public bool enabled;
            public float minX;
            public float maxX;
            public float minY;
            public float maxY;

            public Vector2 Clamp(Vector2 pos)
            {
                float loX = Mathf.Min(minX, maxX);
                float hiX = Mathf.Max(minX, maxX);
                float loY = Mathf.Min(minY, maxY);
                float hiY = Mathf.Max(minY, maxY);
                return new Vector2(Mathf.Clamp(pos.x, loX, hiX), Mathf.Clamp(pos.y, loY, hiY));
            }

            public bool Contains(Vector2 pos, float padX, float padY)
            {
                float loX = Mathf.Min(minX, maxX) - padX;
                float hiX = Mathf.Max(minX, maxX) + padX;
                float loY = Mathf.Min(minY, maxY) - padY;
                float hiY = Mathf.Max(minY, maxY) + padY;
                return pos.x >= loX && pos.x <= hiX && pos.y >= loY && pos.y <= hiY;
            }

            public float SqrDistanceTo(Vector2 pos)
            {
                Vector2 closest = Clamp(pos);
                return (pos - closest).sqrMagnitude;
            }
        }

        [Header("1. Mục tiêu & Chuyển động")]
        [Tooltip("Kéo Player (HunterPlayer / ChiefPlayer) vào đây. Để trống sẽ tự tìm Player trong scene.")]
        [SerializeField] private Transform target;
        [Tooltip("Độ mượt khi bám theo (0 = bám cứng tức thì, 0.12 = mượt tự nhiên)")]
        [SerializeField] private float smoothTime = 0.12f;
        [Tooltip("Ép màu nền ngoài map của Camera luôn là màu Đen (#000000)")]
        [SerializeField] private bool forceBlackBackground = true;

        [Header("2. Chế độ giới hạn Camera")]
        [Tooltip("SingleMap = Village / Restaurant | Dungeon5Floors = Dungeon 5 tầng | None = Tự do")]
        [SerializeField] private BoundsMode boundsMode = BoundsMode.SingleMap;

        [Header("3A. Giới hạn 1 Map (Village / Restaurant)")]
        [SerializeField] private AxisLimits singleMap = new AxisLimits { enabled = true, minX = -10f, maxX = 10f, minY = -10f, maxY = 10f };

        [Header("3B. Giới hạn riêng từng tầng Dungeon (1 -> 5)")]
        [Tooltip("Tầng mặc định khi mới vào Dungeon (mặc định = 1). Chỉ kích hoạt đúng min/max của tầng đang đứng; khi qua BossFloorExitPortal sang tầng mới sẽ tự bật tầng mới.")]
        [Range(1, 5)]
        [SerializeField] private int startingFloor = 1;
        [Tooltip("Tắt (Khuyến nghị): chỉ bật giới hạn của đúng tầng hiện tại (chuyển tầng qua cổng BossFloorExitPortal). Bật: tự đoán tầng theo tọa độ Player.")]
        [SerializeField] private bool autoSwitchFloorByPosition = false;
        [SerializeField] private AxisLimits floor1 = new AxisLimits { enabled = true };
        [SerializeField] private AxisLimits floor2 = new AxisLimits { enabled = true };
        [SerializeField] private AxisLimits floor3 = new AxisLimits { enabled = true };
        [SerializeField] private AxisLimits floor4 = new AxisLimits { enabled = true };
        [SerializeField] private AxisLimits floor5 = new AxisLimits { enabled = true };

        private static readonly Color[] FloorColors =
        {
            new Color(0.20f, 1.00f, 0.45f, 0.90f), // Tầng 1: Xanh lá
            new Color(0.25f, 0.80f, 1.00f, 0.90f), // Tầng 2: Xanh dương
            new Color(1.00f, 0.55f, 0.20f, 0.90f), // Tầng 3: Cam
            new Color(0.95f, 0.35f, 0.85f, 0.90f), // Tầng 4: Tím hồng
            new Color(1.00f, 0.30f, 0.30f, 0.90f), // Tầng 5: Đỏ
        };

        private Camera cam;
        private Vector3 velocity = Vector3.zero;
        private bool hasSnappedInitial = false;
        private int currentFloor = 1;

        public int CurrentFloor => currentFloor;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            currentFloor = Mathf.Clamp(startingFloor, 1, 5);
            if (forceBlackBackground && cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }
        }

        private void Start()
        {
            FindTargetIfNeeded();
            SnapToTargetImmediate();
        }

        private void LateUpdate()
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                FindTargetIfNeeded();
                if (target == null) return;
            }

            Vector3 desired = new Vector3(target.position.x, target.position.y, transform.position.z);
            desired = ClampPosition(desired);

            // Nếu Player vừa dịch chuyển xa đột ngột (qua cổng tầng / teleport) -> snap camera ngay
            if (!hasSnappedInitial || Vector2.Distance(transform.position, desired) > 12f)
            {
                transform.position = desired;
                velocity = Vector3.zero;
                hasSnappedInitial = true;
                return;
            }

            if (smoothTime <= 0.001f)
            {
                transform.position = desired;
            }
            else
            {
                Vector3 smoothed = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
                transform.position = ClampPosition(new Vector3(smoothed.x, smoothed.y, transform.position.z));
            }
        }

        public void SnapToTargetImmediate()
        {
            if (target == null) return;
            Vector3 desired = ClampPosition(new Vector3(target.position.x, target.position.y, transform.position.z));
            transform.position = desired;
            velocity = Vector3.zero;
            hasSnappedInitial = true;
        }

        /// <summary>
        /// Chuyển Camera sang kích hoạt giới hạn (minX, maxX, minY, maxY) của đúng tầng vừa bước vào (1..5).
        /// Được BossFloorExitPortal tự động gọi khi Player qua cổng sang tầng tiếp theo.
        /// </summary>
        public void SetActiveFloor(int floorNumber)
        {
            currentFloor = Mathf.Clamp(floorNumber, 1, 5);
            SnapToTargetImmediate();
        }

        public void SetSingleMapLimits(float minX, float maxX, float minY, float maxY)
        {
            boundsMode = BoundsMode.SingleMap;
            singleMap = new AxisLimits { enabled = true, minX = minX, maxX = maxX, minY = minY, maxY = maxY };
        }

        private Vector3 ClampPosition(Vector3 pos)
        {
            if (boundsMode == BoundsMode.None) return pos;

            if (!TryGetActiveLimits(out AxisLimits active))
                return pos;

            Vector2 clamped = active.Clamp(new Vector2(pos.x, pos.y));
            return new Vector3(clamped.x, clamped.y, pos.z);
        }

        private bool TryGetActiveLimits(out AxisLimits active)
        {
            if (boundsMode == BoundsMode.SingleMap)
            {
                if (!singleMap.enabled) { active = default; return false; }
                active = singleMap;
                return true;
            }

            if (boundsMode == BoundsMode.Dungeon5Floors)
            {
                // Mặc định: CHỈ kích hoạt giới hạn của đúng tầng đang đứng (currentFloor)
                if (!autoSwitchFloorByPosition)
                {
                    AxisLimits fl = GetFloor(currentFloor);
                    if (!fl.enabled) { active = default; return false; }
                    active = fl;
                    return true;
                }

                // Tùy chọn tự đoán tầng theo tọa độ Player (chỉ chạy khi bật autoSwitchFloorByPosition)
                Vector2 refPos = target != null ? (Vector2)target.position : (Vector2)transform.position;
                float halfH = (cam != null && cam.orthographic) ? cam.orthographicSize : 5f;
                float halfW = (cam != null && cam.orthographic) ? halfH * cam.aspect : 8f;

                int bestFloor = 0;
                float bestDist = float.MaxValue;

                for (int f = 1; f <= 5; f++)
                {
                    AxisLimits fl = GetFloor(f);
                    if (!fl.enabled || !fl.Contains(refPos, halfW, halfH)) continue;

                    float d = fl.SqrDistanceTo(refPos);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestFloor = f;
                    }
                }

                if (bestFloor == 0)
                {
                    for (int f = 1; f <= 5; f++)
                    {
                        AxisLimits fl = GetFloor(f);
                        if (!fl.enabled) continue;

                        float d = fl.SqrDistanceTo(refPos);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            bestFloor = f;
                        }
                    }
                }

                if (bestFloor > 0)
                {
                    currentFloor = bestFloor;
                    active = GetFloor(bestFloor);
                    return true;
                }
            }

            active = default;
            return false;
        }

        private AxisLimits GetFloor(int floorNumber)
        {
            switch (floorNumber)
            {
                case 1: return floor1;
                case 2: return floor2;
                case 3: return floor3;
                case 4: return floor4;
                case 5: return floor5;
                default: return default;
            }
        }

        private void FindTargetIfNeeded()
        {
            if (target != null && target.gameObject.activeInHierarchy) return;

            var hunter = FindObjectOfType<HunterPlayer>();
            if (hunter != null) { target = hunter.transform; return; }

            var chief = FindObjectOfType<ChiefPlayer>();
            if (chief != null) { target = chief.transform; return; }

            var tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null) target = tagged.transform;
        }

        private void OnDrawGizmosSelected()
        {
            if (boundsMode == BoundsMode.None) return;

            var c = GetComponent<Camera>();
            float halfH = (c != null && c.orthographic) ? c.orthographicSize : 0f;
            float halfW = (c != null && c.orthographic) ? halfH * c.aspect : 0f;

            if (boundsMode == BoundsMode.SingleMap && singleMap.enabled)
            {
                DrawLimitGizmo(singleMap, halfW, halfH, FloorColors[0]);
            }
            else if (boundsMode == BoundsMode.Dungeon5Floors)
            {
                for (int f = 1; f <= 5; f++)
                {
                    AxisLimits fl = GetFloor(f);
                    if (!fl.enabled) continue;
                    DrawLimitGizmo(fl, halfW, halfH, FloorColors[f - 1]);
                }
            }
        }

        private void DrawLimitGizmo(AxisLimits lim, float halfW, float halfH, Color viewColor)
        {
            float loX = Mathf.Min(lim.minX, lim.maxX);
            float hiX = Mathf.Max(lim.minX, lim.maxX);
            float loY = Mathf.Min(lim.minY, lim.maxY);
            float hiY = Mathf.Max(lim.minY, lim.maxY);

            Vector3 center = new Vector3((loX + hiX) * 0.5f, (loY + hiY) * 0.5f, 0f);
            Vector3 camRangeSize = new Vector3(Mathf.Max(0.1f, hiX - loX), Mathf.Max(0.1f, hiY - loY), 0.1f);

            // Khung VÀNG = vùng tọa độ tâm Camera (minX..maxX, minY..maxY)
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.95f);
            Gizmos.DrawWireCube(center, camRangeSize);

            // Khung MÀU RIÊNG = vùng hình ảnh thực tế Camera soi tới tối đa ở 4 mép
            if (halfW > 0f && halfH > 0f)
            {
                Vector3 viewSize = new Vector3((hiX - loX) + halfW * 2f, (hiY - loY) + halfH * 2f, 0.1f);
                Gizmos.color = viewColor;
                Gizmos.DrawWireCube(center, viewSize);
            }
        }
    }
}
