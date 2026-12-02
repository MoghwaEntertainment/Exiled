using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    public enum GameLanguage { Korean, English, Japanese, ChineseTraditional, ChineseSimplified }

    /// <summary>
    /// 로컬 테이블. 원본은 Assets/Table/LOCALIZE_CONTENTS.xlsm 의 LOCALIZE_CONTENTS 시트 (GameTableImporter 가 반영).
    /// 게임에서는 Localize.Get(인덱스) 로 읽는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Localize Table", fileName = "LocalizeTable")]
    public class LocalizeTable : ScriptableObject
    {
        public const string ResourcePath = "Tables/LocalizeTable";

        [Serializable]
        public class Row
        {
            public int index;
            public string korean;
            public string english;
            public string japanese;
            public string chineseT;
            public string chineseS;

            public string Get(GameLanguage language)
            {
                switch (language)
                {
                    case GameLanguage.English: return english;
                    case GameLanguage.Japanese: return japanese;
                    case GameLanguage.ChineseTraditional: return chineseT;
                    case GameLanguage.ChineseSimplified: return chineseS;
                    default: return korean;
                }
            }
        }

        public List<Row> rows = new List<Row>();
    }

    /// <summary>
    /// 로컬 텍스트 조회. Resources/Tables/LocalizeTable 을 처음 쓸 때 읽어 둔다.
    /// 키가 없거나 그 언어 칸이 비었으면 한국어 → fallback 순서로 쓴다.
    /// </summary>
    public static class Localize
    {
        public static GameLanguage Language = GameLanguage.Korean;

        static Dictionary<int, LocalizeTable.Row> map;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => map = null;

        public static bool IsLoaded => Map.Count > 0;

        static Dictionary<int, LocalizeTable.Row> Map
        {
            get
            {
                if (map != null) return map;
                map = new Dictionary<int, LocalizeTable.Row>();
                var table = Resources.Load<LocalizeTable>(LocalizeTable.ResourcePath);
                if (table == null)
                {
                    Debug.LogWarning("[Exiled] Resources/" + LocalizeTable.ResourcePath + " 가 없어 기본 한국어로 표시합니다. (메뉴 Exiled > 테이블 → 게임 반영 (아이템 · 어빌리티 · 로컬))");
                    return map;
                }
                foreach (LocalizeTable.Row row in table.rows)
                    if (row != null && !map.ContainsKey(row.index)) map.Add(row.index, row);
                return map;
            }
        }

        /// <summary>테이블을 다시 읽음 (에디터에서 테이블을 반영한 뒤)</summary>
        public static void Reload() => map = null;

        public static bool Has(int key) => Map.ContainsKey(key);

        /// <summary>등록된 인덱스 전체 (몬스터 목록처럼 인덱스 범위로 찾을 때)</summary>
        public static IEnumerable<int> Keys => Map.Keys;

        public static string Get(int key, string fallback = null)
        {
            if (Map.TryGetValue(key, out LocalizeTable.Row row))
            {
                string s = row.Get(Language);
                if (string.IsNullOrEmpty(s) && Language != GameLanguage.Korean) s = row.korean;
                if (!string.IsNullOrEmpty(s)) return s;
            }
            return fallback ?? ("#" + key);
        }
    }
}
