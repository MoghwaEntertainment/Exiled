using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 게임 공통 수치 (몬스터 감지 · 어그로, 타격감 등). 캐릭터 조작 수치는 PlayerMovementStats · PlayerCombatStats (ActionConfig).
    /// 값의 원본은 Assets/Table/GameConfig.xlsm (GameConfig 시트). 엑셀에서 고치고 저장하면 이 에셋에 자동 반영된다.
    /// 테이블에 키가 없으면 에셋 값(아래 기본값)을 그대로 쓴다 (반영 때 '테이블에 없는 키' 경고로 목록이 보임).
    /// 몬스터마다 다르게 둘 값(눈 높이, 이동 속도, 점프 여부 등)은 여기가 아니라 이후 몬스터 테이블에 둔다.
    /// 거리는 m, 시간은 초. 스폰 기준 거리는 몬스터의 스폰 위치에서 잰다.
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Game Config Stats", fileName = "GameConfigStats")]
    public class GameConfigStats : ScriptableObject
    {
        public const string AssetPath = "Assets/Resources/Tables/GameConfigStats.asset";
        const string ResourcePath = "Tables/GameConfigStats";

        static GameConfigStats instance;

        /// <summary>어디서든 쓰는 공통 수치. 에셋이 없으면 기본값으로 만든 임시 인스턴스</summary>
        public static GameConfigStats Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = Resources.Load<GameConfigStats>(ResourcePath);
                    if (instance == null) instance = CreateInstance<GameConfigStats>();
                }
                return instance;
            }
        }

        [Header("몬스터 감지 — 시야 (바라보는 쪽 / 등 뒤 + 시야 레이)")]
        [Tooltip("바라보는 쪽 감지 거리 (m)")]
        [TableKey("Aggro_SightFront")] public float sightFront = 10f;
        [Tooltip("등 뒤 감지 거리 (m)")]
        [TableKey("Aggro_SightBack")] public float sightBack = 5f;
        [Tooltip("시야 레이 검사 주기 (초)")]
        [TableKey("Aggro_SightInterval")] public float sightInterval = 0.1f;

        [Header("추적 · 수색")]
        [Tooltip("플레이어와 이 거리 이상 벌어지면 추격을 멈추고 복귀 (m). 감지 거리보다 길게 둬서 경계선에서 전투 ↔ 복귀가 반복되지 않게 함")]
        [TableKey("Aggro_LoseDistance")] public float loseDistance = 12f;
        [Tooltip("시야를 놓치면 마지막으로 본 위치까지 가서 이 시간 동안 수색 (초). 그 위치가 이동 한계(leashMaxDistance) 밖이면 한계 지점에서 수색")]
        [TableKey("Aggro_SearchTime")] public float searchTime = 10f;

        [Header("스폰 기준 이동 한계 · 경계 · 복귀")]
        [Tooltip("스폰에서 이 거리부터 천천히 이동 (m)")]
        [TableKey("Aggro_LeashSlowDistance")] public float leashSlowDistance = 15f;
        [Tooltip("스폰에서 이 거리 이상은 가지 않음 (m)")]
        [TableKey("Aggro_LeashMaxDistance")] public float leashMaxDistance = 20f;
        [Tooltip("감속 구간 이동 속도 배율 (테이블 RATE: 100000 = 1배)")]
        [TableKey("Aggro_LeashSlowSpeedRate")] public float leashSlowSpeedRate = 0.5f;
        [Tooltip("이동 한계 · 더 갈 수 없는 발판에서 플레이어를 바라보며 경계하는 시간 (초)")]
        [TableKey("Aggro_AlertTime")] public float alertTime = 10f;
        [Tooltip("복귀 이동 속도 배율 (테이블 RATE: 100000 = 1배)")]
        [TableKey("Aggro_ReturnSpeedRate")] public float returnSpeedRate = 0.5f;

        [Header("플레이어 피격 (PlayerHurt)")]
        [Tooltip("넉백 거리, 맞은 반대쪽으로 (m)")]
        [TableKey("Hurt_KnockbackDistance")] public float hurtKnockbackDistance = 1f;
        [Tooltip("경직 (초). 히트스톱 뒤, 이 동안 넉백되고 입력 · 공격 불가")]
        [TableKey("Hurt_StunTime")] public float hurtStunTime = 0.15f;
        [Tooltip("무적 (초). 맞은 순간부터, 깜빡임")]
        [TableKey("Hurt_InvincibleTime")] public float hurtInvincibleTime = 1f;

        [Header("몬스터 무너짐 (스태거 누적이 MONSTER Stagger_Endurance 도달)")]
        [Tooltip("무너진 동안 행동 불가 (초). 쓰던 스킬 취소, 비행형은 추락, 갑옷 파괴")]
        [TableKey("Stagger_BreakTime")] public float staggerBreakTime = 2f;

        [Header("타격감 — 히트스톱 (맞은 캐릭터만 움직임 정지)")]
        [Tooltip("플레이어가 맞았을 때 플레이어만 정지 (초). 적이 맞을 때 정지는 공격마다 SKILL 테이블 HitStop 열. 몬스터 공격 행이 생기면 이 값도 그쪽으로 옮김")]
        [TableKey("HitStop_PlayerHurt")] public float hitStopPlayerHurt = 0.01f;
    }
}
