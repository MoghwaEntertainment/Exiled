using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 화면 구성 (실크송 기준)
    ///  - 캐릭터 높이가 화면 세로의 15% → orthographic size 자동 계산
    ///    (1.8m / 0.15 = 화면 세로 12m → ortho size 6)
    ///  - 서 있을 때 발(바닥)이 화면 아래에서 20% 위치
    ///  - 4K 기준: 캐릭터 박스 307.2 x 324 px, 바닥 라인 432 px
    ///    → 4K 해상도로 그린 아트라면 Pixels Per Unit = 324 / 1.8 = 180
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class CameraFraming : MonoBehaviour
    {
        public PlayerController target;

        [Header("화면 구성")]
        [Tooltip("캐릭터 키 (월드 유닛 = m)")]
        public float characterHeight = 1.8f;
        [Range(0.05f, 0.5f)] public float characterScreenHeight = 0.15f;
        [Tooltip("가이드 표시용 (실크송 8%)")]
        [Range(0.02f, 0.5f)] public float characterScreenWidth = 0.08f;
        [Tooltip("서 있을 때 바닥이 화면 아래에서 차지하는 비율")]
        [Range(0f, 0.5f)] public float floorScreenHeight = 0.20f;

        [Header("팔로우")]
        [Tooltip("바라보는 방향으로 화면을 미는 거리 (m)")]
        public float lookAhead = 0.8f;
        public float lookAheadSpeed = 4f;
        public float smoothTimeX = 0.12f;
        public float smoothTimeY = 0.18f;
        [Tooltip("공중에서 마지막 착지 높이보다 이만큼 이상 올라가야 카메라가 따라 올라감 (일반 점프로는 안 흔들림)")]
        public float upperDeadZone = 4f;
        [Tooltip("빠르게 떨어질 때 아래를 더 보여주는 거리")]
        public float fallLookDown = 2.5f;
        public float fallLookDownSpeedThreshold = 12f;

        Camera cam;
        float anchorY;
        float lookAheadX;
        float velX, velY;
        bool initialized;

        public float OrthoSize => characterHeight / Mathf.Max(0.01f, characterScreenHeight) * 0.5f;
        /// <summary>발 위치 → 화면 중심까지의 세로 거리</summary>
        public float FloorToCenterOffset => (0.5f - floorScreenHeight) * 2f * OrthoSize;
        public Camera Cam => cam != null ? cam : (cam = GetComponent<Camera>());

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            ApplySize();
            if (Application.isPlaying && target != null) target.Respawned += Snap;
        }

        void OnDisable()
        {
            if (Application.isPlaying && target != null) target.Respawned -= Snap;
        }

        void OnValidate()
        {
            cam = GetComponent<Camera>();
            ApplySize();
        }

        void ApplySize()
        {
            if (cam == null) return;
            cam.orthographic = true;
            cam.orthographicSize = OrthoSize;
        }

        public void Snap()
        {
            if (target == null) return;
            Vector3 p = target.transform.position;
            anchorY = p.y;
            lookAheadX = target.Facing * lookAhead;
            velX = velY = 0f;
            transform.position = new Vector3(p.x + lookAheadX, anchorY + FloorToCenterOffset, transform.position.z);
            initialized = true;
        }

        void LateUpdate()
        {
            ApplySize();
            if (target == null) return;
            if (!Application.isPlaying)
            {
                // 에디터에서도 구도 확인 가능하도록 플레이어 위치에 맞춰 둔다
                Vector3 e = target.transform.position;
                var editPos = new Vector3(e.x, e.y + FloorToCenterOffset, transform.position.z);
                if ((transform.position - editPos).sqrMagnitude > 0.000001f) transform.position = editPos;
                return;
            }
            if (!initialized) Snap();

            Vector3 p = target.transform.position; // 발 (보간된 위치)

            // 세로: 서 있으면 발 높이에 고정. 공중에선 데드존 밖으로 나갈 때만 따라감
            if (target.IsGrounded) anchorY = p.y;
            else if (p.y < anchorY) anchorY = p.y;
            else if (p.y > anchorY + upperDeadZone) anchorY = p.y - upperDeadZone;

            float lookDown = target.Velocity.y < -fallLookDownSpeedThreshold ? fallLookDown : 0f;
            lookAheadX = Mathf.MoveTowards(lookAheadX, target.Facing * lookAhead, lookAheadSpeed * Time.deltaTime);

            float desiredX = p.x + lookAheadX;
            float desiredY = anchorY + FloorToCenterOffset - lookDown;
            float x = Mathf.SmoothDamp(transform.position.x, desiredX, ref velX, smoothTimeX);
            float y = Mathf.SmoothDamp(transform.position.y, desiredY, ref velY, smoothTimeY);
            transform.position = new Vector3(x, y, transform.position.z);
        }
    }
}
