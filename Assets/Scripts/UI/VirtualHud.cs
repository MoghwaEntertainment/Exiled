using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 가상 UI (임시 HUD) — 정식 UI를 만들기 전에 UI가 화면에서 차지할 자리를 확인하는 용도. IMGUI.
    ///  F3 : 가상 UI
    ///       좌상단 = 내 HP / 그 아래 FP(마나) / 버프 아이콘 칸 / 무기 아이콘 (무기가 바뀌면 2초 보였다 사라짐)
    ///       우상단 = 적 HP / 그 아래 적 버프 아이콘 칸 (오른쪽 정렬)
    ///  F4 : 입력 표시 (우하단) — 누르는 키가 켜짐. 영상 녹화용, 마지막으로 쓴 장치(키보드/패드) 키 이름으로 표시
    /// 체력·마나·버프·적은 아직 시스템이 없어서 아래 '자리 잡기용 값'으로 그린다.
    /// 배치는 1080p 기준 값(16:9 화면 시안 비율)이고 화면 높이에 맞춰 키운다 (4K = 2배). hudScale로 전체 크기 조절 (기본 0.6 = 시안의 60%).
    /// 좌상단에서 차지하는 높이는 HudLayout 에 알려 디버그 HUD(F2)가 그 아래에 그린다.
    /// </summary>
    public class VirtualHud : MonoBehaviour
    {
        [Tooltip("비워 두면 씬의 플레이어를 찾는다")]
        public PlayerController player;
        public PlayerCombat combat;
        public bool showHud = true;
        public bool showInput = false;
        [Tooltip("가상 UI(F3) 전체 크기 배율. 1 = 시안 크기 그대로 (입력 표시 F4는 따로)")]
        [Range(0.3f, 1.5f)] public float hudScale = 0.6f;

        [Header("무기 아이콘 — 무기가 바뀔 때만 잠깐 보임")]
        [Tooltip("무기가 바뀐 뒤 보이는 시간 (초, 사라지는 시간 포함)")]
        [Min(0f)] public float weaponShowTime = 2f;
        [Tooltip("끝에서 서서히 사라지는 시간 (초). 0이면 바로 사라짐")]
        [Min(0f)] public float weaponFadeTime = 0.25f;

        [Header("자리 잡기용 값 (체력·마나·버프·적 시스템 없음)")]
        [Min(1)] public int maxHealth = 5;
        [Min(0)] public int health = 5;
        [Min(1)] public int maxFp = 100;
        [Min(0)] public int fp = 100;
        [Tooltip("버프 아이콘 칸 미리보기 개수 (실제로는 버프에 걸렸을 때만 나옴)")]
        [Range(0, 8)] public int previewBuffs = 3;
        [Tooltip("적 HP 미리보기 (실제로는 적과 싸울 때만 나옴)")]
        public bool previewEnemy = true;
        [Min(1)] public int enemyMaxHealth = 100;
        [Min(0)] public int enemyHealth = 100;
        [Range(0, 8)] public int previewEnemyBuffs = 3;

        // 배치 (1080p 기준 px) — 시안: 화면 16:9, 바 가로 약 36.5%
        const float Margin = 45f, Top = 35f;
        const float BarW = 700f, BarH = 60f, BarGap = 9f, Border = 4f;
        const float BuffSize = 72f, BuffGap = 10f, RowGap = 20f;
        const float WeaponSize = 155f;

        static readonly Color HpColor = new Color(0.93f, 0.08f, 0.08f);
        static readonly Color FpColor = new Color(0.31f, 0.6f, 0.86f);
        static readonly Color FrameColor = new Color(0.04f, 0.15f, 0.21f);
        static readonly Color EmptyColor = new Color(0.12f, 0.12f, 0.14f, 0.85f);
        static readonly Color IconColor = new Color(0.09f, 0.38f, 0.53f);
        static readonly Color FireColor = new Color(1f, 0.55f, 0.15f);
        static readonly Color ElectricColor = new Color(0.4f, 0.9f, 1f);
        static readonly Color Ink = new Color(0.08f, 0.09f, 0.12f);
        static readonly Color Highlight = new Color(1f, 0.85f, 0.2f, 0.95f);

        GUIStyle textStyle;
        WeaponType shownWeapon = WeaponType.Sword;
        float weaponChangedAt = -100f;
        bool usingPad;

        GameInput GI => player != null ? player.input : null;

        void OnDisable() => HudLayout.ReservedTopLeft = 0f;

        void Update()
        {
            if (player == null) player = PlayerController.Main;
            if (combat == null && player != null) combat = player.GetComponent<PlayerCombat>();

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f3Key.wasPressedThisFrame) showHud = !showHud;
                if (kb.f4Key.wasPressedThisFrame) showInput = !showInput;
            }

            // 무기가 바뀐 순간부터 weaponShowTime 동안 아이콘 표시 (일시정지 중에는 멈춤)
            if (combat != null && combat.CurrentWeapon != shownWeapon)
            {
                shownWeapon = combat.CurrentWeapon;
                weaponChangedAt = Time.time;
            }

            TrackDevice();
        }

        // 마지막으로 입력이 들어온 장치로 키 이름을 바꿔 보여준다
        void TrackDevice()
        {
            GameInput gi = GI;
            if (gi == null || gi.Map == null) return;
            foreach (InputAction a in gi.Map.actions)
            {
                if (!a.WasPerformedThisFrame()) continue;
                InputControl c = a.activeControl;
                if (c != null) usingPad = c.device is Gamepad;
            }
        }

        void OnGUI()
        {
            if (textStyle == null)
                textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, richText = false };
            GUI.depth = 10; // 디버그 HUD / 환경설정보다 뒤

            float s = Screen.height / 1080f;
            HudLayout.ReservedTopLeft = 0f;
            if (showHud)
            {
                float hs = s * hudScale;
                DrawPlayerColumn(hs);
                if (previewEnemy) DrawEnemyColumn(hs);
            }
            if (showInput && GI != null && GI.Map != null) DrawInput(s);
        }

        // ───────────────────────── 좌상단: 내 HP / FP / 버프 / 무기 ─────────────────────────

        void DrawPlayerColumn(float s)
        {
            float x = Margin * s;
            float y = Top * s;

            DrawBar(new Rect(x, y, BarW * s, BarH * s), Ratio(health, maxHealth), HpColor, "HP", s);
            y += (BarH + BarGap) * s;
            DrawBar(new Rect(x, y, BarW * s, BarH * s), Ratio(fp, maxFp), FpColor, "FP", s);
            y += (BarH + RowGap) * s;

            DrawBuffRow(x, y, previewBuffs, false, s);
            y += (BuffSize + RowGap) * s;

            float alpha = WeaponAlpha();
            if (alpha > 0f && combat != null) DrawWeaponIcon(new Rect(x, y, WeaponSize * s, WeaponSize * s), alpha, s);

            // 무기 아이콘이 보였다 사라져도 디버그 HUD가 들썩이지 않도록 아이콘 자리까지 항상 잡는다
            HudLayout.ReservedTopLeft = y + (WeaponSize + 10f) * s;
        }

        float WeaponAlpha()
        {
            float t = Time.time - weaponChangedAt;
            if (t < 0f || t >= weaponShowTime) return 0f;
            float fade = Mathf.Min(weaponFadeTime, weaponShowTime);
            float fadeStart = weaponShowTime - fade;
            return t <= fadeStart || fade <= 0f ? 1f : 1f - (t - fadeStart) / fade;
        }

        void DrawWeaponIcon(Rect r, float alpha, float s)
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            WeaponType w = combat.CurrentWeapon;
            DrawRect(Grow(r, Border * s), FrameColor);
            DrawRect(r, IconColor);

            Element e = combat.stats != null ? combat.stats.ElementOf(w) : Element.None;
            string element = ElementName(e);
            if (element != null)
            {
                // 원소는 아래 띠 색 + 글자 (투명도는 GUI.color로 한꺼번에)
                float band = r.height * 0.22f;
                DrawRect(new Rect(r.x, r.yMax - band, r.width, band), e == Element.Fire ? FireColor : ElectricColor);
                Text(new Rect(r.x, r.yMax - band, r.width, band), element, 18f * s, Ink, true);
                Text(new Rect(r.x, r.y, r.width, r.height - band), PlayerCombat.WeaponName(w), 44f * s, Color.white, true);
            }
            else
            {
                Text(r, PlayerCombat.WeaponName(w), 44f * s, Color.white, true);
            }

            GUI.color = old;
        }

        // ───────────────────────── 우상단: 적 HP / 버프 ─────────────────────────

        void DrawEnemyColumn(float s)
        {
            float right = Screen.width - Margin * s;
            float y = Top * s;
            DrawBar(new Rect(right - BarW * s, y, BarW * s, BarH * s), Ratio(enemyHealth, enemyMaxHealth), HpColor, "적 HP", s);
            y += (BarH + BarGap + 5f) * s;
            DrawBuffRow(right, y, previewEnemyBuffs, true, s);
        }

        // ───────────────────────── 공용 ─────────────────────────

        static float Ratio(int v, int max) => max <= 0 ? 0f : Mathf.Clamp01((float)v / max);

        void DrawBar(Rect r, float ratio, Color fill, string label, float s)
        {
            DrawRect(Grow(r, Border * s), FrameColor);
            DrawRect(r, EmptyColor);
            if (ratio > 0f) DrawRect(new Rect(r.x, r.y, r.width * ratio, r.height), fill);
            Text(r, label, 30f * s, Color.white, false);
        }

        /// <summary>버프 아이콘 칸. alignRight면 x가 줄의 오른쪽 끝</summary>
        void DrawBuffRow(float x, float y, int count, bool alignRight, float s)
        {
            float size = BuffSize * s, gap = BuffGap * s;
            for (int i = 0; i < count; i++)
            {
                float bx = alignRight ? x - size - i * (size + gap) : x + i * (size + gap);
                var r = new Rect(bx, y, size, size);
                DrawRect(Grow(r, Border * s), FrameColor);
                DrawRect(r, IconColor);
            }
        }

        static string ElementName(Element e)
        {
            switch (e)
            {
                case Element.Fire: return "불";
                case Element.Electric: return "전기";
                default: return null;
            }
        }

        // ───────────────────────── 우하단 입력 표시 ─────────────────────────

        string Group => usingPad ? GameInput.GamepadGroup : GameInput.KeyboardGroup;

        void DrawInput(float s)
        {
            GameInput gi = GI;
            Vector2 mv = gi.MoveDigital;
            const float arrow = 46f, gapA = 6f, keyW = 70f, keyH = 52f, gapK = 6f, between = 20f;
            float width = arrow * 3f + gapA * 2f + between + keyW * 5f + gapK * 4f;
            float height = arrow * 2f + gapA;
            float x0 = Screen.width / s - 24f - width;
            float y0 = Screen.height / s - 24f - height;

            ArrowKey(gi, "up", "↑", mv.y > 0f, x0 + arrow + gapA, y0, arrow, s);
            ArrowKey(gi, "left", "←", mv.x < 0f, x0, y0 + arrow + gapA, arrow, s);
            ArrowKey(gi, "down", "↓", mv.y < 0f, x0 + arrow + gapA, y0 + arrow + gapA, arrow, s);
            ArrowKey(gi, "right", "→", mv.x > 0f, x0 + (arrow + gapA) * 2f, y0 + arrow + gapA, arrow, s);

            float kx = x0 + arrow * 3f + gapA * 2f + between;
            float ky = y0 + height - keyH;
            ActionKey(gi.Attack, "공격", kx, ky, keyW, keyH, s); kx += keyW + gapK;
            ActionKey(gi.Jump, "점프", kx, ky, keyW, keyH, s); kx += keyW + gapK;
            ActionKey(gi.Dash, "돌진", kx, ky, keyW, keyH, s); kx += keyW + gapK;
            ActionKey(gi.Skill, "스킬", kx, ky, keyW, keyH, s); kx += keyW + gapK;
            ActionKey(gi.Grapple, "갈고리", kx, ky, keyW, keyH, s);
        }

        void ArrowKey(GameInput gi, string part, string glyph, bool pressed, float x, float y, float size, float s)
        {
            // 패드는 스틱/D패드라 방향 기호, 키보드는 바인딩된 키 이름 (방향키면 기호로 나옴)
            string label = usingPad ? glyph : GameInput.KeyName(gi.Move, GameInput.KeyboardGroup, part);
            var r = new Rect(x * s, y * s, size * s, size * s);
            KeyBox(r, pressed, s);
            Text(r, label, 20f * s, pressed ? Ink : Color.white, true);
        }

        void ActionKey(InputAction action, string name, float x, float y, float w, float h, float s)
        {
            bool pressed = action != null && action.IsPressed();
            var r = new Rect(x * s, y * s, w * s, h * s);
            KeyBox(r, pressed, s);
            Color tc = pressed ? Ink : Color.white;
            Text(new Rect(r.x, r.y + 3f * s, r.width, r.height * 0.55f), GameInput.KeyName(action, Group), 19f * s, tc, true);
            Text(new Rect(r.x, r.y + r.height * 0.55f, r.width, r.height * 0.4f), name, 12f * s, tc, false);
        }

        static void KeyBox(Rect r, bool pressed, float s)
        {
            DrawRect(Grow(r, 2f * s), new Color(1f, 1f, 1f, pressed ? 0.9f : 0.25f));
            DrawRect(r, pressed ? Highlight : new Color(0f, 0f, 0f, 0.6f));
        }

        // ───────────────────────── 그리기 도우미 ─────────────────────────

        /// <summary>글자도 GUI.color(투명도)가 곱해져서 나온다</summary>
        void Text(Rect r, string text, float size, Color color, bool bold)
        {
            textStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            textStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            textStyle.normal.textColor = color;
            GUI.Label(r, text, textStyle);
        }

        static Rect Grow(Rect r, float b) => new Rect(r.x - b, r.y - b, r.width + b * 2f, r.height + b * 2f);

        /// <summary>GUI.color(투명도)를 곱해서 그린다</summary>
        static void DrawRect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = new Color(c.r * old.r, c.g * old.g, c.b * old.b, c.a * old.a);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
