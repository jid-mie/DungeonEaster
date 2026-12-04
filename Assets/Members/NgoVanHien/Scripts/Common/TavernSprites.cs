using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// Sprite sinh bằng code (ô vuông trắng, khung bo góc 9-slice kiểu pixel) để UI/bubble không phụ thuộc asset.
    /// Màu thật được tô qua Image.color / SpriteRenderer.color.
    /// Được dùng chung bởi UIKit, HudStatusPanel, OrderBubble (bong bóng gọi món), FloatingText và cả minimap Làng (VillageMinimap).
    /// Mỗi sprite/font được tạo lười (lazy) ở lần truy cập đầu tiên rồi cache trong biến static,
    /// nên cả game chỉ có đúng 1 texture cho mỗi loại, không tạo lại mỗi khi vẽ UI.
    /// </summary>
    // Hỏi đáp: Vì sao không dùng ảnh PNG có sẵn? → để scene quán chạy được ngay cả khi thiếu asset art, và 1 sprite trắng tô màu được thành mọi màu nền/nút.
    public static class TavernSprites
    {
        // Cache static: null = chưa tạo; tạo 1 lần ở getter tương ứng
        private static Sprite white;
        private static Sprite frame;
        private static Font font;

        /// <summary>Sprite trắng 4x4 đặc, dùng làm nền/ô màu; màu thực tế đặt bằng Image.color.</summary>
        public static Sprite White
        {
            get
            {
                // Kiểm tra null thay vì cờ bool: nếu texture bị Unity hủy (đổi scene/reload) thì tự tạo lại
                if (white == null)
                {
                    // FilterMode.Point để giữ nét pixel art, không bị nhòe khi phóng to
                    var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Tavern_White" };
                    var pixels = new Color32[16];
                    for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                    tex.SetPixels32(pixels);
                    tex.Apply();
                    // pixelsPerUnit = 4 → sprite 4x4 px đúng bằng 1 unit trong world
                    white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                    white.name = "Tavern_White";
                }
                return white;
            }
        }

        /// <summary>Khung 12x12: viền tối 1px, gờ sáng 1px, nền trắng; góc vát 1px. Border 9-slice = 3px.</summary>
        public static Sprite Frame
        {
            get
            {
                if (frame == null)
                {
                    const int size = 12;
                    var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        // Clamp để mép khung không "lem" sang cạnh đối diện khi kéo giãn 9-slice
                        wrapMode = TextureWrapMode.Clamp,
                        name = "Tavern_Frame"
                    };
                    var outline = new Color32(40, 40, 40, 255);
                    var bevel = new Color32(255, 255, 255, 255);
                    var fill = new Color32(220, 220, 220, 255);
                    var clear = new Color32(0, 0, 0, 0);
                    var pixels = new Color32[size * size];
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            // edge = khoảng cách (tính bằng pixel) từ điểm (x,y) tới mép gần nhất:
                            // 0 = viền ngoài, 1 = gờ sáng, >=2 = phần nền bên trong
                            int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                            // 4 pixel ở 4 góc để trong suốt → tạo cảm giác góc vát kiểu pixel art
                            bool corner = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                            Color32 c;
                            if (corner) c = clear;
                            else if (edge == 0) c = outline;
                            else if (edge == 1) c = bevel;
                            else c = fill;
                            pixels[y * size + x] = c;
                        }
                    }
                    tex.SetPixels32(pixels);
                    tex.Apply();
                    // Border (3,3,3,3) = 9-slice: 3px mỗi cạnh giữ nguyên, phần giữa kéo giãn → khung không méo khi đổi kích thước
                    frame = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f, 0,
                        SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
                    frame.name = "Tavern_Frame";
                }
                return frame;
            }
        }

        /// <summary>Font hệ thống của Unity (dynamic, fallback font OS nên hiển thị được tiếng Việt).</summary>
        public static Font Font
        {
            get
            {
                // "LegacyRuntime.ttf" là tên font built-in từ Unity 2022.2 trở đi (thay cho Arial.ttf cũ)
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>
        /// Trả về id của Sorting Layer theo tên; nếu project chưa tạo layer đó thì trả 0 (layer Default)
        /// để object vẫn hiển thị thay vì lỗi. Dùng cho bong bóng gọi món ("Overhead") và khách ("Entities").
        /// </summary>
        public static int SortingLayerOrDefault(string layerName)
        {
            int id = SortingLayer.NameToID(layerName);
            return SortingLayer.IsValid(id) ? id : 0;
        }
    }
}
