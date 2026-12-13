using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Exiled.EditorTools
{
    static class ExcelMapImporter
    {
        const string Menu = "Exiled/엑셀 맵 생성 · 갱신";
        const string Folder = "Assets/Scenes/ExcelMaps";
        const string RootName = "[Exiled.ExcelMap] Generated Terrain";
        const string Action = "엑셀 맵 생성 · 갱신";

        [MenuItem(Menu, true)]
        static bool CanImport() => !EditorApplication.isPlayingOrWillChangePlaymode
            && PrefabStageUtility.GetCurrentPrefabStage() == null;

        [MenuItem(Menu, priority = 2)]
        static void Import()
        {
            string maps = Path.GetFullPath("Maps");
            string file = EditorUtility.OpenFilePanel(Action, Directory.Exists(maps) ? maps : "", "xlsx");
            if (string.IsNullOrEmpty(file)) return;
            try
            {
                var map = ExcelMapData.Parse(XlsxReader.ReadSheet(file, "Map"));
                map.CameraRows = XlsxReader.ReadSheet(file, "Camera", optional: true);
                map.DecorRows = XlsxReader.ReadSheet(file, "Decor", optional: true);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Placeholder/White.png");
                var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>("Assets/Data/NoFriction.physicsMaterial2D");
                if (!sprite || !material)
                    throw new InvalidOperationException("White.png 또는 NoFriction.physicsMaterial2D가 없습니다.");

                string path = $"{Folder}/{map.SceneName}.unity";
                bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
                if (!exists && File.Exists(path))
                    throw new IOException($"씬을 읽을 수 없습니다. 파일을 확인하세요.\n{path}");

                string prompt = exists
                    ? $"'{RootName}' 루트와 그 아래 모든 오브젝트를 교체합니다. 변경 후 직접 저장하세요."
                    : "새 씬을 추가로 열고 처음 한 번 저장합니다.";
                prompt += map.SpawnCell == null ? "\n지형만 생성합니다. 기존 자동 생성 주인공과 카메라도 제거됩니다."
                    : $"\n주인공 시작점 {map.SpawnCell} · 추적 카메라 및 UI 포함";
                if (!EditorUtility.DisplayDialog(Action,
                    $"{path}\n{map.Width} × {map.Height}칸 · 블록 {map.Blocks.Count}개\n\n{prompt}",
                    exists ? "갱신" : "생성", "취소")) return;

                Scene scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded)
                {
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                        if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                            throw new InvalidOperationException("이름 없는 씬을 먼저 저장하거나 닫은 뒤 다시 시도하세요.");
                }
                if (!exists)
                {
                    if (!AssetDatabase.IsValidFolder(Folder)
                        && string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Scenes", "ExcelMaps")))
                        throw new IOException($"폴더 생성 실패 — {Folder}");
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                }
                else if (!scene.isLoaded)
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

                try
                {
                    Replace(scene, map, sprite, material, exists ? null : path);
                }
                catch
                {
                    if (!exists && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    throw;
                }
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog(Action, $"{file}\n{e.Message}", "확인");
            }
        }

        static void Replace(Scene scene, ExcelMapData map, Sprite sprite, PhysicsMaterial2D material, string newPath)
        {
            var roots = scene.GetRootGameObjects().Where(obj => obj.name == RootName).ToArray();
            if (newPath == null && roots.Length != 1)
                throw new InvalidOperationException($"기존 씬에서 '{RootName}' 루트를 하나만 찾을 수 있어야 합니다.\n{scene.path}");

            if (map.SpawnCell != null && scene.GetRootGameObjects().Any(obj => obj.name != RootName &&
                (obj.GetComponentInChildren<PlayerController>(true) ||
                 obj.GetComponentsInChildren<Camera>(true).Any(cam => cam.CompareTag("MainCamera")))))
                throw new InvalidOperationException("이 씬에 수동 배치한 주인공 또는 메인 카메라가 있습니다. 중복 생성을 중단합니다.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Action);
            GameObject root = null;
            try
            {
                root = new GameObject(RootName);
                if (root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
                foreach (var block in map.Blocks)
                    CreateBlock(root.transform, block, sprite, material);

                if (map.SpawnCell != null)
                {
                    var player = TestSceneBuilder.BuildMapPlayer(root.transform, sprite, material);
                    player.transform.localPosition = new Vector3(map.SpawnX + .5f, map.SpawnY + .02f, 0);
                    CreateCamera(root.transform, player, map);
                }
                if (map.DecorRows != null && map.DecorRows.TryGetValue(1, out var header)
                    && header.TryGetValue(0, out var theme) && theme.Trim() == "CottonNight")
                    CottonNightBuilder.Apply(root.transform, map);
                Undo.RegisterCreatedObjectUndo(root, Action);
                if (roots.Length == 1) Undo.DestroyObjectImmediate(roots[0]);
                EditorSceneManager.MarkSceneDirty(scene);
                if (newPath != null && (File.Exists(newPath) || !EditorSceneManager.SaveScene(scene, newPath)))
                    throw new IOException($"새 씬 저장 실패 — {newPath}");
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                if (root) UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
            Selection.activeGameObject = root;
            if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
        }

        internal static RectInt Range(ExcelMapData map, string first, string last, int row, string sheet = "Camera")
        {
            Vector2Int Cell(string address)
            {
                var match = System.Text.RegularExpressions.Regex.Match(address.ToUpperInvariant(), @"^([A-Z]{1,3})([1-9][0-9]{0,6})$");
                if (!match.Success) throw new InvalidDataException($"{sheet}!{row}행 — 셀 주소 오류 '{address}' (예: A2)");
                int x = 0;
                foreach (char c in match.Groups[1].Value) x = x * 26 + c - 'A' + 1;
                int r = int.Parse(match.Groups[2].Value);
                if (x > map.Width || r < 2 || r > map.Height + 1)
                    throw new InvalidDataException($"{sheet}!{row}행 — {address}가 Map 범위를 벗어납니다.");
                return new Vector2Int(x - 1, map.Height + 1 - r);
            }
            var a = Cell(first);
            var b = Cell(last);
            if (a.x > b.x || a.y < b.y)
                throw new InvalidDataException($"{sheet}!{row}행 — 왼쪽 위, 오른쪽 아래 순서로 입력하세요.");
            return new RectInt(a.x, b.y, b.x - a.x + 1, a.y - b.y + 1);
        }

        static void ConfigureRegions(Transform root, ExcelMapData map, MapCameraTable table)
        {
            var full = new RectInt(0, 0, map.Width, map.Height);
            var zones = new System.Collections.Generic.List<(string index, RectInt rect)>();
            var areas = new System.Collections.Generic.Dictionary<string, RectInt>();
            if (map.CameraRows != null)
            {
                foreach (var pair in map.CameraRows)
                {
                    int r = pair.Key;
                    string Value(int col) => pair.Value.TryGetValue(col, out var v) ? v.Trim() : "";
                    if (r == 1)
                    {
                        if (Value(0) != "Index" || Value(1) != "From" || Value(2) != "To")
                            throw new InvalidDataException("Camera 첫 행은 Index, From, To 순서로 입력하세요.");
                        continue;
                    }
                    if (Enumerable.Range(0, 5).All(i => Value(i) == "")) continue;
                    var row = table.Find(Value(0));
                    if (row == null) throw new InvalidDataException($"Camera!A{r} — MapCamera에 등록되지 않은 Index '{Value(0)}'");
                    var zone = Range(map, Value(1), Value(2), r);
                    if (zones.Any(z => z.rect.Overlaps(zone) && (long)z.rect.width * z.rect.height == (long)zone.width * zone.height))
                        throw new InvalidDataException($"Camera!{r}행 — 크기가 같은 구역끼리 겹칠 수 없습니다.");
                    zones.Add((row.index, zone));
                    bool custom = Value(3) != "" || Value(4) != "";
                    if (custom && !row.HasArea)
                        throw new InvalidDataException($"Camera!D{r} — {row.index}에 CamArea_Index가 없습니다.");
                    if (!row.HasArea) continue;
                    var area = custom ? Range(map, Value(3), Value(4), r) : zone;
                    if (areas.TryGetValue(row.camAreaIndex, out var old) && !old.Equals(area))
                        throw new InvalidDataException($"Camera!{r}행 — 영역 {row.camAreaIndex}의 범위가 서로 다릅니다.");
                    areas[row.camAreaIndex] = area;
                }
            }
            if (zones.Count == 0 && table.Find("1010") != null) zones.Add(("1010", full));

            GameObject Region(string name, RectInt rect)
            {
                var obj = new GameObject(name);
                obj.transform.SetParent(root, false);
                obj.transform.localPosition = rect.center;
                var box = obj.AddComponent<BoxCollider2D>();
                box.size = new Vector2(rect.width, rect.height);
                box.isTrigger = true;
                return obj;
            }
            Region("CameraArea_Default", full).AddComponent<CameraArea>().index = "";
            foreach (var item in areas)
                Region("CameraArea_" + item.Key, item.Value).AddComponent<CameraArea>().index = item.Key;
            foreach (var item in zones)
                Region("CameraZone_" + item.index, item.rect).AddComponent<CameraZone>().index = item.index;
        }

        static void CreateCamera(Transform root, PlayerController player, ExcelMapData map)
        {
            // 카메라 프리팹 (Assets/Prefabs/MainCamera.prefab, CorePrefabs). 못 만들면 예전처럼 코드로 조립
            Camera fromPrefab = CorePrefabs.InstantiateCamera(root, player);
            if (fromPrefab != null)
            {
                ConfigureCamera(root, player, map, fromPrefab, fromPrefab.GetComponent<CameraFraming>());
                return;
            }
            var go = new GameObject("Main Camera");
            go.transform.SetParent(root, false);
            go.tag = "MainCamera";
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.07f, .08f, .11f);
            go.AddComponent<AudioListener>();
            var framing = go.AddComponent<CameraFraming>();
            framing.target = player;
            ConfigureCamera(root, player, map, camera, framing);
        }

        internal static void ConfigureCamera(Transform root, PlayerController player, ExcelMapData map,
            Camera camera, CameraFraming framing)
        {
            var table = AssetDatabase.LoadAssetAtPath<MapCameraTable>(MapCameraImporter.AssetPath);
            if (!table || table.rows.Count == 0)
                throw new InvalidDataException("Exiled → 테이블 → 게임 반영 (MapCamera)을 먼저 실행하세요.");
            ConfigureRegions(root, map, table);
            TestSceneBuilder.ConfigureMapCamera(camera, player, table);
            var go = camera.gameObject;
            var combat = player.GetComponent<PlayerCombat>();
            var hud = CorePrefabs.GetOrAdd<VirtualHud>(go);
            hud.player = player;
            hud.combat = combat;
            var guide = CorePrefabs.GetOrAdd<CompositionGuide>(go);
            guide.framing = framing;
            guide.player = player;
            guide.combat = combat;
            guide.showGuide = guide.showHud = false;

            // GameInput은 메뉴가 없을 때만 추가한다. 여러 씬이 열려도 이 맵의 HUD를 사용한다.
            var pause = CorePrefabs.GetOrAdd<PauseMenu>(player.gameObject);
            pause.input = player.input;
            pause.combat = combat;
            pause.hud = hud;
            camera.orthographicSize = framing.OrthoSize;
            go.transform.position = player.transform.position + new Vector3(0, framing.FloorToCenterOffset, -10);
            CorePrefabs.RecordAll(go);
            CorePrefabs.RecordAll(player.gameObject);
        }

        static void CreateBlock(Transform parent, ExcelMapData.Block block, Sprite sprite, PhysicsMaterial2D material)
        {
            var obj = new GameObject($"Tile {block.Type} ({block.X}, {block.Y})");
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = new Vector3(block.X + block.Width * .5f, block.Y + block.Height * .5f, 0);
            obj.transform.localScale = new Vector3(block.Width, block.Height, 1);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = block.Type == 1 ? new Color32(82, 98, 122, 255)
                : block.Type == 2 ? new Color32(8, 119, 95, 255) : new Color32(168, 68, 37, 255);
            var box = obj.AddComponent<BoxCollider2D>();
            box.size = Vector2.one;
            box.isTrigger = false;
            box.sharedMaterial = material;
            if (block.Type == 3) obj.AddComponent<NonClimbable>();
        }
    }
}

