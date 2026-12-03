using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    // 몬스터 정보 탭 (기획서 9p)
    //  필터 ▾ : 스테이지 순(기본, 내부 몬스터 인덱스) / 이름 순 — 선택하면 목록 (뎁스 2)
    //  목록: 아이콘 + 이름 / 몬스터 이미지 / 로어
    //  몬스터 목록은 LOCALIZE_CONTENTS 의 몬스터 이름 키(1xxxxx01)에서 만든다. 로어 키 = 이름 키 + 1 (없으면 '-')
    public partial class PauseMenu
    {
        const int MonsterCols = 2, MonsterRows = 12;
        static readonly UiKey[] SortNames = { UiText.SortStage, UiText.SortName };

        struct MonsterEntry
        {
            public int key;
            public string name;
        }

        readonly List<MonsterEntry> monsters = new List<MonsterEntry>();
        int monsterSort;          // 0 스테이지 순, 1 이름 순
        int monsterCursor;
        bool monsterOnFilter;
        bool filterOpen;
        int filterCursor;

        static bool IsMonsterNameKey(int key) => key >= 1000000 && key < 2000000 && key % 100 == 1;

        void RefreshMonsters()
        {
            int selected = monsterCursor >= 0 && monsterCursor < monsters.Count ? monsters[monsterCursor].key : 0;
            monsters.Clear();
            foreach (int key in Localize.Keys)
            {
                if (!IsMonsterNameKey(key)) continue;
                if (inventory != null && !inventory.HasSeenMonster(key)) continue;
                monsters.Add(new MonsterEntry { key = key, name = Localize.Get(key, "#" + key) });
            }
            if (monsterSort == 1)
                monsters.Sort((a, b) =>
                {
                    int c = string.CompareOrdinal(a.name, b.name);
                    return c != 0 ? c : a.key.CompareTo(b.key);
                });
            else
                monsters.Sort((a, b) => a.key.CompareTo(b.key));

            monsterCursor = 0;
            for (int i = 0; i < monsters.Count; i++)
                if (monsters[i].key == selected) monsterCursor = i;
        }

        void UpdateMonsters(Vector2Int nav, bool submit, ref bool cancel)
        {
            if (filterOpen)
            {
                if (cancel)
                {
                    filterOpen = false;
                    cancel = false;
                    return;
                }
                if (nav.y != 0) filterCursor = Mathf.Clamp(filterCursor - nav.y, 0, SortNames.Length - 1);
                if (submit)
                {
                    monsterSort = filterCursor;
                    filterOpen = false;
                    RefreshMonsters();
                }
                return;
            }

            if (monsterOnFilter)
            {
                if (submit)
                {
                    filterOpen = true;
                    filterCursor = monsterSort;
                }
                else if (nav.y < 0 && monsters.Count > 0) monsterOnFilter = false;
                return;
            }

            int n = monsters.Count;
            if (n == 0)
            {
                monsterOnFilter = true;
                return;
            }
            // 시안 배치는 한 줄 목록(쪽당 6개) — 좌우 = 쪽 넘기기
            int cols = UseSkinFrames ? 1 : MonsterCols;
            if (nav.x != 0)
            {
                int step = cols == 1 ? SkinMonsterRows : 1;
                monsterCursor = Mathf.Clamp(monsterCursor + nav.x * step, 0, n - 1);
            }
            if (nav.y > 0)
            {
                if (monsterCursor - cols >= 0) monsterCursor -= cols;
                else monsterOnFilter = true;
            }
            else if (nav.y < 0)
            {
                if (monsterCursor + cols < n) monsterCursor += cols;
                else if (monsterCursor / cols < (n - 1) / cols) monsterCursor = n - 1;
            }
        }

        void DrawMonsters()
        {
            if (UseSkinFrames)
            {
                DrawMonstersSkinned();
                return;
            }

            // 목록
            int perPage = MonsterCols * MonsterRows;
            int page = monsters.Count > 0 ? monsterCursor / perPage : 0;
            if (monsters.Count == 0)
                Label(V(60f, 210f, 860f, 120f), UiText.Empty.Text, 24, SubText, TextAnchor.MiddleCenter);
            for (int k = 0; k < perPage; k++)
            {
                int i = page * perPage + k;
                if (i >= monsters.Count) break;
                float x = 60f + (k % MonsterCols) * 434f, y = 204f + (k / MonsterCols) * 64f;
                Rect r = V(x, y, 422f, 56f);
                Fill(r, CellColor);
                Fill(V(x + 8f, y + 8f, 40f, 40f), new Color(1f, 1f, 1f, 0.15f)); // 몬스터 아이콘 자리
                Label(V(x + 60f, y, 350f, 56f), monsters[i].name, 21, TextColor);
                if (!monsterOnFilter && !filterOpen && i == monsterCursor) DrawCursor(r);
            }
            if (monsters.Count > perPage)
                Label(V(60f, 976f, 856f, 30f), (page + 1) + " / " + ((monsters.Count - 1) / perPage + 1), 20, SubText, TextAnchor.MiddleRight);

            // 필터 (목록 위에 겹쳐 열리도록 목록 다음에 그림)
            Rect filter = V(60f, 124f, 420f, 60f);
            Fill(filter, CellColor);
            Label(V(80f, 124f, 380f, 60f), UiText.Filter.Text + "  ▾   " + SortNames[monsterSort].Text, 22, TextColor);
            if (monsterOnFilter && !filterOpen) DrawCursor(filter);
            if (filterOpen)
            {
                for (int i = 0; i < SortNames.Length; i++)
                {
                    Rect r = V(60f, 190f + i * 60f, 420f, 56f);
                    Fill(r, new Color(0.2f, 0.23f, 0.3f, 1f));
                    Label(V(80f, 190f + i * 60f, 380f, 56f), SortNames[i].Text, 22, i == monsterSort ? Accent : TextColor);
                    if (i == filterCursor) DrawCursor(r);
                }
            }

            // 몬스터 이미지 · 로어
            Fill(V(960f, 124f, 900f, 926f), SectionColor);
            if (monsters.Count == 0) return;
            MonsterEntry cur = monsters[Mathf.Clamp(monsterCursor, 0, monsters.Count - 1)];
            Fill(V(1000f, 160f, 820f, 460f), CellColor); // 몬스터 이미지 자리
            Label(V(1000f, 160f, 820f, 460f), cur.name, 40, new Color(1f, 1f, 1f, 0.12f), TextAnchor.MiddleCenter, true);
            Label(V(1000f, 640f, 820f, 54f), cur.name, 32, TextColor, TextAnchor.MiddleLeft, true);
            Fill(V(1000f, 700f, 820f, 2f), Line);
            string lore = Localize.Has(cur.key + 1) ? Localize.Get(cur.key + 1) : "-";
            Label(V(1000f, 718f, 820f, 310f), lore, 24, SubText, TextAnchor.UpperLeft, false, true);
        }
    }
}
