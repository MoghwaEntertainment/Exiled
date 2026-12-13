using System;
using UnityEngine;

namespace Exiled
{
    /// <summary>원소. 불 = 창, 전기 = 망치</summary>
    public enum Element { None, Fire, Electric }

    public enum WeaponType { Sword, Spear, Hammer }

    [Flags]
    public enum HitFlags
    {
        None = 0,
        Charged = 1 << 0,   // 망치 차지 공격 (단단한 돌)
        Rush = 1 << 1,      // 창 돌진 (쳐내기 구조물)
        SuperJump = 1 << 2, // 망치 슈퍼 점프 (천장/벽 부수기)
        DownSlash = 1 << 3, // 점프 아래 베기 (포고)
        Skill = 1 << 4,
        Launch = 1 << 5,     // 망치 올려깨기 — 일반 적은 조건에 따라 띄움, 비행형은 스태거 bonus 배 (무너지면 추락)
        BreakBonus = 1 << 6, // 망치 분쇄격 — 스태거로 무너진 적에게 피해 bonus 배
        Shockwave = 1 << 7,  // 망치 지면강타 충격파 — 지상 적만 (공중 적 무효)
        Counter = 1 << 8,    // 검 흘려베기 성공 반격
        Pierce = 1 << 9,     // 창 꿰뚫기 — 여러 적 관통
    }

    [Flags]
    public enum HitResult
    {
        None = 0,
        Damaged = 1 << 0,
        Blocked = 1 << 1,   // 맞았지만 조건 불충족 (팅)
        Pogo = 1 << 2,      // 아래 베기 반동 허용
    }

    public struct HitInfo
    {
        public float damage;
        /// <summary>스태거 게이지 피해 (피해 × 무기별 스태거 비율 × 스킬 배율). 받는 적이 생기면 사용</summary>
        public float stagger;
        /// <summary>출혈 누적량 (타격 1회당). 받는 적이 생기면 사용</summary>
        public float bleed;
        /// <summary>조건부 배율 — BreakBonus: 무너진 적 피해, Launch: 비행형 스태거 (0 = 없음)</summary>
        public float bonus;
        /// <summary>맞은 쪽만 멈추는 시간 (초). SKILL 테이블 HitStop 열</summary>
        public float hitStop;
        public Element element;
        public HitFlags flags;
        public WeaponType weapon;
        public Vector2 direction;
        public Vector2 point;
        public GameObject source;

        public bool Has(HitFlags f) => (flags & f) != 0;
    }

    public interface IHittable
    {
        HitResult TakeHit(in HitInfo hit);
    }

    public static class WorldLinks
    {
        public static void SetActive(GameObject[] objects, bool active)
        {
            if (objects == null) return;
            foreach (var o in objects)
                if (o != null) o.SetActive(active);
        }
    }
}
