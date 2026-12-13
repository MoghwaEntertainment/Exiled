using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 다른 뼈의 회전(z)을 비율만큼 따라 돈다 — 코트 자락이 같은 쪽 허벅지를 따라가서 다리가 코트 밖으로 나오지 않게.
    /// 같은 부모 아래의 뼈끼리 쓴다. Animator 다음(LateUpdate)에 덮어쓰므로 이 오브젝트의 회전은 애니메이션하지 않는다.
    /// 편집 화면에서도 동작 (허벅지를 돌려 보면 코트가 따라옴).
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(60)]
    public class RigFollowRotation : MonoBehaviour
    {
        public Transform target;
        [Tooltip("1 = 완전히 같이 돎, 0 = 안 따라감")]
        [Range(0f, 1.5f)] public float factor = 0.85f;
        [Tooltip("기본 각도 (도)")]
        public float offset;

        void LateUpdate()
        {
            if (target == null) return;
            float z = target.localEulerAngles.z;
            if (z > 180f) z -= 360f;
            float want = offset + z * factor;
            float now = transform.localEulerAngles.z;
            if (now > 180f) now -= 360f;
            if (Mathf.Abs(Mathf.DeltaAngle(now, want)) > 0.001f)
                transform.localRotation = Quaternion.Euler(0f, 0f, want);
        }
    }
}
