using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 소지품 · 성장 상태 (일시정지 메뉴가 읽음).
    /// 획득 · 강화 시스템이 아직 없어서, 지금은 인스펙터에서 값을 넣어 화면을 확인한다.
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        public const int RelicSlotCount = 4;
        public const int VigorMax = 10;
        public const int WillMax = 10;
        public const int ShardsPerWill = 3;

        [Serializable]
        public class OwnedItem
        {
            [Tooltip("ITEM.xlsm Item_Master Index")]
            public int index;
            [Min(1)] public int count = 1;
        }

        [Header("체력 · 의지 강화 (자리 잡기용 값)")]
        [Tooltip("체력 강화 획득 수 (하트, 최대 10)")]
        [Range(0, VigorMax)] public int vigorUpgrades = 10;
        [Tooltip("의지 강화 조각 수. 3조각 = 뇌 1개 (최대 30)")]
        [Range(0, WillMax * ShardsPerWill)] public int willShards = 23;

        [Header("레벨업 (무기별, 자리 잡기용 값)")]
        [Min(0)] public int swordLevel = 5;
        [Min(0)] public int hammerLevel = 2;
        [Min(0)] public int spearLevel = 4;

        [Header("무기 — 테이블 아이템 (ITEM Index)")]
        public int swordItem = 101001;
        public int hammerItem = 102001;
        public int spearItem = 103001;

        [Header("유물 칸 4개 — ITEM Index (0 = 빈 칸)")]
        public int[] relicSlots = new int[RelicSlotCount];

        [Header("소지품")]
        [Tooltip("켜면 테이블의 아이템을 모두 가진 것으로 표시 (획득 시스템 전 확인용)")]
        public bool previewOwnAll = true;
        public List<OwnedItem> items = new List<OwnedItem>();

        [Header("몬스터 정보")]
        [Tooltip("켜면 로컬 테이블의 몬스터를 모두 만난 것으로 표시 (도감 시스템 전 확인용)")]
        public bool previewAllMonsters = true;
        [Tooltip("만난 몬스터의 이름 키 (LOCALIZE_CONTENTS Index, 예: 1010101)")]
        public List<int> seenMonsters = new List<int>();

        public event Action Changed;

        void OnValidate()
        {
            if (relicSlots == null || relicSlots.Length != RelicSlotCount)
            {
                var slots = new int[RelicSlotCount];
                if (relicSlots != null) Array.Copy(relicSlots, slots, Mathf.Min(relicSlots.Length, RelicSlotCount));
                relicSlots = slots;
            }
        }

        public int VigorCount => Mathf.Clamp(vigorUpgrades, 0, VigorMax);
        public int WillFull => Mathf.Clamp(willShards / ShardsPerWill, 0, WillMax);
        public int WillPartialShards => WillFull >= WillMax ? 0 : Mathf.Clamp(willShards, 0, WillMax * ShardsPerWill) % ShardsPerWill;

        public int WeaponItem(WeaponType w)
        {
            switch (w)
            {
                case WeaponType.Hammer: return hammerItem;
                case WeaponType.Spear: return spearItem;
                default: return swordItem;
            }
        }

        public int LevelOf(WeaponType w)
        {
            switch (w)
            {
                case WeaponType.Hammer: return hammerLevel;
                case WeaponType.Spear: return spearLevel;
                default: return swordLevel;
            }
        }

        public int CountOf(int index)
        {
            if (index == 0) return 0;
            int n = 0;
            foreach (OwnedItem i in items)
                if (i != null && i.index == index) n += Mathf.Max(1, i.count);
            if (n == 0 && previewOwnAll && GameTables.Items != null && GameTables.Items.Find(index) != null) n = 1;
            return n;
        }

        public bool Owns(int index) => CountOf(index) > 0;

        /// <summary>가진 아이템 (테이블 순서 · Sort_Order 순)</summary>
        public List<ItemTable.Item> OwnedItems()
        {
            var result = new List<ItemTable.Item>();
            ItemTable table = GameTables.Items;
            if (table == null) return result;
            foreach (ItemTable.Item item in table.items)
                if (item != null && Owns(item.index)) result.Add(item);
            result.Sort((a, b) => a.sortOrder != b.sortOrder ? a.sortOrder.CompareTo(b.sortOrder) : a.index.CompareTo(b.index));
            return result;
        }

        public int RelicAt(int slot) => relicSlots != null && slot >= 0 && slot < relicSlots.Length ? relicSlots[slot] : 0;

        /// <summary>slot 에 장착 중이면 그 칸 번호, 아니면 -1</summary>
        public int SlotOfRelic(int index)
        {
            if (index == 0 || relicSlots == null) return -1;
            for (int i = 0; i < relicSlots.Length; i++)
                if (relicSlots[i] == index) return i;
            return -1;
        }

        /// <summary>유물 장착. 다른 칸에 있던 같은 유물은 옮겨 온다. 이미 그 칸에 있으면 해제</summary>
        public void ToggleRelic(int slot, int index)
        {
            if (relicSlots == null || slot < 0 || slot >= relicSlots.Length) return;
            if (relicSlots[slot] == index) relicSlots[slot] = 0;
            else
            {
                int old = SlotOfRelic(index);
                if (old >= 0) relicSlots[old] = 0;
                relicSlots[slot] = index;
            }
            Changed?.Invoke();
        }

        public bool HasSeenMonster(int nameKey) => previewAllMonsters || seenMonsters.Contains(nameKey);
    }
}
