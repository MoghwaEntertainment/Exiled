using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 맵 구역. 플레이어가 이 안에 있으면 index 에 해당하는 MapCamera 세팅을 불러온다 (MapCameraDirector).
    /// 콜라이더는 트리거로 둔다. 구역이 겹치면 작은 쪽이 우선.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class CameraZone : MonoBehaviour
    {
        [Tooltip("MapCamera 테이블 Index (예: 1010)")]
        public string index;

        void Reset()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
        }

        void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider2D>();
            if (box == null) return;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireCube(box.bounds.center, box.bounds.size);
        }
    }
}
