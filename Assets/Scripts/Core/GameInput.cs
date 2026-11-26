using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 플레이어 입력.
    ///  - 기본 키: Assets/Resources/ExiledControls.inputactions (더블클릭 → Input Actions 창에서 편집)
    ///  - 플레이어가 바꾼 키: 환경설정 메뉴(Esc)에서 변경 → PlayerPrefs 에 저장 (InputBindingStore)
    ///
    /// 기본 배치                      키보드          패드
    ///  이동                           방향키          좌스틱 / D패드
    ///  점프                           X              A
    ///  돌진 (대시)                     C              LB      * 지상 돌진 후 누르고 있으면 달리기
    ///  공격                           Z              RB      * 현재 무기로 공격
    ///  스킬                           A              RT      * ↑ 슈퍼 점프(검) / ←→ 창 돌진 / 홀드 파쇄(둔기) — 쓰면 그 무기로 바뀜
    ///  갈고리                         S              LT
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameInput : MonoBehaviour
    {
        public const string KeyboardGroup = "Keyboard&Mouse";
        public const string GamepadGroup = "Gamepad";
        public const string DefaultResourcePath = "ExiledControls";

        [Tooltip("비워두면 Resources/ExiledControls.inputactions 를 사용")]
        public InputActionAsset actionsAsset;
        [Tooltip("같은 오브젝트에 환경설정 메뉴가 없으면 자동으로 붙임 (Esc)")]
        public bool addSettingsMenuIfMissing = true;
        [Range(0.05f, 0.9f)] public float stickDeadZone = 0.35f;

        /// <summary>런타임 복제본 (원본 에셋을 건드리지 않음)</summary>
        public InputActionAsset Asset { get; private set; }
        public InputActionMap Map { get; private set; }

        public InputAction Move { get; private set; }
        public InputAction Jump { get; private set; }
        public InputAction Dash { get; private set; }
        public InputAction Attack { get; private set; }
        public InputAction Skill { get; private set; }
        public InputAction Grapple { get; private set; }

        /// <summary>원본 이동 벡터</summary>
        public Vector2 MoveRaw { get; private set; }
        /// <summary>축별 -1 / 0 / 1 로 디지털화한 이동 (걷기/달리기 2단 속도라 아날로그 불필요)</summary>
        public Vector2 MoveDigital { get; private set; }
        /// <summary>환경설정 메뉴가 열려 있으면 false</summary>
        public bool GameplayEnabled { get; private set; } = true;
        /// <summary>화면 전환 연출(입장 · 퇴장 · 사망) 중이면 true — 게임 입력을 받지 않음</summary>
        public bool InputBlocked { get; private set; }

        /// <summary>키 배치가 바뀌었을 때 (HUD 갱신 등)</summary>
        public event Action BindingsChanged;

        void Awake()
        {
            InputActionAsset source = actionsAsset != null ? actionsAsset : Resources.Load<InputActionAsset>(DefaultResourcePath);
            if (source != null)
            {
                Asset = Instantiate(source);
            }
            else
            {
                Debug.LogWarning("[Exiled] Resources/ExiledControls.inputactions 를 찾지 못해 코드 기본값으로 입력을 만듭니다. (이 경우 키 변경이 저장되지 않음)");
                Asset = BuildFallbackAsset();
            }

            Map = Asset.FindActionMap("Player", true);
            Move = Map.FindAction("Move", true);
            Jump = Map.FindAction("Jump", true);
            Dash = Map.FindAction("Dash", true);
            Attack = Map.FindAction("Attack", true);
            Skill = Map.FindAction("Skill", true);
            Grapple = Map.FindAction("Grapple", true);

            InputBindingStore.Load(Asset);

            if (addSettingsMenuIfMissing && GetComponent<SettingsMenu>() == null)
                gameObject.AddComponent<SettingsMenu>().input = this;
        }

        void OnEnable()
        {
            if (GameplayEnabled && !InputBlocked) Map?.Enable();
        }

        void OnDisable() => Map?.Disable();

        void OnDestroy()
        {
            if (Asset != null) Destroy(Asset);
        }

        void Update()
        {
            if (!GameplayEnabled || InputBlocked || Move == null)
            {
                MoveRaw = Vector2.zero;
                MoveDigital = Vector2.zero;
                return;
            }
            MoveRaw = Move.ReadValue<Vector2>();
            MoveDigital = new Vector2(Digital(MoveRaw.x), Digital(MoveRaw.y));
        }

        float Digital(float v) => Mathf.Abs(v) < stickDeadZone ? 0f : Mathf.Sign(v);

        /// <summary>메뉴가 열려 있는 동안 게임 입력을 끈다 (리바인드할 때도 액션이 꺼져 있어야 함)</summary>
        public void SetGameplayEnabled(bool on)
        {
            GameplayEnabled = on;
            if (Map == null) return;
            if (on && !InputBlocked && isActiveAndEnabled) Map.Enable();
            else Map.Disable();
            if (!on)
            {
                MoveRaw = Vector2.zero;
                MoveDigital = Vector2.zero;
            }
        }

        public void NotifyBindingsChanged() => BindingsChanged?.Invoke();

        /// <summary>연출 중 입력 차단. 환경설정의 SetGameplayEnabled 와 따로 관리 (둘 다 풀려야 입력을 받음)</summary>
        public void SetInputBlocked(bool on)
        {
            if (InputBlocked == on) return;
            InputBlocked = on;
            if (on)
            {
                MoveRaw = Vector2.zero;
                MoveDigital = Vector2.zero;
            }
            if (Map == null) return;
            if (!on && GameplayEnabled && isActiveAndEnabled) Map.Enable();
            else if (on) Map.Disable();
        }

        // ───────────────────────── 바인딩 조회 ─────────────────────────

        /// <summary>
        /// 그룹(키보드/패드)의 대표 바인딩 인덱스. part 를 주면 컴포지트 파트(up/down/left/right)를 찾는다.
        /// </summary>
        public static int FindBindingIndex(InputAction action, string group, string part = null)
        {
            if (action == null) return -1;
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding b = bindings[i];
                if (b.isComposite) continue;
                if (part != null)
                {
                    if (!b.isPartOfComposite || !string.Equals(b.name, part, StringComparison.OrdinalIgnoreCase)) continue;
                }
                else if (b.isPartOfComposite) continue;
                if (!HasGroup(b.groups, group)) continue;
                return i;
            }
            return -1;
        }

        static bool HasGroup(string groups, string group)
        {
            if (string.IsNullOrEmpty(groups)) return false;
            foreach (string g in groups.Split(';'))
                if (string.Equals(g, group, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>HUD 표시용 키 이름 (예: "J", "Space")</summary>
        public static string KeyName(InputAction action, string group = KeyboardGroup, string part = null)
        {
            int i = FindBindingIndex(action, group, part);
            if (i < 0) return "-";
            // 방향키는 "Up Arrow" 대신 기호로
            string path = action.bindings[i].effectivePath;
            if (!string.IsNullOrEmpty(path))
            {
                if (path.EndsWith("/upArrow")) return "↑";
                if (path.EndsWith("/downArrow")) return "↓";
                if (path.EndsWith("/leftArrow")) return "←";
                if (path.EndsWith("/rightArrow")) return "→";
            }
            string s = action.GetBindingDisplayString(i);
            return string.IsNullOrEmpty(s) ? "-" : s;
        }

        /// <summary>이동 키 4개를 이어 붙인 표시 (예: "↑/←/↓/→")</summary>
        public string MoveKeyNames(string group = KeyboardGroup) =>
            KeyName(Move, group, "up") + "/" + KeyName(Move, group, "left") + "/" +
            KeyName(Move, group, "down") + "/" + KeyName(Move, group, "right");

        // ───────────────────────── 에셋이 없을 때 대비 ─────────────────────────

        static InputActionAsset BuildFallbackAsset()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "ExiledControls (Fallback)";
            InputActionMap map = asset.AddActionMap("Player");

            InputAction move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow", KeyboardGroup).With("Down", "<Keyboard>/downArrow", KeyboardGroup)
                .With("Left", "<Keyboard>/leftArrow", KeyboardGroup).With("Right", "<Keyboard>/rightArrow", KeyboardGroup);
            move.AddBinding("<Gamepad>/leftStick").WithGroup(GamepadGroup);
            move.AddBinding("<Gamepad>/dpad").WithGroup(GamepadGroup);

            AddButton(map, "Jump", "<Keyboard>/x", "<Gamepad>/buttonSouth");
            AddButton(map, "Dash", "<Keyboard>/c", "<Gamepad>/leftShoulder");
            AddButton(map, "Attack", "<Keyboard>/z", "<Gamepad>/rightShoulder");
            AddButton(map, "Skill", "<Keyboard>/a", "<Gamepad>/rightTrigger");
            AddButton(map, "Grapple", "<Keyboard>/s", "<Gamepad>/leftTrigger");
            return asset;
        }

        static void AddButton(InputActionMap map, string name, string keyboard, string gamepad)
        {
            InputAction action = map.AddAction(name, InputActionType.Button);
            action.AddBinding(keyboard).WithGroup(KeyboardGroup);
            action.AddBinding(gamepad).WithGroup(GamepadGroup);
        }
    }
}
