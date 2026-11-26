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
    /// 값의 원본은 Assets/Table/ActionConfig.xlsm (GameConfig 시트). 원소(Element)는 테이블에 없고 여기서 정한다.
    ///
    /// 무기 교체: 스킬을 쓰면 그 스킬의 무기로 바뀌고, 이후 기본 공격도 그 무기(원소)로 나간다.
    ///   ↑ + 스킬 = 검 슈퍼 점프 / ←→ + 스킬 = 창 돌진 / 스킬 홀드 = 둔기 파쇄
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
        [TableKey("Atk_Forward")] public AttackDefinition forward = new AttackDefinition(1.05f, 0.95f, 2.0f, 1.1f, 0.1f, 0.3f, 1f); // 앞 0.05 ~ 2.05
        [FormerlySerializedAs("swordUp")]
        [TableKey("Atk_Up")] public AttackDefinition up = new AttackDefinition(0f, 2.15f, 1.3f, 1.3f, 0.1f, 0.3f, 1f);
        [FormerlySerializedAs("swordDown")]
        [TableKey("Atk_Down")] public AttackDefinition down = new AttackDefinition(1.0f, 0.35f, 1.6f, 0.7f, 0.1f, 0.3f, 1f);
        [FormerlySerializedAs("swordAirForward")]
        [TableKey("Atk_AirForward")] public AttackDefinition airForward = new AttackDefinition(1.05f, 0.95f, 2.0f, 1.1f, 0.1f, 0.3f, 1f);
        [FormerlySerializedAs("swordAirUp")]
        [TableKey("Atk_AirUp")] public AttackDefinition airUp = new AttackDefinition(0f, 2.15f, 1.3f, 1.3f, 0.1f, 0.3f, 1f);
        [Tooltip("점프 아래 베기 (하단 쳐내기) — 가시/적/구조물에 맞으면 포고")]
        [FormerlySerializedAs("swordAirDown")]
        [TableKey("Atk_AirDown")] public AttackDefinition airDown = new AttackDefinition(0f, -0.825f, 1.2f, 1.95f, 0.12f, 0.3f, 1f); // 위 끝 +0.15 고정, 아래로 1.8m
        [FormerlySerializedAs("swordDashAttack")]
        [TableKey("Atk_Dash")] public AttackDefinition dashAttack = new AttackDefinition(1.3f, 0.9f, 2.2f, 1.0f, 0.15f, 0.35f, 1.5f);

        [Header("검 — ↑ + 스킬 : 슈퍼 점프 (위로 찌르며 8m, 높이는 이동 수치)")]
        public Element swordElement = Element.None;
        [TableKey("SuperJump_Cooldown")] public float superJumpCooldown = 0.5f;
        [Tooltip("상승 중 머리 위 찌르기 판정 (천장 부수기). 한 물리 스텝 이동량보다 크게 둘 것")]
        [FormerlySerializedAs("hammerSuperJumpHead")]
        [TableKey("Atk_SuperJumpHead")] public AttackDefinition superJumpHead = new AttackDefinition(0f, 2.4f, 1.3f, 1.2f, 0f, 0f, 2f);

        [Header("창 — ←→ + 스킬 : 돌진 (불)")]
        public Element spearElement = Element.Fire;
        [TableKey("Atk_SpearRush")] public AttackDefinition spearRush = new AttackDefinition(0.9f, 0.9f, 1.4f, 1.0f, 0f, 0.4f, 2f);

        [Header("둔기 — 스킬 홀드 : 파쇄 (전기)")]
        public Element hammerElement = Element.Electric;
        [Tooltip("이 시간 이상 홀드 후 떼면 파쇄. 일찍 떼면 일반 내려치기")]
        [TableKey("Hammer_ChargeTime")] public float hammerChargeTime = 0.6f;
        [TableKey("Atk_HammerSmash")] public AttackDefinition hammerSmash = new AttackDefinition(1.1f, 0.8f, 1.6f, 1.6f, 0.12f, 0.45f, 2f);
        [Tooltip("파쇄 — 약한 벽을 부순다. 차지 밸류: 들인 시간보다 세게 (기본 3.5배)")]
        [TableKey("Atk_HammerCharged")] public AttackDefinition hammerChargedSmash = new AttackDefinition(1.3f, 0.9f, 2.2f, 2.0f, 0.15f, 0.6f, 7f);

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
