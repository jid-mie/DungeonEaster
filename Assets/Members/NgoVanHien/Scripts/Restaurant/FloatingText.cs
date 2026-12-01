using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>Chữ nổi bay lên rồi mờ dần (vd "+42 vàng" khi phục vụ xong).
    /// Dùng làm phản hồi tức thì (game feel) tại đúng vị trí khách: TavernCustomer gọi khi giao món
    /// (vàng/tip/danh tiếng, màu theo chất lượng món) và khi khách bực mình bỏ về.
    /// Tự hủy sau <c>lifetime</c> giây nên không cần ai quản lý vòng đời.</summary>
    // Hỏi đáp: Vì sao dùng TextMesh (world-space) thay vì UI Canvas? → chữ nằm trong thế giới game, tự đi theo vị trí khách
    // và sắp lớp bằng sorting layer "Overhead" như sprite, không cần chuyển tọa độ world -> screen.
    public class FloatingText : MonoBehaviour
    {
        private TextMesh textMesh;
        private Color baseColor;
        private float lifetime = 1.6f; // thời gian tồn tại (giây)
        private float age;

        /// <summary>Tạo một chữ nổi mới tại <paramref name="position"/> (world), nội dung và màu cho trước.</summary>
        public static void Spawn(Vector3 position, string text, Color color)
        {
            var go = new GameObject("FloatingText");
            go.transform.position = position;
            var ft = go.AddComponent<FloatingText>();

            var tm = go.AddComponent<TextMesh>();
            tm.font = TavernSprites.Font;
            tm.text = text;
            // fontSize lớn + characterSize nhỏ: chữ nét (độ phân giải texture font cao) nhưng kích thước world vẫn nhỏ
            tm.fontSize = 48;
            tm.characterSize = 0.06f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;

            // TextMesh cần material của chính font, nếu không sẽ hiện khối màu; order 200 > bong bóng order (100..102) nên luôn nằm trên
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = tm.font.material;
            mr.sortingLayerID = TavernSprites.SortingLayerOrDefault("Overhead");
            mr.sortingOrder = 200;

            ft.textMesh = tm;
            ft.baseColor = color;
        }

        private void Update()
        {
            age += Time.deltaTime;
            // bay lên 0.8 đơn vị/giây
            transform.position += Vector3.up * (0.8f * Time.deltaTime);
            var c = baseColor;
            // alpha = 1 - t² (t = age/lifetime): giữ rõ lúc đầu để kịp đọc, mờ nhanh dần về cuối
            c.a = Mathf.Clamp01(1f - (age / lifetime) * (age / lifetime));
            textMesh.color = c;
            if (age >= lifetime) Destroy(gameObject);
        }
    }
}
