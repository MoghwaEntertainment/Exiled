using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 몬스터 소환 패널 (테스트용) — F10 으로 열고 닫는다. 씬에 넣지 않아도 Play 하면 자동으로 생긴다 (에디터 · Development Build 만).
    ///   몬스터 (MONSTER 테이블) · 모드 (서있기 / 전투 / 스킬 반복) · 반복할 스킬 (SKILL 의 MONSTER_ATK 행) 을 고르고
    ///   플레이어 앞 거리를 정해 소환한다. 소환한 몬스터는 플레이어를 바라본다.
    ///   [모드 바꾸기] = 이미 소환된 몬스터 전부에 지금 고른 모드 · 스킬 적용, [기록 초기화] = 몬스터 기록 + 플레이어 피격 기록
    /// 플레이어 피격 기록 (PlayerHurt): 맞은 횟수 · 흘려베기 · 받은 피해 합계 · 마지막 공격 · 무적 여부.
    /// 테이블 에셋이 없으면 메뉴 Exiled > 테이블 → 게임 반영 (MONSTER / SKILL) 을 먼저 실행.
    /// </summary>
    public class MonsterTestPanel : MonoBehaviour
    {
        /// <summary>패널이 열려 있는가 (몬스터 머리 위 글도 이때 보임)</summary>
        public static bool Visible { get; private set; }

        static readonly string[] ModeLabels = { "서있기", "전투", "스킬 반복" };

        int monsterPick;
        int modePick = 1;
        int skillPick;
        float distance = 6f;
        GUIStyle box, title;
        readonly List<SkillTable.Row> monsterSkills = new List<SkillTable.Row>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!DebugMode.Available || FindAnyObjectByType<MonsterTestPanel>() != null) return;
            var go = new GameObject("[Exiled] MonsterTestPanel");
            DontDestroyOnLoad(go);
            go.AddComponent<MonsterTestPanel>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Visible = false;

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
            float w = 330f;
            var area = new Rect(Screen.width / scale - w - 12f, 12f, w, Screen.height / scale - 24f);
            GUILayout.BeginArea(area, box);
            DrawPanel();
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
                GUILayout.Label("MONSTER 테이블 에셋이 없습니다.\nExiled > 테이블 → 게임 반영 (MONSTER)");
                return;
            }
            if (skills == null) GUILayout.Label("SKILL 테이블 에셋이 없습니다 — 몬스터가 공격하지 않습니다.\nExiled > 테이블 → 게임 반영 (SKILL)");

            // 몬스터
            monsterPick = Mathf.Clamp(monsterPick, 0, monsters.rows.Count - 1);
            MonsterTable.Row row = monsters.rows[monsterPick];
            GUILayout.BeginHorizontal();
            GUILayout.Label("몬스터", GUILayout.Width(60f));
            if (GUILayout.Button("◀", GUILayout.Width(28f))) monsterPick = (monsterPick + monsters.rows.Count - 1) % monsters.rows.Count;
            GUILayout.Label(row.Label);
            if (GUILayout.Button("▶", GUILayout.Width(28f))) monsterPick = (monsterPick + 1) % monsters.rows.Count;
            GUILayout.EndHorizontal();
            GUILayout.Label($"   {row.index} · 크기 {row.size.x}×{row.size.y} · 이동 {row.moveSpeed}m/s · 무브셋 {(string.IsNullOrEmpty(row.movesetId) ? "없음" : row.movesetId)}");

            // 모드
            GUILayout.BeginHorizontal();
            GUILayout.Label("모드", GUILayout.Width(60f));
            modePick = GUILayout.Toolbar(modePick, ModeLabels);
            GUILayout.EndHorizontal();
            var mode = (MonsterAiMode)modePick;

            // 스킬 (스킬 반복)
            string loopSkill = "";
            CollectMonsterSkills(skills);
            if (mode == MonsterAiMode.SkillLoop)
            {
                if (monsterSkills.Count == 0) GUILayout.Label("   쓸 수 있는 MONSTER_ATK 스킬이 없습니다.");
                else
                {
                    skillPick = Mathf.Clamp(skillPick, 0, monsterSkills.Count - 1);
                    SkillTable.Row s = monsterSkills[skillPick];
                    loopSkill = s.index;
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("스킬", GUILayout.Width(60f));
                    if (GUILayout.Button("◀", GUILayout.Width(28f))) skillPick = (skillPick + monsterSkills.Count - 1) % monsterSkills.Count;
                    GUILayout.Label(s.index);
                    if (GUILayout.Button("▶", GUILayout.Width(28f))) skillPick = (skillPick + 1) % monsterSkills.Count;
                    GUILayout.EndHorizontal();
                    GUILayout.Label("   " + s.Label);
                    GUILayout.Label($"   예고 {s.hitTime}초 · 판정 {s.activeTime}초 · 후딜 {s.lagTime}초 · 쿨 {s.cooldown}초 · 거리 {s.effectiveRange}m · ×{s.repeatCount} · {s.parryType}");
                    if (s.HasProjectile) GUILayout.Label("   투사체 스킬은 아직 연결 전 (M4) — 쓰지 않습니다.");
                }
            }

            // 거리
            GUILayout.BeginHorizontal();
            GUILayout.Label($"거리 {distance:0.#}m", GUILayout.Width(80f));
            distance = Mathf.Round(GUILayout.HorizontalSlider(distance, 1f, 20f) * 2f) / 2f;
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("소환")) Spawn(row, mode, loopSkill);
            if (GUILayout.Button("모드 바꾸기")) ApplyMode(mode, loopSkill);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"모두 제거 ({Enemy.All.Count})")) RemoveAll();
            if (GUILayout.Button("기록 초기화")) ResetAll();
            GUILayout.EndHorizontal();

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
            GUILayout.Label($"   넉백 {cfg.hurtKnockbackDistance}m · 경직 {cfg.hurtStunTime}초 · 무적 {cfg.hurtInvincibleTime}초");

            GUILayout.Space(6f);
            GUILayout.Label("` 디버그 모드: 시야 · 이동 한계 · 공격 판정 표시");
        }

        void CollectMonsterSkills(SkillTable skills)
        {
            monsterSkills.Clear();
            if (skills == null) return;
            foreach (SkillTable.Row r in skills.rows)
                if (r != null && r.skillType == "MONSTER_ATK") monsterSkills.Add(r);
        }

        void Spawn(MonsterTable.Row row, MonsterAiMode mode, string loopSkill)
        {
            PlayerController pc = PlayerController.Main != null ? PlayerController.Main : FindAnyObjectByType<PlayerController>();
            Vector2 origin = pc != null ? (Vector2)pc.transform.position : Vector2.zero;
            int facing = pc != null ? pc.Facing : 1;
            Vector2 feet = FindGround(origin + new Vector2(facing * distance, 0f), origin.y);
            Enemy.Spawn(row, mode, loopSkill, feet, -facing);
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

        static void ApplyMode(MonsterAiMode mode, string loopSkill)
        {
            foreach (Enemy e in Enemy.All) e.SetMode(mode, loopSkill);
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
