using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 이펙트 확인용 — Play 하면 묶음 안 이펙트를 화면 가운데에 격자로 늘어놓고 계속 반복 재생, 이름표를 띄움.
    /// 메뉴 Exiled > 이펙트 갤러리 배치 (현재 씬). 다 보면 이 오브젝트를 지우거나 끄면 됨.
    /// </summary>
    public class VfxGallery : MonoBehaviour
    {
        [Tooltip("Enemy · Move · Attack, 비우면 전부")]
        public string group = "Enemy";
        public int columns = 7;
        public float spacingX = 2.2f;
        public float spacingY = 1.9f;
        [Tooltip("그림 크기 배율 (화면에 다 들어오게)")]
        public float scale = 0.6f;
        [Tooltip("다시 재생하는 간격 (초)")]
        public float interval = 1.4f;
        [Tooltip("반복 이펙트를 한 번에 보여주는 시간 (초)")]
        public float loopDuration = 1.1f;
        [Tooltip("카메라 가운데를 기준으로 늘어놓음 (끄면 이 오브젝트 위치)")]
        public bool followCamera = true;
        public bool showNames = true;

        List<string> names;
        string loadedGroup;
        float next;
        GUIStyle style;

        void Update()
        {
            if (names == null || loadedGroup != group)
            {
                names = VfxLibrary.Names(group);
                loadedGroup = group;
                next = 0f;
            }
            if (Time.time < next) return;
            next = Time.time + interval;
            for (int i = 0; i < names.Count; i++)
            {
                string n = names[i];
                bool ground = VfxLibrary.IsGround(n);
                Vector2 p = Slot(i);
                if (ground) p.y -= Vfx.NativeSize(n).y * scale * 0.5f;
                Vfx.Play(new VfxSpec { name = n, position = p, scale = scale, ground = ground, duration = loopDuration, sortingOrder = 30 });
            }
        }

        Vector2 Origin()
        {
            if (followCamera && Camera.main != null)
            {
                Vector3 c = Camera.main.transform.position;
                return new Vector2(c.x, c.y);
            }
            return transform.position;
        }

        Vector2 Slot(int i)
        {
            int cols = Mathf.Max(1, columns);
            int rows = (names.Count + cols - 1) / cols;
            int c = i % cols, r = i / cols;
            return Origin() + new Vector2((c - (cols - 1) * 0.5f) * spacingX, ((rows - 1) * 0.5f - r) * spacingY);
        }

        void OnGUI()
        {
            if (!showNames || names == null || Camera.main == null) return;
            if (style == null)
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 12, normal = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
            for (int i = 0; i < names.Count; i++)
            {
                Vector3 sp = Camera.main.WorldToScreenPoint(Slot(i) + Vector2.down * (spacingY * 0.45f));
                GUI.Label(new Rect(sp.x - 110f, Screen.height - sp.y, 220f, 20f), names[i].Replace("Enemy_", "").Replace("Move_", ""), style);
            }
        }
    }
}
