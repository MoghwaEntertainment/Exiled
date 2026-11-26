using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 화면 구성 (1칸 = 1m: 화면 16 x 9m, 캐릭터 1 x 1.5m, 발 아래 바닥 1.2m)
    ///  - 캐릭터 높이가 화면 세로의 16.7% (1.5/9) → orthographic size 자동 계산
    ///    (1.5m / 0.1667 = 화면 세로 9m, 가로 16m → ortho size 4.5)
    ///  - 캐릭터 폭 화면 가로의 6.25% (1/16) = 1m
    ///  - 서 있을 때 발(바닥)이 화면 아래에서 13.3% (1.2/9) 위치 — 시안 0.8칸의 1.5배
    ///  - 4K 기준: 캐릭터 박스 240 x 360 px, 바닥 라인 288 px
    ///    → 4K 해상도로 그린 아트라면 Pixels Per Unit = 360 / 1.5 = 240
    ///  - 레벨 기준: 한 화면(가로 16m)에 함정이 3개 정도 보이도록
    ///
    /// 카메라 기획 (카메라 기획서)
    ///  - 가로 위치: 오른쪽을 볼 때 캐릭터가 화면 4:6 위치 (바라보는 방향이 6). 방향 전환 시 turnTime 에 걸쳐 6:4 로
    ///  - 세로 위치: 지상은 바닥 라인. 공중에서 발 아래 바닥까지 Jump_MaxHeight 를 넘으면 높이에 따라 서서히 5:5 로
    ///    (Jump_MaxHeight 에서 지상 위치(바닥 13.3%), + airBlendRange 에서 5:5. 바뀌는 속도는 airBlendTime 으로 제한 — 일반 점프에선 안 흔들림)
    ///  - 이동: 가로 · 세로 모두 이동 중 최대 maxLag 뒤처지고, 멈추면 catchUpTime 안에 따라잡음
    ///  - 구역 세팅: MapCameraDirector 가 준 Camera_Offset (X 월드 / Y / X_Facing 바라보는 방향)
    ///  - 방향 전환: 캐릭터가 돌아선 뒤 새 방향으로 turnThreshold(2m) 이상 이동해야 카메라 시야 방향이 바뀜 (제자리 뒤돌기 · 짧은 왕복에선 안 흔들림)
    ///  - 카메라 이동 영역: 카메라 화면 전체를 지금 영역(CameraArea, MapCameraDirector 가 고름) 사각형 안에 가둠
    ///  - 순서: 목표 위치(방향 · Offset · 바닥 기준) → 영역 안으로 맞춤 → 목표가 한 프레임에 끊기면(방향 전환 · 착지 · 구역 · 영역)
    ///    지금 위치에서 새 목표까지 보간 (방향 전환 turnTime, 나머지 offsetBlendTime). 영역을 먼저 보므로 경계 너머로 갔다 튕기지 않음
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class CameraFraming : MonoBehaviour
    {
        public PlayerController target;
        [Tooltip("구역별 카메라 세팅 (MapCamera 테이블) · 카메라 이동 영역. 비우면 Offset 0, 영역 제한 없음")]
        public MapCameraDirector director;

        [Header("화면 구성")]
        [Tooltip("캐릭터 키 (월드 유닛 = m)")]
        public float characterHeight = 1.5f;
        [Tooltip("캐릭터 키가 화면 세로에서 차지하는 비율 (1.5 / 9)")]
        [Range(0.05f, 0.5f)] public float characterScreenHeight = 1.5f / 9f;
        [Tooltip("가이드 표시용 (1 / 16)")]
        [Range(0.02f, 0.5f)] public float characterScreenWidth = 1f / 16f;
        [Tooltip("서 있을 때 바닥이 화면 아래에서 차지하는 비율 (1.2 / 9)")]
        [Range(0f, 0.5f)] public float floorScreenHeight = 1.2f / 9f;

        [Header("가로 위치 — 바라보는 방향 시야 확보")]
        [Tooltip("오른쪽을 볼 때 캐릭터의 화면 가로 위치 (4:6 → 0.4). 바라보는 방향 쪽이 6")]
        [Range(0.1f, 0.5f)] public float horizontalRatio = 0.4f;
        [Tooltip("방향 전환 시 카메라가 반대 위치(6:4)로 옮겨 가는 시간 (초). 도중에 다시 바꾸면 그 자리에서 새로 시작")]
        public float turnTime = 0.5f;
        [Tooltip("방향 전환 문턱값 (m): 캐릭터가 돌아선 뒤 새 방향으로 이만큼 이동해야 카메라 시야 방향을 바꿈")]
        public float turnThreshold = 2f;

        [Header("세로 위치 — 공중")]
        [Tooltip("공중에서 발 아래 Jump_MaxHeight 안에 바닥이 없을 때 캐릭터(몸 중심)의 화면 세로 위치 (5:5 → 0.5)")]
        [Range(0.1f, 0.9f)] public float airScreenHeight = 0.5f;
        [Tooltip("바닥 검사 거리. 0 이하면 캐릭터 수치의 Jump_MaxHeight (ActionConfig) 를 씀")]
        public float airGroundCheckOverride = 0f;
        [Tooltip("발 아래 바닥까지가 Jump_MaxHeight 보다 이만큼 더 멀어지면 완전히 5:5 (그 사이는 높이에 따라 섞음, m)")]
        public float airBlendRange = 2f;
        [Tooltip("지상 위치 ↔ 5:5 섞는 비율이 0 → 1 로 바뀌는 데 걸리는 최소 시간 (초). 발판 끝을 넘어 바닥이 갑자기 멀어져도 이 속도로만 바뀜")]
        public float airBlendTime = 0.5f;

        [Header("이동 — 느리게 달라붙는 효과 (가로 · 세로 공통)")]
        [Tooltip("이동 중 카메라가 캐릭터보다 최대로 뒤처지는 거리 (m)")]
        public float maxLag = 1f;
        [Tooltip("움직임을 멈추면 이 시간 안에 기준 위치까지 따라잡음 (초)")]
        public float catchUpTime = 0.5f;
        [Tooltip("이동 중 따라붙는 정도 (SmoothDamp 시간). 클수록 더 늦게 붙어서 빨리 maxLag 에 닿음")]
        public float followSmoothTime = 0.25f;
        [Tooltip("속도가 이 값(m/s) 이하면 멈춘 것으로 봄")]
        public float stopSpeed = 0.1f;

        [Header("구역 세팅 / 카메라 이동 영역")]
        [Tooltip("구역이 바뀌어 Camera_Offset 이 달라지거나, 지상 ↔ 공중(5:5)으로 세로 위치가 바뀔 때 보간 시간 (초)")]
        public float offsetBlendTime = 0.5f;
        [Tooltip("목표 위치(영역 적용 후)가 한 프레임에 '이동량 + 이 값' 보다 크게 바뀌면 끊긴 것으로 보고 보간 (m)")]
        public float jumpThreshold = 0.1f;

        /// <summary>한 축의 지연 추적: 이동 중엔 SmoothDamp + 최대 지연, 멈추면 정해진 시간 안에 따라잡기</summary>
        sealed class AxisFollower
        {
            public float value;
            float vel, gap, t, lastTarget;
            bool catching;

            public void Reset(float v)
            {
                value = lastTarget = v;
                vel = gap = 0f;
                t = 1f;
                catching = false;
            }

            public void Tick(float target, bool moving, float dt, float smoothTime, float maxLag, float catchUpTime)
            {
                if (moving)
                {
                    catching = false;
                    value = Mathf.SmoothDamp(value, target, ref vel, smoothTime, Mathf.Infinity, dt);
                    float g = target - value;
                    if (Mathf.Abs(g) > maxLag) value = target - Mathf.Sign(g) * maxLag;
                }
                else
                {
                    // 멈춘 순간, 또는 멈춘 채로 기준이 바뀐 순간(착지 등)부터 다시 잰다
                    if (!catching || Mathf.Abs(target - lastTarget) > 0.0001f)
                    {
                        catching = true;
                        gap = target - value;
                        t = 0f;
                        vel = 0f;
                    }
                    t = Advance(t, dt, catchUpTime);
                    value = target - gap * (1f - Ease(t));
                }
                lastTarget = target;
            }
        }

        /// <summary>목표가 끊겼을 때 남은 차이를 정해진 시간 동안 0 으로 줄임</summary>
        sealed class Residual
        {
            float from, t = 1f, duration;

            public float Value => t < 1f ? from * (1f - Ease(t)) : 0f;

            public void Start(float amount, float time)
            {
                from = amount;
                duration = time;
                t = time > 0f ? 0f : 1f;
            }

            public void Tick(float dt)
            {
                if (t < 1f) t = Advance(t, dt, duration);
            }

            public void Clear()
            {
                from = 0f;
                t = 1f;
            }
        }

        Camera cam;
        bool initialized;
        readonly AxisFollower followX = new AxisFollower();
        readonly AxisFollower followY = new AxisFollower();
        readonly Residual residualX = new Residual();
        readonly Residual residualY = new Residual();
        float anchorY;
        float airWeight; // 0 = 지상 (바닥 13.3%), 1 = 공중 5:5
        int camFacing = 1, pendingFacing;
        float turnStartX;
        Vector2 offsetCur;
        float xFacingCur;
        Vector2 lastGoal, lastOut;
        readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(8);

        public float OrthoSize => characterHeight / Mathf.Max(0.01f, characterScreenHeight) * 0.5f;
        /// <summary>발 위치 → 화면 중심까지의 세로 거리 (지상)</summary>
        public float FloorToCenterOffset => (0.5f - floorScreenHeight) * 2f * OrthoSize;
        /// <summary>발 위치 → 화면 중심까지의 세로 거리 (공중 5:5, 몸 중심 기준)</summary>
        public float AirToCenterOffset => characterHeight * 0.5f + (0.5f - airScreenHeight) * 2f * OrthoSize;
        public Camera Cam => cam != null ? cam : (cam = GetComponent<Camera>());
        public float Aspect => Cam != null && Cam.aspect > 0.01f ? Cam.aspect : 16f / 9f;
        public float HalfWidth => OrthoSize * Aspect;
        /// <summary>바라보는 방향으로 화면 중심을 미는 거리 (4:6 이면 화면 가로의 10% = 1.6m)</summary>
        public float LookAheadDistance => (0.5f - horizontalRatio) * 2f * HalfWidth;
        public float AirGroundCheckDistance =>
            airGroundCheckOverride > 0f ? airGroundCheckOverride : (target != null && target.stats != null ? target.stats.maxJumpHeight : 3.5f);

        // 디버그 표시용
        public Vector2 CurrentOffset => offsetCur;
        public float CurrentXFacing => xFacingCur;
        public float CurrentLag => target != null ? target.transform.position.x - followX.value : 0f;
        public float CurrentLagY { get; private set; }
        /// <summary>카메라 이동 영역 경계에 닿아 위치가 잘린 상태</summary>
        public bool IsClamped { get; private set; }
        /// <summary>돌아섰지만 아직 문턱값을 못 넘어 카메라 방향이 그대로인 상태</summary>
        public bool IsTurnPending => pendingFacing != 0;
        /// <summary>공중 5:5 쪽으로 넘어간 상태 (조금이라도)</summary>
        public bool IsAirFraming => airWeight > 0.01f;
        /// <summary>0 = 지상 (바닥 13.3%), 1 = 공중 5:5</summary>
        public float AirWeight => airWeight;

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

        /// <summary>즉시 맞춤 (시작, 리스폰, 룸 이동)</summary>
        public void Snap()
        {
            if (target == null) return;
            if (director != null) director.Refresh(true);
            Vector3 p = target.transform.position;

            anchorY = p.y;
            airWeight = target.IsGrounded ? 0f : AirWeightTarget(p);
            followX.Reset(p.x);
            followY.Reset(VerticalTarget(p));
            camFacing = target.Facing;
            pendingFacing = 0;
            ReadOffsets(out offsetCur, out xFacingCur);
            residualX.Clear();
            residualY.Clear();

            Vector2 goal = ApplyArea(Goal(camFacing));
            lastGoal = lastOut = goal;
            transform.position = new Vector3(goal.x, goal.y, transform.position.z);
            initialized = true;
        }

        void ReadOffsets(out Vector2 world, out float facing)
        {
            MapCameraTable.Row row = director != null ? director.CurrentRow : null;
            world = row != null ? row.offset : Vector2.zero;
            facing = row != null ? row.xFacing : 0f;
        }

        /// <summary>영역 적용 전 목표 카메라 중심 (바라보는 방향은 최종 방향 그대로 — 전환은 보간이 맡음)</summary>
        Vector2 Goal(int facing) => new Vector2(
            followX.value + facing * (LookAheadDistance + xFacingCur) + offsetCur.x,
            followY.value + offsetCur.y);

        /// <summary>발 아래 바닥까지 거리 → 5:5 비율 (Jump_MaxHeight 이하 0, + airBlendRange 이상 1)</summary>
        float AirWeightTarget(Vector3 feet)
        {
            float jumpH = AirGroundCheckDistance;
            float range = Mathf.Max(0.01f, airBlendRange);
            float h = GroundDistance(feet, jumpH + range);
            return Mathf.Clamp01((h - jumpH) / range);
        }

        /// <summary>카메라 중심 세로 목표 = 지상 구도(마지막 바닥 + 바닥 라인)와 공중 구도(지금 위치 + 5:5)를 airWeight 로 섞음</summary>
        float VerticalTarget(Vector3 feet) =>
            Mathf.Lerp(anchorY + FloorToCenterOffset, feet.y + AirToCenterOffset, airWeight);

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
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // 일시정지

            Vector3 p = target.transform.position; // 발 (보간된 위치)
            Vector2 v = target.Velocity;

            // ── 가로 이동 지연 ──
            followX.Tick(p.x, Mathf.Abs(v.x) > stopSpeed, dt, followSmoothTime, maxLag, catchUpTime);

            // ── 세로: 지상 = 바닥 라인 고정. 공중에서 바닥이 Jump_MaxHeight 보다 멀면 높이에 따라 5:5 쪽으로 ──
            if (target.IsGrounded) anchorY = p.y;
            else if (p.y < anchorY) anchorY = p.y; // 낮은 곳으로 떨어질 때는 따라 내려감
            float airTo = target.IsGrounded ? 0f : AirWeightTarget(p);
            airWeight = Mathf.MoveTowards(airWeight, airTo, airBlendTime > 0f ? dt / airBlendTime : 1f);
            float targetY = VerticalTarget(p);
            CurrentLagY = targetY - followY.value;
            followY.Tick(targetY, Mathf.Abs(v.y) > stopSpeed, dt, followSmoothTime, maxLag, catchUpTime);

            // ── 구역 세팅 ──
            ReadOffsets(out offsetCur, out xFacingCur);

            // ── 방향 전환 문턱값: 돌아선 뒤 새 방향으로 turnThreshold 이상 이동해야 카메라 방향을 바꿈 ──
            int facing = target.Facing;
            bool turned = false;
            if (facing != camFacing)
            {
                if (pendingFacing != facing)
                {
                    pendingFacing = facing;
                    turnStartX = p.x;
                }
                if ((p.x - turnStartX) * facing >= turnThreshold)
                {
                    camFacing = facing;
                    pendingFacing = 0;
                    turned = true;
                }
            }
            else pendingFacing = 0;

            // ── 목표 → 카메라 이동 영역 먼저 적용 ──
            Vector2 raw = Goal(camFacing);
            Vector2 goal = ApplyArea(raw);
            IsClamped = (goal - raw).sqrMagnitude > 0.0001f;

            // ── 목표가 끊기면(방향 전환 · 착지 · 구역 · 영역) 지금 위치에서 새 목표까지 보간 ──
            float thresholdX = Mathf.Abs(v.x) * dt * 1.5f + jumpThreshold;
            float thresholdY = Mathf.Abs(v.y) * dt * 1.5f + jumpThreshold;
            if (Mathf.Abs(goal.x - lastGoal.x) > thresholdX)
                residualX.Start(lastOut.x - goal.x, turned ? turnTime : offsetBlendTime);
            if (Mathf.Abs(goal.y - lastGoal.y) > thresholdY)
                residualY.Start(lastOut.y - goal.y, offsetBlendTime);
            lastGoal = goal;

            var next = new Vector2(goal.x + residualX.Value, goal.y + residualY.Value);
            residualX.Tick(dt);
            residualY.Tick(dt);

            transform.position = new Vector3(next.x, next.y, transform.position.z);
            lastOut = next;
        }

        /// <summary>발 아래 밟을 수 있는 바닥까지 거리 (maxDistance 안에 없으면 +∞). 캐릭터 자신과 트리거는 제외</summary>
        float GroundDistance(Vector3 feet, float maxDistance)
        {
            if (maxDistance <= 0f) return float.PositiveInfinity;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(target.gameObject.layer));
            Rigidbody2D self = target.GetComponent<Rigidbody2D>();
            int n = Physics2D.Raycast((Vector2)feet + Vector2.up * 0.05f, Vector2.down, filter, hits, maxDistance + 0.05f);
            float best = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                Collider2D c = hits[i].collider;
                if (c == null || (self != null && c.attachedRigidbody == self)) continue;
                best = Mathf.Min(best, Mathf.Max(0f, hits[i].distance - 0.05f));
            }
            return best;
        }

        /// <summary>카메라 화면 전체가 지금 이동 영역 안에 들어가도록 중심을 맞춘다 (영역이 화면보다 좁은 축은 가운데)</summary>
        Vector2 ApplyArea(Vector2 goal)
        {
            CameraArea area = director != null ? director.CurrentArea : null;
            if (area == null) return goal;
            Rect r = area.Bounds;
            float hw = HalfWidth, hh = OrthoSize;
            goal.x = r.width <= hw * 2f ? r.center.x : Mathf.Clamp(goal.x, r.xMin + hw, r.xMax - hw);
            goal.y = r.height <= hh * 2f ? r.center.y : Mathf.Clamp(goal.y, r.yMin + hh, r.yMax - hh);
            return goal;
        }

        static float Advance(float t, float dt, float duration) => duration > 0f ? Mathf.Min(1f, t + dt / duration) : 1f;

        static float Ease(float t) => t * t * (3f - 2f * t);
    }
}
