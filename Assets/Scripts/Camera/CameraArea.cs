using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 카메라 이동 영역. 카메라 화면 전체가 이 사각형 안에만 머문다 (캐릭터는 영향 없음).
    ///  - index 를 MapCamera 의 CamArea_Index 에 등록 → 그 Index 구역에 있을 때 이 영역을 씀 (아레나 · 보스방 등)
    ///  - index 가 비었거나 0 → 기본 영역 (맵 끝). 구역 영역이 없거나 해제됐을 때, 캐릭터가 들어 있는 기본 영역을 씀
    ///  - 그 행의 Trigger_Index 가 TRUE 가 되면 오브젝트를 꺼서 해제
    ///  - 영역이 화면보다 좁은 축은 영역 가운데에 고정
    /// 크기는 BoxCollider2D 로 정한다 (트리거, 씬 뷰에서 바로 늘리고 줄일 수 있음).
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class CameraArea : MonoBehaviour
    {
        [Tooltip("MapCamera CamArea_Index 와 같은 값 (예: 1011). 비우거나 0 = 기본 영역 (맵 끝)")]
        public string index;

        static readonly List<CameraArea> all = new List<CameraArea>();

        /// <summary>씬에 있는 영역 (꺼진 영역 포함 — 다시 켤 수 있게)</summary>
        public static IReadOnlyList<CameraArea> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        BoxCollider2D box;

        public bool IsDefault => !GameTriggers.IsSet(index);

        public Rect Bounds
        {
            get
            {
                if (box == null) box = GetComponent<BoxCollider2D>();
                Bounds b = box.bounds;
                return Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
            }
        }

        void Reset()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
        }

        void Awake()
        {
            box = GetComponent<BoxCollider2D>();
            box.isTrigger = true;
            if (!all.Contains(this)) all.Add(this);
        }

        void OnDestroy()
        {
            all.Remove(this);
        }

        public static void SetActive(string index, bool active)
        {
            if (!GameTriggers.IsSet(index)) return;
            foreach (CameraArea a in all)
                if (a != null && a.index == index && a.gameObject.activeSelf != active) a.gameObject.SetActive(active);
        }

        /// <summary>그 인덱스의 영역이 하나라도 꺼져 있으면 true</summary>
        public static bool IsRemoved(string index)
        {
            foreach (CameraArea a in all)
                if (a != null && a.index == index && !a.gameObject.activeSelf) return true;
            return false;
        }

        public static void ActivateAll()
        {
            foreach (CameraArea a in all)
                if (a != null && !a.gameObject.activeSelf) a.gameObject.SetActive(true);
        }

        void OnDrawGizmos()
        {
            var b = GetComponent<BoxCollider2D>();
            if (b == null) return;
            Gizmos.color = IsDefault ? new Color(0.7f, 0.3f, 0.1f, 0.9f) : new Color(1f, 0.55f, 0.1f, 0.9f);
            Gizmos.DrawWireCube(b.bounds.center, b.bounds.size);
        }
    }
}
