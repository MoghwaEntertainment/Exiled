using System;

namespace Exiled
{
    /// <summary>
    /// SKILL 테이블(Assets/Table/SKILL.xlsm, SKILL 시트)의 행과 연결되는 필드. 값은 에디터에서 테이블 → 에셋으로만 흐른다 (SkillTableImporter).
    ///   AttackDefinition 필드 + 열 이름 없음 → 그 행의 Offset_X / Offset_Y / Size_X / Size_Y / Active_Time / Cooldown / Motion_Value(피해) / HitStop
    ///   숫자 필드 + 열 이름 → 그 행의 그 열 값 (예: [SkillKey("SKILL_SWORD_LUNGE", "Move_Distance")])
    /// 10만분율 열(Motion_Value, *_Rate)은 100000 = 1 로 바꿔 넣는다.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SkillKeyAttribute : Attribute
    {
        public string Index { get; }
        public string Column { get; }

        public SkillKeyAttribute(string index, string column = null)
        {
            Index = index;
            Column = column;
        }
    }
}
