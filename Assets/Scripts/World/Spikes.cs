using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 가시. 닿으면 마지막 안전 지점으로 리스폰. 점프 아래 베기로 맞히면 포고.
    /// 콜라이더는 트리거로 둔다.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Spikes : MonoBehaviour, IHittable
    {
        void Reset()
        {
            var c = GetComponent<Collider2D>();
            if (c != null) c.isTrigger = true;
        }

        void OnTriggerEnter2D(Collider2D other) => Hurt(other);
        void OnTriggerStay2D(Collider2D other) => Hurt(other);

        static void Hurt(Collider2D other)
        {
            Rigidbody2D body = other.attachedRigidbody;
            if (body == null) return;
            var player = body.GetComponent<PlayerController>();
            if (player != null) player.HitHazard();
        }

        public HitResult TakeHit(in HitInfo hit) =>
            hit.Has(HitFlags.DownSlash) ? HitResult.Pogo : HitResult.None;
    }
}
