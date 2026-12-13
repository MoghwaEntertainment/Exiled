using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 엄폐물 — SKILL Pattern COVER_PEEK 몬스터가 처음 그 스킬을 쓸 때 제자리에 만든다 (테스트용 회색 기둥).
    ///   몬스터가 엄폐물 뒤(가로로 겹침)에 있으면 공격이 막힌다 (Enemy.Hidden). 엄폐물은 통과할 수 있고 시야도 막지 않는다 (배경 기둥처럼)
    ///   망치 공격에 맞으면 파괴 (엄폐물째 파쇄) — 다른 무기는 막힘(Blocked)
    ///   몬스터가 사라지면 같이 사라진다.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyCover : MonoBehaviour, IHittable
    {
        public Enemy Owner { get; private set; }
        public bool Broken { get; private set; }
        public float X => transform.position.x;

        /// <summary>feet = 엄폐물 바닥 가운데</summary>
        public static EnemyCover Create(Enemy owner, Vector2 feet, Vector2 size)
        {
            var go = new GameObject("Cover_" + (owner != null ? owner.name : ""));
            go.transform.position = feet;
            var cover = go.AddComponent<EnemyCover>();
            cover.Owner = owner;

            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = size;
            box.offset = new Vector2(0f, size.y * 0.5f);

            var shape = new GameObject("Shape");
            shape.transform.SetParent(go.transform, false);
            shape.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            shape.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = shape.AddComponent<SpriteRenderer>();
            sr.sprite = Enemy.WhiteSprite;
            sr.color = new Color(0.45f, 0.47f, 0.5f, 0.92f);
            sr.sortingOrder = 10; // 몬스터(8)보다 앞 → 뒤에 숨은 것처럼 보임
            return cover;
        }

        public HitResult TakeHit(in HitInfo hit)
        {
            if (Broken) return HitResult.None;
            if (hit.weapon == WeaponType.Hammer)
            {
                Broken = true;
                Vfx.Play("Enemy_Armor_Hit", hit.point, 1);
                Destroy(gameObject);
                return HitResult.Damaged;
            }
            Vfx.Play("Enemy_Guard", hit.point, hit.direction.x >= 0f ? -1 : 1);
            return HitResult.Blocked;
        }
    }
}
