using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Exiled
{
    /// <summary>
    /// 키 배치 저장/불러오기. 기본 키(에셋)와 바뀐 부분(오버라이드)만 PlayerPrefs 에 JSON 으로 저장.
    /// UI 와 분리해 두었으니 나중에 정식 UI(uGUI / UI Toolkit)로 바꿔도 그대로 쓰면 된다.
    /// </summary>
    public static class InputBindingStore
    {
        // v2: 기본 배치를 방향키 + Z/X/C/A/S 로 바꾸면서 예전 변경분은 버림
        // v3: S / LT 를 갈고리 대신 교체 스킬로 쓰면서 예전 변경분은 버림
        public const string PrefsKey = "Exiled.InputBindings.v3";

        public static void Load(InputActionAsset asset)
        {
            if (asset == null) return;
            string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                asset.LoadBindingOverridesFromJson(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Exiled] 저장된 키 배치를 불러오지 못해 기본값을 씁니다: " + e.Message);
                asset.RemoveAllBindingOverrides();
            }
        }

        public static void Save(InputActionAsset asset)
        {
            if (asset == null) return;
            PlayerPrefs.SetString(PrefsKey, asset.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        public static void ResetAll(InputActionAsset asset)
        {
            if (asset != null) asset.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
        }
    }
}
