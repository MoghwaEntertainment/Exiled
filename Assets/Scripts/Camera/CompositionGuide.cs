using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 화면 구성 가이드 + 디버그 HUD (Game 뷰에 그려짐)
    ///  F1 : 가이드 (바닥 20% 라인 / 캐릭터 기준 박스 8% x 15%)
    ///  F2 : HUD (상태, 실측 점프 높이 / 대시 거리, 조작법)
    /// </summary>
    public class CompositionGuide : MonoBehaviour
    {
        public CameraFraming framing;
        public PlayerController player;
        public PlayerCombat combat;
        public bool showGuide = true;
        public bool showHud = true;
        public Color guideColor = new Color(1f, 0.85f, 0.2f, 0.9f);

        GUIStyle style;
        readonly StringBuilder sb = new StringBuilder(1024);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) showGuide = !showGuide;
            if (kb.f2Key.wasPressedThisFrame) showHud = !showHud;
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { richText = false, wordWrap = false };
            }
            float scale = Screen.height / 1080f;
            style.fontSize = Mathf.Max(10, Mathf.RoundToInt(17f * scale));

            if (showGuide && framing != null) DrawGuide(scale);
            if (showHud && player != null) DrawHud(scale);
        }

        void DrawGuide(float scale)
        {
            float w = Screen.width, h = Screen.height;
            float t = Mathf.Max(1f, 2f * scale);

            // 바닥 라인 (아래에서 20%)
            float floorY = h * (1f - framing.floorScreenHeight);
            DrawRect(new Rect(0f, floorY - t * 0.5f, w, t), guideColor);
            Label(new Rect(8f, floorY - 26f * scale, 600f * scale, 24f * scale),
                $"바닥 {framing.floorScreenHeight * 100f:0}%  (4K: {2160f * framing.floorScreenHeight:0}px)", guideColor);

            // 캐릭터 기준 박스 (발 중심)
            if (player == null) return;
            Camera cam = framing.Cam;
            Vector3 sp = cam.WorldToScreenPoint(player.transform.position);
            if (sp.z < 0f) return;
            float bw = w * framing.characterScreenWidth;
            float bh = h * framing.characterScreenHeight;
            var box = new Rect(sp.x - bw * 0.5f, h - sp.y - bh, bw, bh);
            DrawOutline(box, t, guideColor);
            Label(new Rect(box.x, box.y - 24f * scale, 600f * scale, 24f * scale),
                $"{framing.characterScreenWidth * 100f:0}% x {framing.characterScreenHeight * 100f:0}%  (4K: {3840f * framing.characterScreenWidth:0.#} x {2160f * framing.characterScreenHeight:0}px)",
                guideColor);
        }

        void DrawHud(float scale)
        {
            sb.Clear();
            sb.AppendLine("[F1] 화면 구성 가이드   [F2] HUD");
            sb.Append("상태: ").Append(player.State)
              .Append("   지상: ").Append(player.IsGrounded ? "O" : "X")
              .Append("   벽: ").Append(player.IsWallSliding ? "슬라이드" : (player.WallDirection != 0 ? "접촉" : "-"))
              .Append("   달리기: ").Append(player.IsRunning ? "O" : "X").AppendLine();
            Vector2 v = player.Velocity;
            sb.Append("속도: ").Append(v.x.ToString("0.00")).Append(", ").Append(v.y.ToString("0.00")).AppendLine();
            sb.Append("실측 점프 높이: ").Append(player.LastJumpHeight.ToString("0.00")).AppendLine(" m");
            sb.Append("실측 대시: ").Append(player.LastDashDistance.ToString("0.00"))
              .Append(" m   공중 대시: ").Append(player.LastAirDashDistance.ToString("0.00"))
              .Append(" m   돌진: ").Append(player.LastRushDistance.ToString("0.00")).AppendLine(" m");
            if (player.stats != null)
            {
                sb.Append("공중 사용: 이단 점프 ").Append(player.AirJumpsUsed).Append('/').Append(player.stats.airJumps)
                  .Append("   공중 대시 ").Append(player.AirDashesUsed).Append('/').Append(player.stats.airDashes).AppendLine();
            }
            if (combat != null)
            {
                sb.Append("행동: ").Append(combat.LastActionName).AppendLine();
                if (combat.IsCharging)
                    sb.Append("차지: ").Append((combat.ChargeRatio * 100f).ToString("0")).AppendLine("%");
            }
            if (framing != null)
            {
                sb.Append("카메라 ortho size ").Append(framing.OrthoSize.ToString("0.00"))
                  .Append("  (캐릭터 ").Append(framing.characterHeight.ToString("0.0")).Append("m = 화면 ")
                  .Append((framing.characterScreenHeight * 100f).ToString("0")).AppendLine("%)");
            }
            sb.AppendLine();
            GameInput gi = player.input;
            if (gi != null && gi.Map != null)
            {
                // 현재 키 배치를 그대로 보여줌 (환경설정에서 바꾸면 같이 바뀜)
                const string pad = GameInput.GamepadGroup;
                sb.Append("이동 ").Append(gi.MoveKeyNames())
                  .Append(" · 점프 ").Append(GameInput.KeyName(gi.Jump))
                  .Append(" · 대시 ").Append(GameInput.KeyName(gi.Dash))
                  .Append(" · 달리기 ").Append(GameInput.KeyName(gi.Run)).AppendLine(" 홀드(또는 대시 홀드)");
                sb.Append("공격 ").Append(GameInput.KeyName(gi.Attack))
                  .Append(" · 스킬 ").Append(GameInput.KeyName(gi.Skill))
                  .Append(" · 체인지 ").Append(GameInput.KeyName(gi.Change)).Append(" 홀드")
                  .Append(" · 갈고리 ").Append(GameInput.KeyName(gi.Grapple)).AppendLine();
                sb.AppendLine("체인지+공격 = 창 돌진(불)   체인지+스킬 = 망치(전기) 탭/홀드 차지/위+ 슈퍼 점프");
                sb.Append("패드: 점프 ").Append(GameInput.KeyName(gi.Jump, pad))
                  .Append(" · 공격 ").Append(GameInput.KeyName(gi.Attack, pad))
                  .Append(" · 스킬 ").Append(GameInput.KeyName(gi.Skill, pad))
                  .Append(" · 대시 ").Append(GameInput.KeyName(gi.Dash, pad))
                  .Append(" · 달리기 ").Append(GameInput.KeyName(gi.Run, pad))
                  .Append(" · 체인지 ").Append(GameInput.KeyName(gi.Change, pad))
                  .Append(" · 갈고리 ").Append(GameInput.KeyName(gi.Grapple, pad)).AppendLine();
            }
            sb.AppendLine("[Esc / 패드 Start] 환경설정 — 키 배치 변경");

            string text = sb.ToString();
            var content = new GUIContent(text);
            Vector2 size = style.CalcSize(content);
            var rect = new Rect(10f * scale, 10f * scale, size.x + 20f * scale, size.y + 16f * scale);
            DrawRect(rect, new Color(0f, 0f, 0f, 0.55f));
            Label(new Rect(rect.x + 10f * scale, rect.y + 8f * scale, size.x, size.y), text, Color.white);
        }

        void Label(Rect r, string text, Color c)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        static void DrawRect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void DrawOutline(Rect r, float t, Color c)
        {
            DrawRect(new Rect(r.x, r.y, r.width, t), c);
            DrawRect(new Rect(r.x, r.yMax - t, r.width, t), c);
            DrawRect(new Rect(r.x, r.y, t, r.height), c);
            DrawRect(new Rect(r.xMax - t, r.y, t, r.height), c);
        }
    }
}
