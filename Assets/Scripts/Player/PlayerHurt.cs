using System;
using UnityEngine;

namespace Exiled
{
    /// <summary>몬스터 공격 한 번의 정보 (몬스터 → PlayerHurt.TakeEnemyHit)</summary>
    public struct EnemyHit
    {
        /// <summary>피해 (체력 칸, SKILL Motion_Value 1 = 1칸). 체력 시스템 전까지 기록만</summary>
        public float damage;
        /// <summary>플레이어만 멈추는 시간 (초). 0 이하면 GameConfig HitStop_PlayerHurt</summary>
        public float hitStop;
        public SkillParryType parry;
        public bool projectile;
        /// <summary>넉백 방향 (+1 = 오른쪽)</summary>
        public int direction;
        public Vector2 point;
        /// <summary>스킬 Index (표시용)</summary>
        public string skill;
        public GameObject source;
        /// <summary>넉백 거리 (m). 0 보다 작으면 GameConfig Hurt_KnockbackDistance</summary>
        public float knockback;
        /// <summary>경직 (초). 0 보다 작으면 GameConfig Hurt_StunTime</summary>
        public float stun;
        /// <summary>잡기: 그 자리에 붙잡아 두는 시간 (초). 히트스톱 뒤, 넉백 전</summary>
        public float hold;

        /// <summary>SKILL 행 값으로 만든다 (Motion_Value · HitStop · Parry_Type · Knockback · Stun_Time · Hold_Time)</summary>
        public static EnemyHit From(SkillTable.Row row, int direction, Vector2 point, bool projectile, GameObject source)
        {
            return new EnemyHit
            {
                damage = row != null ? row.motionValue : 1f,
                hitStop = row != null ? row.hitStop : 0f,
                parry = row != null ? row.parryType : SkillParryType.None,
                projectile = projectile,
                direction = direction >= 0 ? 1 : -1,
                point = point,
                skill = row != null ? row.index : "",
                source = source,
                knockback = row != null ? row.knockback : -1f,
                stun = row != null ? row.stunTime : -1f,
                hold = row != null ? row.holdTime : 0f,
            };
        }
    }

    public enum EnemyHitResult { Ignored, Hit, Parried, Reflected }

    /// <summary>
    /// 플레이어 피격 — 몬스터 공격이 닿으면 몬스터 쪽에서 TakeEnemyHit 을 부른다 (플레이어는 IHittable 이 아님: 자기 공격에 맞지 않게).
    ///   1. 흘려베기 판정 중이고 받을 수 있는 공격(Parry · Reflect)이면 흘려베기 성공 (PlayerCombat.TryParry → 반격 · FP)
    ///   2. 무적 중이면 무시
    ///   3. 히트스톱(플레이어만) → 잡기면 붙잡힘(Hold_Time) → 경직 동안 넉백 (PlayerController.Hurt) → 무적 동안 깜빡임
    /// 수치: 스킬 Knockback · Stun_Time · Hold_Time (빈칸이면 GameConfig Hurt_KnockbackDistance · Hurt_StunTime), Hurt_InvincibleTime,
    ///       히트스톱은 스킬 HitStop (0 이면 HitStop_PlayerHurt). 무적은 붙잡힘 · 경직이 끝날 때까지는 최소 유지.
    /// 체력은 아직 없다 → 맞은 횟수 · 피해 합계만 기록 (몬스터 소환 패널에 표시).
    /// 플레이어 프리팹에 들어 있고, 없으면 몬스터가 처음 때릴 때 붙인다.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHurt : MonoBehaviour
    {
        public PlayerController controller;
        public PlayerCombat combat;
        public PlayerRigAnimator rig;
        [Tooltip("무적 깜빡임 주기 (초)")]
        public float blinkPeriod = 0.12f;

        public bool IsInvincible => Time.time < invincibleUntil;
        public int HitCount { get; private set; }
        public int ParryCount { get; private set; }
        public float DamageTaken { get; private set; }
        public string LastHit { get; private set; } = "";

        /// <summary>맞았을 때 (흘려베기 · 무적으로 막은 것은 제외)</summary>
        public event Action<EnemyHit> Hurt;

        float invincibleUntil = -10f;
        Renderer[] renderers;
        bool hidden;

        /// <summary>플레이어에서 찾고, 없으면 붙인다</summary>
        public static PlayerHurt Of(Component player)
        {
            if (player == null) return null;
            var hurt = player.GetComponentInParent<PlayerHurt>();
            if (hurt != null) return hurt;
            var pc = player.GetComponentInParent<PlayerController>();
            return pc != null ? pc.gameObject.AddComponent<PlayerHurt>() : null;
        }

        void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (rig == null) rig = GetComponent<PlayerRigAnimator>();
        }

        public EnemyHitResult TakeEnemyHit(in EnemyHit hit)
        {
            if (combat != null && (hit.parry == SkillParryType.Parry || hit.parry == SkillParryType.Reflect))
            {
                bool projectile = hit.projectile && hit.parry == SkillParryType.Reflect;
                if (combat.TryParry(true, projectile, out bool reflected))
                {
                    ParryCount++;
                    LastHit = "흘려베기 성공: " + hit.skill;
                    return reflected ? EnemyHitResult.Reflected : EnemyHitResult.Parried;
                }
            }
            if (IsInvincible) return EnemyHitResult.Ignored;

            GameConfigStats cfg = GameConfigStats.Instance;
            float stop = (hit.hitStop > 0f ? hit.hitStop : cfg.hitStopPlayerHurt) + Mathf.Max(0f, hit.hold);
            float knock = hit.knockback >= 0f ? hit.knockback : cfg.hurtKnockbackDistance;
            float stun = hit.stun >= 0f ? hit.stun : cfg.hurtStunTime;
            invincibleUntil = Time.time + Mathf.Max(cfg.hurtInvincibleTime, stop + stun);
            HitCount++;
            DamageTaken += hit.damage;
            LastHit = hit.hold > 0f ? $"{hit.skill} 잡힘 · 피해 {hit.damage:0.##}" : $"{hit.skill} 피해 {hit.damage:0.##}";
            if (controller != null) controller.Hurt(hit.direction, stop, knock, stun);
            if (rig != null) rig.PlayHurt();
            Hurt?.Invoke(hit);
            return EnemyHitResult.Hit;
        }

        public void ResetCounters()
        {
            HitCount = 0;
            ParryCount = 0;
            DamageTaken = 0f;
            LastHit = "";
        }

        void LateUpdate()
        {
            bool on = IsInvincible;
            if (!on && !hidden) return;
            if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
            bool hide = on && blinkPeriod > 0f && Mathf.Repeat(Time.time, blinkPeriod) < blinkPeriod * 0.5f;
            if (hide == hidden) return;
            hidden = hide;
            foreach (Renderer r in renderers)
                if (r != null) r.forceRenderingOff = hide;
        }

        void OnDisable()
        {
            if (!hidden || renderers == null) return;
            hidden = false;
            foreach (Renderer r in renderers)
                if (r != null) r.forceRenderingOff = false;
        }
    }
}
