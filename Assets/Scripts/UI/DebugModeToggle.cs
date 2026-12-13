using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 디버그 모드 키 입력 (DebugMode.ToggleKey) + 켜고 끌 때 화면 위쪽에 잠깐 알림.
    /// Play 를 시작하면 자동으로 하나 생긴다 (씬에 넣을 필요 없음). 키 배치 변경 중에는 무시.
    /// </summary>
    public class DebugModeToggle : MonoBehaviour
    {
        const float ToastTime = 1.5f;
        const float FadeTime = 0.3f;

        float toastUntil = -1f;
        GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!DebugMode.Available) return;
            var go = new GameObject("[Exiled] DebugMode");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugModeToggle>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb[DebugMode.ToggleKey].wasPressedThisFrame || IsRebinding()) return;
            DebugMode.Toggle();
            toastUntil = Time.unscaledTime + ToastTime;
        }

        static bool IsRebinding()
        {
#if UNITY_6000_5_OR_NEWER
            SettingsMenu[] menus = FindObjectsByType<SettingsMenu>();
#else
            SettingsMenu[] menus = FindObjectsByType<SettingsMenu>(FindObjectsSortMode.None);
#endif
            foreach (SettingsMenu m in menus)
                if (m.IsRebinding) return true;
            return false;
        }

        void OnGUI()
        {
            float left = toastUntil - Time.unscaledTime;
            if (left <= 0f) return;
            GUI.depth = -1000;

            float s = Screen.height / 1080f;
            if (style == null)
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            style.fontSize = Mathf.Max(12, Mathf.RoundToInt(22f * s));

            bool on = DebugMode.On;
            var content = new GUIContent(on
                ? $"디버그 모드 ON  ·  판정 · 캐릭터 박스 표시   [{DebugMode.KeyLabel}]"
                : $"디버그 모드 OFF   [{DebugMode.KeyLabel}]");
            Vector2 size = style.CalcSize(content);
            var r = new Rect((Screen.width - size.x) * 0.5f - 16f * s, 40f * s, size.x + 32f * s, size.y + 14f * s);
            float a = Mathf.Clamp01(left / FadeTime);

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f * a);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
            style.normal.textColor = on ? new Color(1f, 0.85f, 0.2f, a) : new Color(1f, 1f, 1f, a);
            GUI.Label(r, content, style);
        }
    }
}
