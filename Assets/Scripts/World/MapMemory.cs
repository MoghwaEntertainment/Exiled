using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 기억 지점 — 기억 관련 아이템을 얻은 곳. 맵 탭에 '기억' 표시가 생기고, 커서를 대면 캡쳐 이미지를 보여준다.
    /// 오브젝트 위치가 맵 위치. 획득 시스템이 붙기 전에는 collected 를 직접 켜서 확인.
    /// </summary>
    public class MapMemory : MonoBehaviour
    {
        [Tooltip("기억 이름 (LOCALIZE_CONTENTS Index). 0 이면 '기억'")]
        public int nameKey;
        [Tooltip("맵에서 커서를 대면 보여줄 캡쳐 이미지 (그 지점 화면)")]
        public Texture2D capture;
        [Tooltip("획득했으면 맵에 표시")]
        public bool collected = true;

        static readonly List<MapMemory> all = new List<MapMemory>();
        public static IReadOnlyList<MapMemory> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        public string DisplayName => nameKey != 0 ? Localize.Get(nameKey, UiText.Memory.Text) : UiText.Memory.Text;

        void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
        }

        void OnDisable() => all.Remove(this);

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.55f, 0.85f, 1f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, 0.5f);
        }
    }
}
