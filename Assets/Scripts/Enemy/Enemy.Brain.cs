using UnityEngine;

namespace Exiled
{
    /// <summary>몬스터 상태 (Combat 모드). SkillLoop 는 Combat 으로만 표시</summary>
    public enum EnemyState { Idle, Combat, Search, Alert, Return }

    /// <summary>
    /// 몬스터 시야 · 상태 머신 (몬스터-감지-어그로-기획). 수치는 GameConfig (GameConfigStats.Instance).
    ///   시야: 바라보는 쪽 Aggro_SightFront · 등 뒤 Aggro_SightBack 안 + 눈 → 플레이어 머리 · 몸통 · 발 세 줄 중 하나라도 지형에 안 막힘.
    ///         Aggro_SightInterval 마다 검사. 전투 중에는 거리 Aggro_LoseDistance 안이면 앞뒤 상관없이 봄
    ///   대기   — 스폰 자리. 보이거나 맞으면 → 전투 (엄폐물이 있으면 그 뒤를 지킴)
    ///   전투   — 따라가서 사용 거리 안이면 스킬. 플레이어와 LoseDistance 이상 → 복귀 / 안 보임 → 수색 /
    ///            스폰에서 LeashMaxDistance · 벽 · 낭떠러지에 막힘, 또는 플레이어가 바로 위 · 아래 다른 층(3m 넘게) → 경계.
    ///            스폰에서 LeashSlowDistance 부터는 LeashSlowSpeedRate 배로 천천히
    ///   수색   — 마지막으로 본 위치(이동 한계 밖이면 한계 지점)까지 가서 SearchTime 동안 대기. 보이면 → 전투, 끝나면 → 복귀
    ///   경계   — 제자리에서 플레이어를 바라봄. 사거리 안이면 스킬, 다시 다가갈 수 있으면 → 전투, AlertTime 지나거나 LoseDistance 이상 → 복귀
    ///   복귀   — 스폰으로 ReturnSpeedRate 배로 천천히. 보이면 즉시 → 전투. 체력 회복 · 무적 없음
    /// 맞으면 등 뒤에서 맞아도 즉시 전투. 무너진 동안(IsBroken)은 아무것도 하지 않음.
    /// 비행형: 위아래 거리 제한 없이 가로 사용 거리만 보고, 위 · 아래 층 경계 규칙도 없음.
    /// </summary>
    public partial class Enemy
    {
        public EnemyState State { get; private set; }
        /// <summary>마지막으로 본 플레이어 발 위치</summary>
        public Vector2 LastSeen { get; private set; }
        public bool CanSeePlayer { get; private set; }
        /// <summary>디버그 표시용: 마지막 시야 검사의 세 줄 (통과 여부)</summary>
        internal readonly bool[] sightRayClear = new bool[3];
        internal readonly Vector2[] sightRayEnd = new Vector2[3];
        internal Vector2 SightEye => Feet + new Vector2(0f, Data != null ? Data.eyeHeight : 1.3f);

        PlayerController target;
        float stateStart;
        float sightTimer;
        bool searchArrived;
        float searchArriveTime;

        static GameConfigStats Cfg => GameConfigStats.Instance;

        void SetupBrain()
        {
            CacheMoveset();
            State = EnemyState.Idle;
            stateStart = localTime;
            sightTimer = 0f;
            CanSeePlayer = false;
        }

        /// <summary>모드 바꾸기 (소환 패널). 쓰던 스킬 · 쿨다운을 지우고 대기부터 다시</summary>
        public void SetMode(MonsterAiMode newMode, string skill)
        {
            EndSkill(false);
            mode = newMode;
            loopSkill = skill ?? "";
            cooldownUntil.Clear();
            parriedUntil = -10f;
            SetupBrain();
        }

        void Enter(EnemyState s)
        {
            if (State == s) return;
            State = s;
            stateStart = localTime;
            searchArrived = false;
        }

        /// <summary>지금 상태에 들어온 뒤 지난 몬스터 시간</summary>
        public float StateElapsed => localTime - stateStart;
        /// <summary>수색 · 경계 남은 시간 (그 밖에는 0)</summary>
        public float StateTimeLeft
        {
            get
            {
                if (State == EnemyState.Search) return searchArrived ? Mathf.Max(0f, Cfg.searchTime - (localTime - searchArriveTime)) : Cfg.searchTime;
                if (State == EnemyState.Alert) return Mathf.Max(0f, Cfg.alertTime - StateElapsed);
                return 0f;
            }
        }

        Vector2 TargetFeet => target != null ? (Vector2)target.transform.position : Feet;
        Vector2 TargetCenter => TargetFeet + new Vector2(0f, target != null ? target.BodyHeight * 0.5f : 0.75f);

        void TickBrain(float dt)
        {
            if (mode == MonsterAiMode.Dummy) return;
            if (target == null) target = PlayerController.Main != null ? PlayerController.Main : FindAnyObjectByType<PlayerController>();
            if (target == null) return;

            sightTimer -= dt;
            if (sightTimer <= 0f)
            {
                sightTimer = Mathf.Max(0.02f, Cfg.sightInterval);
                CanSeePlayer = CheckSight();
                if (CanSeePlayer) LastSeen = TargetFeet;
            }

            if (IsBroken) return;
            if (IsCasting)
            {
                TickSkill(dt);
                return;
            }
            if (localTime < parriedUntil) return;

            if (mode == MonsterAiMode.SkillLoop) TickLoop();
            else TickCombat();
        }

        // ───────────────────────── 시야 ─────────────────────────

        bool CheckSight()
        {
            Vector2 eye = SightEye;
            Vector2 tc = TargetCenter;
            float dist = Vector2.Distance(eye, tc);
            float range;
            if (mode == MonsterAiMode.SkillLoop || State == EnemyState.Combat || State == EnemyState.Alert)
                range = Cfg.loseDistance;
            else
            {
                float dx = tc.x - eye.x;
                bool front = Mathf.Abs(dx) < 0.01f || (dx > 0f ? 1 : -1) == Facing;
                range = front ? Cfg.sightFront : Cfg.sightBack;
            }
            float h = target.BodyHeight;
            Vector2 feet = TargetFeet;
            sightRayEnd[0] = feet + new Vector2(0f, h * 0.9f);
            sightRayEnd[1] = feet + new Vector2(0f, h * 0.5f);
            sightRayEnd[2] = feet + new Vector2(0f, 0.15f);
            bool any = false;
            for (int i = 0; i < 3; i++)
            {
                sightRayClear[i] = dist <= range && LineClear(eye, sightRayEnd[i]);
                any |= sightRayClear[i];
            }
            return any;
        }

        /// <summary>두 점 사이에 지형이 없는가</summary>
        bool LineClear(Vector2 a, Vector2 b)
        {
            int n = Physics2D.Linecast(a, b, solidFilter, rayHits);
            for (int i = 0; i < n; i++)
                if (IsSolid(rayHits[i].collider)) return false;
            return true;
        }

        // ───────────────────────── 전투 (어그로) ─────────────────────────

        void TickCombat()
        {
            Vector2 tf = TargetFeet;
            float dx = tf.x - Feet.x;
            float dist = Vector2.Distance(TargetCenter, Center);
            GameConfigStats cfg = Cfg;

            switch (State)
            {
                case EnemyState.Idle:
                    if (CanSeePlayer) Enter(EnemyState.Combat);
                    break;

                case EnemyState.Combat:
                    if (dist > cfg.loseDistance) { Enter(EnemyState.Return); break; }
                    if (!CanSeePlayer) { Enter(EnemyState.Search); break; }
                    FaceTo(dx);
                    if (TryStartSkill(dist, Mathf.Abs(dx), tf.y - Feet.y)) break;
                    if (HasCover) { HoldCover(dx); break; }
                    // 바로 위 · 아래 발판에 있어 갈 수 없음 (점프 없음) → 경계
                    if (!IsFlying && Mathf.Abs(tf.y - Feet.y) > 3f && Mathf.Abs(dx) <= ApproachRange()) { Enter(EnemyState.Alert); break; }
                    if (!Chase(tf.x, Data.moveSpeed, ApproachRange(), true)) Enter(EnemyState.Alert);
                    break;

                case EnemyState.Search:
                    if (CanSeePlayer) { Enter(EnemyState.Combat); break; }
                    if (!searchArrived)
                    {
                        float goal = ClampToLeash(LastSeen.x);
                        if (Mathf.Abs(goal - Feet.x) <= 0.2f || !Chase(goal, Data.moveSpeed, 0.2f, true))
                        {
                            searchArrived = true;
                            searchArriveTime = localTime;
                        }
                    }
                    else if (localTime - searchArriveTime >= cfg.searchTime) Enter(EnemyState.Return);
                    break;

                case EnemyState.Alert:
                    FaceTo(dx);
                    if (dist > cfg.loseDistance) { Enter(EnemyState.Return); break; }
                    if (CanSeePlayer && TryStartSkill(dist, Mathf.Abs(dx), tf.y - Feet.y)) break;
                    if (CanSeePlayer && Mathf.Abs(dx) > ApproachRange() && CanStep(dx > 0f ? 1 : -1, true)) { Enter(EnemyState.Combat); break; }
                    if (StateElapsed >= cfg.alertTime) Enter(EnemyState.Return);
                    break;

                case EnemyState.Return:
                    if (CanSeePlayer) { Enter(EnemyState.Combat); break; }
                    float sx = SpawnPosition.x;
                    if (Mathf.Abs(sx - Feet.x) <= 0.1f || !Chase(sx, Data.moveSpeed * cfg.returnSpeedRate, 0.1f, false))
                    {
                        SetFacing(initialFacing);
                        Enter(EnemyState.Idle);
                    }
                    break;
            }
        }

        // ───────────────────────── 스킬 반복 ─────────────────────────

        void TickLoop()
        {
            Enter(EnemyState.Combat);
            Vector2 tf = TargetFeet;
            float dx = tf.x - Feet.x;
            FaceTo(dx);
            if (TryStartSkill(Vector2.Distance(TargetCenter, Center), Mathf.Abs(dx), tf.y - Feet.y)) return;
            if (HasCover) { HoldCover(dx); return; }
            Chase(tf.x, Data.moveSpeed, ApproachRange(), false);
        }

        // ───────────────────────── 이동 ─────────────────────────

        /// <summary>goalX 쪽으로 걷는다. stopDist 안이면 멈춤. 벽 · 낭떠러지 · (useLeash 면) 이동 한계에 막히면 false</summary>
        bool Chase(float goalX, float speed, float stopDist, bool useLeash)
        {
            float dx = goalX - Feet.x;
            if (Mathf.Abs(dx) <= stopDist) return true;
            int dir = dx > 0f ? 1 : -1;
            if (!CanStep(dir, useLeash)) return false;
            if (useLeash && IsOutward(dir) && Mathf.Abs(Feet.x - SpawnPosition.x) >= Cfg.leashSlowDistance)
                speed *= Cfg.leashSlowSpeedRate;
            SetFacing(dir);
            moveX = dir * Mathf.Min(speed, Mathf.Abs(dx) / Time.fixedDeltaTime);
            return true;
        }

        bool CanStep(int dir, bool useLeash)
        {
            if (WallAhead(dir, 0.1f) || LedgeAhead(dir)) return false;
            if (useLeash && IsOutward(dir) && Mathf.Abs(Feet.x - SpawnPosition.x) >= Cfg.leashMaxDistance) return false;
            return true;
        }

        bool IsOutward(int dir) => (Feet.x - SpawnPosition.x) * dir >= 0f;

        float ClampToLeash(float x) => Mathf.Clamp(x, SpawnPosition.x - Cfg.leashMaxDistance, SpawnPosition.x + Cfg.leashMaxDistance);

        void FaceTo(float dx)
        {
            if (Mathf.Abs(dx) > 0.05f) SetFacing(dx > 0f ? 1 : -1);
        }

        /// <summary>엄폐물 뒤로 돌아가 플레이어를 바라봄</summary>
        void HoldCover(float dxToPlayer)
        {
            Chase(cover.X, Data.moveSpeed, 0.05f, false);
            if (moveX == 0f) FaceTo(dxToPlayer);
        }

        /// <summary>맞았을 때: 등 뒤에서 맞아도 전투 (Combat 모드)</summary>
        void OnDamaged()
        {
            if (mode != MonsterAiMode.Combat || target == null) return;
            if (State != EnemyState.Combat && State != EnemyState.Alert)
            {
                LastSeen = TargetFeet;
                Enter(EnemyState.Combat);
            }
        }
    }
}
