using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    // 캐릭터 스탯 탭 (기획서 6 · 7p)
    //  좌측 장비: 무기 강화(검 · 망치 · 창, 장착 중인 무기는 옅은 배경) / 무기별 스킬 4칸 / 설명란 / 유물 4칸
    //  우측 능력: 체력 · 의지 강화 각 10개 / 레벨업 / 장착 무기 기준 어빌리티
    //  유물 칸 선택 → 능력 영역에 유물 선택창 (뎁스 2, B 로 닫기)
    public partial class PauseMenu
    {
        enum DescMode { Equipped, Weapon, Skill }

        static readonly WeaponType[] WeaponOrder = { WeaponType.Sword, WeaponType.Hammer, WeaponType.Spear };
        const int SkillSlots = 4;
        const int RelicGridCols = 4, RelicGridRows = 4;

        int statsRow;   // 0 무기, 1 스킬, 2 유물
        int statsCol;
        DescMode descMode;
        int descWeapon, descSkill;

        bool relicWindowOpen;
        int relicSlot, relicCursor;
        readonly List<ItemTable.Item> relicList = new List<ItemTable.Item>();

        static int StatsRowLength(int row) => row == 0 ? WeaponOrder.Length : row == 1 ? WeaponOrder.Length * SkillSlots : PlayerInventory.RelicSlotCount;

        WeaponType EquippedWeapon => combat != null ? combat.CurrentWeapon : WeaponType.Sword;

        void UpdateStats(Vector2Int nav, bool submit, ref bool cancel)
        {
            if (relicWindowOpen)
            {
                if (cancel)
                {
                    relicWindowOpen = false;
                    cancel = false;
                    return;
                }
                int n = relicList.Count;
                if (n == 0) return;
                if (nav.x != 0) relicCursor = Mathf.Clamp(relicCursor + nav.x, 0, n - 1);
                if (nav.y != 0) relicCursor = Mathf.Clamp(relicCursor - nav.y * RelicGridCols, 0, n - 1);
                if (submit && inventory != null) inventory.ToggleRelic(relicSlot, relicList[relicCursor].index);
                return;
            }

            if (nav.y != 0)
            {
                int row = Mathf.Clamp(statsRow - nav.y, 0, 2);
                if (row != statsRow)
                {
                    if (statsRow == 0 && row == 1) statsCol *= SkillSlots;
                    else if (statsRow == 1 && row == 0) statsCol /= SkillSlots;
                    else if (statsRow == 1 && row == 2) statsCol = Mathf.Clamp(statsCol / 3, 0, PlayerInventory.RelicSlotCount - 1);
                    else if (statsRow == 2 && row == 1) statsCol *= 3;
                    statsRow = row;
                    statsCol = Mathf.Clamp(statsCol, 0, StatsRowLength(row) - 1);
                    descMode = DescMode.Equipped;
                }
            }
            if (nav.x != 0)
            {
                int col = Mathf.Clamp(statsCol + nav.x, 0, StatsRowLength(statsRow) - 1);
                if (col != statsCol)
                {
                    statsCol = col;
                    descMode = DescMode.Equipped;
                }
            }

            if (!submit) return;
            switch (statsRow)
            {
                case 0:
                    descMode = DescMode.Weapon;
                    descWeapon = statsCol;
                    break;
                case 1:
                    descMode = DescMode.Skill;
                    descWeapon = statsCol / SkillSlots;
                    descSkill = statsCol % SkillSlots;
                    break;
                case 2:
                    OpenRelicWindow(statsCol);
                    break;
            }
        }

        void OpenRelicWindow(int slot)
        {
            relicSlot = slot;
            relicList.Clear();
            if (inventory != null)
                foreach (ItemTable.Item item in inventory.OwnedItems())
                    if (item.itemType == "ACCESSORY") relicList.Add(item);
            relicCursor = 0;
            int equipped = inventory != null ? inventory.RelicAt(slot) : 0;
            for (int i = 0; i < relicList.Count; i++)
                if (relicList[i].index == equipped) relicCursor = i;
            relicWindowOpen = true;
        }

        ItemTable.Item WeaponItem(WeaponType w) =>
            GameTables.Items != null && inventory != null ? GameTables.Items.Find(inventory.WeaponItem(w)) : null;

        string WeaponDisplayName(WeaponType w)
        {
            ItemTable.Item item = WeaponItem(w);
            return item != null ? item.Name : PlayerCombat.WeaponName(w);
        }

        static UiKey SkillName(WeaponType w) =>
            w == WeaponType.Hammer ? UiText.SkillHammerName : w == WeaponType.Spear ? UiText.SkillSpearName : UiText.SkillSwordName;

        static UiKey SkillDesc(WeaponType w) =>
            w == WeaponType.Hammer ? UiText.SkillHammerDesc : w == WeaponType.Spear ? UiText.SkillSpearDesc : UiText.SkillSwordDesc;

        // 무기별 스킬 4칸 중 지금 들어 있는 스킬은 첫 칸 하나
        static bool HasSkill(WeaponType w, int slot) => slot == 0;

        // ───────────────────────── 그리기 ─────────────────────────

        void DrawStats()
        {
            if (UseSkinFrames)
            {
                DrawStatsSkinned();
                return;
            }

            // ── 좌측: 장비
            Fill(V(60f, 120f, 880f, 930f), SectionColor);
            SectionTitle(90f, 132f, UiText.Equipment.Text);

            Label(V(90f, 182f, 400f, 34f), UiText.WeaponUpgrade.Text, 22, SubText);
            WeaponType equipped = EquippedWeapon;
            for (int i = 0; i < WeaponOrder.Length; i++)
            {
                WeaponType w = WeaponOrder[i];
                float x = 100f + i * 275f;
                Rect cell = V(x, 222f, 250f, 140f);
                Fill(cell, w == equipped ? EquippedBg : CellColor);
                Icon(V(x + 70f, 237f, 110f, 110f), WeaponIcon(w), Color.white);
                Label(V(x, 366f, 250f, 32f), WeaponDisplayName(w), 20, w == equipped ? TextColor : SubText, TextAnchor.MiddleCenter);
                if (statsRow == 0 && statsCol == i) DrawCursor(cell);
            }

            Label(V(90f, 404f, 400f, 32f), UiText.Skill.Text, 22, SubText);
            for (int i = 0; i < WeaponOrder.Length; i++)
            {
                WeaponType w = WeaponOrder[i];
                for (int k = 0; k < SkillSlots; k++)
                {
                    float x = 100f + i * 275f + k * 64f;
                    Rect slot = V(x, 440f, 54f, 54f);
                    Fill(slot, CellColor);
                    if (HasSkill(w, k)) Icon(V(x + 7f, 447f, 40f, 40f), WeaponIcon(w), Accent);
                    else Frame(slot, Line, 2f);
                    if (statsRow == 1 && statsCol == i * SkillSlots + k) DrawCursor(slot);
                }
            }

            // 설명란: 평소 = 장착 중인 무기, 무기 · 스킬에 커서 + 선택 = 그 설명
            Rect desc = V(90f, 516f, 820f, 280f);
            Fill(desc, new Color(0f, 0f, 0f, 0.25f));
            string title, body;
            if (descMode == DescMode.Skill)
            {
                WeaponType w = WeaponOrder[descWeapon];
                bool has = HasSkill(w, descSkill);
                title = has ? SkillName(w).Text : UiText.Empty.Text;
                body = has ? SkillDesc(w).Text : string.Empty;
            }
            else
            {
                WeaponType w = descMode == DescMode.Weapon ? WeaponOrder[descWeapon] : equipped;
                ItemTable.Item item = WeaponItem(w);
                title = WeaponDisplayName(w);
                body = item != null ? item.Description : string.Empty;
            }
            Label(V(114f, 532f, 780f, 44f), title, 26, TextColor, TextAnchor.MiddleLeft, true);
            Label(V(114f, 584f, 780f, 200f), body, 22, SubText, TextAnchor.UpperLeft, false, true);

            Label(V(90f, 818f, 400f, 32f), UiText.Relic.Text, 22, SubText);
            for (int i = 0; i < PlayerInventory.RelicSlotCount; i++)
            {
                float x = 100f + i * 205f;
                Rect slot = V(x, 856f, 180f, 170f);
                Fill(slot, CellColor);
                int index = inventory != null ? inventory.RelicAt(i) : 0;
                ItemTable.Item relic = index != 0 && GameTables.Items != null ? GameTables.Items.Find(index) : null;
                if (relic != null)
                {
                    Icon(V(x + 50f, 866f, 80f, 80f), ItemIcon(relic), Color.white);
                    Label(V(x + 8f, 950f, 164f, 70f), relic.Name, 18, TextColor, TextAnchor.MiddleCenter, false, true);
                }
                else
                {
                    Frame(slot, Line, 2f);
                    Label(slot, UiText.Empty.Text, 18, SubText, TextAnchor.MiddleCenter);
                }
                if (statsRow == 2 && statsCol == i) DrawCursor(slot);
                if (relicWindowOpen && relicSlot == i) Frame(slot, Accent, 3f);
            }

            // ── 우측: 능력 (유물 선택창이 열리면 이 자리에)
            Fill(V(980f, 120f, 880f, 930f), SectionColor);
            if (relicWindowOpen)
            {
                DrawRelicWindow();
                return;
            }
            SectionTitle(1010f, 132f, UiText.Abilities.Text);

            int vigor = inventory != null ? inventory.VigorCount : 0;
            Label(V(1010f, 182f, 400f, 34f), UiText.VigorUpgrade.Text, 22, SubText);
            Texture2D heart = LoadIcon("heart");
            for (int i = 0; i < PlayerInventory.VigorMax; i++)
                Icon(V(1015f + i * 80f, 222f, 64f, 64f), heart, i < vigor ? Color.white : DimIcon);

            Label(V(1010f, 304f, 400f, 34f), UiText.WillUpgrade.Text, 22, SubText);
            Texture2D brain = LoadIcon("brain");
            int full = inventory != null ? inventory.WillFull : 0;
            int partial = inventory != null ? inventory.WillPartialShards : 0;
            for (int i = 0; i < PlayerInventory.WillMax; i++)
            {
                Rect r = V(1015f + i * 80f, 344f, 64f, 64f);
                if (i < full)
                {
                    Icon(r, brain, Color.white);
                    continue;
                }
                Icon(r, brain, DimIcon);
                if (i == full && partial > 0)
                {
                    Icon(r, LoadIcon("brain_piece1"), Color.white);
                    if (partial > 1) Icon(r, LoadIcon("brain_piece2"), Color.white);
                }
            }

            Label(V(1010f, 426f, 400f, 34f), UiText.LevelUp.Text, 22, SubText);
            for (int i = 0; i < WeaponOrder.Length; i++)
            {
                float x = 1015f + i * 270f;
                Icon(V(x, 466f, 64f, 64f), WeaponIcon(WeaponOrder[i]), Color.white);
                int level = inventory != null ? inventory.LevelOf(WeaponOrder[i]) : 0;
                Label(V(x + 74f, 466f, 150f, 64f), "× " + level, 30, TextColor, TextAnchor.MiddleLeft, true);
            }

            Fill(V(1010f, 562f, 820f, 2f), Line);
            DrawAbilityStats(equipped);
        }

        void DrawAbilityStats(WeaponType equipped)
        {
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
            for (int i = 0; i < rows.Length; i++)
            {
                int col = i % 2, line = i / 2;
                float x = 1010f + col * 420f, y = 586f + line * 108f;
                Rect r = V(x, y, 400f, 92f);
                Fill(r, CellColor);
                Label(V(x + 20f, y, 220f, 92f), rows[i].label.Text, 24, SubText);
                Label(V(x + 180f, y, 200f, 92f), rows[i].value, 30, TextColor, TextAnchor.MiddleRight, true);
            }
        }

        static string StatValue(ItemTable.EquipStats stats, string ability) =>
            stats != null && !string.IsNullOrEmpty(ability) && stats.Has(ability) ? stats.Get(ability).ToString() : "-";

        static string Grade(string g) =>
            string.IsNullOrEmpty(g) || string.Equals(g, "NONE", System.StringComparison.OrdinalIgnoreCase) ? "-" : g;

        void DrawRelicWindow()
        {
            SectionTitle(1010f, 132f, UiText.RelicSelect.Text + "  ·  " + (relicSlot + 1));
            ButtonGlyph(V(1740f, 132f, 90f, 40f), UiText.Button(UiText.PadB, UiText.KeyX, UsingPad));

            int perPage = RelicGridCols * RelicGridRows;
            int page = relicList.Count > 0 ? relicCursor / perPage : 0;
            int equippedHere = inventory != null ? inventory.RelicAt(relicSlot) : 0;
            if (relicList.Count == 0)
                Label(V(1010f, 190f, 820f, 100f), UiText.Empty.Text, 24, SubText, TextAnchor.MiddleCenter);

            for (int k = 0; k < perPage; k++)
            {
                int i = page * perPage + k;
                if (i >= relicList.Count) break;
                ItemTable.Item item = relicList[i];
                float x = 1010f + (k % RelicGridCols) * 207f, y = 190f + (k / RelicGridCols) * 100f;
                Rect cell = V(x, y, 195f, 88f);
                Fill(cell, CellColor);
                Label(V(x + 10f, y, 175f, 88f), item.Name, 19, TextColor, TextAnchor.MiddleCenter, false, true);
                int slot = inventory != null ? inventory.SlotOfRelic(item.index) : -1;
                if (item.index == equippedHere) Frame(cell, Accent, 3f);
                else if (slot >= 0) Label(V(x + 6f, y + 2f, 60f, 24f), (slot + 1).ToString(), 16, Accent, TextAnchor.UpperLeft, true);
                if (i == relicCursor) DrawCursor(cell);
            }
            if (relicList.Count > perPage)
                Label(V(1010f, 592f, 820f, 26f), (page + 1) + " / " + ((relicList.Count - 1) / perPage + 1), 18, SubText, TextAnchor.MiddleRight);

            // 선택한 유물의 설명과 효과
            Fill(V(1010f, 624f, 820f, 2f), Line);
            if (relicList.Count == 0) return;
            ItemTable.Item cur = relicList[Mathf.Clamp(relicCursor, 0, relicList.Count - 1)];
            string name = cur.Name;
            if (cur.index == equippedHere) name += "   (" + UiText.Equipped.Text + ")";
            Label(V(1010f, 640f, 820f, 44f), name, 26, TextColor, TextAnchor.MiddleLeft, true);
            Label(V(1010f, 690f, 820f, 110f), cur.Description, 22, SubText, TextAnchor.UpperLeft, false, true);

            Label(V(1010f, 806f, 400f, 32f), UiText.Effect.Text, 22, Accent, TextAnchor.MiddleLeft, true);
            ItemTable.EquipStats stats = GameTables.Items != null ? GameTables.Items.StatsOf(cur) : null;
            if (stats == null) return;
            AbilityTable abilities = GameTables.Abilities;
            for (int i = 0; i < stats.abilities.Count && i < 6; i++)
            {
                ItemTable.AbilityValue a = stats.abilities[i];
                string label = abilities != null ? abilities.NameOf(a.ability) : a.ability;
                float x = 1010f + (i % 2) * 420f, y = 846f + (i / 2) * 50f;
                Label(V(x, y, 300f, 44f), label, 21, TextColor);
                Label(V(x + 260f, y, 140f, 44f), (a.value >= 0 ? "+" : "") + a.value, 21, TextColor, TextAnchor.MiddleRight, true);
            }
        }
    }
}
