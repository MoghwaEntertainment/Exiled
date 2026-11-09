using System;
using UnityEngine;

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
    /// 전투 수치. 캐릭터 기준 높이 1.8m / 판정 폭 0.9m.
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Player Combat Stats", fileName = "PlayerCombatStats")]
    public class PlayerCombatStats : ScriptableObject
    {
        [Header("입력")]
        [Tooltip("체인지 버튼 단독 탭으로 인정하는 시간")]
        public float changeTapTime = 0.25f;
        [Tooltip("공격 선입력 시간")]
        public float attackBufferTime = 0.12f;
        [Tooltip("이 시간 안에 다시 공격하면 2번째 모션 (성능 동일)")]
        public float comboResetTime = 0.6f;
        [Tooltip("대시 끝난 직후 이 시간 안의 공격도 대시 공격")]
        public float dashAttackGrace = 0.08f;

        [Header("검 (기본 무기) — 공격 버튼")]
        public Element swordElement = Element.None;
        public AttackDefinition swordForward = new AttackDefinition(1.05f, 0.95f, 1.5f, 1.1f, 0.1f, 0.3f, 1f);
        public AttackDefinition swordUp = new AttackDefinition(0f, 2.15f, 1.3f, 1.3f, 0.1f, 0.3f, 1f);
        public AttackDefinition swordDown = new AttackDefinition(1.0f, 0.35f, 1.6f, 0.7f, 0.1f, 0.3f, 1f);
        public AttackDefinition swordAirForward = new AttackDefinition(1.05f, 0.95f, 1.5f, 1.1f, 0.1f, 0.3f, 1f);
        public AttackDefinition swordAirUp = new AttackDefinition(0f, 2.15f, 1.3f, 1.3f, 0.1f, 0.3f, 1f);
        [Tooltip("점프 아래 베기 — 가시/적/구조물에 맞으면 포고")]
        public AttackDefinition swordAirDown = new AttackDefinition(0f, -0.5f, 1.2f, 1.3f, 0.12f, 0.3f, 1f);
        public AttackDefinition swordDashAttack = new AttackDefinition(1.3f, 0.9f, 2.2f, 1.0f, 0.15f, 0.35f, 1.5f);
        [Tooltip("스킬 버튼 (임시: 넓은 베기)")]
        public AttackDefinition swordSkill = new AttackDefinition(0.6f, 1.0f, 3.0f, 1.8f, 0.15f, 0.6f, 2f);

        [Header("창 — 체인지 + 공격 : 돌진 (불)")]
        public Element spearElement = Element.Fire;
        public AttackDefinition spearRush = new AttackDefinition(0.9f, 0.9f, 1.4f, 1.0f, 0f, 0.4f, 2f);

        [Header("망치 — 체인지 + 스킬 (전기)")]
        public Element hammerElement = Element.Electric;
        [Tooltip("이 시간 이상 홀드 후 떼면 차지 공격")]
        public float hammerChargeTime = 0.6f;
        public AttackDefinition hammerSmash = new AttackDefinition(1.1f, 0.8f, 1.6f, 1.6f, 0.12f, 0.45f, 2f);
        [Tooltip("차지 밸류: 들인 시간보다 세게 (기본 3.5배)")]
        public AttackDefinition hammerChargedSmash = new AttackDefinition(1.3f, 0.9f, 2.2f, 2.0f, 0.15f, 0.6f, 7f);
        public float superJumpCooldown = 0.5f;
        [Tooltip("슈퍼 점프 발밑 충격")]
        public AttackDefinition hammerSuperJumpLaunch = new AttackDefinition(0f, 0.2f, 2.4f, 0.6f, 0.1f, 0f, 2f);
        [Tooltip("슈퍼 점프 상승 중 머리 위 판정 (천장 부수기). 한 물리 스텝 이동량보다 크게 둘 것")]
        public AttackDefinition hammerSuperJumpHead = new AttackDefinition(0f, 2.4f, 1.3f, 1.2f, 0f, 0f, 2f);
    }
}
