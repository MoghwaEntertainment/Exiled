using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 이동 바람 이펙트 — 대시 · 이단 점프 때 몸 주변에 바람 (그림: Resources/Vfx/Move/)
    ///   대시(지상 · 공중) 시작: Move_Dash_Start (그 자리에 남음, 몸 뒤로 밀린 공기) + 땅이면 Move_Dash_Dust (발밑 먼지)
    ///   대시 중: Move_Dash_Trail (몸을 감싸는 바람 · 뒤로 흐르는 줄, 대시가 끝나면 사라짐)
    ///   이단 점프: Move_DoubleJump (발밑에 퍼지는 바람 고리 · 아래로 밀린 바람, 그 자리에 남음) + Move_DoubleJump_Swirl (몸을 도는 바람)
    /// </summary>
    [DefaultExecutionOrder(55)]
    public class PlayerMoveVfx : MonoBehaviour
    {
        public PlayerController controller;
        public bool show = true;
        [Tooltip("지상 대시 때 발밑 먼지")]
        public bool dashDust = true;
        [Range(0f, 1f)] public float opacity = 0.9f;
        [Tooltip("대시 바람의 그리기 순서 (캐릭터 12 보다 작으면 몸 뒤)")]
        public int dashOrder = 11;
        [Tooltip("이단 점프 바람 · 먼지의 그리기 순서")]
        public int frontOrder = 13;

        bool wasDashing;
        int lastAirJumps;

        void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
        }

        void Update()
        {
            if (controller == null) return;
            bool dashing = controller.IsDashing;
            if (dashing && !wasDashing && show) OnDash();
            wasDashing = dashing;

            bool grounded = controller.IsGrounded;
            int jumps = controller.AirJumpsUsed;
            if (!grounded && jumps > lastAirJumps && show) OnDoubleJump();
            lastAirJumps = grounded ? 0 : jumps;
        }

        Color Tint => new Color(1f, 1f, 1f, opacity);

        void OnDash()
        {
            int dir = controller.Facing >= 0 ? 1 : -1;
            Vector2 feet = transform.position;
            float h = controller.BodyHeight;
            Vfx.Play(new VfxSpec
            {
                name = "Move_Dash_Start", position = feet + new Vector2(-0.35f * dir, h * 0.53f), facing = dir,
                sortingOrder = dashOrder, tint = Tint,
            });
            if (dashDust && controller.IsGrounded)
                Vfx.Play(new VfxSpec
                {
                    name = "Move_Dash_Dust", position = feet + new Vector2(-0.1f * dir, 0f), ground = true, facing = dir,
                    sortingOrder = frontOrder, tint = Tint,
                });
            PlayerController pc = controller;
            Vfx.Play(new VfxSpec
            {
                name = "Move_Dash_Trail", follow = transform, position = new Vector2(-0.35f, h * 0.5f), facing = dir,
                alive = () => pc != null && pc.IsDashing, sortingOrder = dashOrder, tint = Tint,
            });
        }

        void OnDoubleJump()
        {
            int dir = controller.Facing >= 0 ? 1 : -1;
            Vector2 feet = transform.position;
            Vfx.Play(new VfxSpec
            {
                name = "Move_DoubleJump", position = feet + new Vector2(0f, -0.15f), facing = dir,
                sortingOrder = frontOrder, tint = Tint,
            });
            Vfx.Play(new VfxSpec
            {
                name = "Move_DoubleJump_Swirl", follow = transform, position = new Vector2(0f, controller.BodyHeight * 0.5f), facing = dir,
                sortingOrder = frontOrder, tint = Tint,
            });
        }
    }
}
