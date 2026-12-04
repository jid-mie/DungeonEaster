using UnityEngine;

namespace DungeonEater.Core
{
    /// <summary>
    /// Giữ game luôn render đúng độ phân giải gốc của màn hình khi chạy toàn màn hình.
    /// Lỗi trước đây: Unity lưu độ phân giải cửa sổ (vd 960x540) vào registry; lần sau bật lại toàn màn hình
    /// (hoặc Alt+Enter) game vẫn render 960x540 rồi bị kéo giãn lên màn 2560x1440 -> cả hình bị nhòe.
    /// - Toàn màn hình: luôn dùng FullScreenWindow ở độ phân giải gốc (Display.main.systemWidth/Height).
    /// - Cửa sổ: dùng khung 16:9 khoảng 75% màn hình, không nhỏ hơn 1280x720.
    /// Tự chạy khi mở game và tự sửa lại nếu người chơi bấm Alt+Enter.
    /// </summary>
    public class DisplayResolution : MonoBehaviour
    {
        private float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Application.isEditor) return; // Editor dùng Game view, không đổi độ phân giải
            var go = new GameObject("[DisplayResolution]");
            DontDestroyOnLoad(go);
            go.AddComponent<DisplayResolution>();
            Apply(Screen.fullScreen);
        }

        /// <summary>Áp dụng chế độ hiển thị; chỉ gọi SetResolution khi khác trạng thái hiện tại.</summary>
        public static void Apply(bool fullscreen)
        {
            int nativeW = Display.main.systemWidth;
            int nativeH = Display.main.systemHeight;
            if (nativeW <= 0 || nativeH <= 0) return;

            if (fullscreen)
            {
                if (Screen.fullScreenMode == FullScreenMode.FullScreenWindow && Screen.width == nativeW && Screen.height == nativeH) return;
                Screen.SetResolution(nativeW, nativeH, FullScreenMode.FullScreenWindow);
            }
            else
            {
                if (Screen.fullScreenMode == FullScreenMode.Windowed && Screen.width >= 1280) return;
                int w = Mathf.Max(1280, Mathf.RoundToInt(nativeW * 0.75f));
                int h = Mathf.RoundToInt(w * 9f / 16f);
                if (h > nativeH - 80) { h = nativeH - 80; w = Mathf.RoundToInt(h * 16f / 9f); }
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
            }
        }

        private void Update()
        {
            // Alt+Enter bật lại toàn màn hình mà vẫn giữ độ phân giải cửa sổ -> sửa lại về độ phân giải gốc
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 1f;
            if (Screen.fullScreen) Apply(true);
        }
    }
}
