using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>재생 중인 이펙트 — Vfx.Stop 으로 끌 때 씀</summary>
    public struct VfxHandle
    {
        internal int id;
        public bool IsValid => id != 0;
    }

    /// <summary>이펙트 재생 설정. 빈 값은 기본값</summary>
    public struct VfxSpec
    {
        /// <summary>이펙트 이름 (예: Enemy_Slash, Move_Dash_Start)</summary>
        public string name;
        /// <summary>월드 위치 = 이펙트 가운데. follow 가 있으면 그 대상 기준 오프셋 (x 는 facing 방향 기준). ground 면 땅 위 점(이펙트 아래 가운데)</summary>
        public Vector2 position;
        /// <summary>덮을 크기 (m). 0 이면 그림 크기 그대로 (× scale)</summary>
        public Vector2 size;
        /// <summary>size 가 0일 때 배율 (0 = 1)</summary>
        public float scale;
        /// <summary>1 = 오른쪽, -1 = 왼쪽 (좌우 반전). 0 = 1</summary>
        public int facing;
        /// <summary>회전 (도, 반시계). 투사체 방향 등. 반전 뒤에 돌림</summary>
        public float angle;
        /// <summary>true 면 position 이 땅 위 점 — 땅 이펙트(충격 · 폭발 · 장판)</summary>
        public bool ground;
        /// <summary>따라갈 대상 (없으면 제자리)</summary>
        public Transform follow;
        /// <summary>follow 의 회전도 따름</summary>
        public bool followRotation;
        /// <summary>반복 이펙트: 이 값이 true 인 동안 반복, false 가 되면 사라짐</summary>
        public Func<bool> alive;
        /// <summary>반복 이펙트에 alive 가 없을 때 반복할 시간 (0 = Vfx.Stop 할 때까지)</summary>
        public float duration;
        /// <summary>그리기 순서 (0 = 16. 캐릭터 12, 판정 표시 20)</summary>
        public int sortingOrder;
        /// <summary>색 · 투명도 (알파 0 = 흰색 그대로)</summary>
        public Color tint;
    }

    /// <summary>
    /// 프레임 시트 이펙트를 어디서든 재생하는 입구. 적 · 이동 · 공격 이펙트 공통.
    ///   그림: Resources/Vfx/&lt;묶음&gt;/&lt;이름&gt;.png + &lt;묶음 소문자&gt;_vfx.json (Attack · Move · Enemy)
    ///   예) 적 베기: Vfx.Play("Enemy_Slash", 판정 가운데, facing) / 판정에 맞추기: Vfx.Play(new VfxSpec { name = ..., position = 가운데, size = 판정 크기, facing = f })
    ///       투사체: var h = Vfx.PlayFollow("Enemy_Shot", 탄.transform, Vector2.zero, 1, () => 탄 != null); 방향은 followRotation 또는 angle
    ///       땅 폭발: Vfx.PlayAtGround("Enemy_Explosion", 땅 위 점)
    /// </summary>
    public static class Vfx
    {
        public const int DefaultOrder = 16;

        public static VfxHandle Play(string name, Vector2 position, int facing = 1, float angle = 0f) =>
            Play(new VfxSpec { name = name, position = position, facing = facing, angle = angle });

        public static VfxHandle PlayAtGround(string name, Vector2 groundPoint, int facing = 1, Vector2 size = default) =>
            Play(new VfxSpec { name = name, position = groundPoint, facing = facing, size = size, ground = true });

        public static VfxHandle PlayFollow(string name, Transform target, Vector2 offset, int facing = 1, Func<bool> alive = null) =>
            Play(new VfxSpec { name = name, follow = target, position = offset, facing = facing, alive = alive });

        public static VfxHandle Play(VfxSpec spec) => string.IsNullOrEmpty(spec.name) ? default : VfxPlayer.Instance.Play(spec);

        /// <summary>반복 이펙트를 끔 (짧게 사라짐). 1회 이펙트도 바로 사라지게 함</summary>
        public static void Stop(VfxHandle h)
        {
            if (h.IsValid && VfxPlayer.HasInstance) VfxPlayer.Instance.Stop(h);
        }

        public static bool Has(string name) => VfxLibrary.Get(name, false) != null;

        /// <summary>그림 크기 (덮는 자리, m). 없으면 0</summary>
        public static Vector2 NativeSize(string name)
        {
            var c = VfxLibrary.Get(name, false);
            return c != null ? c.coverSize : Vector2.zero;
        }
    }

    /// <summary>이펙트 그림 불러오기 · 캐시 (Resources/Vfx/&lt;묶음&gt;/)</summary>
    public static class VfxLibrary
    {
        public const string Root = "Vfx/";
        public static readonly string[] Groups = { "Attack", "Move", "Enemy" };

        [Serializable]
        class Entry
        {
            public string name;
            public int frames, cols, cellW, cellH;
            public float ppu;
            public float[] cover;
            public float[] box;
            public float fps;
            public bool loop;
            public bool ground;
        }

        [Serializable]
        class Manifest
        {
            public int version;
            public Entry[] effects;
        }

        public class Clip
        {
            public string name, group;
            public Sprite[] frames;
            public Vector2 coverSize; // m
            public float fps;
            public bool loop, ground;
        }

        struct Ref
        {
            public string group;
            public Entry entry;
        }

        static Dictionary<string, Ref> entries;
        static readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        static readonly HashSet<string> warned = new HashSet<string>();

        static void Load()
        {
            if (entries != null) return;
            entries = new Dictionary<string, Ref>();
            foreach (string g in Groups)
            {
                var ta = Resources.Load<TextAsset>(Root + g + "/" + g.ToLowerInvariant() + "_vfx");
                if (ta == null) continue;
                var m = JsonUtility.FromJson<Manifest>(ta.text);
                if (m == null || m.effects == null) continue;
                foreach (var e in m.effects)
                    if (e != null && !string.IsNullOrEmpty(e.name)) entries[e.name] = new Ref { group = g, entry = e };
            }
        }

        /// <summary>묶음 안 이펙트 이름 (빈 문자열 = 전부), 이름 순</summary>
        public static List<string> Names(string group)
        {
            Load();
            var list = new List<string>();
            foreach (var kv in entries)
                if (string.IsNullOrEmpty(group) || kv.Value.group == group) list.Add(kv.Key);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        public static bool IsGround(string name)
        {
            Load();
            return entries.TryGetValue(name, out var r) && r.entry.ground;
        }

        public static Clip Get(string name, bool warnIfMissing)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (clips.TryGetValue(name, out var c)) return c;
            Load();
            if (!entries.TryGetValue(name, out var r) || r.entry.frames <= 0 || r.entry.cover == null || r.entry.cover.Length < 4)
            {
                if (warnIfMissing && warned.Add(name)) Debug.LogWarning("[Exiled] 이펙트 없음: " + name);
                return null;
            }
            Entry e = r.entry;
            var tex = Resources.Load<Texture2D>(Root + r.group + "/" + name);
            if (tex == null)
            {
                if (warnIfMissing && warned.Add(name)) Debug.LogWarning("[Exiled] 이펙트 그림 없음: Resources/" + Root + r.group + "/" + name + ".png");
                return null;
            }
            int cols = Mathf.Max(1, e.cols);
            float ppu = e.ppu > 0f ? e.ppu : 200f;
            var pivot = new Vector2((e.cover[0] + e.cover[2] * 0.5f) / e.cellW, 1f - (e.cover[1] + e.cover[3] * 0.5f) / e.cellH);
            var frames = new Sprite[e.frames];
            for (int i = 0; i < e.frames; i++)
            {
                int col = i % cols, row = i / cols;
                var rect = new Rect(col * e.cellW, tex.height - (row + 1) * e.cellH, e.cellW, e.cellH);
                frames[i] = Sprite.Create(tex, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
                frames[i].name = name + "_" + i;
            }
            c = new Clip
            {
                name = name, group = r.group, frames = frames, coverSize = new Vector2(e.cover[2] / ppu, e.cover[3] / ppu),
                fps = e.fps > 0f ? e.fps : 30f, loop = e.loop, ground = e.ground,
            };
            clips[name] = c;
            return c;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            entries = null;
            clips.Clear();
            warned.Clear();
        }
    }

    /// <summary>이펙트를 실제로 그리는 곳 — 처음 쓸 때 씬에 하나 생김 ("VfxPlayer")</summary>
    [DefaultExecutionOrder(60)]
    public class VfxPlayer : MonoBehaviour
    {
        static VfxPlayer instance;
        public static bool HasInstance => instance != null;

        public static VfxPlayer Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("VfxPlayer");
                    instance = go.AddComponent<VfxPlayer>();
                }
                return instance;
            }
        }

        [Tooltip("반복 이펙트 · Stop 때 사라지는 시간")]
        public float fadeOut = 0.1f;

        class Fx
        {
            public SpriteRenderer sr;
            public VfxLibrary.Clip clip;
            public VfxSpec spec;
            public float start, fadeStart = -1f;
            public int id;
            public Vector3 scale;
            public bool hadFollow;
            public Color color;
        }

        readonly List<Fx> playing = new List<Fx>();
        readonly Stack<Fx> pool = new Stack<Fx>();
        int nextId = 1;

        void Awake()
        {
            if (instance == null) instance = this;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public VfxHandle Play(VfxSpec s)
        {
            var clip = VfxLibrary.Get(s.name, true);
            if (clip == null || clip.frames.Length == 0) return default;
            Fx fx = null;
            while (pool.Count > 0 && fx == null)
            {
                fx = pool.Pop();
                if (fx.sr == null) fx = null;
            }
            if (fx == null) fx = NewFx();

            int facing = s.facing < 0 ? -1 : 1;
            Vector2 k = s.size.x > 0f && s.size.y > 0f
                ? new Vector2(s.size.x / clip.coverSize.x, s.size.y / clip.coverSize.y)
                : Vector2.one * (s.scale > 0f ? s.scale : 1f);
            fx.clip = clip;
            fx.spec = s;
            fx.start = Time.time;
            fx.fadeStart = -1f;
            fx.id = nextId++;
            fx.scale = new Vector3(k.x * facing, k.y, 1f);
            fx.hadFollow = s.follow != null;
            fx.color = s.tint.a > 0f ? s.tint : Color.white;
            fx.sr.sortingOrder = s.sortingOrder != 0 ? s.sortingOrder : Vfx.DefaultOrder;
            fx.sr.sprite = clip.frames[0];
            fx.sr.color = fx.color;
            fx.sr.enabled = true;
            Place(fx);
            playing.Add(fx);
            return new VfxHandle { id = fx.id };
        }

        public void Stop(VfxHandle h)
        {
            foreach (var fx in playing)
                if (fx.id == h.id && fx.fadeStart < 0f) fx.fadeStart = Time.time;
        }

        void Place(Fx fx)
        {
            VfxSpec s = fx.spec;
            int facing = s.facing < 0 ? -1 : 1;
            Vector3 basePos = Vector3.zero;
            Vector2 off = s.position;
            float angle = s.angle;
            if (fx.hadFollow && s.follow != null)
            {
                basePos = s.follow.position;
                off.x *= facing;
                if (s.followRotation) angle += s.follow.eulerAngles.z;
            }
            Vector3 p = basePos + new Vector3(off.x, off.y, 0f);
            if (s.ground) p.y += fx.clip.coverSize.y * fx.scale.y * 0.5f;
            Transform t = fx.sr.transform;
            t.SetPositionAndRotation(p, Quaternion.Euler(0f, 0f, angle));
            t.localScale = fx.scale;
        }

        void LateUpdate()
        {
            float now = Time.time;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                var fx = playing[i];
                if (fx.sr == null) { playing.RemoveAt(i); continue; }
                var c = fx.clip;
                int n = c.frames.Length;
                int idx = Mathf.FloorToInt((now - fx.start) * c.fps);
                bool followLost = fx.hadFollow && fx.spec.follow == null;

                if (c.loop)
                {
                    bool alive = !followLost && (fx.spec.alive != null ? fx.spec.alive()
                        : fx.spec.duration <= 0f || now - fx.start < fx.spec.duration);
                    if (!alive && fx.fadeStart < 0f) fx.fadeStart = now;
                    idx %= n;
                }
                else if (idx >= n)
                {
                    Release(fx);
                    playing.RemoveAt(i);
                    continue;
                }

                float a = 1f;
                if (fx.fadeStart >= 0f)
                {
                    a = fadeOut > 0f ? 1f - (now - fx.fadeStart) / fadeOut : 0f;
                    if (a <= 0f) { Release(fx); playing.RemoveAt(i); continue; }
                }
                if (!followLost) Place(fx);
                fx.sr.sprite = c.frames[idx];
                Color col = fx.color;
                col.a *= a;
                fx.sr.color = col;
            }
        }

        Fx NewFx()
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(transform, false);
            return new Fx { sr = go.AddComponent<SpriteRenderer>() };
        }

        void Release(Fx fx)
        {
            if (fx.sr != null)
            {
                fx.sr.enabled = false;
                fx.sr.sprite = null;
            }
            fx.spec = default;
            fx.clip = null;
            if (fx.sr != null) pool.Push(fx);
        }
    }
}
