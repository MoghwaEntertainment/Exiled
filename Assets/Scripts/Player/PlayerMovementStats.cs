using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 이동 수치. 1 유닛 = 1m. 플레이 중에 바꿔도 에셋이라 값이 유지된다 (튜닝용).
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Player Movement Stats", fileName = "PlayerMovementStats")]
    public class PlayerMovementStats : ScriptableObject
    {
        [Header("이동 (m/s)")]
        public float walkSpeed = 3f;
        public float runSpeed = 6f;
        [Tooltip("0 ~ 최고속(달리기)까지 걸리는 시간. 관성 없음 ~ 아주 조금")]
        public float groundAccelTime = 0.03f;
        public float groundDecelTime = 0.02f;
        public float airAccelTime = 0.05f;
        public float airDecelTime = 0.06f;
        [Tooltip("지상 대시 후 대시 버튼을 계속 누르고 있으면 달리기 유지 (실크송 방식)")]
        public bool runWhileDashHeld = true;

        [Header("점프 (홀드)")]
        [Tooltip("끝까지 눌렀을 때 발 기준 상승 높이")]
        public float maxJumpHeight = 3.5f;
        [Tooltip("최고점까지 걸리는 시간 → 중력이 여기서 계산됨")]
        public float timeToApex = 0.4f;
        [Tooltip("버튼을 떼면 남은 상승 높이를 이 값으로 자름")]
        public float jumpReleaseRiseCap = 0.35f;
        public float fallGravityMultiplier = 1.6f;
        public float maxFallSpeed = 20f;
        public float coyoteTime = 0.1f;
        public float jumpBufferTime = 0.12f;

        [Header("이단 점프")]
        public float doubleJumpHeight = 2.8f;
        public int airJumps = 1;

        [Header("대시 (지상) - 직선")]
        public float dashDistance = 4f;
        public float dashSpeed = 20f;
        public float dashCooldown = 0.25f;

        [Header("공중 대시 - 직선 후 짧은 여운")]
        [Tooltip("중력 없이 완전 직선으로 가는 거리 (2.5 ~ 3)")]
        public float airDashStraightDistance = 2.75f;
        [Tooltip("직선 이후 감속하며 더 가는 거리")]
        public float airDashCarryDistance = 1f;
        public bool airDashCarryUsesGravity = true;
        public int airDashes = 1;

        [Header("벽타기 (슬라이드 + 벽 점프)")]
        public float wallSlideSpeed = 3f;
        public float wallJumpHeight = 2.6f;
        public float wallJumpHorizontalSpeed = 6f;
        [Tooltip("벽 점프 직후 수평 입력 무시 시간")]
        public float wallJumpControlLockTime = 0.13f;
        public float wallCoyoteTime = 0.08f;

        [Header("갈고리")]
        public float grappleRange = 8f;
        public float grappleHookSpeed = 60f;
        public float grapplePullSpeed = 22f;
        public float grappleArriveDistance = 0.6f;
        [Tooltip("도착 시 위로 튕겨 오르는 높이")]
        public float grappleEndUpBoostHeight = 1.2f;
        public float grappleMaxDuration = 1.2f;
        public bool grappleResetsAirMoves = true;

        [Header("포고 (점프 아래 베기 반동)")]
        public float pogoHeight = 2.4f;
        [Tooltip("포고 시 이단 점프/공중 대시/공중 돌진 회복")]
        public bool pogoResetsAirMoves = true;

        [Header("창 돌진 - 완전 직선")]
        public float rushDistance = 6f;
        public float rushSpeed = 24f;
        [Tooltip("공중에서 쓸 수 있는 횟수 (착지 시 회복)")]
        public int rushAirUses = 1;

        [Header("망치 슈퍼 점프")]
        public float superJumpHeight = 8f;
        [Tooltip("바닥 내려찍는 짧은 정지")]
        public float superJumpWindup = 0.12f;

        [Header("위험 지형 (가시)")]
        public float hazardRespawnFreeze = 0.35f;

        /// <summary>점프 높이/시간에서 유도한 중력 가속도</summary>
        public float Gravity => 2f * maxJumpHeight / (timeToApex * timeToApex);
    }
}
