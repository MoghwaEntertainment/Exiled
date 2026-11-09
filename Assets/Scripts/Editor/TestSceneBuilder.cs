using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Exiled.EditorTools
{
    /// <summary>
    /// 메뉴: Exiled > 테스트 씬 생성
    /// 플레이어 + 카메라(화면 구성) + 길막 기믹 갤러리를 자동으로 만든다.
    /// 수치 에셋(Assets/Data/*.asset)이 이미 있으면 그대로 재사용하므로 튜닝 값은 유지된다.
    /// </summary>
    public static class TestSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/MovementTest.unity";
        const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";
        const string SpritePath = "Assets/Art/Placeholder/White.png";
        const string NoFrictionPath = "Assets/Data/NoFriction.physicsMaterial2D";
        const string MoveStatsPath = "Assets/Data/PlayerMovementStats.asset";
        const string CombatStatsPath = "Assets/Data/PlayerCombatStats.asset";
        const string ControlsPath = "Assets/Resources/ExiledControls.inputactions";

        static Sprite white;
        static PhysicsMaterial2D noFriction;

        static readonly Color GroundColor = new Color(0.22f, 0.24f, 0.28f);
        static readonly Color WallColor = new Color(0.34f, 0.38f, 0.45f);
        static readonly Color NoClimbColor = new Color(0.13f, 0.14f, 0.17f);
        static readonly Color SpikeColor = new Color(0.85f, 0.2f, 0.25f);
        static readonly Color WoodColor = new Color(0.55f, 0.35f, 0.15f);
        static readonly Color StoneColor = new Color(0.55f, 0.55f, 0.6f);
        static readonly Color DoorColor = new Color(0.2f, 0.3f, 0.6f);
        static readonly Color KnockColor = new Color(0.95f, 0.55f, 0.15f);
        static readonly Color CeilingBreakColor = new Color(0.6f, 0.4f, 0.75f);
        static readonly Color DummyColor = new Color(0.8f, 0.3f, 0.3f);

        [MenuItem("Exiled/테스트 씬 생성 (이동·전투·길막)", priority = 0)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Exiled", "MovementTest 씬이 이미 있습니다.\n다시 만들까요? (씬만 덮어쓰고 수치 에셋은 유지)", "덮어쓰기", "취소"))
                return;

            EnsureFolder("Assets/Art/Placeholder");
            EnsureFolder("Assets/Data");
            EnsureFolder("Assets/Scenes");

            white = GetOrCreateWhiteSprite();
            noFriction = GetOrCreateNoFriction();
            var moveStats = GetOrCreateAsset<PlayerMovementStats>(MoveStatsPath);
            var combatStats = GetOrCreateAsset<PlayerCombatStats>(CombatStatsPath);

            // SampleScene(카메라 + Global Light 2D)을 복사해서 시작
            Scene scene;
            if (File.Exists(TemplateScenePath))
            {
                if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
                AssetDatabase.CopyAsset(TemplateScenePath, ScenePath);
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }

            PlayerController player = BuildPlayer(moveStats, combatStats);
            BuildLevel();
            SetupCamera(player);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = player.gameObject;
            EditorGUIUtility.PingObject(player.gameObject);
            Debug.Log("[Exiled] 테스트 씬 생성 완료: " + ScenePath + "  (Play → F1 가이드 / F2 HUD / Esc 환경설정)");
        }

        // ───────────────────────── 플레이어 ─────────────────────────

        static PlayerController BuildPlayer(PlayerMovementStats moveStats, PlayerCombatStats combatStats)
        {
            var go = new GameObject("Player");
            go.transform.position = new Vector3(0f, 0.02f, 0f);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

            var capsule = go.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.size = new Vector2(0.9f, 1.8f);   // 판정 (화면 박스 8%x15% 중 몸통)
            capsule.offset = new Vector2(0f, 0.9f);    // 피벗 = 발
            capsule.sharedMaterial = noFriction;

            SpriteRenderer body = MakeSprite("Body", go.transform, new Vector2(0f, 0.9f), new Vector2(0.9f, 1.8f), new Color(0.35f, 0.6f, 1f), 10);
            SpriteRenderer facing = MakeSprite("Facing", go.transform, new Vector2(0.25f, 1.45f), new Vector2(0.22f, 0.22f), Color.white, 11);
            SpriteRenderer rope = MakeSprite("GrappleRope", go.transform, Vector2.zero, new Vector2(1f, 0.07f), new Color(0.85f, 0.85f, 0.85f), 9);
            rope.enabled = false;
            SpriteRenderer hitbox = MakeSprite("HitboxTemplate", go.transform, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.35f), 20);
            hitbox.enabled = false;
            SpriteRenderer charge = MakeSprite("ChargeBar", go.transform, new Vector2(0f, 2.15f), new Vector2(1.2f, 0.12f), new Color(0.4f, 0.8f, 1f), 21);
            charge.gameObject.SetActive(false);

            var gameInput = go.AddComponent<GameInput>();
            gameInput.actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            go.AddComponent<SettingsMenu>().input = gameInput;
            var abilities = go.AddComponent<PlayerAbilities>();

            var controller = go.AddComponent<PlayerController>();
            controller.stats = moveStats;
            controller.input = gameInput;
            controller.abilities = abilities;
            controller.bodyRenderer = body;
            controller.facingIndicator = facing.transform;
            controller.ropeRenderer = rope;

            var combat = go.AddComponent<PlayerCombat>();
            combat.stats = combatStats;
            combat.input = gameInput;
            combat.controller = controller;
            combat.abilities = abilities;
            combat.hitboxTemplate = hitbox;
            combat.chargeBar = charge;

            return controller;
        }

        // ───────────────────────── 카메라 ─────────────────────────

        static void SetupCamera(PlayerController player)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f);

            var framing = cam.GetComponent<CameraFraming>();
            if (framing == null) framing = cam.gameObject.AddComponent<CameraFraming>();
            framing.target = player;
            framing.characterHeight = 1.8f;
            framing.characterScreenHeight = 0.15f;
            framing.characterScreenWidth = 0.08f;
            framing.floorScreenHeight = 0.20f;
            cam.orthographicSize = framing.OrthoSize;
            Vector3 p = player.transform.position;
            cam.transform.position = new Vector3(p.x, p.y + framing.FloorToCenterOffset, -10f);

            var guide = cam.GetComponent<CompositionGuide>();
            if (guide == null) guide = cam.gameObject.AddComponent<CompositionGuide>();
            guide.framing = framing;
            guide.player = player;
            guide.combat = player.GetComponent<PlayerCombat>();
        }

        // ───────────────────────── 레벨 (길막 갤러리) ─────────────────────────

        static void BuildLevel()
        {
            Transform root = new GameObject("Level").transform;

            // 바닥 / 경계
            Block(root, "Ground", -30f, -3f, 147f, 0f, GroundColor);
            Block(root, "Wall_Left (벽타기 가능)", -12f, 0f, -10f, 16f, WallColor);
            Block(root, "Wall_End", 145f, 0f, 147f, 20f, NoClimbColor).AddComponent<NonClimbable>();

            // 0. 시작 / 기본 이동
            Label(root, 0f, 7.6f, "시작  ·  F1 화면 구성 가이드  ·  F2 HUD  ·  Esc 환경설정(키 배치)");
            Label(root, -8.5f, 8.8f, "← 벽타기 (슬라이드 / 벽 점프)");
            Block(root, "Platform_3.4m", -7f, 3.1f, -4f, 3.4f, WallColor);
            Label(root, -5.5f, 4.3f, "발판 3.4m (최대 점프 3.5m)");
            var dummy = Block(root, "Dummy (연습 더미)", 5.6f, 0f, 6.4f, 1.8f, DummyColor).AddComponent<Breakable>();
            dummy.indestructible = true;
            Label(root, 6f, 2.6f, "연습 더미 (아래 베기 포고 가능)");

            // 1. 높은 길 → 이단 점프 (일반 점프 최대 3.5m)
            NoClimb(root, "HighPath 5.5m (이단 점프)", 14f, 0f, 22f, 5.5f);
            Label(root, 11f, 7.2f, "높은 길 5.5m → 이단 점프");

            // 2. 먼 거리 플랫폼 → 공중 대시
            //    달리기 점프+이단 점프 ≈ 7.3m, 점프+공중 대시 ≈ 8.2m, 셋 다 ≈ 11.2m
            NoClimb(root, "AirDash_PlatformA", 26f, 0f, 30f, 2.5f);
            Spikes(root, "AirDash_Pit 10m", 30f, 0f, 40f, 0.5f);
            NoClimb(root, "AirDash_PlatformB", 40f, 0f, 44f, 2.5f);
            Label(root, 35f, 6.2f, "간격 10m → 이단 점프 + 공중 대시");

            // 3. 가시 → 점프 아래 베기 (포고)
            Spikes(root, "SpikeField 20m", 46f, 0f, 66f, 0.5f);
            Label(root, 56f, 4.5f, "가시밭 20m → 점프 아래 베기 (포고)");

            // 4. 나무 → 창 (불)
            var wood = NoClimb(root, "Wood (불로 태우기)", 71f, 0f, 72f, 14f, WoodColor).AddComponent<Breakable>();
            wood.requirement = BreakRequirement.Fire;
            wood.breakDelay = 0.4f;
            Label(root, 69.5f, 6.4f, "나무 → 창(불): 체인지 + 공격");

            // 5. 단단한 돌 → 망치 차지
            var stone = NoClimb(root, "HardStone (망치 차지)", 77f, 0f, 78.5f, 14f, StoneColor).AddComponent<Breakable>();
            stone.requirement = BreakRequirement.Charged;
            stone.health = 5f;
            Label(root, 75f, 7.4f, "단단한 돌 → 망치 차지: 체인지 + 스킬 홀드");

            // 6. 전력 연결 → 망치 (전기)
            GameObject door1 = NoClimb(root, "Door_Power", 87f, 0f, 88f, 14f, DoorColor);
            GameObject nodeGo = Trigger(root, "PowerNode", 82.6f, 0.9f, 83.4f, 1.9f, new Color(0.25f, 0.3f, 0.4f));
            var node = nodeGo.AddComponent<PowerNode>();
            node.deactivateOnPowered = new[] { door1 };
            Label(root, 83f, 3.2f, "전력 노드 → 망치(전기)로 치면 문 열림");

            // 7. 최대 높이 쳐내기 구조물 (주변에 벽 없음) → 점프 돌진
            GameObject door2 = NoClimb(root, "Door_Knock", 100f, 0f, 101f, 4.2f, DoorColor);
            NoClimb(root, "Wall_AboveDoor_Knock", 100f, 4.2f, 101f, 14f);
            GameObject knockGo = Trigger(root, "KnockTarget (돌진)", 94.5f, 3.9f, 95.5f, 4.9f, KnockColor);
            var knock = knockGo.AddComponent<Breakable>();
            knock.requirement = BreakRequirement.Rush;
            knock.flyAway = true;
            knock.deactivateOnBreak = new[] { door2 };
            Label(root, 94f, 6.6f, "최대 높이 구조물 → 점프 후 돌진 (체인지 + 공격)");

            // 8. 천장 부수기 + 아주 높은 곳 → 슈퍼 점프
            Block(root, "Ceiling_L", 101f, 4.2f, 106f, 4.8f, WallColor);
            var ceiling = Block(root, "Ceiling_Break (슈퍼 점프)", 106f, 4.2f, 108f, 4.8f, CeilingBreakColor).AddComponent<Breakable>();
            ceiling.requirement = BreakRequirement.SuperJump;
            Block(root, "Ceiling_R", 108f, 4.2f, 110f, 4.8f, WallColor);
            NoClimb(root, "HighLedge 7m (이단 점프 최대 6.3m)", 110f, 0f, 118f, 7f);
            Label(root, 105.5f, 2.8f, "천장 부수기 → 위 + 체인지 + 스킬 (슈퍼 점프 8m)");

            // 9. 갈고리
            Spikes(root, "Grapple_Pit 14m", 118f, 0f, 132f, 0.5f);
            GrapplePointAt(root, 122f, 10.5f);
            GrapplePointAt(root, 127f, 10.5f);
            NoClimb(root, "Grapple_PlatformEnd", 132f, 0f, 140f, 7f);
            Label(root, 124.5f, 12.8f, "갈고리 — 잡을 수 있는 포인트는 흰색");
            Label(root, 136f, 9.2f, "끝");
        }

        // ───────────────────────── 헬퍼 ─────────────────────────

        static GameObject Block(Transform parent, string name, float xMin, float yMin, float xMax, float yMax, Color color, bool solid = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
            go.transform.localScale = new Vector3(xMax - xMin, yMax - yMin, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = white;
            sr.color = color;
            if (solid)
            {
                var box = go.AddComponent<BoxCollider2D>();
                box.size = Vector2.one;
                box.sharedMaterial = noFriction;
            }
            return go;
        }

        static GameObject NoClimb(Transform parent, string name, float xMin, float yMin, float xMax, float yMax)
            => NoClimb(parent, name, xMin, yMin, xMax, yMax, NoClimbColor);

        static GameObject NoClimb(Transform parent, string name, float xMin, float yMin, float xMax, float yMax, Color color)
        {
            var go = Block(parent, name, xMin, yMin, xMax, yMax, color);
            go.AddComponent<NonClimbable>();
            return go;
        }

        static GameObject Trigger(Transform parent, string name, float xMin, float yMin, float xMax, float yMax, Color color)
        {
            var go = Block(parent, name, xMin, yMin, xMax, yMax, color, false);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = Vector2.one;
            box.isTrigger = true;
            go.GetComponent<SpriteRenderer>().sortingOrder = 2;
            return go;
        }

        static GameObject Spikes(Transform parent, string name, float xMin, float yMin, float xMax, float yMax)
        {
            var go = Trigger(parent, name, xMin, yMin, xMax, yMax, SpikeColor);
            go.AddComponent<Exiled.Spikes>();
            return go;
        }

        static void GrapplePointAt(Transform parent, float x, float y)
        {
            var go = new GameObject("GrapplePoint");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y, 0f);
            SpriteRenderer sr = MakeSprite("Visual", go.transform, Vector2.zero, new Vector2(0.45f, 0.45f), new Color(0.6f, 0.9f, 0.4f), 5);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var gp = go.AddComponent<GrapplePoint>();
            gp.spriteRenderer = sr;
        }

        static void Label(Transform parent, float x, float y, string text)
        {
            var go = new GameObject("Label: " + text);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y, 0f);
            go.AddComponent<WorldLabel>().text = text;
        }

        static SpriteRenderer MakeSprite(string name, Transform parent, Vector2 localPos, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = white;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        // ───────────────────────── 에셋 ─────────────────────────

        static Sprite GetOrCreateWhiteSprite()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
            if (existing != null) return existing;

            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var pixels = new Color32[32 * 32];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(SpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f; // 32px = 1m → 스케일 = 크기(m)
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        }

        static PhysicsMaterial2D GetOrCreateNoFriction()
        {
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionPath);
            if (mat != null) return mat;
            mat = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(mat, NoFrictionPath);
            return mat;
        }

        static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
