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
