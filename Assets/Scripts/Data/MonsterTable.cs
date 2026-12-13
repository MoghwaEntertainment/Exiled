using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    public enum MonsterBodyType { Ground, Flying }

    /// <summary>몬스터 행동 모드. Dummy = 서서 맞기만, Combat = 어그로 규칙대로 전투, SkillLoop = 바로 추적하며 지정 스킬 반복</summary>
    public enum MonsterAiMode { Dummy, Combat, SkillLoop }

    /// <summary>
    /// 몬스터 테이블 (런타임용). 원본 Assets/Table/MONSTER.xlsm 의 Monster · Monster_Moveset · Monster_Group 시트 → MonsterTableImporter 가
    /// Assets/Resources/Tables/MonsterTable.asset 으로 반영한다.
    /// 몬스터 공격 수치는 SKILL 테이블(MONSTER_ATK 행), 감지 · 어그로 거리는 GameConfig(Aggro_*).
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Monster Table", fileName = "MonsterTable")]
    public class MonsterTable : ScriptableObject
    {
        public const string ResourcePath = "Tables/MonsterTable";
        public const string AssetPath = "Assets/Resources/Tables/MonsterTable.asset";

        [Serializable]
        public class Row
        {
            public string index;
            public int nameKey;
            /// <summary>~Name (설명 열) — 소환 패널 표시용</summary>
            public string name;
            public MonsterBodyType bodyType;
            public MonsterAiMode aiMode = MonsterAiMode.Combat;
            public string movesetId;
            public Vector2 size = new Vector2(1f, 1.5f);
            public float eyeHeight = 1.3f;
            /// <summary>비행형: 땅에서 떠 있는 높이 (m)</summary>
            public float hoverHeight;
            public float moveSpeed = 3.5f;
            public float hp = 100f;
            public float staggerEndurance = 30f;
            public float bleedThreshold = 10f;
            public float armor;
            public float slashNegation;
            public float strikeNegation;
            public float thrustNegation;
            public float fireNegation;
            public float electricNegation;

            public string Label => string.IsNullOrEmpty(name) ? index : name;
        }

        [Serializable]
        public class MovesetNode
        {
            public string nodeId;
            public string group;
            public string skillId;
            public int weight = 1;
            public string prevNodeId;
            public string memo;
        }

        /// <summary>무리 (Monster_Group 시트) 한 마리</summary>
        [Serializable]
        public class GroupMember
        {
            public string id;
            public string group;
            public string monsterId;
            /// <summary>플레이어 기준 (m). + = 플레이어가 바라보는 쪽</summary>
            public float offsetX;
            public MonsterAiMode aiMode = MonsterAiMode.Combat;
            public string memo;
        }

        public List<Row> rows = new List<Row>();
        public List<MovesetNode> moveset = new List<MovesetNode>();
        public List<GroupMember> groups = new List<GroupMember>();

        static MonsterTable instance;

        /// <summary>Resources/Tables/MonsterTable. 없으면 null (Exiled > 테이블 → 게임 반영 (MONSTER) 을 먼저 실행)</summary>
        public static MonsterTable Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<MonsterTable>(ResourcePath);
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        public Row Get(string index)
        {
            foreach (Row r in rows)
                if (r != null && r.index == index) return r;
            return null;
        }

        /// <summary>그 스킬이 무브셋에 들어 있는 첫 몬스터 (없으면 null)</summary>
        public Row FindUser(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            foreach (Row r in rows)
            {
                if (r == null || string.IsNullOrEmpty(r.movesetId)) continue;
                foreach (MovesetNode n in moveset)
                    if (n != null && n.group == r.movesetId && n.skillId == skillId) return r;
            }
            return null;
        }

        /// <summary>이 몬스터의 무브셋에 그 스킬이 있는가</summary>
        public bool Uses(Row row, string skillId)
        {
            if (row == null || string.IsNullOrEmpty(row.movesetId)) return false;
            foreach (MovesetNode n in moveset)
                if (n != null && n.group == row.movesetId && n.skillId == skillId) return true;
            return false;
        }

        /// <summary>무리 아이디 목록 (테이블 순서)</summary>
        public List<string> GroupIds()
        {
            var list = new List<string>();
            foreach (GroupMember g in groups)
                if (g != null && !string.IsNullOrEmpty(g.group) && !list.Contains(g.group)) list.Add(g.group);
            return list;
        }

        public List<GroupMember> GetGroup(string groupId)
        {
            var list = new List<GroupMember>();
            foreach (GroupMember g in groups)
                if (g != null && g.group == groupId) list.Add(g);
            return list;
        }

        /// <summary>무브셋 묶음의 스킬 노드들 (테이블 순서)</summary>
        public List<MovesetNode> GetMoveset(string group)
        {
            var list = new List<MovesetNode>();
            if (string.IsNullOrEmpty(group)) return list;
            foreach (MovesetNode n in moveset)
                if (n != null && n.group == group) list.Add(n);
            return list;
        }
    }
}
