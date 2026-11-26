using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 트리거 상태 (Trigger_Index → TRUE / FALSE). 아레나 클리어 같은 조건이 TRUE 를 켠다.
    /// 지금은 런타임에만 있고 저장하지 않는다.
    /// </summary>
    public static class GameTriggers
    {
        static readonly HashSet<string> on = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>(인덱스, 새 값)</summary>
        public static event Action<string, bool> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            on.Clear();
            Changed = null;
        }

        /// <summary>비어 있거나 "0" 이면 트리거 없음</summary>
        public static bool IsSet(string index) => !string.IsNullOrEmpty(index) && index != "0";

        public static bool Get(string index) => IsSet(index) && on.Contains(index);

        public static void Set(string index, bool value)
        {
            if (!IsSet(index)) return;
            bool changed = value ? on.Add(index) : on.Remove(index);
            if (changed) Changed?.Invoke(index, value);
        }

        public static void ClearAll()
        {
            if (on.Count == 0) return;
            var list = new List<string>(on);
            on.Clear();
            foreach (string index in list) Changed?.Invoke(index, false);
        }
    }
}
