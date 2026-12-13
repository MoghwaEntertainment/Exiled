using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 화면 구성 가이드 + 디버그 HUD (Game 뷰에 그려짐)
    ///  F1 : 가이드 (바닥 13.3% 라인 / 가로 4:6 라인 / 캐릭터 기준 박스 6.25% x 16.7%) — 디버그 모드(`)가 켜져 있을 때만 보임.
    ///       디버그 모드가 꺼진 상태에서 누르면 디버그 모드를 켜고 가이드를 보여줌
    ///  F2 : 디버그 HUD (상태, 실측 점프 높이 / 대시 거리, 조작법, 단축키 — F10 몬스터 소환 패널 포함) — 가상 UI(F3)가 켜져 있으면 그 아래에 그린다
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
            if (kb.f1Key.wasPressedThisFrame)
            {
                if (DebugMode.On) showGuide = !showGuide;
                else
                {
                    DebugMode.Set(true);
                    showGuide = true;
                }
            }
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

            if (showGuide && DebugMode.On && framing != null) DrawGuide(scale);
            if (showHud && player != null) DrawHud(scale);
        }

        void DrawGuide(float scale)
        {
            float w = Screen.width, h = Screen.height;
            float t = Mathf.Max(1f, 2f * scale);

            // 바닥 라인
            float floorY = h * (1f - framing.floorScreenHeight);
            DrawRect(new Rect(0f, floorY - t * 0.5f, w, t), guideColor);
            Label(new Rect(8f, floorY - 26f * scale, 600f * scale, 24f * scale),
                $"바닥 {framing.floorScreenHeight * 100f:0.#}%  (4K: {2160f * framing.floorScreenHeight:0}px)", guideColor);

            // 가로 위치 라인 (오른쪽을 보면 4:6, 왼쪽을 보면 6:4)
            float ratio = player != null && player.Facing < 0 ? 1f - framing.horizontalRatio : framing.horizontalRatio;
            float lineX = w * ratio;
            DrawRect(new Rect(lineX - t * 0.5f, 0f, t, h), guideColor);
            Label(new Rect(lineX + 6f * scale, h * 0.5f, 400f * scale, 24f * scale),
                $"가로 {ratio * 10f:0.#} : {(1f - ratio) * 10f:0.#}", guideColor);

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
                $"{framing.characterScreenWidth * 100f:0.##}% x {framing.characterScreenHeight * 100f:0.#}%  (4K: {3840f * framing.characterScreenWidth:0.#} x {2160f * framing.characterScreenHeight:0}px)",
                guideColor);
        }

        void DrawHud(float scale)
        {
            sb.Clear();
            sb.Append("[F1] 화면 구성 가이드   [F2] 디버그 HUD   [F3] 가상 UI   [F4] 입력 표시   [F5/F6] 테스트 룸 이동   [F10] 몬스터 소환 ")
              .Append(MonsterTestPanel.Visible ? "ON" : "OFF").Append("   [")
              .Append(DebugMode.KeyLabel).Append("] 디버그 모드 (판정 · 캐릭터 박스 · 몬스터 시야) ").AppendLine(DebugMode.On ? "ON" : "OFF");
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
                sb.Append("무기: ").Append(PlayerCombat.WeaponName(combat.CurrentWeapon))
                  .Append("   행동: ").Append(combat.LastActionName).AppendLine();
                if (combat.IsCharging)
                    sb.Append("파쇄 모으기: ").Append((combat.ChargeRatio * 100f).ToString("0")).AppendLine("%");
            }
            if (framing != null)
            {
                sb.Append("카메라 ortho size ").Append(framing.OrthoSize.ToString("0.00"))
                  .Append("  (캐릭터 ").Append(framing.characterHeight.ToString("0.0")).Append("m = 화면 ")
                  .Append((framing.characterScreenHeight * 100f).ToString("0.#")).Append("%, 화면 가로 ")
                  .Append((framing.OrthoSize * 2f * 16f / 9f).ToString("0.#")).AppendLine("m)");
                MapCameraDirector d = framing.director;
                sb.Append("카메라 구역: ").Append(d != null && d.CurrentIndex != null ? d.CurrentIndex : "-")
                  .Append("   Offset ").Append(framing.CurrentOffset.x.ToString("0.0")).Append(", ").Append(framing.CurrentOffset.y.ToString("0.0"))
                  .Append("   X_Facing ").Append(framing.CurrentXFacing.ToString("0.0"))
                  .Append("   지연 ").Append(framing.CurrentLag.ToString("0.00")).Append(" / ").Append(framing.CurrentLagY.ToString("0.00")).Append(" m")
                  .Append("   세로 5:5 ").Append((framing.AirWeight * 100f).ToString("0")).Append('%')
                  .Append("   영역 경계 ").Append(framing.IsClamped ? "닿음" : "-")
                  .Append("   방향 전환 ").Append(framing.IsTurnPending ? "대기" : "-").AppendLine();
            }
            sb.AppendLine();
            GameInput gi = player.input;
            if (gi != null && gi.Map != null)
            {
                // 현재 키 배치를 그대로 보여줌 (환경설정에서 바꾸면 같이 바뀜)
                const string pad = GameInput.GamepadGroup;
                string skill = GameInput.KeyName(gi.Skill);
                sb.Append("이동 ").Append(gi.MoveKeyNames())
                  .Append(" · 점프 ").Append(GameInput.KeyName(gi.Jump))
                  .Append(" · 돌진 ").Append(GameInput.KeyName(gi.Dash)).Append(" (돌진 후 홀드 = 달리기: 방향키 없이도 보는 방향으로, 공중 돌진 후에도 유지 · 공중 = 공중 돌진)")
                  .AppendLine();
                string swap = GameInput.KeyName(gi.Swap);
                sb.Append("공격 ").Append(GameInput.KeyName(gi.Attack)).AppendLine(" (현재 무기, 공중 ↓ = 하단 쳐내기)");
                sb.Append("전투 스킬 ").Append(skill).Append(" / ↑+").Append(skill).Append(" / ↓+").Append(skill)
                  .AppendLine(" — 검: 파고베기 · 연환참 · 흘려베기 / 망치: 분쇄격 · 올려깨기 · 지면강타 / 창: 집중연격 · 꿰뚫기 · 물러찌르기");
                sb.Append("교체 스킬 ").Append(swap).Append(": ↑+").Append(swap).Append(" 슈퍼 점프(검) · ←→+").Append(swap)
                  .Append(" 창 돌진(불) · ").Append(swap).AppendLine(" 홀드 파쇄(망치, 전기) — 쓰면 그 무기로 바뀜");
                sb.Append("패드: 점프 ").Append(GameInput.KeyName(gi.Jump, pad))
                  .Append(" · 공격 ").Append(GameInput.KeyName(gi.Attack, pad))
                  .Append(" · 스킬 ").Append(GameInput.KeyName(gi.Skill, pad))
                  .Append(" · 돌진 ").Append(GameInput.KeyName(gi.Dash, pad))
                  .Append(" · 교체 ").Append(GameInput.KeyName(gi.Swap, pad)).AppendLine();
            }
            sb.AppendLine("[Esc / 패드 Start] 환경설정 — 키 배치 변경");

            string text = sb.ToString();
            var content = new GUIContent(text);
            Vector2 size = style.CalcSize(content);
            float top = 10f * scale + HudLayout.ReservedTopLeft;
            var rect = new Rect(10f * scale, top, size.x + 20f * scale, size.y + 16f * scale);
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
