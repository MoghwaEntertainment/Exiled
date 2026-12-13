using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 디버그 모드 — 켜져 있을 때만 공격 판정 박스(PlayerCombat)와 화면 구성 가이드 · 캐릭터 기준 박스(F1, CompositionGuide)를 그린다.
    ///  ` (숫자 1 왼쪽 키) : 켜기 / 끄기 — 키 입력과 알림은 UI/DebugModeToggle (씬에 넣지 않아도 Play 하면 자동으로 생김)
    /// 마지막 상태는 PlayerPrefs 에 저장되어 다음 Play 때도 그대로. 처음에는 꺼짐.
    /// 에디터 · Development Build 에서만 쓸 수 있고, 릴리스 빌드에서는 항상 꺼짐.
    /// </summary>
    public static class DebugMode
    {
        /// <summary>켜기 / 끄기 키 — 바꾸려면 이 두 줄만 고치면 됨</summary>
        public const Key ToggleKey = Key.Backquote;
        public const string KeyLabel = "`";

        const string PrefsKey = "Exiled.DebugMode";

        static bool loaded;
        static bool on;

        /// <summary>켜고 끈 순간 (새 값)</summary>
        public static event Action<bool> Changed;

        /// <summary>이 빌드에서 디버그 모드를 쓸 수 있는가 (에디터 · Development Build)</summary>
        public static bool Available => Application.isEditor || UnityEngine.Debug.isDebugBuild;

        public static bool On
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    on = Available && PlayerPrefs.GetInt(PrefsKey, 0) == 1;
                }
                return on;
            }
        }

        public static void Set(bool value)
        {
            value &= Available;
            if (On == value) return;
            on = value;
            PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke(value);
        }

        public static void Toggle() => Set(!On);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            loaded = false;
            Changed = null;
        }
    }
}
