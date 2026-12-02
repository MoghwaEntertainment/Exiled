using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 어빌리티 테이블. 원본은 Assets/Table/ABILITY.xlsm 의 Ability 시트 (GameTableImporter 가 반영).
    /// 장비 스탯(ItemTable.EquipStats)의 ability 이름(ENUM_Name)으로 찾는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Ability Table", fileName = "AbilityTable")]
    public class AbilityTable : ScriptableObject
    {
        public const string ResourcePath = "Tables/AbilityTable";

        [Serializable]
        public class Row
        {
            public int index;
            public int nameKey;
            [Tooltip("ENUM_Name (예: PHYSICAL_ATTACK)")]
            public string enumName;
            public int dataType;
            public int limitMax;

            public string Name => nameKey != 0 ? Localize.Get(nameKey, enumName) : enumName;
        }

        public List<Row> rows = new List<Row>();

        [NonSerialized] Dictionary<string, Row> byEnum;

        void OnEnable() => byEnum = null;

        public Row Find(string enumName)
        {
            if (string.IsNullOrEmpty(enumName)) return null;
            if (byEnum == null)
            {
                byEnum = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
                foreach (Row r in rows)
                    if (r != null && !string.IsNullOrEmpty(r.enumName) && !byEnum.ContainsKey(r.enumName)) byEnum.Add(r.enumName, r);
            }
            return byEnum.TryGetValue(enumName, out Row row) ? row : null;
        }

        /// <summary>표시용 이름. 테이블에 없으면 ENUM 이름 그대로</summary>
        public string NameOf(string enumName)
        {
            Row r = Find(enumName);
            return r != null ? r.Name : enumName;
        }
    }

    /// <summary>Resources/Tables 의 게임 테이블 (처음 쓸 때 읽어 둠)</summary>
    public static class GameTables
    {
        static ItemTable items;
        static AbilityTable abilities;
        static bool itemsLoaded, abilitiesLoaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            items = null;
            abilities = null;
            itemsLoaded = abilitiesLoaded = false;
        }

        public static ItemTable Items
        {
            get
            {
                if (!itemsLoaded)
                {
                    itemsLoaded = true;
                    items = Resources.Load<ItemTable>(ItemTable.ResourcePath);
                    if (items == null) Debug.LogWarning("[Exiled] Resources/" + ItemTable.ResourcePath + " 가 없습니다. (메뉴 Exiled > 테이블 → 게임 반영 (아이템 · 어빌리티 · 로컬))");
                }
                return items;
            }
        }

        public static AbilityTable Abilities
        {
            get
            {
                if (!abilitiesLoaded)
                {
                    abilitiesLoaded = true;
                    abilities = Resources.Load<AbilityTable>(AbilityTable.ResourcePath);
                    if (abilities == null) Debug.LogWarning("[Exiled] Resources/" + AbilityTable.ResourcePath + " 가 없습니다. (메뉴 Exiled > 테이블 → 게임 반영 (아이템 · 어빌리티 · 로컬))");
                }
                return abilities;
            }
        }

        public static void Reload()
        {
            ResetStatics();
            Localize.Reload();
        }
    }
}
