using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 이동 수치. 1 유닛 = 1m.
    /// 값의 원본은 Assets/Table/ActionConfig.xlsm (ActionConfig 시트, [TableKey]). 엑셀에서 고치고 저장하면 이 에셋에 자동 반영된다.
    /// 창 돌진 · 슈퍼 점프의 거리 · 속도 · 준비 시간은 스킬 행에 있다: Assets/Table/SKILL.xlsm ([SkillKey]).
    /// 인스펙터에서 바꾼 값은 다음 반영 때 테이블 값으로 덮인다.
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Player Movement Stats", fileName = "PlayerMovementStats")]
    public class PlayerMovementStats : ScriptableObject
    {
        [Header("이동 (m/s)")]
        [TableKey("Move_WalkSpeed")] public float walkSpeed = 3f;
        [TableKey("Move_RunSpeed")] public float runSpeed = 6f;
        [Tooltip("0 ~ 최고속(달리기)까지 걸리는 시간. 관성 없음 ~ 아주 조금")]
        [TableKey("Move_GroundAccelTime")] public float groundAccelTime = 0.03f;
        [TableKey("Move_GroundDecelTime")] public float groundDecelTime = 0.02f;
        [TableKey("Move_AirAccelTime")] public float airAccelTime = 0.05f;
        [TableKey("Move_AirDecelTime")] public float airDecelTime = 0.06f;
        [Tooltip("돌진(지상 · 공중) 후 돌진 버튼을 계속 누르고 있으면 달리기 (실크송 방식). 방향키 없이도 보는 방향으로 달리고, 공중 돌진 후 낙하 중에도 달리기 속도 유지. 끄면 달리기 없음")]
        [TableKey("Move_RunWhileDashHeld")] public bool runWhileDashHeld = true;

        [Header("점프 (홀드)")]
        [Tooltip("끝까지 눌렀을 때 발 기준 상승 높이")]
        [TableKey("Jump_MaxHeight")] public float maxJumpHeight = 3.5f;
        [Tooltip("최고점까지 걸리는 시간 → 중력이 여기서 계산됨")]
        [TableKey("Jump_TimeToApex")] public float timeToApex = 0.4f;
        [Tooltip("버튼을 떼면 남은 상승 높이를 이 값으로 자름")]
        [TableKey("Jump_ReleaseRiseCap")] public float jumpReleaseRiseCap = 0.35f;
        [TableKey("Jump_FallGravityMultiplier")] public float fallGravityMultiplier = 1.6f;
        [TableKey("Jump_MaxFallSpeed")] public float maxFallSpeed = 20f;
        [TableKey("Jump_CoyoteTime")] public float coyoteTime = 0.1f;
        [TableKey("Jump_BufferTime")] public float jumpBufferTime = 0.12f;

        [Header("이단 점프")]
        [TableKey("DoubleJump_Height")] public float doubleJumpHeight = 2.8f;
        [TableKey("DoubleJump_Count")] public int airJumps = 1;

        [Header("대시 (지상) - 직선")]
        [TableKey("Dash_Distance")] public float dashDistance = 4f;
        [TableKey("Dash_Speed")] public float dashSpeed = 20f;
        [TableKey("Dash_Cooldown")] public float dashCooldown = 0.25f;

        [Header("공중 대시 (공중에서 돌진 키) - 직선 후 하강")]
        [Tooltip("중력 없이 완전 직선으로 가는 거리")]
        [TableKey("AirDash_StraightDistance")] public float airDashStraightDistance = 2f;
        [Tooltip("직선 이후 하강하며 더 가는 거리 (총 거리 = 직선 + 여운)")]
        [TableKey("AirDash_CarryDistance")] public float airDashCarryDistance = 2f;
        [TableKey("AirDash_CarryUsesGravity")] public bool airDashCarryUsesGravity = true;
        [Tooltip("켜면 여운 구간에서 이동 속도까지 감속, 끄면 돌진 속도 그대로 떨어짐")]
        [TableKey("AirDash_CarryDecelerates")] public bool airDashCarryDecelerates = false;
        [TableKey("AirDash_Count")] public int airDashes = 1;

        [Header("벽타기 (슬라이드 + 벽 점프)")]
        [TableKey("Wall_SlideSpeed")] public float wallSlideSpeed = 3f;
        [TableKey("Wall_JumpHeight")] public float wallJumpHeight = 2.6f;
        [TableKey("Wall_JumpHorizontalSpeed")] public float wallJumpHorizontalSpeed = 6f;
        [Tooltip("벽 점프 직후 수평 입력 무시 시간")]
        [TableKey("Wall_JumpControlLockTime")] public float wallJumpControlLockTime = 0.13f;
        [TableKey("Wall_CoyoteTime")] public float wallCoyoteTime = 0.08f;

        [Header("갈고리")]
        [TableKey("Grapple_Range")] public float grappleRange = 8f;
        [TableKey("Grapple_HookSpeed")] public float grappleHookSpeed = 60f;
        [TableKey("Grapple_PullSpeed")] public float grapplePullSpeed = 22f;
        [TableKey("Grapple_ArriveDistance")] public float grappleArriveDistance = 0.6f;
        [Tooltip("도착 시 위로 튕겨 오르는 높이")]
        [TableKey("Grapple_EndBoostHeight")] public float grappleEndUpBoostHeight = 1.2f;
        [TableKey("Grapple_MaxDuration")] public float grappleMaxDuration = 1.2f;
        [TableKey("Grapple_ResetsAirMoves")] public bool grappleResetsAirMoves = true;

        [Header("포고 (점프 아래 베기 반동)")]
        [TableKey("Pogo_Height")] public float pogoHeight = 2.4f;
        [Tooltip("포고 시 이단 점프/공중 대시/공중 돌진 회복")]
        [TableKey("Pogo_ResetsAirMoves")] public bool pogoResetsAirMoves = true;

        [Header("창 돌진 - 완전 직선")]
        [SkillKey("SWAP_SPEAR_RUSH", "Move_Distance")] public float rushDistance = 6f;
        [SkillKey("SWAP_SPEAR_RUSH", "Move_Speed")] public float rushSpeed = 24f;
        [Tooltip("공중에서 쓸 수 있는 횟수 (착지 시 회복)")]
        [TableKey("Rush_AirCount")] public int rushAirUses = 1;

        [Header("슈퍼 점프 (검)")]
        [SkillKey("SWAP_SUPER_JUMP", "Move_Distance")] public float superJumpHeight = 8f;
        [Tooltip("바닥 내려찍는 짧은 정지")]
        [SkillKey("SWAP_SUPER_JUMP", "Hit_Time")] public float superJumpWindup = 0.12f;

        [Header("위험 지형 (가시)")]
        [TableKey("Hazard_RespawnFreeze")] public float hazardRespawnFreeze = 0.35f;

        /// <summary>점프 높이/시간에서 유도한 중력 가속도</summary>
        public float Gravity => 2f * maxJumpHeight / (timeToApex * timeToApex);
    }
}
