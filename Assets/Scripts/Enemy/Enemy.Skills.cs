using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 몬스터 스킬 실행 — SKILL 테이블 MONSTER_ATK 행을 그대로 쓴다.
    ///   한 번 = (이동) → 예고(Hit_Time) → 판정(Active_Time, Hit_Interval 마다 다시 맞힘) · 발사 · 돌진 · 급강하 → 후딜(Lag_Time) → (엄폐 복귀)
    ///   Repeat_Count 만큼 반복 → 휴식(Rest_Time, 제자리 · 비행형은 낮게) → Cooldown
    ///   예고 이펙트: Tell_Vfx, 비우면 머리 위 Enemy_Tell(금색 = 흘려베기 가능) / Enemy_Tell_Unblockable(붉은색). Hit_Origin TARGET 이면 대상 바닥에
    /// 이동 방식 (Move_Type):
    ///   DASH          — 판정을 켠 채 Move_Speed 로 최대 Move_Distance 돌진, 플레이어 앞 · 벽 · 낭떠러지에서 멈춤 (Enemy_Charge_Stop)
    ///   DASH_THROUGH  — 플레이어 쪽으로 Move_Distance 를 끝까지 달림 (지나쳐 감)
    ///   RETREAT       — 플레이어가 사용 거리 절반 안이면 예고 전에 Move_Distance 만큼 물러남 (플레이어를 바라본 채)
    ///   DIVE          — 예고 동안 조준 → 플레이어 발밑 땅으로 Move_Speed 급강하 → 착지(Enemy_Dive_Impact), 후딜 동안 땅에 박힘
    /// 판정 위치 (Hit_Origin): SELF = 발 + Offset, TARGET = 예고 시작 때 플레이어 발밑 땅 + Offset, BOTH = 앞뒤 양쪽
    /// 특수 (Pattern):
    ///   GUARD_COUNTER — 예고 동안 앞쪽 공격을 막음(스태거만 쌓임). 막거나 플레이어가 판정 안에 들어오면 바로 반격. 돌아보지 않음 → 뒤로 넘어가면 노출
    ///   COVER_PEEK    — 처음 쓸 때 그 자리에 엄폐물 생성. 엄폐물에서 Move_Distance 만큼 나와 공격 → 후딜 뒤 엄폐물로 돌아감
    /// 투사체 (Projectile_ID): 판정 순간 PROJECTILE 행으로 EnemyProjectile 발사
    /// 사용 조건: 쿨다운이 끝났고 플레이어가 Effective_Range 안 (가운데끼리 가로 거리, 지상형은 위아래 3m 안)
    /// 판정이 플레이어에 닿으면 PlayerHurt.TakeEnemyHit (EnemyHit.From: 피해 · 히트스톱 · 흘려베기 · 넉백 · 경직 · 잡기)
    ///   → 흘려베기 당하면 스킬이 끊기고 parriedStunTime 동안 멈춤.
    /// </summary>
    public partial class Enemy
    {
        public enum CastPhase { Move, Windup, Active, Lag, Back, Rest }

        /// <summary>쓰는 중인 스킬 (없으면 null)</summary>
        public SkillTable.Row Casting { get; private set; }
        public CastPhase Phase { get; private set; }
        public bool IsCasting => Casting != null;
        /// <summary>남은 반복 횟수 (지금 것 포함)</summary>
        public int RepeatLeft { get; private set; }
        /// <summary>지금 반복의 시작부터 지난 몬스터 시간</summary>
        public float RepeatElapsed => localTime - repeatStart;
        public bool ArmorActive => Casting != null && Casting.HasArmor && Phase != CastPhase.Rest && RepeatElapsed >= Casting.armorStart && RepeatElapsed <= Casting.armorEnd;
        /// <summary>방어 자세 (GUARD_COUNTER 예고 중)</summary>
        public bool Guarding => Casting != null && Casting.pattern == SkillPattern.GuardCounter && Phase == CastPhase.Windup;
        public float PhaseElapsed => localTime - phaseStart;

        public int PlayerHits { get; private set; }
        public int TimesParried { get; private set; }

        float phaseStart;
        float repeatStart;
        float parriedUntil = -10f;
        Vector2 castTarget;
        bool playerHitThisActive;
        float nextRehit;
        float dashLeft;
        int dashDir;
        bool dashDone;
        Vector2 diveTo;
        bool diveLanded;
        float moveGoalX;
        bool guardTriggered;
        VfxHandle tellVfx;
        VfxHandle trailVfx;
        readonly Dictionary<string, float> cooldownUntil = new Dictionary<string, float>();
        readonly List<SkillTable.Row> candidates = new List<SkillTable.Row>();
        readonly List<int> weights = new List<int>();
        readonly Collider2D[] overlaps = new Collider2D[16];

        // ───────────────────────── 고르기 ─────────────────────────

        readonly List<MonsterTable.MovesetNode> moveset = new List<MonsterTable.MovesetNode>();

        /// <summary>무브셋 노드를 한 번 찾아 둔다 (소환 · 모드 바꿀 때)</summary>
        void CacheMoveset()
        {
            moveset.Clear();
            MonsterTable mt = MonsterTable.Instance;
            if (mt != null && Data != null) moveset.AddRange(mt.GetMoveset(Data.movesetId));
        }

        /// <summary>쓸 수 있는 스킬 목록 (SkillLoop 는 지정 스킬 하나, 아니면 무브셋)</summary>
        void CollectSkills(List<SkillTable.Row> list, List<int> w)
        {
            list.Clear();
            w.Clear();
            SkillTable table = SkillTable.Instance;
            if (table == null) return;
            if (mode == MonsterAiMode.SkillLoop && !string.IsNullOrEmpty(loopSkill))
            {
                SkillTable.Row row = table.Get(loopSkill);
                if (Runnable(row, table)) { list.Add(row); w.Add(1); }
                return;
            }
            foreach (MonsterTable.MovesetNode node in moveset)
            {
                SkillTable.Row row = table.Get(node.skillId);
                if (!Runnable(row, table)) continue; // is_use None · 없는 스킬 · 투사체가 없는 스킬
                list.Add(row);
                w.Add(Mathf.Max(0, node.weight));
            }
        }

        static readonly HashSet<string> warnedSkills = new HashSet<string>();

        /// <summary>지금 실행할 수 있는 스킬인가. Projectile_ID 가 PROJECTILE 에 없으면 건너뜀 (한 번만 알림)</summary>
        static bool Runnable(SkillTable.Row row, SkillTable table)
        {
            if (row == null) return false;
            if (!row.HasProjectile || table.GetProjectile(row.projectileId) != null) return true;
            if (warnedSkills.Add(row.index))
                Debug.LogWarning($"[Exiled] 몬스터 스킬 {row.index}: PROJECTILE 에 없는 투사체 '{row.projectileId}' — 건너뜁니다.");
            return false;
        }

        /// <summary>사용 거리 = 몬스터 가운데 ↔ 플레이어 가운데 가로 거리 (SKILL Effective_Range, 0 이면 1.5m)</summary>
        static float UseRange(SkillTable.Row row) => row.effectiveRange > 0f ? row.effectiveRange : 1.5f;

        /// <summary>추적할 때 멈출 거리: 쓸 수 있는 스킬 중 가장 짧은 사용 거리의 80% (몸이 겹치지 않게 최소 몸 절반 + 0.5m, 비행형은 0.3m)</summary>
        float ApproachRange()
        {
            CollectSkills(candidates, weights);
            float best = float.MaxValue;
            foreach (SkillTable.Row row in candidates) best = Mathf.Min(best, UseRange(row));
            if (best == float.MaxValue) best = 1.5f;
            return Mathf.Max(IsFlying ? 0.3f : Width * 0.5f + 0.5f, best * 0.8f);
        }

        bool TryStartSkill(float dist, float absDx, float dy)
        {
            if (!IsFlying && Mathf.Abs(dy) > 3f) return false;
            CollectSkills(candidates, weights);
            int total = 0;
            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                SkillTable.Row row = candidates[i];
                bool ready = !cooldownUntil.TryGetValue(row.index, out float until) || localTime >= until;
                bool inRange = absDx <= UseRange(row);
                if (!ready || !inRange || weights[i] <= 0)
                {
                    candidates.RemoveAt(i);
                    weights.RemoveAt(i);
                    continue;
                }
                total += weights[i];
            }
            if (candidates.Count == 0 || total <= 0) return false;
            int pick = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < candidates.Count; i++)
            {
                pick -= weights[i];
                if (pick < 0) { StartSkill(candidates[i]); return true; }
            }
            StartSkill(candidates[candidates.Count - 1]);
            return true;
        }

        // ───────────────────────── 실행 ─────────────────────────

        void StartSkill(SkillTable.Row row)
        {
            Casting = row;
            RepeatLeft = Mathf.Max(1, row.repeatCount);
            if (row.pattern == SkillPattern.CoverPeek && cover == null)
                cover = EnemyCover.Create(this, Feet, new Vector2(Mathf.Max(1.2f, Width + 0.4f), Height + 0.9f));
            BeginRepeat();
        }

        void SetPhase(CastPhase p)
        {
            Phase = p;
            phaseStart = localTime;
        }

        void BeginRepeat()
        {
            repeatStart = localTime;
            playerHitThisActive = false;
            guardTriggered = false;
            float dx = TargetFeet.x - Feet.x;
            int toPlayer = dx >= 0f ? 1 : -1;
            FaceTo(dx);

            if (Casting.moveType == SkillMoveType.Retreat && Casting.moveDistance > 0f && Mathf.Abs(dx) < UseRange(Casting) * 0.5f)
            {
                moveGoalX = Feet.x - toPlayer * Casting.moveDistance;
                SetPhase(CastPhase.Move);
                return;
            }
            if (Casting.pattern == SkillPattern.CoverPeek && HasCover && Casting.moveDistance > 0f)
            {
                moveGoalX = cover.X + toPlayer * Casting.moveDistance;
                SetPhase(CastPhase.Move);
                return;
            }
            BeginWindup();
        }

        void BeginWindup()
        {
            SetPhase(CastPhase.Windup);
            castTarget = Casting.hitOrigin == SkillHitOrigin.Target ? GroundUnder(TargetFeet) : TargetFeet;
            FaceTo(TargetFeet.x - Feet.x);
            Vfx.Stop(tellVfx);
            if (Casting.hitTime <= 0f)
            {
                BeginActive();
                return;
            }

            bool custom = !string.IsNullOrEmpty(Casting.tellVfx);
            string tell = custom ? Casting.tellVfx : Casting.parryType == SkillParryType.Unblockable ? "Enemy_Tell_Unblockable" : "Enemy_Tell";
            SkillTable.Row row = Casting;
            float start = repeatStart;
            Func<bool> alive = () => this != null && Casting == row && repeatStart == start && Phase == CastPhase.Windup;
            if (Casting.hitOrigin == SkillHitOrigin.Target)
                tellVfx = Vfx.Play(new VfxSpec { name = tell, position = castTarget, ground = true, facing = Facing, alive = alive });
            else
                tellVfx = Vfx.PlayFollow(tell, transform, new Vector2(0f, custom ? Height * 0.5f : Height + 0.35f), Facing, alive);
        }

        void BeginActive()
        {
            SetPhase(CastPhase.Active);
            playerHitThisActive = false;
            nextRehit = 0f;
            Vfx.Stop(tellVfx);

            if (Casting.HasProjectile)
            {
                FireProjectile();
                return;
            }
            switch (Casting.moveType)
            {
                case SkillMoveType.Dash:
                case SkillMoveType.DashThrough:
                    dashDir = TargetFeet.x >= Feet.x ? 1 : -1;
                    SetFacing(dashDir);
                    dashLeft = Mathf.Max(0f, Casting.moveDistance);
                    dashDone = dashLeft <= 0f;
                    PlayTrail();
                    return;
                case SkillMoveType.Dive:
                    diveTo = GroundUnder(castTarget);
                    diveLanded = false;
                    SetFacing(diveTo.x >= Feet.x ? 1 : -1);
                    PlayTrail();
                    return;
            }
            PlayHitVfx();
        }

        void TickSkill(float dt)
        {
            if (Casting == null) return;
            float t = localTime - phaseStart;
            switch (Phase)
            {
                case CastPhase.Move:
                    if (SkillMove(moveGoalX, SkillSpeed())) BeginWindup();
                    break;

                case CastPhase.Windup:
                    if (Casting.moveType == SkillMoveType.Dive) castTarget = TargetFeet;            // 급강하: 조준을 계속 맞춤
                    else if (Casting.pattern != SkillPattern.GuardCounter && Casting.hitOrigin != SkillHitOrigin.Target)
                        FaceTo(TargetFeet.x - Feet.x);                                             // 방어는 돌아보지 않음
                    if (Casting.pattern == SkillPattern.GuardCounter && (guardTriggered || PlayerIn(HitboxCenter(Facing), Casting.size) != null))
                    {
                        BeginActive();
                        break;
                    }
                    if (t >= Casting.hitTime) BeginActive();
                    break;

                case CastPhase.Active:
                    if (Casting.moveType == SkillMoveType.Dash || Casting.moveType == SkillMoveType.DashThrough)
                    {
                        TickDash(dt);
                        if (ProcessHitbox()) return;
                        if (dashDone) EndActive();
                    }
                    else if (Casting.moveType == SkillMoveType.Dive && !Casting.HasProjectile)
                    {
                        TickDive(dt);
                        if (ProcessHitbox()) return;
                        if (diveLanded) EndActive();
                    }
                    else
                    {
                        if (ProcessHitbox()) return;
                        if (t >= Mathf.Max(0.02f, Casting.activeTime)) EndActive();
                    }
                    break;

                case CastPhase.Lag:
                    if (t < Casting.lagTime) break;
                    if (Casting.pattern == SkillPattern.CoverPeek && HasCover)
                    {
                        moveGoalX = cover.X;
                        SetPhase(CastPhase.Back);
                    }
                    else NextRepeat();
                    break;

                case CastPhase.Back:
                    if (SkillMove(moveGoalX, SkillSpeed())) NextRepeat();
                    break;

                case CastPhase.Rest:
                    if (t >= Casting.restTime) EndSkill(true);
                    break;
            }
        }

        void EndActive() => SetPhase(CastPhase.Lag);

        void NextRepeat()
        {
            RepeatLeft--;
            if (RepeatLeft > 0) BeginRepeat();
            else if (Casting.restTime > 0f) SetPhase(CastPhase.Rest);
            else EndSkill(true);
        }

        /// <summary>스킬 종료. cooldown = true 면 쿨다운 시작</summary>
        void EndSkill(bool cooldown)
        {
            if (Casting != null && cooldown) cooldownUntil[Casting.index] = localTime + Mathf.Max(0f, Casting.cooldown);
            Casting = null;
            Vfx.Stop(tellVfx);
            Vfx.Stop(trailVfx);
        }

        float SkillSpeed() => Casting != null && Casting.moveSpeed > 0f ? Casting.moveSpeed : Data.moveSpeed;

        /// <summary>스킬 이동 (바라보는 방향은 그대로). 도착했거나 막혔으면 true</summary>
        bool SkillMove(float goalX, float speed)
        {
            float dx = goalX - Feet.x;
            if (Mathf.Abs(dx) <= 0.05f || speed <= 0f) return true;
            int dir = dx > 0f ? 1 : -1;
            if (!CanStep(dir, mode == MonsterAiMode.Combat)) return true;
            moveX = dir * Mathf.Min(speed, Mathf.Abs(dx) / Time.fixedDeltaTime);
            return false;
        }

        void TickDash(float dt)
        {
            if (dashDone) return;
            float step = Mathf.Min(Casting.moveSpeed * dt, dashLeft);
            float gap = Casting.moveType == SkillMoveType.Dash
                ? (TargetFeet.x - Feet.x) * dashDir - (Width * 0.5f + 0.6f)    // 플레이어 앞에서 멈춤
                : float.MaxValue;                                              // 지나쳐 끝까지
            bool leashStop = mode == MonsterAiMode.Combat && IsOutward(dashDir) && Mathf.Abs(Feet.x - SpawnPosition.x) >= Cfg.leashMaxDistance;
            if (step <= 0.0001f || gap <= 0f || leashStop || WallAhead(dashDir, step) || LedgeAhead(dashDir))
            {
                dashDone = true;
                Vfx.Stop(trailVfx);
                if (!IsFlying) Vfx.PlayAtGround("Enemy_Charge_Stop", Feet + new Vector2(dashDir * Width * 0.5f, 0f), dashDir);
                return;
            }
            step = Mathf.Min(step, gap);
            dashLeft -= step;
            moveX = dashDir * step / dt;
        }

        void TickDive(float dt)
        {
            if (diveLanded) return;
            Vector2 p = Feet;
            Vector2 to = diveTo - p;
            float step = Mathf.Max(0.1f, Casting.moveSpeed) * dt;
            float gy = p.y;
            bool groundHit = to.y < 0f && FindGround(p, step + 0.05f, out gy);
            if (to.magnitude <= step || groundHit)
            {
                Vector2 land = groundHit ? new Vector2(p.x, gy) : diveTo;
                ForceStep(land - p);
                diveLanded = true;
                Vfx.Stop(trailVfx);
                Vfx.PlayAtGround("Enemy_Dive_Impact", land, Facing);
                return;
            }
            Vector2 move = to.normalized * step;
            if (move.x != 0f && WallAhead(move.x > 0f ? 1 : -1, Mathf.Abs(move.x))) move.x = 0f;
            ForceStep(move);
        }

        void PlayTrail()
        {
            if (string.IsNullOrEmpty(Casting.vfx)) return;
            SkillTable.Row row = Casting;
            float start = repeatStart;
            trailVfx = Vfx.PlayFollow(Casting.vfx, transform, new Vector2(0f, Height * 0.5f), Facing,
                () => this != null && Casting == row && repeatStart == start && Phase == CastPhase.Active);
        }

        void FireProjectile()
        {
            SkillTable table = SkillTable.Instance;
            SkillTable.Projectile proj = table != null ? table.GetProjectile(Casting.projectileId) : null;
            if (proj == null) return;
            Vector2 origin = Feet + new Vector2(proj.spawnOffset.x * Facing, proj.spawnOffset.y);
            Vector2 dir = new Vector2(Facing, 0f);
            if (proj.aim == ProjectileAim.Target && target != null)
            {
                Vector2 d = TargetCenter - origin;
                if (d.sqrMagnitude > 0.01f) dir = d.normalized;
            }
            EnemyProjectile.Spawn(proj, Casting, origin, dir, this);
            if (!string.IsNullOrEmpty(Casting.vfx)) Vfx.Play(new VfxSpec { name = Casting.vfx, position = origin, facing = dir.x >= 0f ? 1 : -1, duration = 0.3f });
        }

        /// <summary>판정 가운데. side = 판정이 향하는 쪽 (BOTH 는 Facing 과 -Facing 두 번)</summary>
        Vector2 HitboxCenter(int side)
        {
            if (Casting == null) return Center;
            Vector2 origin = Casting.hitOrigin == SkillHitOrigin.Target ? castTarget : Feet;
            return origin + new Vector2(Casting.offset.x * side, Casting.offset.y);
        }

        int HitboxSides => Casting != null && Casting.hitOrigin == SkillHitOrigin.Both ? 2 : 1;

        void PlayHitVfx()
        {
            if (string.IsNullOrEmpty(Casting.vfx)) return;
            for (int s = 0; s < HitboxSides; s++)
            {
                int side = s == 0 ? Facing : -Facing;
                PlayVfxIn(Casting.vfx, HitboxCenter(side), Casting.size, side, Casting.offset.y, Mathf.Max(0.3f, Casting.activeTime));
            }
        }

        /// <summary>판정 박스에 맞춰 이펙트. 세로로 긴 박스(위 · 아래 공격)는 이펙트를 세우고, 땅 이펙트는 박스 바닥에.
        /// 반복 이펙트(장판 · 연타 등)는 duration 초 뒤 사라짐 — 안 주면 Vfx.Stop 할 때까지 남는다</summary>
        static void PlayVfxIn(string name, Vector2 center, Vector2 size, int side, float offsetY, float duration)
        {
            if (size.y > size.x * 2f)
                Vfx.Play(new VfxSpec { name = name, position = center, size = new Vector2(size.y, size.x), facing = 1, angle = offsetY < 0f ? -90f : 90f, duration = duration });
            else if (VfxLibrary.IsGround(name))
                Vfx.Play(new VfxSpec { name = name, position = new Vector2(center.x, center.y - size.y * 0.5f), size = size, facing = side, ground = true, duration = duration });
            else
                Vfx.Play(new VfxSpec { name = name, position = center, size = size, facing = side, duration = duration });
        }

        /// <summary>박스 안의 플레이어 (없으면 null)</summary>
        PlayerController PlayerIn(Vector2 center, Vector2 size, out Collider2D hitCollider)
        {
            hitCollider = null;
            if (size.x <= 0f || size.y <= 0f) return null;
            var filter = new ContactFilter2D();
            filter.NoFilter();
            filter.useTriggers = false;
            int n = Physics2D.OverlapBox(center, size, 0f, filter, overlaps);
            for (int i = 0; i < n; i++)
            {
                Collider2D c = overlaps[i];
                if (c == null) continue;
                PlayerController pc = c.GetComponentInParent<PlayerController>();
                if (pc == null) continue;
                hitCollider = c;
                return pc;
            }
            return null;
        }

        PlayerController PlayerIn(Vector2 center, Vector2 size) => PlayerIn(center, size, out _);

        /// <summary>판정 검사. 흘려베기 당해서 스킬이 끊겼으면 true</summary>
        bool ProcessHitbox()
        {
            if (Casting.size.x <= 0f || Casting.size.y <= 0f) return false;
            if (playerHitThisActive && (Casting.hitInterval <= 0f || localTime < nextRehit)) return false;
            for (int s = 0; s < HitboxSides; s++)
            {
                Vector2 center = HitboxCenter(s == 0 ? Facing : -Facing);
                PlayerController pc = PlayerIn(center, Casting.size, out Collider2D col);
                if (pc == null) continue;
                PlayerHurt hurt = PlayerHurt.Of(pc);
                if (hurt == null) continue;

                float fromX = Casting.hitOrigin == SkillHitOrigin.Target ? center.x : Feet.x;
                int dir = pc.transform.position.x >= fromX ? 1 : -1;
                EnemyHit hit = EnemyHit.From(Casting, dir, col.ClosestPoint(center), false, gameObject);
                playerHitThisActive = true;
                nextRehit = localTime + Casting.hitInterval;
                EnemyHitResult result = hurt.TakeEnemyHit(hit);
                if (result == EnemyHitResult.Parried || result == EnemyHitResult.Reflected)
                {
                    OnParried();
                    return true;
                }
                if (result == EnemyHitResult.Hit) PlayerHits++;
                return false;
            }
            return false;
        }

        /// <summary>흘려베기 당함: 스킬이 끊기고 잠깐 멈춤</summary>
        internal void OnParried()
        {
            TimesParried++;
            EndSkill(true);
            parriedUntil = localTime + Mathf.Max(0f, parriedStunTime);
        }

        /// <summary>투사체가 플레이어를 맞혔을 때 (기록용)</summary>
        internal void CountPlayerHit() => PlayerHits++;

        /// <summary>쿨다운 남은 시간 (표시용)</summary>
        public float CooldownLeft(string skillIndex) =>
            cooldownUntil.TryGetValue(skillIndex, out float until) ? Mathf.Max(0f, until - localTime) : 0f;
    }
}
