using System;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 무기별 전투 스킬 — 전투 스킬 버튼 (A / RT) 을 그대로 · ↑ · ↓ 와 함께 누르면 지금 들고 있는 무기의 스킬이 나간다.
    ///   검  : 그대로 = 파고베기 · ↑ = 연환참 · ↓ = 흘려베기
    ///   망치: 그대로 = 분쇄격   · ↑ = 올려깨기 · ↓ = 지면강타
    ///   창  : 그대로 = 집중연격 · ↑ = 꿰뚫기   · ↓ = 물러찌르기
    /// 준비 · 연속 동작 중에는 제자리 고정(걷기 · 방향 전환 없음)이고, 점프 · 대시 · 돌진 · 기본 공격으로 캔슬된다.
    /// 스태거 · 출혈 · FP 는 아직 받는 쪽(적 · 자원)이 없어서 판정 정보(HitInfo)와 이벤트에만 싣는다.
    /// 수치는 PlayerCombatStats (테이블 키 Atk_Sword… / Skill_… / Stagger_… / Bleed_…).
    /// </summary>
    public partial class PlayerCombat
    {
        public enum CombatSkill { SwordLunge, SwordChain, SwordParry, HammerCrush, HammerUpper, HammerSlam, SpearFocus, SpearPierce, SpearRetreat }
        const int CombatSkillCount = 9;

        enum SkillPhase { None, Windup, Channel, Chain, Parry, ParryLag }

        SkillPhase phase;
        CombatSkill phaseSkill;
        float phaseStart, phaseUntil;
        int phaseRootId = -1;
        int phaseToken;
        int chainStep;
        float chainNextAt;
        bool chainQueued;
        int chainActionId;
        readonly float[] skillReadyTime = new float[CombatSkillCount];
        readonly float[] skillCooldownLength = new float[CombatSkillCount];

        static readonly Color CounterColor = new Color(1f, 1f, 0.6f, 0.55f);

        /// <summary>흘려베기 성공 (인자 = FP 회복량). FP 가 생기면 여기에 연결</summary>
        public event Action<float> ParrySucceeded;

        /// <summary>전투 스킬이 실제로 나간 순간 (스프라이트 애니메이션 연결용, PlayerSpriteAnimator). 지금은 파고베기만 알림</summary>
        public event Action<CombatSkill> CombatSkillStarted;

        /// <summary>스킬 동작 알림 (리그 애니 연결용, PlayerRigAnimator). step: 연환참 = 1~3타, 흘려베기 = 0 자세 · 1 반격 · -1 실패, 그 외 = 0</summary>
        public event Action<CombatSkill, int> CombatSkillMotion;

        /// <summary>
        /// 동작 알림 (리그 애니 연결용, PlayerRigAnimator). state = 리그 상태 이름, hold = 유지 시간(0 이면 클립 길이).
        /// 기본 공격 Attack_&lt;무기&gt;_&lt;방향&gt;, 창 · 망치 스킬 Skill_*, 망치 내려치기 Swap_HammerCharge_End | _Weak
        /// </summary>
        public event Action<string, float> MotionRequested;

        /// <summary>흘려베기 판정 시간 중 — 적 공격이 닿는 순간 적 쪽에서 TryParry 로 확인</summary>
        public bool IsParryActive => phase == SkillPhase.Parry;
        /// <summary>분쇄격 · 꿰뚫기 준비 중</summary>
        public bool IsSkillWindup => phase == SkillPhase.Windup;
        public float WindupRatio =>
            phase == SkillPhase.Windup ? Mathf.Clamp01((Time.time - phaseStart) / Mathf.Max(0.01f, phaseUntil - phaseStart)) : 0f;
        /// <summary>흘려베기 실패 빈틈 — 공격 · 스킬 입력 무시 (점프 · 대시도 PlayerController.LockActions 로 잠김)</summary>
        bool InSkillLag => phase == SkillPhase.ParryLag;

        /// <summary>전투 스킬 쿨다운 남은 비율 (0 = 사용 가능)</summary>
        public float CombatSkillCooldown01(CombatSkill s) =>
            Remain(skillReadyTime[(int)s], skillCooldownLength[(int)s], Time.time);

        public static string CombatSkillName(CombatSkill s)
        {
            switch (s)
            {
                case CombatSkill.SwordLunge: return "검: 파고베기";
                case CombatSkill.SwordChain: return "검: 연환참";
                case CombatSkill.SwordParry: return "검: 흘려베기";
                case CombatSkill.HammerCrush: return "망치: 분쇄격";
                case CombatSkill.HammerUpper: return "망치: 올려깨기";
                case CombatSkill.HammerSlam: return "망치: 지면강타";
                case CombatSkill.SpearFocus: return "창: 집중연격";
                case CombatSkill.SpearPierce: return "창: 꿰뚫기";
                default: return "창: 물러찌르기";
            }
        }

        bool SkillReady(CombatSkill s, float now) => now >= skillReadyTime[(int)s];

        void StartSkillCooldown(CombatSkill s, float now, float length)
        {
            skillCooldownLength[(int)s] = Mathf.Max(0f, length);
            skillReadyTime[(int)s] = now + Mathf.Max(0f, length);
        }

        // ───────────────────────── 입력 ─────────────────────────

        void OnCombatSkillPressed(float now)
        {
            if (IsCharging) return;
            if (phase == SkillPhase.Chain) { ContinueChain(now); return; }
            if (phase != SkillPhase.None) return; // 준비 · 연속 동작 · 흘려베기 중

            float y = input.MoveDigital.y;
            int slot = y > 0f ? 1 : (y < 0f ? 2 : 0);
            switch (CurrentWeapon)
            {
                case WeaponType.Hammer:
                    if (slot == 0) StartHammerCrush(now);
                    else if (slot == 1) DoHammerUpper(now);
                    else DoHammerSlam(now);
                    break;
                case WeaponType.Spear:
                    if (slot == 0) StartSpearFocus(now);
                    else if (slot == 1) StartSpearPierce(now);
                    else DoSpearRetreat(now);
                    break;
                default:
                    if (slot == 0) DoSwordLunge(now);
                    else if (slot == 1) StartSwordChain(now);
                    else StartSwordParry(now);
                    break;
            }
        }

        // ───────────────────────── 진행 · 취소 ─────────────────────────

        void UpdateSkill(float now, bool frozen)
        {
            if (phase == SkillPhase.None) return;
            if (frozen)
            {
                if (phase == SkillPhase.Chain) EndChain(now); else EndPhase();
                return;
            }
            bool rootLost = phaseRootId >= 0 && controller.RootId == phaseRootId && controller.RootBroken;

            switch (phase)
            {
                case SkillPhase.Windup:
                    if (rootLost) { LastActionName = CombatSkillName(phaseSkill) + " 취소"; EndPhase(); break; }
                    if (now >= phaseUntil) ReleaseWindup(now);
                    break;

                case SkillPhase.Channel:
                    if (rootLost || now >= phaseUntil) EndPhase();
                    break;

                case SkillPhase.Chain:
                    // 대시 등 다른 행동을 하면 후속타 포기
                    if (controller.ActionId != chainActionId || now > phaseUntil) { EndChain(now); break; }
                    if (chainQueued && now >= chainNextAt) { chainQueued = false; ChainHit(now); }
                    break;

                case SkillPhase.Parry:
                    if (rootLost) { EndPhase(); break; }
                    if (now >= phaseUntil)
                    {
                        // 실패 → 짧은 빈틈 (고정은 시작할 때 빈틈까지 걸어 둠)
                        phase = SkillPhase.ParryLag;
                        phaseStart = now;
                        phaseUntil = now + stats.swordParryFailLag;
                        controller.LockActions(stats.swordParryFailLag);
                        LastActionName = "검: 흘려베기 실패 (빈틈)";
                        CombatSkillMotion?.Invoke(CombatSkill.SwordParry, -1);
                    }
                    break;

                case SkillPhase.ParryLag:
                    if (now >= phaseUntil) EndPhase();
                    break;
            }
        }

        /// <summary>제자리 고정을 거는 단계 시작</summary>
        void BeginRootedPhase(SkillPhase p, CombatSkill s, float duration, float extraRoot)
        {
            float now = Time.time;
            phase = p;
            phaseSkill = s;
            phaseStart = now;
            phaseUntil = now + Mathf.Max(0f, duration);
            controller.Root(Mathf.Max(0f, duration) + Mathf.Max(0f, extraRoot));
            phaseRootId = controller.RootId;
            phaseToken++;
        }

        void EndPhase()
        {
            if (phaseRootId >= 0 && controller.RootId == phaseRootId) controller.Unroot();
            phase = SkillPhase.None;
            phaseRootId = -1;
            phaseToken++;
            chainQueued = false;
        }

        /// <summary>기본 공격 · 교체 스킬 · 일시정지 등으로 진행 중인 전투 스킬 취소 (흘려베기 실패 빈틈은 취소 안 됨)</summary>
        void CancelSkill()
        {
            if (phase == SkillPhase.None || phase == SkillPhase.ParryLag) return;
            if (phase == SkillPhase.Chain) { EndChain(Time.time); return; }
            EndPhase();
        }

        void ReleaseWindup(float now)
        {
            CombatSkill s = phaseSkill;
            // 고정은 extraRoot 만큼 조금 더 남았다가 저절로 풀린다 (후딜)
            phase = SkillPhase.None;
            phaseRootId = -1;
            phaseToken++;

            switch (s)
            {
                case CombatSkill.HammerCrush:
                    StartSkillCooldown(s, now, stats.hammerCrush.cooldown);
                    LastActionName = CombatSkillName(s);
                    MotionRequested?.Invoke("Skill_HammerCrush_End", 0f);
                    Spawn(stats.hammerCrush, WeaponType.Hammer, stats.hammerElement, HitFlags.Skill | HitFlags.BreakBonus, ChargedColor, false, null,
                        1f, 0f, 0f, stats.hammerCrushBrokenBonus);
                    break;
                case CombatSkill.SpearPierce:
                    StartSkillCooldown(s, now, stats.spearPierce.cooldown);
                    LastActionName = CombatSkillName(s);
                    MotionRequested?.Invoke("Skill_SpearPierce_End", 0f);
                    Spawn(stats.spearPierce, WeaponType.Spear, stats.spearElement, HitFlags.Skill | HitFlags.Pierce, SpearColorB, false, null,
                        1f, stats.spearBleedPerHit * stats.spearPierceBleedRate, 0f, 0f);
                    break;
            }
        }

        // ───────────────────────── 검 ─────────────────────────

        // 그대로: 파고베기 — 짧게 전진하며 빠르게 벤다. 무적 없음, 끝나면 바로 회피 가능
        void DoSwordLunge(float now)
        {
            const CombatSkill s = CombatSkill.SwordLunge;
            if (!SkillReady(s, now)) return;
            float mx = input.MoveDigital.x;
            int dir = mx != 0f ? (mx > 0f ? 1 : -1) : controller.Facing;
            if (!controller.TryStartSkillMove(dir, stats.swordLungeDistance, stats.swordLungeSpeed, false)) return;

            StartSkillCooldown(s, now, stats.swordLunge.cooldown);
            LastActionName = CombatSkillName(s);
            CombatSkillStarted?.Invoke(s);
            CombatSkillMotion?.Invoke(s, 0);
            int id = controller.ActionId;
            float minEnd = now + stats.swordLunge.activeTime;
            Spawn(stats.swordLunge, WeaponType.Sword, stats.swordElement, HitFlags.Skill, SwordColorB, false,
                () => (controller.IsSkillMoving && controller.ActionId == id) || Time.time < minEnd);
        }

        // ↑: 연환참 — 추가 입력으로 최대 3회. 타격 사이에 안 누르면 끝 (그 사이 회피 가능), 마지막 타격이 가장 셈
        void StartSwordChain(float now)
        {
            const CombatSkill s = CombatSkill.SwordChain;
            if (!SkillReady(s, now)) return;
            phase = SkillPhase.Chain;
            phaseSkill = s;
            phaseRootId = -1;
            phaseToken++;
            chainStep = 0;
            chainQueued = false;
            chainActionId = controller.ActionId;
            ChainHit(now);
        }

        void ContinueChain(float now)
        {
            if (chainStep >= 3) return;
            if (now < chainNextAt) { chainQueued = true; return; } // 조금 일찍 누르면 다음 타격 가능한 순간에 나감
            ChainHit(now);
        }

        void ChainHit(float now)
        {
            chainStep++;
            AttackDefinition def = chainStep == 1 ? stats.swordChain1 : chainStep == 2 ? stats.swordChain2 : stats.swordChain3;
            LastActionName = CombatSkillName(CombatSkill.SwordChain) + " " + chainStep + "타";
            CombatSkillMotion?.Invoke(CombatSkill.SwordChain, chainStep);
            Color c = chainStep == 3 ? ChargedColor : (chainStep == 1 ? SwordColorA : SwordColorB);
            Spawn(def, WeaponType.Sword, stats.swordElement, HitFlags.Skill, c, false, null);
            chainNextAt = now + def.cooldown;
            phaseUntil = chainNextAt + stats.swordChainWindow;
            if (chainStep >= 3) EndChain(now);
        }

        void EndChain(float now)
        {
            if (phase != SkillPhase.Chain) return;
            AttackDefinition last = chainStep >= 3 ? stats.swordChain3 : chainStep == 2 ? stats.swordChain2 : stats.swordChain1;
            StartSkillCooldown(CombatSkill.SwordChain, now, last.cooldown);
            phase = SkillPhase.None;
            phaseToken++;
            chainQueued = false;
        }

        // ↓: 흘려베기 — 짧은 시간 공격을 받아 흘림. 판정 시간 동안 제자리, 실패하면 짧은 빈틈
        void StartSwordParry(float now)
        {
            const CombatSkill s = CombatSkill.SwordParry;
            if (!SkillReady(s, now)) return;
            StartSkillCooldown(s, now, stats.swordParryCooldown);
            BeginRootedPhase(SkillPhase.Parry, s, stats.swordParryWindow, stats.swordParryFailLag);
            LastActionName = CombatSkillName(s);
            CombatSkillMotion?.Invoke(s, 0);
        }

        /// <summary>
        /// 적 공격이 플레이어에게 닿는 순간 적 쪽에서 호출한다. 흘려베기 판정 중이고 받을 수 있는 공격이면 성공 →
        /// 즉시 반격 + FP 회복(ParrySucceeded). 일반 투사체면 reflected = true (반사는 투사체 쪽에서 처리).
        /// </summary>
        /// <param name="parryable">잡기 · 장판 · 대형 투사체 등 받을 수 없는 공격은 false</param>
        /// <param name="projectile">일반 투사체인지</param>
        public bool TryParry(bool parryable, bool projectile, out bool reflected)
        {
            reflected = false;
            if (phase != SkillPhase.Parry || !parryable) return false;
            EndPhase();
            reflected = projectile;
            LastActionName = CombatSkillName(CombatSkill.SwordParry) + " 성공 — 반격";
            CombatSkillMotion?.Invoke(CombatSkill.SwordParry, 1);
            Spawn(stats.swordCounter, WeaponType.Sword, stats.swordElement, HitFlags.Skill | HitFlags.Counter, CounterColor, false, null);
            ParrySucceeded?.Invoke(stats.swordParryFpGain);
            return true;
        }

        // ───────────────────────── 망치 ─────────────────────────

        // 그대로: 분쇄격 — 긴 준비 후 크게 내려침. 무너진 적 추가 피해
        void StartHammerCrush(float now)
        {
            const CombatSkill s = CombatSkill.HammerCrush;
            if (!SkillReady(s, now)) return;
            BeginRootedPhase(SkillPhase.Windup, s, stats.hammerCrushWindup, 0.1f);
            LastActionName = CombatSkillName(s) + " 준비...";
            MotionRequested?.Invoke("Skill_HammerCrush_Windup", stats.hammerCrushWindup + 0.1f);
        }

        // ↑: 올려깨기 — 아래에서 위로 크게. 스태거 비중이 높고 띄움, 비행형 스태거 2배
        void DoHammerUpper(float now)
        {
            const CombatSkill s = CombatSkill.HammerUpper;
            if (!SkillReady(s, now)) return;
            StartSkillCooldown(s, now, stats.hammerUpper.cooldown);
            LastActionName = CombatSkillName(s);
            MotionRequested?.Invoke("Skill_HammerUpper", 0f);
            Spawn(stats.hammerUpper, WeaponType.Hammer, stats.hammerElement, HitFlags.Skill | HitFlags.Launch, HammerColorB, false, null,
                stats.hammerUpperStaggerScale, 0f, 0f, stats.hammerUpperFlyingBonus);
        }

        // ↓: 지면강타 — 지상에서만. 직접 타격(강) + 전방 짧은 충격파(약, 지상 적만)
        void DoHammerSlam(float now)
        {
            const CombatSkill s = CombatSkill.HammerSlam;
            if (!SkillReady(s, now)) return;
            if (!controller.IsGrounded) { LastActionName = CombatSkillName(s) + " (지상에서만)"; return; }
            StartSkillCooldown(s, now, stats.hammerSlam.cooldown);
            LastActionName = CombatSkillName(s);
            MotionRequested?.Invoke("Skill_HammerSlam", 0f);
            Spawn(stats.hammerSlam, WeaponType.Hammer, stats.hammerElement, HitFlags.Skill, HammerColorA, false, null);
            Spawn(stats.hammerShockwave, WeaponType.Hammer, stats.hammerElement, HitFlags.Skill | HitFlags.Shockwave, HammerColorB, false, null);
        }

        // ───────────────────────── 창 ─────────────────────────

        // 그대로: 집중연격 — 바라보는 방향으로 짧은 시간 빠르게 연속 공격. 제자리, 타격마다 출혈
        void StartSpearFocus(float now)
        {
            const CombatSkill s = CombatSkill.SpearFocus;
            if (!SkillReady(s, now)) return;
            float duration = stats.spearFocusDuration;
            StartSkillCooldown(s, now, duration + stats.spearFocus.cooldown);
            BeginRootedPhase(SkillPhase.Channel, s, duration, 0f);
            int token = phaseToken;
            LastActionName = CombatSkillName(s);
            MotionRequested?.Invoke("Skill_SpearFocus", duration);
            Spawn(stats.spearFocus, WeaponType.Spear, stats.spearElement, HitFlags.Skill, SpearColorA, false,
                () => phase == SkillPhase.Channel && phaseToken == token,
                1f, stats.spearBleedPerHit, Mathf.Max(0.02f, stats.spearFocusInterval), 0f);
        }

        // ↑: 꿰뚫기 — 짧은 준비 후 일직선 긴 관통. 여러 적을 관통, 출혈은 비율만큼
        void StartSpearPierce(float now)
        {
            const CombatSkill s = CombatSkill.SpearPierce;
            if (!SkillReady(s, now)) return;
            BeginRootedPhase(SkillPhase.Windup, s, stats.spearPierceWindup, 0.08f);
            LastActionName = CombatSkillName(s) + " 준비...";
            MotionRequested?.Invoke("Skill_SpearPierce_Windup", stats.spearPierceWindup + 0.08f);
        }

        // ↓: 물러찌르기 — 뒤로 짧게 물러나며 앞을 찌름. 지형에 막히면 덜 물러남
        void DoSpearRetreat(float now)
        {
            const CombatSkill s = CombatSkill.SpearRetreat;
            if (!SkillReady(s, now)) return;
            int facing = controller.Facing;
            if (!controller.TryStartSkillMove(-facing, stats.spearRetreatDistance, stats.spearRetreatSpeed, true)) return;

            StartSkillCooldown(s, now, stats.spearRetreat.cooldown);
            LastActionName = CombatSkillName(s);
            MotionRequested?.Invoke("Skill_SpearRetreat", 0f);
            int id = controller.ActionId;
            float minEnd = now + stats.spearRetreat.activeTime;
            Spawn(stats.spearRetreat, WeaponType.Spear, stats.spearElement, HitFlags.Skill, SpearColorB, false,
                () => (controller.IsSkillMoving && controller.ActionId == id) || Time.time < minEnd,
                1f, stats.spearBleedPerHit, 0f, 0f);
        }
    }
}
