using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>판정이 생긴 순간의 정보 — PlayerCombat.HitboxSpawned 로 옴</summary>
    public struct AttackVfxRequest
    {
        /// <summary>이펙트 이름 (= 동작 이름, 예: Attack_Sword_Fwd_1)</summary>
        public string name;
        public WeaponType weapon;
        /// <summary>판정 중심 (발 기준, x는 바라보는 방향 기준) · 크기. 범위 배율이 이미 들어 있음</summary>
        public Vector2 offset, size;
        public int facing;
        public float rangeScale;
        /// <summary>계속 유지되는 판정(돌진 · 슈퍼 점프 · 집중연격 등)이면 살아 있는지. 없으면 null</summary>
        public Func<bool> alive;
    }

    /// <summary>
    /// 공격 이펙트 (바람 궤적) — 판정이 생기면 그 판정 박스를 덮도록 이펙트를 그린다. 동작(리그)과는 따로 돈다.
    ///   그림: Resources/Vfx/Attack/&lt;이름&gt;.png (프레임 시트) + attack_vfx.json (프레임 수 · 칸 크기 · 판정 박스 자리 · fps · 반복)
    ///   크기: 그림 속 판정 박스 자리(cover)가 실제 판정 크기와 같아지게 늘림 → 범위 증가 어빌리티(PlayerCombat.attackRangeScale)로 판정이 커지면 이펙트도 그만큼 커짐
    ///   큰 이펙트: 범위 배율이 largeVariantAt 이상이고 &lt;이름&gt;_L 이 있으면 그걸로 바꿔 그림 (크기는 똑같이 판정에 맞춤)
    ///   플레이어를 따라 움직임 (판정도 플레이어를 따라감). 반복 이펙트는 판정이 살아 있는 동안 반복하고 끝나면 짧게 사라짐
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class PlayerAttackVfx : MonoBehaviour
    {
        public const string Folder = "Vfx/Attack/";
        public const string ManifestName = "attack_vfx";
        public const string LargeSuffix = "_L";

        public PlayerCombat combat;
        [Tooltip("이펙트 표시")]
        public bool show = true;
        [Tooltip("범위 배율이 이 값 이상이면 큰 이펙트(<이름>_L)로 바꿈. 0 이하면 바꾸지 않고 크기만 키움")]
        public float largeVariantAt = 1.3f;
        [Tooltip("그리기 순서 (캐릭터 12, 판정 표시 20)")]
        public int sortingOrder = 16;
        [Range(0f, 1f)] public float opacity = 1f;
        [Tooltip("재생 속도 배율 (1 = 그림 fps 그대로)")]
        [Range(0.25f, 2f)] public float playSpeed = 1f;
        [Tooltip("반복 이펙트가 끝날 때 사라지는 시간")]
        public float loopFadeOut = 0.08f;

        [Serializable]
        class Entry
        {
            public string name;
            public string weapon;
            public int frames;
            public int cols;
            public int cellW, cellH;
            public float ppu;
            public float[] cover;   // 칸 안 판정 박스 자리 (x, y, 가로, 세로 px, 왼쪽 위 기준)
            public float[] box;     // 그릴 때 쓴 판정 크기 (m)
            public float fps;
            public bool loop;
        }

        [Serializable]
        class Manifest
        {
            public int version;
            public Entry[] effects;
        }

        class Clip
        {
            public Entry entry;
            public Sprite[] frames;
            public Vector2 coverSize; // m
        }

        class Fx
        {
            public SpriteRenderer sr;
            public Clip clip;
            public float start;
            public int facing;
            public Vector2 offset;
            public Func<bool> alive;
            public float fadeStart = -1f;
        }

        static Dictionary<string, Entry> entries;
        static readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        static readonly HashSet<string> warned = new HashSet<string>();

        readonly List<Fx> playing = new List<Fx>();
        readonly Stack<Fx> pool = new Stack<Fx>();
        Transform container;

        void Awake()
        {
            if (combat == null) combat = GetComponent<PlayerCombat>();
            var go = new GameObject("AttackVfx");
            container = go.transform;
            container.SetParent(transform, false);
        }

        void OnEnable()
        {
            if (combat != null) combat.HitboxSpawned += OnHitbox;
        }

        void OnDisable()
        {
            if (combat != null) combat.HitboxSpawned -= OnHitbox;
            for (int i = playing.Count - 1; i >= 0; i--) Release(playing[i]);
            playing.Clear();
        }

        void OnHitbox(AttackVfxRequest r)
        {
            if (!show || string.IsNullOrEmpty(r.name)) return;
            Clip clip = null;
            if (largeVariantAt > 0f && r.rangeScale >= largeVariantAt) clip = GetClip(r.name + LargeSuffix, false);
            if (clip == null) clip = GetClip(r.name, true);
            if (clip == null) return;

            var fx = pool.Count > 0 ? pool.Pop() : NewFx();
            fx.clip = clip;
            fx.start = Time.time;
            fx.facing = r.facing >= 0 ? 1 : -1;
            fx.offset = r.offset;
            fx.alive = clip.entry.loop ? r.alive : null;
            fx.fadeStart = -1f;
            fx.sr.enabled = true;
            fx.sr.sortingOrder = sortingOrder;
            fx.sr.sprite = clip.frames[0];
            fx.sr.color = new Color(1f, 1f, 1f, opacity);
            // 그림 속 판정 자리 = 실제 판정 크기
            Transform t = fx.sr.transform;
            t.localScale = new Vector3(r.size.x / clip.coverSize.x * fx.facing, r.size.y / clip.coverSize.y, 1f);
            t.localPosition = new Vector3(r.offset.x * fx.facing, r.offset.y, 0f);
            playing.Add(fx);
        }

        void LateUpdate()
        {
            float now = Time.time;
            for (int i = playing.Count - 1; i >= 0; i--)
            {
                var fx = playing[i];
                Entry e = fx.clip.entry;
                float fps = Mathf.Max(1f, e.fps) * playSpeed;
                int idx = Mathf.FloorToInt((now - fx.start) * fps);
                float alpha = opacity;

                if (e.loop)
                {
                    bool alive = fx.alive != null && fx.alive();
                    if (!alive && fx.fadeStart < 0f) fx.fadeStart = now;
                    if (fx.fadeStart >= 0f)
                    {
                        float k = loopFadeOut > 0f ? 1f - (now - fx.fadeStart) / loopFadeOut : 0f;
                        if (k <= 0f) { Release(fx); playing.RemoveAt(i); continue; }
                        alpha *= k;
                    }
                    idx %= e.frames;
                }
                else if (idx >= e.frames)
                {
                    Release(fx);
                    playing.RemoveAt(i);
                    continue;
                }

                fx.sr.sprite = fx.clip.frames[idx];
                Color c = fx.sr.color;
                if (!Mathf.Approximately(c.a, alpha)) fx.sr.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        Fx NewFx()
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(container, false);
            var sr = go.AddComponent<SpriteRenderer>();
            return new Fx { sr = sr };
        }

        void Release(Fx fx)
        {
            fx.sr.enabled = false;
            fx.sr.sprite = null;
            fx.alive = null;
            fx.clip = null;
            pool.Push(fx);
        }

        // ───────────────────────── 그림 불러오기 ─────────────────────────

        static void LoadManifest()
        {
            if (entries != null) return;
            entries = new Dictionary<string, Entry>();
            var ta = Resources.Load<TextAsset>(Folder + ManifestName);
            if (ta == null)
            {
                Debug.LogWarning("[Exiled] 공격 이펙트 목록이 없습니다: Resources/" + Folder + ManifestName + ".json");
                return;
            }
            var m = JsonUtility.FromJson<Manifest>(ta.text);
            if (m?.effects == null) return;
            foreach (var e in m.effects)
                if (e != null && !string.IsNullOrEmpty(e.name)) entries[e.name] = e;
        }

        static Clip GetClip(string name, bool warnIfMissing)
        {
            if (clips.TryGetValue(name, out var c)) return c;
            LoadManifest();
            if (!entries.TryGetValue(name, out var e) || e.frames <= 0 || e.cover == null || e.cover.Length < 4)
            {
                if (warnIfMissing && warned.Add(name)) Debug.LogWarning("[Exiled] 공격 이펙트 없음: " + name);
                return null;
            }
            var tex = Resources.Load<Texture2D>(Folder + name);
            if (tex == null)
            {
                if (warnIfMissing && warned.Add(name)) Debug.LogWarning("[Exiled] 공격 이펙트 그림 없음: Resources/" + Folder + name + ".png");
                return null;
            }
            int cols = Mathf.Max(1, e.cols);
            float ppu = e.ppu > 0f ? e.ppu : 200f;
            // 피벗 = 판정 자리 가운데 (아래 기준으로 바꿈)
            var pivot = new Vector2((e.cover[0] + e.cover[2] * 0.5f) / e.cellW, 1f - (e.cover[1] + e.cover[3] * 0.5f) / e.cellH);
            var frames = new Sprite[e.frames];
            for (int i = 0; i < e.frames; i++)
            {
                int col = i % cols, row = i / cols;
                var rect = new Rect(col * e.cellW, tex.height - (row + 1) * e.cellH, e.cellW, e.cellH);
                frames[i] = Sprite.Create(tex, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
                frames[i].name = name + "_" + i;
            }
            c = new Clip { entry = e, frames = frames, coverSize = new Vector2(e.cover[2] / ppu, e.cover[3] / ppu) };
            clips[name] = c;
            return c;
        }

        /// <summary>에디터에서 그림을 다시 넣었을 때 캐시를 비움 (Play 전 도메인 리로드가 꺼져 있어도 새 그림이 보이게)</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            entries = null;
            clips.Clear();
            warned.Clear();
        }
    }
}
