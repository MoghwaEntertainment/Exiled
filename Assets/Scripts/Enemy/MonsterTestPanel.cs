using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 몬스터 소환 패널 (테스트용) — F10 으로 열고 닫는다. 씬에 넣지 않아도 Play 하면 자동으로 생긴다 (에디터 · Development Build 만).
    ///   1. 소환: 몬스터 (MONSTER 테이블) · 거리를 고르고 [소환] → 플레이어가 보는 쪽에 테이블 AI_Mode 로 나옴
    ///   2. 소환된 몬스터: 목록에서 하나 고르고 모드 (서있기 / 전투 / 스킬 반복) 를 바꿈. 스킬 반복이면 그 몬스터 무브셋의 공격 중 하나를 고름 (바로 적용)
    ///   3. 무리: MONSTER 의 Monster_Group 시트 (호위 뒤 준비 공격, 소형 군집 포위)
    ///   [모두 제거] · [기록 초기화] (몬스터 기록 + 플레이어 피격 기록)
    /// 테이블 에셋이 없으면 메뉴 Exiled > 테이블 → 게임 반영 (전체) 을 먼저 실행.
    /// </summary>
    public class MonsterTestPanel : MonoBehaviour
    {
        /// <summary>패널이 열려 있는가 (몬스터 머리 위 글도 이때 보임)</summary>
        public static bool Visible { get; private set; }
        /// <summary>패널에서 고른 몬스터 (머리 위 글에 ▶ 표시)</summary>
        public static Enemy Selected { get; private set; }

        static readonly string[] ModeLabels = { "서있기", "전투", "스킬 반복" };

        int monsterPick;
        int groupPick;
        float distance = 6f;
        string note = "";
        Vector2 scroll;
        GUIStyle box, title;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!DebugMode.Available || FindAnyObjectByType<MonsterTestPanel>() != null) return;
            var go = new GameObject("[Exiled] MonsterTestPanel");
            DontDestroyOnLoad(go);
            go.AddComponent<MonsterTestPanel>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Visible = false;
            Selected = null;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame) Visible = !Visible;
        }

        void OnDestroy() => Visible = false;

        void OnGUI()
        {
            if (!Visible) return;
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (box == null)
            {
                box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 8, 8) };
                title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            }
            float w = 360f;
            var area = new Rect(Screen.width / scale - w - 12f, 12f, w, Screen.height / scale - 24f);
            GUILayout.BeginArea(area, box);
            scroll = GUILayout.BeginScrollView(scroll);
            DrawPanel();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.matrix = old;
        }

        void DrawPanel()
        {
            GUILayout.Label("몬스터 소환 (F10)", title);
            MonsterTable monsters = MonsterTable.Instance;
            SkillTable skills = SkillTable.Instance;
            if (monsters == null || monsters.rows.Count == 0)
            {
                GUILayout.Label("MONSTER 테이블 에셋이 없습니다.\nExiled > 테이블 → 게임 반영 (전체)");
                return;
            }
            if (skills == null) GUILayout.Label("SKILL 테이블 에셋이 없습니다 — 몬스터가 공격하지 않습니다.\nExiled > 테이블 → 게임 반영 (전체)");

            // 몬스터
            monsterPick = Mathf.Clamp(monsterPick, 0, monsters.rows.Count - 1);
            MonsterTable.Row row = monsters.rows[monsterPick];
            GUILayout.BeginHorizontal();
            GUILayout.Label("몬스터", GUILayout.Width(60f));
            if (GUILayout.Button("◀", GUILayout.Width(28f))) monsterPick = (monsterPick + monsters.rows.Count - 1) % monsters.rows.Count;
            GUILayout.Label(row.Label);
            if (GUILayout.Button("▶", GUILayout.Width(28f))) monsterPick = (monsterPick + 1) % monsters.rows.Count;
            GUILayout.EndHorizontal();
            string body = row.bodyType == MonsterBodyType.Flying ? $"비행 {row.hoverHeight}m" : "지상";
            GUILayout.Label($"   {row.index} · {body} · {row.size.x}×{row.size.y} · {row.moveSpeed}m/s{(row.armor > 0f ? $" · 갑옷 {row.armor}" : "")}");
            GUILayout.Label($"   무브셋 {(string.IsNullOrEmpty(row.movesetId) ? "없음" : row.movesetId)}");

            // 거리 · 소환 (테이블 AI_Mode 로 나옴 → 아래 "소환된 몬스터"에서 모드를 바꿈)
            GUILayout.BeginHorizontal();
            GUILayout.Label($"거리 {distance:0.#}m", GUILayout.Width(80f));
            distance = Mathf.Round(GUILayout.HorizontalSlider(distance, 1f, 20f) * 2f) / 2f;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("소환")) Selected = SpawnOne(row, row.aiMode, "", distance);

            DrawSpawned(monsters, skills);

            // 무리
            List<string> groups = monsters.GroupIds();
            if (groups.Count > 0)
            {
                GUILayout.Space(6f);
                GUILayout.Label("무리", title);
                groupPick = Mathf.Clamp(groupPick, 0, groups.Count - 1);
                string gid = groups[groupPick];
                List<MonsterTable.GroupMember> members = monsters.GetGroup(gid);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("◀", GUILayout.Width(28f))) groupPick = (groupPick + groups.Count - 1) % groups.Count;
                GUILayout.Label(GroupLabel(gid, members));
                if (GUILayout.Button("▶", GUILayout.Width(28f))) groupPick = (groupPick + 1) % groups.Count;
                GUILayout.EndHorizontal();
                foreach (MonsterTable.GroupMember m in members)
                {
                    MonsterTable.Row r = monsters.Get(m.monsterId);
                    GUILayout.Label($"   {(m.offsetX >= 0f ? "앞" : "뒤")} {Mathf.Abs(m.offsetX)}m · {(r != null ? r.Label : m.monsterId + " (없음)")}");
                }
                if (GUILayout.Button("무리 소환")) SpawnGroup(monsters, members);
            }

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"모두 제거 ({Enemy.All.Count})")) RemoveAll();
            if (GUILayout.Button("기록 초기화")) ResetAll();
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(note)) GUILayout.Label(note);

            // 플레이어 피격
            GUILayout.Space(6f);
            GUILayout.Label("플레이어 피격", title);
            PlayerController pc = PlayerController.Main;
            PlayerHurt hurt = pc != null ? pc.GetComponent<PlayerHurt>() : null;
            if (hurt == null) GUILayout.Label("   아직 맞지 않음");
            else
            {
                GUILayout.Label($"   맞음 {hurt.HitCount} · 흘려베기 {hurt.ParryCount} · 받은 피해 {hurt.DamageTaken:0.##}");
                GUILayout.Label($"   마지막: {(string.IsNullOrEmpty(hurt.LastHit) ? "-" : hurt.LastHit)}{(hurt.IsInvincible ? " · 무적 중" : "")}");
            }
            GameConfigStats cfg = GameConfigStats.Instance;
            GUILayout.Label($"   기본 넉백 {cfg.hurtKnockbackDistance}m · 경직 {cfg.hurtStunTime}초 · 무적 {cfg.hurtInvincibleTime}초");

            GUILayout.Space(6f);
            GUILayout.Label("` 디버그 모드: 시야 · 이동 한계 · 공격 판정 표시");
        }

        /// <summary>소환된 몬스터 목록 → 하나 골라 모드 · 반복할 공격을 바꿈 (바로 적용)</summary>
        void DrawSpawned(MonsterTable monsters, SkillTable skills)
        {
            GUILayout.Space(6f);
            GUILayout.Label($"소환된 몬스터 ({Enemy.All.Count})", title);
            if (Enemy.All.Count == 0) { GUILayout.Label("   없음"); return; }
            if (Selected == null || !Enemy.All.Contains(Selected)) Selected = Enemy.All[Enemy.All.Count - 1];

            for (int i = 0; i < Enemy.All.Count; i++)
            {
                Enemy e = Enemy.All[i];
                if (e == null || e.Data == null) continue;
                string mode = e.mode == MonsterAiMode.SkillLoop ? $"반복: {SkillLabel(skills, e.loopSkill)}" : Enemy.ModeName(e.mode);
                GUILayout.BeginHorizontal();
                bool on = GUILayout.Toggle(e == Selected, $" {i + 1}. {e.Data.Label} — {mode}", GUI.skin.button);
                if (on) Selected = e;
                if (GUILayout.Button("제거", GUILayout.Width(44f))) Destroy(e.gameObject);
                GUILayout.EndHorizontal();
            }

            Enemy sel = Selected;
            if (sel == null || sel.Data == null) return;
            GUILayout.Label($"선택: {sel.Data.Label}", title);

            // 모드
            int cur = (int)sel.mode;
            int pick = GUILayout.Toolbar(cur, ModeLabels);
            List<SkillTable.Row> own = OwnSkills(monsters, skills, sel.Data);
            if (pick != cur)
            {
                var m = (MonsterAiMode)pick;
                string loop = m == MonsterAiMode.SkillLoop ? (own.Count > 0 ? own[0].index : "") : "";
                sel.SetMode(m, loop);
            }

            // 반복할 공격 (이 몬스터의 무브셋)
            if (sel.mode == MonsterAiMode.SkillLoop)
            {
                if (own.Count == 0) GUILayout.Label("   이 몬스터는 무브셋 스킬이 없습니다.");
                foreach (SkillTable.Row r in own)
                {
                    bool active = sel.loopSkill == r.index;
                    if (GUILayout.Toggle(active, $" {r.Label}", GUI.skin.button) && !active) sel.SetMode(MonsterAiMode.SkillLoop, r.index);
                    if (active)
                        GUILayout.Label($"   {r.index} · 예고 {r.hitTime}초 · 후딜 {r.lagTime}초 · 쿨 {r.cooldown}초 · 거리 {r.effectiveRange}m · ×{r.repeatCount}{(r.restTime > 0f ? $" · 휴식 {r.restTime}초" : "")} · {ParryName(r.parryType)}");
                }
            }
            else if (sel.mode == MonsterAiMode.Combat && own.Count > 0)
            {
                var names = new List<string>();
                foreach (SkillTable.Row r in own) names.Add(r.Label);
                GUILayout.Label("   무브셋: " + string.Join(", ", names));
            }
        }

        static List<SkillTable.Row> OwnSkills(MonsterTable monsters, SkillTable skills, MonsterTable.Row row)
        {
            var list = new List<SkillTable.Row>();
            if (skills == null || row == null) return list;
            foreach (MonsterTable.MovesetNode n in monsters.GetMoveset(row.movesetId))
            {
                SkillTable.Row r = skills.Get(n.skillId);
                if (r != null && !list.Contains(r)) list.Add(r);
            }
            return list;
        }

        static string SkillLabel(SkillTable skills, string index)
        {
            SkillTable.Row r = skills != null ? skills.Get(index) : null;
            return r != null ? r.Label : (string.IsNullOrEmpty(index) ? "-" : index);
        }

        static string ParryName(SkillParryType p)
        {
            switch (p)
            {
                case SkillParryType.Parry: return "흘려베기 가능";
                case SkillParryType.Unblockable: return "흘려베기 불가";
                case SkillParryType.Reflect: return "흘려베기로 반사";
                default: return "-";
            }
        }

        static string GroupLabel(string gid, List<MonsterTable.GroupMember> members)
        {
            foreach (MonsterTable.GroupMember m in members)
            {
                if (string.IsNullOrEmpty(m.memo)) continue;
                int cut = m.memo.IndexOf(':');
                if (cut > 0) return m.memo.Substring(0, cut).Trim();
            }
            return gid;
        }

        static PlayerController Player() => PlayerController.Main != null ? PlayerController.Main : FindAnyObjectByType<PlayerController>();

        Enemy SpawnOne(MonsterTable.Row row, MonsterAiMode mode, string loopSkill, float dist)
        {
            PlayerController pc = Player();
            Vector2 origin = pc != null ? (Vector2)pc.transform.position : Vector2.zero;
            int facing = pc != null ? pc.Facing : 1;
            Vector2 feet = SpawnPoint(origin, facing * dist);
            note = "";
            return Enemy.Spawn(row, mode, loopSkill, feet, feet.x >= origin.x ? -1 : 1);
        }

        void SpawnGroup(MonsterTable monsters, List<MonsterTable.GroupMember> members)
        {
            PlayerController pc = Player();
            Vector2 origin = pc != null ? (Vector2)pc.transform.position : Vector2.zero;
            int facing = pc != null ? pc.Facing : 1;
            int count = 0;
            foreach (MonsterTable.GroupMember m in members)
            {
                MonsterTable.Row r = monsters.Get(m.monsterId);
                if (r == null) continue;
                Vector2 feet = SpawnPoint(origin, facing * m.offsetX);
                Enemy.Spawn(r, m.aiMode, "", feet, feet.x >= origin.x ? -1 : 1);
                count++;
            }
            note = $"무리 {count}마리 소환";
        }

        /// <summary>플레이어에서 가로 dx 만큼 떨어진 곳의 땅. 벽 안이면 플레이어 쪽으로 당김</summary>
        static Vector2 SpawnPoint(Vector2 origin, float dx)
        {
            int toPlayer = dx > 0f ? -1 : 1;
            float x = origin.x + dx;
            for (int i = 0; i < 40; i++)
            {
                Vector2 p = FindGround(new Vector2(x, origin.y), origin.y);
                if (!InsideSolid(p + new Vector2(0f, 0.5f))) return p;
                x += toPlayer * 0.5f;
                if ((x - origin.x) * dx <= 0f) break;
            }
            return origin;
        }

        static bool InsideSolid(Vector2 point)
        {
            var filter = new ContactFilter2D();
            filter.NoFilter();
            filter.useTriggers = false;
            var hits = new Collider2D[8];
            int n = Physics2D.OverlapPoint(point, filter, hits);
            for (int i = 0; i < n; i++)
                if (Enemy.IsSolid(hits[i])) return true;
            return false;
        }

        /// <summary>그 x 에서 플레이어 높이 근처의 땅을 찾는다 (위 4m 부터 아래 12m)</summary>
        static Vector2 FindGround(Vector2 point, float refY)
        {
            var filter = new ContactFilter2D();
            filter.NoFilter();
            filter.useTriggers = false;
            var hits = new RaycastHit2D[8];
            Vector2 from = new Vector2(point.x, refY + 4f);
            int n = Physics2D.Raycast(from, Vector2.down, filter, hits, 16f);
            float best = float.MaxValue;
            Vector2 result = new Vector2(point.x, refY);
            for (int i = 0; i < n; i++)
            {
                if (!Enemy.IsSolid(hits[i].collider) || hits[i].normal.y < 0.5f) continue;
                if (hits[i].distance < best) { best = hits[i].distance; result = hits[i].point; }
            }
            return result;
        }

        static void RemoveAll()
        {
            for (int i = Enemy.All.Count - 1; i >= 0; i--)
                if (Enemy.All[i] != null) Destroy(Enemy.All[i].gameObject);
        }

        static void ResetAll()
        {
            foreach (Enemy e in Enemy.All) e.ResetStats();
            PlayerController pc = PlayerController.Main;
            PlayerHurt hurt = pc != null ? pc.GetComponent<PlayerHurt>() : null;
            if (hurt != null) hurt.ResetCounters();
        }
    }
}
