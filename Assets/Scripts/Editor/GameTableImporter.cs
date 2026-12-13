using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    /// <summary>
    /// 데이터 테이블 → 게임 (일시정지 · 인벤토리용).
    ///   Assets/Table/LOCALIZE_CONTENTS.xlsm  (LOCALIZE_CONTENTS 시트)          → Assets/Resources/Tables/LocalizeTable.asset
    ///   Assets/Table/ITEM.xlsm               (Item_Master · Equip_Stats 시트)   → Assets/Resources/Tables/ItemTable.asset
    ///   Assets/Table/ABILITY.xlsm            (Ability 시트)                     → Assets/Resources/Tables/AbilityTable.asset
    /// 엑셀에서 저장한 뒤 Unity 로 돌아오면 자동으로 다시 반영된다. 수동: 메뉴 Exiled > 테이블 → 게임 반영 (전체).
    ///   is_use = None → 그 행은 건너뜀,  '~' 로 시작하는 열은 설명용 (읽지 않음)
    /// </summary>
    public class GameTableImporter : AssetPostprocessor
    {
        public const string LocalizePath = "Assets/Table/LOCALIZE_CONTENTS.xlsm";
        public const string ItemPath = "Assets/Table/ITEM.xlsm";
        public const string AbilityPath = "Assets/Table/ABILITY.xlsm";
        const string OutFolder = "Assets/Resources/Tables";
        const string LocalizeAsset = OutFolder + "/LocalizeTable.asset";
        const string ItemAsset = OutFolder + "/ItemTable.asset";
        const string AbilityAsset = OutFolder + "/AbilityTable.asset";

        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            bool loc = false, item = false, ability = false;
            foreach (string path in importedAssets)
            {
                if (Same(path, LocalizePath)) loc = true;
                else if (Same(path, ItemPath)) item = true;
                else if (Same(path, AbilityPath)) ability = true;
            }
            if (!loc && !item && !ability) return;
            EditorApplication.delayCall += () =>
            {
                if (loc) ImportLocalize();
                if (item) ImportItems();
                if (ability) ImportAbilities();
            };
        }

        /// <summary>테이블 에셋이 아직 없으면 (처음 열 때) 한 번 만들어 둔다</summary>
        [InitializeOnLoadMethod]
        static void ImportIfMissing()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(LocalizeAsset) && File.Exists(LocalizePath)) ImportLocalize();
                if (!File.Exists(ItemAsset) && File.Exists(ItemPath)) ImportItems();
                if (!File.Exists(AbilityAsset) && File.Exists(AbilityPath)) ImportAbilities();
            };
        }

        /// <summary>로컬 · 아이템 · 어빌리티 전부 (한꺼번에 반영 메뉴용). 결과 한 줄</summary>
        internal static string ImportAll()
        {
            int loc = ImportLocalize(), items = ImportItems(), abilities = ImportAbilities();
            return $"로컬 {loc}행 · 아이템 {items}행 · 어빌리티 {abilities}행";
        }

        [MenuItem("Exiled/테이블 개별 반영/아이템 · 어빌리티 · 로컬", priority = 46)]
        static void ImportFromMenu()
        {
            int loc = ImportLocalize(), items = ImportItems(), abilities = ImportAbilities();
            EditorUtility.DisplayDialog("테이블 반영",
                $"로컬 {loc}행 · 아이템 {items}행 · 어빌리티 {abilities}행 반영\n자세한 내용은 Console 을 보세요.", "확인");
        }

        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        // ───────────────────────── LOCALIZE_CONTENTS ─────────────────────────

        static int ImportLocalize()
        {
            var report = new StringBuilder();
            int warnings = 0;
            var rows = new List<LocalizeTable.Row>();
            if (!TryRead(LocalizePath, "LOCALIZE_CONTENTS", out SortedDictionary<int, Dictionary<int, string>> sheet)) return -1;
            try
            {
                int headerRow = FindHeaderRow(sheet, "Index", out Dictionary<int, string> header);
                int cIndex = FindColumn(header, "Index"), cUse = FindColumn(header, "is_use");
                int cKo = FindColumn(header, "Korean"), cEn = FindColumn(header, "English"), cJa = FindColumn(header, "Japanese");
                int cCt = FindColumn(header, "Chinese_T"), cCs = FindColumn(header, "Chinese_S");
                if (cKo < 0) throw new InvalidDataException("Korean 열이 없습니다.");

                var seen = new HashSet<int>();
                foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
                {
                    if (row.Key <= headerRow) continue;
                    Dictionary<int, string> cells = row.Value;
                    if (!TryInt(Get(cells, cIndex), out int index)) continue;
                    if (IsUnused(cells, cUse)) continue;
                    if (!seen.Add(index))
                    {
                        report.AppendLine($"  ! {row.Key}행 {index}: 중복 Index — 먼저 나온 행을 씀");
                        warnings++;
                        continue;
                    }
                    rows.Add(new LocalizeTable.Row
                    {
                        index = index,
                        korean = Get(cells, cKo),
                        english = Get(cells, cEn),
                        japanese = Get(cells, cJa),
                        chineseT = Get(cells, cCt),
                        chineseS = Get(cells, cCs),
                    });
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Exiled] {LocalizePath} 형식 오류: {e.Message}");
                return -1;
            }

            LocalizeTable asset = GetOrCreate<LocalizeTable>(LocalizeAsset);
            asset.rows = rows;
            Save(asset);
            Localize.Reload();
            Log($"[Exiled] LOCALIZE_CONTENTS 반영 — {rows.Count}행, 경고 {warnings}개", report, warnings);
            return rows.Count;
        }

        // ───────────────────────── ITEM ─────────────────────────

        static int ImportItems()
        {
            var report = new StringBuilder();
            int warnings = 0;
            var items = new List<ItemTable.Item>();
            var stats = new List<ItemTable.EquipStats>();
            if (!TryRead(ItemPath, "Item_Master", out SortedDictionary<int, Dictionary<int, string>> master)) return -1;
            if (!TryRead(ItemPath, "Equip_Stats", out SortedDictionary<int, Dictionary<int, string>> equip)) equip = null;
            try
            {
                int headerRow = FindHeaderRow(master, "Index", out Dictionary<int, string> h);
                int cIndex = FindColumn(h, "Index"), cUse = FindColumn(h, "is_use");
                int cName = FindColumn(h, "Name_Key"), cDesc = FindColumn(h, "Description_Key");
                int cType = FindColumn(h, "Item_Type"), cSub = FindColumn(h, "Sub_Type"), cRarity = FindColumn(h, "Rarity");
                int cStack = FindColumn(h, "Stack_Max"), cCat = FindColumn(h, "Sort_Category"), cOrder = FindColumn(h, "Sort_Order");
                int cStat = FindColumn(h, "Stat_Index");
                int cIcon = FindColumn(h, "Icon"); // 없어도 됨 — 아이콘 파일 이름 (Assets/UI/Icons, 확장자 없이)

                var seen = new HashSet<int>();
                foreach (KeyValuePair<int, Dictionary<int, string>> row in master)
                {
                    if (row.Key <= headerRow) continue;
                    Dictionary<int, string> cells = row.Value;
                    if (!TryInt(Get(cells, cIndex), out int index)) continue;
                    if (IsUnused(cells, cUse)) continue;
                    if (!seen.Add(index))
                    {
                        report.AppendLine($"  ! Item_Master {row.Key}행 {index}: 중복 Index — 먼저 나온 행을 씀");
                        warnings++;
                        continue;
                    }
                    TryInt(Get(cells, cName), out int nameKey);
                    TryInt(Get(cells, cDesc), out int descKey);
                    if (!TryInt(Get(cells, cStack), out int stack)) stack = 1;
                    TryInt(Get(cells, cOrder), out int order);
                    TryInt(Get(cells, cStat), out int stat);
                    items.Add(new ItemTable.Item
                    {
                        index = index,
                        nameKey = nameKey,
                        descriptionKey = descKey,
                        itemType = Get(cells, cType).Trim(),
                        subType = Get(cells, cSub).Trim(),
                        rarity = Get(cells, cRarity).Trim(),
                        stackMax = Mathf.Max(1, stack),
                        sortCategory = Get(cells, cCat).Trim(),
                        sortOrder = order,
                        statIndex = stat,
                        icon = Get(cells, cIcon).Trim(),
                    });
                }

                if (equip != null) stats = ReadEquipStats(equip, report, ref warnings);
                else
                {
                    report.AppendLine("  ! Equip_Stats 시트를 읽지 못해 장비 스탯 없이 반영");
                    warnings++;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Exiled] {ItemPath} 형식 오류: {e.Message}");
                return -1;
            }

            ItemTable asset = GetOrCreate<ItemTable>(ItemAsset);
            asset.items = items;
            asset.equipStats = stats;
            Save(asset);
            Log($"[Exiled] ITEM 반영 — 아이템 {items.Count}행 · 장비 스탯 {stats.Count}행, 경고 {warnings}개", report, warnings);
            return items.Count;
        }

        // Index / is_use / Equipment_Type / Ability(아래 행: Ability · Value 반복) / Enhance_ID / Moveset_ID
        static List<ItemTable.EquipStats> ReadEquipStats(SortedDictionary<int, Dictionary<int, string>> sheet, StringBuilder report, ref int warnings)
        {
            var result = new List<ItemTable.EquipStats>();
            int headerRow = FindHeaderRow(sheet, "Index", out Dictionary<int, string> h);
            int cIndex = FindColumn(h, "Index"), cUse = FindColumn(h, "is_use"), cType = FindColumn(h, "Equipment_Type");
            int cStr = FindColumn(h, "STR_Scaling"), cDex = FindColumn(h, "DEX_Scaling");
            int cEnhance = FindColumn(h, "Enhance_ID"), cMoveset = FindColumn(h, "Moveset_ID");

            var pairs = new List<int>(); // Ability 열 (바로 오른쪽이 Value)
            int dataStart = headerRow + 1;
            if (sheet.TryGetValue(headerRow + 1, out Dictionary<int, string> sub))
            {
                foreach (KeyValuePair<int, string> cell in sub)
                {
                    if (!string.Equals((cell.Value ?? "").Trim(), "Ability", StringComparison.OrdinalIgnoreCase)) continue;
                    if (sub.TryGetValue(cell.Key + 1, out string next) && string.Equals((next ?? "").Trim(), "Value", StringComparison.OrdinalIgnoreCase))
                        pairs.Add(cell.Key);
                }
                if (pairs.Count > 0) dataStart = headerRow + 2;
            }
            pairs.Sort();
            if (pairs.Count == 0)
            {
                report.AppendLine("  ! Equip_Stats: Ability / Value 하위 헤더를 찾지 못함 — 어빌리티 없이 반영");
                warnings++;
            }

            var seen = new HashSet<int>();
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                if (row.Key < dataStart) continue;
                Dictionary<int, string> cells = row.Value;
                if (!TryInt(Get(cells, cIndex), out int index)) continue;
                if (IsUnused(cells, cUse)) continue;
                if (!seen.Add(index))
                {
                    report.AppendLine($"  ! Equip_Stats {row.Key}행 {index}: 중복 Index — 먼저 나온 행을 씀");
                    warnings++;
                    continue;
                }
                var s = new ItemTable.EquipStats
                {
                    index = index,
                    equipmentType = Get(cells, cType).Trim(),
                    strScaling = Get(cells, cStr).Trim(),
                    dexScaling = Get(cells, cDex).Trim(),
                    enhanceId = Get(cells, cEnhance).Trim(),
                    movesetId = Get(cells, cMoveset).Trim(),
                };
                foreach (int col in pairs)
                {
                    string ability = Get(cells, col).Trim();
                    if (ability.Length == 0 || string.Equals(ability, "NONE", StringComparison.OrdinalIgnoreCase)) continue;
                    TryInt(Get(cells, col + 1), out int value);
                    s.abilities.Add(new ItemTable.AbilityValue { ability = ability, value = value });
                }
                result.Add(s);
            }
            return result;
        }

        // ───────────────────────── ABILITY ─────────────────────────

        static int ImportAbilities()
        {
            var report = new StringBuilder();
            int warnings = 0;
            var rows = new List<AbilityTable.Row>();
            if (!TryRead(AbilityPath, "Ability", out SortedDictionary<int, Dictionary<int, string>> sheet)) return -1;
            try
            {
                int headerRow = FindHeaderRow(sheet, "Index", out Dictionary<int, string> h);
                int cIndex = FindColumn(h, "Index"), cUse = FindColumn(h, "is_use"), cName = FindColumn(h, "Name_Key");
                int cEnum = FindColumn(h, "ENUM_Name"), cData = FindColumn(h, "Data_Type"), cMax = FindColumn(h, "Limit_Max");
                if (cEnum < 0) throw new InvalidDataException("ENUM_Name 열이 없습니다.");

                var seen = new HashSet<int>();
                foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
                {
                    if (row.Key <= headerRow) continue;
                    Dictionary<int, string> cells = row.Value;
                    if (!TryInt(Get(cells, cIndex), out int index)) continue;
                    if (IsUnused(cells, cUse)) continue;
                    if (!seen.Add(index))
                    {
                        report.AppendLine($"  ! {row.Key}행 {index}: 중복 Index — 먼저 나온 행을 씀");
                        warnings++;
                        continue;
                    }
                    TryInt(Get(cells, cName), out int nameKey);
                    TryInt(Get(cells, cData), out int dataType);
                    TryInt(Get(cells, cMax), out int limitMax);
                    rows.Add(new AbilityTable.Row
                    {
                        index = index,
                        nameKey = nameKey,
                        enumName = Get(cells, cEnum).Trim(),
                        dataType = dataType,
                        limitMax = limitMax,
                    });
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Exiled] {AbilityPath} 형식 오류: {e.Message}");
                return -1;
            }

            AbilityTable asset = GetOrCreate<AbilityTable>(AbilityAsset);
            asset.rows = rows;
            Save(asset);
            Log($"[Exiled] ABILITY 반영 — {rows.Count}행, 경고 {warnings}개", report, warnings);
            return rows.Count;
        }

        // ───────────────────────── 공용 ─────────────────────────

        static bool TryRead(string path, string sheetName, out SortedDictionary<int, Dictionary<int, string>> sheet)
        {
            sheet = null;
            if (!File.Exists(path))
            {
                Debug.LogWarning("[Exiled] 테이블이 없습니다: " + path);
                return false;
            }
            try
            {
                sheet = XlsxReader.ReadSheet(path, sheetName);
                return true;
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[Exiled] {path} 를 읽지 못했습니다. 엑셀이 저장 중이면 잠시 뒤 메뉴(Exiled > 테이블 → 게임 반영 (전체))로 다시 실행하세요.\n{e.Message}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[Exiled] {path} ({sheetName}) 형식 오류: {e.Message}");
            }
            return false;
        }

        static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Resources", "Tables");
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void Save(ScriptableObject asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        static void Log(string title, StringBuilder report, int warnings)
        {
            string text = report.Length > 0 ? title + "\n" + report : title;
            if (warnings > 0) Debug.LogWarning(text);
            else Debug.Log(text);
        }

        static int FindHeaderRow(SortedDictionary<int, Dictionary<int, string>> sheet, string name, out Dictionary<int, string> header)
        {
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                if (FindColumn(row.Value, name) < 0) continue;
                header = row.Value;
                return row.Key;
            }
            throw new InvalidDataException($"'{name}' 헤더를 찾지 못했습니다.");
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

        static bool IsUnused(Dictionary<int, string> cells, int colUse) =>
            string.Equals(Get(cells, colUse).Trim(), "None", StringComparison.OrdinalIgnoreCase);

        /// <summary>숫자로 저장된 값(1010, 1010.0, 1.9E7)을 정수로</summary>
        static bool TryInt(string raw, out int value)
        {
            value = 0;
            string s = (raw ?? string.Empty).Trim();
            if (s.Length == 0) return false;
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return false;
            if (d > int.MaxValue || d < int.MinValue) return false;
            value = (int)Math.Round(d);
            return true;
        }
    }
}
