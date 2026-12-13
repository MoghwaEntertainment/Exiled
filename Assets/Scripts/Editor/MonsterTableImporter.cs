using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    /// <summary>
    /// MONSTER 테이블 → Assets/Resources/Tables/MonsterTable.asset (런타임: MonsterTable.Instance).
    ///   Assets/Table/MONSTER.xlsm 의 Monster 시트 (1행 = 몬스터 하나) + Monster_Moveset 시트 (1행 = 무브셋 노드 하나)
    ///   + Monster_Group 시트 (1행 = 무리의 한 마리, 소환 패널 무리 소환)
    /// 엑셀에서 저장한 뒤 Unity 로 돌아오면 자동으로 다시 반영된다. 수동: 메뉴 Exiled > 테이블 → 게임 반영 (MONSTER).
    ///   is_use = None 인 행은 빠진다. ~Name 은 소환 패널 표시용 이름으로 담는다.
    ///   Body_Type · AI_Mode 는 밑줄을 빼고 이름을 맞춘다: SKILL_LOOP → MonsterAiMode.SkillLoop
    ///   무브셋의 Skill_Id 가 SKILL 테이블에 없으면 (is_use None 포함) 경고만 하고 넣어 둔다 — 몬스터가 쓸 때 건너뜀.
    /// </summary>
    public class MonsterTableImporter : AssetPostprocessor
    {
        public const string TablePath = "Assets/Table/MONSTER.xlsm";
        const string MonsterSheet = "Monster";
        const string MovesetSheet = "Monster_Moveset";
        const string GroupSheet = "Monster_Group";

        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (string path in importedAssets)
            {
                if (!string.Equals(path, TablePath, StringComparison.OrdinalIgnoreCase)) continue;
                EditorApplication.delayCall += () => Import(false);
                return;
            }
        }

        [MenuItem("Exiled/테이블 → 게임 반영 (MONSTER)", priority = 21)]
        static void ImportFromMenu() => Import(true);

        /// <summary>MonsterTable 에셋이 아직 없으면 (처음 열 때) 한 번 반영해 둔다</summary>
        [InitializeOnLoadMethod]
        static void ImportIfMissing()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(MonsterTable.AssetPath) && File.Exists(TablePath)) Import(false);
            };
        }

        public static void Import(bool showDialog)
        {
            if (!File.Exists(TablePath))
            {
                Debug.LogWarning("[Exiled] 테이블이 없습니다: " + TablePath);
                return;
            }

            var report = new StringBuilder();
            int warnings = 0;
            List<TableRow> monsters, moveset, groupRows;
            try
            {
                monsters = TableRows.Read(TablePath, MonsterSheet, "Index", true, report, ref warnings);
                moveset = TableRows.Read(TablePath, MovesetSheet, "Node_ID", true, report, ref warnings, true);
                groupRows = TableRows.Read(TablePath, GroupSheet, "Index", true, report, ref warnings, true);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[Exiled] {TablePath} 를 읽지 못했습니다. 엑셀이 저장 중이면 잠시 뒤 메뉴(Exiled > 테이블 → 게임 반영 (MONSTER))로 다시 실행하세요.\n{e.Message}");
                return;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Exiled] {TablePath} 형식 오류: {e.Message}");
                return;
            }

            MonsterTable table = TableRows.GetOrCreate<MonsterTable>(MonsterTable.AssetPath);
            Undo.RecordObject(table, "MONSTER 반영");

            table.rows.Clear();
            foreach (TableRow r in monsters) table.rows.Add(ToRow(r, report, ref warnings));

            table.moveset.Clear();
            if (moveset == null)
            {
                report.AppendLine($"  ! {MovesetSheet} 시트가 없습니다 — 무브셋 없음");
                warnings++;
            }
            else
            {
                foreach (TableRow r in moveset) table.moveset.Add(ToNode(r, report, ref warnings));
            }

            table.groups.Clear();
            if (groupRows != null)
                foreach (TableRow r in groupRows) table.groups.Add(ToMember(r, report, ref warnings));

            // 연결 확인: Moveset_ID → 무브셋 묶음, Skill_Id → SKILL, 무리 Monster_Id → Monster
            var groups = new HashSet<string>(StringComparer.Ordinal);
            foreach (MonsterTable.MovesetNode n in table.moveset) groups.Add(n.group);
            foreach (MonsterTable.Row row in table.rows)
            {
                if (string.IsNullOrEmpty(row.movesetId) || groups.Contains(row.movesetId)) continue;
                report.AppendLine($"  ! {row.index}.Moveset_ID: {MovesetSheet} 에 없는 묶음 '{row.movesetId}'");
                warnings++;
            }
            foreach (MonsterTable.GroupMember g in table.groups)
            {
                if (table.Get(g.monsterId) != null) continue;
                report.AppendLine($"  ! {GroupSheet} {g.id}: Monster 에 없는 '{g.monsterId}'");
                warnings++;
            }
            SkillTable skills = AssetDatabase.LoadAssetAtPath<SkillTable>(SkillTable.AssetPath);
            if (skills != null)
            {
                skills.Invalidate();
                var missing = new List<string>();
                foreach (MonsterTable.MovesetNode n in table.moveset)
                    if (skills.Get(n.skillId) == null) missing.Add($"{n.nodeId}({n.skillId})");
                if (missing.Count > 0)
                {
                    report.AppendLine("  ! SKILL 에 없거나 is_use None 인 스킬 (몬스터가 건너뜀): " + string.Join(", ", missing));
                    warnings++;
                }
            }

            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssetIfDirty(table);

            string summary = $"[Exiled] MONSTER 반영 — 몬스터 {table.rows.Count}행 · 무브셋 {table.moveset.Count}행 · 무리 {table.groups.Count}행, 경고 {warnings}개";
            string detail = report.Length > 0 ? summary + "\n" + report : summary;
            if (warnings > 0) Debug.LogWarning(detail);
            else Debug.Log(detail);

            if (showDialog)
                EditorUtility.DisplayDialog("MONSTER", $"몬스터 {table.rows.Count}행 · 무브셋 {table.moveset.Count}행, 경고 {warnings}개\n자세한 내용은 Console 을 보세요.", "확인");
        }

        static MonsterTable.Row ToRow(TableRow r, StringBuilder report, ref int warnings)
        {
            const string S = MonsterSheet;
            return new MonsterTable.Row
            {
                index = r.key,
                nameKey = TableRows.Int(r, "Name_Key", 0, S, report, ref warnings),
                name = r["~Name"],
                bodyType = TableRows.Enum(r, "Body_Type", MonsterBodyType.Ground, S, report, ref warnings),
                aiMode = TableRows.Enum(r, "AI_Mode", MonsterAiMode.Combat, S, report, ref warnings),
                movesetId = TableRows.Text(r, "Moveset_ID", true),
                size = new Vector2(TableRows.Number(r, "Size_X", 1f, S, report, ref warnings), TableRows.Number(r, "Size_Y", 1.5f, S, report, ref warnings)),
                eyeHeight = TableRows.Number(r, "Eye_Height", 1.3f, S, report, ref warnings),
                hoverHeight = TableRows.Number(r, "Hover_Height", 0f, S, report, ref warnings),
                moveSpeed = TableRows.Number(r, "Move_Speed", 0f, S, report, ref warnings),
                hp = TableRows.Number(r, "HP", 0f, S, report, ref warnings),
                staggerEndurance = TableRows.Number(r, "Stagger_Endurance", 0f, S, report, ref warnings),
                bleedThreshold = TableRows.Number(r, "Bleed_Threshold", 0f, S, report, ref warnings),
                armor = TableRows.Number(r, "Armor", 0f, S, report, ref warnings),
                slashNegation = TableRows.Number(r, "Slash_Negation", 0f, S, report, ref warnings),
                strikeNegation = TableRows.Number(r, "Strike_Negation", 0f, S, report, ref warnings),
                thrustNegation = TableRows.Number(r, "Thrust_Negation", 0f, S, report, ref warnings),
                fireNegation = TableRows.Number(r, "Fire_Negation", 0f, S, report, ref warnings),
                electricNegation = TableRows.Number(r, "Electric_Negation", 0f, S, report, ref warnings),
            };
        }

        static MonsterTable.GroupMember ToMember(TableRow r, StringBuilder report, ref int warnings)
        {
            const string S = GroupSheet;
            return new MonsterTable.GroupMember
            {
                id = r.key,
                group = r["Group_ID"],
                monsterId = r["Monster_Id"],
                offsetX = TableRows.Number(r, "Offset_X", 0f, S, report, ref warnings),
                aiMode = TableRows.Enum(r, "AI_Mode", MonsterAiMode.Combat, S, report, ref warnings),
                memo = r["~Memo"],
            };
        }

        static MonsterTable.MovesetNode ToNode(TableRow r, StringBuilder report, ref int warnings)
        {
            const string S = MovesetSheet;
            return new MonsterTable.MovesetNode
            {
                nodeId = r.key,
                group = r["GroupIndex"],
                skillId = r["Skill_Id"],
                weight = TableRows.Int(r, "Weight", 1, S, report, ref warnings),
                prevNodeId = TableRows.Text(r, "Prev_Node_ID", true),
                memo = r["~Memo"],
            };
        }
    }
}
