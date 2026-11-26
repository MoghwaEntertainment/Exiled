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
    /// 데이터 테이블 → 카메라 세팅.
    ///   Assets/Table/MapCamera.xlsm 의 MapCamera 시트
    ///   (Index / is_use / Camera_Offset(X, Y, X_Facing) / Trigger_Index / CamArea_Index)
    ///   CamArea_Index = 카메라 이동 영역 (예전 열 이름 CamBlocker_Index 도 읽음)
    ///   X = 월드 기준, X_Facing = 바라보는 방향 기준 (예전 열 이름 X(ABS) 도 읽음)
    ///   → Assets/Data/MapCameraTable.asset
    /// 엑셀에서 저장한 뒤 Unity 로 돌아오면 자동으로 다시 반영된다. 수동: 메뉴 Exiled > 테이블 → 게임 반영 (MapCamera).
    ///   is_use = None → 그 행은 건너뜀,  '~' 로 시작하는 열은 설명용
    /// </summary>
    public class MapCameraImporter : AssetPostprocessor
    {
        public const string TablePath = "Assets/Table/MapCamera.xlsm";
        public const string AssetPath = "Assets/Data/MapCameraTable.asset";
        const string SheetName = "MapCamera";

        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            foreach (string path in importedAssets)
            {
                if (!string.Equals(path, TablePath, StringComparison.OrdinalIgnoreCase)) continue;
                EditorApplication.delayCall += () => Import(false);
                return;
            }
        }

        [MenuItem("Exiled/테이블 → 게임 반영 (MapCamera)", priority = 21)]
        static void ImportFromMenu() => Import(true);

        /// <summary>테이블을 읽어 에셋에 반영하고 에셋을 돌려준다 (테이블이 없거나 읽기 실패면 기존 에셋 그대로)</summary>
        public static MapCameraTable Import(bool showDialog)
        {
            MapCameraTable asset = GetOrCreateAsset();
            if (!File.Exists(TablePath))
            {
                Debug.LogWarning("[Exiled] 테이블이 없습니다: " + TablePath);
                return asset;
            }

            var report = new StringBuilder();
            int warnings = 0;
            List<MapCameraTable.Row> rows;
            try
            {
                rows = Read(TablePath, report, ref warnings);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[Exiled] {TablePath} 를 읽지 못했습니다. 엑셀이 저장 중이면 잠시 뒤 메뉴(Exiled > 테이블 → 게임 반영 (MapCamera))로 다시 실행하세요.\n{e.Message}");
                return asset;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Exiled] {TablePath} 형식 오류: {e.Message}");
                return asset;
            }

            Undo.RecordObject(asset, "MapCamera 반영");
            asset.rows = rows;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);

            var summary = new StringBuilder($"[Exiled] MapCamera 반영 — {rows.Count}행, 경고 {warnings}개");
            foreach (MapCameraTable.Row r in rows)
                summary.Append($"\n  {r.index}: Offset X {r.offset.x} / Y {r.offset.y} / X_Facing {r.xFacing}  Trigger {r.triggerIndex}  CamArea {r.camAreaIndex}");
            if (report.Length > 0) summary.Append('\n').Append(report);
            if (warnings > 0) Debug.LogWarning(summary.ToString());
            else Debug.Log(summary.ToString());

            if (showDialog)
                EditorUtility.DisplayDialog("MapCamera", $"{rows.Count}행 반영, 경고 {warnings}개\n자세한 내용은 Console 을 보세요.", "확인");
            return asset;
        }

        static MapCameraTable GetOrCreateAsset()
        {
            var asset = AssetDatabase.LoadAssetAtPath<MapCameraTable>(AssetPath);
            if (asset != null) return asset;
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            asset = ScriptableObject.CreateInstance<MapCameraTable>();
            AssetDatabase.CreateAsset(asset, AssetPath);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static List<MapCameraTable.Row> Read(string path, StringBuilder report, ref int warnings)
        {
            SortedDictionary<int, Dictionary<int, string>> sheet = XlsxReader.ReadSheet(path, SheetName);

            int headerRow = -1;
            Dictionary<int, string> header = null;
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                if (FindColumn(row.Value, "Index") < 0) continue;
                headerRow = row.Key;
                header = row.Value;
                break;
            }
            if (header == null) throw new InvalidDataException($"{SheetName} 시트에서 Index 헤더를 찾지 못했습니다.");

            int colIndex = FindColumn(header, "Index");
            int colUse = FindColumn(header, "is_use");
            int colOffset = FindColumn(header, "Camera_Offset");
            int colTrigger = FindColumn(header, "Trigger_Index");
            int colArea = FindColumn(header, "CamArea_Index");
            if (colArea < 0) colArea = FindColumn(header, "CamBlocker_Index"); // 예전 이름

            // Camera_Offset 아래 행의 X / Y / X_Facing 하위 헤더
            int colX = colOffset, colY = colOffset >= 0 ? colOffset + 1 : -1, colXFacing = -1;
            int dataStart = headerRow + 1;
            if (sheet.TryGetValue(headerRow + 1, out Dictionary<int, string> sub))
            {
                int x = FindColumn(sub, "X"), y = FindColumn(sub, "Y"), xa = FindColumn(sub, "X_Facing");
                if (xa < 0) xa = FindColumn(sub, "X(ABS)"); // 예전 이름
                if (x >= 0 || y >= 0 || xa >= 0)
                {
                    if (x >= 0) colX = x;
                    if (y >= 0) colY = y;
                    colXFacing = xa;
                    dataStart = headerRow + 2;
                }
            }
            if (colXFacing < 0)
            {
                report.AppendLine("  ! Camera_Offset X_Facing 열이 없음 — 0 으로 처리");
                warnings++;
            }
            if (colX < 0 || colY < 0)
            {
                report.AppendLine("  ! Camera_Offset X / Y 열을 찾지 못함 — Offset 0 으로 처리");
                warnings++;
            }

            var result = new List<MapCameraTable.Row>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<int, Dictionary<int, string>> row in sheet)
            {
                if (row.Key < dataStart) continue;
                Dictionary<int, string> cells = row.Value;
                string rawIndex = Get(cells, colIndex).Trim();
                if (rawIndex.Length == 0) continue;
                string index = Normalize(rawIndex);
                if (string.Equals(Get(cells, colUse).Trim(), "None", StringComparison.OrdinalIgnoreCase)) continue;
                if (!seen.Add(index))
                {
                    report.AppendLine($"  ! {row.Key}행 {index}: 중복 Index — 먼저 나온 행을 씀");
                    warnings++;
                    continue;
                }
                result.Add(new MapCameraTable.Row
                {
                    index = index,
                    offset = new Vector2(Number(cells, colX, row.Key, "Camera_Offset.X", report, ref warnings),
                                         Number(cells, colY, row.Key, "Camera_Offset.Y", report, ref warnings)),
                    xFacing = Number(cells, colXFacing, row.Key, "Camera_Offset.X_Facing", report, ref warnings),
                    triggerIndex = Normalize(Get(cells, colTrigger)),
                    camAreaIndex = Normalize(Get(cells, colArea)),
                });
            }
            return result;
        }

        static float Number(Dictionary<int, string> cells, int col, int row, string name, StringBuilder report, ref int warnings)
        {
            string raw = Get(cells, col).Trim();
            if (raw.Length == 0) return 0f; // 템플릿 Default = 0
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return (float)v;
            report.AppendLine($"  ! {row}행 {name}: 숫자가 아닌 값 '{raw}' — 0 으로 처리");
            warnings++;
            return 0f;
        }

        /// <summary>숫자로 저장된 인덱스(1010, 1010.0)를 "1010" 으로. 빈칸은 "0"</summary>
        static string Normalize(string raw)
        {
            string s = raw.Trim();
            if (s.Length == 0) return "0";
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && Math.Abs(d - Math.Round(d)) < 1e-9)
                return ((long)Math.Round(d)).ToString(CultureInfo.InvariantCulture);
            return s;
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
}
