using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Exiled.EditorTools
{
    /// <summary>
    /// 플레이어 · 카메라 프리팹 — 모든 씬이 같은 구성 · 설정을 쓰게 한다.
    ///   Assets/Prefabs/Player.prefab     : 입력 · 이동 · 전투 · 능력 · 일시정지 · 환경설정 · 리그(PlayerRig 중첩 프리팹) · 공격 / 이동 이펙트
    ///   Assets/Prefabs/MainCamera.prefab : 화면 구성 · 맵 카메라 · 화면 전환 · 가상 UI · 디버그 가이드 · CameraPlayerLink
    /// 카메라 → 플레이어 참조는 프리팹에 넣을 수 없어서 씬 인스턴스에 넣고, 비어 있으면 CameraPlayerLink 가 Play 때 찾는다.
    /// 씬 전용 구성(테스트 룸 메뉴 등)은 씬의 프리팹 인스턴스에 덧붙인 컴포넌트로 둔다 (프리팹은 그대로).
    /// 구성 · 기본값을 바꾸려면 프리팹을 열어 고친다 → 모든 씬에 반영. 씬에서 인스턴스 값을 바꾸면 그 씬에만 남는다 (오버라이드).
    ///
    /// 메뉴 (Exiled > 프리팹):
    ///   플레이어 · 카메라 프리팹 만들기 — 없으면 코드 기본 구성으로 만든다 (있으면 다시 만들지 물어봄)
    ///   열린 씬을 프리팹으로 바꾸기 / 모든 씬을 프리팹으로 바꾸기 (Assets/Scenes 아래 플레이어가 있는 씬)
    ///     → 옛 플레이어 · 카메라 자리에 프리팹을 놓고, 씬의 다른 오브젝트가 옛것을 가리키던 참조를 새것으로 옮긴 뒤 옛것을 지운다.
    ///       옛 오브젝트에만 있던 컴포넌트는 새 인스턴스에 덧붙인다 (예전 프레임 애니 PlayerSpriteAnimator 는 버림).
    ///       능력 해금 상태(PlayerAbilities)는 씬 값을 그대로 옮긴다. 그 밖의 인스펙터 값은 프리팹 값으로 통일된다.
    /// 테스트 씬 생성 · 엑셀 맵 생성도 이 프리팹을 놓는다.
    /// </summary>
    public static class CorePrefabs
    {
        public const string Folder = "Assets/Prefabs";
        public const string PlayerPath = Folder + "/Player.prefab";
        public const string CameraPath = Folder + "/MainCamera.prefab";
        const string SpritePath = "Assets/Art/Placeholder/White.png";
        const string NoFrictionPath = "Assets/Data/NoFriction.physicsMaterial2D";
        const string Action = "플레이어 · 카메라 프리팹으로 바꾸기";

        /// <summary>씬을 바꿀 때 옮기지 않는 예전 컴포넌트 (리그로 대체됨)</summary>
        static readonly Type[] Obsolete = { typeof(PlayerSpriteAnimator) };

        // ───────────────────────── 만들기 ─────────────────────────

        [MenuItem("Exiled/프리팹/플레이어 · 카메라 프리팹 만들기", priority = 30)]
        static void CreateMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Exiled", "Play 를 멈춘 뒤 실행하세요.", "확인"); return; }
            bool exists = File.Exists(PlayerPath) || File.Exists(CameraPath);
            if (exists && !EditorUtility.DisplayDialog("Exiled",
                    "프리팹이 이미 있습니다. 코드 기본 구성으로 다시 만들까요?\n프리팹에서 직접 바꾼 값은 사라집니다. 씬의 인스턴스는 그대로 연결됩니다.",
                    "다시 만들기", "취소"))
                return;
            if (CreatePrefabs(exists))
                EditorUtility.DisplayDialog("Exiled", $"만들었습니다.\n{PlayerPath}\n{CameraPath}\n\n열린 씬에 임시로 만들었다 지웠으므로 씬이 '변경됨'으로 보일 수 있습니다.", "확인");
        }

        /// <summary>두 프리팹이 다 있으면 true. 없으면 만든다</summary>
        internal static bool EnsurePrefabs() => (File.Exists(PlayerPath) && File.Exists(CameraPath)) || CreatePrefabs(false);

        static bool CreatePrefabs(bool overwrite)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionPath);
            if (!sprite || !material)
            {
                Debug.LogError($"[Exiled] 프리팹을 만들 수 없습니다: {SpritePath} 또는 {NoFrictionPath} 가 없습니다 (Exiled > 테스트 씬 생성을 한 번 실행하면 생김).");
                return false;
            }
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Prefabs");

            var temp = new GameObject("[Exiled] 프리팹 임시");
            try
            {
                if (overwrite || !File.Exists(PlayerPath))
                {
                    PlayerController player = TestSceneBuilder.BuildRawMapPlayer(temp.transform, sprite, material);
                    var combat = player.GetComponent<PlayerCombat>();
                    AttackVfxSetup.Attach(combat);
                    AttackVfxSetup.AttachMove(player);
                    var pause = GetOrAdd<PauseMenu>(player.gameObject);
                    pause.input = player.input;
                    pause.combat = combat; // hud 는 카메라 쪽이라 비워 둠 → PauseMenu 가 찾아 씀
                    var hurt = GetOrAdd<PlayerHurt>(player.gameObject); // 몬스터 공격에 맞기 (넉백 · 경직 · 무적)
                    hurt.controller = player;
                    hurt.combat = combat;
                    hurt.rig = player.GetComponent<PlayerRigAnimator>();
                    Save(player.gameObject, PlayerPath);
                }
                if (overwrite || !File.Exists(CameraPath))
                    Save(BuildCamera(temp.transform).gameObject, CameraPath);
            }
            catch (Exception e)
            {
                Debug.LogError("[Exiled] 프리팹 만들기 실패: " + e);
                return false;
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Exiled] 플레이어 · 카메라 프리팹을 만들었습니다: {PlayerPath}, {CameraPath}");
            return true;
        }

        static void Save(GameObject go, string path)
        {
            go.transform.SetParent(null, false);
            go.transform.localPosition = Vector3.zero;
            PrefabUtility.SaveAsPrefabAsset(go, path, out bool ok);
            Object.DestroyImmediate(go);
            if (!ok) throw new IOException("프리팹 저장 실패: " + path);
        }

        static Camera BuildCamera(Transform parent)
        {
            var go = new GameObject("Main Camera");
            go.transform.SetParent(parent, false);
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f);
            go.AddComponent<AudioListener>();
            // URP 카메라 설정 (있으면). 씬 카메라에서 옮겨 붙이는 일이 없도록 프리팹에 넣어 둔다
            Type urp = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urp != null && go.GetComponent(urp) == null) go.AddComponent(urp);

            var framing = go.AddComponent<CameraFraming>();
            framing.characterHeight = 1.5f;
            framing.characterScreenHeight = 1.5f / 9f;
            framing.characterScreenWidth = 1f / 16f;
            framing.floorScreenHeight = 1.2f / 9f;
            cam.orthographicSize = framing.OrthoSize;
            go.transform.position = new Vector3(0f, framing.FloorToCenterOffset, -10f);

            var table = AssetDatabase.LoadAssetAtPath<MapCameraTable>(MapCameraImporter.AssetPath);
            TestSceneBuilder.ConfigureMapCamera(cam, null, table); // 카메라 기획서 수치 + MapCameraDirector + ScreenFader

            var guide = go.AddComponent<CompositionGuide>();
            guide.framing = framing;
            go.AddComponent<VirtualHud>();
            go.AddComponent<CameraPlayerLink>();
            return cam;
        }

        // ───────────────────────── 놓기 (생성기에서 씀) ─────────────────────────

        /// <summary>플레이어 프리팹을 놓는다 (없으면 먼저 만든다). 실패하면 null</summary>
        internal static PlayerController InstantiatePlayer(Transform parent)
        {
            if (!EnsurePrefabs()) return null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            if (!prefab) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = "Player";
            return go.GetComponent<PlayerController>();
        }

        /// <summary>카메라 프리팹을 놓고 플레이어를 연결한다 (없으면 먼저 만든다). 실패하면 null</summary>
        internal static Camera InstantiateCamera(Transform parent, PlayerController player)
        {
            if (!EnsurePrefabs()) return null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraPath);
            if (!prefab) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = "Main Camera";
            Link(go, player);
            return go.GetComponent<Camera>();
        }

        /// <summary>카메라 인스턴스에 플레이어 참조를 넣는다 (씬에 저장 → 편집 화면의 가이드 · HUD 도 바로 동작)</summary>
        internal static void Link(GameObject cameraObject, PlayerController player)
        {
            if (cameraObject == null || player == null) return;
            var combat = player.GetComponent<PlayerCombat>();
            var framing = cameraObject.GetComponent<CameraFraming>();
            var director = cameraObject.GetComponent<MapCameraDirector>();
            if (framing != null) { framing.target = player; if (director != null) framing.director = director; }
            if (director != null) director.target = player;
            var guide = cameraObject.GetComponent<CompositionGuide>();
            if (guide != null) { guide.framing = framing; guide.player = player; guide.combat = combat; }
            var hud = cameraObject.GetComponent<VirtualHud>();
            if (hud != null) { hud.player = player; hud.combat = combat; }
            var link = cameraObject.GetComponent<CameraPlayerLink>();
            if (link != null) link.player = player;
            RecordAll(cameraObject);
        }

        /// <summary>스크립트로 바꾼 프리팹 인스턴스 값을 씬에 기록한다 (안 하면 다시 열 때 사라질 수 있음)</summary>
        internal static void RecordAll(GameObject go)
        {
            if (go == null || !PrefabUtility.IsPartOfPrefabInstance(go)) return;
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
                if (c != null) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        internal static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        // ───────────────────────── 기존 씬 바꾸기 ─────────────────────────

        [MenuItem("Exiled/프리팹/열린 씬을 프리팹으로 바꾸기", priority = 31)]
        static void ConvertOpenMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Exiled", "Play 를 멈춘 뒤 실행하세요.", "확인"); return; }
            Scene scene = SceneManager.GetActiveScene();
            if (!EditorUtility.DisplayDialog("Exiled", $"{scene.name} 의 플레이어 · 카메라를 프리팹으로 바꿉니다.\n바꾼 뒤 씬을 확인하고 저장하세요 (Ctrl+Z 로 되돌릴 수 있음).", "바꾸기", "취소")) return;
            if (!EnsurePrefabs()) return;
            var report = new StringBuilder();
            if (ConvertScene(scene, report)) EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Exiled] " + Action + "\n" + report);
            EditorUtility.DisplayDialog("Exiled", report.ToString(), "확인");
        }

        [MenuItem("Exiled/프리팹/모든 씬을 프리팹으로 바꾸기", priority = 32)]
        static void ConvertAllMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Exiled", "Play 를 멈춘 뒤 실행하세요.", "확인"); return; }
            List<string> paths = FindScenesWithPlayer();
            if (paths.Count == 0) { EditorUtility.DisplayDialog("Exiled", "플레이어가 있는 씬이 없습니다.", "확인"); return; }
            if (!EditorUtility.DisplayDialog("Exiled",
                    "아래 씬의 플레이어 · 카메라를 프리팹으로 바꾸고 저장합니다.\n(git 으로 되돌릴 수 있게 먼저 커밋해 두세요)\n\n" + string.Join("\n", paths),
                    "바꾸고 저장", "취소"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            string back = SceneManager.GetActiveScene().path;
            var report = new StringBuilder();
            foreach (string path in paths)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                if (!EnsurePrefabs()) { report.AppendLine("프리팹을 만들지 못해 멈춤 (Console 확인)"); break; }
                if (ConvertScene(scene, report)) EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(back) && File.Exists(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            Debug.Log("[Exiled] " + Action + "\n" + report);
            EditorUtility.DisplayDialog("Exiled", report.ToString(), "확인");
        }

        /// <summary>Assets/Scenes 아래에서 PlayerController 가 들어 있는 씬</summary>
        static List<string> FindScenesWithPlayer()
        {
            var result = new List<string>();
            string scriptGuid = null;
            foreach (string g in AssetDatabase.FindAssets("PlayerController t:MonoScript"))
                if (AssetDatabase.GUIDToAssetPath(g).EndsWith("/PlayerController.cs")) scriptGuid = g;
            if (scriptGuid == null) return result;
            foreach (string g in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (File.ReadAllText(path).Contains(scriptGuid)) result.Add(path);
            }
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        static bool ConvertScene(Scene scene, StringBuilder report)
        {
            var players = FindInScene<PlayerController>(scene);
            if (players.Count != 1)
            {
                report.AppendLine($"{scene.name}: 플레이어가 {players.Count}개 — 건너뜀");
                return false;
            }
            GameObject oldPlayer = players[0].gameObject;
            GameObject oldCamera = null;
            foreach (CameraFraming f in FindInScene<CameraFraming>(scene)) { oldCamera = f.gameObject; break; }

            bool playerDone = IsInstanceOf(oldPlayer, PlayerPath);
            bool cameraDone = oldCamera == null || IsInstanceOf(oldCamera, CameraPath);
            if (playerDone && cameraDone)
            {
                report.AppendLine($"{scene.name}: 이미 프리팹");
                return false;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Action);
            var line = new StringBuilder($"{scene.name}:");
            var map = new Dictionary<Object, Object>();
            var removed = new List<GameObject>();

            PlayerController player = players[0];
            if (!playerDone)
            {
                GameObject go = Replace(oldPlayer, PlayerPath, map, line);
                player = go.GetComponent<PlayerController>();
                var oldAbilities = oldPlayer.GetComponent<PlayerAbilities>();
                var newAbilities = go.GetComponent<PlayerAbilities>();
                if (oldAbilities != null && newAbilities != null) CopyValues(oldAbilities, newAbilities);
                removed.Add(oldPlayer);
                line.Append(" 플레이어 → 프리팹");
            }
            GameObject camera = oldCamera;
            if (!cameraDone)
            {
                camera = Replace(oldCamera, CameraPath, map, line);
                removed.Add(oldCamera);
                line.Append(" · 카메라 → 프리팹");
            }

            int refs = Remap(scene, map, removed);
            foreach (GameObject go in removed) Undo.DestroyObjectImmediate(go);
            if (camera != null) Link(camera, player);
            RecordAll(player.gameObject);
            Undo.CollapseUndoOperations(group);
            report.AppendLine(line + $" (참조 {refs}개 옮김)");
            return true;
        }

        static GameObject Replace(GameObject old, string prefabPath, Dictionary<Object, Object> map, StringBuilder line)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.scene);
            Undo.RegisterCreatedObjectUndo(go, Action);
            Transform t = go.transform, o = old.transform;
            if (o.parent != null) t.SetParent(o.parent, false);
            t.SetSiblingIndex(o.GetSiblingIndex());
            t.localPosition = o.localPosition;
            t.localRotation = o.localRotation;
            t.localScale = o.localScale;
            go.name = old.name;
            go.SetActive(old.activeSelf);

            // 옛 오브젝트에만 있던 컴포넌트(씬 전용)는 덧붙임
            foreach (Component c in old.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                Type type = c.GetType();
                if (Array.IndexOf(Obsolete, type) >= 0) { line.Append($" (버림: {type.Name})"); continue; }
                if (go.GetComponent(type) != null) continue;
                if (ComponentUtility.CopyComponent(c) && ComponentUtility.PasteComponentAsNew(go))
                    line.Append($" (씬 전용 유지: {type.Name})");
            }
            foreach (Transform child in o)
                if (t.Find(child.name) == null) line.Append($" (버린 자식: {child.name})");

            MapHierarchy(o, t, map);
            return go;
        }

        /// <summary>옛 계층의 오브젝트 · 컴포넌트 → 같은 경로 · 같은 타입 순서의 새 것</summary>
        static void MapHierarchy(Transform o, Transform n, Dictionary<Object, Object> map)
        {
            map[o.gameObject] = n.gameObject;
            map[o] = n;
            var counts = new Dictionary<Type, int>();
            foreach (Component c in o.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                Type type = c.GetType();
                counts.TryGetValue(type, out int i);
                counts[type] = i + 1;
                Component[] same = n.GetComponents(type);
                if (i < same.Length) map[c] = same[i];
            }
            foreach (Transform oc in o)
            {
                Transform nc = n.Find(oc.name);
                if (nc != null) MapHierarchy(oc, nc, map);
            }
        }

        /// <summary>
        /// 씬의 모든 컴포넌트에서 옛 오브젝트를 가리키던 참조를 새 것으로 바꾼다 (지울 옛 계층은 건너뜀).
        /// Transform 은 건너뛴다: 부모의 자식 목록(m_Children)까지 바꾸면 새 오브젝트가 두 번 연결되고
        /// 옛 오브젝트를 지울 때 'childIter != childIndices.end()' 오류가 난다 (부모 · 자식 관계는 Replace 에서 SetParent 로 이미 맞춤)
        /// </summary>
        static int Remap(Scene scene, Dictionary<Object, Object> map, List<GameObject> removed)
        {
            var skip = new HashSet<Transform>();
            foreach (GameObject go in removed)
                foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) skip.Add(t);

            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Component c in root.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || skip.Contains(c.transform)) continue;
                    var so = new SerializedObject(c);
                    SerializedProperty it = so.GetIterator();
                    bool changed = false;
                    while (it.Next(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                        Object v = it.objectReferenceValue;
                        if (v == null || !map.TryGetValue(v, out Object nv)) continue;
                        it.objectReferenceValue = nv;
                        changed = true;
                        count++;
                    }
                    if (changed) so.ApplyModifiedProperties();
                }
            }
            return count;
        }

        static void CopyValues(Component from, Component to)
        {
            var src = new SerializedObject(from);
            var dst = new SerializedObject(to);
            SerializedProperty it = src.GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.name == "m_Script") continue;
                dst.CopyFromSerializedProperty(it);
            }
            dst.ApplyModifiedProperties();
        }

        static bool IsInstanceOf(GameObject go, string prefabPath)
        {
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(go)) return false;
            return PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == prefabPath;
        }

        static List<T> FindInScene<T>(Scene scene) where T : Component
        {
            var list = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects())
                list.AddRange(root.GetComponentsInChildren<T>(true));
            return list;
        }
    }
}
