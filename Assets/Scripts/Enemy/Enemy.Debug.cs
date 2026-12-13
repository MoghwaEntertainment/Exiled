using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 몬스터 기록 · 표시 (테스트용).
    ///   기록: 받은 피해 · 타수 · 초당 피해(최근 5초) · 막은 타수 · 갑옷이 깎은 피해 · 스태거 게이지(Stagger_Endurance 마다 무너짐 +1) · 출혈 게이지(Bleed_Threshold 마다 발동 +1)
    ///         체력 · 출혈 피해는 아직 없다 — 숫자만 쌓는다
    ///   머리 위 글: 디버그 모드(`) 또는 몬스터 소환 패널(F10)이 켜져 있을 때 — 이름 · 모드 · 상태 · 스킬 단계 · 예고 막대 · 기록
    ///   도형: 디버그 모드에서만 — 시야(앞 반원 · 뒤 반원 / 전투 중 해제 거리 원), 시야 세 줄(초록 = 통과 · 빨강 = 막힘),
    ///         이동 한계(노랑 = 느려지는 거리, 빨강 = 최대 거리), 마지막으로 본 위치(수색), 공격 판정(예고 = 주황 테두리, 판정 = 빨강, BOTH 는 양쪽),
    ///         급강하 목표 지점, 엄폐물 위치
    /// 화면 그리기는 IMGUI 라 셰이더 · 머티리얼이 필요 없다.
    /// </summary>
    public partial class Enemy
    {
        const float DpsWindow = 5f;

        public float DamageTotal { get; private set; }
        public int HitsTaken { get; private set; }
        public int HitsBlocked { get; private set; }
        public float ArmorAbsorbed { get; private set; }
        public float StaggerGauge { get; private set; }
        public int StaggerBreaks { get; private set; }
        public float BleedGauge { get; private set; }
        public int BleedProcs { get; private set; }
        public string LastHitText { get; private set; } = "";

        readonly Queue<Vector2> recentDamage = new Queue<Vector2>(); // x = 시각, y = 피해
        readonly StringBuilder label = new StringBuilder();
        readonly List<SkillTable.Row> labelSkills = new List<SkillTable.Row>();
        readonly List<int> labelWeights = new List<int>();
        static GUIStyle labelStyle;

        /// <summary>최근 5초 초당 피해</summary>
        public float Dps
        {
            get
            {
                float sum = 0f;
                foreach (Vector2 d in recentDamage)
                    if (Time.time - d.x <= DpsWindow) sum += d.y;
                return sum / DpsWindow;
            }
        }

        void RecordHit(in HitInfo hit, float damage, float stagger, bool blocked, float armorCut)
        {
            if (blocked) HitsBlocked++;
            else
            {
                DamageTotal += damage;
                HitsTaken++;
                ArmorAbsorbed += armorCut;
                recentDamage.Enqueue(new Vector2(Time.time, damage));
            }
            while (recentDamage.Count > 0 && Time.time - recentDamage.Peek().x > DpsWindow) recentDamage.Dequeue();

            StaggerGauge += stagger;
            float endurance = Data.staggerEndurance;
            if (endurance > 0f)
                while (StaggerGauge >= endurance) { StaggerGauge -= endurance; StaggerBreaks++; }

            BleedGauge += hit.bleed;
            float threshold = Data.bleedThreshold;
            if (threshold > 0f)
                while (BleedGauge >= threshold) { BleedGauge -= threshold; BleedProcs++; }

            LastHitText = blocked ? $"{hit.weapon} 막음 (스태거 {stagger:0.##})"
                : $"{hit.weapon} {damage:0.##} (스태거 {stagger:0.##}, 출혈 {hit.bleed:0.##}{(armorCut > 0f ? $", 갑옷 -{armorCut:0.##}" : "")})";
        }

        /// <summary>기록 초기화 (소환 패널)</summary>
        public void ResetStats()
        {
            DamageTotal = 0f;
            HitsTaken = 0;
            HitsBlocked = 0;
            ArmorAbsorbed = 0f;
            StaggerGauge = 0f;
            StaggerBreaks = 0;
            BleedGauge = 0f;
            BleedProcs = 0;
            LastHitText = "";
            PlayerHits = 0;
            TimesParried = 0;
            recentDamage.Clear();
        }

        Color StateColor()
        {
            Color c;
            if (mode == MonsterAiMode.Dummy) c = baseColor;
            else
            {
                switch (State)
                {
                    case EnemyState.Combat: c = new Color(0.85f, 0.36f, 0.32f); break;
                    case EnemyState.Search: c = new Color(0.9f, 0.76f, 0.3f); break;
                    case EnemyState.Alert: c = new Color(0.95f, 0.56f, 0.22f); break;
                    case EnemyState.Return: c = new Color(0.42f, 0.6f, 0.9f); break;
                    default: c = baseColor; break;
                }
            }
            if (IsBroken) c = new Color(0.3f, 0.3f, 0.34f);
            else if (localTime < parriedUntil) c = new Color(0.62f, 0.32f, 0.82f);
            else if (ArmorActive) c = Color.Lerp(c, new Color(0.55f, 0.35f, 0.9f), 0.55f);
            else if (Guarding) c = Color.Lerp(c, new Color(0.35f, 0.75f, 1f), 0.5f);
            return c;
        }

        static string StateName(EnemyState s)
        {
            switch (s)
            {
                case EnemyState.Combat: return "전투";
                case EnemyState.Search: return "수색";
                case EnemyState.Alert: return "경계";
                case EnemyState.Return: return "복귀";
                default: return "대기";
            }
        }

        internal static string ModeName(MonsterAiMode m)
        {
            switch (m)
            {
                case MonsterAiMode.Dummy: return "서있기";
                case MonsterAiMode.SkillLoop: return "스킬 반복";
                default: return "전투";
            }
        }

        string PhaseName(CastPhase p)
        {
            switch (p)
            {
                case CastPhase.Move: return Casting != null && Casting.pattern == SkillPattern.CoverPeek ? "엄폐에서 나옴" : "물러남";
                case CastPhase.Windup: return Guarding ? "방어" : "예고";
                case CastPhase.Active:
                    if (Casting != null && Casting.HasProjectile) return "발사";
                    if (Casting != null && Casting.moveType == SkillMoveType.Dive) return "급강하";
                    if (Casting != null && (Casting.moveType == SkillMoveType.Dash || Casting.moveType == SkillMoveType.DashThrough)) return "돌진";
                    return Casting != null && Casting.pattern == SkillPattern.GuardCounter ? "반격" : "판정";
                case CastPhase.Back: return "엄폐 복귀";
                case CastPhase.Rest: return "휴식";
                default: return "후딜";
            }
        }

        // ───────────────────────── 화면 ─────────────────────────

        void OnGUI()
        {
            if (Data == null || Event.current.type != EventType.Repaint) return;
            bool debug = DebugMode.On;
            if (!debug && !MonsterTestPanel.Visible) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            if (debug) DrawShapes(cam);
            DrawLabel(cam);
        }

        void DrawLabel(Camera cam)
        {
            Vector3 sp = cam.WorldToScreenPoint(Feet + new Vector2(0f, Height + 0.9f));
            if (sp.z < 0f) return;
            Vector2 top = new Vector2(sp.x, Screen.height - sp.y);

            label.Clear();
            if (MonsterTestPanel.Visible && MonsterTestPanel.Selected == this) label.Append("▶ ");
            label.Append(Data.Label).Append(" · ").Append(ModeName(mode));
            if (mode != MonsterAiMode.Dummy) label.Append(" · ").Append(StateName(State));
            if (State == EnemyState.Search || State == EnemyState.Alert) label.Append($" {StateTimeLeft:0.0}초");
            if (IsBroken) label.Append($" · 무너짐 {BrokenLeft:0.0}초");
            else if (localTime < parriedUntil) label.Append(" · 흘려베기 당함");
            if (Hidden) label.Append(" · 엄폐 중");
            label.Append('\n');
            if (Casting != null)
            {
                label.Append(Casting.index).Append(' ').Append(PhaseName(Phase));
                if (Casting.repeatCount > 1 && Phase != CastPhase.Rest) label.Append($" ({Casting.repeatCount - RepeatLeft + 1}/{Casting.repeatCount})");
                if (Phase == CastPhase.Rest) label.Append($" {Mathf.Max(0f, Casting.restTime - PhaseElapsed):0.0}초");
                if (ArmorActive) label.Append(" · 슈퍼아머");
                label.Append('\n');
            }
            else if (mode != MonsterAiMode.Dummy && !IsBroken)
            {
                CollectSkills(labelSkills, labelWeights);
                if (labelSkills.Count == 0) label.Append("쓸 스킬 없음 (무브셋 · SKILL 반영 확인)\n");
            }
            label.Append($"피해 {DamageTotal:0.##} · {HitsTaken}타 · 초당 {Dps:0.##}");
            if (HitsBlocked > 0) label.Append($" · 막음 {HitsBlocked}");
            label.Append('\n');
            if (Data.armor > 0f) label.Append(ArmorIntact ? $"갑옷 {Data.armor:0.##} (깎은 피해 {ArmorAbsorbed:0.##})\n" : "갑옷 파괴\n");
            label.Append($"스태거 {StaggerGauge:0.#}/{Data.staggerEndurance:0.#} (무너짐 {StaggerBreaks}) · 출혈 {BleedGauge:0.#}/{Data.bleedThreshold:0.#} (발동 {BleedProcs})");
            if (mode != MonsterAiMode.Dummy) label.Append($"\n플레이어 적중 {PlayerHits} · 흘려베기 당함 {TimesParried}");

            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 12, richText = false };
                labelStyle.normal.textColor = Color.white;
            }
            var content = new GUIContent(label.ToString());
            Vector2 size = labelStyle.CalcSize(content);
            var rect = new Rect(top.x - size.x * 0.5f, top.y - size.y, size.x, size.y);
            DrawRect(new Rect(rect.x - 4f, rect.y - 2f, rect.width + 8f, rect.height + 4f), new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(rect, content, labelStyle);

            if (Casting != null && Phase == CastPhase.Windup && Casting.hitTime > 0f)
            {
                float t = Mathf.Clamp01(PhaseElapsed / Casting.hitTime);
                var bar = new Rect(top.x - 30f, top.y + 4f, 60f, 5f);
                DrawRect(bar, new Color(0f, 0f, 0f, 0.6f));
                Color fill = Casting.parryType == SkillParryType.Unblockable ? new Color(0.95f, 0.25f, 0.2f) : new Color(1f, 0.8f, 0.25f);
                DrawRect(new Rect(bar.x, bar.y, bar.width * t, bar.height), fill);
            }
        }

        void DrawShapes(Camera cam)
        {
            GameConfigStats cfg = Cfg;
            if (mode != MonsterAiMode.Dummy)
            {
                Vector2 eye = SightEye;
                var sight = new Color(0.4f, 0.9f, 1f, 0.6f);
                if (mode == MonsterAiMode.SkillLoop || State == EnemyState.Combat || State == EnemyState.Alert)
                    Arc(cam, eye, cfg.loseDistance, 0f, 360f, sight);
                else
                {
                    float front = Facing > 0 ? -90f : 90f;
                    Arc(cam, eye, cfg.sightFront, front, front + 180f, sight);
                    Arc(cam, eye, cfg.sightBack, front + 180f, front + 360f, new Color(sight.r, sight.g, sight.b, 0.35f));
                }
                if (target != null)
                    for (int i = 0; i < 3; i++)
                        Line(cam, eye, sightRayEnd[i], sightRayClear[i] ? new Color(0.3f, 1f, 0.4f, 0.8f) : new Color(1f, 0.3f, 0.3f, 0.6f), 1.5f);

                if (mode == MonsterAiMode.Combat)
                {
                    float y0 = SpawnPosition.y - 0.5f, y1 = SpawnPosition.y + 3f;
                    var slow = new Color(1f, 0.85f, 0.2f, 0.7f);
                    var max = new Color(1f, 0.25f, 0.2f, 0.8f);
                    foreach (int s in new[] { -1, 1 })
                    {
                        float xs = SpawnPosition.x + s * cfg.leashSlowDistance;
                        float xm = SpawnPosition.x + s * cfg.leashMaxDistance;
                        Line(cam, new Vector2(xs, y0), new Vector2(xs, y1), slow, 2f);
                        Line(cam, new Vector2(xm, y0), new Vector2(xm, y1), max, 2f);
                    }
                    Cross(cam, SpawnPosition, 0.3f, new Color(0.6f, 0.8f, 1f, 0.9f));
                    if (State == EnemyState.Search) Cross(cam, LastSeen, 0.4f, new Color(1f, 0.85f, 0.2f, 1f));
                }
            }

            if (Casting != null && Casting.size.x > 0f && Casting.size.y > 0f && Phase != CastPhase.Rest)
            {
                Color c = Phase == CastPhase.Active ? new Color(1f, 0.2f, 0.15f, 0.95f)
                        : Phase == CastPhase.Windup ? new Color(1f, 0.6f, 0.2f, 0.6f) : new Color(1f, 1f, 1f, 0.2f);
                for (int s = 0; s < HitboxSides; s++) Box(cam, HitboxCenter(s == 0 ? Facing : -Facing), Casting.size, c);
                if (Casting.hitOrigin == SkillHitOrigin.Target) Cross(cam, castTarget, 0.5f, c);
                if (Casting.moveType == SkillMoveType.Dive && Phase == CastPhase.Windup) Cross(cam, castTarget, 0.5f, c);
            }
            if (cover != null && !cover.Broken) Cross(cam, new Vector2(cover.X, Feet.y), 0.25f, new Color(0.7f, 0.7f, 0.75f, 0.9f));
        }

        // ───────────────────────── IMGUI 선 그리기 ─────────────────────────

        static Vector2 ToGui(Camera cam, Vector2 world)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            return new Vector2(sp.x, Screen.height - sp.y);
        }

        static void DrawRect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Line(Camera cam, Vector2 a, Vector2 b, Color c, float width = 1.5f) => GuiLine(ToGui(cam, a), ToGui(cam, b), c, width);

        static void GuiLine(Vector2 a, Vector2 b, Color c, float width)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            Matrix4x4 oldMatrix = GUI.matrix;
            Color old = GUI.color;
            GUI.color = c;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), Texture2D.whiteTexture);
            GUI.matrix = oldMatrix;
            GUI.color = old;
        }

        /// <summary>월드 원호 (도, 반시계, 0 = 오른쪽)</summary>
        static void Arc(Camera cam, Vector2 center, float radius, float fromDeg, float toDeg, Color c)
        {
            if (radius <= 0f) return;
            int seg = Mathf.Max(8, Mathf.CeilToInt(Mathf.Abs(toDeg - fromDeg) / 7.5f));
            Vector2 prev = center + radius * new Vector2(Mathf.Cos(fromDeg * Mathf.Deg2Rad), Mathf.Sin(fromDeg * Mathf.Deg2Rad));
            for (int i = 1; i <= seg; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)seg) * Mathf.Deg2Rad;
                Vector2 p = center + radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Line(cam, prev, p, c, 1.5f);
                prev = p;
            }
            if (Mathf.Abs(toDeg - fromDeg) < 359f)
            {
                Line(cam, center, center + radius * new Vector2(Mathf.Cos(fromDeg * Mathf.Deg2Rad), Mathf.Sin(fromDeg * Mathf.Deg2Rad)), c, 1f);
                Line(cam, center, center + radius * new Vector2(Mathf.Cos(toDeg * Mathf.Deg2Rad), Mathf.Sin(toDeg * Mathf.Deg2Rad)), c, 1f);
            }
        }

        static void Box(Camera cam, Vector2 center, Vector2 size, Color c)
        {
            Vector2 h = size * 0.5f;
            Vector2 a = center + new Vector2(-h.x, -h.y), b = center + new Vector2(h.x, -h.y);
            Vector2 d = center + new Vector2(-h.x, h.y), e = center + new Vector2(h.x, h.y);
            Line(cam, a, b, c, 2f);
            Line(cam, b, e, c, 2f);
            Line(cam, e, d, c, 2f);
            Line(cam, d, a, c, 2f);
        }

        static void Cross(Camera cam, Vector2 p, float r, Color c)
        {
            Line(cam, p + new Vector2(-r, -r), p + new Vector2(r, r), c, 2f);
            Line(cam, p + new Vector2(-r, r), p + new Vector2(r, -r), c, 2f);
        }
    }
}
