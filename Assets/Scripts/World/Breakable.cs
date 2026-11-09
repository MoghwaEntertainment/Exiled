using System.Collections;
using UnityEngine;

namespace Exiled
{
    public enum BreakRequirement
    {
        Any,        // 아무 공격 (연습 더미 등)
        Fire,       // 창(불) — 나무 태우기
        Electric,   // 망치(전기)
        Charged,    // 망치 차지 — 단단한 돌
        Rush,       // 창 돌진 — 쳐내기 구조물
        SuperJump,  // 망치 슈퍼 점프 — 천장/벽 부수기
    }

    /// <summary>
    /// 조건이 맞는 공격에만 부서지는 길막 오브젝트.
    /// 조건이 안 맞으면 '팅' (회색 번쩍) 하고 Blocked 를 돌려준다.
    /// </summary>
    public class Breakable : MonoBehaviour, IHittable
    {
        public BreakRequirement requirement = BreakRequirement.Any;
        public float health = 1f;
        [Tooltip("연습용 더미: 맞기만 하고 안 부서짐")]
        public bool indestructible;
        [Tooltip("점프 아래 베기로 튕길 수 있음")]
        public bool pogoable = true;
        [Tooltip("부서지기까지 지연 (불에 타는 연출 등)")]
        public float breakDelay;
        [Tooltip("맞은 방향으로 날아가며 사라짐 (쳐내기 구조물)")]
        public bool flyAway;
        [Tooltip("부서지면 켜질 오브젝트")]
        public GameObject[] activateOnBreak;
        [Tooltip("부서지면 꺼질 오브젝트 (문 등)")]
        public GameObject[] deactivateOnBreak;

        public int HitCount { get; private set; }
        public bool IsBroken { get; private set; }

        SpriteRenderer sr;
        Color baseColor;
        Color flashColor;
        float flashUntil;

        static readonly Color HitFlash = Color.white;
        static readonly Color BlockFlash = new Color(0.35f, 0.35f, 0.35f);
        static readonly Color BurnColor = new Color(1f, 0.45f, 0.1f);

        void Awake()
        {
            sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) baseColor = sr.color;
        }

        public bool Satisfies(in HitInfo hit)
        {
            switch (requirement)
            {
                case BreakRequirement.Any: return true;
                case BreakRequirement.Fire: return hit.element == Element.Fire;
                case BreakRequirement.Electric: return hit.element == Element.Electric;
                case BreakRequirement.Charged: return hit.Has(HitFlags.Charged);
                case BreakRequirement.Rush: return hit.Has(HitFlags.Rush);
                case BreakRequirement.SuperJump: return hit.Has(HitFlags.SuperJump);
            }
            return false;
        }

        public HitResult TakeHit(in HitInfo hit)
        {
            if (IsBroken) return HitResult.None;
            HitResult result = pogoable && hit.Has(HitFlags.DownSlash) ? HitResult.Pogo : HitResult.None;

            if (!Satisfies(hit))
            {
                Flash(BlockFlash, 0.08f);
                return result | HitResult.Blocked;
            }

            HitCount++;
            Flash(HitFlash, 0.06f);
            if (!indestructible)
            {
                health -= hit.damage;
                if (health <= 0f) StartCoroutine(BreakRoutine(hit.direction));
            }
            return result | HitResult.Damaged;
        }

        void Flash(Color c, float time)
        {
            flashColor = c;
            flashUntil = Time.time + time;
        }

        void Update()
        {
            if (sr == null || IsBroken) return;
            sr.color = Time.time < flashUntil ? flashColor : baseColor;
        }

        IEnumerator BreakRoutine(Vector2 dir)
        {
            IsBroken = true;
            bool burn = requirement == BreakRequirement.Fire;
            for (float t = 0f; t < breakDelay; t += Time.deltaTime)
            {
                if (sr != null)
                {
                    Color to = burn ? BurnColor : Color.white;
                    sr.color = Color.Lerp(baseColor, to, Mathf.PingPong(t * 12f, 1f));
                }
                yield return null;
            }

            foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
            WorldLinks.SetActive(activateOnBreak, true);
            WorldLinks.SetActive(deactivateOnBreak, false);

            if (flyAway)
            {
                float side = dir.x >= 0f ? 1f : -1f;
                Vector3 vel = new Vector3(side * 14f, 8f, 0f);
                for (float t = 0f; t < 0.5f; t += Time.deltaTime)
                {
                    transform.position += vel * Time.deltaTime;
                    vel.y -= 30f * Time.deltaTime;
                    transform.Rotate(0f, 0f, -side * 720f * Time.deltaTime);
                    yield return null;
                }
            }

            gameObject.SetActive(false);
        }
    }
}
