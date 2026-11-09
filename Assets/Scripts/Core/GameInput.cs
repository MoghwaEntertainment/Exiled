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
    ///  이동                           WASD           좌스틱 / D패드
    ///  점프                           Space          A
    ///  대시                           L              RT
    ///  달리기 (홀드)                   LCtrl          LT      * 대시 버튼을 누른 채 유지해도 달리기
    ///  공격                           J              X
    ///  스킬                           K              Y
    ///  체인지 (홀드)                   LShift         RB      * 체인지+공격 = 창, 체인지+스킬 = 망치
    ///  갈고리                         I              LB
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
        public InputAction Run { get; private set; }
        public InputAction Attack { get; private set; }
        public InputAction Skill { get; private set; }
        public InputAction Change { get; private set; }
        public InputAction Grapple { get; private set; }

        /// <summary>원본 이동 벡터</summary>
        public Vector2 MoveRaw { get; private set; }
        /// <summary>축별 -1 / 0 / 1 로 디지털화한 이동 (걷기/달리기 2단 속도라 아날로그 불필요)</summary>
        public Vector2 MoveDigital { get; private set; }
        /// <summary>환경설정 메뉴가 열려 있으면 false</summary>
        public bool GameplayEnabled { get; private set; } = true;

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
            Run = Map.FindAction("Run", true);
            Attack = Map.FindAction("Attack", true);
            Skill = Map.FindAction("Skill", true);
            Change = Map.FindAction("Change", true);
            Grapple = Map.FindAction("Grapple", true);

            InputBindingStore.Load(Asset);

            if (addSettingsMenuIfMissing && GetComponent<SettingsMenu>() == null)
                gameObject.AddComponent<SettingsMenu>().input = this;
        }

        void OnEnable()
        {
            if (GameplayEnabled) Map?.Enable();
        }

        void OnDisable() => Map?.Disable();

        void OnDestroy()
        {
            if (Asset != null) Destroy(Asset);
        }

        void Update()
        {
            if (!GameplayEnabled || Move == null)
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
            if (on && isActiveAndEnabled) Map.Enable();
            else Map.Disable();
            if (!on)
            {
                MoveRaw = Vector2.zero;
                MoveDigital = Vector2.zero;
            }
        }

        public void NotifyBindingsChanged() => BindingsChanged?.Invoke();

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
            string s = action.GetBindingDisplayString(i);
            return string.IsNullOrEmpty(s) ? "-" : s;
        }

        /// <summary>이동 키 4개를 이어 붙인 표시 (예: "W/A/S/D")</summary>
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
                .With("Up", "<Keyboard>/w", KeyboardGroup).With("Down", "<Keyboard>/s", KeyboardGroup)
                .With("Left", "<Keyboard>/a", KeyboardGroup).With("Right", "<Keyboard>/d", KeyboardGroup);
            move.AddBinding("<Gamepad>/leftStick").WithGroup(GamepadGroup);
            move.AddBinding("<Gamepad>/dpad").WithGroup(GamepadGroup);

            AddButton(map, "Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            AddButton(map, "Dash", "<Keyboard>/l", "<Gamepad>/rightTrigger");
            AddButton(map, "Run", "<Keyboard>/leftCtrl", "<Gamepad>/leftTrigger");
            AddButton(map, "Attack", "<Keyboard>/j", "<Gamepad>/buttonWest");
            AddButton(map, "Skill", "<Keyboard>/k", "<Gamepad>/buttonNorth");
            AddButton(map, "Change", "<Keyboard>/leftShift", "<Gamepad>/rightShoulder");
            AddButton(map, "Grapple", "<Keyboard>/i", "<Gamepad>/leftShoulder");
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
