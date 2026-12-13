using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>스킬 이동 방식 (SKILL.Move_Type)</summary>
    public enum SkillMoveType { None, Dash, DashThrough, Retreat, Dive, Leap }

    /// <summary>판정 기준 위치 (SKILL.Hit_Origin). Target = 준비 시작 때 표시한 대상 위치, Both = 시전자 앞뒤 양쪽 (Offset_X 좌우 대칭)</summary>
    public enum SkillHitOrigin { Self, Target, Both }

    /// <summary>특수 행동 (SKILL.Pattern). GuardCounter = 앞쪽 방어 → 반격, CoverPeek = 엄폐 → 나와서 공격 → 복귀</summary>
    public enum SkillPattern { None, GuardCounter, CoverPeek }

    /// <summary>투사체 발사 방향 (PROJECTILE.Aim). Forward = 바라보는 쪽 수평, Target = 발사 순간 플레이어 몸통 쪽</summary>
    public enum ProjectileAim { Forward, Target }

    /// <summary>플레이어 공격으로 되받아치기 (PROJECTILE.Hit_Back)</summary>
    public enum ProjectileHitBack { None, Hammer, Any }

    /// <summary>흘려베기 (SKILL.Parry_Type). Parry = 가능, Unblockable = 불가, Reflect = 반사(일반 투사체)</summary>
    public enum SkillParryType { None, Parry, Unblockable, Reflect }

    /// <summary>
    /// SKILL 테이블 전체 (런타임용). 원본 Assets/Table/SKILL.xlsm 의 SKILL · PROJECTILE 시트 → SkillTableImporter 가
    /// Assets/Resources/Tables/SkillTable.asset 으로 반영한다.
    /// 플레이어 수치는 [SkillKey] 로 PlayerCombatStats 에 직접 들어가고, 이 에셋은 몬스터처럼 Index 로 찾아 쓰는 쪽이 읽는다.
    /// 시간 = 초, 거리 = m, 10만분율 열은 1 = 100000 으로 바꿔 둔 값 (motionValue 1 = 피해 1).
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Skill Table", fileName = "SkillTable")]
    public class SkillTable : ScriptableObject
    {
        public const string ResourcePath = "Tables/SkillTable";
        public const string AssetPath = "Assets/Resources/Tables/SkillTable.asset";

        [Serializable]
        public class Row
        {
            public string index;
            public string skillType;
            public string weaponType;
            public string memo;
            public float hitTime;
            public float activeTime;
            public float hitInterval;
            public float cooldown;
            public float inputWindow;
            public float lagTime;
            public float armorStart;
            public float armorEnd;
            public Vector2 offset;
            public Vector2 size;
            public float moveDistance;
            public float moveSpeed;
            public float effectiveRange;
            public string projectileId;
            public string damageType;
            public float motionValue;
            public float hitStop;
            public float staggerRate = 1f;
            public float bleedRate = 1f;
            public float breakDamageRate = 1f;
            public float flyingStaggerRate = 1f;
            public float fpGain;
            public SkillMoveType moveType;
            public SkillHitOrigin hitOrigin;
            public SkillParryType parryType;
            public int repeatCount = 1;
            public string vfx;
            public SkillPattern pattern;
            /// <summary>예고 이펙트 (비우면 Enemy_Tell / Enemy_Tell_Unblockable)</summary>
            public string tellVfx;
            /// <summary>마지막 반복 뒤 쉬는 시간 (초)</summary>
            public float restTime;
            /// <summary>플레이어 넉백 (m). 0 보다 작으면 GameConfig Hurt_KnockbackDistance</summary>
            public float knockback = -1f;
            /// <summary>플레이어 경직 (초). 0 보다 작으면 GameConfig Hurt_StunTime</summary>
            public float stunTime = -1f;
            /// <summary>잡기: 플레이어를 붙잡아 두는 시간 (초)</summary>
            public float holdTime;

            public bool HasArmor => armorEnd > armorStart;
            public bool HasProjectile => !string.IsNullOrEmpty(projectileId);
            /// <summary>표시용 이름: 메모의 ':' 앞부분 (없으면 Index)</summary>
            public string Label
            {
                get
                {
                    if (string.IsNullOrEmpty(memo)) return index;
                    int cut = memo.IndexOfAny(new[] { ':', '.', '(' });
                    return cut > 0 ? memo.Substring(0, cut).Trim() : memo;
                }
            }
        }

        [Serializable]
        public class Projectile
        {
            public string index;
            public string memo;
            public float speed;
            public Vector2 size;
            public float lifetime;
            public float gravity;
            public Vector2 spawnOffset;
            public string flyVfx;
            public string hitVfx;
            public ProjectileAim aim;
            public ProjectileHitBack hitBack;
            /// <summary>되받아치거나 반사된 탄이 몬스터를 맞힐 때 스태거</summary>
            public float backStagger;
        }

        public List<Row> rows = new List<Row>();
        public List<Projectile> projectiles = new List<Projectile>();

        [NonSerialized] Dictionary<string, Row> rowMap;
        [NonSerialized] Dictionary<string, Projectile> projectileMap;

        static SkillTable instance;

        /// <summary>Resources/Tables/SkillTable. 없으면 null (Exiled > 테이블 → 게임 반영 (SKILL) 을 먼저 실행)</summary>
        public static SkillTable Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<SkillTable>(ResourcePath);
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        /// <summary>테이블을 다시 반영한 뒤 찾기 캐시를 비운다</summary>
        public void Invalidate()
        {
            rowMap = null;
            projectileMap = null;
        }

        public Row Get(string index)
        {
            if (string.IsNullOrEmpty(index)) return null;
            if (rowMap == null)
            {
                rowMap = new Dictionary<string, Row>(StringComparer.Ordinal);
                foreach (Row r in rows)
                    if (r != null && !string.IsNullOrEmpty(r.index)) rowMap[r.index] = r;
            }
            rowMap.TryGetValue(index, out Row row);
            return row;
        }

        public Projectile GetProjectile(string index)
        {
            if (string.IsNullOrEmpty(index)) return null;
            if (projectileMap == null)
            {
                projectileMap = new Dictionary<string, Projectile>(StringComparer.Ordinal);
                foreach (Projectile p in projectiles)
                    if (p != null && !string.IsNullOrEmpty(p.index)) projectileMap[p.index] = p;
            }
            projectileMap.TryGetValue(index, out Projectile proj);
            return proj;
        }
    }
}
