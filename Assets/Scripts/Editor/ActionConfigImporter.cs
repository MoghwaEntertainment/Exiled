using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Xml;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    /// <summary>
    /// 데이터 테이블 → 게임 수치. 두 테이블은 형식이 같다 (Index / is_use / Value_Type / Value).
    ///   Assets/Table/ActionConfig.xlsm 의 ActionConfig 시트 → [TableKey] 가 붙은 PlayerMovementStats · PlayerCombatStats 필드
    ///   Assets/Table/GameConfig.xlsm   의 GameConfig 시트   → [TableKey] 가 붙은 GameConfigStats 필드 (몬스터 감지 · 어그로, 타격감 등 공통 값)
    /// 엑셀에서 저장한 뒤 Unity 로 돌아오면 자동으로 다시 반영된다. 수동: 메뉴 Exiled > 테이블 → 게임 반영 (ActionConfig / GameConfig).
    /// 흐름은 테이블 → 에셋 한 방향이라, 인스펙터에서 바꾼 값은 다음 반영 때 테이블 값으로 덮인다.
    ///   is_use = None  → 그 행은 건너뜀 (에셋 값 유지)
    ///   Value_Type = RATE → Value / 100000 (100000 = 1배), FLAT 또는 빈칸 → 그대로
    ///   '~' 로 시작하는 열은 설명용이라 읽지 않는다.
    /// </summary>
    public class ActionConfigImporter : AssetPostprocessor
    {
        public const string TablePath = "Assets/Table/ActionConfig.xlsm";
        public const string GameConfigPath = "Assets/Table/GameConfig.xlsm";
        const double RateScale = 100000.0;

        /// <summary>키-값 테이블 하나 = 파일 · 시트 · 값을 받을 에셋 타입</summary>
        sealed class ConfigTable
        {
            public readonly string name;        // 로그 · 창 제목
            public readonly string path;
            public readonly string sheet;
            public readonly Type[] targetTypes;
            public readonly string createPath;  // 대상 에셋이 하나도 없으면 여기에 만든다 (null = 만들지 않음)

            public ConfigTable(string name, string path, string sheet, Type[] targetTypes, string createPath)
            {
                this.name = name;
                this.path = path;
                this.sheet = sheet;
                this.targetTypes = targetTypes;
                this.createPath = createPath;
            }
        }

        static readonly ConfigTable ActionTable = new ConfigTable("ActionConfig", TablePath, "ActionConfig",
            new[] { typeof(PlayerMovementStats), typeof(PlayerCombatStats) }, null);

        static readonly ConfigTable GameTable = new ConfigTable("GameConfig", GameConfigPath, "GameConfig",
            new[] { typeof(GameConfigStats) }, GameConfigStats.AssetPath);

        sealed class AttackPart
        {
            public readonly string suffix;
            public readonly Func<AttackDefinition, float> get;
            public readonly Action<AttackDefinition, float> set;

            public AttackPart(string suffix, Func<AttackDefinition, float> get, Action<AttackDefinition, float> set)
            {
                this.suffix = suffix;
                this.get = get;
                this.set = set;
            }
        }

        static readonly AttackPart[] AttackParts =
        {
            new AttackPart("_OffsetX", a => a.hitboxOffset.x, (a, v) => a.hitboxOffset = new Vector2(v, a.hitboxOffset.y)),
            new AttackPart("_OffsetY", a => a.hitboxOffset.y, (a, v) => a.hitboxOffset = new Vector2(a.hitboxOffset.x, v)),
            new AttackPart("_SizeX", a => a.hitboxSize.x, (a, v) => a.hitboxSize = new Vector2(v, a.hitboxSize.y)),
            new AttackPart("_SizeY", a => a.hitboxSize.y, (a, v) => a.hitboxSize = new Vector2(a.hitboxSize.x, v)),
            new AttackPart("_ActiveTime", a => a.activeTime, (a, v) => a.activeTime = v),
            new AttackPart("_Cooldown", a => a.cooldown, (a, v) => a.cooldown = v),
            new AttackPart("_Damage", a => a.damage, (a, v) => a.damage = v),
        };

        // 엑셀 저장 → Unity 가 파일 변경을 감지해 다시 임포트할 때 자동 반영
        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            bool action = false, game = false;
            foreach (string path in importedAssets)
            {
                if (string.Equals(path, ActionTable.path, StringComparison.OrdinalIgnoreCase)) action = true;
                else if (string.Equals(path, GameTable.path, StringComparison.OrdinalIgnoreCase)) game = true;
            }
            if (!action && !game) return;
            // 임포트 처리 도중에 다른 에셋을 저장하지 않도록 한 박자 미룬다
            EditorApplication.delayCall += () =>
            {
                if (action) Import(ActionTable, false);
                if (game) Import(GameTable, false);
            };
        }

        /// <summary>GameConfig 에셋이 아직 없으면 (처음 열 때) 한 번 만들어 둔다</summary>
        [InitializeOnLoadMethod]
        static void ImportIfMissing()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(GameTable.createPath) && File.Exists(GameTable.path)) Import(GameTable, false);
            };
        }

        [MenuItem("Exiled/테이블 → 게임 반영 (ActionConfig)", priority = 20)]
        static void ImportFromMenu() => Import(ActionTable, true);

        [MenuItem("Exiled/테이블 → 게임 반영 (GameConfig)", priority = 20)]
        static void ImportGameConfigFromMenu() => Import(GameTable, true);

        /// <summary>ActionConfig 반영</summary>
        public static void Import(bool showDialog) => Import(ActionTable, showDialog);

        /// <summary>GameConfig 반영</summary>
        public static void ImportGameConfig(bool showDialog) => Import(GameTable, showDialog);

        static void Import(ConfigTable table, bool showDialog)
        {
            if (!File.Exists(table.path))
            {
                Debug.LogWarning("[Exiled] 테이블이 없습니다: " + table.path);
                return;
            }

            var report = new StringBuilder();
            int warnings = 0;
            Dictionary<string, double> values;
            try
            {
                values = ReadConfig(table.path, table.sheet, report, ref warnings);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[Exiled] {table.path} 를 읽지 못했습니다. 엑셀이 저장 중이면 잠시 뒤 메뉴(Exiled > 테이블 → 게임 반영 ({table.name}))로 다시 실행하세요.\n{e.Message}");
                return;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Exiled] {table.path} 형식 오류: {e.Message}");
                return;
            }

            EnsureAsset(table);

            var used = new HashSet<string>(StringComparer.Ordinal);
            int changed = 0, assetCount = 0;
            foreach (Type type in table.targetTypes)
            {
                foreach (string guid in AssetDatabase.FindAssets("t:" + type.Name))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if (asset == null || asset.GetType() != type) continue;
                    assetCount++;
                    Undo.RecordObject(asset, table.name + " 반영");
                    int c = Apply(asset, values, used, report, ref warnings);
                    if (c == 0) continue;
                    changed += c;
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                }
            }

            foreach (string key in values.Keys)
            {
                if (used.Contains(key)) continue;
                report.AppendLine("  ? 게임에서 쓰지 않는 키: " + key);
                warnings++;
            }

            string summary = $"[Exiled] {table.name} 반영 — 테이블 키 {values.Count}개, 바뀐 값 {changed}개 (에셋 {assetCount}개), 경고 {warnings}개";
            string detail = report.Length > 0 ? summary + "\n" + report : summary;
            if (warnings > 0) Debug.LogWarning(detail);
            else Debug.Log(detail);

            if (showDialog)
                EditorUtility.DisplayDialog(table.name, $"바뀐 값 {changed}개, 경고 {warnings}개\n자세한 내용은 Console 을 보세요.", "확인");
        }

        /// <summary>createPath 가 있는 테이블은 대상 에셋이 하나도 없으면 기본값으로 만든다</summary>
        static void EnsureAsset(ConfigTable table)
        {
            if (string.IsNullOrEmpty(table.createPath)) return;
            foreach (Type type in table.targetTypes)
            {
                if (AssetDatabase.FindAssets("t:" + type.Name).Length > 0) continue;
                CreateFolders(Path.GetDirectoryName(table.createPath).Replace('\\', '/'));
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance(type), table.createPath);
                AssetDatabase.SaveAssets();
                Debug.Log("[Exiled] 에셋을 만들었습니다: " + table.createPath);
            }
        }

        static void CreateFolders(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            CreateFolders(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        static int Apply(ScriptableObject asset, Dictionary<string, double> values, HashSet<string> used, StringBuilder report, ref int warnings)
        {
            int changed = 0;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (FieldInfo field in asset.GetType().GetFields(flags))
            {
                TableKeyAttribute attr = field.GetCustomAttribute<TableKeyAttribute>();
                if (attr == null) continue;

                if (field.FieldType == typeof(AttackDefinition))
                {
                    var attack = (AttackDefinition)field.GetValue(asset);
                    if (attack == null)
                    {
                        attack = new AttackDefinition();
                        field.SetValue(asset, attack);
                    }
                    foreach (AttackPart part in AttackParts)
                    {
                        string key = attr.Key + part.suffix;
                        if (!values.TryGetValue(key, out double v))
                        {
                            report.AppendLine("  ! 테이블에 없는 키 (에셋 값 유지): " + key);
                            warnings++;
                            continue;
                        }
                        used.Add(key);
                        float oldValue = part.get(attack), newValue = (float)v;
                        if (Mathf.Approximately(oldValue, newValue)) continue;
                        part.set(attack, newValue);
                        report.AppendLine($"  {key}: {oldValue} → {newValue}");
                        changed++;
                    }
                    continue;
                }

                if (!values.TryGetValue(attr.Key, out double value))
                {
                    report.AppendLine("  ! 테이블에 없는 키 (에셋 값 유지): " + attr.Key);
                    warnings++;
                    continue;
                }
                used.Add(attr.Key);

                if (field.FieldType == typeof(float))
                {
                    float oldValue = (float)field.GetValue(asset), newValue = (float)value;
                    if (Mathf.Approximately(oldValue, newValue)) continue;
                    field.SetValue(asset, newValue);
                    report.AppendLine($"  {attr.Key}: {oldValue} → {newValue}");
                    changed++;
                }
                else if (field.FieldType == typeof(int))
                {
                    int oldValue = (int)field.GetValue(asset), newValue = (int)Math.Round(value);
                    if (oldValue == newValue) continue;
                    field.SetValue(asset, newValue);
                    report.AppendLine($"  {attr.Key}: {oldValue} → {newValue}");
                    changed++;
                }
                else if (field.FieldType == typeof(bool))
                {
                    bool oldValue = (bool)field.GetValue(asset), newValue = Math.Abs(value) > 0.5;
                    if (oldValue == newValue) continue;
                    field.SetValue(asset, newValue);
                    report.AppendLine($"  {attr.Key}: {oldValue} → {newValue}");
                    changed++;
                }
                else
                {
                    report.AppendLine($"  ! 지원하지 않는 타입 {field.FieldType.Name}: {attr.Key}");
                    warnings++;
                }
            }
            return changed;
        }

        // ───────────────────────── 시트 읽기 ─────────────────────────

        static Dictionary<string, double> ReadConfig(string path, string sheetName, StringBuilder report, ref int warnings)
        {
            SortedDictionary<int, Dictionary<int, string>> sheet = XlsxReader.ReadSheet(path, sheetName);

            int headerRow = -1;
            Dictionary<int, string> header = null;
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                if (FindColumn(row.Value, "Index") < 0) continue;
                headerRow = row.Key;
                header = row.Value;
                break;
            }
            if (header == null) throw new InvalidDataException($"{sheetName} 시트에서 Index 헤더를 찾지 못했습니다.");

            int colIndex = FindColumn(header, "Index");
            int colUse = FindColumn(header, "is_use");
            int colType = FindColumn(header, "Value_Type");
            int colValue = FindColumn(header, "Value");
            if (colValue < 0) throw new InvalidDataException($"{sheetName} 시트에 Value 열이 없습니다.");

            var result = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                if (row.Key <= headerRow) continue;
                Dictionary<int, string> cells = row.Value;

                string key = Get(cells, colIndex).Trim();
                if (key.Length == 0) continue;
                if (string.Equals(Get(cells, colUse).Trim(), "None", StringComparison.OrdinalIgnoreCase)) continue;

                string raw = Get(cells, colValue).Trim();
                double value = 0; // 템플릿 Default = 0
                if (raw.Length > 0 && !double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    report.AppendLine($"  ! {row.Key}행 {key}: 숫자가 아닌 값 '{raw}' — 건너뜀");
                    warnings++;
                    continue;
                }

                string type = Get(cells, colType).Trim();
                if (string.Equals(type, "RATE", StringComparison.OrdinalIgnoreCase)) value /= RateScale;
                else if (type.Length > 0 && !string.Equals(type, "FLAT", StringComparison.OrdinalIgnoreCase))
                {
                    report.AppendLine($"  ! {row.Key}행 {key}: 모르는 Value_Type '{type}' — FLAT 으로 처리");
                    warnings++;
                }

                if (result.ContainsKey(key))
                {
                    report.AppendLine($"  ! {row.Key}행 {key}: 중복 키 — 먼저 나온 값을 씀");
                    warnings++;
                    continue;
                }
                result.Add(key, value);
            }
            return result;
        }

        static int FindColumn(Dictionary<int, string> row, string name)
        {
            foreach (KeyValuePair<int, string> cell in row)
                if (cell.Value != null && string.Equals(cell.Value.Trim(), name, StringComparison.OrdinalIgnoreCase))
                    return cell.Key;
            return -1;
        }

        static string Get(Dictionary<int, string> cells, int col) =>
            col >= 0 && cells.TryGetValue(col, out string s) && s != null ? s : string.Empty;
    }

    /// <summary>
    /// 최소 xlsx/xlsm 읽기 (값만). 엑셀이 파일을 열어 둔 상태에서도 읽을 수 있게 공유 모드로 연다.
    /// 수식 셀은 엑셀이 마지막으로 저장한 계산 결과를 읽는다.
    /// </summary>
    static class XlsxReader
    {
        const string NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string NsRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string NsPkg = "http://schemas.openxmlformats.org/package/2006/relationships";

        /// <summary>행 번호(1부터) → (열 번호(0부터) → 셀 문자열)</summary>
        public static SortedDictionary<int, Dictionary<int, string>> ReadSheet(string path, string sheetName, bool optional = false)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                string sheetPath = FindSheetPath(zip, sheetName, optional);
                if (sheetPath == null) return null;
                List<string> shared = ReadSharedStrings(zip);
                XmlDocument doc = Load(zip, sheetPath);
                XmlNamespaceManager ns = Ns(doc);

                var rows = new SortedDictionary<int, Dictionary<int, string>>();
                int lastRow = 0;
                foreach (XmlElement row in doc.SelectNodes("/m:worksheet/m:sheetData/m:row", ns))
                {
                    int r = row.HasAttribute("r") ? int.Parse(row.GetAttribute("r"), CultureInfo.InvariantCulture) : lastRow + 1;
                    lastRow = r;
                    var cells = new Dictionary<int, string>();
                    int lastCol = -1;
                    foreach (XmlElement c in row.SelectNodes("m:c", ns))
                    {
                        int col = c.HasAttribute("r") ? ColumnIndex(c.GetAttribute("r")) : lastCol + 1;
                        lastCol = col;
                        cells[col] = CellText(c, shared, ns);
                    }
                    rows[r] = cells;
                }
                return rows;
            }
        }

        static string FindSheetPath(ZipArchive zip, string sheetName, bool optional)
        {
            XmlDocument workbook = Load(zip, "xl/workbook.xml");
            XmlNamespaceManager ns = Ns(workbook);
            string relId = null;
            foreach (XmlElement sheet in workbook.SelectNodes("/m:workbook/m:sheets/m:sheet", ns))
            {
                if (sheet.GetAttribute("name") != sheetName) continue;
                relId = sheet.GetAttribute("id", NsRel);
                break;
            }
            if (optional && string.IsNullOrEmpty(relId)) return null;
            if (string.IsNullOrEmpty(relId)) throw new InvalidDataException($"'{sheetName}' 시트가 없습니다.");

            XmlDocument rels = Load(zip, "xl/_rels/workbook.xml.rels");
            var relNs = new XmlNamespaceManager(rels.NameTable);
            relNs.AddNamespace("p", NsPkg);
            foreach (XmlElement rel in rels.SelectNodes("/p:Relationships/p:Relationship", relNs))
            {
                if (rel.GetAttribute("Id") != relId) continue;
                string target = rel.GetAttribute("Target");
                return target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target;
            }
            throw new InvalidDataException($"'{sheetName}' 시트 파일을 찾지 못했습니다.");
        }

        static List<string> ReadSharedStrings(ZipArchive zip)
        {
            var list = new List<string>();
            if (zip.GetEntry("xl/sharedStrings.xml") == null) return list;
            XmlDocument doc = Load(zip, "xl/sharedStrings.xml");
            XmlNamespaceManager ns = Ns(doc);
            foreach (XmlElement si in doc.SelectNodes("/m:sst/m:si", ns))
                list.Add(JoinText(si, ns));
            return list;
        }

        static string CellText(XmlElement c, List<string> shared, XmlNamespaceManager ns)
        {
            string type = c.GetAttribute("t");
            if (type == "inlineStr") return JoinText(c.SelectSingleNode("m:is", ns) as XmlElement, ns);

            XmlNode v = c.SelectSingleNode("m:v", ns);
            if (v == null) return string.Empty;
            string text = v.InnerText;
            if (type == "s")
            {
                int i = int.Parse(text, CultureInfo.InvariantCulture);
                return i >= 0 && i < shared.Count ? shared[i] : string.Empty;
            }
            return text; // 숫자, 수식 결과(str), 불리언(b)
        }

        // 바로 아래 <t> 와 서식 런 <r><t> 만 이어 붙인다 (<rPh> 읽기 표기는 제외)
        static string JoinText(XmlElement element, XmlNamespaceManager ns)
        {
            if (element == null) return string.Empty;
            var sb = new StringBuilder();
            foreach (XmlNode t in element.SelectNodes("m:t | m:r/m:t", ns))
                sb.Append(t.InnerText);
            return sb.ToString();
        }

        static int ColumnIndex(string cellRef)
        {
            int col = 0;
            foreach (char ch in cellRef)
            {
                if (ch < 'A' || ch > 'Z') break;
                col = col * 26 + (ch - 'A' + 1);
            }
            return col - 1;
        }

        static XmlDocument Load(ZipArchive zip, string entryPath)
        {
            ZipArchiveEntry entry = zip.GetEntry(entryPath);
            if (entry == null) throw new InvalidDataException(entryPath + " 가 없습니다.");
            var doc = new XmlDocument();
            using (Stream s = entry.Open()) doc.Load(s);
            return doc;
        }

        static XmlNamespaceManager Ns(XmlDocument doc)
        {
            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("m", NsMain);
            return ns;
        }
    }
}
