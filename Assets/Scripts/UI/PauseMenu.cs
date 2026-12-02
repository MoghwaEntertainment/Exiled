using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 일시정지 메뉴 · 퀵맵 (IMGUI 임시 UI — 3주차_일시정지_인벤토리_기획서 기준).
    ///  Start / Enter : 열기 · 닫기 (어느 뎁스에서든 바로 닫힘). 열려 있는 동안 게임 시간 정지
    ///  LB · RB / Q · E : 탭 순환 (캐릭터 스탯 · 소지품 · 몬스터 정보 · 맵 · 설정). 다시 열면 마지막 탭 · 커서 위치
    ///  A / Z 선택,  B / X 한 단계 뒤로 (뎁스 1 에서는 닫기).  뎁스는 최대 2 (유물 선택창 · 필터 목록)
    ///  Select / Tab 누르는 동안 : 퀵맵 (반투명, 시간은 흐르고 걷기만 가능)
    /// 텍스트는 LOCALIZE_CONTENTS.xlsm (UiText), 아이템 · 어빌리티는 ITEM · ABILITY 테이블에서 읽는다.
    /// 화면은 1920×1080 기준 좌표로 그리고 화면 크기에 맞춰 늘린다 (16:9 밖은 여백).
    /// </summary>
    public partial class PauseMenu : MonoBehaviour
    {
        enum Tab { Stats, Inventory, Monsters, Map, Settings }
        const int TabCount = 5;

        public GameInput input;
        [Tooltip("비워 두면 같은 오브젝트에서 찾고, 없으면 붙인다")]
        public PlayerInventory inventory;
        [Tooltip("비워 두면 같은 오브젝트에서 찾음 (현재 장착 무기)")]
        public PlayerCombat combat;
        [Tooltip("비워 두면 씬에서 찾음 (HP · FP 자리 잡기용 값)")]
        public VirtualHud hud;

        [Header("캐릭터 스탯 — 장착 무기 기준으로 보여줄 어빌리티 (ABILITY ENUM_Name)")]
        public string attackAbility = "PHYSICAL_ATTACK";
        public string impactAbility = "STAGGER_BUILDUP";
        public string negationAbility = "GUARD_PHYSICAL_NEGATION";
        public string elementNegationAbility = "GUARD_MAGIC_NEGATION";

        [Header("퀵맵")]
        [Tooltip("퀵맵 배율 (1080p 기준 1m 당 픽셀)")]
        [Min(1f)] public float quickMapPixelsPerMeter = 14f;
        [Range(0.1f, 1f)] public float quickMapOpacity = 0.75f;

        public bool IsOpen { get; private set; }
        public bool QuickMapOpen { get; private set; }

        SettingsMenu settings;
        Tab tab = Tab.Stats;
        float savedTimeScale = 1f;
        int ignoreInputUntilFrame;

        // 방향 입력 반복 (누르고 있으면 0.35초 뒤부터 0.1초마다)
        Vector2Int heldDir;
        float nextRepeatAt;
        const float RepeatDelay = 0.35f, RepeatInterval = 0.1f;

        bool UsingPad => input != null && input.UsingGamepad;
        bool Popup => relicWindowOpen || filterOpen;

        void Start()
        {
            if (input == null) input = GetComponent<GameInput>();
            if (input == null) input = GetComponentInParent<GameInput>();
            settings = GetComponent<SettingsMenu>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (inventory == null) inventory = gameObject.AddComponent<PlayerInventory>();
        }

        void OnDisable()
        {
            if (IsOpen) Close();
            SetQuickMap(false);
        }

        // ───────────────────────── 입력 ─────────────────────────

        void Update()
        {
            if (input == null || input.UiMap == null) return;

            // 키 배치 창(뎁스 2)이 열려 있으면 그쪽이 입력을 받는다. Start 는 어디서든 전부 닫기
            if (settings != null && settings.IsOpen)
            {
                if (IsOpen && !settings.IsRebinding && input.Pause.WasPressedThisFrame())
                {
                    settings.Close();
                    Close();
                }
                return;
            }
            if (Time.frameCount <= ignoreInputUntilFrame) return;

            if (!IsOpen)
            {
                bool canPlay = input.GameplayEnabled && !input.InputBlocked && Time.timeScale > 0f;
                if (canPlay && input.Pause.WasPressedThisFrame())
                {
                    SetQuickMap(false);
                    Open();
                    return;
                }
                SetQuickMap(canPlay && input.QuickMap.IsPressed());
                return;
            }

            if (input.Pause.WasPressedThisFrame())
            {
                Close();
                return;
            }

            if (!Popup)
            {
                if (input.TabPrev.WasPressedThisFrame()) { SwitchTab(-1); return; }
                if (input.TabNext.WasPressedThisFrame()) { SwitchTab(1); return; }
            }

            Vector2Int nav = ReadNav();
            bool submit = input.Submit.WasPressedThisFrame();
            bool cancel = input.Cancel.WasPressedThisFrame();

            switch (tab)
            {
                case Tab.Stats: UpdateStats(nav, submit, ref cancel); break;
                case Tab.Inventory: UpdateInventory(nav, submit); break;
                case Tab.Monsters: UpdateMonsters(nav, submit, ref cancel); break;
                case Tab.Map: UpdateMap(); break;
                case Tab.Settings: UpdateSettings(nav, submit); break;
            }

            if (cancel) Close(); // 뎁스 1 에서 뒤로 = 닫기 (뎁스 2 는 각 탭에서 처리하고 cancel 을 끔)
        }

        Vector2Int ReadNav()
        {
            Vector2 v = input.Navigate.ReadValue<Vector2>();
            Vector2Int d = Vector2Int.zero;
            if (Mathf.Abs(v.x) >= 0.5f || Mathf.Abs(v.y) >= 0.5f)
                d = Mathf.Abs(v.x) > Mathf.Abs(v.y) ? new Vector2Int(v.x > 0f ? 1 : -1, 0) : new Vector2Int(0, v.y > 0f ? 1 : -1);

            float now = Time.unscaledTime;
            if (d != heldDir)
            {
                heldDir = d;
                nextRepeatAt = now + RepeatDelay;
                return d;
            }
            if (d != Vector2Int.zero && now >= nextRepeatAt)
            {
                nextRepeatAt = now + RepeatInterval;
                return d;
            }
            return Vector2Int.zero;
        }

        void SwitchTab(int step)
        {
            tab = (Tab)(((int)tab + step + TabCount) % TabCount);
            OnTabShown();
        }

        void OnTabShown()
        {
            if (tab == Tab.Map) EnsureMapView(false);
            if (tab == Tab.Monsters) RefreshMonsters();
            if (tab == Tab.Inventory) RefreshInventory();
        }

        public void Open()
        {
            if (IsOpen || input == null) return;
            IsOpen = true;
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            input.SetGameplayEnabled(false);
            heldDir = Vector2Int.zero;
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (hud == null) hud = FindAnyObjectByType<VirtualHud>();
            CollectMap();
            OnTabShown();
        }

        public void Close()
        {
            if (!IsOpen) return;
            relicWindowOpen = false;
            filterOpen = false;
            IsOpen = false;
            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            if (input != null) input.SetGameplayEnabled(true);
        }

        void SetQuickMap(bool on)
        {
            if (QuickMapOpen == on) return;
            QuickMapOpen = on;
            if (on) CollectMap();
            if (input != null) input.SetWalkOnly(on);
        }

        void OpenKeyBinding()
        {
            if (settings == null) settings = GetComponent<SettingsMenu>();
            if (settings == null)
            {
                settings = gameObject.AddComponent<SettingsMenu>();
                settings.input = input;
            }
            settings.OpenFromMenu(() => ignoreInputUntilFrame = Time.frameCount);
        }

        // ───────────────────────── 화면 ─────────────────────────

        void OnGUI()
        {
            if (!IsOpen && !QuickMapOpen) return;
            GUI.depth = -100; // HUD 위에 그림 (키 배치 창은 -200 으로 이 위)
            if (Event.current.type != EventType.Repaint) return; // 그리기만 하고 마우스 입력은 받지 않음
            BeginCanvas();

            if (!IsOpen)
            {
                DrawQuickMap();
                return;
            }

            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.78f));
            Fill(V(0f, 0f, 1920f, 1080f), PanelColor);
            DrawTabBar();
            switch (tab)
            {
                case Tab.Stats: DrawStats(); break;
                case Tab.Inventory: DrawInventory(); break;
                case Tab.Monsters: DrawMonsters(); break;
                case Tab.Map: DrawMapTab(); break;
                case Tab.Settings: DrawSettings(); break;
            }
        }

        static readonly UiKey[] TabNames = { UiText.TabStats, UiText.TabInventory, UiText.TabMonsters, UiText.TabMap, UiText.TabSettings };

        void DrawTabBar()
        {
            const float tabW = 250f, tabH = 64f, y = 28f;
            float x0 = (1920f - tabW * TabCount) * 0.5f;
            ButtonGlyph(V(x0 - 110f, y + 10f, 80f, 44f), UiText.Button(UiText.PadLB, UiText.KeyQ, UsingPad));
            ButtonGlyph(V(x0 + tabW * TabCount + 30f, y + 10f, 80f, 44f), UiText.Button(UiText.PadRB, UiText.KeyE, UsingPad));
            for (int i = 0; i < TabCount; i++)
            {
                Rect r = V(x0 + tabW * i, y, tabW, tabH);
                bool on = (int)tab == i;
                if (on) Fill(r, new Color(1f, 1f, 1f, 0.08f));
                Label(r, TabNames[i].Text, 28, on ? Accent : SubText, TextAnchor.MiddleCenter, on);
                if (on) Fill(V(x0 + tabW * i + 20f, y + tabH - 5f, tabW - 40f, 5f), Accent);
            }
            Fill(V(60f, y + tabH + 14f, 1800f, 2f), Line);
        }

        // ───────────────────────── 그리기 도구 (1920×1080 기준 좌표) ─────────────────────────

        static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.10f, 0.97f);
        static readonly Color SectionColor = new Color(0.11f, 0.13f, 0.18f, 1f);
        static readonly Color CellColor = new Color(0.16f, 0.18f, 0.24f, 1f);
        static readonly Color Line = new Color(1f, 1f, 1f, 0.12f);
        static readonly Color TextColor = new Color(0.93f, 0.94f, 0.96f);
        static readonly Color SubText = new Color(0.62f, 0.66f, 0.74f);
        static readonly Color Accent = new Color(1f, 0.84f, 0.32f);
        static readonly Color CursorColor = new Color(1f, 0.84f, 0.2f, 1f);
        static readonly Color EquippedBg = new Color(1f, 1f, 1f, 0.14f);
        static readonly Color DimIcon = new Color(1f, 1f, 1f, 0.18f);

        float scale = 1f;
        Vector2 origin;
        readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
        float stylesScale = -1f;

        void BeginCanvas()
        {
            scale = Mathf.Max(0.1f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
            origin = new Vector2((Screen.width - 1920f * scale) * 0.5f, (Screen.height - 1080f * scale) * 0.5f);
            if (!Mathf.Approximately(stylesScale, scale))
            {
                styles.Clear();
                stylesScale = scale;
            }
        }

        Rect V(float x, float y, float w, float h) => new Rect(origin.x + x * scale, origin.y + y * scale, w * scale, h * scale);

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void Frame(Rect r, Color c, float thickness = 3f)
        {
            float t = Mathf.Max(1f, thickness * scale);
            Fill(new Rect(r.x, r.y, r.width, t), c);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        void DrawCursor(Rect r) => Frame(new Rect(r.x - 3f * scale, r.y - 3f * scale, r.width + 6f * scale, r.height + 6f * scale), CursorColor, 4f);

        static void Icon(Rect r, Texture2D tex, Color tint)
        {
            if (tex == null) return;
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        GUIStyle Style(int size, TextAnchor anchor, bool bold, bool wrap)
        {
            int key = (size << 8) | ((int)anchor << 2) | (bold ? 2 : 0) | (wrap ? 1 : 0);
            if (styles.TryGetValue(key, out GUIStyle s)) return s;
            s = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(8, Mathf.RoundToInt(size * scale)),
                alignment = anchor,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                wordWrap = wrap,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
            };
            styles[key] = s;
            return s;
        }

        void Label(Rect r, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false, bool wrap = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            GUIStyle s = Style(size, anchor, bold, wrap);
            s.normal.textColor = color;
            GUI.Label(r, text, s);
        }

        void SectionTitle(float x, float y, string text) => Label(V(x, y, 600f, 40f), text, 26, Accent, TextAnchor.MiddleLeft, true);

        void ButtonGlyph(Rect r, string text)
        {
            Fill(r, new Color(1f, 1f, 1f, 0.12f));
            Frame(r, new Color(1f, 1f, 1f, 0.35f), 2f);
            Label(r, text, 22, TextColor, TextAnchor.MiddleCenter, true);
        }

        // ───────────────────────── 아이콘 ─────────────────────────

        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => icons.Clear();

        static Texture2D LoadIcon(string name)
        {
            if (icons.TryGetValue(name, out Texture2D t)) return t;
            t = Resources.Load<Texture2D>("UI/PauseIcons/" + name);
            icons[name] = t;
            return t;
        }

        static Texture2D WeaponIcon(WeaponType w)
        {
            switch (w)
            {
                case WeaponType.Hammer: return LoadIcon("hammer");
                case WeaponType.Spear: return LoadIcon("spear");
                default: return LoadIcon("sword");
            }
        }

        static Texture2D ItemIcon(ItemTable.Item item)
        {
            if (item != null)
            {
                switch (item.subType)
                {
                    case "SWORD": return LoadIcon("sword");
                    case "HAMMER": return LoadIcon("hammer");
                    case "SPEAR": return LoadIcon("spear");
                }
            }
            return LoadIcon("book"); // 아이템 아이콘이 생기기 전 임시
        }

        Texture2D circleTex, ringTex;

        Texture2D Circle(bool ring)
        {
            Texture2D t = ring ? ringTex : circleTex;
            if (t != null) return t;
            const int n = 64;
            t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float c = (n - 1) * 0.5f, outer = n * 0.5f - 1f, inner = ring ? outer - 7f : -1f;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(outer - d + 0.5f);
                    if (ring) a *= Mathf.Clamp01(d - inner + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            if (ring) ringTex = t;
            else circleTex = t;
            return t;
        }

        void OnDestroy()
        {
            if (circleTex != null) Destroy(circleTex);
            if (ringTex != null) Destroy(ringTex);
        }
    }
}
