using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 임시 플레이어 스프라이트 애니메이션 — 프레임 PNG 를 순서대로 바꿔 보여준다 (Animator 도입 전 연결용).
    /// 프레임 위치: Resources/PlayerAnim/&lt;클립 이름&gt;/ 안의 PNG, 파일 이름 순서대로 재생
    ///   Idle                → 평소 (반복). 다른 동작 애니가 없는 동안 이동 · 점프 중에도 이걸 보여줌
    ///   Skill_&lt;CombatSkill&gt; → 전투 스킬이 나간 순간 1회 (Skill_SwordLunge = 파고베기)
    /// 폴더가 없는 클립은 건너뛴다. 임포트 설정(피벗 = 아래 가운데 = 발, PPU)은 Editor/PlayerSpriteSetup 이 맞춘다.
    /// 대시 · 갈고리 · 돌진 · 다른 스킬 이동 등 새 행동(controller.ActionId 변경)이 나오면 1회 클립을 끊고 Idle 로 돌아간다.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class PlayerSpriteAnimator : MonoBehaviour
    {
        public const string ResourceRoot = "PlayerAnim";
        public const string IdleClip = "Idle";
        public const string SpriteChildName = "Sprite";
        /// <summary>Body(10) · Facing(11) 위, 판정 표시(20) 아래</summary>
        public const int SortingOrder = 12;

        [Serializable]
        public class ClipFps
        {
            public string clip = "Skill_SwordLunge";
            public float fps = 30f;
        }

        [Header("참조 (비우면 자동으로 찾음)")]
        public PlayerController controller;
        public PlayerCombat combat;
        public SpriteRenderer spriteRenderer;

        [Header("재생")]
        [Tooltip("1회 클립 기본 fps")]
        public float oneShotFps = 30f;
        [Tooltip("Idle 60프레임 기준 24fps = 2.5초 한 바퀴")]
        public float idleFps = 24f;
        [Tooltip("클립별 fps (폴더 이름으로 지정)")]
        public ClipFps[] fpsOverrides = new ClipFps[0];
        [Tooltip("Idle 프레임이 있으면 자리 잡기용 사각형(Body · Facing)을 숨김")]
        public bool hidePlaceholder = true;

        readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();
        Sprite[] current;
        string currentName = "-";
        float currentFps = 24f;
        float startTime;
        int startActionId;
        bool oneShot;

        /// <summary>지금 재생 중인 클립 (디버그 표시용)</summary>
        public string CurrentClip => currentName;

        void Awake()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (spriteRenderer == null) spriteRenderer = FindOrCreateRenderer(transform);
        }

        void OnEnable()
        {
            if (combat != null) combat.CombatSkillStarted += OnCombatSkillStarted;
            StartIdle();
            SetPlaceholderVisible(!(hidePlaceholder && Load(IdleClip) != null));
        }

        void OnDisable()
        {
            if (combat != null) combat.CombatSkillStarted -= OnCombatSkillStarted;
            SetPlaceholderVisible(true);
        }

        void OnCombatSkillStarted(PlayerCombat.CombatSkill skill)
        {
            Play("Skill_" + skill);
        }

        /// <summary>1회 클립 재생. 프레임이 없으면 false (지금 보이는 것 유지)</summary>
        public bool Play(string clip)
        {
            Sprite[] frames = Load(clip);
            if (frames == null) return false;
            current = frames;
            currentName = clip;
            currentFps = FpsOf(clip, oneShotFps);
            startTime = Time.time;
            startActionId = controller != null ? controller.ActionId : 0;
            oneShot = true;
            return true;
        }

        void StartIdle()
        {
            current = Load(IdleClip);
            currentName = current != null ? IdleClip : "-";
            currentFps = FpsOf(IdleClip, idleFps);
            startTime = Time.time;
            oneShot = false;
        }

        void LateUpdate()
        {
            if (spriteRenderer == null) return;

            if (oneShot && controller != null &&
                (controller.ActionId != startActionId || controller.State == PlayerState.Frozen))
                StartIdle();

            int frame = current != null ? Mathf.FloorToInt((Time.time - startTime) * Mathf.Max(1f, currentFps)) : 0;
            if (oneShot && current != null && frame >= current.Length)
            {
                StartIdle();
                frame = 0;
            }

            if (current == null || current.Length == 0)
            {
                spriteRenderer.sprite = null;
                return;
            }
            spriteRenderer.sprite = current[frame % current.Length];
            if (controller != null) spriteRenderer.flipX = controller.Facing < 0;
        }

        float FpsOf(string clip, float fallback)
        {
            if (fpsOverrides != null)
                foreach (ClipFps o in fpsOverrides)
                    if (o != null && o.clip == clip && o.fps > 0f) return o.fps;
            return fallback;
        }

        Sprite[] Load(string clip)
        {
            if (cache.TryGetValue(clip, out Sprite[] cached)) return cached;
            Sprite[] frames = LoadFrames(clip);
            cache[clip] = frames;
            return frames;
        }

        /// <summary>Resources/PlayerAnim/&lt;clip&gt; 의 스프라이트를 파일 이름 순으로. 없으면 null</summary>
        public static Sprite[] LoadFrames(string clip)
        {
            Sprite[] frames = Resources.LoadAll<Sprite>(ResourceRoot + "/" + clip);
            if (frames == null || frames.Length == 0) return null;
            Array.Sort(frames, (x, y) => string.CompareOrdinal(x.name, y.name));
            return frames;
        }

        public static SpriteRenderer FindOrCreateRenderer(Transform player)
        {
            Transform t = player.Find(SpriteChildName);
            if (t == null)
            {
                t = new GameObject(SpriteChildName).transform;
                t.SetParent(player, false);
            }
            SpriteRenderer sr = t.GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = t.gameObject.AddComponent<SpriteRenderer>();
                sr.sortingOrder = SortingOrder;
            }
            return sr;
        }

        void SetPlaceholderVisible(bool visible)
        {
            if (controller == null) return;
            if (controller.bodyRenderer != null) controller.bodyRenderer.enabled = visible;
            if (controller.facingIndicator != null)
            {
                SpriteRenderer f = controller.facingIndicator.GetComponent<SpriteRenderer>();
                if (f != null) f.enabled = visible;
            }
        }
    }
}
