using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 무기 입력 — 교체 스킬을 쓰면 그 스킬의 무기로 바뀌고, 이후 기본 공격 · 전투 스킬도 그 무기(원소)로 나간다.
    ///   공격 (Z / RB)           → 현재 무기로 공격. 2모션 교대(성능 동일), 앞/위/아래, 대시 공격, 점프 공격
    ///                              공중 ↓ + 공격 = 하단 쳐내기 (포고)
    ///   전투 스킬 (A / RT)      → 현재 무기의 스킬 3개: 그대로 · ↑ · ↓  (PlayerCombat.Skills.cs)
    ///   ↑ + 교체 (S / LT)       → 검: 슈퍼 점프 (지상에서만, 위로 찌르며 튀어오름)
    ///   ←→ + 교체               → 창: 돌진 (완전 직선, 불) / 공중이면 공중 돌진
    ///   교체 홀드               → 망치: 0.6초 모은 뒤 떼면 파쇄 (약한 벽), 일찍 떼면 내려치기 (전기)
    /// 교체 방향은 ↑ 이 ←→ 보다 우선. 공격은 이동을 막지 않는다. 스킬 쿨다운은 스킬별.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public partial class PlayerCombat : MonoBehaviour
    {
        [Header("참조")]
        public PlayerCombatStats stats;
        public GameInput input;
        public PlayerController controller;
        public PlayerAbilities abilities;

        [Header("디버그 표시")]
        public SpriteRenderer hitboxTemplate;
        public SpriteRenderer chargeBar;
        [Tooltip("디버그 모드(` 키)가 켜져 있을 때 공격 판정 박스를 그림. 끄면 디버그 모드에서도 안 그림")]
        public bool showHitboxes = true;

        [Header("공격 범위 — 범위 증가 어빌리티용 (기본 공격만, 1 = 그대로)")]
        [Tooltip("판정 크기와 몸(허리 높이)에서의 거리를 함께 늘림. 공격 이펙트도 같이 커지고, 일정 배율 이상이면 큰 이펙트로 바뀜 (PlayerAttackVfx)")]
        [Range(0.5f, 2f)] public float attackRangeScale = 1f;

        /// <summary>지금 들고 있는 무기 — 기본 공격의 원소와 색이 이걸 따른다</summary>
        public WeaponType CurrentWeapon { get; private set; } = WeaponType.Sword;
        /// <summary>마지막으로 판정을 낸 무기 (HUD 표시용)</summary>
        public WeaponType LastWeapon { get; private set; } = WeaponType.Sword;
        public string LastActionName { get; private set; } = "-";
        public bool IsCharging { get; private set; }
        public float ChargeRatio =>
            IsCharging && stats != null ? Mathf.Clamp01((Time.time - chargeStartTime) / Mathf.Max(0.01f, stats.hammerChargeTime)) : 0f;

        /// <summary>무기가 바뀐 순간 (새 무기)</summary>
        public event Action<WeaponType> WeaponChanged;
        /// <summary>판정이 생긴 순간 — 공격 이펙트용 (PlayerAttackVfx). 이름 = 이펙트 이름(동작 이름과 같음), 크기 · 위치는 범위 배율이 들어간 실제 판정</summary>
        public event Action<AttackVfxRequest> HitboxSpawned;

        public bool HasSpear => abilities == null || abilities.spear;
        public bool HasHammer => abilities == null || abilities.hammer;
        public bool HasSuperJump => abilities == null || abilities.superJump;

        public static string WeaponName(WeaponType w)
        {
            switch (w)
            {
                case WeaponType.Spear: return "창";
                case WeaponType.Hammer: return "둔기";
                default: return "검";
            }
        }

        /// <summary>스킬 쿨다운 남은 비율 (0 = 사용 가능). 검 = 슈퍼 점프, 창 = 돌진, 둔기 = 내려치기/파쇄</summary>
        public float SkillCooldown01(WeaponType w)
        {
            float now = Time.time;
            switch (w)
            {
                case WeaponType.Spear: return Remain(spearReadyTime, spearCooldownLength, now);
                case WeaponType.Hammer: return Remain(hammerReadyTime, hammerCooldownLength, now);
                default: return Remain(superJumpReadyTime, superJumpCooldownLength, now);
            }
        }

        static float Remain(float readyAt, float length, float now) =>
            length <= 0.0001f ? 0f : Mathf.Clamp01((readyAt - now) / length);

        class ActiveHitbox
        {
            public AttackDefinition def;
            public HitInfo info;
            public int facing;
            public float endTime;
            public Func<bool> sustain;
            public bool canPogo;
            public bool pogoDone;
            public Color color;
            public float rehitInterval; // 0보다 크면 이 간격마다 같은 대상을 다시 때림 (집중연격)
            public float nextRehit;
            public SpriteRenderer visual;
            public Vector2 offset, size; // 범위 배율이 들어간 판정 (발 기준 오프셋, x는 바라보는 방향 기준)
            public readonly HashSet<IHittable> hitTargets = new HashSet<IHittable>();
        }

        readonly List<ActiveHitbox> active = new List<ActiveHitbox>();
        readonly Stack<ActiveHitbox> pool = new Stack<ActiveHitbox>();
        readonly Stack<SpriteRenderer> visualPool = new Stack<SpriteRenderer>();
        readonly List<Collider2D> overlaps = new List<Collider2D>(16);
        ContactFilter2D hitFilter;
        Rigidbody2D rb;

        float attackReadyTime, superJumpReadyTime, spearReadyTime, hammerReadyTime;
        float superJumpCooldownLength, spearCooldownLength, hammerCooldownLength;
        float lastAttackTime = -10f;
        int comboIndex;
        float attackBufferedAt = -10f;
        float chargeStartTime;
        string pendingVfx;              // 다음 Spawn 의 이펙트 이름 (기본 공격만 미리 정함, 나머지는 판정 정의로 찾음)
        float pendingRangeScale = 1f;   // 다음 Spawn 의 범위 배율

        static readonly Color SwordColorA = new Color(1f, 1f, 1f, 0.35f);
        static readonly Color SwordColorB = new Color(0.75f, 0.9f, 1f, 0.35f);
        static readonly Color SpearColorA = new Color(1f, 0.5f, 0.1f, 0.45f);
        static readonly Color SpearColorB = new Color(1f, 0.68f, 0.3f, 0.45f);
        static readonly Color HammerColorA = new Color(0.3f, 0.85f, 1f, 0.45f);
        static readonly Color HammerColorB = new Color(0.55f, 0.95f, 1f, 0.45f);
        static readonly Color ChargedColor = new Color(1f, 0.9f, 0.2f, 0.55f);

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            hitFilter = new ContactFilter2D();
            hitFilter.useTriggers = true; // 가시·노드 같은 트리거도 맞힌다
            if (hitboxTemplate != null) hitboxTemplate.enabled = false;
            if (chargeBar != null) chargeBar.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (controller != null) controller.SuperJumpLaunched += OnSuperJumpLaunched;
        }

        void OnDisable()
        {
            if (controller != null) controller.SuperJumpLaunched -= OnSuperJumpLaunched;
        }

        // ───────────────────────── 입력 ─────────────────────────

        void Update()
        {
            if (input == null || stats == null || controller == null) return;
            if (!input.GameplayEnabled || input.WalkOnly)
            {
                // 일시정지 · 키 배치 창이 열리거나 퀵맵을 누르는 동안(걷기만 가능)은 공격 · 스킬 없음, 차지는 발동 없이 취소
                IsCharging = false;
                CancelSkill();
                UpdateVisuals();
                return;
            }
            float now = Time.time;
            bool frozen = controller.State == PlayerState.Frozen;

            if (!frozen && !InSkillLag) // 흘려베기 실패 빈틈 동안은 공격 · 스킬 입력 없음
            {
                if (input.Attack.WasPressedThisFrame()) attackBufferedAt = now;
                if (input.Swap.WasPressedThisFrame()) OnSwapPressed(now);
                if (input.Skill.WasPressedThisFrame()) OnCombatSkillPressed(now);

                // 기본 공격은 선입력 허용
                if (now - attackBufferedAt <= stats.attackBufferTime && now >= attackReadyTime)
                {
                    attackBufferedAt = -10f;
                    IsCharging = false; // 모으던 파쇄는 취소
                    CancelSkill();      // 준비 · 연속 동작 중인 전투 스킬도 취소
                    DoAttack(now);
                }
            }

            UpdateSkill(now, frozen);
            UpdateCharge(now, frozen);
            UpdateVisuals();
        }

        void SetWeapon(WeaponType w)
        {
            if (CurrentWeapon == w) return;
            CurrentWeapon = w;
            WeaponChanged?.Invoke(w);
        }

        // ───────────────────────── 기본 공격 (현재 무기) ─────────────────────────

        void DoAttack(float now)
        {
            bool grounded = controller.IsGrounded;
            float y = input.MoveDigital.y;
            bool dashAttack = controller.IsDashing || now - controller.LastDashEndTime <= stats.dashAttackGrace;

            AttackDefinition def;
            HitFlags flags = HitFlags.None;
            string name;

            if (y > 0f)
            {
                def = grounded ? stats.up : stats.airUp;
                name = grounded ? "위 공격" : "점프 위 공격";
            }
            else if (y < 0f && !grounded)
            {
                def = stats.airDown;
                flags |= HitFlags.DownSlash;
                name = "하단 쳐내기";
            }
            else if (y < 0f)
            {
                def = stats.down;
                name = "아래 공격";
            }
            else if (dashAttack)
            {
                def = stats.dashAttack;
                name = "대시 공격";
            }
            else
            {
                def = grounded ? stats.forward : stats.airForward;
                name = grounded ? "앞 공격" : "점프 앞 공격";
            }

            // 2모션 교대 (성능 동일, 표시만 다름)
            comboIndex = now - lastAttackTime <= stats.comboResetTime ? 1 - comboIndex : 0;
            lastAttackTime = now;
            attackReadyTime = now + def.cooldown;
            WeaponType w = CurrentWeapon;
            LastActionName = WeaponName(w) + ": " + name + (comboIndex == 0 ? " [1]" : " [2]");
            string dir = y > 0f ? (grounded ? "Up" : "AirUp")
                : y < 0f ? (grounded ? "Down" : "AirDown")
                : dashAttack ? "Dash"
                : grounded ? (comboIndex == 0 ? "Fwd_1" : "Fwd_2") : "Air";
            MotionRequested?.Invoke("Attack_" + w + "_" + dir, 0f);

            bool downSlash = (flags & HitFlags.DownSlash) != 0;
            pendingVfx = "Attack_" + w + "_" + dir;
            pendingRangeScale = attackRangeScale;
            Spawn(def, w, stats.ElementOf(w), flags, AttackColor(w, comboIndex), downSlash, null,
                1f, w == WeaponType.Spear ? stats.spearBleedPerHit : 0f, 0f, 0f);
        }

        static Color AttackColor(WeaponType w, int combo)
        {
            switch (w)
            {
                case WeaponType.Spear: return combo == 0 ? SpearColorA : SpearColorB;
                case WeaponType.Hammer: return combo == 0 ? HammerColorA : HammerColorB;
                default: return combo == 0 ? SwordColorA : SwordColorB;
            }
        }

        // ───────────────────────── 교체 스킬 (S / LT + 방향으로 무기 선택) ─────────────────────────

        void OnSwapPressed(float now)
        {
            if (IsCharging) return;
            Vector2 d = input.MoveDigital;
            if (d.y > 0f) { DoSuperJump(now); return; }
            if (d.x != 0f) { DoSpearRush(now, d.x > 0f ? 1 : -1); return; }
            BeginHammer(now);
        }

        // 검: ↑ + 교체
        void DoSuperJump(float now)
        {
            if (!HasSuperJump || now < superJumpReadyTime) return;
            if (!controller.IsGrounded) { LastActionName = "검: 슈퍼 점프 (지상에서만)"; return; }
            if (!controller.TryStartSuperJump()) return;

            superJumpCooldownLength = stats.superJumpCooldown;
            superJumpReadyTime = now + superJumpCooldownLength;
            SetWeapon(WeaponType.Sword);
            LastActionName = "검: 슈퍼 점프";
        }

        void OnSuperJumpLaunched()
        {
            if (stats == null) return;
            int id = controller.ActionId;
            Spawn(stats.superJumpHead, WeaponType.Sword, stats.swordElement, HitFlags.SuperJump, ChargedColor, false,
                () => controller.IsSuperJumpRising && controller.ActionId == id);
        }

        // 창: ←→ + 교체
        void DoSpearRush(float now, int dir)
        {
            if (!HasSpear || now < spearReadyTime) return;
            bool grounded = controller.IsGrounded;
            if (!controller.TryStartRush(dir)) return;

            spearCooldownLength = stats.spearRush.cooldown;
            spearReadyTime = now + spearCooldownLength;
            SetWeapon(WeaponType.Spear);
            LastActionName = grounded ? "창: 돌진" : "창: 공중 돌진";
            int id = controller.ActionId;
            Spawn(stats.spearRush, WeaponType.Spear, stats.spearElement, HitFlags.Rush, SpearColorA, false,
                () => controller.State == PlayerState.Rush && controller.ActionId == id, 1f, stats.spearBleedPerHit, 0f, 0f);
        }

        // 망치: 교체 홀드
        void BeginHammer(float now)
        {
            if (!HasHammer || now < hammerReadyTime) return;
            CancelSkill();
            SetWeapon(WeaponType.Hammer);
            IsCharging = true;
            chargeStartTime = now;
            LastActionName = "둔기: 힘 모으는 중...";
        }

        void UpdateCharge(float now, bool frozen)
        {
            if (!IsCharging) return;
            if (frozen) { IsCharging = false; return; }
            if (input.Swap.IsPressed()) return;

            // 떼는 순간 발동
            IsCharging = false;
            bool charged = now - chargeStartTime >= stats.hammerChargeTime;
            var def = charged ? stats.hammerChargedSmash : stats.hammerSmash;
            hammerCooldownLength = def.cooldown;
            hammerReadyTime = now + hammerCooldownLength;
            LastActionName = charged ? "둔기: 파쇄" : "둔기: 내려치기";
            MotionRequested?.Invoke(charged ? "Swap_HammerCharge_End" : "Swap_HammerCharge_Weak", 0f);
            Spawn(def, WeaponType.Hammer, stats.hammerElement, charged ? HitFlags.Charged : HitFlags.None,
                charged ? ChargedColor : HammerColorA, false, null);
        }

        // ───────────────────────── 히트박스 ─────────────────────────

        void Spawn(AttackDefinition def, WeaponType weapon, Element element, HitFlags flags, Color color, bool canPogo, Func<bool> sustain) =>
            Spawn(def, weapon, element, flags, color, canPogo, sustain, 1f, 0f, 0f, 0f);

        /// <param name="staggerScale">스태거 = 피해 × 무기별 스태거 비율 × 이 값</param>
        /// <param name="bleed">타격 1회당 출혈 누적량</param>
        /// <param name="rehitInterval">0보다 크면 이 간격마다 같은 대상을 다시 때림 (연속 공격)</param>
        /// <param name="bonus">조건부 배율 (HitInfo.bonus 설명 참고)</param>
        void Spawn(AttackDefinition def, WeaponType weapon, Element element, HitFlags flags, Color color, bool canPogo, Func<bool> sustain,
            float staggerScale, float bleed, float rehitInterval, float bonus)
        {
            float rangeScale = pendingRangeScale;
            string vfx = pendingVfx ?? VfxNameOf(def);
            pendingVfx = null;
            pendingRangeScale = 1f;
            if (def == null) return;
            var h = pool.Count > 0 ? pool.Pop() : new ActiveHitbox();
            h.def = def;
            // 범위 배율: 허리 높이를 기준으로 판정 위치와 크기를 함께 늘림
            Vector2 anchor = new Vector2(0f, controller.BodyHeight * 0.5f);
            h.offset = anchor + (def.hitboxOffset - anchor) * rangeScale;
            h.size = def.hitboxSize * rangeScale;
            h.facing = controller.Facing;
            h.endTime = Time.time + def.activeTime;
            h.sustain = sustain;
            h.canPogo = canPogo;
            h.pogoDone = false;
            h.color = color;
            h.rehitInterval = rehitInterval;
            h.nextRehit = Time.time + rehitInterval;
            h.hitTargets.Clear();
            h.info = new HitInfo
            {
                damage = def.damage,
                stagger = def.damage * stats.StaggerRateOf(weapon) * staggerScale,
                bleed = bleed,
                bonus = bonus,
                hitStop = def.hitStop,
                element = element,
                flags = flags,
                weapon = weapon,
                source = gameObject,
            };
            h.visual = showHitboxes ? GetVisual() : null;
            active.Add(h);
            LastWeapon = weapon;
            if (vfx != null)
                HitboxSpawned?.Invoke(new AttackVfxRequest
                {
                    name = vfx, weapon = weapon, offset = h.offset, size = h.size, facing = h.facing,
                    rangeScale = rangeScale, alive = sustain,
                });

            ProcessHitbox(h); // 선딜 없이 즉시 1회 판정
        }

        void FixedUpdate()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var h = active[i];
                bool alive = h.sustain != null ? h.sustain() : Time.time < h.endTime;
                if (!alive)
                {
                    Release(h);
                    active.RemoveAt(i);
                    continue;
                }
                if (h.rehitInterval > 0f && Time.time >= h.nextRehit)
                {
                    h.hitTargets.Clear();
                    h.nextRehit += h.rehitInterval;
                }
                ProcessHitbox(h);
            }
        }

        static Vector2 HitboxCenter(ActiveHitbox h, Vector2 feet) =>
            feet + new Vector2(h.offset.x * h.facing, h.offset.y);

        /// <summary>판정 정의 → 이펙트 이름 (동작 이름과 같게). 기본 공격은 DoAttack 에서 정함</summary>
        string VfxNameOf(AttackDefinition def)
        {
            if (def == null || stats == null) return null;
            if (def == stats.superJumpHead) return "Swap_SuperJump";
            if (def == stats.spearRush) return "Swap_SpearRush";
            if (def == stats.hammerSmash) return "Swap_HammerCharge_Weak";
            if (def == stats.hammerChargedSmash) return "Swap_HammerCharge_End";
            if (def == stats.swordLunge) return "Skill_SwordLunge";
            if (def == stats.swordChain1) return "Skill_SwordChain_1";
            if (def == stats.swordChain2) return "Skill_SwordChain_2";
            if (def == stats.swordChain3) return "Skill_SwordChain_3";
            if (def == stats.swordCounter) return "Skill_SwordParry_Counter";
            if (def == stats.hammerCrush) return "Skill_HammerCrush_End";
            if (def == stats.hammerUpper) return "Skill_HammerUpper";
            if (def == stats.hammerSlam) return "Skill_HammerSlam";
            if (def == stats.hammerShockwave) return "Skill_HammerSlam_Wave";
            if (def == stats.spearFocus) return "Skill_SpearFocus";
            if (def == stats.spearPierce) return "Skill_SpearPierce_End";
            if (def == stats.spearRetreat) return "Skill_SpearRetreat";
            return null;
        }

        void ProcessHitbox(ActiveHitbox h)
        {
            Vector2 feet = rb.position;
            Vector2 center = HitboxCenter(h, feet);
            Vector2 dir = new Vector2(h.offset.x * h.facing, h.offset.y - controller.BodyHeight * 0.5f);
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : new Vector2(h.facing, 0f);

            int n = Physics2D.OverlapBox(center, h.size, 0f, hitFilter, overlaps);
            for (int i = 0; i < n; i++)
            {
                Collider2D c = overlaps[i];
                if (c == null || c.attachedRigidbody == rb) continue;
                IHittable target = c.GetComponentInParent<IHittable>();
                if (target == null || h.hitTargets.Contains(target)) continue;
                h.hitTargets.Add(target);

                HitInfo info = h.info;
                info.point = c.ClosestPoint(center);
                info.direction = dir;
                HitResult result = target.TakeHit(info);

                if (h.canPogo && !h.pogoDone && (result & HitResult.Pogo) != 0)
                {
                    h.pogoDone = true;
                    controller.Pogo();
                }
            }
        }

        void Release(ActiveHitbox h)
        {
            if (h.visual != null)
            {
                h.visual.enabled = false;
                visualPool.Push(h.visual);
                h.visual = null;
            }
            h.sustain = null;
            h.def = null;
            h.rehitInterval = 0f;
            h.hitTargets.Clear();
            pool.Push(h);
        }

        SpriteRenderer GetVisual()
        {
            if (hitboxTemplate == null) return null;
            SpriteRenderer sr = visualPool.Count > 0 ? visualPool.Pop() : Instantiate(hitboxTemplate, transform);
            sr.enabled = DebugMode.On;
            return sr;
        }

        void UpdateVisuals()
        {
            Vector2 feet = transform.position; // 보간된 위치로 그려야 떨리지 않음
            bool debug = DebugMode.On; // 판정 박스는 디버그 모드에서만 보임 (판정 자체는 그대로)
            for (int i = 0; i < active.Count; i++)
            {
                var h = active[i];
                if (h.visual == null) continue;
                if (h.visual.enabled != debug) h.visual.enabled = debug;
                if (!debug) continue;
                Transform t = h.visual.transform;
                t.position = HitboxCenter(h, feet);
                t.localScale = new Vector3(h.size.x, h.size.y, 1f);
                h.visual.color = h.color;
            }

            if (chargeBar != null)
            {
                bool windup = IsSkillWindup; // 분쇄격 · 꿰뚫기 준비도 같은 막대로
                bool show = IsCharging || windup;
                if (chargeBar.gameObject.activeSelf != show) chargeBar.gameObject.SetActive(show);
                if (show)
                {
                    float r = IsCharging ? ChargeRatio : WindupRatio;
                    chargeBar.transform.localScale = new Vector3(Mathf.Max(0.02f, r) * 1.2f, 0.12f, 1f);
                    chargeBar.color = r >= 1f ? new Color(1f, 0.9f, 0.2f) : new Color(0.4f, 0.8f, 1f);
                }
            }
        }
    }
}
