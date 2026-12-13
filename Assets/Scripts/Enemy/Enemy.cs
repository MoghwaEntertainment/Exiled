using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 몬스터 (기능 테스트용 도형 몬스터부터). 수치는 테이블:
    ///   종류 · 몸 · 이동 · 비행 높이 · 스태거 / 출혈 기준 · 갑옷 = MONSTER 테이블 (MonsterTable), 공격 = SKILL 테이블 MONSTER_ATK 행 (SkillTable),
    ///   감지 · 어그로 거리 · 시간 = GameConfig (Aggro_*), 무너짐 시간 = GameConfig Stagger_BreakTime
    /// 모드 (MonsterAiMode):
    ///   Dummy     — 제자리에서 맞기만 한다. 피해 · 스태거 · 출혈 · 초당 피해를 머리 위에 표시 (플레이어 스킬 시험)
    ///   Combat    — 어그로 규칙: 대기 → 감지 → 전투 → 수색 / 경계 → 복귀 (Enemy.Brain.cs)
    ///   SkillLoop — 감지 · 이동 한계 없이 바로 추적하며 지정한 스킬만 쿨다운마다 반복 (공격 형태 하나 집중 시험)
    /// 몸:
    ///   지상형 — 직접 땅을 찾아 걷는다 (Kinematic, 중력 30). 낭떠러지 · 벽에서 멈춤
    ///   비행형 — 중력 없이 땅에서 Hover_Height 높이를 유지. 스킬 휴식(Rest_Time) 동안은 낮게(1.3m) 내려오고, 무너지면 추락
    /// 맞을 때 (TakeHit):
    ///   엄폐 중(엄폐물 뒤) · 방어 중 앞쪽 = 막음 (Blocked, 방어는 스태거만 쌓임) / 갑옷 = 타격마다 Armor 만큼 피해 감산
    ///   스태거가 Stagger_Endurance 에 닿으면 무너짐: Stagger_BreakTime 동안 행동 불가, 쓰던 스킬 취소, 갑옷 파괴
    ///   히트스톱은 맞은 몬스터만 멈춘다 (몬스터 시간 LocalTime 이 멈춤 → 예고 · 쿨다운도 같이 멈춤)
    /// 파일: Enemy.cs (몸 · 이동 · 피격), Enemy.Brain.cs (시야 · 상태), Enemy.Skills.cs (스킬 실행), Enemy.Debug.cs (기록 · 표시),
    ///       EnemyProjectile.cs (투사체), EnemyCover.cs (엄폐물)
    /// 몸 판정은 트리거라 플레이어와 밀치지 않고 플레이어가 밟지도 않는다.
    /// 소환: MonsterTestPanel (F10) 또는 Enemy.Spawn.
    /// </summary>
    [DisallowMultipleComponent]
    public partial class Enemy : MonoBehaviour, IHittable
    {
        /// <summary>살아 있는 몬스터 전부</summary>
        public static readonly List<Enemy> All = new List<Enemy>();

        const float Gravity = 30f;
        const float MaxFallSpeed = 20f;
        const float GroundSnap = 0.12f;
        /// <summary>비행형이 휴식할 때 내려오는 높이 (m) — 임시값</summary>
        const float RestAltitude = 1.3f;

        [Tooltip("MONSTER 테이블 Index")]
        public string monsterIndex = "TEST_MONSTER";
        public MonsterAiMode mode = MonsterAiMode.Combat;
        [Tooltip("SkillLoop 모드에서 반복할 SKILL Index. 비우면 무브셋 전부")]
        public string loopSkill = "";
        [Tooltip("흘려베기 당했을 때 멈추는 시간 (초) — 임시값, 기획 미정")]
        public float parriedStunTime = 0.5f;

        public MonsterTable.Row Data { get; private set; }
        public Vector2 SpawnPosition { get; private set; }
        public int Facing { get; private set; } = -1;
        public Vector2 Feet => body != null ? body.position : (Vector2)transform.position;
        public Vector2 Center => Feet + new Vector2(0f, Height * 0.5f);
        public float Width => Data != null ? Data.size.x : 1f;
        public float Height => Data != null ? Data.size.y : 1.5f;
        public bool IsFlying => Data != null && Data.bodyType == MonsterBodyType.Flying;
        /// <summary>히트스톱으로 멈춘 중</summary>
        public bool IsFrozen => Time.time < frozenUntil;
        /// <summary>몬스터 시간 (히트스톱 동안 멈춤). 예고 · 쿨다운 · 수색 · 경계 시간은 모두 이 시간 기준</summary>
        public float LocalTime => localTime;
        /// <summary>스태거로 무너진 중 (행동 불가)</summary>
        public bool IsBroken => localTime < brokenUntil;
        public float BrokenLeft => Mathf.Max(0f, brokenUntil - localTime);
        /// <summary>갑옷이 남아 있는가 (MONSTER Armor &gt; 0 이고 아직 무너지지 않음)</summary>
        public bool ArmorIntact { get; private set; }
        /// <summary>엄폐물 뒤에 숨어 있음 (공격이 막힘)</summary>
        public bool Hidden => cover != null && !cover.Broken && Mathf.Abs(Feet.x - cover.X) < Mathf.Max(0.3f, Width * 0.5f);
        public bool HasCover => cover != null && !cover.Broken;

        Rigidbody2D body;
        BoxCollider2D box;
        SpriteRenderer shape;
        SpriteRenderer armorFrame;
        Transform facingMark;
        Color baseColor = new Color(0.62f, 0.64f, 0.7f);
        float flashUntil = -10f;
        float frozenUntil = -10f;
        float brokenUntil = -10f;
        float localTime;
        float vy;
        bool grounded;
        float moveX;
        Vector2 forcedStep;
        bool hasForcedStep;
        int initialFacing = -1;
        EnemyCover cover;
        ContactFilter2D solidFilter;
        readonly RaycastHit2D[] rayHits = new RaycastHit2D[8];

        static Sprite whiteSprite;

        /// <summary>흰색 1m 정사각형 스프라이트 (도형 몬스터 · 투사체 · 엄폐물)</summary>
        internal static Sprite WhiteSprite
        {
            get
            {
                if (whiteSprite == null)
                    whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
                return whiteSprite;
            }
        }

        // ───────────────────────── 소환 ─────────────────────────

        /// <summary>테이블 행으로 도형 몬스터를 만든다. feet = 발 위치(비행형은 그 아래 땅 기준으로 떠오름), facing = 처음 바라보는 방향</summary>
        public static Enemy Spawn(MonsterTable.Row data, MonsterAiMode mode, string loopSkill, Vector2 feet, int facing)
        {
            if (data == null) return null;
            var go = new GameObject("Monster_" + data.index);
            go.transform.position = feet;
            var enemy = go.AddComponent<Enemy>();
            enemy.monsterIndex = data.index;
            enemy.mode = mode;
            enemy.loopSkill = loopSkill ?? "";
            enemy.Setup(data, facing);
            return enemy;
        }

        /// <summary>씬에 직접 놓은 경우: monsterIndex 로 테이블을 찾아 준비</summary>
        void Start()
        {
            if (Data != null) return;
            MonsterTable table = MonsterTable.Instance;
            MonsterTable.Row data = table != null ? table.Get(monsterIndex) : null;
            if (data == null)
            {
                Debug.LogWarning($"[Exiled] 몬스터 '{monsterIndex}' 가 MONSTER 테이블에 없습니다 (Exiled > 테이블 → 게임 반영 (MONSTER)).", this);
                enabled = false;
                return;
            }
            Setup(data, initialFacing);
        }

        void Setup(MonsterTable.Row data, int facing)
        {
            Data = data;
            solidFilter = new ContactFilter2D();
            solidFilter.useTriggers = false;
            solidFilter.SetLayerMask(Physics2D.AllLayers);

            if (IsFlying && FindGround(transform.position, 40f, out float gy))
                transform.position = new Vector3(transform.position.x, gy + data.hoverHeight, transform.position.z);

            body = GetComponent<Rigidbody2D>();
            if (body == null) body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.freezeRotation = true;
            body.position = transform.position;

            box = GetComponent<BoxCollider2D>();
            if (box == null) box = gameObject.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = data.size;
            box.offset = new Vector2(0f, data.size.y * 0.5f);

            if (shape == null)
            {
                shape = NewSprite("Shape", 8);
                armorFrame = NewSprite("Armor", 7);
                armorFrame.color = new Color(0.35f, 0.37f, 0.42f);
                facingMark = NewSprite("Facing", 9).transform;
            }
            shape.transform.localPosition = new Vector3(0f, data.size.y * 0.5f, 0f);
            shape.transform.localScale = new Vector3(data.size.x, data.size.y, 1f);
            armorFrame.transform.localPosition = shape.transform.localPosition;
            armorFrame.transform.localScale = new Vector3(data.size.x + 0.24f, data.size.y + 0.24f, 1f);
            facingMark.localScale = new Vector3(0.22f, 0.22f, 1f);

            ArmorIntact = data.armor > 0f;
            armorFrame.enabled = ArmorIntact;
            brokenUntil = -10f;
            SpawnPosition = transform.position;
            initialFacing = facing >= 0 ? 1 : -1;
            SetFacing(initialFacing);
            localTime = 0f;
            SetupBrain();
        }

        SpriteRenderer NewSprite(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = WhiteSprite;
            sr.sortingOrder = order;
            return sr;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); EndSkill(false); }

        void OnDestroy()
        {
            if (cover != null) Destroy(cover.gameObject);
        }

        // ───────────────────────── 물리 ─────────────────────────

        void FixedUpdate()
        {
            if (Data == null || body == null) return;
            if (IsFrozen)
            {
                body.linearVelocity = Vector2.zero;
                return;
            }
            float dt = Time.fixedDeltaTime;
            localTime += dt;
            moveX = 0f;
            hasForcedStep = false;
            TickBrain(dt);
            ApplyMotion(dt);
        }

        /// <summary>급강하처럼 스킬이 몸을 직접 옮길 때 (이번 물리 틱만)</summary>
        void ForceStep(Vector2 step)
        {
            forcedStep = step;
            hasForcedStep = true;
        }

        /// <summary>비행형이지만 지금은 땅에 붙어 있어야 함 (무너짐 · 급강하 착지 경직)</summary>
        bool OnGroundNow => !IsFlying || IsBroken || (Casting != null && Casting.moveType == SkillMoveType.Dive && Phase != CastPhase.Windup);

        void ApplyMotion(float dt)
        {
            Vector2 p = body.position;
            if (hasForcedStep)
            {
                p += forcedStep;
                vy = 0f;
                grounded = false;
                body.MovePosition(p);
                return;
            }

            float dx = moveX * dt;
            if (dx != 0f && WallAhead(dx > 0f ? 1 : -1, Mathf.Abs(dx))) dx = 0f;
            p.x += dx;

            if (!OnGroundNow)
            {
                // 비행: 땅에서 Hover_Height (휴식 중에는 낮게)
                grounded = false;
                vy = 0f;
                float altitude = Casting != null && Phase == CastPhase.Rest ? RestAltitude : Data.hoverHeight;
                if (FindGround(p, 40f, out float gy))
                    p.y = Mathf.MoveTowards(p.y, gy + altitude, Mathf.Max(6f, Data.moveSpeed * 1.5f) * dt);
                body.MovePosition(p);
                return;
            }

            float fall = Mathf.Max(0f, -vy * dt);
            if (FindGround(p, GroundSnap + fall, out float groundY) && (grounded || vy <= 0f))
            {
                p.y = groundY;
                vy = 0f;
                grounded = true;
            }
            else
            {
                grounded = false;
                vy = Mathf.Max(vy - Gravity * dt, -MaxFallSpeed);
                p.y += vy * dt;
            }
            body.MovePosition(p);
        }

        /// <summary>발 아래 below m 안에 땅이 있으면 그 높이</summary>
        bool FindGround(Vector2 feet, float below, out float groundY)
        {
            groundY = feet.y;
            const float above = 0.5f;
            int n = Physics2D.Raycast(feet + new Vector2(0f, above), Vector2.down, solidFilter, rayHits, above + below);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (!IsSolid(rayHits[i].collider) || rayHits[i].normal.y < 0.5f) continue;
                if (rayHits[i].distance < best) { best = rayHits[i].distance; groundY = rayHits[i].point.y; }
            }
            return best < float.MaxValue;
        }

        /// <summary>그 점 아래 땅 위의 점 (없으면 그대로)</summary>
        Vector2 GroundUnder(Vector2 point) => FindGround(point, 30f, out float gy) ? new Vector2(point.x, gy) : point;

        /// <summary>몸 앞 dist m 안에 벽이 있는가 (무릎 · 머리 높이 두 줄)</summary>
        internal bool WallAhead(int dir, float dist)
        {
            Vector2 p = Feet;
            float half = Width * 0.5f;
            for (int k = 0; k < 2; k++)
            {
                float y = k == 0 ? Mathf.Min(0.35f, Height * 0.4f) : Mathf.Max(0.4f, Height - 0.2f);
                Vector2 origin = new Vector2(p.x + dir * (half - 0.02f), p.y + y);
                int n = Physics2D.Raycast(origin, new Vector2(dir, 0f), solidFilter, rayHits, dist + 0.04f);
                for (int i = 0; i < n; i++)
                    if (IsSolid(rayHits[i].collider) && Mathf.Abs(rayHits[i].normal.x) > 0.5f) return true;
            }
            return false;
        }

        /// <summary>몸 바로 앞에 디딜 땅이 없는가 (낭떠러지). 비행 중이면 false</summary>
        internal bool LedgeAhead(int dir)
        {
            if (!grounded) return false;
            Vector2 p = Feet;
            Vector2 origin = new Vector2(p.x + dir * (Width * 0.5f + 0.15f), p.y + 0.3f);
            int n = Physics2D.Raycast(origin, Vector2.down, solidFilter, rayHits, 1.3f);
            for (int i = 0; i < n; i++)
                if (IsSolid(rayHits[i].collider) && rayHits[i].normal.y > 0.5f) return false;
            return true;
        }

        /// <summary>지형으로 보는 콜라이더 (트리거 · 플레이어 · 몬스터 제외)</summary>
        internal static bool IsSolid(Collider2D c)
        {
            if (c == null || c.isTrigger) return false;
            if (c.GetComponentInParent<PlayerController>() != null) return false;
            if (c.GetComponentInParent<Enemy>() != null) return false;
            return true;
        }

        internal void SetFacing(int dir)
        {
            if (dir == 0) return;
            Facing = dir > 0 ? 1 : -1;
            if (facingMark != null)
                facingMark.localPosition = new Vector3(Facing * Width * 0.3f, Height * 0.8f, 0f);
        }

        // ───────────────────────── 피격 ─────────────────────────

        public HitResult TakeHit(in HitInfo hit)
        {
            if (Data == null) return HitResult.None;
            if (Hidden)
            {
                Vfx.Play("Enemy_Guard", hit.point, FromFront(hit) ? Facing : -Facing);
                return HitResult.Blocked;
            }

            float stagger = hit.stagger;
            if (hit.Has(HitFlags.Launch) && IsFlying && hit.bonus > 0f) stagger *= hit.bonus;
            int breaks = StaggerBreaks;

            if (Guarding && FromFront(hit))
            {
                // 방어: 피해 없이 스태거만 쌓이고, 막는 순간 반격
                guardTriggered = true;
                Vfx.Play("Enemy_Guard", hit.point, Facing);
                RecordHit(hit, 0f, stagger, true, 0f);
                if (StaggerBreaks > breaks) StaggerBreak();
                return HitResult.Blocked;
            }

            float damage = hit.damage;
            if (hit.Has(HitFlags.BreakBonus) && IsBroken && hit.bonus > 0f) damage *= hit.bonus;
            float armorCut = 0f;
            if (ArmorIntact && Data.armor > 0f)
            {
                armorCut = Mathf.Min(damage, Data.armor);
                damage -= armorCut;
                Vfx.Play("Enemy_Armor_Hit", hit.point, Facing);
            }
            RecordHit(hit, damage, stagger, false, armorCut);
            if (StaggerBreaks > breaks) StaggerBreak();

            if (hit.hitStop > 0f) frozenUntil = Mathf.Max(frozenUntil, Time.time + hit.hitStop);
            flashUntil = Time.time + 0.08f;
            OnDamaged();

            HitResult result = HitResult.Damaged;
            if (hit.Has(HitFlags.DownSlash)) result |= HitResult.Pogo;
            return result;
        }

        /// <summary>공격이 바라보는 쪽에서 왔는가 (공격한 쪽 위치 기준)</summary>
        bool FromFront(in HitInfo hit)
        {
            float x = hit.source != null ? hit.source.transform.position.x : hit.point.x;
            return (x - Feet.x) * Facing >= 0f;
        }

        /// <summary>무너짐: 행동 불가 · 스킬 취소 · 갑옷 파괴 (비행형은 추락)</summary>
        void StaggerBreak()
        {
            brokenUntil = localTime + Mathf.Max(0f, GameConfigStats.Instance.staggerBreakTime);
            if (ArmorIntact)
            {
                ArmorIntact = false;
                if (armorFrame != null) armorFrame.enabled = false;
            }
            EndSkill(true);
            Vfx.Play("Enemy_Armor_Hit", Center, Facing);
        }

        void Update()
        {
            if (shape == null) return;
            Color c = StateColor();
            if (Time.time < flashUntil) c = Color.white;
            shape.color = c;
        }
    }
}
