using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Exiled
{
    [Serializable]
    public class AttackDefinition
    {
        [Tooltip("발 기준 오프셋 (x는 바라보는 방향 기준)")]
        public Vector2 hitboxOffset = new Vector2(1f, 0.9f);
        public Vector2 hitboxSize = new Vector2(1.5f, 1.1f);
        [Tooltip("판정 유지 시간 (돌진 / 슈퍼점프 머리 판정은 동작이 끝날 때까지 유지되므로 무시)")]
        public float activeTime = 0.1f;
        [Tooltip("같은 무기의 다음 공격까지 대기. 이 동안에도 이동/점프/대시/다른 무기는 자유")]
        public float cooldown = 0.3f;
        public float damage = 1f;
        [Tooltip("맞은 캐릭터만 멈추는 시간 (초)")]
        public float hitStop = 0f;

        public AttackDefinition() { }

        public AttackDefinition(float ox, float oy, float sx, float sy, float active, float cd, float dmg)
        {
            hitboxOffset = new Vector2(ox, oy);
            hitboxSize = new Vector2(sx, sy);
            activeTime = active;
            cooldown = cd;
            damage = dmg;
        }
    }

    /// <summary>
    /// 전투 수치. 캐릭터 1 x 1.5m (판정 위·아래 위치 값은 키 1.8m 때 잡은 값 그대로). 판정 오프셋은 발 기준, x는 바라보는 방향 기준.
    /// 값의 원본은 두 테이블이다. 원소(Element)는 테이블에 없고 여기서 정한다.
    ///   [SkillKey] = Assets/Table/SKILL.xlsm (SKILL 시트, 공격 · 스킬 1개 = 1행) — 공격 판정 · 스킬 시간 · 이동 · 배율 · 히트스톱
    ///   [TableKey] = Assets/Table/ActionConfig.xlsm (ActionConfig 시트) — 입력 · 콤보, 무기별 스태거 · 출혈 비율
    ///
    /// 교체 스킬 (S / LT): 쓰면 그 스킬의 무기로 바뀌고, 이후 기본 공격 · 전투 스킬도 그 무기(원소)로 나간다.
    ///   ↑ + 교체 = 검 슈퍼 점프 / ←→ + 교체 = 창 돌진 / 교체 홀드 = 망치 파쇄
    /// 전투 스킬 (A / RT): 그대로 · ↑ · ↓ 로 지금 들고 있는 무기의 스킬 3개.
    ///   검 = 파고베기 · 연환참 · 흘려베기 / 망치 = 분쇄격 · 올려깨기 · 지면강타 / 창 = 집중연격 · 꿰뚫기 · 물러찌르기
    /// 전투 스킬 수치는 임시값. 테이블에 행 · 키가 없으면 에셋 값을 그대로 쓴다 (반영 때 경고로 목록이 보임).
    /// 기본 공격 판정은 지금은 모든 무기가 같은 값을 쓴다 (무기별 모션이 정해지면 분리).
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Player Combat Stats", fileName = "PlayerCombatStats")]
    public class PlayerCombatStats : ScriptableObject
    {
        [Header("입력")]
        [Tooltip("공격 선입력 시간")]
        [TableKey("Input_AttackBufferTime")] public float attackBufferTime = 0.12f;
        [Tooltip("이 시간 안에 다시 공격하면 2번째 모션 (성능 동일)")]
        [TableKey("Combo_ResetTime")] public float comboResetTime = 0.6f;
        [Tooltip("대시 끝난 직후 이 시간 안의 공격도 대시 공격")]
        [TableKey("Combo_DashAttackGrace")] public float dashAttackGrace = 0.08f;

        [Header("기본 공격 (Z / RB) — 현재 무기로. 앞 공격 판정 가로 2m")]
        [FormerlySerializedAs("swordForward")]
        [SkillKey("ATK_FORWARD")] public AttackDefinition forward = new AttackDefinition(1.05f, 0.95f, 2.0f, 1.1f, 0.1f, 0.3f, 1f); // 앞 0.05 ~ 2.05
        [FormerlySerializedAs("swordUp")]
        [SkillKey("ATK_UP")] public AttackDefinition up = new AttackDefinition(0f, 2.15f, 1.3f, 1.3f, 0.1f, 0.3f, 1f);
        [FormerlySerializedAs("swordDown")]
        [SkillKey("ATK_DOWN")] public AttackDefinition down = new AttackDefinition(1.0f, 0.35f, 1.6f, 0.7f, 0.1f, 0.3f, 1f);
        [FormerlySerializedAs("swordAirForward")]
        [SkillKey("ATK_AIR_FORWARD")] public AttackDefinition airForward = new AttackDefinition(1.05f, 0.95f, 2.0f, 1.1f, 0.1f, 0.3f, 1f);
        [FormerlySerializedAs("swordAirUp")]
        [SkillKey("ATK_AIR_UP")] public AttackDefinition airUp = new AttackDefinition(0f, 2.15f, 1.3f, 1.3f, 0.1f, 0.3f, 1f);
        [Tooltip("점프 아래 베기 (하단 쳐내기) — 가시/적/구조물에 맞으면 포고")]
        [FormerlySerializedAs("swordAirDown")]
        [SkillKey("ATK_AIR_DOWN")] public AttackDefinition airDown = new AttackDefinition(0f, -0.825f, 1.2f, 1.95f, 0.12f, 0.3f, 1f); // 위 끝 +0.15 고정, 아래로 1.8m
        [FormerlySerializedAs("swordDashAttack")]
        [SkillKey("ATK_DASH")] public AttackDefinition dashAttack = new AttackDefinition(1.3f, 0.9f, 2.2f, 1.0f, 0.15f, 0.35f, 1.5f);

        [Header("검 — ↑ + 스킬 : 슈퍼 점프 (위로 찌르며 8m, 높이는 이동 수치)")]
        public Element swordElement = Element.None;
        [SkillKey("SWAP_SUPER_JUMP", "Cooldown")] public float superJumpCooldown = 0.5f;
        [Tooltip("상승 중 머리 위 찌르기 판정 (천장 부수기). 한 물리 스텝 이동량보다 크게 둘 것")]
        [FormerlySerializedAs("hammerSuperJumpHead")]
        [SkillKey("SWAP_SUPER_JUMP")] public AttackDefinition superJumpHead = new AttackDefinition(0f, 2.4f, 1.3f, 1.2f, 0f, 0f, 2f);

        [Header("창 — ←→ + 스킬 : 돌진 (불)")]
        public Element spearElement = Element.Fire;
        [SkillKey("SWAP_SPEAR_RUSH")] public AttackDefinition spearRush = new AttackDefinition(0.9f, 0.9f, 1.4f, 1.0f, 0f, 0.4f, 2f);

        [Header("둔기 — 스킬 홀드 : 파쇄 (전기)")]
        public Element hammerElement = Element.Electric;
        [Tooltip("이 시간 이상 홀드 후 떼면 파쇄. 일찍 떼면 일반 내려치기")]
        [SkillKey("SWAP_HAMMER_CHARGED", "Hit_Time")] public float hammerChargeTime = 0.6f;
        [SkillKey("SWAP_HAMMER_SMASH")] public AttackDefinition hammerSmash = new AttackDefinition(1.1f, 0.8f, 1.6f, 1.6f, 0.12f, 0.45f, 2f);
        [Tooltip("파쇄 — 약한 벽을 부순다. 차지 밸류: 들인 시간보다 세게 (기본 3.5배)")]
        [SkillKey("SWAP_HAMMER_CHARGED")] public AttackDefinition hammerChargedSmash = new AttackDefinition(1.3f, 0.9f, 2.2f, 2.0f, 0.15f, 0.6f, 7f);

        // ───────────────────────── 전투 스킬 (A / RT : 그대로 · ↑ · ↓) ─────────────────────────

        [Header("검 전투 스킬 — 스킬 : 파고베기 (짧게 전진하며 벰, 무적 없음)")]
        [SkillKey("SKILL_SWORD_LUNGE")] public AttackDefinition swordLunge = new AttackDefinition(1.0f, 0.95f, 1.8f, 1.1f, 0.12f, 0.35f, 1.5f);
        [SkillKey("SKILL_SWORD_LUNGE", "Move_Distance")] public float swordLungeDistance = 1.5f;
        [SkillKey("SKILL_SWORD_LUNGE", "Move_Speed")] public float swordLungeSpeed = 15f;

        [Header("검 전투 스킬 — ↑ + 스킬 : 연환참 (추가 입력으로 최대 3회, 마지막 타격 피해가 가장 높음)")]
        [Tooltip("판정 cooldown = 다음 타격까지 최소 간격 (3타는 연환참 재사용 대기)")]
        [SkillKey("SKILL_SWORD_CHAIN_1")] public AttackDefinition swordChain1 = new AttackDefinition(1.05f, 0.95f, 2.0f, 1.1f, 0.1f, 0.15f, 1f);
        [SkillKey("SKILL_SWORD_CHAIN_2")] public AttackDefinition swordChain2 = new AttackDefinition(1.05f, 0.95f, 2.0f, 1.1f, 0.1f, 0.15f, 1f);
        [SkillKey("SKILL_SWORD_CHAIN_3")] public AttackDefinition swordChain3 = new AttackDefinition(1.15f, 0.95f, 2.3f, 1.2f, 0.12f, 0.45f, 2f);
        [Tooltip("타격 뒤 이 시간 안에 다시 누르면 다음 타격. 안 누르면 거기서 끝 (그 사이 회피 가능)")]
        [SkillKey("SKILL_SWORD_CHAIN_1", "Input_Window")] public float swordChainWindow = 0.45f;

        [Header("검 전투 스킬 — ↓ + 스킬 : 흘려베기 (성공 = 즉시 반격 + FP 회복 + 일반 투사체 반사, 실패 = 짧은 빈틈)")]
        [SkillKey("SKILL_SWORD_PARRY", "Active_Time")] public float swordParryWindow = 0.2f;
        [SkillKey("SKILL_SWORD_PARRY", "Lag_Time")] public float swordParryFailLag = 0.3f;
        [SkillKey("SKILL_SWORD_PARRY", "Cooldown")] public float swordParryCooldown = 0.5f;
        [SkillKey("SKILL_SWORD_PARRY", "FP_Gain")] public float swordParryFpGain = 10f;
        [SkillKey("SKILL_SWORD_COUNTER")] public AttackDefinition swordCounter = new AttackDefinition(1.1f, 0.95f, 2.2f, 1.2f, 0.12f, 0f, 2.5f);

        [Header("망치 전투 스킬 — 스킬 : 분쇄격 (긴 준비 후 크게 내려침, 무너진 적 추가 피해)")]
        [SkillKey("SKILL_HAMMER_CRUSH", "Hit_Time")] public float hammerCrushWindup = 0.55f;
        [SkillKey("SKILL_HAMMER_CRUSH")] public AttackDefinition hammerCrush = new AttackDefinition(1.2f, 0.8f, 2.0f, 1.8f, 0.15f, 0.8f, 5f);
        [SkillKey("SKILL_HAMMER_CRUSH", "Break_Damage_Rate")] public float hammerCrushBrokenBonus = 1.5f;

        [Header("망치 전투 스킬 — ↑ + 스킬 : 올려깨기 (스태거 비중 높음, 띄우기, 비행형 스태거 2배)")]
        [SkillKey("SKILL_HAMMER_UPPER")] public AttackDefinition hammerUpper = new AttackDefinition(0.9f, 1.5f, 1.8f, 2.4f, 0.15f, 0.5f, 1.5f);
        [SkillKey("SKILL_HAMMER_UPPER", "Stagger_Rate")] public float hammerUpperStaggerScale = 2.5f;
        [SkillKey("SKILL_HAMMER_UPPER", "Flying_Stagger_Rate")] public float hammerUpperFlyingBonus = 2f;

        [Header("망치 전투 스킬 — ↓ + 스킬 : 지면강타 (지상에서만. 직접 타격 강 + 전방 충격파 약, 공중 적 무효)")]
        [SkillKey("SKILL_HAMMER_SLAM")] public AttackDefinition hammerSlam = new AttackDefinition(0.9f, 0.5f, 1.4f, 1.0f, 0.12f, 0.6f, 3f);
        [SkillKey("SKILL_HAMMER_SHOCKWAVE")] public AttackDefinition hammerShockwave = new AttackDefinition(2.8f, 0.25f, 2.4f, 0.5f, 0.15f, 0f, 1f);

        [Header("창 전투 스킬 — 스킬 : 집중연격 (제자리 연속 공격, 타격마다 출혈)")]
        [SkillKey("SKILL_SPEAR_FOCUS", "Active_Time")] public float spearFocusDuration = 0.6f;
        [SkillKey("SKILL_SPEAR_FOCUS", "Hit_Interval")] public float spearFocusInterval = 0.1f;
        [Tooltip("판정 cooldown = 끝난 뒤 재사용 대기")]
        [SkillKey("SKILL_SPEAR_FOCUS")] public AttackDefinition spearFocus = new AttackDefinition(1.3f, 0.95f, 2.4f, 0.8f, 0f, 0.5f, 0.4f);

        [Header("창 전투 스킬 — ↑ + 스킬 : 꿰뚫기 (짧은 준비 후 일직선 긴 관통, 출혈 효율 낮음)")]
        [SkillKey("SKILL_SPEAR_PIERCE", "Hit_Time")] public float spearPierceWindup = 0.2f;
        [SkillKey("SKILL_SPEAR_PIERCE")] public AttackDefinition spearPierce = new AttackDefinition(2.75f, 0.95f, 5.0f, 0.5f, 0.12f, 0.6f, 1.5f);
        [SkillKey("SKILL_SPEAR_PIERCE", "Bleed_Rate")] public float spearPierceBleedRate = 0.5f;

        [Header("창 전투 스킬 — ↓ + 스킬 : 물러찌르기 (뒤로 짧게 이동하며 전방 공격, 지형에 막히면 덜 감)")]
        [SkillKey("SKILL_SPEAR_RETREAT")] public AttackDefinition spearRetreat = new AttackDefinition(1.4f, 0.95f, 2.2f, 0.7f, 0.15f, 0.45f, 1f);
        [SkillKey("SKILL_SPEAR_RETREAT", "Move_Distance")] public float spearRetreatDistance = 2f;
        [SkillKey("SKILL_SPEAR_RETREAT", "Move_Speed")] public float spearRetreatSpeed = 12f;

        [Header("스태거 · 출혈 (임시 — 받는 적이 생기면 사용, 지금은 판정 정보에만 실림)")]
        [Tooltip("스태거 = 피해 × 무기별 비율 × 스킬 배율. 모든 무기가 주지만 망치가 압도적")]
        [TableKey("Stagger_SwordRate")] public float swordStaggerRate = 1f;
        [TableKey("Stagger_SpearRate")] public float spearStaggerRate = 0.5f;
        [TableKey("Stagger_HammerRate")] public float hammerStaggerRate = 3f;
        [Tooltip("창 타격 1회당 출혈 누적 (기본 공격 · 창 돌진 · 집중연격 · 물러찌르기, 꿰뚫기는 비율만큼)")]
        [TableKey("Bleed_SpearPerHit")] public float spearBleedPerHit = 1f;

        public float StaggerRateOf(WeaponType weapon)
        {
            switch (weapon)
            {
                case WeaponType.Spear: return spearStaggerRate;
                case WeaponType.Hammer: return hammerStaggerRate;
                default: return swordStaggerRate;
            }
        }

        public Element ElementOf(WeaponType weapon)
        {
            switch (weapon)
            {
                case WeaponType.Spear: return spearElement;
                case WeaponType.Hammer: return hammerElement;
                default: return swordElement;
            }
        }
    }
}
