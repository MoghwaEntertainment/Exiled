using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 일시정지 · 퀵맵 UI 이미지 모음. 원본 PNG 는 Assets/UI 에 그대로 두고 이 에셋이 가리킨다.
    /// Assets/Resources/UI/PauseUiSkin.asset — 에디터가 자동으로 만들고 연결 (메뉴 Exiled > 일시정지 UI 리소스 연결).
    /// 칸이 비어 있으면 그 부분은 예전 임시 그리기로 대신한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Pause UI Skin", fileName = "PauseUiSkin")]
    public class PauseUiSkin : ScriptableObject
    {
        public const string ResourcePath = "UI/PauseUiSkin";
        /// <summary>시안 기준 화면 1672×941 → 메뉴 기준 화면 1920×1080 배율</summary>
        public const float DesignScale = 1920f / 1672f;

        [Serializable]
        public class NamedIcon
        {
            public string name;
            public Texture2D texture;
        }

        [Serializable]
        public class MonsterArt
        {
            [Tooltip("몬스터 이름 키 (LOCALIZE_CONTENTS Index, 예: 1010101)")]
            public int nameKey;
            [Tooltip("목록 아이콘 (예: Icons/Monsters/icon_monster_beetle)")]
            public Texture2D icon;
            [Tooltip("오른쪽 큰 그림 (예: Characters/monster_beetle_full)")]
            public Texture2D image;
        }

        [Header("공통")]
        public Texture2D background;        // Backgrounds/bg_pause
        public Texture2D panelFilled;       // Common/Frames/ui_panel_filled (9-slice)
        public Texture2D panelBorder;       // Common/Frames/ui_panel_border (9-slice)
        public Texture2D tabNormal;         // Common/Frames/ui_tab_normal (9-slice)
        public Texture2D tabSelected;       // Common/Frames/ui_tab_selected (9-slice)
        public Texture2D keycap;            // Common/Frames/ui_keycap (9-slice)
        public Texture2D cursorRing;        // Common/Frames/ui_cursor_ring
        public Texture2D arrowDown;         // Common/Frames/ui_arrow_down

        [Header("칸 · 줄 · 설명창")]
        public Texture2D slotNormal;        // Common/Frames/ui_slot_normal (9-slice)
        public Texture2D slotSelected;      // Common/Frames/ui_slot_selected (9-slice)
        public Texture2D rowNormal;         // Common/Frames/ui_row_normal (9-slice)
        public Texture2D rowSelected;       // Common/Frames/ui_row_selected (9-slice)
        public Texture2D circleNormal;      // Common/Frames/ui_circle_normal
        public Texture2D circleSelected;    // Common/Frames/ui_circle_selected
        public Texture2D descriptionPanel;  // Common/Frames/ui_description_panel (9-slice)
        public Texture2D divider;           // Common/Frames/ui_divider
        public Texture2D arrowLeft;         // Common/Frames/ui_arrow_left (오른쪽은 뒤집어서)
        public Texture2D close;             // Common/Frames/ui_close

        [Header("맵")]
        public Texture2D currentPosition;   // Characters/character_knight_walk (맵 탭 현위치)
        public Texture2D positionDot;       // Maps/Markers/icon_map_position (퀵맵 현위치)
        public Texture2D memoryIcon;        // Maps/Markers/icon_map_memory
        [Tooltip("기억 지점에 캡쳐를 따로 넣지 않았을 때 보여줄 그림")]
        public Texture2D defaultMemoryCapture; // Maps/memory_capture

        [Header("아이콘 — Assets/UI/Icons 전체, 파일 이름으로 찾음 (ITEM 테이블 Icon 열도 이 이름)")]
        public List<NamedIcon> icons = new List<NamedIcon>();

        [Header("몬스터 그림 — 이름 키별로 직접 지정 (몬스터 테이블이 생기기 전)")]
        public List<MonsterArt> monsters = new List<MonsterArt>();

        [Header("9-slice 테두리 (원본 PNG px). 장식이 늘어나 보이면 값을 키운다")]
        public int panelBorderPx = 44;
        [Tooltip("탭 프레임 세로 테두리")]
        public int tabBorderPx = 20;
        [Tooltip("탭 프레임 가로 테두리 (양 끝 장식)")]
        public int tabBorderXPx = 42;
        public int keycapBorderPx = 17;
        public int slotBorderPx = 42;
        public int rowNormalBorderPx = 32;
        public int rowSelectedBorderPx = 28;
        public int descriptionBorderPx = 28;
        [Tooltip("프레임 모서리(장식)를 그리는 크기 배율. 1 = 시안 비율 그대로")]
        [Range(0.3f, 1.5f)] public float frameScale = 0.75f;

        [HideInInspector, Tooltip("테두리 기본값을 바꿀 때 에셋 값도 한 번 맞추기 위한 번호")]
        public int defaultsVersion;
        public const int CurrentDefaultsVersion = 2;

        [NonSerialized] Dictionary<string, Texture2D> iconMap;
        [NonSerialized] Dictionary<int, MonsterArt> monsterMap;

        void OnEnable()
        {
            iconMap = null;
            monsterMap = null;
        }

        /// <summary>아이콘 파일 이름(확장자 없이, 예: icon_weapon_sword)으로 찾기. 없으면 null</summary>
        public Texture2D Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (iconMap == null)
            {
                iconMap = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
                foreach (NamedIcon i in icons)
                    if (i != null && i.texture != null && !string.IsNullOrEmpty(i.name) && !iconMap.ContainsKey(i.name)) iconMap.Add(i.name, i.texture);
            }
            return iconMap.TryGetValue(name.Trim(), out Texture2D t) ? t : null;
        }

        public MonsterArt Monster(int nameKey)
        {
            if (monsterMap == null)
            {
                monsterMap = new Dictionary<int, MonsterArt>();
                foreach (MonsterArt m in monsters)
                    if (m != null && !monsterMap.ContainsKey(m.nameKey)) monsterMap.Add(m.nameKey, m);
            }
            return monsterMap.TryGetValue(nameKey, out MonsterArt art) ? art : null;
        }

        static PauseUiSkin cached;
        static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            cached = null;
            loaded = false;
        }

        /// <summary>없으면 null (예전 임시 그리기로)</summary>
        public static PauseUiSkin Current
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    cached = Resources.Load<PauseUiSkin>(ResourcePath);
                }
                return cached;
            }
        }
    }
}
