using UnityEngine;

namespace DungeonEater.Core
{
    // Apply after the scene's normal follow movement, including VillagePlayerController.LateUpdate.
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(Camera))]
    public sealed class MapCameraBounds : MonoBehaviour
    {
        [SerializeField] private Rect mapBounds;

        private Camera sceneCamera;
        private float normalSize;
        private Vector3 followOffset;

        private void Awake()
        {
            sceneCamera = GetComponent<Camera>();
            normalSize = sceneCamera.orthographicSize;
            followOffset = transform.localPosition;
        }

        private void LateUpdate()
        {
            if (!sceneCamera.orthographic || mapBounds.width <= 0 || mapBounds.height <= 0) return;

            float aspect = sceneCamera.aspect;
            float halfHeight = Mathf.Min(normalSize, mapBounds.height * 0.5f,
                mapBounds.width * 0.5f / aspect);
            float halfWidth = halfHeight * aspect;
            sceneCamera.orthographicSize = halfHeight;

            // For a parented camera derive the target from the original offset every frame.
            // Reusing the previously clamped local position would leave the camera stuck at the edge.
            Vector3 position = transform.parent == null ? transform.position : transform.parent.TransformPoint(followOffset);
            position.x = Mathf.Clamp(position.x, mapBounds.xMin + halfWidth, mapBounds.xMax - halfWidth);
            position.y = Mathf.Clamp(position.y, mapBounds.yMin + halfHeight, mapBounds.yMax - halfHeight);
            transform.position = position;
        }
    }
}
