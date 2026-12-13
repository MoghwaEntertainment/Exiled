using UnityEngine;

namespace Exiled
{
    // CameraFraming finishes moving in LateUpdate. Evaluate from the absolute pose so
    // teleports, camera clamps and repeated direction changes cannot accumulate drift.
    [DefaultExecutionOrder(1000)]
    public sealed class CottonParallax : MonoBehaviour
    {
        public Camera view;
        public Vector2 origin;
        public Vector2 offset;
        public Vector2 distance;
        public bool coverSky;

        void LateUpdate() => Place();

        public void Place()
        {
            if (!view) return;
            Vector2 p = view.transform.position;
            transform.position = p + offset - Vector2.Scale(p - origin, distance);
            if (coverSky)
            {
                float h = 2f * view.orthographicSize;
                transform.localScale = Vector3.one * Mathf.Max(h / 11f, h * view.aspect / 19.55f);
            }
        }
    }
}
