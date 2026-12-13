using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Exiled.EditorTools
{
    /// <summary>
    /// 플레이어 컷아웃 리그 (파츠를 관절에서 돌리는 방식) 조립.
    /// 파츠: Assets/Art/Player/Rig/Parts/&lt;이름&gt;.png (원본 = ArtSource/Player/Rig/Parts, 이름은 아래 표)
    /// 임포트: 스프라이트(Single), 피벗 = 관절(표), PPU = 서 있는 키 728px / 1.5m, 밉맵 켬(작게 줄여 보이므로), 압축 없음
    /// 동작: Motions/rig_motions.json (Tools/ArtPipeline/rig/motions.py 가 만듦) → Anim/Rig_&lt;동작&gt;.anim, 컨트롤러 상태 = 동작 이름
    /// 결과: Assets/Art/Player/Rig/PlayerRig.prefab + Anim/*.anim + PlayerRig.controller
    /// 메뉴: Exiled &gt; 플레이어 리그 만들기 / 플레이어 리그 미리보기 배치 (현재 씬) / 플레이어 모델을 리그로 (현재 씬)
    /// 컴파일 직후 프리팹이 없거나 BuildVersion 이 오르면, 또 동작 JSON 이 바뀌면 자동으로 다시 만든다.
    /// 표의 위치 = 파츠 시트 기준 픽셀(왼쪽 위 원점, y 아래로). 루트 = 발 가운데.
    /// 그리기 순서: 루트의 SortingGroup(12) 안에서 표의 order. 먼 쪽 팔다리는 반전(flipX) + 어둡게(tint).
    /// 칼을 쥔 쪽 아래팔 · 칼 · 손은 헬멧보다 위 (머리 위로 휘둘러도 보이게).
    /// 코트 자락(Tabard_*) · 목도리 꼬리의 흔들림은 동작 클립에 들어 있다. Squash 노드(발 가운데)로 늘어남 · 눌림.
    /// </summary>
    public class PlayerRigBuilder : AssetPostprocessor
    {
        public const string RigFolder = "Assets/Art/Player/Rig";
        public const string PartsFolder = RigFolder + "/Parts";
        public const string PrefabPath = RigFolder + "/PlayerRig.prefab";
        public const string AnimFolder = RigFolder + "/Anim";
        public const string MotionsPath = RigFolder + "/Motions/rig_motions.json";
        public const string ControllerPath = RigFolder + "/PlayerRig.controller";
        public const string UpperMaskPath = RigFolder + "/PlayerRig_Upper.mask";
        const string OldIdleClipPath = RigFolder + "/Rig_Idle.anim"; // v1 위치

        /// <summary>파츠 시트 기준 서 있는 키(헬멧 끝 ~ 신발 바닥) = 1.5m</summary>
        public const float StandingHeightPx = 728f;
        public const float PixelsPerUnit = StandingHeightPx / 1.5f;
        /// <summary>표나 만드는 방식을 바꾸면 올린다 → 컴파일 후 자동으로 다시 만듦 (동작 JSON 만 바뀌면 안 올려도 됨)</summary>
        public const int BuildVersion = 5;
        internal const string VersionKey = "Exiled.PlayerRig.BuildVersion";

        static readonly Vector2 RootPx = new Vector2(351f, 841f);

        struct Part
        {
            public string name, parent;
            public Vector2 world;   // 시트 기준 픽셀 (y 아래로)
            public bool sprite;
            public Vector2 pivot;   // 파츠 이미지 안 관절 (픽셀, 왼쪽 위 원점, 반전 전 기준)
            public Vector2 size;    // 파츠 이미지 크기 (픽셀)
            public bool flip;
            public int order;
            public float tint;
            public float rot;       // 기본 회전 (도)
        }

        static Part P(string name, string parent, float wx, float wy, float px, float py, float w, float h, int order,
            bool flip = false, float tint = 1f, float rot = 0f) => new Part
        {
            name = name, parent = parent, world = new Vector2(wx, wy), sprite = true,
            pivot = new Vector2(px, py), size = new Vector2(w, h), flip = flip, order = order, tint = tint, rot = rot
        };

        static Part B(string name, string parent, float wx, float wy) => new Part
        {
            name = name, parent = parent, world = new Vector2(wx, wy), sprite = false, tint = 1f
        };

        [System.Serializable] class MotionFile { public float ppu; public MotionData[] motions; }
        [System.Serializable] class MotionData { public string name; public float fps; public bool loop; public CurveData[] curves; }
        /// <summary>kind: "rot" = z 회전(도, 반시계 +), "posX" = 오른쪽, "posY" = 위로 + 픽셀(시트 기준), "scaleX" · "scaleY" = 배율. values = 프레임마다 1개</summary>
        [System.Serializable] class CurveData { public string node; public string kind; public float[] values; }

        /// <summary>부모가 먼저 오게 적는다</summary>
        static readonly Part[] Parts =
        {
            B("Squash", "PlayerRig", 351f, 841f), // 발 기준 늘어남 · 눌림 (점프 · 착지)
            B("Hip", "Squash", 351f, 506f),
            P("Torso", "Hip", 351f, 506f, 91f, 176f, 168f, 232f, 13),
            B("Neck", "Torso", 345f, 365f),
            P("Helmet", "Neck", 345f, 371f, 145f, 262f, 293f, 305f, 20),
            P("ScarfWrap", "Neck", 347f, 391f, 85f, 48f, 172f, 94f, 19),
            P("ScarfTail_Upper", "Neck", 287f, 387f, 218f, 8f, 233f, 210f, 0),
            P("ScarfTail_Lower", "Neck", 293f, 399f, 148f, 6f, 169f, 174f, 1),
            P("ShoulderCape", "Neck", 349f, 373f, 125f, 18f, 263f, 157f, 15),
            P("UpperArm_Front", "Torso", 300f, 394f, 60f, 20f, 101f, 127f, 14),
            P("Forearm_Front", "UpperArm_Front", 278f, 482f, 37f, 18f, 73f, 120f, 21),
            P("Hand_Front", "Forearm_Front", 276f, 568f, 39f, 16f, 86f, 97f, 23),
            P("UpperArm_Back", "Torso", 400f, 394f, 60f, 20f, 105f, 130f, 2, flip: true, tint: 0.78f),
            P("Forearm_Back", "UpperArm_Back", 422f, 482f, 37f, 18f, 70f, 122f, 3, flip: true, tint: 0.78f),
            P("Hand_Back", "Forearm_Back", 424f, 568f, 39f, 16f, 83f, 86f, 4, flip: true, tint: 0.78f),
            P("Thigh_Front", "Hip", 330f, 545f, 60f, 16f, 102f, 149f, 9),
            P("Shin_Front", "Thigh_Front", 308f, 663f, 55f, 20f, 91f, 149f, 10),
            P("Boot_Front", "Shin_Front", 293f, 777f, 38f, 14f, 112f, 83f, 11),
            P("Thigh_Back", "Hip", 376f, 545f, 60f, 16f, 109f, 145f, 5, flip: true, tint: 0.78f),
            P("Shin_Back", "Thigh_Back", 398f, 663f, 55f, 20f, 93f, 142f, 6, flip: true, tint: 0.78f),
            P("Boot_Back", "Shin_Back", 413f, 777f, 38f, 14f, 109f, 82f, 7, flip: false, tint: 0.78f),
            P("Tabard_Front", "Hip", 330f, 545f, 84f, 45f, 192f, 206f, 12),
            P("Tabard_Back", "Hip", 376f, 545f, 124f, 51f, 203f, 206f, 8, flip: false, tint: 0.8f),
            B("WeaponSlot", "Hand_Front", 280f, 602f),
            P("Sword", "WeaponSlot", 280f, 602f, 82f, 69f, 426f, 138f, 22),
            P("Spear", "WeaponSlot", 280f, 602f, 212f, 48f, 640f, 96f, 22, rot: 15f),    // 임시 그림, 15° 위로 듦
            P("Hammer", "WeaponSlot", 280f, 602f, 64f, 100f, 420f, 200f, 22, rot: -75f), // 임시 그림, 머리가 아래 앞
        };

        public override uint GetVersion() => 1;

        static bool TryGetPart(string name, out Part part)
        {
            foreach (Part p in Parts)
                if (p.sprite && p.name == name) { part = p; return true; }
            part = default;
            return false;
        }

        static Vector2 NormalizedPivot(Part p) => new Vector2(p.pivot.x / p.size.x, 1f - p.pivot.y / p.size.y);

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(PartsFolder + "/", System.StringComparison.Ordinal)) return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = PixelsPerUnit;
            ti.mipmapEnabled = true;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.Tight;
            if (TryGetPart(System.IO.Path.GetFileNameWithoutExtension(path), out Part part))
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = NormalizedPivot(part);
            }
            else settings.spriteAlignment = (int)SpriteAlignment.Center;
            ti.SetTextureSettings(settings);
        }

        [MenuItem("Exiled/플레이어 리그 만들기", priority = 3)]
        public static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Exiled] Play 중에는 리그를 다시 만들 수 없습니다. Play 를 멈추고 다시 실행하세요.");
                return;
            }
            if (Build()) EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
        }

        [MenuItem("Exiled/플레이어 리그 미리보기 배치 (현재 씬)", priority = 4)]
        public static void PlacePreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Exiled] Play 중에는 리그 미리보기를 놓을 수 없습니다. Play 를 멈추고 다시 실행하세요.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null && !Build()) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject old = GameObject.Find("PlayerRig_Preview");
            if (old != null) Undo.DestroyObjectImmediate(old);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "PlayerRig_Preview";
            var player = Object.FindAnyObjectByType<PlayerController>();
            go.transform.position = player != null ? player.transform.position + new Vector3(2.5f, 0f, 0f) : Vector3.zero;
            Undo.RegisterCreatedObjectUndo(go, "플레이어 리그 미리보기 배치");
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            Debug.Log("[Exiled] 리그 미리보기를 플레이어 오른쪽 2.5m 에 놓았습니다 (Play 하면 대기 애니 재생). 씬 저장은 직접 하세요.");
        }

        /// <summary>파츠로 프리팹 · 대기 애니 · 컨트롤러를 다시 만든다</summary>
        public static bool Build()
        {
            if (!AssetDatabase.IsValidFolder(PartsFolder))
            {
                Debug.LogWarning("[Exiled] 리그 파츠 폴더가 없습니다: " + PartsFolder);
                return false;
            }
            ReimportIfNeeded();

            // 프리팹이 있으면 그 안을 다시 채운다 → 루트 오브젝트 · 컴포넌트가 유지돼서 씬에 놓인 리그(이름 Rig 등)가 끊기지 않음
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("PlayerRig");
            try
            {
                // Preserve renderer file IDs: scene material overrides refer to individual parts.

                var group = root.GetComponent<SortingGroup>();
                if (group == null) group = root.AddComponent<SortingGroup>();
                group.sortingOrder = PlayerSpriteAnimator.SortingOrder;

                var nodes = new Dictionary<string, Transform> { { "PlayerRig", root.transform } };
                var worldPx = new Dictionary<string, Vector2> { { "PlayerRig", RootPx } };
                foreach (Part p in Parts)
                {
                    Transform t = nodes[p.parent].Find(p.name);
                    if (!t)
                    {
                        t = new GameObject(p.name).transform;
                        t.SetParent(nodes[p.parent], false);
                    }
                    Vector2 d = p.world - worldPx[p.parent];
                    t.localPosition = new Vector3(d.x / PixelsPerUnit, -d.y / PixelsPerUnit, 0f);
                    t.localRotation = Quaternion.Euler(0f, 0f, p.rot);
                    nodes[p.name] = t;
                    worldPx[p.name] = p.world;
                    if (!p.sprite) continue;

                    var sr = t.GetComponent<SpriteRenderer>();
                    if (!sr) sr = t.gameObject.AddComponent<SpriteRenderer>();
                    sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PartsFolder + "/" + p.name + ".png");
                    if (sr.sprite == null) Debug.LogWarning("[Exiled] 리그 파츠 스프라이트를 못 찾음: " + p.name);
                    sr.flipX = p.flip;
                    sr.sortingOrder = p.order;
                    sr.color = new Color(p.tint, p.tint, p.tint, 1f);
                }

                // 코트 자락 회전은 동작 클립에 들어 있음 (허벅지를 조금 따라가며 늦게 흔들림)
                // 무기 그림은 PlayerRigAnimator 가 지금 무기에 맞춰 하나만 켠다
                nodes["Spear"].gameObject.SetActive(false);
                nodes["Hammer"].gameObject.SetActive(false);

                List<AnimationClip> clips = BuildClips(root.transform, nodes);
                if (clips.Count == 0) return false;
                AvatarMask upperMask = BuildUpperMask(root.transform, nodes);
                AnimatorController controller = BuildController(clips, upperMask);
                var animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
            EditorPrefs.SetInt(VersionKey, BuildVersion);
            AssetDatabase.SaveAssets();
            Debug.Log("[Exiled] 플레이어 리그를 만들었습니다: " + PrefabPath + " (PPU " + PixelsPerUnit.ToString("0.#") + ")");
            return true;
        }

        /// <summary>임포트 설정이 표와 다르면 (스크립트보다 PNG 가 먼저 들어온 경우 등) 다시 임포트</summary>
        static void ReimportIfNeeded()
        {
            foreach (Part p in Parts)
            {
                if (!p.sprite) continue;
                string path = PartsFolder + "/" + p.name + ".png";
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                var s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                bool stale = ti.textureType != TextureImporterType.Sprite
                             || Mathf.Abs(ti.spritePixelsPerUnit - PixelsPerUnit) > 0.01f
                             || s.spriteAlignment != (int)SpriteAlignment.Custom
                             || (s.spritePivot - NormalizedPivot(p)).sqrMagnitude > 1e-8f;
                if (stale) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }

        // ── 동작 클립 · 컨트롤러 ──
        static List<AnimationClip> BuildClips(Transform root, Dictionary<string, Transform> nodes)
        {
            var clips = new List<AnimationClip>();
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(MotionsPath);
            if (json == null)
            {
                Debug.LogWarning("[Exiled] 리그 동작 파일이 없습니다: " + MotionsPath);
                return clips;
            }
            MotionFile file = JsonUtility.FromJson<MotionFile>(json.text);
            if (file == null || file.motions == null) return clips;
            if (!AssetDatabase.IsValidFolder(AnimFolder)) AssetDatabase.CreateFolder(RigFolder, "Anim");
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(OldIdleClipPath) != null) AssetDatabase.DeleteAsset(OldIdleClipPath);

            foreach (MotionData m in file.motions)
            {
                string clipPath = AnimFolder + "/Rig_" + m.name + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath); // 있으면 고쳐 써서 GUID 유지
                bool isNew = clip == null;
                if (isNew) clip = new AnimationClip();
                else clip.ClearCurves();
                clip.name = "Rig_" + m.name;
                clip.frameRate = m.fps;
                foreach (CurveData c in m.curves)
                {
                    if (c.values == null || c.values.Length == 0) continue;
                    if (!nodes.TryGetValue(c.node, out Transform t))
                    {
                        Debug.LogWarning("[Exiled] 리그 동작 " + m.name + ": 없는 뼈 " + c.node);
                        continue;
                    }
                    string path = AnimationUtility.CalculateTransformPath(t, root);
                    float end = Mathf.Max(1, c.values.Length - 1) / m.fps;
                    if (c.kind == "rot")
                    {
                        Set(clip, path, "localEulerAnglesRaw.x", AnimationCurve.Constant(0f, end, 0f));
                        Set(clip, path, "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, end, 0f));
                        Set(clip, path, "localEulerAnglesRaw.z", Keys(c.values, m.fps, 0f, 1f));
                    }
                    else if (c.kind == "posY" || c.kind == "posX")
                    {
                        Vector3 p = t.localPosition;
                        bool horizontal = c.kind == "posX";
                        string axis = horizontal ? "x" : "y";
                        Set(clip, path, "m_LocalPosition." + axis,
                            Keys(c.values, m.fps, horizontal ? p.x : p.y, 1f / PixelsPerUnit));
                        if (!System.Array.Exists(m.curves, other => other.node == c.node &&
                            other.kind == (horizontal ? "posY" : "posX")))
                            Set(clip, path, horizontal ? "m_LocalPosition.y" : "m_LocalPosition.x",
                                AnimationCurve.Constant(0f, end, horizontal ? p.y : p.x));
                        Set(clip, path, "m_LocalPosition.z", AnimationCurve.Constant(0f, end, p.z));
                    }
                    else if (c.kind == "scaleX" || c.kind == "scaleY")
                    {
                        Set(clip, path, c.kind == "scaleX" ? "m_LocalScale.x" : "m_LocalScale.y", Keys(c.values, m.fps, 0f, 1f));
                        Set(clip, path, "m_LocalScale.z", AnimationCurve.Constant(0f, end, 1f));
                    }
                }
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = m.loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);

                if (isNew) AssetDatabase.CreateAsset(clip, clipPath);
                else EditorUtility.SetDirty(clip);
                clips.Add(clip);
            }
            return clips;
        }

        /// <summary>윗몸 레이어가 움직이는 뼈 (기본 공격) — 다리 · 엉덩이 · 코트 · 목도리는 아래 레이어(이동) 그대로</summary>
        static readonly HashSet<string> UpperNodes = new HashSet<string>
        {
            "Torso", "Helmet", "UpperArm_Front", "Forearm_Front", "Hand_Front", "UpperArm_Back", "Forearm_Back", "Hand_Back",
            "WeaponSlot", "Sword", "Spear", "Hammer"
        };

        static AvatarMask BuildUpperMask(Transform root, Dictionary<string, Transform> nodes)
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperMaskPath);
            bool isNew = mask == null;
            if (isNew) mask = new AvatarMask();
            var names = new List<string>();
            foreach (KeyValuePair<string, Transform> kv in nodes)
                if (kv.Value != root) names.Add(kv.Key);
            mask.transformCount = names.Count + 1;
            mask.SetTransformPath(0, "");
            mask.SetTransformActive(0, false);
            for (int i = 0; i < names.Count; i++)
            {
                mask.SetTransformPath(i + 1, AnimationUtility.CalculateTransformPath(nodes[names[i]], root));
                mask.SetTransformActive(i + 1, UpperNodes.Contains(names[i]));
            }
            if (isNew) AssetDatabase.CreateAsset(mask, UpperMaskPath);
            else EditorUtility.SetDirty(mask);
            return mask;
        }

        /// <summary>
        /// 상태 이름 = 동작 이름. 레이어 0 = 몸 전체 (Idle, Walk, …, Skill_*, Swap_*),
        /// 레이어 1 "Upper" = 기본 공격 Attack_* (마스크로 윗몸만, 가중치는 PlayerRigAnimator 가 켜고 끔).
        /// 전환은 PlayerRigAnimator 가 코드로 한다
        /// </summary>
        static AnimatorController BuildController(List<AnimationClip> clips, AvatarMask upperMask)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath); // 있으면 상태만 다시 채움
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            if (controller.layers.Length < 2) controller.AddLayer("Upper");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[1].avatarMask = upperMask;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            layers[1].defaultWeight = 0f;
            controller.layers = layers;

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorStateMachine upper = controller.layers[1].stateMachine;
            foreach (ChildAnimatorState old in sm.states) sm.RemoveState(old.state);
            foreach (ChildAnimatorState old in upper.states) upper.RemoveState(old.state);
            AnimatorState empty = upper.AddState("Empty");
            empty.writeDefaultValues = false;
            upper.defaultState = empty;

            foreach (AnimationClip clip in clips)
            {
                string stateName = clip.name.Substring(4);
                bool isUpper = stateName.StartsWith("Attack_");
                AnimatorState state = (isUpper ? upper : sm).AddState(stateName);
                state.motion = clip;
                state.writeDefaultValues = !isUpper; // 윗몸 레이어는 움직이는 뼈만 덮어씀
                if (stateName == PlayerRigAnimator.IdleState) sm.defaultState = state;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        static void Set(AnimationClip clip, string path, string property, AnimationCurve curve)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), property), curve);
        }

        static AnimationCurve Keys(float[] values, float fps, float baseValue, float scale)
        {
            var keys = new Keyframe[values.Length];
            for (int i = 0; i < values.Length; i++) keys[i] = new Keyframe(i / fps, baseValue + values[i] * scale);
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }
            return curve;
        }

        /// <summary>동작 JSON 이 바뀌면 다시 만든다</summary>
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string p in imported)
            {
                if (p != MotionsPath) continue;
                EditorApplication.delayCall -= RebuildLater;
                EditorApplication.delayCall += RebuildLater;
                return;
            }
        }

        static void RebuildLater()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Build();
        }
    }

    /// <summary>프리팹이 없거나 BuildVersion 이 오르면 컴파일 직후 자동으로 만든다</summary>
    [InitializeOnLoad]
    static class PlayerRigAutoBuild
    {
        static PlayerRigAutoBuild()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!AssetDatabase.IsValidFolder(PlayerRigBuilder.PartsFolder)) return;
                bool missing = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigBuilder.PrefabPath) == null;
                if (missing || EditorPrefs.GetInt(PlayerRigBuilder.VersionKey, 0) < PlayerRigBuilder.BuildVersion)
                    PlayerRigBuilder.Build();
            };
        }
    }

    /// <summary>
    /// 플레이어 모델을 리그로 바꾼다: 플레이어 아래에 PlayerRig 프리팹을 "Rig" 로 넣고 PlayerRigAnimator 를 붙인다.
    /// 프레임 애니(PlayerSpriteAnimator)와 그 Sprite 는 끄기만 한다 (지우지 않음 → 다시 켜면 예전 방식).
    /// 메뉴 없이도: 컴파일 직후 · 씬을 열 때 · Play 직전에 리그가 없으면 붙인다.
    /// </summary>
    public static class PlayerRigSetup
    {
        [MenuItem("Exiled/플레이어 모델을 리그로 (현재 씬)", priority = 5)]
        public static void AttachMenu()
        {
            var player = Object.FindAnyObjectByType<PlayerController>();
            if (player == null)
            {
                EditorUtility.DisplayDialog("Exiled", "플레이어가 있는 씬(MovementTest)을 열고 실행하세요.", "확인");
                return;
            }
            if (Attach(player.gameObject) == null) return;
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            EditorSceneManager.SaveScene(player.gameObject.scene);
            Selection.activeGameObject = player.gameObject;
        }

        internal static PlayerRigAnimator Attach(GameObject player)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigBuilder.PrefabPath);
            if (prefab == null && PlayerRigBuilder.Build()) prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigBuilder.PrefabPath);
            if (prefab == null) return null;

            Transform rig = player.transform.Find(PlayerRigAnimator.RigChildName);
            if (rig == null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.transform);
                go.name = PlayerRigAnimator.RigChildName;
                rig = go.transform;
            }
            rig.localPosition = Vector3.zero;
            rig.localRotation = Quaternion.identity;
            rig.localScale = Vector3.one;

            var ra = player.GetComponent<PlayerRigAnimator>();
            if (ra == null) ra = player.AddComponent<PlayerRigAnimator>();
            ra.controller = player.GetComponent<PlayerController>();
            ra.rig = rig;
            ra.animator = rig.GetComponent<Animator>();
            EditorUtility.SetDirty(ra);

            var frames = player.GetComponent<PlayerSpriteAnimator>();
            if (frames != null)
            {
                frames.enabled = false;
                EditorUtility.SetDirty(frames);
                if (frames.spriteRenderer != null)
                {
                    frames.spriteRenderer.enabled = false;
                    EditorUtility.SetDirty(frames.spriteRenderer);
                }
            }
            PlayerController pc = ra.controller;
            if (pc != null)
            {
                if (pc.bodyRenderer != null)
                {
                    pc.bodyRenderer.enabled = false;
                    EditorUtility.SetDirty(pc.bodyRenderer);
                }
                SpriteRenderer facing = pc.facingIndicator != null ? pc.facingIndicator.GetComponent<SpriteRenderer>() : null;
                if (facing != null)
                {
                    facing.enabled = false;
                    EditorUtility.SetDirty(facing);
                }
            }
            Debug.Log("[Exiled] 플레이어 모델을 리그로 바꿨습니다 (" + player.scene.name + "). 예전 프레임 애니는 꺼 둠.");
            return ra;
        }

        /// <summary>열린 씬의 플레이어에 리그가 없으면 붙인다. 씬에 저장 안 된 다른 변경이 없었으면 바로 저장</summary>
        internal static bool AutoAttach(bool forceSave)
        {
            if (!AssetDatabase.IsValidFolder(PlayerRigBuilder.PartsFolder)) return false;
            var player = Object.FindAnyObjectByType<PlayerController>();
            if (player == null || player.GetComponent<PlayerRigAnimator>() != null) return false;
            var scene = player.gameObject.scene;
            if (string.IsNullOrEmpty(scene.path)) return false;
            bool wasDirty = scene.isDirty;
            if (Attach(player.gameObject) == null) return false;
            EditorSceneManager.MarkSceneDirty(scene);
            if (forceSave || !wasDirty) EditorSceneManager.SaveScene(scene);
            return true;
        }
    }

    [InitializeOnLoad]
    static class PlayerRigAutoSetup
    {
        static PlayerRigAutoSetup()
        {
            EditorApplication.delayCall += CheckOpenScene;
            EditorSceneManager.sceneOpened += (scene, mode) => CheckOpenScene();
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) PlayerRigSetup.AutoAttach(true);
            };
        }

        static void CheckOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            PlayerRigSetup.AutoAttach(false);
        }
    }
}
