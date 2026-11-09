using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 전력 연결 노드. 전기(망치) 공격에 맞으면 켜지고 연결된 오브젝트를 켜고/끈다.
    /// </summary>
    public class PowerNode : MonoBehaviour, IHittable
    {
        [Tooltip("0 = 영구, 그 외 = 켜진 뒤 이 시간 후 꺼짐")]
        public float poweredDuration;
        [Tooltip("전력이 들어오면 켜질 오브젝트 (발판 등)")]
        public GameObject[] activateOnPowered;
        [Tooltip("전력이 들어오면 꺼질 오브젝트 (문 등)")]
        public GameObject[] deactivateOnPowered;
        public Color offColor = new Color(0.25f, 0.3f, 0.4f);
        public Color onColor = new Color(0.45f, 0.95f, 1f);

        public bool IsPowered { get; private set; }

        SpriteRenderer sr;
        float offAt;
        float flashUntil;

        void Awake()
        {
            sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = offColor;
        }

        public HitResult TakeHit(in HitInfo hit)
        {
            HitResult result = hit.Has(HitFlags.DownSlash) ? HitResult.Pogo : HitResult.None;
            if (hit.element != Element.Electric)
            {
                flashUntil = Time.time + 0.08f;
                return result | HitResult.Blocked;
            }
            SetPowered(true);
            if (poweredDuration > 0f) offAt = Time.time + poweredDuration;
            return result | HitResult.Damaged;
        }

        public void SetPowered(bool on)
        {
            if (IsPowered == on) return;
            IsPowered = on;
            WorldLinks.SetActive(activateOnPowered, on);
            WorldLinks.SetActive(deactivateOnPowered, !on);
        }

        void Update()
        {
            if (IsPowered && poweredDuration > 0f && Time.time >= offAt) SetPowered(false);
            if (sr == null) return;
            if (Time.time < flashUntil) sr.color = new Color(0.4f, 0.4f, 0.4f);
            else sr.color = IsPowered ? onColor : offColor;
        }
    }
}
