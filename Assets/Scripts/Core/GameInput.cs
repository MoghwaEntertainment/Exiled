using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 플레이어 입력.
    ///  - 기본 키: Assets/Resources/ExiledControls.inputactions (더블클릭 → Input Actions 창에서 편집)
    ///  - 플레이어가 바꾼 키: 일시정지 > 설정 > 게임 설정 > 키 배치 에서 변경 → PlayerPrefs 에 저장 (InputBindingStore)
    ///
    /// 기본 배치 (Player 맵)           키보드          패드
    ///  이동                           방향키          좌스틱 / D패드
    ///  점프                           X              A
    ///  돌진 (대시)                     C              LB      * 지상 돌진 후 누르고 있으면 달리기
    ///  공격                           Z              RB      * 현재 무기로 공격
    ///  전투 스킬                      A              RT      * 그대로 / ↑ / ↓ — 현재 무기의 스킬 3개 (PlayerCombat.Skills.cs)
    ///  교체 스킬                      S              LT      * ↑ 슈퍼 점프(검) / ←→ 창 돌진 / 홀드 파쇄(망치) — 쓰면 그 무기로 바뀜
    ///  갈고리                         -              -       * 미확정 — 지금은 키 없음
    ///
    /// 메뉴 (UI 맵 — 3주차 일시정지 기획서)
    ///  일시정지 열기 / 닫기            Enter          Start
    ///  퀵맵 (누르는 동안)              Tab            Select   * 누르는 동안 걷기만 가능 (WalkOnly)
    ///  탭 이전 / 다음                  Q / E          LB / RB
    ///  분류 이전 / 다음 · 맵 확대/축소   A / S          LT / RT
    ///  항목 이동                       방향키          십자키 · 왼스틱
    ///  선택 / 뒤로 / 기본값 복원        Z / X / C      A / B / Y
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameInput : MonoBehaviour
    {
        public const string KeyboardGroup = "Keyboard&Mouse";
        public const string GamepadGroup = "Gamepad";
        public const string DefaultResourcePath = "ExiledControls";

        [Tooltip("비워두면 Resources/ExiledControls.inputactions 를 사용")]
        public InputActionAsset actionsAsset;
        [Tooltip("같은 오브젝트에 키 배치 창(SettingsMenu)이 없으면 자동으로 붙임")]
        public bool addSettingsMenuIfMissing = true;
        [Tooltip("같은 오브젝트에 일시정지 메뉴(PauseMenu)가 없으면 자동으로 붙임 (Start / Enter)")]
        public bool addPauseMenuIfMissing = true;
        [Range(0.05f, 0.9f)] public float stickDeadZone = 0.35f;

        /// <summary>런타임 복제본 (원본 에셋을 건드리지 않음)</summary>
        public InputActionAsset Asset { get; private set; }
        /// <summary>게임 조작 (Player 맵)</summary>
        public InputActionMap Map { get; private set; }
        /// <summary>메뉴 조작 (UI 맵) — 일시정지 · 퀵맵. 게임 조작과 따로 항상 켜 둔다</summary>
        public InputActionMap UiMap { get; private set; }

        public InputAction Move { get; private set; }
        public InputAction Jump { get; private set; }
        public InputAction Dash { get; private set; }
        public InputAction Attack { get; private set; }
        /// <summary>전투 스킬 (A / RT) — 그대로 · ↑ · ↓ 로 현재 무기의 스킬 3개</summary>
        public InputAction Skill { get; private set; }
        /// <summary>교체 스킬 (S / LT) — ↑ 슈퍼 점프(검) · ←→ 창 돌진 · 홀드 파쇄(망치). 쓰면 그 무기로 바뀜</summary>
        public InputAction Swap { get; private set; }
        public InputAction Grapple { get; private set; }

        public InputAction Pause { get; private set; }
        public InputAction QuickMap { get; private set; }
        public InputAction TabPrev { get; private set; }
        public InputAction TabNext { get; private set; }
        public InputAction SubPrev { get; private set; }
        public InputAction SubNext { get; private set; }
        public InputAction Navigate { get; private set; }
        public InputAction Submit { get; private set; }
        public InputAction Cancel { get; private set; }
        public InputAction ResetDefault { get; private set; }

        /// <summary>원본 이동 벡터</summary>
        public Vector2 MoveRaw { get; private set; }
        /// <summary>축별 -1 / 0 / 1 로 디지털화한 이동 (걷기/달리기 2단 속도라 아날로그 불필요)</summary>
        public Vector2 MoveDigital { get; private set; }
        /// <summary>일시정지 · 키 배치 창이 열려 있으면 false</summary>
        public bool GameplayEnabled { get; private set; } = true;
        /// <summary>화면 전환 연출(입장 · 퇴장 · 사망) 중이면 true — 게임 입력을 받지 않음</summary>
        public bool InputBlocked { get; private set; }
        /// <summary>퀵맵을 누르고 있는 동안 true — 이동(걷기)만 받고 점프 · 돌진 · 공격 · 스킬 · 갈고리는 막음</summary>
        public bool WalkOnly { get; private set; }
        /// <summary>마지막으로 입력이 들어온 장치가 패드면 true (버튼 표기를 장치에 맞춰 바꿀 때)</summary>
        public bool UsingGamepad { get; private set; }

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
            Swap = Map.FindAction("Swap", true);
            Grapple = Map.FindAction("Grapple", true);

            UiMap = Asset.FindActionMap("UI", false);
            if (UiMap == null)
            {
                // 예전 에셋(UI 맵 없음)이 지정돼 있어도 메뉴가 동작하게 코드 기본값으로 추가
                Debug.LogWarning("[Exiled] 입력 에셋에 UI 맵이 없어 코드 기본값으로 메뉴 키를 만듭니다.");
                UiMap = AddUiMap(Asset);
            }
            Pause = UiMap.FindAction("Pause", true);
            QuickMap = UiMap.FindAction("QuickMap", true);
            TabPrev = UiMap.FindAction("TabPrev", true);
            TabNext = UiMap.FindAction("TabNext", true);
            SubPrev = UiMap.FindAction("SubPrev", true);
            SubNext = UiMap.FindAction("SubNext", true);
            Navigate = UiMap.FindAction("Navigate", true);
            Submit = UiMap.FindAction("Submit", true);
            Cancel = UiMap.FindAction("Cancel", true);
            ResetDefault = UiMap.FindAction("ResetDefault", true);

            InputBindingStore.Load(Asset);
            UsingGamepad = Gamepad.current != null;

            if (addSettingsMenuIfMissing && GetComponent<SettingsMenu>() == null)
                gameObject.AddComponent<SettingsMenu>().input = this;
            if (addPauseMenuIfMissing && GetComponent<PauseMenu>() == null)
                gameObject.AddComponent<PauseMenu>().input = this;
        }

        void OnEnable()
        {
            ApplyMapState();
            UiMap?.Enable();
        }

        void OnDisable()
        {
            Map?.Disable();
            UiMap?.Disable();
        }

        void OnDestroy()
        {
            if (Asset != null) Destroy(Asset);
        }

        void Update()
        {
            TrackDevice();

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

        // 마지막으로 눌린 장치 (키보드 ↔ 패드) — 버튼 표기용
        void TrackDevice()
        {
            if (Asset == null) return;
            foreach (InputActionMap m in Asset.actionMaps)
            {
                if (!m.enabled) continue;
                foreach (InputAction a in m.actions)
                {
                    if (!a.WasPerformedThisFrame()) continue;
                    InputControl c = a.activeControl;
                    if (c != null) UsingGamepad = c.device is Gamepad;
                }
            }
        }

        /// <summary>메뉴가 열려 있는 동안 게임 입력을 끈다 (리바인드할 때도 액션이 꺼져 있어야 함). 메뉴 입력(UI 맵)은 그대로</summary>
        public void SetGameplayEnabled(bool on)
        {
            GameplayEnabled = on;
            ApplyMapState();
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
            ApplyMapState();
        }

        /// <summary>퀵맵 홀드: 걷기만 허용 (시간은 흐름)</summary>
        public void SetWalkOnly(bool on)
        {
            if (WalkOnly == on) return;
            WalkOnly = on;
            ApplyMapState();
        }

        void ApplyMapState()
        {
            if (Map == null) return;
            if (GameplayEnabled && !InputBlocked && isActiveAndEnabled)
            {
                Map.Enable();
                if (WalkOnly)
                {
                    Jump.Disable();
                    Dash.Disable();
                    Attack.Disable();
                    Skill.Disable();
                    Swap.Disable();
                    Grapple.Disable();
                }
            }
            else
            {
                Map.Disable();
            }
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
            AddButton(map, "Swap", "<Keyboard>/s", "<Gamepad>/leftTrigger");
            map.AddAction("Grapple", InputActionType.Button); // 미확정 — 교체 스킬에 자리를 내주고 지금은 키 없음

            AddUiMap(asset);
            return asset;
        }

        static InputActionMap AddUiMap(InputActionAsset asset)
        {
            InputActionMap ui = asset.AddActionMap("UI");
            InputAction pause = AddButton(ui, "Pause", "<Keyboard>/enter", "<Gamepad>/start");
            pause.AddBinding("<Keyboard>/numpadEnter").WithGroup(KeyboardGroup);
            AddButton(ui, "QuickMap", "<Keyboard>/tab", "<Gamepad>/select");
            AddButton(ui, "TabPrev", "<Keyboard>/q", "<Gamepad>/leftShoulder");
            AddButton(ui, "TabNext", "<Keyboard>/e", "<Gamepad>/rightShoulder");
            AddButton(ui, "SubPrev", "<Keyboard>/a", "<Gamepad>/leftTrigger");
            AddButton(ui, "SubNext", "<Keyboard>/s", "<Gamepad>/rightTrigger");

            InputAction nav = ui.AddAction("Navigate", InputActionType.Value);
            nav.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow", KeyboardGroup).With("Down", "<Keyboard>/downArrow", KeyboardGroup)
                .With("Left", "<Keyboard>/leftArrow", KeyboardGroup).With("Right", "<Keyboard>/rightArrow", KeyboardGroup);
            nav.AddBinding("<Gamepad>/leftStick").WithGroup(GamepadGroup);
            nav.AddBinding("<Gamepad>/dpad").WithGroup(GamepadGroup);

            AddButton(ui, "Submit", "<Keyboard>/z", "<Gamepad>/buttonSouth");
            AddButton(ui, "Cancel", "<Keyboard>/x", "<Gamepad>/buttonEast");
            AddButton(ui, "ResetDefault", "<Keyboard>/c", "<Gamepad>/buttonNorth");
            return ui;
        }

        static InputAction AddButton(InputActionMap map, string name, string keyboard, string gamepad)
        {
            InputAction action = map.AddAction(name, InputActionType.Button);
            action.AddBinding(keyboard).WithGroup(KeyboardGroup);
            action.AddBinding(gamepad).WithGroup(GamepadGroup);
            return action;
        }
    }
}
