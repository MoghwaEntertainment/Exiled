using System;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    /// <summary>
    /// 모든 데이터 테이블을 한 번에 게임에 반영 — 메뉴 Exiled > 테이블 → 게임 반영 (전체).
    ///   순서: GameConfig → ActionConfig → SKILL(+PROJECTILE) → MONSTER → MapCamera → 로컬 · 아이템 · 어빌리티
    ///   (SKILL 을 MONSTER 보다 먼저: MONSTER 반영이 무브셋 스킬이 SKILL 에 있는지 확인함)
    /// 하나가 실패해도 나머지는 계속하고, 끝에 결과를 한 창에 모아 보여준다. 자세한 바뀐 값 · 경고는 Console.
    /// 엑셀에서 저장하면 그 테이블만 자동 반영되는 것은 그대로. 테이블 하나만 다시 반영하려면 Exiled > 테이블 개별 반영.
    /// </summary>
    public static class TableImportAll
    {
        [MenuItem("Exiled/테이블 → 게임 반영 (전체)", priority = 20)]
        public static void ImportAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("테이블 반영", "Play 를 멈춘 뒤 실행하세요.", "확인");
                return;
            }
            var result = new StringBuilder();
            Run(result, "GameConfig", () => ActionConfigImporter.ImportGameConfig(false));
            Run(result, "ActionConfig", () => ActionConfigImporter.Import(false));
            Run(result, "SKILL · PROJECTILE", () => SkillTableImporter.Import(false));
            Run(result, "MONSTER", () => MonsterTableImporter.Import(false));
            Run(result, "MapCamera", () => MapCameraImporter.Import(false));
            string items = null;
            Run(result, "로컬 · 아이템 · 어빌리티", () => items = GameTableImporter.ImportAll());
            if (items != null) result.AppendLine("   " + items);
            AssetDatabase.SaveAssets();
            Debug.Log("[Exiled] 테이블 전체 반영\n" + result);
            EditorUtility.DisplayDialog("테이블 전체 반영", result + "\n바뀐 값 · 경고는 Console 을 보세요.", "확인");
        }

        static void Run(StringBuilder result, string name, Action import)
        {
            try
            {
                import();
                result.AppendLine("○ " + name);
            }
            catch (Exception e)
            {
                result.AppendLine($"✕ {name} — {e.Message}");
                Debug.LogException(e);
            }
        }
    }
}
