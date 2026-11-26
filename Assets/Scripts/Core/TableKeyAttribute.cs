using System;

namespace Exiled
{
    /// <summary>
    /// 데이터 테이블(Assets/Table/ActionConfig.xlsm, GameConfig 시트)의 Index 키와 연결되는 필드.
    /// AttackDefinition 같은 묶음 필드에서는 키가 접두어로 쓰이고, 하위 값은
    /// _OffsetX / _OffsetY / _SizeX / _SizeY / _ActiveTime / _Cooldown / _Damage 가 붙는다.
    /// 값은 에디터에서 테이블 → 에셋으로만 흐른다 (ActionConfigImporter).
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TableKeyAttribute : Attribute
    {
        public string Key { get; }

        public TableKeyAttribute(string key)
        {
            Key = key;
        }
    }
}
