using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    // 맵 탭 (기획서 10p) · 퀵맵 (11p) — 시안: Assets/UI/Layouts/ui_pause_map.json · ui_quickmap.json
    //  맵: 전체를 한눈에, 현위치(기사), 동그라미 커서(방향 입력으로 이동), LT · RT / A · S 확대 · 축소
    //      기억(MapMemory) 지점에 커서를 대면 오른쪽 아래에 캡쳐 이미지 표시
    //  퀵맵: 누르는 동안 반투명 판 위에 현재 지역 표시 (시간은 흐르고 걷기만 가능)
    //  방 = 맵 구역(CameraZone). 같은 번호의 카메라 영역(CameraArea)이 있으면 그 높이로, 없으면 기본 영역(맵 끝) 안으로 자름
    //  구역이 없는 곳은 지형(트리거가 아닌 BoxCollider2D)으로 그린다
    public partial class PauseMenu
    {
        static readonly float[] ZoomSteps = { 1f, 1.6f, 2.5f, 4f, 6f };
        const float MapCursorSpeed = 700f; // 1080p 기준 초당 픽셀
        const float MapAreaX = 60f, MapAreaY = 120f, MapAreaW = 1800f, MapAreaH = 930f;

        static readonly Color MapBg = new Color(0.03f, 0.04f, 0.06f, 1f);
        // 시안 방 색 (Maps/ui_pause_map_geometry.png 에서 추출)
        static readonly Color RoomFill = new Color(75f / 255f, 105f / 255f, 123f / 255f, 0.79f);
        static readonly Color RoomFillCurrent = new Color(95f / 255f, 135f / 255f, 155f / 255f, 0.85f);
        static readonly Color RoomLine = new Color(155f / 255f, 230f / 255f, 238f / 255f, 0.95f);
        static readonly Color TerrainColor = new Color(0.62f, 0.8f, 0.86f, 0.85f);
        static readonly Color MemoryColor = new Color(0.55f, 0.85f, 1f, 1f);

        readonly List<Rect> mapRooms = new List<Rect>();
        readonly List<Rect> mapTerrain = new List<Rect>(); // 방 밖의 지형만
        Rect mapBounds = new Rect(-10f, -10f, 20f, 20f);
        bool mapViewReady;
        Vector2 mapCenter;
        int mapZoom;

        Transform PlayerTransform => PlayerController.Main != null ? PlayerController.Main.transform : transform;
        Vector2 PlayerPos => (Vector2)PlayerTransform.position;
        int PlayerFacing => PlayerController.Main != null ? PlayerController.Main.Facing : 1;

        // ───────────────────────── 맵 데이터 ─────────────────────────

        void CollectMap()
        {
            mapRooms.Clear();
            mapTerrain.Clear();
            bool any = false;
            Rect bounds = default;

            // 카메라 영역: 번호 있는 영역(아레나 · 보스방) / 기본 영역(맵 끝). 꺼진(해제된) 영역도 방 모양에는 씀
            var namedAreas = new Dictionary<string, Rect>();
            var defaultAreas = new List<Rect>();
            foreach (CameraArea a in CameraArea.All)
            {
                if (a == null) continue;
                var box = a.GetComponent<BoxCollider2D>();
                if (box == null) continue;
                Rect r = BoxRect(box);
                if (a.IsDefault) defaultAreas.Add(r);
                else if (!namedAreas.ContainsKey(a.index)) namedAreas.Add(a.index, r);
            }

            foreach (CameraZone zone in FindAll<CameraZone>())
            {
                var box = zone.GetComponent<BoxCollider2D>();
                if (box == null) continue;
                Rect room = BoxRect(box);
                if (!string.IsNullOrEmpty(zone.index) && namedAreas.TryGetValue(zone.index, out Rect named) && Intersect(room, named, out Rect clipped))
                {
                    room = clipped;
                }
                else
                {
                    // 가장 많이 겹치는 기본 영역 안으로
                    float best = 0f;
                    Rect pick = room;
                    foreach (Rect d in defaultAreas)
                    {
                        if (!Intersect(room, d, out Rect c) || c.width * c.height <= best) continue;
                        best = c.width * c.height;
                        pick = c;
                    }
                    room = pick;
                }
                mapRooms.Add(room);
                bounds = any ? Union(bounds, room) : room;
                any = true;
            }

            foreach (BoxCollider2D box in FindAll<BoxCollider2D>())
            {
                if (box == null || !box.enabled || box.isTrigger) continue;
                if (box.transform.IsChildOf(PlayerTransform)) continue; // 플레이어
                Rigidbody2D rb = box.attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) continue; // 움직이는 물체
                Rect r = ToRect(box.bounds);
                bool inRoom = false;
                foreach (Rect room in mapRooms)
                {
                    if (!room.Overlaps(r)) continue;
                    inRoom = true;
                    break;
                }
                if (inRoom) continue;
                mapTerrain.Add(r);
                bounds = any ? Union(bounds, r) : r;
                any = true;
            }

            foreach (Rect d in defaultAreas)
            {
                bounds = any ? Union(bounds, d) : d;
                any = true;
            }
            if (!any) bounds = new Rect(PlayerPos.x - 10f, PlayerPos.y - 10f, 20f, 20f);

            // 아주 얇은 맵도 보이게 최소 크기
            if (bounds.width < 10f) bounds = new Rect(bounds.center.x - 5f, bounds.y, 10f, bounds.height);
            if (bounds.height < 10f) bounds = new Rect(bounds.x, bounds.center.y - 5f, bounds.width, 10f);
            mapBounds = bounds;
        }

        // 씬에서 켜져 있는 것만 (Unity 6.5 부터 정렬 옵션이 빠짐)
        static T[] FindAll<T>() where T : Object
        {
#if UNITY_6000_5_OR_NEWER
            return FindObjectsByType<T>();
#else
            return FindObjectsByType<T>(FindObjectsSortMode.None);
#endif
        }

        // 꺼진 오브젝트도 쓸 수 있게 트랜스폼으로 계산 (회전은 무시)
        static Rect BoxRect(BoxCollider2D box)
        {
            Transform t = box.transform;
            Vector2 c = t.TransformPoint(box.offset);
            Vector3 s = t.lossyScale;
            Vector2 size = new Vector2(Mathf.Abs(box.size.x * s.x), Mathf.Abs(box.size.y * s.y));
            return new Rect(c - size * 0.5f, size);
        }

        static Rect ToRect(Bounds b) => Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);

        static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        static bool Intersect(Rect a, Rect b, out Rect r)
        {
            r = Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));
            return r.width > 0.01f && r.height > 0.01f;
        }

        /// <summary>처음 열 때만 현위치로 맞춘다 (다시 열면 마지막 커서 위치 · 배율 그대로)</summary>
        void EnsureMapView(bool reset)
        {
            if (mapViewReady && !reset) return;
            mapViewReady = true;
            mapCenter = PlayerPos;
            mapZoom = 0;
        }

        // 맵 전체가 들어오는 배율 (1080p 기준 1m 당 픽셀)
        float FitPixelsPerMeter() =>
            Mathf.Min(MapAreaW / Mathf.Max(1f, mapBounds.width), MapAreaH / Mathf.Max(1f, mapBounds.height)) * 0.9f;

        void UpdateMap()
        {
            if (input.SubPrev.WasPressedThisFrame()) mapZoom = Mathf.Min(mapZoom + 1, ZoomSteps.Length - 1); // LT / A 확대
            if (input.SubNext.WasPressedThisFrame()) mapZoom = Mathf.Max(mapZoom - 1, 0);                    // RT / S 축소

            Vector2 v = input.Navigate.ReadValue<Vector2>();
            if (v.sqrMagnitude < 0.04f) return;
            if (v.sqrMagnitude > 1f) v.Normalize();
            float ppm = FitPixelsPerMeter() * ZoomSteps[mapZoom];
            mapCenter += v * (MapCursorSpeed / ppm) * Time.unscaledDeltaTime;
            mapCenter.x = Mathf.Clamp(mapCenter.x, mapBounds.xMin, mapBounds.xMax);
            mapCenter.y = Mathf.Clamp(mapCenter.y, mapBounds.yMin, mapBounds.yMax);
        }

        // ───────────────────────── 맵 탭 ─────────────────────────

        void DrawMapTab()
        {
            PauseUiSkin skin = Skin;
            Rect area = V(MapAreaX, MapAreaY, MapAreaW, MapAreaH);
            float ppm = FitPixelsPerMeter() * ZoomSteps[mapZoom] * scale;
            MapMemory hovered = DrawMap(area, mapCenter, ppm, true, skin == null);

            // 확대 · 축소 버튼 표기
            Color glyphText = skin != null ? Parchment : TextColor;
            ButtonGlyph(V(MapAreaX + MapAreaW - 250f, MapAreaY + 16f, 70f, 40f), UiText.Button(UiText.PadLT, UiText.KeyA, UsingPad));
            Label(V(MapAreaX + MapAreaW - 172f, MapAreaY + 16f, 40f, 40f), "+", 26, glyphText, TextAnchor.MiddleCenter, true);
            ButtonGlyph(V(MapAreaX + MapAreaW - 126f, MapAreaY + 16f, 70f, 40f), UiText.Button(UiText.PadRT, UiText.KeyS, UsingPad));
            Label(V(MapAreaX + MapAreaW - 48f, MapAreaY + 16f, 40f, 40f), "-", 26, glyphText, TextAnchor.MiddleCenter, true);

            if (hovered == null) return;
            Texture2D capture = hovered.capture != null ? hovered.capture : skin != null ? skin.defaultMemoryCapture : null;

            if (skin != null && skin.panelFilled != null)
            {
                // 시안 위치: 오른쪽 아래 팝업 + 커서에서 이어지는 선
                Rect panel = D(1100f, 546f, 520f, 346f);
                Vector2 cursor = area.center;
                float ring = 51f * scale;
                Vector2 a = new Vector2(cursor.x + ring, cursor.y);
                Vector2 b = new Vector2(Mathf.Min(a.x + 90f * scale, panel.x - 20f * scale), cursor.y);
                Vector2 c = new Vector2(panel.x, panel.y + panel.height * 0.4f);
                Line2(a, b, 2f * scale, RoomLine);
                Line2(b, c, 2f * scale, RoomLine);
                Sliced(panel, skin.panelFilled, skin.panelBorderPx, Color.white);
                Rect img = D(1118f, 562f, 485f, 258f);
                if (capture != null) GUI.DrawTexture(img, capture, ScaleMode.ScaleAndCrop, false);
                else Fill(img, CellColor);
                Label(D(1120f, 832f, 480f, 52f), hovered.DisplayName, F(28f), Parchment, TextAnchor.MiddleCenter);
                return;
            }

            // 리소스가 없을 때 (예전 임시 팝업)
            float px = MapAreaX + MapAreaW * 0.5f + 50f, py = MapAreaY + MapAreaH * 0.5f - 300f;
            if (px + 460f > MapAreaX + MapAreaW) px = MapAreaX + MapAreaW * 0.5f - 510f;
            Rect box = V(px, py, 460f, 330f);
            Fill(box, new Color(0.08f, 0.09f, 0.13f, 0.96f));
            Frame(box, MemoryColor, 2f);
            Rect img2 = V(px + 15f, py + 15f, 430f, 242f);
            if (capture != null) GUI.DrawTexture(img2, capture, ScaleMode.ScaleAndCrop, false);
            else Fill(img2, CellColor);
            Label(V(px + 15f, py + 266f, 430f, 50f), hovered.DisplayName, 24, TextColor, TextAnchor.MiddleLeft, true);
        }

        // ───────────────────────── 퀵맵 ─────────────────────────

        void DrawQuickMap()
        {
            PauseUiSkin skin = Skin;
            if (skin != null && skin.panelFilled != null)
            {
                // 시안: 게임 화면 위에 반투명 판 → 테두리 → 맵 → 글자
                Rect panel = D(218f, 110f, 1232f, 737f);
                Sliced(panel, skin.panelFilled, skin.panelBorderPx, new Color(1f, 1f, 1f, quickMapOpacity));
                if (skin.panelBorder != null) Sliced(panel, skin.panelBorder, skin.panelBorderPx, Color.white);
                DrawMap(D(250f, 215f, 1168f, 600f), PlayerPos, quickMapPixelsPerMeter * scale, false, false);
                Label(D(268f, 138f, 300f, 67f), UiText.QuickMap.Text, F(40f), Parchment, TextAnchor.MiddleLeft, true);
                return;
            }

            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.35f * quickMapOpacity));
            DrawMap(V(80f, 80f, 1760f, 920f), PlayerPos, quickMapPixelsPerMeter * scale, false, true);
        }

        // ───────────────────────── 맵 그리기 (맵 탭 · 퀵맵 공용) ─────────────────────────

        /// <summary>area(화면 픽셀) 안에 center 를 가운데 두고 그린다. 맵 탭이면 커서와, 커서에 닿은 기억을 돌려줌</summary>
        MapMemory DrawMap(Rect area, Vector2 center, float ppm, bool tabMode, bool fillBackground)
        {
            PauseUiSkin skin = Skin;
            MapMemory hovered = null;
            GUI.BeginGroup(area);
            Vector2 half = new Vector2(area.width * 0.5f, area.height * 0.5f);

            Vector2 ToLocal(Vector2 w) => new Vector2(half.x + (w.x - center.x) * ppm, half.y - (w.y - center.y) * ppm);
            Rect ToLocalRect(Rect w)
            {
                Vector2 a = ToLocal(new Vector2(w.xMin, w.yMax));
                Vector2 b = ToLocal(new Vector2(w.xMax, w.yMin));
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }

            if (fillBackground) Fill(new Rect(0f, 0f, area.width, area.height), WithAlpha(MapBg, tabMode ? 1f : 0.55f * quickMapOpacity));

            // 방 (플레이어가 들어 있는 가장 작은 방 = 현재 지역, 조금 밝게)
            Vector2 player = PlayerPos;
            int current = -1;
            float currentSize = float.MaxValue;
            for (int i = 0; i < mapRooms.Count; i++)
            {
                if (!mapRooms[i].Contains(player)) continue;
                float size = mapRooms[i].width * mapRooms[i].height;
                if (size < currentSize)
                {
                    currentSize = size;
                    current = i;
                }
            }
            for (int i = 0; i < mapRooms.Count; i++)
            {
                Rect r = ToLocalRect(mapRooms[i]);
                Fill(r, i == current ? RoomFillCurrent : RoomFill);
                Frame(r, RoomLine, 3f);
            }

            // 방 밖의 지형
            foreach (Rect t in mapTerrain)
            {
                Rect r = ToLocalRect(t);
                if (r.width < 1f) r.width = 1f;
                if (r.height < 1f) r.height = 1f;
                Fill(r, TerrainColor);
            }

            // 기억 지점 (아이콘 위에 '기억')
            float hoverRadius = 40f * scale;
            foreach (MapMemory m in MapMemory.All)
            {
                if (m == null || !m.collected) continue;
                Vector2 p = ToLocal(m.transform.position);
                if (skin != null && skin.memoryIcon != null)
                {
                    float w = 44f * PauseUiSkin.DesignScale * scale, h = 35f * PauseUiSkin.DesignScale * scale;
                    Picture(new Rect(p.x - w * 0.5f, p.y - h * 0.5f, w, h), skin.memoryIcon, Color.white);
                    Label(new Rect(p.x - 80f * scale, p.y - h * 0.5f - 48f * scale, 160f * scale, 42f * scale), UiText.Memory.Text, F(25f),
                        Parchment, TextAnchor.LowerCenter);
                }
                else
                {
                    float size = 26f * scale;
                    Icon(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), Circle(false), MemoryColor);
                    Label(new Rect(p.x - 80f * scale, p.y + size * 0.5f, 160f * scale, 28f * scale), UiText.Memory.Text, 18, MemoryColor, TextAnchor.UpperCenter);
                }
                if (tabMode && hovered == null && (p - half).magnitude <= hoverRadius) hovered = m;
            }

            // 현위치
            Vector2 pp = ToLocal(player);
            if (tabMode && skin != null && skin.currentPosition != null)
            {
                // 맵 탭: 기사 (발 = 플레이어 위치, 보는 방향으로 뒤집음) + ▼ + '현위치'
                float w = 68f * PauseUiSkin.DesignScale * scale, h = 81f * PauseUiSkin.DesignScale * scale;
                Rect knight = new Rect(pp.x - w * 0.5f, pp.y - h, w, h);
                Picture(knight, skin.currentPosition, Color.white, PlayerFacing < 0);
                float aw = 18f * PauseUiSkin.DesignScale * scale, ah = 16f * PauseUiSkin.DesignScale * scale;
                if (skin.arrowDown != null)
                    Picture(new Rect(pp.x - aw * 0.5f, knight.y - 13f * PauseUiSkin.DesignScale * scale, aw, ah), skin.arrowDown, Color.white);
                Label(new Rect(pp.x - 90f * scale, knight.y - 66f * scale, 180f * scale, 50f * scale), UiText.CurrentPosition.Text, F(25f),
                    Parchment, TextAnchor.LowerCenter);
            }
            else if (!tabMode && skin != null && skin.positionDot != null)
            {
                // 퀵맵: 점 + 오른쪽에 '현위치'
                float d = 20f * PauseUiSkin.DesignScale * scale;
                Picture(new Rect(pp.x - d * 0.5f, pp.y - d * 0.5f, d, d), skin.positionDot, Color.white);
                Label(new Rect(pp.x + d * 0.5f + 10f * scale, pp.y - 26f * scale, 200f * scale, 52f * scale), UiText.CurrentPosition.Text, F(25f),
                    Parchment, TextAnchor.MiddleLeft);
            }
            else
            {
                float ps = 24f * scale;
                Icon(new Rect(pp.x - ps * 0.5f, pp.y - ps * 0.5f, ps, ps), Circle(false), Accent);
                Icon(new Rect(pp.x - ps, pp.y - ps, ps * 2f, ps * 2f), Circle(true), WithAlpha(Accent, 0.6f));
                Label(new Rect(pp.x - 80f * scale, pp.y - ps - 34f * scale, 160f * scale, 30f * scale), UiText.CurrentPosition.Text, 20,
                    Accent, TextAnchor.LowerCenter, true);
            }

            // 동그라미 커서
            if (tabMode)
            {
                if (skin != null && skin.cursorRing != null)
                {
                    float cw = 89f * PauseUiSkin.DesignScale * scale, ch = 88f * PauseUiSkin.DesignScale * scale;
                    Picture(new Rect(half.x - cw * 0.5f, half.y - ch * 0.5f, cw, ch), skin.cursorRing, hovered != null ? Color.white : new Color(1f, 1f, 1f, 0.85f));
                }
                else
                {
                    float cs = 60f * scale;
                    Icon(new Rect(half.x - cs * 0.5f, half.y - cs * 0.5f, cs, cs), Circle(true), hovered != null ? MemoryColor : Color.white);
                }
            }

            GUI.EndGroup();
            return hovered;
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
    }
}
