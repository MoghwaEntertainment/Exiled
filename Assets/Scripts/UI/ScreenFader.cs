using System;
using System.Collections;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 화면 전환 연출 (카메라 기획 · 기타 연출). 시간 값은 기획 미정이라 임시 값.
    ///  - 입장: 암전 → 밝아짐 (씬 시작, 룸 이동 후, 사망 후)
    ///  - 퇴장: 암전
    ///  - 사망: 암전
    /// 연출 중에는 플레이어 입력을 막는다 (GameInput.SetInputBlocked).
    /// 입장 위치 · 리스폰 위치는 이후 기획 — 지금은 부르는 쪽(TestRoomMenu)이 정한 위치로 옮긴다.
    /// </summary>
    public class ScreenFader : MonoBehaviour
    {
        [Header("입장 연출 — 암전 → 밝아짐")]
        [Tooltip("암전 상태로 머무는 시간 (초)")]
        public float enterHold = 0.15f;
        [Tooltip("밝아지는 시간 (초)")]
        public float enterTime = 0.3f;
        public bool playEnterOnStart = true;

        [Header("퇴장 연출 — 암전")]
        public float exitTime = 0.3f;

        [Header("사망 연출 — 암전")]
        public float deathTime = 0.6f;
        [Tooltip("완전히 어두워진 뒤 리스폰까지 머무는 시간 (초)")]
        public float deathHold = 0.3f;

        public Color color = Color.black;

        public static ScreenFader Instance { get; private set; }
        public float Alpha { get; private set; }
        public bool IsPlaying => running != null;

        Coroutine running;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            if (playEnterOnStart) Alpha = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (playEnterOnStart) Run(Enter(null));
        }

        /// <summary>퇴장(암전) → atBlack → 입장(암전 → 밝아짐) → done</summary>
        public static void Transition(Action atBlack, Action done = null)
        {
            if (Instance == null || !Instance.isActiveAndEnabled)
            {
                atBlack?.Invoke();
                done?.Invoke();
                return;
            }
            Instance.Run(Instance.TransitionRoutine(atBlack, done));
        }

        /// <summary>사망(암전) → atBlack(리스폰) → 입장 → done</summary>
        public static void Death(Action atBlack, Action done = null)
        {
            if (Instance == null || !Instance.isActiveAndEnabled)
            {
                atBlack?.Invoke();
                done?.Invoke();
                return;
            }
            Instance.Run(Instance.DeathRoutine(atBlack, done));
        }

        void Run(IEnumerator routine)
        {
            if (running != null) StopCoroutine(running);
            SetBlocked(true);
            running = StartCoroutine(Wrap(routine));
        }

        IEnumerator Wrap(IEnumerator routine)
        {
            yield return routine;
            running = null;
            SetBlocked(false);
        }

        void OnDisable()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            SetBlocked(false);
        }

        static void SetBlocked(bool on)
        {
            PlayerController player = PlayerController.Main;
            if (player != null && player.input != null) player.input.SetInputBlocked(on);
        }

        IEnumerator TransitionRoutine(Action atBlack, Action done)
        {
            yield return Fade(Alpha, 1f, exitTime);
            atBlack?.Invoke();
            yield return Enter(done);
        }

        IEnumerator DeathRoutine(Action atBlack, Action done)
        {
            yield return Fade(Alpha, 1f, deathTime);
            yield return Hold(deathHold);
            atBlack?.Invoke();
            yield return Enter(done);
        }

        IEnumerator Enter(Action done)
        {
            Alpha = 1f;
            yield return Hold(enterHold);
            yield return Fade(1f, 0f, enterTime);
            done?.Invoke();
        }

        IEnumerator Fade(float from, float to, float time)
        {
            if (time <= 0f)
            {
                Alpha = to;
                yield break;
            }
            float t = 0f;
            while (t < time)
            {
                t += Time.deltaTime; // 일시정지(환경설정) 중에는 멈춤
                Alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / time));
                yield return null;
            }
            Alpha = to;
        }

        static IEnumerator Hold(float time)
        {
            float t = 0f;
            while (t < time)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }

        void OnGUI()
        {
            if (Alpha <= 0.001f || Event.current.type != EventType.Repaint) return;
            GUI.depth = -50; // HUD 위, 환경설정(-100) 아래
            Color old = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, Alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
