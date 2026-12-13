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
    /// SKILL 테이블 → 공격 · 스킬 수치. Assets/Table/SKILL.xlsm (1행 = 스킬 하나, 1 · 2행이 머리글: 묶음 이름 / 열 이름)
    ///   1. SKILL 시트 → [SkillKey] 가 붙은 PlayerCombatStats · PlayerMovementStats 필드 (플레이어)
    ///   2. SKILL · PROJECTILE 시트 전체 → Assets/Resources/Tables/SkillTable.asset (몬스터처럼 Index 로 찾아 쓰는 쪽)
    /// 엑셀에서 저장한 뒤 Unity 로 돌아오면 자동으로 다시 반영된다. 수동: 메뉴 Exiled > 테이블 → 게임 반영 (SKILL).
    /// 흐름은 테이블 → 에셋 한 방향이라, 인스펙터에서 바꾼 값은 다음 반영 때 테이블 값으로 덮인다.
    ///   is_use = None → 그 행은 건너뜀 (플레이어 에셋 값 유지, SkillTable 에도 넣지 않음)
    ///   '~' 로 시작하는 열은 설명용 (SkillTable 에는 ~Memo 만 표시용으로 담음)
    ///   빈칸 = Template_SKILL 의 Default (10만분율 열은 100000, Repeat_Count 는 1, Knockback · Stun_Time 은 GameConfig 값, 나머지는 0)
    ///   글자 값(Move_Type 등)은 밑줄을 빼고 이름을 맞춘다: DASH_THROUGH → SkillMoveType.DashThrough
    /// </summary>
    public class SkillTableImporter : AssetPostprocessor
    {
        public const string TablePath = "Assets/Table/SKILL.xlsm";
        const string SheetName = "SKILL";
        const string ProjectileSheet = "PROJECTILE";
        const double RateScale = TableRows.RateScale;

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

        /// <summary>SkillTable 에셋이 아직 없으면 (처음 열 때) 한 번 반영해 둔다</summary>
        [InitializeOnLoadMethod]
        static void ImportIfMissing()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(SkillTable.AssetPath) && File.Exists(TablePath)) Import(false);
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
            List<TableRow> list, projectiles;
            try
            {
                list = TableRows.Read(TablePath, SheetName, "Index", true, report, ref warnings);
                projectiles = TableRows.Read(TablePath, ProjectileSheet, "Index", true, report, ref warnings, true);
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

            var rows = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (TableRow r in list) rows[r.key] = r.values;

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
            foreach (TableRow r in list)
                if (!usedRows.Contains(r.key) && r["Skill_Type"] != "MONSTER_ATK") unused.Add(r.key);
            if (unused.Count > 0) report.AppendLine("  · 플레이어가 아직 쓰지 않는 행: " + string.Join(", ", unused));

            int projectileCount = ExportRuntime(list, projectiles, report, ref warnings);

            string summary = $"[Exiled] SKILL 반영 — 스킬 {rows.Count}행 · 투사체 {projectileCount}행, 플레이어 값 바뀜 {changed}개 (에셋 {assetCount}개), 경고 {warnings}개";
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

        // ───────────────────────── SkillTable 에셋 ─────────────────────────

        /// <summary>SKILL · PROJECTILE 전체 → SkillTable.asset. 투사체 행 수를 돌려준다</summary>
        static int ExportRuntime(List<TableRow> list, List<TableRow> projectiles, StringBuilder report, ref int warnings)
        {
            SkillTable table = TableRows.GetOrCreate<SkillTable>(SkillTable.AssetPath);
            Undo.RecordObject(table, "SKILL 반영");
            table.rows.Clear();
            foreach (TableRow r in list) table.rows.Add(ToRow(r, report, ref warnings));

            table.projectiles.Clear();
            if (projectiles == null)
            {
                report.AppendLine($"  ! {ProjectileSheet} 시트가 없습니다 — 투사체 없음");
                warnings++;
            }
            else
            {
                foreach (TableRow r in projectiles) table.projectiles.Add(ToProjectile(r, report, ref warnings));
            }
            table.Invalidate();

            foreach (SkillTable.Row row in table.rows)
            {
                if (!row.HasProjectile || table.GetProjectile(row.projectileId) != null) continue;
                report.AppendLine($"  ! {row.index}.Projectile_ID: {ProjectileSheet} 에 없는 '{row.projectileId}' (is_use None 이면 빠짐)");
                warnings++;
            }

            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssetIfDirty(table);
            return table.projectiles.Count;
        }

        static SkillTable.Row ToRow(TableRow r, StringBuilder report, ref int warnings)
        {
            const string S = SheetName;
            return new SkillTable.Row
            {
                index = r.key,
                skillType = r["Skill_Type"],
                weaponType = r["Weapon_Type"],
                memo = r["~Memo"],
                hitTime = TableRows.Number(r, "Hit_Time", 0f, S, report, ref warnings),
                activeTime = TableRows.Number(r, "Active_Time", 0f, S, report, ref warnings),
                hitInterval = TableRows.Number(r, "Hit_Interval", 0f, S, report, ref warnings),
                cooldown = TableRows.Number(r, "Cooldown", 0f, S, report, ref warnings),
                inputWindow = TableRows.Number(r, "Input_Window", 0f, S, report, ref warnings),
                lagTime = TableRows.Number(r, "Lag_Time", 0f, S, report, ref warnings),
                armorStart = TableRows.Number(r, "Armor_Start", 0f, S, report, ref warnings),
                armorEnd = TableRows.Number(r, "Armor_End", 0f, S, report, ref warnings),
                offset = new Vector2(TableRows.Number(r, "Offset_X", 0f, S, report, ref warnings), TableRows.Number(r, "Offset_Y", 0f, S, report, ref warnings)),
                size = new Vector2(TableRows.Number(r, "Size_X", 0f, S, report, ref warnings), TableRows.Number(r, "Size_Y", 0f, S, report, ref warnings)),
                moveDistance = TableRows.Number(r, "Move_Distance", 0f, S, report, ref warnings),
                moveSpeed = TableRows.Number(r, "Move_Speed", 0f, S, report, ref warnings),
                effectiveRange = TableRows.Number(r, "Effective_Range", 0f, S, report, ref warnings),
                projectileId = TableRows.Text(r, "Projectile_ID", true),
                damageType = r["Damage_Type"],
                motionValue = TableRows.Rate(r, "Motion_Value", S, report, ref warnings),
                hitStop = TableRows.Number(r, "HitStop", 0f, S, report, ref warnings),
                staggerRate = TableRows.Rate(r, "Stagger_Rate", S, report, ref warnings),
                bleedRate = TableRows.Rate(r, "Bleed_Rate", S, report, ref warnings),
                breakDamageRate = TableRows.Rate(r, "Break_Damage_Rate", S, report, ref warnings),
                flyingStaggerRate = TableRows.Rate(r, "Flying_Stagger_Rate", S, report, ref warnings),
                fpGain = TableRows.Number(r, "FP_Gain", 0f, S, report, ref warnings),
                moveType = TableRows.Enum(r, "Move_Type", SkillMoveType.None, S, report, ref warnings),
                hitOrigin = TableRows.Enum(r, "Hit_Origin", SkillHitOrigin.Self, S, report, ref warnings),
                parryType = TableRows.Enum(r, "Parry_Type", SkillParryType.None, S, report, ref warnings),
                repeatCount = Mathf.Max(1, TableRows.Int(r, "Repeat_Count", 1, S, report, ref warnings)),
                vfx = TableRows.Text(r, "Vfx", true),
                pattern = TableRows.Enum(r, "Pattern", SkillPattern.None, S, report, ref warnings),
                tellVfx = TableRows.Text(r, "Tell_Vfx", true),
                restTime = TableRows.Number(r, "Rest_Time", 0f, S, report, ref warnings),
                knockback = TableRows.Number(r, "Knockback", -1f, S, report, ref warnings),
                stunTime = TableRows.Number(r, "Stun_Time", -1f, S, report, ref warnings),
                holdTime = TableRows.Number(r, "Hold_Time", 0f, S, report, ref warnings),
            };
        }

        static SkillTable.Projectile ToProjectile(TableRow r, StringBuilder report, ref int warnings)
        {
            const string S = ProjectileSheet;
            return new SkillTable.Projectile
            {
                index = r.key,
                memo = r["~Memo"],
                speed = TableRows.Number(r, "Speed", 0f, S, report, ref warnings),
                size = new Vector2(TableRows.Number(r, "Size_X", 0f, S, report, ref warnings), TableRows.Number(r, "Size_Y", 0f, S, report, ref warnings)),
                lifetime = TableRows.Number(r, "Lifetime", 0f, S, report, ref warnings),
                gravity = TableRows.Number(r, "Gravity", 0f, S, report, ref warnings),
                spawnOffset = new Vector2(TableRows.Number(r, "Spawn_Offset_X", 0f, S, report, ref warnings), TableRows.Number(r, "Spawn_Offset_Y", 0f, S, report, ref warnings)),
                flyVfx = TableRows.Text(r, "Fly_Vfx", true),
                hitVfx = TableRows.Text(r, "Hit_Vfx", true),
                aim = TableRows.Enum(r, "Aim", ProjectileAim.Forward, S, report, ref warnings),
                hitBack = TableRows.Enum(r, "Hit_Back", ProjectileHitBack.None, S, report, ref warnings),
                backStagger = TableRows.Number(r, "Back_Stagger", 0f, S, report, ref warnings),
            };
        }
    }
}
