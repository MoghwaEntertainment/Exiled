using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 무기 입력 — 블러드본 변형 공격처럼 '체인지 홀드 + 버튼'으로 다른 무기가 튀어나온다.
    ///   공격              → 검 (기본 무기). 2모션 교대, 성능 동일. 앞/위/아래, 대시 공격, 점프 공격
    ///   스킬              → 검 스킬 (임시: 넓은 베기)
    ///   체인지 + 공격     → 창: 돌진 (완전 직선, 불) / 공중이면 점프 돌진
    ///   체인지 + 스킬     → 망치 (전기): 탭 = 내려치기, 홀드 = 차지, 위 + = 슈퍼 점프
    ///   체인지 단독 탭    → 빈 슬롯 (ChangeTapped 이벤트)
    /// 공격은 이동을 막지 않는다. 쿨다운은 무기별이라 검 후딜 중에도 창/망치로 바로 이어진다.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class PlayerCombat : MonoBehaviour
    {
        [Header("참조")]
        public PlayerCombatStats stats;
        public GameInput input;
        public PlayerController controller;
        public PlayerAbilities abilities;

        [Header("디버그 표시")]
        public SpriteRenderer hitboxTemplate;
        public SpriteRenderer chargeBar;
        public bool showHitboxes = true;

        public WeaponType LastWeapon { get; private set; } = WeaponType.Sword;
        public string LastActionName { get; private set; } = "-";
        public bool IsCharging { get; private set; }
        public float ChargeRatio =>
            IsCharging && stats != null ? Mathf.Clamp01((Time.time - chargeStartTime) / Mathf.Max(0.01f, stats.hammerChargeTime)) : 0f;

        public event Action ChangeTapped;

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
            public SpriteRenderer visual;
            public readonly HashSet<IHittable> hitTargets = new HashSet<IHittable>();
        }

        readonly List<ActiveHitbox> active = new List<ActiveHitbox>();
        readonly Stack<ActiveHitbox> pool = new Stack<ActiveHitbox>();
        readonly Stack<SpriteRenderer> visualPool = new Stack<SpriteRenderer>();
        readonly List<Collider2D> overlaps = new List<Collider2D>(16);
        ContactFilter2D hitFilter;
        Rigidbody2D rb;

        float swordReadyTime, skillReadyTime, spearReadyTime, hammerReadyTime;
        float lastSwordAttackTime = -10f;
        int comboIndex;
        float swordBufferedAt = -10f;
        float changePressedAt = -10f;
        bool comboUsedDuringChange;
        float chargeStartTime;

        static readonly Color SwordColorA = new Color(1f, 1f, 1f, 0.35f);
        static readonly Color SwordColorB = new Color(0.75f, 0.9f, 1f, 0.35f);
        static readonly Color SpearColor = new Color(1f, 0.5f, 0.1f, 0.45f);
        static readonly Color HammerColor = new Color(0.3f, 0.85f, 1f, 0.45f);
        static readonly Color ChargedColor = new Color(1f, 0.9f, 0.2f, 0.55f);

        bool HasSpear => abilities == null || abilities.spear;
        bool HasHammer => abilities == null || abilities.hammer;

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
            if (!input.GameplayEnabled)
            {
                // 환경설정 메뉴가 열리면 차지는 발동 없이 취소
                IsCharging = false;
                UpdateVisuals();
                return;
            }
            float now = Time.time;
            bool frozen = controller.State == PlayerState.Frozen;

            if (input.Change.WasPressedThisFrame())
            {
                changePressedAt = now;
                comboUsedDuringChange = false;
            }
            bool changeHeld = input.Change.IsPressed();

            if (!frozen)
            {
                if (input.Attack.WasPressedThisFrame())
                {
                    if (changeHeld && HasSpear) { comboUsedDuringChange = true; DoSpear(now); }
                    else swordBufferedAt = now;
                }

                if (input.Skill.WasPressedThisFrame())
                {
                    if (changeHeld && HasHammer) { comboUsedDuringChange = true; BeginHammer(now); }
                    else DoSwordSkill(now);
                }

                // 검 공격은 선입력 허용
                if (now - swordBufferedAt <= stats.attackBufferTime && now >= swordReadyTime)
                {
                    swordBufferedAt = -10f;
                    DoSwordAttack(now);
                }
            }

            if (input.Change.WasReleasedThisFrame() && !comboUsedDuringChange && now - changePressedAt <= stats.changeTapTime)
            {
                LastActionName = "체인지 탭 (빈 슬롯)";
                ChangeTapped?.Invoke();
            }

            UpdateCharge(now, frozen);
            UpdateVisuals();
        }

        // ───────────────────────── 검 ─────────────────────────

        void DoSwordAttack(float now)
        {
            bool grounded = controller.IsGrounded;
            float y = input.MoveDigital.y;
            bool dashAttack = controller.IsDashing || now - controller.LastDashEndTime <= stats.dashAttackGrace;

            AttackDefinition def;
            HitFlags flags = HitFlags.None;
            string name;

            if (y > 0f)
            {
                def = grounded ? stats.swordUp : stats.swordAirUp;
                name = grounded ? "검: 위 베기" : "검: 점프 위 베기";
            }
            else if (y < 0f && !grounded)
            {
                def = stats.swordAirDown;
                flags |= HitFlags.DownSlash;
                name = "검: 점프 아래 베기";
            }
            else if (y < 0f)
            {
                def = stats.swordDown;
                name = "검: 아래 베기";
            }
            else if (dashAttack)
            {
                def = stats.swordDashAttack;
                name = "검: 대시 공격";
            }
            else
            {
                def = grounded ? stats.swordForward : stats.swordAirForward;
                name = grounded ? "검: 앞 베기" : "검: 점프 앞 베기";
            }

            // 2모션 교대 (성능 동일, 표시만 다름)
            comboIndex = now - lastSwordAttackTime <= stats.comboResetTime ? 1 - comboIndex : 0;
            lastSwordAttackTime = now;
            swordReadyTime = now + def.cooldown;
            LastActionName = name + (comboIndex == 0 ? " [1]" : " [2]");

            bool downSlash = (flags & HitFlags.DownSlash) != 0;
            Spawn(def, WeaponType.Sword, stats.swordElement, flags, comboIndex == 0 ? SwordColorA : SwordColorB, downSlash, null);
        }

        void DoSwordSkill(float now)
        {
            if (now < skillReadyTime) return;
            var def = stats.swordSkill;
            skillReadyTime = now + def.cooldown;
            LastActionName = "검: 스킬 (임시 넓은 베기)";
            Spawn(def, WeaponType.Sword, stats.swordElement, HitFlags.Skill, SwordColorA, false, null);
        }

        // ───────────────────────── 창 ─────────────────────────

        void DoSpear(float now)
        {
            if (now < spearReadyTime) return;
            bool grounded = controller.IsGrounded;
            if (!controller.TryStartRush()) return;

            spearReadyTime = now + stats.spearRush.cooldown;
            LastActionName = grounded ? "창: 돌진" : "창: 점프 돌진";
            int id = controller.ActionId;
            Spawn(stats.spearRush, WeaponType.Spear, stats.spearElement, HitFlags.Rush, SpearColor, false,
                () => controller.State == PlayerState.Rush && controller.ActionId == id);
        }

        // ───────────────────────── 망치 ─────────────────────────

        void BeginHammer(float now)
        {
            if (now < hammerReadyTime || IsCharging) return;
            LastWeapon = WeaponType.Hammer;

            // 위 + 망치 (지상) → 바닥을 내려쳐 슈퍼 점프
            if (input.MoveDigital.y > 0f && controller.IsGrounded)
            {
                if (controller.TryStartSuperJump())
                {
                    hammerReadyTime = now + stats.superJumpCooldown;
                    LastActionName = "망치: 슈퍼 점프";
                }
                return;
            }

            IsCharging = true;
            chargeStartTime = now;
            LastActionName = "망치: 차지 중...";
        }

        void UpdateCharge(float now, bool frozen)
        {
            if (!IsCharging) return;
            if (frozen) { IsCharging = false; return; }
            if (input.Skill.IsPressed()) return;

            // 떼는 순간 발동
            IsCharging = false;
            bool charged = now - chargeStartTime >= stats.hammerChargeTime;
            var def = charged ? stats.hammerChargedSmash : stats.hammerSmash;
            hammerReadyTime = now + def.cooldown;
            LastActionName = charged ? "망치: 차지 내려치기" : "망치: 내려치기";
            Spawn(def, WeaponType.Hammer, stats.hammerElement, charged ? HitFlags.Charged : HitFlags.None,
                charged ? ChargedColor : HammerColor, false, null);
        }

        void OnSuperJumpLaunched()
        {
            if (stats == null) return;
            int id = controller.ActionId;
            Spawn(stats.hammerSuperJumpLaunch, WeaponType.Hammer, stats.hammerElement, HitFlags.SuperJump, HammerColor, false, null);
            Spawn(stats.hammerSuperJumpHead, WeaponType.Hammer, stats.hammerElement, HitFlags.SuperJump, ChargedColor, false,
                () => controller.IsSuperJumpRising && controller.ActionId == id);
        }

        // ───────────────────────── 히트박스 ─────────────────────────

        void Spawn(AttackDefinition def, WeaponType weapon, Element element, HitFlags flags, Color color, bool canPogo, Func<bool> sustain)
        {
            if (def == null) return;
            var h = pool.Count > 0 ? pool.Pop() : new ActiveHitbox();
            h.def = def;
            h.facing = controller.Facing;
            h.endTime = Time.time + def.activeTime;
            h.sustain = sustain;
            h.canPogo = canPogo;
            h.pogoDone = false;
            h.color = color;
            h.hitTargets.Clear();
            h.info = new HitInfo
            {
                damage = def.damage,
                element = element,
                flags = flags,
                weapon = weapon,
                source = gameObject,
            };
            h.visual = showHitboxes ? GetVisual() : null;
            active.Add(h);
            LastWeapon = weapon;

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
                ProcessHitbox(h);
            }
        }

        Vector2 HitboxCenter(AttackDefinition def, int facing, Vector2 feet) =>
            feet + new Vector2(def.hitboxOffset.x * facing, def.hitboxOffset.y);

        void ProcessHitbox(ActiveHitbox h)
        {
            Vector2 feet = rb.position;
            Vector2 center = HitboxCenter(h.def, h.facing, feet);
            Vector2 dir = new Vector2(h.def.hitboxOffset.x * h.facing, h.def.hitboxOffset.y - controller.BodyHeight * 0.5f);
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : new Vector2(h.facing, 0f);

            int n = Physics2D.OverlapBox(center, h.def.hitboxSize, 0f, hitFilter, overlaps);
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
            h.hitTargets.Clear();
            pool.Push(h);
        }

        SpriteRenderer GetVisual()
        {
            if (hitboxTemplate == null) return null;
            SpriteRenderer sr = visualPool.Count > 0 ? visualPool.Pop() : Instantiate(hitboxTemplate, transform);
            sr.enabled = true;
            return sr;
        }

        void UpdateVisuals()
        {
            Vector2 feet = transform.position; // 보간된 위치로 그려야 떨리지 않음
            for (int i = 0; i < active.Count; i++)
            {
                var h = active[i];
                if (h.visual == null) continue;
                Transform t = h.visual.transform;
                t.position = HitboxCenter(h.def, h.facing, feet);
                t.localScale = new Vector3(h.def.hitboxSize.x, h.def.hitboxSize.y, 1f);
                h.visual.color = h.color;
            }

            if (chargeBar != null)
            {
                bool show = IsCharging;
                if (chargeBar.gameObject.activeSelf != show) chargeBar.gameObject.SetActive(show);
                if (show)
                {
                    float r = ChargeRatio;
                    chargeBar.transform.localScale = new Vector3(Mathf.Max(0.02f, r) * 1.2f, 0.12f, 1f);
                    chargeBar.color = r >= 1f ? new Color(1f, 0.9f, 0.2f) : new Color(0.4f, 0.8f, 1f);
                }
            }
        }
    }
}
