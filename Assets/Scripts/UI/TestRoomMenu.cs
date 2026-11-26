using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 테스트 룸 이동 (임시 IMGUI, 좌하단). 이동할 때 퇴장 → 입장 연출.
    ///  F5 / F6 : 룸 이동 (rooms 순서)   F7 : 사망 연출   F8 : 트리거 · 카메라 영역 초기화   F9 : 이 패널 숨기기
    /// 카메라 룸에서는 현재 구역의 MapCamera 세팅을 보여준다.
    /// </summary>
    public class TestRoomMenu : MonoBehaviour
    {
        [Serializable]
        public class Room
        {
            public string name;
            public Transform spawn;
            [Tooltip("카메라 구역 정보 표시")]
            public bool cameraRoom;
        }

        /// <summary>TestSceneBuilder 가 마지막으로 세팅한 버전. 낮으면 Play 할 때 자동으로 다시 세팅</summary>
        [HideInInspector] public int setupVersion;

        public PlayerController player;
        public MapCameraDirector director;
        public CameraFraming framing;
        public Room[] rooms;
        public bool show = true;

        int current;
        bool busy;
        GUIStyle buttonStyle, labelStyle, titleStyle;
        readonly StringBuilder sb = new StringBuilder(256);

        public int CurrentRoom => current;

        void Start()
        {
            current = NearestRoom();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || Time.timeScale <= 0f) return;
            if (kb.f5Key.wasPressedThisFrame) Go(0);
            if (kb.f6Key.wasPressedThisFrame) Go(1);
            if (kb.f7Key.wasPressedThisFrame) Death();
            if (kb.f8Key.wasPressedThisFrame) ResetTriggers();
            if (kb.f9Key.wasPressedThisFrame) show = !show;
        }

        public void Go(int index)
        {
            if (busy || player == null || rooms == null || index < 0 || index >= rooms.Length || rooms[index].spawn == null) return;
            busy = true;
            Vector2 target = rooms[index].spawn.position;
            ScreenFader.Transition(() =>
            {
                player.TeleportTo(target);
                current = index;
            }, () => busy = false);
        }

        public void Death()
        {
            if (busy || player == null) return;
            busy = true;
            Transform spawn = rooms != null && current < rooms.Length ? rooms[current].spawn : null;
            Vector2 target = spawn != null ? (Vector2)spawn.position : (Vector2)player.transform.position;
            ScreenFader.Death(() => player.TeleportTo(target), () => busy = false);
        }

        public void ResetTriggers()
        {
            if (director != null) director.ResetAll();
            else
            {
                GameTriggers.ClearAll();
                CameraArea.ActivateAll();
            }
        }

        int NearestRoom()
        {
            if (player == null || rooms == null) return 0;
            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i].spawn == null) continue;
                float d = Mathf.Abs(rooms[i].spawn.position.x - player.transform.position.x);
                if (d >= bestDist) continue;
                bestDist = d;
                best = i;
            }
            return best;
        }

        void OnGUI()
        {
            if (!show || rooms == null) return;
            GUI.depth = 5;
            float s = Screen.height / 1080f;
            if (buttonStyle == null)
            {
                buttonStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
                labelStyle = new GUIStyle(GUI.skin.label) { wordWrap = false, richText = false };
                titleStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            }
            buttonStyle.fontSize = labelStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(16f * s));
            titleStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(17f * s));
            buttonStyle.padding = new RectOffset(Mathf.RoundToInt(12f * s), 4, 2, 2);

            bool camRoom = current < rooms.Length && rooms[current].cameraRoom;
            string info = camRoom ? CameraInfo() : null;
            Vector2 infoSize = info != null ? labelStyle.CalcSize(new GUIContent(info)) : Vector2.zero;

            float pad = 10f * s, bh = 34f * s, gap = 6f * s, titleH = 26f * s;
            float w = Mathf.Max(340f * s, infoSize.x + pad * 2f);
            int buttons = rooms.Length + 2;
            float h = pad + titleH + buttons * (bh + gap) + (info != null ? infoSize.y + gap : 0f) + pad;
            var panel = new Rect(16f * s, Screen.height - 16f * s - h, w, h);

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = old;

            float x = panel.x + pad, y = panel.y + pad, bw = w - pad * 2f;
            GUI.Label(new Rect(x, y, bw, titleH), "테스트 룸   [F9] 숨기기", titleStyle);
            y += titleH;

            bool wasEnabled = GUI.enabled;
            GUI.enabled = !busy && Time.timeScale > 0f;
            for (int i = 0; i < rooms.Length; i++)
            {
                string mark = i == current ? "▶ " : "   ";
                string key = i < 2 ? $"  [F{5 + i}]" : "";
                if (GUI.Button(new Rect(x, y, bw, bh), mark + rooms[i].name + key, buttonStyle)) Go(i);
                y += bh + gap;
            }
            if (GUI.Button(new Rect(x, y, bw, bh), "   사망 연출 (암전 → 리스폰)  [F7]", buttonStyle)) Death();
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), "   트리거 · 카메라 영역 초기화  [F8]", buttonStyle)) ResetTriggers();
            y += bh + gap;
            GUI.enabled = wasEnabled;

            if (info != null) GUI.Label(new Rect(x, y, infoSize.x, infoSize.y), info, labelStyle);
        }

        string CameraInfo()
        {
            sb.Clear();
            if (director == null)
            {
                sb.Append("MapCameraDirector 없음");
                return sb.ToString();
            }
            MapCameraTable.Row row = director.CurrentRow;
            sb.Append("구역 Index: ").Append(director.CurrentIndex ?? "-");
            if (row != null) sb.Append(" (").Append(row.RoomTypeName).Append(')');
            else if (director.CurrentIndex != null) sb.Append("  — 테이블에 없음");
            sb.AppendLine();
            if (row != null)
            {
                sb.Append("Camera_Offset: X ").Append(row.offset.x.ToString("0.##")).Append(" · Y ").Append(row.offset.y.ToString("0.##"))
                  .Append(" · X_Facing ").Append(row.xFacing.ToString("0.##"));
                sb.AppendLine();
                sb.Append("Trigger_Index: ");
                if (row.HasTrigger) sb.Append(row.triggerIndex).Append(GameTriggers.Get(row.triggerIndex) ? " = TRUE" : " = FALSE");
                else sb.Append("0 (없음)");
                sb.AppendLine();
                sb.Append("CamArea_Index: ");
                if (row.HasArea) sb.Append(row.camAreaIndex).Append(CameraArea.IsRemoved(row.camAreaIndex) ? " (해제됨)" : " (적용 중)");
                else sb.Append("0 (기본 영역)");
                sb.AppendLine();
            }
            if (framing != null)
            {
                sb.Append("이동 지연: 가로 ").Append(framing.CurrentLag.ToString("0.00")).Append(" · 세로 ").Append(framing.CurrentLagY.ToString("0.00"))
                  .Append(" m / 최대 ").Append(framing.maxLag.ToString("0.#")).AppendLine(" m");
                sb.Append("세로 위치: 지상 → 5:5  ").Append((framing.AirWeight * 100f).ToString("0")).Append("%").AppendLine();
                sb.Append("카메라 영역: ").Append(director != null && director.CurrentArea != null ? director.CurrentArea.name : "없음")
                  .Append("   경계에 닿음: ").Append(framing.IsClamped ? "O" : "X")
                  .Append("   방향 전환 대기: ").Append(framing.IsTurnPending ? "O" : "X");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
