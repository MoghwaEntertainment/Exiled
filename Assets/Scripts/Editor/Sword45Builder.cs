using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Exiled.EditorTools
{
    /// <summary>
    /// Exiled > 검 45도 > 리그 만들기 / 미리보기. Sword45/rig.json과 Parts를 읽어 독립 프리팹과 클립을 생성한다.
    /// 기본 위치와 피벗은 좌상단 기준 픽셀, 이동 키는 오른쪽과 위가 +, 회전은 Unity Z도.
    /// 상태 이름은 JSON의 동작 이름 그대로이며 Animator.Play로 선택한다.
    /// 기존 게임 리그(PlayerRigBuilder)와 같은 구조: 레이어 0 = 몸 전체, 레이어 1 "Upper" = 기본 공격 Attack_* (마스크로 윗몸만),
    /// WeaponSlot 아래 Sword · Spear · Hammer (창 · 망치는 꺼 둠, PlayerRigAnimator 가 지금 무기만 켬).
    /// rig.json 이 바뀌면 컴파일 직후 자동으로 다시 만든다 (Sword45AutoBuild).
    /// 플레이어 모델 교체: Exiled > 검 45도 > 플레이어 모델로 쓰기 / 기존 리그로 되돌리기 (Assets/Prefabs/Player.prefab 의 Rig 자식을 바꿈)
    /// </summary>
    public class Sword45Builder : EditorWindow
    {
        const string Dir = "Assets/Art/Player/Sword45";
        internal const string Prefab = Dir + "/PlayerRig.prefab";
        const string Controller = Dir + "/PlayerRig.controller";
        const string UpperMask = Dir + "/PlayerRig_Upper.mask";
        internal const string RigJson = Dir + "/rig.json";
        internal const string HashKey = "Exiled.Sword45.RigHash";
        const string PlayerPrefab = "Assets/Prefabs/Player.prefab";
        internal const string Menu = "Exiled/검 45도/";

#pragma warning disable CS0649 // JsonUtility로 채우는 필드
        // 조립도와 동작 목록
        [Serializable] class Rig { public float ppu; public Node[] nodes; public MotionData[] motions; }
        // 부모 기준 위치와 PNG 내부 피벗
        [Serializable] class Node
        {
            public string name, parent;
            public float x, y, px, py, tint, rot;
            public int order;
            public bool sprite;
        }
        // 동작별 프레임 속도와 반복 여부
        [Serializable] class MotionData { public string name; public float fps; public bool loop; public Track[] curves; }
        // 관절의 한 축을 프레임 단위로 기록한 값
        [Serializable] class Track { public string node, kind; public float[] values; }
#pragma warning restore CS0649

        [MenuItem(Menu + "리그 만들기")]
        public static void Build()
        {
            var source = AssetDatabase.LoadAssetAtPath<TextAsset>(Dir + "/rig.json");
            if (!source) throw new InvalidOperationException(Dir + "/rig.json 파일이 필요합니다.");
            var rig = JsonUtility.FromJson<Rig>(source.text);
            if (!(rig.ppu > 0) || !rig.motions.Any(m => m.name == "Idle"))
                throw new InvalidOperationException("PPU와 Idle 동작을 확인하세요.");

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("PlayerRig");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<SortingGroup>().sortingOrder = 12;
                var nodes = new Dictionary<string, Transform> { [root.name] = root.transform };
                foreach (var n in rig.nodes)
                {
                    var t = new GameObject(n.name).transform;
                    t.SetParent(root.transform, false);
                    nodes.Add(n.name, t);
                }
                foreach (var n in rig.nodes)
                {
                    var t = nodes[n.name];
                    t.SetParent(nodes[n.parent], false);
                    t.localPosition = new Vector3(n.x, -n.y, 0) / rig.ppu;
                    t.localEulerAngles = new Vector3(0, 0, n.rot); // 무기 기본 각도 (창 15° · 망치 -45°)
                    if (!n.sprite) continue;
                    var sr = t.gameObject.AddComponent<SpriteRenderer>();
                    sr.sprite = Import(n, rig.ppu);
                    sr.sortingOrder = n.order;
                    sr.color = new Color(n.tint, n.tint, n.tint, 1);
                }

                // 창 · 망치는 꺼 둠 (PlayerRigAnimator 가 지금 무기만 켬)
                foreach (string w in new[] { "Spear", "Hammer" })
                    if (nodes.TryGetValue(w, out var wt)) wt.gameObject.SetActive(false);

                if (!AssetDatabase.IsValidFolder(Dir + "/Anim")) AssetDatabase.CreateFolder(Dir, "Anim");
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
                if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
                if (controller.layers.Length < 2) controller.AddLayer("Upper");
                var layers = controller.layers;
                layers[1].avatarMask = BuildUpperMask(root.transform, nodes);
                layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
                layers[1].defaultWeight = 0f;
                controller.layers = layers;
                var machine = controller.layers[0].stateMachine;
                var upper = controller.layers[1].stateMachine;
                foreach (var old in machine.states)
                    if (IsUpper(old.state.name) || !rig.motions.Any(m => m.name == old.state.name)) machine.RemoveState(old.state);
                foreach (var old in upper.states)
                    if (old.state.name != "Empty" && (!IsUpper(old.state.name) || !rig.motions.Any(m => m.name == old.state.name))) upper.RemoveState(old.state);
                var empty = upper.states.FirstOrDefault(s => s.state.name == "Empty").state;
                if (!empty) empty = upper.AddState("Empty", new Vector3(300, -70, 0));
                empty.writeDefaultValues = false;
                upper.defaultState = empty;
                int index = 0;
                foreach (var m in rig.motions)
                {
                    bool isUpper = IsUpper(m.name);
                    var sm = isUpper ? upper : machine;
                    var state = sm.states.FirstOrDefault(s => s.state.name == m.name).state;
                    if (!state) state = sm.AddState(m.name, new Vector3(300, 70 * index, 0));
                    state.motion = MakeClip(m, nodes, root.transform, rig.ppu);
                    state.writeDefaultValues = !isUpper; // 윗몸 레이어는 움직이는 뼈만 덮어씀
                    if (m.name == "Idle") machine.defaultState = state;
                    index++;
                }
                EditorUtility.SetDirty(controller);
                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                AssetDatabase.SaveAssetIfDirty(controller);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Prefab)) throw new InvalidOperationException(Prefab);
                animator.Rebind();
                foreach (var m in rig.motions)
                {
                    int layer = IsUpper(m.name) ? 1 : 0;
                    animator.Play(m.name, layer, 0.5f);
                    animator.Update(0);
                    if (animator.GetCurrentAnimatorStateInfo(layer).shortNameHash != Animator.StringToHash(m.name))
                        throw new InvalidOperationException(m.name);
                }
                EditorPrefs.SetString(HashKey, Hash128.Compute(source.text).ToString());
                Debug.Log($"[Sword45] 파츠 {rig.nodes.Count(n => n.sprite)}개, 동작 {index}개 생성 및 재생 확인");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        internal static bool IsUpper(string state) => state.StartsWith("Attack_");

        /// <summary>윗몸 레이어가 움직이는 뼈 (기본 공격) — 다리 · 골반 · 코트 · 목도리는 아래 레이어(이동) 그대로. 기존 리그와 같음</summary>
        static readonly HashSet<string> UpperNodes = new HashSet<string>
        {
            "Torso", "Helmet", "UpperArm_Front", "Forearm_Front", "Hand_Front", "UpperArm_Back", "Forearm_Back", "Hand_Back",
            "WeaponSlot", "Sword", "Spear", "Hammer"
        };

        static AvatarMask BuildUpperMask(Transform root, Dictionary<string, Transform> nodes)
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperMask);
            bool isNew = !mask;
            if (isNew) mask = new AvatarMask();
            var names = nodes.Where(kv => kv.Value != root).Select(kv => kv.Key).ToList();
            mask.transformCount = names.Count + 1;
            mask.SetTransformPath(0, "");
            mask.SetTransformActive(0, false);
            for (int i = 0; i < names.Count; i++)
            {
                mask.SetTransformPath(i + 1, AnimationUtility.CalculateTransformPath(nodes[names[i]], root));
                mask.SetTransformActive(i + 1, UpperNodes.Contains(names[i]));
            }
            if (isNew) AssetDatabase.CreateAsset(mask, UpperMask);
            else EditorUtility.SetDirty(mask);
            return mask;
        }

        // ───────── 플레이어 모델 교체 (Player.prefab 의 Rig 자식) ─────────

        [MenuItem(Menu + "플레이어 모델로 쓰기")]
        static void UseAsPlayer()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(Prefab)) Build();
            if (SwapPlayerRig(Prefab)) Debug.Log("[Sword45] 플레이어 모델을 검 45도 리그로 바꿨습니다 (" + PlayerPrefab + ")");
        }

        [MenuItem(Menu + "기존 리그로 되돌리기")]
        static void UseOldRig()
        {
            if (SwapPlayerRig(PlayerRigBuilder.PrefabPath)) Debug.Log("[Sword45] 플레이어 모델을 기존 리그로 되돌렸습니다 (" + PlayerPrefab + ")");
        }

        /// <summary>Player.prefab 의 Rig 자식을 rigPrefab 인스턴스로 바꾸고 PlayerRigAnimator 참조를 맞춘다. 이미 그 리그면 그대로</summary>
        internal static bool SwapPlayerRig(string rigPrefabPath)
        {
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rigPrefabPath);
            if (!rigPrefab || !AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab))
            {
                Debug.LogWarning("[Sword45] 프리팹이 없습니다: " + rigPrefabPath + " / " + PlayerPrefab);
                return false;
            }
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                Transform old = root.transform.Find(PlayerRigAnimator.RigChildName);
                if (old && PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) == rigPrefab) return true;
                int index = old ? old.GetSiblingIndex() : root.transform.childCount;
                if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab, root.transform);
                go.name = PlayerRigAnimator.RigChildName;
                go.transform.SetSiblingIndex(index);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                var ra = root.GetComponent<PlayerRigAnimator>();
                if (ra)
                {
                    ra.rig = go.transform;
                    ra.animator = go.GetComponent<Animator>();
                }
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
                return true;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static Sprite Import(Node n, float ppu)
        {
            string path = $"{Dir}/Parts/{n.name}.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidOperationException(path);
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(n.px / w, 1 - n.py / h);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite || Vector2.Distance(sprite.pivot, new Vector2(n.px, h - n.py)) > 0.01f)
                throw new InvalidOperationException("피벗 확인 필요 " + path);
            return sprite;
        }

        static AnimationClip MakeClip(MotionData m, Dictionary<string, Transform> nodes, Transform root, float ppu)
        {
            string path = $"{Dir}/Anim/Rig_{m.name}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip) clip = new AnimationClip { name = "Rig_" + m.name };
            clip.ClearCurves();
            clip.frameRate = m.fps;
            float end = (m.curves.Max(c => c.values.Length) - 1) / m.fps;
            foreach (var group in m.curves.GroupBy(c => c.node))
            {
                var t = nodes[group.Key];
                string binding = AnimationUtility.CalculateTransformPath(t, root);
                var tracks = group.ToDictionary(c => c.kind, c => c.values);
                void Axis(string property, float initial, string kind = null, float factor = 1)
                {
                    var curve = AnimationCurve.Constant(0, end, initial);
                    if (kind != null && tracks.Remove(kind, out var values))
                    {
                        var keys = values.Select((v, i) => new Keyframe(i / m.fps, initial + v * factor)).ToArray();
                        curve = new AnimationCurve(keys);
                        for (int i = 0; i < keys.Length; i++)
                        {
                            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                        }
                    }
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(binding, typeof(Transform), property), curve);
                }
                if (tracks.ContainsKey("rot"))
                {
                    Axis("localEulerAnglesRaw.x", 0);
                    Axis("localEulerAnglesRaw.y", 0);
                    Axis("localEulerAnglesRaw.z", Mathf.DeltaAngle(0, t.localEulerAngles.z), "rot");
                }
                if (tracks.ContainsKey("posX") || tracks.ContainsKey("posY"))
                {
                    Axis("m_LocalPosition.x", t.localPosition.x, "posX", 1 / ppu);
                    Axis("m_LocalPosition.y", t.localPosition.y, "posY", 1 / ppu);
                    Axis("m_LocalPosition.z", 0);
                }
                if (tracks.ContainsKey("scaleX") || tracks.ContainsKey("scaleY"))
                {
                    Axis("m_LocalScale.x", 1, "scaleX");
                    Axis("m_LocalScale.y", 1, "scaleY");
                    Axis("m_LocalScale.z", 1);
                }
                if (tracks.Count > 0) throw new InvalidOperationException(group.Key + "/" + tracks.Keys.First());
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = m.loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (!AssetDatabase.Contains(clip)) AssetDatabase.CreateAsset(clip, path);
            else
            {
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssetIfDirty(clip);
            }
            return clip;
        }

        static void ShowWeapon(Transform root, string weapon)
        {
            foreach (string w in new[] { "Sword", "Spear", "Hammer" })
            {
                var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == w);
                if (t) t.gameObject.SetActive(w == weapon);
            }
        }

        // 독립된 미리보기 씬에서 동작을 선택하거나 시간을 조절한다.
        PreviewRenderUtility preview;
        Animator actor;
        AnimationClip[] clips;
        string[] names;
        int selected;
        float time;
        bool playing = true;
        double last;

        [MenuItem(Menu + "미리보기")]
        static void Open() => GetWindow<Sword45Builder>("검 45도");

        void OnDisable()
        {
            preview?.Cleanup();
            preview = null;
            actor = null;
        }

        void OnProjectChange() => OnDisable();

        void Update()
        {
            if (playing && actor)
            {
                time += (float)(EditorApplication.timeSinceStartup - last);
                Repaint();
            }
            last = EditorApplication.timeSinceStartup;
        }

        void OnGUI()
        {
            if (!actor)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
                if (!prefab)
                {
                    EditorGUILayout.HelpBox("먼저 검 45도 리그를 만들어 주세요.", MessageType.Info);
                    return;
                }
                preview = new PreviewRenderUtility();
                actor = preview.InstantiatePrefabInScene(prefab).GetComponent<Animator>();
                actor.Rebind();
                clips = actor.runtimeAnimatorController.animationClips;
                names = clips.Select(c => c.name.Substring("Rig_".Length)).ToArray();
                selected = Mathf.Max(0, Array.IndexOf(names, "Idle"));
                time = 0;
                var cam = preview.camera;
                cam.orthographic = true;
                cam.transform.position = new Vector3(0, 0.75f, -10);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.25f, 0.28f, 0.32f);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                int next = EditorGUILayout.Popup(selected, names);
                if (next != selected) { selected = next; time = 0; }
                if (GUILayout.Button(playing ? "정지" : "재생", GUILayout.Width(70))) playing = !playing;
            }
            // 단발도 동작을 비교하기 쉽도록 이 창에서만 계속 반복한다.
            float duration = clips[selected].length;
            if (time > duration) time %= duration;
            EditorGUI.BeginChangeCheck();
            float nextTime = EditorGUILayout.Slider(time, 0, duration);
            if (EditorGUI.EndChangeCheck()) { time = nextTime; playing = false; }
            Rect rect = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type != EventType.Repaint || rect.width < 2 || rect.height < 2) return;
            string pick = names[selected];
            float norm = Mathf.Min(0.99999f, time / duration);
            ShowWeapon(actor.transform, pick.Contains("Spear") ? "Spear" : pick.Contains("Hammer") ? "Hammer" : "Sword");
            if (IsUpper(pick))
            {
                actor.Play("Idle", 0, 0);
                actor.Play(pick, 1, norm);
                actor.SetLayerWeight(1, 1);
            }
            else
            {
                actor.Play(pick, 0, norm);
                actor.SetLayerWeight(1, 0);
            }
            actor.Update(0);
            bool skill = names[selected].StartsWith("Skill_") || names[selected].StartsWith("Swap_");
            preview.camera.transform.position = skill ? new Vector3(0.3f, 1f, -10) : new Vector3(0, 0.75f, -10);
            preview.camera.orthographicSize = Mathf.Max(skill ? 1.38f : 1.25f, 2f * rect.height / rect.width);
            preview.BeginPreview(rect, GUIStyle.none);
            preview.Render();
            preview.EndAndDrawPreview(rect);
        }
    }

    /// <summary>
    /// rig.json 이 바뀌었거나(해시) 프리팹이 없으면 컴파일 직후 검 45도 리그를 다시 만든다.
    /// 처음 한 번(PlayerSwapVersion)은 플레이어 모델도 이 리그로 바꾼다 — 되돌리기: Exiled > 검 45도 > 기존 리그로 되돌리기
    /// </summary>
    /// <summary>rig.json 이 바뀌어 다시 임포트되면 (build.cjs 실행 후) 컴파일을 기다리지 않고 다시 만든다.</summary>
    sealed class Sword45RigJsonWatcher : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Array.IndexOf(imported, Sword45Builder.RigJson) >= 0) EditorApplication.delayCall += Sword45AutoBuild.Check;
        }
    }

    [InitializeOnLoad]
    static class Sword45AutoBuild
    {
        const string SwapKey = "Exiled.Sword45.PlayerSwapVersion";
        const int PlayerSwapVersion = 1;

        static Sword45AutoBuild()
        {
            EditorApplication.delayCall += Check;
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Check; };
        }

        internal static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return; // Play 가 끝나면 다시 확인 (playModeStateChanged)
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Check;
                return;
            }
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Sword45Builder.RigJson);
            if (!json) return;
            try
            {
                bool missing = !AssetDatabase.LoadAssetAtPath<GameObject>(Sword45Builder.Prefab);
                if (missing || EditorPrefs.GetString(Sword45Builder.HashKey, "") != Hash128.Compute(json.text).ToString())
                    Sword45Builder.Build();
                if (EditorPrefs.GetInt(SwapKey, 0) < PlayerSwapVersion && Sword45Builder.SwapPlayerRig(Sword45Builder.Prefab))
                {
                    EditorPrefs.SetInt(SwapKey, PlayerSwapVersion);
                    Debug.Log("[Sword45] 플레이어 모델을 검 45도 리그로 바꿨습니다. 되돌리기: Exiled > 검 45도 > 기존 리그로 되돌리기");
                }
            }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
