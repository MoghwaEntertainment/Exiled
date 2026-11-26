using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 테스트용 트리거 스위치. 공격에 맞으면 triggerIndex 를 TRUE 로 만든다 (아레나 클리어 대용).
    /// 콜라이더는 트리거로 둔다.
    /// </summary>
    public class TriggerSwitch : MonoBehaviour, IHittable
    {
        [Tooltip("맞으면 TRUE 가 되는 트리거 인덱스 (MapCamera Trigger_Index)")]
        public string triggerIndex = "1";
        public Color offColor = new Color(0.4f, 0.32f, 0.22f);
        public Color onColor = new Color(1f, 0.75f, 0.2f);

        SpriteRenderer sr;

        void Awake()
        {
            sr = GetComponentInChildren<SpriteRenderer>();
        }

        void OnEnable()
        {
            GameTriggers.Changed += OnChanged;
            Refresh();
        }

        void OnDisable()
        {
            GameTriggers.Changed -= OnChanged;
        }

        void OnChanged(string index, bool value)
        {
            if (index == triggerIndex) Refresh();
        }

        void Refresh()
        {
            if (sr != null) sr.color = GameTriggers.Get(triggerIndex) ? onColor : offColor;
        }

        public HitResult TakeHit(in HitInfo hit)
        {
            HitResult result = hit.Has(HitFlags.DownSlash) ? HitResult.Pogo : HitResult.None;
            GameTriggers.Set(triggerIndex, true);
            return result | HitResult.Damaged;
        }
    }
}
