using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    // 소지품 탭 (기획서 8p)
    //  분류: 키 아이템 · 소모품 · 유물 · 무기 / 아이템 목록 4×4 / 상세: 아이템 이미지 + 설명 텍스트
    //  목록이 16개를 넘으면 쪽으로 나눈다 (스크롤 없음)
    public partial class PauseMenu
    {
        const int InvCols = 4, InvRows = 4, InvCategoryCount = 4;
        static readonly UiKey[] InvCategoryNames = { UiText.CategoryKeyItem, UiText.CategoryConsumable, UiText.Relic, UiText.CategoryWeapon };

        int invCategory;
        bool invOnCategory = true;
        int invCursor;
        readonly List<ItemTable.Item>[] invLists = { new List<ItemTable.Item>(), new List<ItemTable.Item>(), new List<ItemTable.Item>(), new List<ItemTable.Item>() };

        /// <summary>0 키 아이템, 1 소모품, 2 유물, 3 무기, -1 = 소지품에 안 보임 (방어구)</summary>
        static int InventoryCategory(ItemTable.Item item)
        {
            if (item.sortCategory == "KEY_ITEM" || item.subType == "KEY_ITEM") return 0;
            switch (item.itemType)
            {
                case "ACCESSORY": return 2;
                case "WEAPON": return 3;
                case "ARMOR": return -1;
                default: return 1;
            }
        }

        void RefreshInventory()
        {
            foreach (List<ItemTable.Item> l in invLists) l.Clear();
            if (inventory == null) return;
            foreach (ItemTable.Item item in inventory.OwnedItems())
            {
                int c = InventoryCategory(item);
                if (c >= 0) invLists[c].Add(item);
            }
            invCursor = Mathf.Clamp(invCursor, 0, Mathf.Max(0, invLists[invCategory].Count - 1));
        }

        void UpdateInventory(Vector2Int nav, bool submit)
        {
            if (UseSkinFrames)
            {
                UpdateInventorySkinned(nav);
                return;
            }

            List<ItemTable.Item> list = invLists[invCategory];
            if (invOnCategory)
            {
                if (nav.x != 0)
                {
                    invCategory = Mathf.Clamp(invCategory + nav.x, 0, InvCategoryCount - 1);
                    invCursor = 0;
                }
                if (nav.y < 0 && invLists[invCategory].Count > 0) invOnCategory = false;
                return;
            }

            int n = list.Count;
            if (n == 0)
            {
                invOnCategory = true;
                return;
            }
            if (nav.x != 0) invCursor = Mathf.Clamp(invCursor + nav.x, 0, n - 1);
            if (nav.y > 0)
            {
                if (invCursor - InvCols >= 0) invCursor -= InvCols;
                else invOnCategory = true;
            }
            else if (nav.y < 0)
            {
                if (invCursor + InvCols < n) invCursor += InvCols;
                else if (invCursor / InvCols < (n - 1) / InvCols) invCursor = n - 1;
            }
        }

        void DrawInventory()
        {
            if (UseSkinFrames)
            {
                DrawInventorySkinned();
                return;
            }

            // 분류
            for (int c = 0; c < InvCategoryCount; c++)
            {
                Rect r = V(60f + c * 218f, 124f, 206f, 64f);
                bool on = c == invCategory;
                Fill(r, on ? EquippedBg : CellColor);
                Label(r, InvCategoryNames[c].Text, 24, on ? Accent : SubText, TextAnchor.MiddleCenter, on);
                if (on && invOnCategory) DrawCursor(r);
            }

            // 목록
            List<ItemTable.Item> list = invLists[invCategory];
            int perPage = InvCols * InvRows;
            int page = list.Count > 0 ? invCursor / perPage : 0;
            if (list.Count == 0)
                Label(V(60f, 210f, 860f, 120f), UiText.Empty.Text, 24, SubText, TextAnchor.MiddleCenter);
            for (int k = 0; k < perPage; k++)
            {
                int i = page * perPage + k;
                float x = 60f + (k % InvCols) * 218f, y = 210f + (k / InvCols) * 196f;
                Rect cell = V(x, y, 206f, 184f);
                Fill(cell, CellColor);
                if (i >= list.Count) continue;
                ItemTable.Item item = list[i];
                Icon(V(x + 53f, y + 12f, 100f, 100f), ItemIcon(item), Color.white);
                Label(V(x + 8f, y + 116f, 190f, 64f), item.Name, 18, TextColor, TextAnchor.MiddleCenter, false, true);
                int count = inventory != null ? inventory.CountOf(item.index) : 0;
                if (count > 1) Label(V(x + 6f, y + 4f, 194f, 26f), "× " + count, 18, Accent, TextAnchor.UpperRight, true);
                if (!invOnCategory && i == invCursor) DrawCursor(cell);
            }
            if (list.Count > perPage)
                Label(V(60f, 996f, 860f, 30f), (page + 1) + " / " + ((list.Count - 1) / perPage + 1), 20, SubText, TextAnchor.MiddleRight);

            // 상세
            Fill(V(960f, 124f, 900f, 926f), SectionColor);
            if (invOnCategory || list.Count == 0) return;
            ItemTable.Item cur = list[Mathf.Clamp(invCursor, 0, list.Count - 1)];
            Fill(V(1230f, 160f, 360f, 360f), CellColor);
            Icon(V(1250f, 180f, 320f, 320f), ItemIcon(cur), Color.white);
            Label(V(1000f, 548f, 820f, 50f), cur.Name, 32, TextColor, TextAnchor.MiddleLeft, true);
            Fill(V(1000f, 606f, 820f, 2f), Line);
            Label(V(1000f, 624f, 820f, 400f), cur.Description, 24, SubText, TextAnchor.UpperLeft, false, true);
        }
    }
}
