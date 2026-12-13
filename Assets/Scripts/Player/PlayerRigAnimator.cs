using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 플레이어 리그(컷아웃) 애니 — 이동 상태 · 전투 이벤트를 보고 리그 Animator 의 상태를 바꾼다.
    /// 상태 = 동작 이름 (Assets/Art/Player/Rig/PlayerRig.controller, 동작 원본 = Motions/rig_motions.json)
    ///
    /// 레이어 0 (몸 전체)
    ///   이벤트로 한 번 재생 (끝나거나, 새 행동 · 돌진 · 연출 · 망치 모으기가 끊음):
    ///     PlayerCombat.CombatSkillMotion → 검 스킬 (Skill_SwordLunge, Skill_SwordChain_1~3, Skill_SwordParry[_Counter|_Fail])
    ///     PlayerCombat.MotionRequested   → 창 · 망치 스킬, 망치 내려치기 (Skill_*, Swap_HammerCharge_End|_Weak)
    ///     이단 점프 DoubleJump · 벽 점프 WallJump (벽 점프 이벤트와 이단 점프 횟수)
    ///   상태로 고름 (위가 우선):
    ///     연출 Idle → 슈퍼 점프 준비 Swap_SuperJump_Windup → 슈퍼 점프 Swap_SuperJump → 창 돌진 Swap_SpearRush
    ///     → 갈고리 Grapple → 돌진 Dash → 망치 모으기 Swap_HammerCharge_Loop
    ///     → 공중: 벽 슬라이드 WallSlide / 오름 Jump / 내림 Fall → 땅: Run · Walk · Land · Idle
    /// 레이어 1 "Upper" (몸통 · 헬멧 · 팔 · 무기만, 마스크): 기본 공격 Attack_&lt;무기&gt;_&lt;방향&gt; — 다리는 이동 동작 그대로
    ///
    /// 리그는 오른쪽을 보고 만들어져 있어서 왼쪽을 볼 때 Rig 의 x 크기를 -1 로 뒤집는다.
    /// 무기 그림(WeaponSlot 아래 Sword · Spear · Hammer)은 지금 무기만 보인다. 창 · 망치는 임시 그림.
    /// 피격 · 사망은 체력 시스템이 없어서 PlayHurt() · PlayDeath() · Revive() 만 열어 둠.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class PlayerRigAnimator : MonoBehaviour
    {
        public const string RigChildName = "Rig";
        public const string IdleState = "Idle", WalkState = "Walk", RunState = "Run", DashState = "Dash",
            JumpState = "Jump", FallState = "Fall", LandState = "Land",
            DoubleJumpState = "DoubleJump", WallSlideState = "WallSlide", WallJumpState = "WallJump", GrappleState = "Grapple",
            HurtState = "Hurt", DeathState = "Death",
            SuperJumpWindupState = "Swap_SuperJump_Windup", SuperJumpState = "Swap_SuperJump", SpearRushState = "Swap_SpearRush",
            HammerChargeState = "Swap_HammerCharge_Loop";
        public const int UpperLayer = 1;

        [Header("참조 (비우면 자동으로 찾음)")]
        public PlayerController controller;
        public PlayerCombat combat;
        public Transform rig;
        public Animator animator;

        [Header("전환")]
        [Tooltip("이 속도(m/s)보다 빠르면 걷기")]
        public float moveThreshold = 0.3f;
        [Tooltip("이 속도(m/s)보다 빠르면 달리기")]
        public float runThreshold = 4.5f;
        [Tooltip("걷기 애니를 1배속으로 재생하는 이동 속도 (m/s)")]
        public float walkReferenceSpeed = 3f;
        [Tooltip("달리기 애니를 1배속으로 재생하는 이동 속도 (m/s)")]
        public float runReferenceSpeed = 6f;
        [Tooltip("걷기 · 달리기 재생 속도 범위")]
        public Vector2 playSpeedRange = new Vector2(0.6f, 1.6f);
        [Tooltip("상태가 바뀔 때 섞는 시간 (초)")]
        public float crossFade = 0.1f;
        [Tooltip("돌진 · 점프 · 착지 등으로 바뀔 때 섞는 시간 (초) — 짧게 해서 끊어 보이게")]
        public float snapFade = 0.03f;
        [Tooltip("착지 자세를 보여주는 시간 (초). 이보다 짧게 떠 있었으면 생략")]
        public float landTime = 0.27f;
        public float minAirTimeForLand = 0.15f;
        [Tooltip("기본 공격이 끝난 뒤 윗몸 레이어가 사라지는 시간 (초)")]
        public float upperFadeTime = 0.06f;

        string current;
        string oneShot;
        float oneShotUntil;
        int oneShotActionId;
        bool dead;
        float upperUntil = -1f;
        float upperWeight;
        Transform weaponSlot;
        readonly Dictionary<WeaponType, GameObject> weapons = new Dictionary<WeaponType, GameObject>();
        readonly Dictionary<string, float> clipLength = new Dictionary<string, float>();
        bool wasGrounded = true;
        bool wallJumpPending;
        int lastAirJumps;
        float airStart;
        float landUntil = -1f;

        /// <summary>지금 상태 (디버그 표시용)</summary>
        public string CurrentState => current ?? "-";

        void Awake() => Resolve();

        void OnEnable()
        {
            Resolve();
            wallJumpPending = false;
            if (controller != null) controller.WallJumpLaunched += QueueWallJump;
            StandDownOtherVisuals();
            current = null;
            oneShot = null;
            if (combat != null)
            {
                combat.CombatSkillMotion += OnSkillMotion;
                combat.MotionRequested += OnMotionRequested;
            }
        }

        void QueueWallJump() => wallJumpPending = true;

        void OnDisable()
        {
            if (controller != null) controller.WallJumpLaunched -= QueueWallJump;
            if (combat != null)
            {
                combat.CombatSkillMotion -= OnSkillMotion;
                combat.MotionRequested -= OnMotionRequested;
            }
        }

        void Resolve()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (rig == null) rig = transform.Find(RigChildName);
            if (rig == null)
            {
                Animator a = GetComponentInChildren<Animator>(true);
                if (a != null) rig = a.transform;
            }
            if (animator == null && rig != null) animator = rig.GetComponent<Animator>();
            if (weaponSlot == null && rig != null)
            {
                weaponSlot = FindDeep(rig, "WeaponSlot");
                if (weaponSlot != null)
                {
                    weaponSlot.gameObject.SetActive(true);
                    AddWeapon(WeaponType.Sword, "Sword");
                    AddWeapon(WeaponType.Spear, "Spear");
                    AddWeapon(WeaponType.Hammer, "Hammer");
                }
            }
        }

        void AddWeapon(WeaponType w, string child)
        {
            Transform t = weaponSlot.Find(child);
            if (t != null) weapons[w] = t.gameObject;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                Transform r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        void StandDownOtherVisuals()
        {
            var frames = GetComponent<PlayerSpriteAnimator>();
            if (frames != null)
            {
                if (frames.enabled) frames.enabled = false; // OnDisable 이 사각형을 다시 켜므로 아래에서 다시 끈다
                if (frames.spriteRenderer != null) frames.spriteRenderer.enabled = false;
            }
            if (controller == null) return;
            if (controller.bodyRenderer != null) controller.bodyRenderer.enabled = false;
            if (controller.facingIndicator != null)
            {
                SpriteRenderer f = controller.facingIndicator.GetComponent<SpriteRenderer>();
                if (f != null) f.enabled = false;
            }
        }

        // ───────── 이벤트 ─────────

        /// <summary>검 스킬 → 상태 이름</summary>
        public static string SkillState(PlayerCombat.CombatSkill skill, int step)
        {
            switch (skill)
            {
                case PlayerCombat.CombatSkill.SwordChain: return "Skill_SwordChain_" + Mathf.Clamp(step, 1, 3);
                case PlayerCombat.CombatSkill.SwordParry:
                    return step > 0 ? "Skill_SwordParry_Counter" : step < 0 ? "Skill_SwordParry_Fail" : "Skill_SwordParry";
                default: return "Skill_" + skill;
            }
        }

        void OnSkillMotion(PlayerCombat.CombatSkill skill, int step) => PlayOneShot(SkillState(skill, step), 0f);

        void OnMotionRequested(string state, float hold)
        {
            if (state.StartsWith("Attack_")) PlayUpper(state);
            else PlayOneShot(state, hold);
        }

        public void PlayHurt() => PlayOneShot(HurtState, 0f);

        public void PlayDeath()
        {
            dead = true;
            PlayOneShot(DeathState, 0f);
        }

        public void Revive()
        {
            dead = false;
            oneShot = null;
            current = null;
        }

        bool Has(string state, int layer) => animator != null && animator.HasState(layer, Animator.StringToHash(state));

        /// <summary>몸 전체 동작을 한 번. hold &gt; 0 이면 그 시간 동안 (반복 동작), 0 이면 클립 길이만큼</summary>
        void PlayOneShot(string state, float hold)
        {
            if (!Has(state, 0)) return; // 아직 동작이 없는 것
            animator.speed = 1f;
            animator.Play(state, 0, 0f);
            current = state;
            oneShot = state;
            oneShotUntil = Time.time + (hold > 0f ? hold : ClipLength(state));
            oneShotActionId = controller != null ? controller.ActionId : 0;
            upperUntil = -1f; // 몸 전체 동작이 윗몸 공격을 덮음
            upperWeight = 0f;
            if (animator.layerCount > UpperLayer) animator.SetLayerWeight(UpperLayer, 0f);
        }

        /// <summary>윗몸 레이어로 기본 공격. 다리는 이동 동작을 계속</summary>
        void PlayUpper(string state)
        {
            if (animator == null || animator.layerCount <= UpperLayer || !Has(state, UpperLayer)) return;
            if (oneShot != null && oneShot.StartsWith("Skill_")) { oneShot = null; current = null; } // 공격이 스킬을 끊음
            animator.Play(state, UpperLayer, 0f);
            upperUntil = Time.time + ClipLength(state);
            upperWeight = 1f;
            animator.SetLayerWeight(UpperLayer, 1f);
        }

        float ClipLength(string state)
        {
            if (clipLength.Count == 0 && animator.runtimeAnimatorController != null)
                foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
                    clipLength[c.name.StartsWith("Rig_") ? c.name.Substring(4) : c.name] = c.length;
            return clipLength.TryGetValue(state, out float length) ? length : 0.3f;
        }

        // ───────── 매 프레임 ─────────

        void LateUpdate()
        {
            if (controller == null || animator == null || rig == null) return;
            float now = Time.time;

            rig.localScale = new Vector3(controller.Facing < 0 ? -1f : 1f, 1f, 1f);

            if (combat != null)
                foreach (KeyValuePair<WeaponType, GameObject> kv in weapons)
                {
                    bool show = combat.CurrentWeapon == kv.Key;
                    if (kv.Value.activeSelf != show) kv.Value.SetActive(show);
                }

            // 윗몸 레이어: 공격이 끝나면 서서히 끔
            if (animator.layerCount > UpperLayer)
            {
                float target = now < upperUntil ? 1f : 0f;
                upperWeight = Mathf.MoveTowards(upperWeight, target, Time.deltaTime / Mathf.Max(0.001f, upperFadeTime));
                animator.SetLayerWeight(UpperLayer, upperWeight);
            }

            Vector2 v = controller.Velocity;
            bool grounded = controller.IsGrounded;
            if (!grounded && wasGrounded) airStart = now;

            if (dead)
            {
                Track(grounded);
                return;
            }

            // A buffered wall kick can happen without a rendered slide frame.
            if (wallJumpPending && !grounded) PlayOneShot(WallJumpState, 0f);
            else if (!grounded && controller.AirJumpsUsed > lastAirJumps) PlayOneShot(DoubleJumpState, 0f);
            wallJumpPending = false;

            // 몸 전체 동작 중: 끝나거나 다른 행동이 나올 때까지 유지
            if (oneShot != null)
            {
                bool interrupted = controller.ActionId != oneShotActionId || controller.IsDashing
                                   || controller.State == PlayerState.Frozen
                                   || (combat != null && combat.IsCharging && !oneShot.StartsWith("Swap_Hammer"))
                                   || (oneShot.EndsWith("_Windup") && combat != null && !combat.IsSkillWindup
                                       && controller.State != PlayerState.SuperJumpWindup);
                if (!interrupted && now < oneShotUntil)
                {
                    if (oneShot == DoubleJumpState || oneShot == WallJumpState)
                    {
                        if (grounded || controller.IsWallSliding) { oneShot = null; current = null; }
                    }
                    if (oneShot != null)
                    {
                        Track(grounded);
                        return;
                    }
                }
                oneShot = null;
                current = null;
            }

            float speed = Mathf.Abs(v.x);
            float playSpeed = 1f;
            string want;

            if (controller.State == PlayerState.Frozen) want = IdleState;
            else if (controller.State == PlayerState.SuperJumpWindup) want = SuperJumpWindupState;
            else if (controller.IsSuperJumpRising) want = SuperJumpState;
            else if (controller.State == PlayerState.Rush) want = SpearRushState;
            else if (controller.State == PlayerState.Grapple) want = GrappleState;
            else if (controller.IsDashing) want = DashState;
            else if (combat != null && combat.IsCharging) want = HammerChargeState;
            else if (!grounded)
            {
                if (controller.IsWallSliding) want = WallSlideState;
                else
                {
                    bool rising = v.y > 0.1f;
                    want = rising ? JumpState : FallState;
                    // 내려가다 다시 위로 (포고 튕김 등) → 점프 자세를 처음부터
                    if (current == FallState && rising)
                    {
                        animator.Play(JumpState, 0, 0f);
                        current = JumpState;
                    }
                }
            }
            else
            {
                if (!wasGrounded && now - airStart >= minAirTimeForLand) landUntil = now + landTime;
                if (speed > runThreshold)
                {
                    want = RunState;
                    playSpeed = Mathf.Clamp(speed / runReferenceSpeed, playSpeedRange.x, playSpeedRange.y);
                }
                else if (speed > moveThreshold)
                {
                    want = WalkState;
                    playSpeed = Mathf.Clamp(speed / walkReferenceSpeed, playSpeedRange.x, playSpeedRange.y);
                }
                else want = now < landUntil ? LandState : IdleState;
            }

            if (!Has(want, 0)) want = grounded ? IdleState : FallState;
            animator.speed = playSpeed;
            if (want != current)
            {
                bool snap = want != IdleState && want != WalkState && want != RunState && want != FallState || current == DashState;
                animator.CrossFadeInFixedTime(want, snap ? snapFade : crossFade, 0);
                current = want;
            }
            Track(grounded);
        }

        void Track(bool grounded)
        {
            wasGrounded = grounded;
            lastAirJumps = grounded ? 0 : controller.AirJumpsUsed;
        }
    }
}
