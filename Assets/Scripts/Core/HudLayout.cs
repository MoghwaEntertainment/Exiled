using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 화면 UI끼리 자리를 나누는 공용 값. 가상 UI(UI)와 디버그 HUD(Camera)가 서로 직접 참조하지 않도록 코어에 둔다.
    /// </summary>
    public static class HudLayout
    {
        /// <summary>좌상단에서 가상 UI가 차지한 높이 (px). 디버그 HUD가 이 아래에 그린다.</summary>
        public static float ReservedTopLeft;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ReservedTopLeft = 0f;
    }
}
