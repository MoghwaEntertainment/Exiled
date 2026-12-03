using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    // 시안 배치 (Assets/UI/Layouts/ui_pause_*.json 좌표, 기준 1672×941 → D() 로 변환)
    //  리소스(PauseUiSkin)의 칸 · 줄 · 판 · 설명창 프레임이 다 있을 때만 쓰고, 없으면 각 탭의 예전 임시 배치로 그린다
    public partial class PauseMenu
    {
        const int SkinMonsterRows = 6;
        const int SkinRelicPerPage = 8;   // 4 × 2
        const int SkinInvPerPage = 16;    // 4 × 4
        static readonly Color DimSkinIcon = new Color(1f, 1f, 1f, 0.28f);
        static readonly Color TableLine = new Color(0.933f, 0.894f, 0.82f, 0.35f);

        // ───────────────────────── 캐릭터 스탯 (ui_pause_stat.json) ─────────────────────────

        void DrawStatsSkinned()
        {
            PauseUiSkin skin = Skin;
            WeaponType equipped = EquippedWeapon;

            // ── 장비
            SkinPanel(D(60f, 160f, 795f, 725f));
            Text(D(100f, 180f, 300f, 46f), UiText.Equipment.Text, 34f, TextAnchor.MiddleLeft, true);
            Text(D(95f, 238f, 725f, 40f), UiText.WeaponUpgrade.Text, 28f, TextAnchor.MiddleCenter);

            for (int i = 0; i < WeaponOrder.Length; i++)
            {
                WeaponType w = WeaponOrder[i];
                float x = 100f + 255f * i;
                Rect cell = D(x, 290f, 225f, 172f);
                SkinSlot(cell, statsRow == 0 && statsCol == i);
                if (w == equipped) Fill(D(x + 12f, 302f, 201f, 148f), EquippedBg); // 장착 중인 무기 = 옅은 배경
                Icon(D(x + 35f, 300f, 155f, 150f), WeaponIcon(w), Color.white);

                for (int k = 0; k < SkillSlots; k++)
                {
                    float sx = x + 56f * k;
                    SkinSlot(D(sx, 473f, 53f, 56f), statsRow == 1 && statsCol == i * SkillSlots + k);
                    Texture2D icon = SkillIcon(w, k);
                    bool has = HasSkill(w, k);
                    if (icon != null) Icon(D(sx + 5f, 479f, 43f, 44f), icon, has ? Color.white : DimSkinIcon);
                    else if (has) Icon(D(sx + 5f, 479f, 43f, 44f), WeaponIcon(w), Accent);
                }
            }

            // 설명란: 평소 = 장착 중인 무기, 무기 · 스킬에 커서 + 선택 = 그 설명
            SkinDescription(D(85f, 550f, 745f, 126f));
            GetStatsDescription(equipped, out string title, out string body);
            Text(D(115f, 564f, 685f, 36f), title, 28f, TextAnchor.MiddleCenter, true);
            Text(D(125f, 604f, 665f, 62f), body, 24f, TextAnchor.UpperCenter, false, true);

            Text(D(95f, 688f, 720f, 40f), UiText.Relic.Text, 28f, TextAnchor.MiddleCenter);
            for (int i = 0; i < PlayerInventory.RelicSlotCount; i++)
            {
                float x = 100f + 178f * i;
                bool selected = (statsRow == 2 && statsCol == i) || (relicWindowOpen && relicSlot == i);
                Texture2D frame = selected && skin.circleSelected != null ? skin.circleSelected : skin.circleNormal;
                if (frame != null) Icon(D(x, 738f, 150f, 140f), frame, Color.white);
                else SkinSlot(D(x + 5f, 738f, 140f, 140f), selected);
                int index = inventory != null ? inventory.RelicAt(i) : 0;
                ItemTable.Item relic = index != 0 && GameTables.Items != null ? GameTables.Items.Find(index) : null;
                if (relic != null) Icon(D(x + 33f, 766f, 84f, 84f), ItemIcon(relic), Color.white);
            }

            // ── 능력 (유물 선택창이 열리면 이 자리에)
            if (relicWindowOpen)
            {
                DrawRelicWindowSkinned();
                return;
            }
            SkinPanel(D(888f, 160f, 728f, 725f));
            Text(D(928f, 180f, 300f, 46f), UiText.Abilities.Text, 34f, TextAnchor.MiddleLeft, true);

            // 체력 강화 (하트) 5 × 2 · 의지 강화 (불꽃) 5 × 2
            Texture2D heart = Or(SkinIcon("icon_stat_hp"), LoadIcon("heart"));
            Texture2D will = Or(SkinIcon("icon_stat_fp"), LoadIcon("brain"));
            int vigor = inventory != null ? inventory.VigorCount : 0;
            int full = inventory != null ? inventory.WillFull : 0;
            int partial = inventory != null ? inventory.WillPartialShards : 0;
            for (int i = 0; i < 10; i++)
            {
                float y = 280f + 65f * (i / 5);
                Icon(D(932f + 52f * (i % 5), y, 47f, 53f), heart, i < vigor ? Color.white : DimSkinIcon);

                Rect r = D(1287f + 53f * (i % 5), y, 47f, 53f);
                if (i < full) Icon(r, will, Color.white);
                else
                {
                    Icon(r, will, DimSkinIcon);
                    // 조각 그림이 아직 없어서 모은 조각만큼 진하게 (1/3, 2/3)
                    if (i == full && partial > 0) Icon(r, will, new Color(1f, 1f, 1f, partial / (float)PlayerInventory.ShardsPerWill));
                }
            }

            // 레벨업
            for (int i = 0; i < WeaponOrder.Length; i++)
            {
                float x = 930f + 218f * i;
                Icon(D(x, 439f, 56f, 70f), WeaponIcon(WeaponOrder[i]), Color.white);
                int level = inventory != null ? inventory.LevelOf(WeaponOrder[i]) : 0;
                Text(D(x + 64f, 449f, 120f, 50f), "× " + level, 28f);
            }

            // 어빌리티 표 (장착 무기 기준)
            ItemTable.Item weapon = WeaponItem(equipped);
            ItemTable.EquipStats stats = weapon != null && GameTables.Items != null ? GameTables.Items.StatsOf(weapon) : null;
            string hp = hud != null ? hud.health + " / " + hud.maxHealth : "-";
            string fp = hud != null ? hud.fp + " / " + hud.maxFp : "-";
            var rows = new (UiKey label, string value)[]
            {
                (UiText.StatHp, hp), (UiText.StatFp, fp),
                (UiText.StatAttack, StatValue(stats, attackAbility)), (UiText.StatImpact, StatValue(stats, impactAbility)),
                (UiText.StatNegation, StatValue(stats, negationAbility)), (UiText.StatElementNegation, StatValue(stats, elementNegationAbility)),
                (UiText.StatStrength, Grade(stats != null ? stats.strScaling : null)), (UiText.StatDexterity, Grade(stats != null ? stats.dexScaling : null)),
            };
            const float top = 545f, rowH = 67f;
            Rect box = D(918f, top, 670f, rowH * 4f);
            Fill(new Rect(box.x, box.y, box.width, 2f * scale), TableLine);
            for (int j = 1; j <= 4; j++) Fill(D(918f, top + rowH * j - 1f, 670f, 2f), TableLine);
            Fill(new Rect(box.x, box.y, 2f * scale, box.height), TableLine);
            Fill(D(1252f, top, 2f, rowH * 4f), TableLine);
            Fill(new Rect(box.xMax - 2f * scale, box.y, 2f * scale, box.height), TableLine);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = top + rowH * (i / 2);
                float lx = i % 2 == 0 ? 940f : 1275f;
                Text(D(lx, y, 210f, rowH), rows[i].label.Text, 26f);
                Text(D(lx + 100f, y, 200f, rowH), rows[i].value, 26f, TextAnchor.MiddleRight);
            }
        }

        void GetStatsDescription(WeaponType equipped, out string title, out string body)
        {
            if (descMode == DescMode.Skill)
            {
                WeaponType w = WeaponOrder[descWeapon];
                bool has = HasSkill(w, descSkill);
                title = has ? SkillName(w).Text : UiText.Empty.Text;
                body = has ? SkillDesc(w).Text : string.Empty;
                return;
            }
            WeaponType weapon = descMode == DescMode.Weapon ? WeaponOrder[descWeapon] : equipped;
            ItemTable.Item item = WeaponItem(weapon);
            title = WeaponDisplayName(weapon);
            body = item != null ? item.Description : string.Empty;
        }

        // ───────────────────────── 유물 선택창 (ui_pause_relics.json — 능력 영역에) ─────────────────────────

        void DrawRelicWindowSkinned()
        {
            PauseUiSkin skin = Skin;
            SkinPanel(D(888f, 160f, 728f, 725f));
            Text(D(925f, 177f, 620f, 52f), UiText.Relic.Text, 34f, TextAnchor.MiddleCenter, true);
            if (skin.keycap != null) Sliced(D(1544f, 177f, 54f, 52f), skin.keycap, skin.keycapBorderPx, Color.white);
            if (skin.close != null) Icon(D(1557f, 190f, 28f, 28f), skin.close, Color.white);
            else Text(D(1544f, 177f, 54f, 52f), UiText.Button(UiText.PadB, UiText.KeyX, UsingPad), 22f, TextAnchor.MiddleCenter);

            int equippedHere = inventory != null ? inventory.RelicAt(relicSlot) : 0;
            int page = relicList.Count > 0 ? relicCursor / SkinRelicPerPage : 0;
            if (relicList.Count == 0) Text(D(919f, 249f, 679f, 307f), UiText.Empty.Text, 28f, TextAnchor.MiddleCenter);
            for (int k = 0; k < SkinRelicPerPage; k++)
            {
                int i = page * SkinRelicPerPage + k;
                float x = 919f + 174f * (k % 4), y = 249f + 162f * (k / 4);
                Rect cell = D(x, y, 157f, 145f);
                SkinSlot(cell, i == relicCursor && i < relicList.Count);
                if (i >= relicList.Count) continue;
                ItemTable.Item item = relicList[i];
                if (item.index == equippedHere) Fill(D(x + 12f, y + 12f, 133f, 121f), EquippedBg);
                Icon(D(x + 22f, y + 16f, 112f, 112f), ItemIcon(item), Color.white);
                int slot = inventory != null ? inventory.SlotOfRelic(item.index) : -1;
                if (slot >= 0) Label(D(x + 22f, y + 16f, 30f, 26f), (slot + 1).ToString(), F(24f), Accent, TextAnchor.UpperLeft, true);
            }
            if (relicList.Count > SkinRelicPerPage)
                Text(D(1300f, 554f, 298f, 24f), (page + 1) + " / " + ((relicList.Count - 1) / SkinRelicPerPage + 1), 20f, TextAnchor.MiddleRight);

            // 선택한 유물의 설명과 효과
            SkinDescription(D(913f, 579f, 681f, 260f));
            if (relicList.Count == 0) return;
            ItemTable.Item cur = relicList[Mathf.Clamp(relicCursor, 0, relicList.Count - 1)];
            string name = cur.Name;
            if (cur.index == equippedHere) name += "  (" + UiText.Equipped.Text + ")";
            Text(D(947f, 600f, 613f, 38f), name, 28f, TextAnchor.MiddleCenter, true);
            Text(D(957f, 642f, 593f, 80f), cur.Description, 24f, TextAnchor.UpperCenter, false, true);
            if (skin.divider != null) Icon(D(1053f, 726f, 400f, 20f), skin.divider, Color.white);

            ItemTable.EquipStats stats = GameTables.Items != null ? GameTables.Items.StatsOf(cur) : null;
            if (stats == null || stats.abilities.Count == 0) return;
            AbilityTable abilities = GameTables.Abilities;
            // 효과는 한 줄에 하나씩 (최대 2줄)
            for (int i = 0; i < stats.abilities.Count && i < 2; i++)
            {
                ItemTable.AbilityValue a = stats.abilities[i];
                string label = abilities != null ? abilities.NameOf(a.ability) : a.ability;
                Text(D(947f, 752f + 36f * i, 613f, 34f), label + "  " + (a.value >= 0 ? "+" : "") + a.value, 28f, TextAnchor.MiddleCenter, true);
            }
        }

        // ───────────────────────── 소지품 (ui_pause_inventory.json) ─────────────────────────
        //  왼쪽 분류 목록(위 · 아래로 고르고 → 로 목록), 가운데 4 × 4 목록(← 로 분류), 오른쪽 그림 + 설명

        void UpdateInventorySkinned(Vector2Int nav)
        {
            List<ItemTable.Item> list = invLists[invCategory];
            if (invOnCategory)
            {
                if (nav.y != 0)
                {
                    invCategory = Mathf.Clamp(invCategory - nav.y, 0, InvCategoryCount - 1);
                    invCursor = 0;
                }
                if (nav.x > 0 && invLists[invCategory].Count > 0) invOnCategory = false;
                return;
            }

            int n = list.Count;
            if (n == 0)
            {
                invOnCategory = true;
                return;
            }
            if (nav.x < 0 && invCursor % InvCols == 0)
            {
                invOnCategory = true;
                return;
            }
            if (nav.x != 0) invCursor = Mathf.Clamp(invCursor + nav.x, 0, n - 1);
            if (nav.y > 0 && invCursor - InvCols >= 0) invCursor -= InvCols;
            else if (nav.y < 0)
            {
                if (invCursor + InvCols < n) invCursor += InvCols;
                else if (invCursor / InvCols < (n - 1) / InvCols) invCursor = n - 1;
            }
        }

        void DrawInventorySkinned()
        {
            SkinPanel(D(25f, 146f, 305f, 710f));
            SkinPanel(D(345f, 146f, 680f, 710f));
            SkinPanel(D(1040f, 146f, 600f, 710f));

            for (int c = 0; c < InvCategoryCount; c++)
            {
                float y = 245f + 145f * c;
                bool on = c == invCategory;
                SkinRow(D(30f, y, 300f, 122f), on, on && !invOnCategory ? 0.7f : 1f);
                Icon(D(56f, y + 26f, 64f, 70f), Or(CategoryIcon(c), LoadIcon("book")), Color.white);
                Text(D(134f, y, 180f, 122f), InvCategoryNames[c].Text, 29f, TextAnchor.MiddleLeft, on);
            }

            List<ItemTable.Item> list = invLists[invCategory];
            int page = list.Count > 0 ? invCursor / SkinInvPerPage : 0;
            for (int k = 0; k < SkinInvPerPage; k++)
            {
                int i = page * SkinInvPerPage + k;
                float x = 366f + 166f * (k % InvCols), y = 190f + 165f * (k / InvCols);
                SkinSlot(D(x, y, 157f, 157f), !invOnCategory && i == invCursor && i < list.Count);
                if (i >= list.Count) continue;
                ItemTable.Item item = list[i];
                Icon(D(x + 26f, y + 18f, 103f, 121f), ItemIcon(item), Color.white);
                int count = inventory != null ? inventory.CountOf(item.index) : 0;
                if (count > 1) Label(D(x + 16f, y + 14f, 125f, 26f), "× " + count, F(24f), Accent, TextAnchor.UpperRight, true);
            }
            if (list.Count == 0) Text(D(366f, 190f, 655f, 652f), UiText.Empty.Text, 28f, TextAnchor.MiddleCenter);
            if (list.Count > SkinInvPerPage)
                Text(D(700f, 116f, 321f, 26f), (page + 1) + " / " + ((list.Count - 1) / SkinInvPerPage + 1), 20f, TextAnchor.MiddleRight);

            // 상세
            SkinDescription(D(1060f, 617f, 560f, 239f));
            if (invOnCategory || list.Count == 0) return;
            ItemTable.Item cur = list[Mathf.Clamp(invCursor, 0, list.Count - 1)];
            Icon(D(1130f, 175f, 420f, 420f), ItemIcon(cur), Color.white);
            Text(D(1090f, 642f, 500f, 40f), cur.Name, 30f, TextAnchor.MiddleCenter, true);
            Text(D(1095f, 690f, 490f, 145f), cur.Description, 26f, TextAnchor.UpperCenter, false, true);
        }

        // ───────────────────────── 몬스터 정보 (ui_pause_monsters.json) ─────────────────────────
        //  한 줄 목록 6개씩 (좌우 = 쪽 넘기기), 오른쪽 '로어' + 그림 + 설명 줄

        void DrawMonstersSkinned()
        {
            PauseUiSkin skin = Skin;
            SkinPanel(D(15f, 100f, 510f, 810f));
            SkinPanel(D(540f, 100f, 1115f, 810f));

            int page = monsters.Count > 0 ? monsterCursor / SkinMonsterRows : 0;
            if (monsters.Count == 0) Text(D(30f, 210f, 470f, 104f), UiText.Empty.Text, 28f, TextAnchor.MiddleCenter);
            for (int k = 0; k < SkinMonsterRows; k++)
            {
                int i = page * SkinMonsterRows + k;
                if (i >= monsters.Count) break;
                float y = 210f + 112f * k;
                SkinRow(D(30f, y, 470f, 104f), !monsterOnFilter && !filterOpen && i == monsterCursor);
                PauseUiSkin.MonsterArt art = skin.Monster(monsters[i].key);
                bool hasIcon = art != null && art.icon != null;
                if (hasIcon) Icon(D(52f, y + 12f, 84f, 80f), art.icon, Color.white);
                Text(D(hasIcon ? 160f : 70f, y, hasIcon ? 320f : 410f, 104f), monsters[i].name, 28f);
            }
            if (monsters.Count > SkinMonsterRows)
                Text(D(300f, 878f, 200f, 26f), (page + 1) + " / " + ((monsters.Count - 1) / SkinMonsterRows + 1), 20f, TextAnchor.MiddleRight);

            // 필터 (목록 위에 겹쳐 열림)
            SkinRow(D(30f, 117f, 155f, 54f), monsterOnFilter && !filterOpen);
            Text(D(54f, 117f, 84f, 54f), UiText.Filter.Text, 27f);
            if (skin.arrowDown != null) Icon(D(139f, 133f, 25f, 20f), skin.arrowDown, Color.white);
            if (filterOpen)
            {
                SkinPanel(D(30f, 174f, 305f, 109f));
                for (int i = 0; i < SortNames.Length; i++)
                {
                    if (i == filterCursor) SkinRow(D(35f, 178f + 53f * i, 295f, 50f), true);
                    Label(D(56f, 178f + 53f * i, 266f, 50f), SortNames[i].Text, F(24f), i == monsterSort ? Accent : Parchment);
                }
            }

            // 로어
            Text(D(582f, 132f, 400f, 46f), UiText.Lore.Text, 32f, TextAnchor.MiddleLeft, true);
            if (monsters.Count == 0) return;
            MonsterEntry cur = monsters[Mathf.Clamp(monsterCursor, 0, monsters.Count - 1)];
            PauseUiSkin.MonsterArt curArt = skin.Monster(cur.key);
            if (curArt != null && curArt.image != null) Icon(D(746f, 145f, 730f, 560f), curArt.image, Color.white);
            else Label(D(746f, 145f, 730f, 560f), cur.name, F(48f), new Color(1f, 1f, 1f, 0.12f), TextAnchor.MiddleCenter, true);

            if (skin.divider != null)
            {
                for (int j = 0; j < 3; j++) Icon(D(640f, 740f + 39f * j, 908f, 12f), skin.divider, Color.white);
                Icon(D(640f, 857f, 600f, 12f), skin.divider, Color.white);
            }
            string lore = Localize.Has(cur.key + 1) ? Localize.Get(cur.key + 1) : "-";
            Text(D(645f, 712f, 900f, 170f), lore, 26f, TextAnchor.UpperLeft, false, true);
        }

        // ───────────────────────── 설정 (ui_pause_settings.json) ─────────────────────────

        void DrawSettingsSkinned()
        {
            PauseUiSkin skin = Skin;
            List<Option>[] all = SettingOptions;

            ButtonGlyph(D(160f, 127f, 75f, 58f), UiText.Button(UiText.PadLT, UiText.KeyA, UsingPad));
            ButtonGlyph(D(1438f, 127f, 75f, 58f), UiText.Button(UiText.PadRT, UiText.KeyS, UsingPad));
            for (int i = 0; i < SettingCategoryNames.Length; i++)
            {
                float x = 260f + 233f * i;
                bool on = i == settingCategory;
                Texture2D tabTex = on ? skin.tabSelected : skin.tabNormal;
                if (tabTex != null) Sliced(D(x, 126f, 218f, 63f), tabTex, skin.tabBorderPx, Color.white);
                Text(D(x + 30f, 126f, 158f, 61f), SettingCategoryNames[i].Text, 26f, TextAnchor.MiddleCenter, on);
            }

            List<Option> list = all[settingCategory];
            for (int i = 0; i < list.Count; i++)
            {
                Option o = list[i];
                float y = 253f + 90f * i;
                bool on = i == settingCursor;
                SkinRow(D(200f, y, 1270f, 80f), on);
                Text(D(262f, y, 650f, 78f), o.label.Text, 30f);
                if (skin.arrowLeft != null)
                {
                    Picture(D(1210f, y + 23f, 25f, 30f), skin.arrowLeft, Color.white);
                    Picture(D(1392f, y + 23f, 25f, 30f), skin.arrowLeft, Color.white, true);
                }
                string value = o.ValueText;
                Text(D(1237f, y, 153f, 78f), value, value.Length > 5 ? 22f : 30f, TextAnchor.MiddleCenter);
            }

            SkinDescription(D(40f, 744f, 1590f, 165f));
            if (list.Count > 0)
                Text(D(110f, 744f, 1330f, 165f), list[Mathf.Clamp(settingCursor, 0, list.Count - 1)].desc.Text, 30f, TextAnchor.MiddleLeft, false, true);
            ButtonGlyph(D(1462f, 850f, 54f, 38f), UiText.Button(UiText.PadY, UiText.KeyC, UsingPad));
            Text(D(1524f, 850f, 90f, 38f), UiText.ValueDefault.Text, 24f);
        }
    }
}
