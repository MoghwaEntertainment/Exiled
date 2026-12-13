using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    /// <summary>
    /// SKILL 테이블 → 공격 · 스킬 수치.
    ///   Assets/Table/SKILL.xlsm 의 SKILL 시트 (1행 = 스킬 하나, 1 · 2행이 머리글: 묶음 이름 / 열 이름)
    ///   → [SkillKey] 가 붙은 PlayerCombatStats · PlayerMovementStats 필드
    /// 엑셀에서 저장한 뒤 Unity 로 돌아오면 자동으로 다시 반영된다. 수동: 메뉴 Exiled > 테이블 → 게임 반영 (SKILL).
    /// 흐름은 테이블 → 에셋 한 방향이라, 인스펙터에서 바꾼 값은 다음 반영 때 테이블 값으로 덮인다.
    ///   is_use = None → 그 행은 건너뜀 (에셋 값 유지),  '~' 로 시작하는 열은 설명용이라 읽지 않는다.
    ///   빈칸 = Template_SKILL 의 Default (10만분율 열은 100000, 나머지는 0)
    ///   게임이 아직 쓰지 않는 행(예: 나중에 넣을 몬스터 공격)은 경고 없이 목록만 남긴다.
    /// </summary>
    public class SkillTableImporter : AssetPostprocessor
    {
        public const string TablePath = "Assets/Table/SKILL.xlsm";
        const string SheetName = "SKILL";
        const double RateScale = 100000.0;

        static readonly Type[] TargetTypes = { typeof(PlayerMovementStats), typeof(PlayerCombatStats) };

        /// <summary>10만분율 열 (100000 = 1)</summary>
        static readonly HashSet<string> RateColumns = new HashSet<string>(StringComparer.Ordinal)
        {
            "Motion_Value", "Stagger_Rate", "Bleed_Rate", "Break_Damage_Rate", "Flying_Stagger_Rate",
        };

        sealed class AttackPart
        {
            public readonly string column;
            public readonly Func<AttackDefinition, float> get;
            public readonly Action<AttackDefinition, float> set;

            public AttackPart(string column, Func<AttackDefinition, float> get, Action<AttackDefinition, float> set)
            {
                this.column = column;
                this.get = get;
                this.set = set;
            }
        }

        static readonly AttackPart[] AttackParts =
        {
            new AttackPart("Offset_X", a => a.hitboxOffset.x, (a, v) => a.hitboxOffset = new Vector2(v, a.hitboxOffset.y)),
            new AttackPart("Offset_Y", a => a.hitboxOffset.y, (a, v) => a.hitboxOffset = new Vector2(a.hitboxOffset.x, v)),
            new AttackPart("Size_X", a => a.hitboxSize.x, (a, v) => a.hitboxSize = new Vector2(v, a.hitboxSize.y)),
            new AttackPart("Size_Y", a => a.hitboxSize.y, (a, v) => a.hitboxSize = new Vector2(a.hitboxSize.x, v)),
            new AttackPart("Active_Time", a => a.activeTime, (a, v) => a.activeTime = v),
            new AttackPart("Cooldown", a => a.cooldown, (a, v) => a.cooldown = v),
            new AttackPart("Motion_Value", a => a.damage, (a, v) => a.damage = v),
            new AttackPart("HitStop", a => a.hitStop, (a, v) => a.hitStop = v),
        };

        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (string path in importedAssets)
            {
                if (!string.Equals(path, TablePath, StringComparison.OrdinalIgnoreCase)) continue;
                // 임포트 처리 도중에 다른 에셋을 저장하지 않도록 한 박자 미룬다
                EditorApplication.delayCall += () => Import(false);
                return;
            }
        }

        [MenuItem("Exiled/테이블 → 게임 반영 (SKILL)", priority = 20)]
        static void ImportFromMenu() => Import(true);

        public static void Import(bool showDialog)
        {
            if (!File.Exists(TablePath))
            {
                Debug.LogWarning("[Exiled] 테이블이 없습니다: " + TablePath);
                return;
            }

            var report = new StringBuilder();
            int warnings = 0;
            Dictionary<string, Dictionary<string, string>> rows;
            try
            {
                rows = ReadRows(TablePath, report, ref warnings);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[Exiled] {TablePath} 를 읽지 못했습니다. 엑셀이 저장 중이면 잠시 뒤 메뉴(Exiled > 테이블 → 게임 반영 (SKILL))로 다시 실행하세요.\n{e.Message}");
                return;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Exiled] {TablePath} 형식 오류: {e.Message}");
                return;
            }

            var usedRows = new HashSet<string>(StringComparer.Ordinal);
            int changed = 0, assetCount = 0;
            foreach (Type type in TargetTypes)
            {
                foreach (string guid in AssetDatabase.FindAssets("t:" + type.Name))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset == null || asset.GetType() != type) continue;
                    assetCount++;
                    Undo.RecordObject(asset, "SKILL 반영");
                    int c = Apply(asset, rows, usedRows, report, ref warnings);
                    if (c == 0) continue;
                    changed += c;
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                }
            }

            var unused = new List<string>();
            foreach (string index in rows.Keys)
                if (!usedRows.Contains(index)) unused.Add(index);
            if (unused.Count > 0) report.AppendLine("  · 게임에서 아직 쓰지 않는 행: " + string.Join(", ", unused));

            string summary = $"[Exiled] SKILL 반영 — 스킬 {rows.Count}행, 바뀐 값 {changed}개 (에셋 {assetCount}개), 경고 {warnings}개";
            string detail = report.Length > 0 ? summary + "\n" + report : summary;
            if (warnings > 0) Debug.LogWarning(detail);
            else Debug.Log(detail);

            if (showDialog)
                EditorUtility.DisplayDialog("SKILL", $"바뀐 값 {changed}개, 경고 {warnings}개\n자세한 내용은 Console 을 보세요.", "확인");
        }

        static int Apply(ScriptableObject asset, Dictionary<string, Dictionary<string, string>> rows, HashSet<string> usedRows, StringBuilder report, ref int warnings)
        {
            int changed = 0;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo field in asset.GetType().GetFields(flags))
            {
                SkillKeyAttribute attr = field.GetCustomAttribute<SkillKeyAttribute>();
                if (attr == null) continue;

                if (!rows.TryGetValue(attr.Index, out Dictionary<string, string> row))
                {
                    report.AppendLine($"  ! 테이블에 없는 스킬 행 (에셋 값 유지): {attr.Index} ({asset.GetType().Name}.{field.Name})");
                    warnings++;
                    continue;
                }
                usedRows.Add(attr.Index);

                if (field.FieldType == typeof(AttackDefinition) && string.IsNullOrEmpty(attr.Column))
                {
                    var attack = (AttackDefinition)field.GetValue(asset);
                    if (attack == null)
                    {
                        attack = new AttackDefinition();
                        field.SetValue(asset, attack);
                    }
                    foreach (AttackPart part in AttackParts)
                    {
                        if (!TryNumber(row, attr.Index, part.column, report, ref warnings, out double v)) continue;
                        float oldValue = part.get(attack), newValue = (float)v;
                        if (Mathf.Approximately(oldValue, newValue)) continue;
                        part.set(attack, newValue);
                        report.AppendLine($"  {attr.Index}.{part.column}: {oldValue} → {newValue}");
                        changed++;
                    }
                    continue;
                }

                if (string.IsNullOrEmpty(attr.Column))
                {
                    report.AppendLine($"  ! 열 이름이 없는 SkillKey: {asset.GetType().Name}.{field.Name}");
                    warnings++;
                    continue;
                }
                if (!TryNumber(row, attr.Index, attr.Column, report, ref warnings, out double value)) continue;
                string label = attr.Index + "." + attr.Column;

                if (field.FieldType == typeof(float))
                {
                    float oldValue = (float)field.GetValue(asset), newValue = (float)value;
                    if (Mathf.Approximately(oldValue, newValue)) continue;
                    field.SetValue(asset, newValue);
                    report.AppendLine($"  {label}: {oldValue} → {newValue}");
                    changed++;
                }
                else if (field.FieldType == typeof(int))
                {
                    int oldValue = (int)field.GetValue(asset), newValue = (int)Math.Round(value);
                    if (oldValue == newValue) continue;
                    field.SetValue(asset, newValue);
                    report.AppendLine($"  {label}: {oldValue} → {newValue}");
                    changed++;
                }
                else if (field.FieldType == typeof(bool))
                {
                    bool oldValue = (bool)field.GetValue(asset), newValue = Math.Abs(value) > 0.5;
                    if (oldValue == newValue) continue;
                    field.SetValue(asset, newValue);
                    report.AppendLine($"  {label}: {oldValue} → {newValue}");
                    changed++;
                }
                else
                {
                    report.AppendLine($"  ! 지원하지 않는 타입 {field.FieldType.Name}: {label}");
                    warnings++;
                }
            }
            return changed;
        }

        static bool TryNumber(Dictionary<string, string> row, string index, string column, StringBuilder report, ref int warnings, out double value)
        {
            bool rate = RateColumns.Contains(column);
            if (!row.TryGetValue(column, out string raw))
            {
                report.AppendLine($"  ! SKILL 시트에 '{column}' 열이 없습니다 ({index})");
                warnings++;
                value = 0;
                return false;
            }
            raw = raw.Trim();
            if (raw.Length == 0)
            {
                value = rate ? 1.0 : 0.0; // 빈칸 = Default
                return true;
            }
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                report.AppendLine($"  ! {index}.{column}: 숫자가 아닌 값 '{raw}' — 건너뜀");
                warnings++;
                return false;
            }
            if (rate) value /= RateScale;
            return true;
        }

        // ───────────────────────── 시트 읽기 ─────────────────────────

        /// <summary>Index → (열 이름 → 셀 문자열)</summary>
        static Dictionary<string, Dictionary<string, string>> ReadRows(string path, StringBuilder report, ref int warnings)
        {
            SortedDictionary<int, Dictionary<int, string>> sheet = XlsxReader.ReadSheet(path, SheetName);

            // 머리글: 'Index' 가 있는 행 = 묶음 이름 · 단일 열 이름, 그 다음 행 = 묶음 아래 열 이름
            int headerRow = -1;
            Dictionary<int, string> top = null;
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                foreach (KeyValuePair<int, string> cell in row.Value)
                {
                    if (cell.Value == null || cell.Value.Trim() != "Index") continue;
                    headerRow = row.Key;
                    top = row.Value;
                    break;
                }
                if (top != null) break;
            }
            if (top == null) throw new InvalidDataException($"{SheetName} 시트에서 Index 머리글을 찾지 못했습니다.");
            sheet.TryGetValue(headerRow + 1, out Dictionary<int, string> sub);
            sub = sub ?? new Dictionary<int, string>();

            var names = new Dictionary<int, string>();
            var columns = new HashSet<int>(top.Keys);
            columns.UnionWith(sub.Keys);
            foreach (int c in columns)
            {
                string name = Get(sub, c).Trim();
                if (name.Length == 0) name = Get(top, c).Trim();
                if (name.Length == 0 || name.StartsWith("~")) continue;
                names[c] = name;
            }
            int colIndex = -1, colUse = -1;
            foreach (KeyValuePair<int, string> n in names)
            {
                if (n.Value == "Index") colIndex = n.Key;
                else if (n.Value == "is_use") colUse = n.Key;
            }

            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                if (row.Key <= headerRow + 1) continue;
                Dictionary<int, string> cells = row.Value;
                string index = Get(cells, colIndex).Trim();
                if (index.Length == 0) continue;
                if (string.Equals(Get(cells, colUse).Trim(), "None", StringComparison.OrdinalIgnoreCase)) continue;
                if (result.ContainsKey(index))
                {
                    report.AppendLine($"  ! {row.Key}행 {index}: 중복 Index — 먼저 나온 행을 씀");
                    warnings++;
                    continue;
                }
                var values = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (KeyValuePair<int, string> n in names) values[n.Value] = Get(cells, n.Key);
                result.Add(index, values);
            }
            return result;
        }

        static string Get(Dictionary<int, string> cells, int col) =>
            col >= 0 && cells.TryGetValue(col, out string s) && s != null ? s : string.Empty;
    }
}
