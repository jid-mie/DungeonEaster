using System;
using UnityEngine;

namespace DungeonEater.Tavern
{
    /// <summary>
    /// 1 loại thực khách làng Dun (README: Nông dân, Thương nhân, Mạo hiểm gia, Cô gái làng, Bà lão, Lữ khách bí ẩn).
    /// Mỗi loại có độ kiên nhẫn riêng.
    /// Danh sách profile được kéo thả trong Inspector của TavernShift (phần hình ảnh: sprite đứng / sprite đang ăn),
    /// còn số liệu gameplay (patience) do TavernShift.Awake tra từ RestaurantDatabase theo displayName.
    /// TavernCustomer nhận profile này khi được sinh ra để biết hình và thời gian chờ.
    /// </summary>
    // Hỏi đáp: Vì sao class thường [Serializable] chứ không phải ScriptableObject? → profile chỉ là vài trường nhỏ gắn trong list của TavernShift, không cần tạo file asset riêng cho từng loại khách.
    [Serializable]
    public class CustomerProfile
    {
        // Tên hiển thị cũng là khóa tra trong restaurant_config.json (customerProfiles.displayName)
        public string displayName = "Khách";
        public Sprite idleSprite;
        public Sprite eatingSprite;
        /// <summary>Số giây khách chờ món trước khi bỏ về: lấy từ restaurant_config.json (customerProfiles).</summary>
        // [NonSerialized]: không hiện/không lưu trong Inspector, vì giá trị luôn được ghi đè từ JSON lúc chạy
        [NonSerialized] public float patience;
    }
}
