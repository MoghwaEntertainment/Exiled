using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 몬스터 투사체 — SKILL 행(피해 · 흘려베기 · 넉백)과 PROJECTILE 행(속도 · 판정 · 수명 · 중력 · 이펙트 · 되받아치기)으로 움직인다.
    ///   날아가다 플레이어에 닿으면 PlayerHurt.TakeEnemyHit:
    ///     흘려베기 성공 — Parry_Type REFLECT 면 반사(되돌아감), 아니면 사라짐 / 맞음 — 사라짐 / 무적이라 무시 — 지나감
    ///   지형(트리거 아닌 콜라이더)에 닿으면 사라짐 (Hit_Vfx)
    ///   플레이어 공격에 맞으면 (IHittable): Hit_Back 이 HAMMER 면 망치 공격만, ANY 면 모든 공격으로 되받아침
    ///   되받아치거나 반사된 탄은 몬스터를 맞힌다: 피해 = 스킬 Motion_Value, 스태거 = Back_Stagger, 쏜 몬스터 포함
    /// 이펙트가 없으면 색 사각형으로 그린다 (몬스터 탄 = 주황, 되돌아가는 탄 = 하늘색).
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyProjectile : MonoBehaviour, IHittable
    {
        const float GravityAccel = 30f;
        const float ReturnSpeedRate = 1.5f;

        public SkillTable.Projectile Data { get; private set; }
        public SkillTable.Row Skill { get; private set; }
        public Enemy Owner { get; private set; }
        /// <summary>되받아치거나 반사되어 몬스터 쪽으로 가는 중</summary>
        public bool Returned { get; private set; }

        Rigidbody2D body;
        BoxCollider2D box;
        SpriteRenderer fallback;
        Vector2 velocity;
        float dieAt;
        bool dead;
        VfxHandle flyVfx;
        ContactFilter2D solidFilter;
        ContactFilter2D anyFilter;
        readonly RaycastHit2D[] rayHits = new RaycastHit2D[8];
        readonly Collider2D[] overlaps = new Collider2D[16];

        public static EnemyProjectile Spawn(SkillTable.Projectile data, SkillTable.Row skill, Vector2 position, Vector2 direction, Enemy owner)
        {
            if (data == null) return null;
            var go = new GameObject("Projectile_" + data.index);
            go.transform.position = position;
            var p = go.AddComponent<EnemyProjectile>();
            p.Init(data, skill, direction, owner);
            return p;
        }

        void Init(SkillTable.Projectile data, SkillTable.Row skill, Vector2 direction, Enemy owner)
        {
            Data = data;
            Skill = skill;
            Owner = owner;
            Vector2 size = new Vector2(Mathf.Max(0.1f, data.size.x), Mathf.Max(0.1f, data.size.y));

            body = gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            box = gameObject.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = size;

            solidFilter = new ContactFilter2D();
            solidFilter.useTriggers = false;
            solidFilter.SetLayerMask(Physics2D.AllLayers);
            anyFilter = new ContactFilter2D();
            anyFilter.NoFilter();

            velocity = (direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right) * Mathf.Max(0.1f, data.speed);
            dieAt = Time.time + (data.lifetime > 0f ? data.lifetime : 5f);

            if (!string.IsNullOrEmpty(data.flyVfx) && Vfx.Has(data.flyVfx))
                flyVfx = Vfx.Play(new VfxSpec { name = data.flyVfx, follow = transform, followRotation = true, size = size, facing = 1, alive = () => this != null && !dead });
            else
            {
                var go = new GameObject("Shape");
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(size.x, size.y, 1f);
                fallback = go.AddComponent<SpriteRenderer>();
                fallback.sprite = Enemy.WhiteSprite;
                fallback.sortingOrder = 15;
                fallback.color = new Color(1f, 0.55f, 0.2f);
            }
            Orient();
        }

        void Orient() => transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);

        void FixedUpdate()
        {
            if (dead) return;
            float dt = Time.fixedDeltaTime;
            if (Time.time >= dieAt) { Die(false); return; }

            velocity.y -= Data.gravity * GravityAccel * dt;
            Vector2 from = body.position;
            Vector2 to = from + velocity * dt;

            // 지형
            int n = Physics2D.Linecast(from, to, solidFilter, rayHits);
            for (int i = 0; i < n; i++)
            {
                if (!Enemy.IsSolid(rayHits[i].collider)) continue;
                body.MovePosition(rayHits[i].point);
                Die(true);
                return;
            }

            body.MovePosition(to);
            if (Returned) CheckEnemies(to);
            else CheckPlayer(to);
            if (velocity.sqrMagnitude > 0.0001f) Orient();
        }

        void CheckPlayer(Vector2 at)
        {
            int n = Physics2D.OverlapBox(at, box.size, transform.eulerAngles.z, anyFilter, overlaps);
            for (int i = 0; i < n; i++)
            {
                Collider2D c = overlaps[i];
                if (c == null || c.isTrigger) continue;
                PlayerController pc = c.GetComponentInParent<PlayerController>();
                if (pc == null) continue;
                PlayerHurt hurt = PlayerHurt.Of(pc);
                if (hurt == null) return;
                int dir = velocity.x >= 0f ? 1 : -1;
                EnemyHit hit = EnemyHit.From(Skill, dir, c.ClosestPoint(at), true, gameObject);
                switch (hurt.TakeEnemyHit(hit))
                {
                    case EnemyHitResult.Reflected:
                        Return(pc.Facing);
                        return;
                    case EnemyHitResult.Parried:
                        Die(true);
                        return;
                    case EnemyHitResult.Hit:
                        if (Owner != null) Owner.CountPlayerHit();
                        Die(true);
                        return;
                }
                return; // 무적이라 무시 → 지나감
            }
        }

        void CheckEnemies(Vector2 at)
        {
            int n = Physics2D.OverlapBox(at, box.size, transform.eulerAngles.z, anyFilter, overlaps);
            for (int i = 0; i < n; i++)
            {
                Collider2D c = overlaps[i];
                if (c == null) continue;
                Enemy e = c.GetComponentInParent<Enemy>();
                if (e == null) continue;
                var hit = new HitInfo
                {
                    damage = Skill != null ? Skill.motionValue : 1f,
                    stagger = Data.backStagger,
                    hitStop = 0.05f,
                    weapon = WeaponType.Hammer,
                    direction = velocity.normalized,
                    point = c.ClosestPoint(at),
                    source = gameObject,
                };
                e.TakeHit(hit);
                Die(true);
                return;
            }
        }

        /// <summary>되돌아감: dir 쪽(플레이어가 바라보는 쪽)으로, 몬스터를 맞히게</summary>
        void Return(int dir)
        {
            if (Returned) return;
            Returned = true;
            float speed = velocity.magnitude * ReturnSpeedRate;
            velocity = new Vector2((dir >= 0 ? 1f : -1f) * speed, 0f);
            dieAt = Time.time + (Data.lifetime > 0f ? Data.lifetime : 5f);
            if (fallback != null) fallback.color = new Color(0.4f, 0.85f, 1f);
            Orient();
        }

        /// <summary>플레이어 공격에 맞음: Hit_Back 조건이면 되받아침</summary>
        public HitResult TakeHit(in HitInfo hit)
        {
            if (dead || Returned) return HitResult.None;
            bool canReturn = Data.hitBack == ProjectileHitBack.Any || (Data.hitBack == ProjectileHitBack.Hammer && hit.weapon == WeaponType.Hammer);
            if (!canReturn) return HitResult.None;
            int dir = hit.direction.x != 0f ? (hit.direction.x > 0f ? 1 : -1) : (velocity.x > 0f ? -1 : 1);
            Return(dir);
            return HitResult.Damaged;
        }

        void Die(bool impact)
        {
            if (dead) return;
            dead = true;
            Vfx.Stop(flyVfx);
            if (impact && !string.IsNullOrEmpty(Data.hitVfx)) Vfx.Play(Data.hitVfx, body.position, velocity.x >= 0f ? 1 : -1);
            Destroy(gameObject);
        }
    }
}
