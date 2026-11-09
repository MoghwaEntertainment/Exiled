using UnityEngine;

namespace Exiled
{
    /// <summary>테스트 씬용 월드 공간 텍스트 (Game 뷰에 OnGUI로 그림)</summary>
    public class WorldLabel : MonoBehaviour
    {
        [TextArea] public string text;
        public Color color = new Color(1f, 1f, 1f, 0.9f);

        static GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => style = null;

        void OnGUI()
        {
            if (string.IsNullOrEmpty(text)) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(transform.position);
            if (sp.z < 0f) return;

            if (style == null)
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            style.fontSize = Mathf.Max(10, Mathf.RoundToInt(Screen.height / 1080f * 20f));

            var content = new GUIContent(text);
            Vector2 size = style.CalcSize(content);
            var r = new Rect(sp.x - size.x * 0.5f, Screen.height - sp.y - size.y * 0.5f, size.x, size.y);
            if (r.xMax < 0f || r.x > Screen.width || r.yMax < 0f || r.y > Screen.height) return;

            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), content, style);
            style.normal.textColor = color;
            GUI.Label(r, content, style);
        }
    }
}
