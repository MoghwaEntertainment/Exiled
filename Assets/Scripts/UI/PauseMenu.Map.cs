using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    // 맵 탭 (기획서 10p) · 퀵맵 (11p)
    //  맵: 전체를 한눈에, 현위치, 동그라미 커서(방향 입력으로 이동), LT · RT / A · S 확대 · 축소
    //      기억(MapMemory) 지점에 커서를 대면 캡쳐 이미지 표시
    //  퀵맵: 누르는 동안 반투명으로 현재 지역 표시 (시간은 흐르고 걷기만 가능)
    //  맵 모양은 씬의 지형(트리거가 아닌 BoxCollider2D)과 맵 구역(CameraZone)으로 그린다
    public partial class PauseMenu
    {
        static readonly float[] ZoomSteps = { 1f, 1.6f, 2.5f, 4f, 6f };
        const float MapCursorSpeed = 700f; // 1080p 기준 초당 픽셀
        const float MapAreaX = 60f, MapAreaY = 120f, MapAreaW = 1800f, MapAreaH = 930f;

        static readonly Color MapBg = new Color(0.03f, 0.04f, 0.06f, 1f);
        static readonly Color ZoneColor = new Color(0.25f, 0.42f, 0.55f, 0.35f);
        static readonly Color ZoneCurrentColor = new Color(0.35f, 0.6f, 0.75f, 0.5f);
        static readonly Color TerrainColor = new Color(0.78f, 0.82f, 0.88f, 1f);
        static readonly Color MemoryColor = new Color(0.55f, 0.85f, 1f, 1f);

        readonly List<Rect> mapTerrain = new List<Rect>();
        readonly List<Rect> mapZones = new List<Rect>();
        Rect mapBounds = new Rect(-10f, -10f, 20f, 20f);
        bool mapViewReady;
        Vector2 mapCenter;
        int mapZoom;

        Transform PlayerTransform => PlayerController.Main != null ? PlayerController.Main.transform : transform;
        Vector2 PlayerPos => (Vector2)PlayerTransform.position;

        void CollectMap()
        {
            mapTerrain.Clear();
            mapZones.Clear();
            bool any = false;
            Rect bounds = default;

            foreach (BoxCollider2D box in FindAll<BoxCollider2D>())
            {
                if (box == null || !box.enabled || box.isTrigger) continue;
                if (box.transform.IsChildOf(PlayerTransform)) continue; // 플레이어
                Rigidbody2D rb = box.attachedRigidbody;
                if (rb != null && rb.bodyType == RigidbodyType2D.Dynamic) continue; // 움직이는 물체
                Rect r = ToRect(box.bounds);
                mapTerrain.Add(r);
                bounds = any ? Union(bounds, r) : r;
                any = true;
            }

            foreach (CameraZone zone in FindAll<CameraZone>())
            {
                var box = zone.GetComponent<BoxCollider2D>();
                if (box == null) continue;
                Rect r = ToRect(box.bounds);
                mapZones.Add(r);
                bounds = any ? Union(bounds, r) : r;
                any = true;
            }

            // 기본 카메라 영역(맵 끝)이 있으면 그것이 맵 전체
            bool area = false;
            Rect areaBounds = default;
            foreach (CameraArea a in CameraArea.All)
            {
                if (a == null || !a.IsDefault) continue;
                areaBounds = area ? Union(areaBounds, a.Bounds) : a.Bounds;
                area = true;
            }
            if (area) bounds = any ? Union(bounds, areaBounds) : areaBounds;
            else if (!any) bounds = new Rect(PlayerPos.x - 10f, PlayerPos.y - 10f, 20f, 20f);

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

        static Rect ToRect(Bounds b) => Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);

        static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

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

        void DrawMapTab()
        {
            Rect area = V(MapAreaX, MapAreaY, MapAreaW, MapAreaH);
            float ppm = FitPixelsPerMeter() * ZoomSteps[mapZoom] * scale;
            MapMemory hovered = DrawMap(area, mapCenter, ppm, 1f, true);

            // 확대 · 축소 버튼 표기
            ButtonGlyph(V(MapAreaX + MapAreaW - 250f, MapAreaY + 16f, 70f, 40f), UiText.Button(UiText.PadLT, UiText.KeyA, UsingPad));
            Label(V(MapAreaX + MapAreaW - 172f, MapAreaY + 16f, 40f, 40f), "+", 26, TextColor, TextAnchor.MiddleCenter, true);
            ButtonGlyph(V(MapAreaX + MapAreaW - 126f, MapAreaY + 16f, 70f, 40f), UiText.Button(UiText.PadRT, UiText.KeyS, UsingPad));
            Label(V(MapAreaX + MapAreaW - 48f, MapAreaY + 16f, 40f, 40f), "-", 26, TextColor, TextAnchor.MiddleCenter, true);

            if (hovered == null) return;
            // 기억 캡쳐 — 커서 옆에
            float px = MapAreaX + MapAreaW * 0.5f + 50f, py = MapAreaY + MapAreaH * 0.5f - 300f;
            if (px + 460f > MapAreaX + MapAreaW) px = MapAreaX + MapAreaW * 0.5f - 510f;
            Rect box = V(px, py, 460f, 330f);
            Fill(box, new Color(0.08f, 0.09f, 0.13f, 0.96f));
            Frame(box, MemoryColor, 2f);
            Rect img = V(px + 15f, py + 15f, 430f, 242f);
            if (hovered.capture != null) GUI.DrawTexture(img, hovered.capture, ScaleMode.ScaleAndCrop, false);
            else Fill(img, CellColor);
            Label(V(px + 15f, py + 266f, 430f, 50f), hovered.DisplayName, 24, TextColor, TextAnchor.MiddleLeft, true);
        }

        void DrawQuickMap()
        {
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.35f * quickMapOpacity));
            DrawMap(V(80f, 80f, 1760f, 920f), PlayerPos, quickMapPixelsPerMeter * scale, quickMapOpacity, false);
        }

        /// <summary>area(화면 픽셀) 안에 center 를 가운데 두고 그린다. 맵 탭이면 커서와, 커서에 닿은 기억을 돌려줌</summary>
        MapMemory DrawMap(Rect area, Vector2 center, float ppm, float alpha, bool tabMode)
        {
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

            Fill(new Rect(0f, 0f, area.width, area.height), WithAlpha(MapBg, (tabMode ? 1f : 0.55f) * alpha));

            // 현재 지역 (플레이어가 들어 있는 가장 작은 구역)
            Vector2 player = PlayerPos;
            int current = -1;
            float currentSize = float.MaxValue;
            for (int i = 0; i < mapZones.Count; i++)
            {
                if (!mapZones[i].Contains(player)) continue;
                float size = mapZones[i].width * mapZones[i].height;
                if (size < currentSize)
                {
                    currentSize = size;
                    current = i;
                }
            }
            for (int i = 0; i < mapZones.Count; i++)
                Fill(ToLocalRect(mapZones[i]), WithAlpha(i == current ? ZoneCurrentColor : ZoneColor, alpha));

            foreach (Rect t in mapTerrain)
            {
                Rect r = ToLocalRect(t);
                if (r.width < 1f) r.width = 1f;
                if (r.height < 1f) r.height = 1f;
                Fill(r, WithAlpha(TerrainColor, alpha));
            }

            // 기억 지점
            float hoverRadius = 34f * scale;
            foreach (MapMemory m in MapMemory.All)
            {
                if (m == null || !m.collected) continue;
                Vector2 p = ToLocal(m.transform.position);
                float size = 26f * scale;
                Icon(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), Circle(false), WithAlpha(MemoryColor, alpha));
                Label(new Rect(p.x - 80f * scale, p.y + size * 0.5f, 160f * scale, 28f * scale), UiText.Memory.Text, 18,
                    WithAlpha(MemoryColor, alpha), TextAnchor.UpperCenter);
                if (tabMode && hovered == null && (p - half).magnitude <= hoverRadius) hovered = m;
            }

            // 현위치
            Vector2 pp = ToLocal(player);
            float ps = 24f * scale;
            Icon(new Rect(pp.x - ps * 0.5f, pp.y - ps * 0.5f, ps, ps), Circle(false), WithAlpha(Accent, alpha));
            Icon(new Rect(pp.x - ps, pp.y - ps, ps * 2f, ps * 2f), Circle(true), WithAlpha(Accent, alpha * 0.6f));
            Label(new Rect(pp.x - 80f * scale, pp.y - ps - 34f * scale, 160f * scale, 30f * scale), UiText.CurrentPosition.Text, 20,
                WithAlpha(Accent, alpha), TextAnchor.LowerCenter, true);

            // 동그라미 커서
            if (tabMode)
            {
                float cs = 60f * scale;
                Icon(new Rect(half.x - cs * 0.5f, half.y - cs * 0.5f, cs, cs), Circle(true), hovered != null ? MemoryColor : Color.white);
            }

            GUI.EndGroup();
            return hovered;
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
    }
}
