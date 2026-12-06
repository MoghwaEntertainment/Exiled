using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 환경설정 — 키 배치 변경 (IMGUI 임시 UI. 저장/충돌 처리 로직은 InputBindingStore + 여기 함수들이라 정식 UI로 옮기기 쉬움)
    ///  일시정지 > 설정 > 게임 설정 > 키 배치 에서 연다 (PauseMenu). 닫으면 일시정지 화면으로 돌아감
    ///  Esc / 패드 B : 닫기.  openWithEscape 를 켜면 예전처럼 Esc / 패드 Start 로 바로 열고 닫음
    ///  칸 클릭 → 새 키 누르기 (Esc 취소). 이미 다른 동작에 쓰는 키면 서로 바꾼다.
    ///  '기본' : 그 칸만 기본값으로,  '전체 초기화' : 전부 기본값으로
    /// 바꾼 키는 즉시 PlayerPrefs 에 저장되고 다음 실행 때도 유지된다.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        public GameInput input;
        [Tooltip("켜면 Esc / 패드 Start 로 바로 열고 닫음 (일시정지 메뉴 없이 쓸 때). 기본은 일시정지 메뉴에서 연다")]
        public bool openWithEscape = false;

        public bool IsOpen { get; private set; }
        public bool IsRebinding => rebindOp != null || pendingRow >= 0;
        /// <summary>일시정지 메뉴에서 연 경우 true — 닫아도 게임 시간 · 입력은 일시정지 메뉴가 관리</summary>
        public bool IsEmbedded { get; private set; }

        System.Action onEmbeddedClosed;

        struct Row
        {
            public readonly string label, action, part, padText;

            public Row(string label, string action, string part = null, string padText = null)
            {
                this.label = label;
                this.action = action;
                this.part = part;
                this.padText = padText;
            }
        }

        // padText 가 있으면 패드 칸은 고정 표시 (이동 = 스틱)
        static readonly Row[] Rows =
        {
            new Row("이동 (위)", "Move", "up", "좌스틱 / D패드"),
            new Row("이동 (아래)", "Move", "down", ""),
            new Row("이동 (왼쪽)", "Move", "left", ""),
            new Row("이동 (오른쪽)", "Move", "right", ""),
            new Row("점프", "Jump"),
            new Row("돌진 (홀드 = 달리기)", "Dash"),
            new Row("공격", "Attack"),
            new Row("전투 스킬 (그대로 / ↑ / ↓)", "Skill"),
            new Row("교체 스킬 (방향 / 홀드)", "Swap"),
        };

        InputActionRebindingExtensions.RebindingOperation rebindOp;
        InputAction rebindAction;
        int rebindIndex = -1;
        string rebindGroup;
        string rebindOldPath;
        string rebindLabel;

        int pendingRow = -1;
        string pendingGroup;
        float pendingAt;

        int blockToggleUntilFrame;
        float savedTimeScale = 1f;
        string message;
        float messageUntil;

        GUIStyle titleStyle, headerStyle, labelStyle, hintStyle, buttonStyle, smallButtonStyle, overlayStyle;
        int styleBaseSize = -1;

        void Start()
        {
            if (input == null) input = GetComponent<GameInput>();
            if (input == null) input = GetComponentInParent<GameInput>();
        }

        void OnDisable()
        {
            CancelRebind();
            if (IsOpen) Close();
        }

        void Update()
        {
            if (input == null || input.Map == null) return;

            if (!IsRebinding && Time.frameCount > blockToggleUntilFrame)
            {
                if (IsOpen && IsEmbedded)
                {
                    if (BackPressed()) Close();
                }
                else if (openWithEscape && TogglePressed())
                {
                    if (IsOpen) Close();
                    else Open();
                }
            }

            // 메뉴 클릭(마우스 버튼)이 새 키로 잡히지 않게 살짝 늦게 듣기 시작
            if (rebindOp == null && pendingRow >= 0 && Time.unscaledTime >= pendingAt)
            {
                int row = pendingRow;
                pendingRow = -1;
                BeginRebind(row, pendingGroup);
            }
        }

        static bool TogglePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            return pad != null && pad.startButton.wasPressedThisFrame;
        }

        // 일시정지 메뉴에서 연 경우: Esc 또는 '뒤로'(X / 패드 B) 로 닫기
        bool BackPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            return input != null && input.Cancel != null && input.Cancel.WasPressedThisFrame();
        }

        public void Open()
        {
            if (IsOpen || input == null) return;
            IsOpen = true;
            IsEmbedded = false;
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            input.SetGameplayEnabled(false);
        }

        /// <summary>일시정지 메뉴 위에 연다. 시간 · 게임 입력은 건드리지 않음. 닫히면 onClosed 호출</summary>
        public void OpenFromMenu(System.Action onClosed)
        {
            if (IsOpen || input == null) return;
            IsOpen = true;
            IsEmbedded = true;
            onEmbeddedClosed = onClosed;
            blockToggleUntilFrame = Time.frameCount + 1; // 연 버튼 입력으로 바로 닫히지 않게
        }

        public void Close()
        {
            if (!IsOpen) return;
            CancelRebind();
            pendingRow = -1;
            IsOpen = false;
            if (IsEmbedded)
            {
                IsEmbedded = false;
                if (input != null)
                {
                    InputBindingStore.Save(input.Asset);
                    input.SetGameplayEnabled(false); // 리바인드가 게임 입력을 건드렸어도 일시정지 상태 유지
                }
                System.Action callback = onEmbeddedClosed;
                onEmbeddedClosed = null;
                callback?.Invoke();
                return;
            }
            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            if (input != null)
            {
                InputBindingStore.Save(input.Asset);
                input.SetGameplayEnabled(true);
            }
        }

        // ───────────────────────── 리바인드 ─────────────────────────

        void BeginRebind(int rowIndex, string group)
        {
            Row row = Rows[rowIndex];
            InputAction action = input.Map.FindAction(row.action);
            int index = GameInput.FindBindingIndex(action, group, row.part);
            if (index < 0)
            {
                ShowMessage("바꿀 바인딩을 찾지 못했습니다.");
                return;
            }

            input.SetGameplayEnabled(false); // 리바인드 중에는 액션이 꺼져 있어야 함
            rebindAction = action;
            rebindIndex = index;
            rebindGroup = group;
            rebindLabel = row.label;
            rebindOldPath = action.bindings[index].effectivePath;

            var op = action.PerformInteractiveRebinding(index)
                .WithCancelingThrough("<Keyboard>/escape")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithControlsExcluding("<Keyboard>/f1")
                .WithControlsExcluding("<Keyboard>/f2")
                .WithControlsExcluding("<Keyboard>/f3")
                .WithControlsExcluding("<Keyboard>/f4")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithControlsExcluding("<Mouse>/scroll/*")
                .WithControlsExcluding("<Gamepad>/start")
                .WithControlsExcluding("<Gamepad>/select")
                .WithControlsExcluding("<Gamepad>/leftStick")
                .WithControlsExcluding("<Gamepad>/leftStick/*")
                .WithControlsExcluding("<Gamepad>/rightStick")
                .WithControlsExcluding("<Gamepad>/rightStick/*")
                .OnMatchWaitForAnother(0.08f)
                .OnComplete(_ => FinishRebind(true))
                .OnCancel(_ => FinishRebind(false));

            if (group == GameInput.GamepadGroup)
                op.WithControlsHavingToMatchPath("<Gamepad>");
            else
                op.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");

            rebindOp = op;
            op.Start();
        }

        void FinishRebind(bool completed)
        {
            var op = rebindOp;
            rebindOp = null;
            blockToggleUntilFrame = Time.frameCount + 1; // 취소용 Esc 가 메뉴까지 닫지 않게

            if (completed && rebindAction != null && rebindIndex >= 0)
            {
                InputBinding b = rebindAction.bindings[rebindIndex];
                string newPath = b.effectivePath;
                if (SamePath(newPath, b.path)) rebindAction.RemoveBindingOverride(rebindIndex); // 기본값과 같으면 오버라이드 제거

                string swapped = ResolveConflict(rebindAction, rebindIndex, rebindGroup, newPath, rebindOldPath);
                InputBindingStore.Save(input.Asset);
                input.NotifyBindingsChanged();

                string key = HumanReadable(newPath);
                ShowMessage(swapped != null
                    ? $"{rebindLabel} → {key}   ({swapped}에서 쓰던 키라 서로 바꿨습니다)"
                    : $"{rebindLabel} → {key}");
            }

            rebindAction = null;
            rebindIndex = -1;
            op?.Dispose();
        }

        void CancelRebind()
        {
            pendingRow = -1;
            if (rebindOp != null) rebindOp.Cancel(); // OnCancel → FinishRebind(false)
        }

        /// <summary>같은 장치 그룹에서 newPath 를 이미 쓰는 칸이 있으면 그 칸에 oldPath 를 준다. 바꾼 칸 이름 반환</summary>
        string ResolveConflict(InputAction changedAction, int changedIndex, string group, string newPath, string oldPath)
        {
            if (string.IsNullOrEmpty(newPath) || SamePath(newPath, oldPath)) return null;
            for (int r = 0; r < Rows.Length; r++)
            {
                InputAction a = input.Map.FindAction(Rows[r].action);
                int i = GameInput.FindBindingIndex(a, group, Rows[r].part);
                if (i < 0 || (a == changedAction && i == changedIndex)) continue;
                if (!SamePath(a.bindings[i].effectivePath, newPath)) continue;

                if (SamePath(a.bindings[i].path, oldPath)) a.RemoveBindingOverride(i);
                else a.ApplyBindingOverride(i, oldPath);
                return Rows[r].label;
            }
            return null;
        }

        void ResetBinding(InputAction action, int index, string group, string label)
        {
            string oldPath = action.bindings[index].effectivePath;
            action.RemoveBindingOverride(index);
            string newPath = action.bindings[index].effectivePath;
            string swapped = ResolveConflict(action, index, group, newPath, oldPath);
            InputBindingStore.Save(input.Asset);
            input.NotifyBindingsChanged();
            ShowMessage(swapped != null
                ? $"{label} 기본값({HumanReadable(newPath)})으로 — {swapped}와 서로 바꿨습니다"
                : $"{label} 기본값({HumanReadable(newPath)})으로 되돌렸습니다");
        }

        void ResetAll()
        {
            InputBindingStore.ResetAll(input.Asset);
            input.NotifyBindingsChanged();
            ShowMessage("모든 키를 기본값으로 되돌렸습니다.");
        }

        static bool SamePath(string a, string b) => string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);

        static string HumanReadable(string path) =>
            string.IsNullOrEmpty(path) ? "(없음)" : InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);

        void ShowMessage(string text)
        {
            message = text;
            messageUntil = Time.unscaledTime + 5f;
        }

        // ───────────────────────── 화면 ─────────────────────────

        void OnGUI()
        {
            if (!IsOpen || input == null || input.Map == null) return;
            GUI.depth = -200; // HUD · 일시정지 메뉴 위에 그림

            float s = Mathf.Max(0.5f, Screen.height / 1080f);
            EnsureStyles(s);

            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.6f));

            float rowH = 38f * s;
            float labelW = 210f * s, cellW = 250f * s, resetW = 70f * s, gap = 16f * s;
            float width = labelW + (cellW + resetW) * 2f + gap + 48f * s;
            float height = (140f + Rows.Length * 44f + 110f) * s;
            var panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            DrawRect(panel, new Color(0.08f, 0.09f, 0.12f, 0.97f));

            bool busy = IsRebinding;

            GUILayout.BeginArea(new Rect(panel.x + 24f * s, panel.y + 18f * s, panel.width - 48f * s, panel.height - 36f * s));
            GUILayout.Label("환경설정 — 키 배치", titleStyle);
            GUILayout.Label("칸을 클릭하고 새 키를 누르세요 (Esc 취소). 이미 쓰는 키면 서로 바뀝니다. 바꾸면 바로 저장됩니다.", hintStyle);
            GUILayout.Space(8f * s);

            GUILayout.BeginHorizontal();
            GUILayout.Label("동작", headerStyle, GUILayout.Width(labelW));
            GUILayout.Label("키보드 / 마우스", headerStyle, GUILayout.Width(cellW + resetW + gap));
            GUILayout.Label("게임패드", headerStyle, GUILayout.Width(cellW + resetW));
            GUILayout.EndHorizontal();

            for (int r = 0; r < Rows.Length; r++)
            {
                GUILayout.BeginHorizontal(GUILayout.Height(rowH));
                GUILayout.Label(Rows[r].label, labelStyle, GUILayout.Width(labelW), GUILayout.Height(rowH));
                Cell(r, GameInput.KeyboardGroup, cellW, resetW, rowH, busy);
                GUILayout.Space(gap);
                Cell(r, GameInput.GamepadGroup, cellW, resetW, rowH, busy);
                GUILayout.EndHorizontal();
            }

            GUILayout.FlexibleSpace();
            bool showMsg = !string.IsNullOrEmpty(message) && Time.unscaledTime < messageUntil;
            GUILayout.Label(showMsg ? message : " ", hintStyle);

            GUILayout.BeginHorizontal();
            GUI.enabled = !busy;
            if (GUILayout.Button("전체 초기화", buttonStyle, GUILayout.Width(200f * s), GUILayout.Height(rowH))) ResetAll();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(IsEmbedded ? "뒤로 (Esc / B)" : "닫기 (Esc)", buttonStyle, GUILayout.Width(200f * s), GUILayout.Height(rowH))) Close();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            if (busy)
            {
                string group = rebindOp != null ? rebindGroup : pendingGroup;
                string device = group == GameInput.GamepadGroup ? "게임패드 버튼" : "키보드 키 또는 마우스 버튼";
                var box = new Rect(panel.x, panel.y - 64f * s, panel.width, 52f * s);
                DrawRect(box, new Color(0.95f, 0.75f, 0.2f, 0.97f));
                GUI.Label(box, $"[{rebindLabel}]  새 {device}을 누르세요   ·   Esc 취소", overlayStyle);
            }
        }

        void Cell(int r, string group, float cellW, float resetW, float h, bool busy)
        {
            Row row = Rows[r];
            if (group == GameInput.GamepadGroup && row.padText != null)
            {
                GUILayout.Label(row.padText, labelStyle, GUILayout.Width(cellW + resetW), GUILayout.Height(h));
                return;
            }

            InputAction action = input.Map.FindAction(row.action);
            int index = GameInput.FindBindingIndex(action, group, row.part);
            string text = index >= 0 ? action.GetBindingDisplayString(index) : "(없음)";
            if (string.IsNullOrEmpty(text)) text = "(없음)";

            bool listening = (rebindOp != null && rebindAction == action && rebindIndex == index) ||
                             (pendingRow == r && pendingGroup == group);
            if (listening) text = "...";

            GUI.enabled = !busy && index >= 0;
            if (GUILayout.Button(text, buttonStyle, GUILayout.Width(cellW), GUILayout.Height(h)))
            {
                pendingRow = r;
                pendingGroup = group;
                pendingAt = Time.unscaledTime + 0.15f;
                rebindLabel = row.label;
            }

            bool overridden = index >= 0 && !string.IsNullOrEmpty(action.bindings[index].overridePath);
            GUI.enabled = !busy && overridden;
            if (GUILayout.Button(overridden ? "기본" : " ", smallButtonStyle, GUILayout.Width(resetW), GUILayout.Height(h)))
                ResetBinding(action, index, group, row.label);
            GUI.enabled = true;
        }

        void EnsureStyles(float s)
        {
            int baseSize = Mathf.RoundToInt(18f * s);
            if (titleStyle != null && styleBaseSize == baseSize) return;
            styleBaseSize = baseSize;

            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(28f * s), fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = Color.white;
            headerStyle = new GUIStyle(GUI.skin.label) { fontSize = baseSize, fontStyle = FontStyle.Bold };
            headerStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = baseSize, alignment = TextAnchor.MiddleLeft };
            labelStyle.normal.textColor = Color.white;
            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(16f * s), wordWrap = true };
            hintStyle.normal.textColor = new Color(0.8f, 0.85f, 0.9f);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = baseSize };
            smallButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(15f * s) };
            overlayStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(20f * s),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
            overlayStyle.normal.textColor = Color.black;
        }

        static void DrawRect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
