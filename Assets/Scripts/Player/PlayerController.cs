using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    public enum PlayerState { Normal, Dash, AirDash, Grapple, Rush, SuperJumpWindup, Frozen, SkillMove }

    /// <summary>
    /// 플레이어 이동. 1 유닛 = 1m, 피벗 = 발 바닥.
    ///  - Update      : 입력 기록 (선입력 타임스탬프)
    ///  - FixedUpdate : 물리 상태 머신
    /// 대시 / 공중 대시 / 돌진은 '시간'이 아니라 '남은 거리'로 처리해서 4m면 정확히 4m를 간다.
    /// 점프 초속도 물리 스텝 오차를 보정해서 3.5m면 정확히 3.5m 올라간다.
    /// 모든 행동은 서로 캔슬 가능 (공격은 이동을 막지 않음).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("참조")]
        public PlayerMovementStats stats;
        public GameInput input;
        public PlayerAbilities abilities;

        [Header("디버그 표시")]
        public SpriteRenderer bodyRenderer;
        public Transform facingIndicator;
        public SpriteRenderer ropeRenderer;
        public bool tintByState = true;

        const float GroundCheckDistance = 0.05f;
        const float WallCheckDistance = 0.04f;
        const float ActionBufferTime = 0.12f; // 대시 / 갈고리 선입력

        // ───────── 공개 상태 ─────────
        public PlayerState State { get; private set; } = PlayerState.Normal;
        public bool IsGrounded { get; private set; }
        public int Facing { get; private set; } = 1;
        /// <summary>닿아 있는 벽 방향 (-1 왼쪽, 1 오른쪽, 0 없음)</summary>
        public int WallDirection { get; private set; }
        public bool IsWallSliding { get; private set; }
        public bool IsRunning { get; private set; }
        public bool IsSuperJumpRising { get; private set; }
        public bool IsDashing => State == PlayerState.Dash || State == PlayerState.AirDash;
        public float LastDashEndTime { get; private set; } = -10f;
        /// <summary>대시/돌진/갈고리/슈퍼점프를 시작할 때마다 증가 (지속 히트박스 식별용)</summary>
        public int ActionId { get; private set; }
        public int AirJumpsUsed => airJumpsUsed;
        public int AirDashesUsed => airDashesUsed;
        public Vector2 Velocity => rb != null ? rb.linearVelocity : Vector2.zero;
        public Vector2 FeetPosition => rb != null ? rb.position : (Vector2)transform.position;
        public float BodyHeight => col != null ? col.size.y : 1.8f;
        public GrapplePoint GrappleCandidate { get; private set; }
        /// <summary>전투 스킬이 잡아 둔 제자리 고정 중 (걷기 · 방향 전환 없음. 점프 · 대시 · 돌진 등을 하면 풀리고 RootBroken)</summary>
        public bool IsRooted => Time.time < rootUntil;
        /// <summary>Root 를 걸 때마다 증가 — 스킬이 자기 고정인지 확인용</summary>
        public int RootId { get; private set; }
        /// <summary>마지막 고정이 다른 행동(점프 · 대시 등)으로 풀렸는지</summary>
        public bool RootBroken { get; private set; }
        /// <summary>파고베기 · 물러찌르기 같은 스킬 이동 중</summary>
        public bool IsSkillMoving => State == PlayerState.SkillMove;

        // 실측값 (HUD에서 수치 검증용)
        public float LastJumpHeight { get; private set; }
        public float LastDashDistance { get; private set; }
        public float LastAirDashDistance { get; private set; }
        public float LastRushDistance { get; private set; }

        public event Action Respawned;
        public event Action SuperJumpLaunched;
        public event Action WallJumpLaunched;

        Rigidbody2D rb;
        CapsuleCollider2D col;
        ContactFilter2D solidFilter;
        readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(8);

        // 입력
        Vector2 move;
        bool jumpHeld, dashHeld;
        float jumpPressedAt = -10f, dashPressedAt = -10f, grapplePressedAt = -10f;

        // 점프 / 공중
        float lastGroundedTime = -10f;
        bool jumpUsedSinceGrounded;
        bool jumpRising;
        int airJumpsUsed, airDashesUsed, rushAirUsed;
        bool wallClimbable;
        float lastWallTime = -10f;
        int lastWallDir;
        float wallJumpLockUntil = -10f;
        bool runLatched;
        bool trackingApex;
        float apexStartY;

        // 대시 / 돌진 (거리 기반)
        int moveDir = 1;
        float remaining;
        bool carryPhase;
        float carryFrom, carryTo;
        float dashReadyTime;
        float actionStartX;

        // 갈고리
        GrapplePoint grappleTarget;
        GrapplePoint highlighted;
        float grappleTimer;
        float hookLength;
        bool hookAttached;

        // 스킬 고정 / 이동 / 행동 잠금 (PlayerCombat)
        float rootUntil = -10f;
        float actionLockUntil = -10f;
        float skillMoveSpeed;

        // 피격 (PlayerHurt 에서 Hurt 호출): Frozen 상태를 빌려 씀 — 히트스톱 동안 멈춤 → 경직 동안 넉백
        bool hurtActive;
        float hurtStopLeft;
        float hurtKnockLeft;
        float hurtKnockSpeed;
        int hurtDir;

        // 기타
        float stateTimer;
        bool respawnPending;
        Vector2 safePosition;
        float safeTimer;
        Color baseBodyColor = new Color(0.35f, 0.6f, 1f);

        /// <summary>씬의 플레이어 (가상 UI 등이 찾을 때 사용)</summary>
        public static PlayerController Main { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Main = null;

        void OnDestroy()
        {
            if (Main == this) Main = null;
        }

        bool HasDoubleJump => abilities == null || abilities.doubleJump;
        bool HasAirDash => abilities == null || abilities.airDash;
        bool HasWallClimb => abilities == null || abilities.wallClimb;
        bool HasGrapple => abilities == null || abilities.grapple;

        void Awake()
        {
            if (Main == null) Main = this;
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<CapsuleCollider2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;

            solidFilter = new ContactFilter2D();
            solidFilter.useTriggers = false;
            solidFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));

            safePosition = rb.position;
            if (bodyRenderer != null) baseBodyColor = bodyRenderer.color;
            if (ropeRenderer != null) ropeRenderer.enabled = false;
        }

        // ───────────────────────── 입력 ─────────────────────────

        void Update()
        {
            if (input != null)
            {
                float now = Time.time;
                move = input.MoveDigital;
                jumpHeld = input.Jump.IsPressed();
                dashHeld = input.Dash.IsPressed();
                if (input.Jump.WasPressedThisFrame()) jumpPressedAt = now;
                if (input.Dash.WasPressedThisFrame()) dashPressedAt = now;
                if (input.Grapple.WasPressedThisFrame()) grapplePressedAt = now;
            }

            GrappleCandidate = (stats != null && State == PlayerState.Normal && HasGrapple) ? FindGrappleTarget() : null;
            UpdateVisuals();
        }

        bool Buffered(float pressedAt, float window) => Time.time - pressedAt <= window;
        bool JumpBuffered => Buffered(jumpPressedAt, stats.jumpBufferTime);
        bool DashBuffered => Buffered(dashPressedAt, ActionBufferTime);

        // ───────────────────────── 물리 ─────────────────────────

        void FixedUpdate()
        {
            if (stats == null) return;
            float dt = Time.fixedDeltaTime;
            float now = Time.time;

            UpdateContacts(dt, now);

            switch (State)
            {
                case PlayerState.Normal: TickNormal(dt, now); break;
                case PlayerState.Dash: TickDash(dt, now); break;
                case PlayerState.AirDash: TickAirDash(dt, now); break;
                case PlayerState.Grapple: TickGrapple(dt, now); break;
                case PlayerState.Rush: TickRush(dt, now); break;
                case PlayerState.SuperJumpWindup: TickSuperJumpWindup(dt, now); break;
                case PlayerState.Frozen: TickFrozen(dt); break;
                case PlayerState.SkillMove: TickSkillMove(dt, now); break;
            }
        }

        void UpdateContacts(float dt, float now)
        {
            IsGrounded = false;
            if (rb.linearVelocity.y <= 0.01f)
            {
                int n = rb.Cast(Vector2.down, solidFilter, hits, GroundCheckDistance);
                for (int i = 0; i < n; i++)
                {
                    if (hits[i].normal.y > 0.7f) { IsGrounded = true; break; }
                }
            }

            WallDirection = 0;
            wallClimbable = false;
            if (CheckWall(1, out bool climbR)) { WallDirection = 1; wallClimbable = climbR; }
            else if (CheckWall(-1, out bool climbL)) { WallDirection = -1; wallClimbable = climbL; }

            if (IsGrounded)
            {
                lastGroundedTime = now;
                jumpUsedSinceGrounded = false;
                jumpRising = false;
                IsSuperJumpRising = false;
                airJumpsUsed = 0;
                airDashesUsed = 0;
                rushAirUsed = 0;

                // 가시 리스폰 위치: 지상에서 잠깐이라도 안정적으로 서 있던 곳
                if (State == PlayerState.Normal)
                {
                    safeTimer += dt;
                    if (safeTimer >= 0.2f) safePosition = rb.position;
                }
            }
            else safeTimer = 0f;
        }

        bool CheckWall(int dir, out bool climbable)
        {
            climbable = false;
            int n = rb.Cast(new Vector2(dir, 0f), solidFilter, hits, WallCheckDistance);
            for (int i = 0; i < n; i++)
            {
                if (Mathf.Abs(hits[i].normal.x) < 0.9f) continue;
                climbable = hits[i].collider.GetComponentInParent<NonClimbable>() == null;
                return true;
            }
            return false;
        }

        // ───────────────────────── Normal ─────────────────────────

        void TickNormal(float dt, float now)
        {
            // 슈퍼 점프로 올라가는 동안(최고점 · 천장까지)은 점프 · 돌진 · 갈고리로 캔슬 안 됨.
            // 그 사이에 누른 입력은 선입력 시간 안이면 슈퍼 점프가 끝나는 순간 나감
            // 흘려베기 실패 빈틈(LockActions) 동안도 마찬가지
            bool locked = IsSuperJumpRising || now < actionLockUntil;

            // 대시 시작
            if (!locked && DashBuffered && now >= dashReadyTime)
            {
                bool air = !IsGrounded;
                if (!air || (HasAirDash && airDashesUsed < stats.airDashes))
                {
                    dashPressedAt = -10f;
                    StartDash(air);
                    if (air) TickAirDash(dt, now); else TickDash(dt, now);
                    return;
                }
            }

            // 갈고리 시작
            if (!locked && Buffered(grapplePressedAt, ActionBufferTime) && HasGrapple)
            {
                var target = FindGrappleTarget();
                if (target != null)
                {
                    grapplePressedAt = -10f;
                    StartGrapple(target);
                    TickGrapple(dt, now);
                    return;
                }
            }

            Vector2 v = rb.linearVelocity;
            bool wasWallSliding = IsWallSliding;

            // 달리기: 돌진(지상 · 공중) 후 돌진 버튼을 계속 누르고 있는 동안.
            // 방향키를 안 눌러도 보고 있는 방향으로 계속 달리고, 공중(낙하 중)에서도 달리기 속도를 유지한다.
            if (!dashHeld) runLatched = false;
            IsRunning = runLatched;
            float maxSpeed = IsRunning ? stats.runSpeed : stats.walkSpeed;
            float moveX = move.x != 0f ? move.x : (IsRunning ? Facing : 0f);
            float targetX = moveX * maxSpeed;
            bool rooted = IsRooted; // 전투 스킬 준비 · 연속 동작 중: 걷기 · 방향 전환 없음 (점프 · 대시로는 풀림)
            if (rooted) targetX = 0f;

            // 수평 이동 (관성 거의 없음)
            bool controlLocked = now < wallJumpLockUntil;
            if (!controlLocked)
            {
                bool accelerating = Mathf.Abs(targetX) > 0.01f && targetX * v.x >= 0f && Mathf.Abs(targetX) >= Mathf.Abs(v.x);
                float t = IsGrounded
                    ? (accelerating ? stats.groundAccelTime : stats.groundDecelTime)
                    : (accelerating ? stats.airAccelTime : stats.airDecelTime);
                float rate = t <= 0.0001f ? float.MaxValue : stats.runSpeed / t;
                v.x = Mathf.MoveTowards(v.x, targetX, rate * dt);
                if (move.x != 0f && !rooted) Facing = move.x > 0f ? 1 : -1;
            }
            if (WallDirection != 0 && v.x * WallDirection > 0f) v.x = 0f; // 벽에 비비지 않기

            // 벽 슬라이드
            IsWallSliding = false;
            if (HasWallClimb && !IsGrounded && WallDirection != 0 && wallClimbable && v.y <= 0f)
            {
                bool into = move.x * WallDirection > 0f;
                bool away = move.x * WallDirection < 0f;
                if (into || (wasWallSliding && !away)) IsWallSliding = true;
            }
            if (IsWallSliding)
            {
                if (!wasWallSliding) ResetAirMoves();
                Facing = -WallDirection; // 벽 반대쪽을 보고 공격
                lastWallTime = now;
                lastWallDir = WallDirection;
            }

            // 점프 (선입력 + 코요테)
            if (!locked && JumpBuffered)
            {
                if (CanGroundJump(now))
                {
                    jumpPressedAt = -10f;
                    jumpUsedSinceGrounded = true;
                    StartJump(ref v, stats.maxJumpHeight);
                }
                else if (CanWallJump(now))
                {
                    jumpPressedAt = -10f;
                    DoWallJump(ref v, now);
                }
                else if (CanDoubleJump())
                {
                    jumpPressedAt = -10f;
                    airJumpsUsed++;
                    StartJump(ref v, stats.doubleJumpHeight);
                }
            }

            // 가변 점프: 떼면 남은 상승을 자름
            if (jumpRising)
            {
                if (v.y <= 0f) jumpRising = false;
                else if (!jumpHeld)
                {
                    float cap = JumpVelocity(stats.jumpReleaseRiseCap);
                    if (v.y > cap) v.y = cap;
                    jumpRising = false;
                }
            }

            // 중력
            if (!IsGrounded)
            {
                float g = stats.Gravity * (v.y < 0f ? stats.fallGravityMultiplier : 1f);
                v.y -= g * dt;
                float maxFall = IsWallSliding ? stats.wallSlideSpeed : stats.maxFallSpeed;
                if (v.y < -maxFall) v.y = -maxFall;
            }
            else if (v.y < 0f) v.y = 0f;

            if (v.y <= 0f) IsSuperJumpRising = false;

            // 점프 높이 실측 (최고점 = 속도가 0 이하로 바뀌기 직전 위치)
            if (trackingApex && v.y <= 0f)
            {
                LastJumpHeight = rb.position.y - apexStartY;
                trackingApex = false;
            }

            rb.linearVelocity = v;
        }

        bool CanGroundJump(float now) =>
            !jumpUsedSinceGrounded && (IsGrounded || now - lastGroundedTime <= stats.coyoteTime);

        bool CanWallJump(float now) =>
            HasWallClimb && !IsGrounded &&
            ((WallDirection != 0 && wallClimbable) || now - lastWallTime <= stats.wallCoyoteTime);

        bool CanDoubleJump() => HasDoubleJump && airJumpsUsed < stats.airJumps;

        bool CanAnyJump(float now) => CanGroundJump(now) || CanWallJump(now) || CanDoubleJump();

        bool CanStartDash(float now) =>
            now >= dashReadyTime && (IsGrounded || (HasAirDash && airDashesUsed < stats.airDashes));

        void StartJump(ref Vector2 v, float height)
        {
            BreakRoot();
            v.y = JumpVelocity(height);
            jumpRising = true;
            IsSuperJumpRising = false; // 슈퍼 점프 중 점프 = 슈퍼 점프 캔슬 (머리 위 판정 끝)
            IsGrounded = false;
            IsWallSliding = false;
            trackingApex = true;
            apexStartY = rb.position.y;
        }

        void DoWallJump(ref Vector2 v, float now)
        {
            int wallDir = WallDirection != 0 ? WallDirection : lastWallDir;
            StartJump(ref v, stats.wallJumpHeight);
            v.x = -wallDir * stats.wallJumpHorizontalSpeed;
            Facing = -wallDir;
            wallJumpLockUntil = now + stats.wallJumpControlLockTime;
            WallJumpLaunched?.Invoke();
            lastWallTime = -10f;
        }

        void ResetAirMoves()
        {
            airJumpsUsed = 0;
            airDashesUsed = 0;
            rushAirUsed = 0;
        }

        /// <summary>
        /// 목표 높이에 정확히 도달하는 초속. 반암시적 오일러(v 먼저, 위치 나중)로 생기는
        /// 높이 손실(약 v·dt/2)까지 보정한다.
        /// </summary>
        public float JumpVelocity(float height)
        {
            float g = stats.Gravity;
            float gdt = g * Time.fixedDeltaTime;
            return 0.5f * (gdt + Mathf.Sqrt(gdt * gdt + 8f * g * Mathf.Max(0f, height)));
        }

        void ClampHorizontalToMoveSpeed()
        {
            Vector2 v = rb.linearVelocity;
            float max = runLatched ? stats.runSpeed : stats.walkSpeed;
            v.x = Mathf.Clamp(v.x, -max, max);
            rb.linearVelocity = v;
        }

        int InputDirOrFacing()
        {
            if (IsWallSliding) return -WallDirection;
            if (move.x != 0f) return move.x > 0f ? 1 : -1;
            return Facing;
        }

        // ───────────────────────── 대시 / 공중 대시 ─────────────────────────

        void StartDash(bool air)
        {
            BreakRoot();
            moveDir = InputDirOrFacing();
            Facing = moveDir;
            State = air ? PlayerState.AirDash : PlayerState.Dash;
            remaining = air ? stats.airDashStraightDistance : stats.dashDistance;
            carryPhase = false;
            if (air) airDashesUsed++;
            IsWallSliding = false;
            jumpRising = false;
            trackingApex = false;
            actionStartX = rb.position.x;
            IsSuperJumpRising = false;
            ActionId++;
        }

        void TickDash(float dt, float now)
        {
            if (JumpBuffered && CanAnyJump(now)) { EndDash(now); TickNormal(dt, now); return; }
            if (remaining <= 0.0001f || WallDirection == moveDir) { EndDash(now); TickNormal(dt, now); return; }

            float step = Mathf.Min(stats.dashSpeed * dt, remaining);
            remaining -= step;
            rb.linearVelocity = new Vector2(moveDir * step / dt, 0f);
        }

        void TickAirDash(float dt, float now)
        {
            if (JumpBuffered && CanAnyJump(now)) { EndDash(now); TickNormal(dt, now); return; }
            if (WallDirection == moveDir || (carryPhase && IsGrounded)) { EndDash(now); TickNormal(dt, now); return; }

            if (remaining <= 0.0001f)
            {
                if (!carryPhase && stats.airDashCarryDistance > 0.0001f)
                {
                    // 직선 구간 끝 → 하강이 시작되는 여운 구간
                    carryPhase = true;
                    remaining = stats.airDashCarryDistance;
                    carryFrom = stats.dashSpeed;
                    float max = runLatched ? stats.runSpeed : stats.walkSpeed;
                    carryTo = stats.runWhileDashHeld && dashHeld
                        ? stats.runSpeed // 돌진 버튼 유지 → 달리기 속도로 이어짐
                        : Mathf.Max(0f, move.x * moveDir) * max;
                }
                else { EndDash(now); TickNormal(dt, now); return; }
            }

            float speed = stats.dashSpeed;
            float vy = 0f;
            if (carryPhase)
            {
                // 감속 옵션이 켜져 있으면 등감속 (v² 이 거리에 선형) → 정확히 carryDistance 만큼 가고 이동 속도로 이어짐.
                // 꺼져 있으면 돌진 속도를 유지한 채 떨어지기 시작한다.
                if (stats.airDashCarryDecelerates)
                {
                    float k = remaining / stats.airDashCarryDistance;
                    speed = Mathf.Sqrt(carryTo * carryTo + (carryFrom * carryFrom - carryTo * carryTo) * k);
                }
                if (stats.airDashCarryUsesGravity)
                    vy = rb.linearVelocity.y - stats.Gravity * stats.fallGravityMultiplier * dt;
            }

            float step = Mathf.Min(speed * dt, remaining);
            remaining -= step;
            rb.linearVelocity = new Vector2(moveDir * step / dt, vy);
        }

        void EndDash(float now)
        {
            bool air = State == PlayerState.AirDash;
            State = PlayerState.Normal;
            dashReadyTime = now + stats.dashCooldown;
            LastDashEndTime = now;

            float dist = Mathf.Abs(rb.position.x - actionStartX);
            if (air) LastAirDashDistance = dist; else LastDashDistance = dist;

            if (stats.runWhileDashHeld && dashHeld) runLatched = true; // 지상 돌진 · 공중 돌진 모두
            ClampHorizontalToMoveSpeed();
        }

        // ───────────────────────── 갈고리 ─────────────────────────

        Vector2 HandPosition => rb.position + Vector2.up * (BodyHeight * 0.65f);

        GrapplePoint FindGrappleTarget()
        {
            var list = GrapplePoint.Active;
            if (list.Count == 0) return null;

            Vector2 origin = HandPosition;
            Vector2 aim = move.sqrMagnitude > 0.01f ? move.normalized : new Vector2(Facing, 0.75f).normalized;
            GrapplePoint best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                Vector2 to = (Vector2)p.transform.position - origin;
                float dist = to.magnitude;
                if (dist > stats.grappleRange || dist < 0.3f) continue;
                float dot = Vector2.Dot(to / dist, aim);
                if (dot < -0.1f) continue;
                if (!HasLineOfSight(origin, p.transform.position)) continue;
                float score = dist * (2f - dot);
                if (score < bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        bool HasLineOfSight(Vector2 a, Vector2 b)
        {
            int n = Physics2D.Linecast(a, b, solidFilter, hits);
            for (int i = 0; i < n; i++)
                if (hits[i].collider.attachedRigidbody != rb) return false;
            return true;
        }

        void StartGrapple(GrapplePoint target)
        {
            BreakRoot();
            grappleTarget = target;
            State = PlayerState.Grapple;
            hookAttached = false;
            hookLength = 0f;
            grappleTimer = 0f;
            IsWallSliding = false;
            jumpRising = false;
            trackingApex = false;
            IsSuperJumpRising = false;
            ActionId++;
        }

        void TickGrapple(float dt, float now)
        {
            grappleTimer += dt;
            if (grappleTarget == null || !grappleTarget.isActiveAndEnabled || grappleTimer > stats.grappleMaxDuration)
            { EndGrapple(false); TickNormal(dt, now); return; }
            if (JumpBuffered && CanAnyJump(now)) { EndGrapple(false); TickNormal(dt, now); return; }
            if (DashBuffered && CanStartDash(now)) { EndGrapple(false); TickNormal(dt, now); return; }

            Vector2 to = (Vector2)grappleTarget.transform.position - HandPosition;
            float dist = to.magnitude;

            if (!hookAttached)
            {
                // 훅이 날아가는 동안 살짝 멈칫
                hookLength += stats.grappleHookSpeed * dt;
                rb.linearVelocity *= 0.6f;
                if (hookLength >= dist) { hookAttached = true; hookLength = dist; }
                return;
            }

            hookLength = dist;
            if (dist <= stats.grappleArriveDistance) { EndGrapple(true); TickNormal(dt, now); return; }

            float speed = Mathf.Min(stats.grapplePullSpeed, dist / dt);
            rb.linearVelocity = to / dist * speed;
        }

        void EndGrapple(bool arrived)
        {
            State = PlayerState.Normal;
            grappleTarget = null;
            hookAttached = false;
            if (!arrived) return;

            Vector2 v = rb.linearVelocity;
            v.y = JumpVelocity(stats.grappleEndUpBoostHeight);
            v.x = Mathf.Clamp(v.x, -stats.runSpeed, stats.runSpeed);
            rb.linearVelocity = v;
            if (stats.grappleResetsAirMoves) ResetAirMoves();
        }

        // ───────────────────────── 창 돌진 (PlayerCombat에서 호출) ─────────────────────────

        /// <param name="dir">돌진 방향 (-1 / 1). 0이면 입력 방향, 입력이 없으면 바라보는 방향.
        /// 스킬과 방향키를 같은 프레임에 누르는 경우가 많아서 PlayerCombat이 직접 넘긴다.</param>
        public bool TryStartRush(int dir = 0)
        {
            if (stats == null) return false;
            if (State == PlayerState.Frozen || State == PlayerState.Rush || State == PlayerState.SuperJumpWindup) return false;
            if (IsSuperJumpRising) return false; // 슈퍼 점프가 끝날 때까지 캔슬 안 됨
            if (!IsGrounded && rushAirUsed >= stats.rushAirUses) return false;

            float now = Time.time;
            if (State == PlayerState.Grapple) EndGrapple(false);
            if (IsDashing) EndDash(now);

            if (!IsGrounded) rushAirUsed++;
            BreakRoot();
            moveDir = (dir != 0 && !IsWallSliding) ? (dir > 0 ? 1 : -1) : InputDirOrFacing();
            Facing = moveDir;
            State = PlayerState.Rush;
            remaining = stats.rushDistance;
            IsWallSliding = false;
            jumpRising = false;
            trackingApex = false;
            actionStartX = rb.position.x;
            IsSuperJumpRising = false;
            ActionId++;
            return true;
        }

        void TickRush(float dt, float now)
        {
            if (JumpBuffered && CanAnyJump(now)) { EndRush(); TickNormal(dt, now); return; }
            if (DashBuffered && CanStartDash(now)) { EndRush(); TickNormal(dt, now); return; }
            if (remaining <= 0.0001f || WallDirection == moveDir) { EndRush(); TickNormal(dt, now); return; }

            float step = Mathf.Min(stats.rushSpeed * dt, remaining);
            remaining -= step;
            rb.linearVelocity = new Vector2(moveDir * step / dt, 0f);
        }

        void EndRush()
        {
            State = PlayerState.Normal;
            LastRushDistance = Mathf.Abs(rb.position.x - actionStartX);
            ClampHorizontalToMoveSpeed();
        }

        // ───────────────────────── 스킬 고정 · 이동 · 행동 잠금 (PlayerCombat에서 호출) ─────────────────────────

        /// <summary>제자리 고정 (분쇄격 · 꿰뚫기 준비, 집중연격, 흘려베기). 점프 · 대시 · 돌진 등을 하면 풀린다</summary>
        public void Root(float duration)
        {
            rootUntil = Time.time + Mathf.Max(0f, duration);
            RootId++;
            RootBroken = false;
        }

        public void Unroot() => rootUntil = -10f;

        void BreakRoot()
        {
            if (Time.time >= rootUntil) return;
            rootUntil = -10f;
            RootBroken = true;
        }

        /// <summary>점프 · 대시 · 갈고리 잠금 (흘려베기 실패 빈틈). 이 동안 누른 입력은 선입력 시간 안이면 풀리는 순간 나감</summary>
        public void LockActions(float duration) => actionLockUntil = Mathf.Max(actionLockUntil, Time.time + duration);

        /// <summary>
        /// 거리 기반 수평 이동 (파고베기 전진 · 물러찌르기 후퇴). 벽에 막히면 그만큼 덜 간다. 점프 · 대시로 캔슬.
        /// 공중이면 중력은 받는다.
        /// </summary>
        /// <param name="keepFacing">true 면 바라보는 방향은 그대로 (뒤로 물러나며 앞을 찌를 때)</param>
        public bool TryStartSkillMove(int dir, float distance, float speed, bool keepFacing)
        {
            if (stats == null || distance <= 0f || speed <= 0f) return false;
            if (State == PlayerState.Frozen || State == PlayerState.SuperJumpWindup || IsSuperJumpRising) return false;
            float now = Time.time;
            if (State == PlayerState.Grapple) EndGrapple(false);
            if (IsDashing) EndDash(now);
            if (State == PlayerState.Rush) EndRush();
            BreakRoot();
            moveDir = dir >= 0 ? 1 : -1;
            if (!keepFacing) Facing = moveDir;
            State = PlayerState.SkillMove;
            remaining = distance;
            skillMoveSpeed = speed;
            IsWallSliding = false;
            jumpRising = false;
            trackingApex = false;
            ActionId++;
            return true;
        }

        void TickSkillMove(float dt, float now)
        {
            if (JumpBuffered && CanAnyJump(now)) { EndSkillMove(); TickNormal(dt, now); return; }
            if (DashBuffered && CanStartDash(now)) { EndSkillMove(); TickNormal(dt, now); return; }
            if (remaining <= 0.0001f || WallDirection == moveDir) { EndSkillMove(); TickNormal(dt, now); return; }
            float step = Mathf.Min(skillMoveSpeed * dt, remaining);
            remaining -= step;
            float vy = 0f;
            if (!IsGrounded)
            {
                vy = rb.linearVelocity.y - stats.Gravity * stats.fallGravityMultiplier * dt;
                if (vy < -stats.maxFallSpeed) vy = -stats.maxFallSpeed;
            }
            rb.linearVelocity = new Vector2(moveDir * step / dt, vy);
        }

        void EndSkillMove()
        {
            State = PlayerState.Normal;
            ClampHorizontalToMoveSpeed();
        }

        // ───────────────────────── 슈퍼 점프 — 검을 위로 찌르며 튀어오름 (PlayerCombat에서 호출) ─────────────────────────

        public bool TryStartSuperJump()
        {
            if (stats == null || !IsGrounded || State != PlayerState.Normal) return false;
            BreakRoot();
            State = PlayerState.SuperJumpWindup;
            stateTimer = stats.superJumpWindup;
            rb.linearVelocity = Vector2.zero;
            ActionId++;
            return true;
        }

        void TickSuperJumpWindup(float dt, float now)
        {
            stateTimer -= dt;
            if (stateTimer > 0f) { rb.linearVelocity = Vector2.zero; return; }

            State = PlayerState.Normal;
            Vector2 v = rb.linearVelocity;
            v.y = JumpVelocity(stats.superJumpHeight);
            IsGrounded = false;
            jumpUsedSinceGrounded = true;
            jumpRising = false; // 가변 컷 없음
            jumpPressedAt = -10f; // 준비 동작 중에 누른 점프가 발사 순간 바로 캔슬하지 않게
            IsSuperJumpRising = true;
            trackingApex = true;
            apexStartY = rb.position.y;
            rb.linearVelocity = v;
            SuperJumpLaunched?.Invoke();
            TickNormal(dt, now);
        }

        // ───────────────────────── 포고 / 위험 지형 ─────────────────────────

        /// <summary>점프 아래 베기가 포고 가능한 대상에 맞았을 때</summary>
        public void Pogo()
        {
            if (stats == null || State == PlayerState.Frozen) return;
            if (IsSuperJumpRising) return; // 슈퍼 점프가 끝날 때까지 캔슬 안 됨
            if (State == PlayerState.Grapple) EndGrapple(false);
            BreakRoot();
            State = PlayerState.Normal;

            Vector2 v = rb.linearVelocity;
            v.y = JumpVelocity(stats.pogoHeight);
            rb.linearVelocity = v;
            jumpRising = false;
            IsSuperJumpRising = false;
            IsWallSliding = false;
            trackingApex = true;
            apexStartY = rb.position.y;
            if (stats.pogoResetsAirMoves) ResetAirMoves();
        }

        /// <summary>몬스터에게 맞는 중 (히트스톱 + 경직). 이 동안 입력 · 공격 없음</summary>
        public bool IsHurt => hurtActive;

        /// <summary>
        /// 피격 — 히트스톱 동안 그 자리에 멈춘 뒤, 경직 시간 동안 dir 쪽으로 넉백 거리만큼 밀린다 (벽에 막히면 덜 감).
        /// 진행 중인 대시 · 돌진 · 갈고리 · 스킬 이동은 끊긴다. PlayerHurt 가 부른다.
        /// </summary>
        public void Hurt(int dir, float hitStop, float knockbackDistance, float stunTime)
        {
            if (stats == null) return;
            if (State == PlayerState.Frozen && !hurtActive) return; // 가시 복귀 · 연출 중이면 무시
            float now = Time.time;
            if (State == PlayerState.Grapple) EndGrapple(false);
            if (IsDashing) EndDash(now);
            if (State == PlayerState.Rush) EndRush();
            BreakRoot();
            State = PlayerState.Frozen;
            respawnPending = false;
            hurtActive = true;
            hurtStopLeft = Mathf.Max(0f, hitStop);
            stunTime = Mathf.Max(0f, stunTime);
            stateTimer = hurtStopLeft + stunTime;
            hurtDir = dir >= 0 ? 1 : -1;
            hurtKnockLeft = stunTime > 0f ? Mathf.Max(0f, knockbackDistance) : 0f;
            hurtKnockSpeed = stunTime > 0f ? hurtKnockLeft / stunTime : 0f;
            rb.linearVelocity = Vector2.zero;
            IsWallSliding = false;
            jumpRising = false;
            ActionId++;
        }

        void TickHurt(float dt)
        {
            stateTimer -= dt;
            if (hurtStopLeft > 0f)
            {
                hurtStopLeft -= dt;
                rb.linearVelocity = Vector2.zero;
            }
            else
            {
                float step = Mathf.Min(hurtKnockSpeed * dt, hurtKnockLeft);
                if (WallDirection == hurtDir) step = 0f;
                hurtKnockLeft -= step;
                float vy = 0f;
                if (!IsGrounded)
                {
                    vy = rb.linearVelocity.y - stats.Gravity * stats.fallGravityMultiplier * dt;
                    if (vy < -stats.maxFallSpeed) vy = -stats.maxFallSpeed;
                }
                rb.linearVelocity = new Vector2(dt > 0f ? hurtDir * step / dt : 0f, vy);
            }
            if (stateTimer > 0f) return;
            hurtActive = false;
            State = PlayerState.Normal;
            ClampHorizontalToMoveSpeed();
        }

        /// <summary>가시 등에 닿음 → 잠깐 멈췄다가 마지막 안전 지점으로</summary>
        public void HitHazard()
        {
            if (State == PlayerState.Frozen && !hurtActive) return;
            hurtActive = false;
            if (State == PlayerState.Grapple) EndGrapple(false);
            BreakRoot();
            State = PlayerState.Frozen;
            stateTimer = stats != null ? stats.hazardRespawnFreeze : 0.3f;
            respawnPending = true;
            rb.linearVelocity = Vector2.zero;
        }

        /// <summary>테스트 룸 이동 · 사망 연출 등 — 진행 중인 행동을 정리하고 그 자리로 옮긴 뒤 리스폰 이벤트 (카메라가 즉시 맞춤)</summary>
        public void TeleportTo(Vector2 position)
        {
            if (State == PlayerState.Grapple) EndGrapple(false);
            BreakRoot();
            actionLockUntil = -10f;
            hurtActive = false;
            State = PlayerState.Normal;
            stateTimer = 0f;
            respawnPending = false;
            rb.linearVelocity = Vector2.zero;
            rb.position = position;
            transform.position = position;
            safePosition = position;
            safeTimer = 0f;
            IsWallSliding = false;
            jumpRising = false;
            ResetAirMoves();
            Respawned?.Invoke();
        }

        void TickFrozen(float dt)
        {
            if (hurtActive) { TickHurt(dt); return; }
            rb.linearVelocity = Vector2.zero;
            stateTimer -= dt;
            if (stateTimer > 0f) return;

            State = PlayerState.Normal;
            if (!respawnPending) return;
            respawnPending = false;
            rb.position = safePosition;
            transform.position = safePosition;
            IsWallSliding = false;
            jumpRising = false;
            Respawned?.Invoke();
        }

        // ───────────────────────── 표시 ─────────────────────────

        void UpdateVisuals()
        {
            if (facingIndicator != null)
            {
                Vector3 lp = facingIndicator.localPosition;
                lp.x = Mathf.Abs(lp.x) * Facing;
                facingIndicator.localPosition = lp;
            }

            if (bodyRenderer != null && tintByState)
            {
                Color c = baseBodyColor;
                switch (State)
                {
                    case PlayerState.Dash: c = Color.white; break;
                    case PlayerState.AirDash: c = carryPhase ? new Color(0.6f, 0.95f, 1f) : new Color(0.88f, 1f, 1f); break;
                    case PlayerState.Grapple: c = new Color(0.75f, 0.5f, 1f); break;
                    case PlayerState.Rush: c = new Color(1f, 0.55f, 0.2f); break;
                    case PlayerState.SuperJumpWindup: c = new Color(1f, 0.95f, 0.3f); break;
                    case PlayerState.Frozen: c = new Color(1f, 0.3f, 0.3f); break;
                    case PlayerState.SkillMove: c = new Color(0.95f, 0.85f, 0.6f); break;
                    default:
                        if (IsWallSliding) c = new Color(0.4f, 0.9f, 0.5f);
                        else if (IsSuperJumpRising) c = new Color(1f, 0.95f, 0.55f);
                        break;
                }
                bodyRenderer.color = c;
            }

            UpdateRope();
            UpdateGrappleHighlight();
        }

        void UpdateRope()
        {
            if (ropeRenderer == null) return;
            bool show = State == PlayerState.Grapple && grappleTarget != null;
            ropeRenderer.enabled = show;
            if (!show) return;

            Vector2 hand = (Vector2)transform.position + Vector2.up * (BodyHeight * 0.65f);
            Vector2 dir = (Vector2)grappleTarget.transform.position - hand;
            float full = dir.magnitude;
            if (full < 0.001f) { ropeRenderer.enabled = false; return; }
            dir /= full;
            float len = Mathf.Min(hookLength, full);

            Transform t = ropeRenderer.transform;
            t.position = hand + dir * (len * 0.5f);
            t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            t.localScale = new Vector3(len, 0.07f, 1f);
        }

        void UpdateGrappleHighlight()
        {
            GrapplePoint want = State == PlayerState.Grapple ? grappleTarget : GrappleCandidate;
            if (want == highlighted) return;
            if (highlighted != null) highlighted.SetHighlighted(false);
            highlighted = want;
            if (highlighted != null) highlighted.SetHighlighted(true);
        }

        void OnDrawGizmosSelected()
        {
            if (stats == null) return;
            Gizmos.color = new Color(0.6f, 0.9f, 0.4f, 0.5f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * (BodyHeight * 0.65f), stats.grappleRange);
        }
    }
}
