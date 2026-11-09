using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 갈고리 포인트. 콜라이더 필요 없음. 플레이어가 사거리/시야/조준 방향으로 고른다.
    /// 현재 잡을 수 있는 포인트는 하이라이트된다.
    /// </summary>
    public class GrapplePoint : MonoBehaviour
    {
        public static readonly List<GrapplePoint> Active = new List<GrapplePoint>();

        public SpriteRenderer spriteRenderer;
        public Color normalColor = new Color(0.6f, 0.9f, 0.4f);
        public Color highlightColor = Color.white;

        Vector3 baseScale = Vector3.one;

        // Enter Play Mode 옵션으로 도메인 리로드가 꺼져 있어도 정적 리스트를 비운다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active.Clear();

        void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null) baseScale = spriteRenderer.transform.localScale;
        }

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            SetHighlighted(false);
        }

        void OnDisable() => Active.Remove(this);

        public void SetHighlighted(bool on)
        {
            if (spriteRenderer == null) return;
            spriteRenderer.color = on ? highlightColor : normalColor;
            spriteRenderer.transform.localScale = on ? baseScale * 1.35f : baseScale;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = normalColor;
            Gizmos.DrawWireSphere(transform.position, 0.3f);
        }
    }
}
