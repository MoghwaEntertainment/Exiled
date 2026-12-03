using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 아이템 테이블. 원본은 Assets/Table/ITEM.xlsm 의 Item_Master · Equip_Stats 시트 (GameTableImporter 가 반영).
    /// 이름 · 설명은 Name_Key / Description_Key 로 로컬 테이블에서 읽는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Item Table", fileName = "ItemTable")]
    public class ItemTable : ScriptableObject
    {
        public const string ResourcePath = "Tables/ItemTable";

        [Serializable]
        public class Item
        {
            public int index;
            public int nameKey;
            public int descriptionKey;
            [Tooltip("OTHER / WEAPON / ARMOR / ACCESSORY")]
            public string itemType;
            [Tooltip("SWORD / HAMMER / SPEAR / ... / RING / POTION / KEY_ITEM ...")]
            public string subType;
            public string rarity;
            public int stackMax = 1;
            [Tooltip("인벤 분류: WEAPON / ARMOR / ACCESSORY / OTHER / CONSUMABLE / CRAFT_MATERIAL / KEY_ITEM")]
            public string sortCategory;
            public int sortOrder;
            [Tooltip("Equip_Stats Index (장비만)")]
            public int statIndex;
            [Tooltip("아이콘 파일 이름 (Item_Master 의 Icon 열, 예: icon_relic_bell). 비면 분류 기본 아이콘")]
            public string icon;

            public string Name => Localize.Get(nameKey, "#" + index);
            public string Description => Localize.Get(descriptionKey, string.Empty);
        }

        [Serializable]
        public class AbilityValue
        {
            [Tooltip("ABILITY.xlsm 의 ENUM_Name")]
            public string ability;
            public int value;
        }

        [Serializable]
        public class EquipStats
        {
            public int index;
            public string equipmentType;
            [Tooltip("근력 보정 등급 (S / A / B / C / D / E / NONE)")]
            public string strScaling;
            [Tooltip("기량 보정 등급 (S / A / B / C / D / E / NONE)")]
            public string dexScaling;
            public List<AbilityValue> abilities = new List<AbilityValue>();
            public string enhanceId;
            public string movesetId;

            public int Get(string ability)
            {
                foreach (AbilityValue a in abilities)
                    if (a != null && string.Equals(a.ability, ability, StringComparison.OrdinalIgnoreCase)) return a.value;
                return 0;
            }

            public bool Has(string ability)
            {
                foreach (AbilityValue a in abilities)
                    if (a != null && string.Equals(a.ability, ability, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
        }

        public List<Item> items = new List<Item>();
        public List<EquipStats> equipStats = new List<EquipStats>();

        [NonSerialized] Dictionary<int, Item> itemMap;
        [NonSerialized] Dictionary<int, EquipStats> statMap;

        void OnEnable()
        {
            itemMap = null;
            statMap = null;
        }

        public Item Find(int index)
        {
            if (itemMap == null)
            {
                itemMap = new Dictionary<int, Item>();
                foreach (Item i in items)
                    if (i != null && !itemMap.ContainsKey(i.index)) itemMap.Add(i.index, i);
            }
            return itemMap.TryGetValue(index, out Item item) ? item : null;
        }

        public EquipStats FindStats(int index)
        {
            if (index == 0) return null;
            if (statMap == null)
            {
                statMap = new Dictionary<int, EquipStats>();
                foreach (EquipStats s in equipStats)
                    if (s != null && !statMap.ContainsKey(s.index)) statMap.Add(s.index, s);
            }
            return statMap.TryGetValue(index, out EquipStats stats) ? stats : null;
        }

        public EquipStats StatsOf(Item item) => item != null ? FindStats(item.statIndex) : null;
    }
}
