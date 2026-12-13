using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    /// <summary>표 시트의 한 행 (열 이름 → 셀 문자열)</summary>
    sealed class TableRow
    {
        /// <summary>키 열 값 (Index · Node_ID 등)</summary>
        public string key;
        /// <summary>엑셀 행 번호 (경고 표시용)</summary>
        public int line;
        public readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>셀 값 (앞뒤 공백 제거, 없으면 빈 문자열)</summary>
        public string this[string column] => values.TryGetValue(column, out string s) && s != null ? s.Trim() : string.Empty;

        public bool HasColumn(string column) => values.ContainsKey(column);
    }

    /// <summary>
    /// 표 시트 읽기 공통 (SKILL · PROJECTILE · Monster · Monster_Moveset).
    ///   머리글: 키 열 이름(예: Index)이 있는 행 = 묶음 이름 · 단일 열 이름, 그 다음 행 = 묶음 아래 열 이름 (없어도 됨)
    ///   is_use = None 인 행은 건너뜀, 키가 빈 행은 건너뜀, 같은 키는 먼저 나온 행만 (경고)
    ///   '~' 로 시작하는 열(설명용)은 keepMemo 일 때만 '~이름' 그대로 담는다
    /// 값 읽기: Number / Rate(10만분율) / Int / Enum — 빈칸은 기본값, 잘못된 값은 경고 후 기본값.
    /// </summary>
    static class TableRows
    {
        public const double RateScale = 100000.0;

        /// <summary>시트를 행 목록으로 (엑셀 순서). optional 이고 시트가 없으면 null</summary>
        public static List<TableRow> Read(string path, string sheetName, string keyColumn, bool keepMemo,
            StringBuilder report, ref int warnings, bool optional = false)
        {
            SortedDictionary<int, Dictionary<int, string>> sheet = XlsxReader.ReadSheet(path, sheetName, optional);
            if (sheet == null) return null;

            int headerRow = -1;
            Dictionary<int, string> top = null;
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                foreach (KeyValuePair<int, string> cell in row.Value)
                {
                    if (cell.Value == null || cell.Value.Trim() != keyColumn) continue;
                    headerRow = row.Key;
                    top = row.Value;
                    break;
                }
                if (top != null) break;
            }
            if (top == null) throw new InvalidDataException($"{sheetName} 시트에서 {keyColumn} 머리글을 찾지 못했습니다.");
            sheet.TryGetValue(headerRow + 1, out Dictionary<int, string> sub);
            sub = sub ?? new Dictionary<int, string>();
            // 다음 행에 키 값이 들어 있으면 머리글이 한 줄짜리 시트
            bool twoRowHeader = true;
            foreach (KeyValuePair<int, string> c in top)
            {
                if (c.Value == null || c.Value.Trim() != keyColumn) continue;
                if (Get(sub, c.Key).Trim().Length > 0) twoRowHeader = false;
                break;
            }
            if (!twoRowHeader) sub = new Dictionary<int, string>();

            var names = new Dictionary<int, string>();
            var columns = new HashSet<int>(top.Keys);
            columns.UnionWith(sub.Keys);
            foreach (int c in columns)
            {
                string name = Get(sub, c).Trim();
                if (name.Length == 0) name = Get(top, c).Trim();
                if (name.Length == 0) continue;
                if (name.StartsWith("~") && !keepMemo) continue;
                names[c] = name;
            }
            int colKey = -1, colUse = -1;
            foreach (KeyValuePair<int, string> n in names)
            {
                if (n.Value == keyColumn) colKey = n.Key;
                else if (n.Value == "is_use") colUse = n.Key;
            }

            var result = new List<TableRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int firstData = headerRow + (twoRowHeader ? 2 : 1);
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                if (row.Key < firstData) continue;
                Dictionary<int, string> cells = row.Value;
                string key = Get(cells, colKey).Trim();
                if (key.Length == 0) continue;
                if (string.Equals(Get(cells, colUse).Trim(), "None", StringComparison.OrdinalIgnoreCase)) continue;
                if (!seen.Add(key))
                {
                    report.AppendLine($"  ! {sheetName} {row.Key}행 {key}: 중복 {keyColumn} — 먼저 나온 행을 씀");
                    warnings++;
                    continue;
                }
                var tr = new TableRow { key = key, line = row.Key };
                foreach (KeyValuePair<int, string> n in names) tr.values[n.Value] = Get(cells, n.Key);
                result.Add(tr);
            }
            return result;
        }

        static string Get(Dictionary<int, string> cells, int col) =>
            col >= 0 && cells.TryGetValue(col, out string s) && s != null ? s : string.Empty;

        /// <summary>에셋을 불러오고, 없으면 폴더까지 만들어서 새로 만든다</summary>
        public static T GetOrCreate<T>(string assetPath) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset != null) return asset;
            CreateFolders(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, assetPath);
            Debug.Log("[Exiled] 에셋을 만들었습니다: " + assetPath);
            return asset;
        }

        static void CreateFolders(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            CreateFolders(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        // ───────────────────────── 값 읽기 ─────────────────────────

        public static float Number(TableRow row, string column, float fallback, string sheet, StringBuilder report, ref int warnings)
        {
            string raw = row[column];
            if (raw.Length == 0) return fallback;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return (float)v;
            report.AppendLine($"  ! {sheet} {row.key}.{column}: 숫자가 아닌 값 '{raw}' — 기본값 {fallback}");
            warnings++;
            return fallback;
        }

        /// <summary>10만분율 열 (100000 = 1). 빈칸 = 1</summary>
        public static float Rate(TableRow row, string column, string sheet, StringBuilder report, ref int warnings)
        {
            string raw = row[column];
            if (raw.Length == 0) return 1f;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return (float)(v / RateScale);
            report.AppendLine($"  ! {sheet} {row.key}.{column}: 숫자가 아닌 값 '{raw}' — 기본값 1 (100000)");
            warnings++;
            return 1f;
        }

        public static int Int(TableRow row, string column, int fallback, string sheet, StringBuilder report, ref int warnings)
        {
            string raw = row[column];
            if (raw.Length == 0) return fallback;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return (int)Math.Round(v);
            report.AppendLine($"  ! {sheet} {row.key}.{column}: 정수가 아닌 값 '{raw}' — 기본값 {fallback}");
            warnings++;
            return fallback;
        }

        /// <summary>문자열. 빈칸 · 'NONE' · '0' 은 빈 문자열로 (noneIsEmpty)</summary>
        public static string Text(TableRow row, string column, bool noneIsEmpty = false)
        {
            string raw = row[column];
            if (noneIsEmpty && (raw == "0" || string.Equals(raw, "NONE", StringComparison.OrdinalIgnoreCase))) return string.Empty;
            return raw;
        }

        /// <summary>DASH_THROUGH → DashThrough 처럼 밑줄을 빼고 대소문자 무시로 맞춘다. 빈칸 = fallback</summary>
        public static T Enum<T>(TableRow row, string column, T fallback, string sheet, StringBuilder report, ref int warnings) where T : struct
        {
            string raw = row[column];
            if (raw.Length == 0) return fallback;
            if (System.Enum.TryParse(raw.Replace("_", ""), true, out T value) && System.Enum.IsDefined(typeof(T), value)) return value;
            report.AppendLine($"  ! {sheet} {row.key}.{column}: 모르는 값 '{raw}' ({typeof(T).Name}) — 기본값 {fallback}");
            warnings++;
            return fallback;
        }
    }
}
