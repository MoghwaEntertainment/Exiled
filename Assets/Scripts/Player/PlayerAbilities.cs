using UnityEngine;

namespace Exiled
{
    public enum AbilityType { DoubleJump, AirDash, WallClimb, Grapple, Spear, Hammer, SuperJump }

    /// <summary>
    /// 능력 해금 상태. 길막 테스트할 때 체크를 끄고 켜보면 된다.
    ///   높은 길            → 이단 점프
    ///   먼 거리 플랫폼      → 공중 대시
    ///   가시               → 점프 아래 베기 (기본 능력)
    ///   나무               → 창 (불)
    ///   쳐내기 구조물       → 창 돌진
    ///   단단한 돌 / 전력    → 둔기 (파쇄 / 전기)
    ///   천장 / 아주 높은 곳 → 검 슈퍼 점프
    /// </summary>
    public class PlayerAbilities : MonoBehaviour
    {
        public bool doubleJump = true;
        public bool airDash = true;
        public bool wallClimb = true;
        public bool grapple = true;
        [Tooltip("창: ←→ + 스킬 (돌진, 불)")]
        public bool spear = true;
        [Tooltip("둔기: 스킬 홀드 (파쇄, 전기)")]
        public bool hammer = true;
        [Tooltip("검: ↑ + 스킬 (슈퍼 점프)")]
        public bool superJump = true;

        public bool Has(AbilityType type)
        {
            switch (type)
            {
                case AbilityType.DoubleJump: return doubleJump;
                case AbilityType.AirDash: return airDash;
                case AbilityType.WallClimb: return wallClimb;
                case AbilityType.Grapple: return grapple;
                case AbilityType.Spear: return spear;
                case AbilityType.Hammer: return hammer;
                case AbilityType.SuperJump: return superJump;
            }
            return false;
        }

        public void Unlock(AbilityType type)
        {
            switch (type)
            {
                case AbilityType.DoubleJump: doubleJump = true; break;
                case AbilityType.AirDash: airDash = true; break;
                case AbilityType.WallClimb: wallClimb = true; break;
                case AbilityType.Grapple: grapple = true; break;
                case AbilityType.Spear: spear = true; break;
                case AbilityType.Hammer: hammer = true; break;
                case AbilityType.SuperJump: superJump = true; break;
            }
        }
    }
}
