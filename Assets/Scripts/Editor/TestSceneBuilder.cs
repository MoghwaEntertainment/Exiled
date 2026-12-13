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
    /// 플레이어 + 카메라(화면 구성) + 기초 기능 테스트 룸(길막 기믹 갤러리) + 카메라 기능 테스트 룸을 자동으로 만든다.
    /// 메뉴: Exiled > 카메라 테스트 룸 추가 · 갱신 — 지금 열린 씬에 카메라 룸만 다시 만든다 (다른 것은 그대로)
    /// 수치 에셋(Assets/Data/*.asset)이 이미 있으면 그대로 재사용하므로 튜닝 값은 유지된다.
    /// </summary>
    public static class TestSceneBuilder
    {
        internal const string ScenePath = "Assets/Scenes/MovementTest.unity";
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
        static readonly Color BlockerColor = new Color(1f, 0.45f, 0.1f, 0.45f);
        static readonly Color EdgeBlockerColor = new Color(0.7f, 0.25f, 0.1f, 0.6f);
        static readonly Color MarkerColor = new Color(0.45f, 0.5f, 0.58f);

        const string RoomsRootName = "TestRooms";
        const string CameraRoomName = "CameraTestRoom";
        /// <summary>카메라 룸 시작 x (기초 룸은 x -30 ~ 147)</summary>
        const float CamRoomX = 300f;
        /// <summary>카메라 룸 · 카메라 수치 세팅 버전. 올리면 다음 Play 때 자동으로 다시 세팅</summary>
        internal const int CameraSetupVersion = 6;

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

            // 플레이어 · 카메라는 프리팹 (Assets/Prefabs, CorePrefabs). 프리팹을 못 만들면 예전처럼 코드로 조립
            PlayerController player = CorePrefabs.InstantiatePlayer(null);
            if (player != null) player.transform.position = new Vector3(0f, 0.02f, 0f);
            else player = BuildPlayer(moveStats, combatStats);
            BuildLevel();
            BuildCameraRoom();
            SetupCamera(player);
            SetupCameraSystems(Camera.main, player, BuildSpawns());

            CorePrefabs.RecordAll(player.gameObject);
            if (Camera.main != null) CorePrefabs.RecordAll(Camera.main.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = player.gameObject;
            EditorGUIUtility.PingObject(player.gameObject);
            Debug.Log("[Exiled] 테스트 씬 생성 완료: " + ScenePath + "  (Play → F1 가이드 / F2 디버그 HUD / F3 가상 UI / F4 입력 표시 / F5·F6 룸 이동 / Esc 환경설정)");
        }

        /// <summary>씬에 카메라 룸과 룸 이동 메뉴가 들어 있는가</summary>
        internal static bool HasCameraRoom(Scene scene)
        {
            bool room = false, menu = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == CameraRoomName) room = true;
                TestRoomMenu m = root.GetComponentInChildren<TestRoomMenu>(true);
                if (m != null && m.setupVersion >= CameraSetupVersion) menu = true;
            }
            return room && menu;
        }

        [MenuItem("Exiled/카메라 테스트 룸 추가 · 갱신 (현재 씬)", priority = 1)]
        public static void RebuildCameraRoom()
        {
            var player = Object.FindAnyObjectByType<PlayerController>();
            Camera cam = Camera.main;
            if (player == null || cam == null || cam.GetComponent<CameraFraming>() == null)
            {
                EditorUtility.DisplayDialog("Exiled", "플레이어와 CameraFraming 카메라가 있는 씬(MovementTest)을 열고 실행하세요.", "확인");
                return;
            }
            EnsureFolder("Assets/Art/Placeholder");
            EnsureFolder("Assets/Data");
            white = GetOrCreateWhiteSprite();
            noFriction = GetOrCreateNoFriction();

            foreach (string rootName in new[] { CameraRoomName, RoomsRootName })
            {
                GameObject old = GameObject.Find(rootName);
                if (old != null) Undo.DestroyObjectImmediate(old);
            }
            BuildCameraRoom();
            SetupCameraSystems(cam, player, BuildSpawns());

            Scene scene = player.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Exiled] 카메라 테스트 룸 갱신 완료 (Play → F5 기초 룸 / F6 카메라 룸)");
        }

        // ───────────────────────── 플레이어 ─────────────────────────

        /// <summary>맵 생성기용 플레이어 — 플레이어 프리팹을 놓는다. 프리팹을 못 만들면 코드로 조립</summary>
        internal static PlayerController BuildMapPlayer(Transform parent, Sprite sprite, PhysicsMaterial2D material)
        {
            PlayerController fromPrefab = CorePrefabs.InstantiatePlayer(parent);
            return fromPrefab != null ? fromPrefab : BuildRawMapPlayer(parent, sprite, material);
        }

        /// <summary>코드로 조립한 플레이어 (+ 리그). 플레이어 프리팹의 원본 구성</summary>
        internal static PlayerController BuildRawMapPlayer(Transform parent, Sprite sprite, PhysicsMaterial2D material)
        {
            var movement = AssetDatabase.LoadAssetAtPath<PlayerMovementStats>(MoveStatsPath);
            var combat = AssetDatabase.LoadAssetAtPath<PlayerCombatStats>(CombatStatsPath);
            if (!movement || !combat || !AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath)
                || !AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigBuilder.PrefabPath))
                throw new System.InvalidOperationException("주인공 이동·전투 설정, 입력 또는 PlayerRig 프리팹이 없습니다.");
            var oldSprite = white;
            var oldMaterial = noFriction;
            try
            {
                white = sprite;
                noFriction = material;
                var player = BuildPlayer(movement, combat, parent);
                if (!PlayerRigSetup.Attach(player.gameObject))
                    throw new System.InvalidOperationException("주인공 리그 연결 실패");
                return player;
            }
            finally { white = oldSprite; noFriction = oldMaterial; }
        }

        static PlayerController BuildPlayer(PlayerMovementStats moveStats, PlayerCombatStats combatStats, Transform parent = null)
        {
            var go = new GameObject("Player");
            if (parent) go.transform.SetParent(parent, false);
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
            capsule.size = new Vector2(1f, 1.5f);     // 판정 = 화면 박스 6.25% x 16.7% (화면 16 x 9m)
            capsule.offset = new Vector2(0f, 0.75f);   // 피벗 = 발
            capsule.sharedMaterial = noFriction;

            SpriteRenderer body = MakeSprite("Body", go.transform, new Vector2(0f, 0.75f), new Vector2(1f, 1.5f), new Color(0.35f, 0.6f, 1f), 10);
            SpriteRenderer facing = MakeSprite("Facing", go.transform, new Vector2(0.3f, 1.2f), new Vector2(0.22f, 0.22f), Color.white, 11);
            SpriteRenderer rope = MakeSprite("GrappleRope", go.transform, Vector2.zero, new Vector2(1f, 0.07f), new Color(0.85f, 0.85f, 0.85f), 9);
            rope.enabled = false;
            SpriteRenderer hitbox = MakeSprite("HitboxTemplate", go.transform, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.35f), 20);
            hitbox.enabled = false;
            SpriteRenderer charge = MakeSprite("ChargeBar", go.transform, new Vector2(0f, 1.85f), new Vector2(1.2f, 0.12f), new Color(0.4f, 0.8f, 1f), 21);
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

            if (!parent) PlayerSpriteSetup.Attach(go); // 임시 캐릭터 스프라이트 (Resources/PlayerAnim)

            return controller;
        }

        // ───────────────────────── 카메라 ─────────────────────────

        static void SetupCamera(PlayerController player)
        {
            Camera cam = Camera.main;
            // 카메라 프리팹이 있으면 템플릿 씬의 카메라를 프리팹으로 바꾼다
            if (cam == null || !PrefabUtility.IsPartOfPrefabInstance(cam.gameObject))
            {
                Camera fromPrefab = CorePrefabs.InstantiateCamera(null, player);
                if (fromPrefab != null)
                {
                    if (cam != null) Object.DestroyImmediate(cam.gameObject);
                    cam = fromPrefab;
                }
            }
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
            framing.characterHeight = 1.5f;
            framing.characterScreenHeight = 1.5f / 9f;
            framing.characterScreenWidth = 1f / 16f;
            framing.floorScreenHeight = 1.2f / 9f;
            cam.orthographicSize = framing.OrthoSize;
            Vector3 p = player.transform.position;
            cam.transform.position = new Vector3(p.x, p.y + framing.FloorToCenterOffset, -10f);

            var guide = cam.GetComponent<CompositionGuide>();
            if (guide == null) guide = cam.gameObject.AddComponent<CompositionGuide>();
            guide.framing = framing;
            guide.player = player;
            guide.combat = player.GetComponent<PlayerCombat>();

            var hud = cam.GetComponent<VirtualHud>();
            if (hud == null) hud = cam.gameObject.AddComponent<VirtualHud>();
            hud.player = player;
            hud.combat = player.GetComponent<PlayerCombat>();
            CorePrefabs.RecordAll(cam.gameObject);
        }

        /// <summary>룸 이동 · 구역 세팅 · 화면 전환 연출</summary>
        static void SetupCameraSystems(Camera cam, PlayerController player, Transform[] spawns)
        {
            var framing = cam.GetComponent<CameraFraming>();
            var director = ConfigureMapCamera(cam, player, MapCameraImporter.Import(false));
            ConfigureRoomMenu(cam, player, spawns, framing, director);
        }

        internal static MapCameraDirector ConfigureMapCamera(Camera cam, PlayerController player, MapCameraTable table)
        {
            var framing = cam.GetComponent<CameraFraming>();
            // 카메라 기획서 수치 (씬에 저장된 예전 값을 덮어씀)
            framing.horizontalRatio = 0.4f;
            framing.turnTime = 0.5f;
            framing.airScreenHeight = 0.5f;
            framing.airGroundCheckOverride = 0f; // Jump_MaxHeight 사용
            framing.airBlendRange = 2f;
            framing.airBlendTime = 0.5f;
            framing.jumpThreshold = 0.1f;
            framing.maxLag = 1f;
            framing.catchUpTime = 0.5f;
            framing.followSmoothTime = 0.25f;
            framing.stopSpeed = 0.1f;
            framing.offsetBlendTime = 0.5f;
            framing.turnThreshold = 2f;

            var director = GetOrAdd<MapCameraDirector>(cam.gameObject);
            director.target = player;
            director.table = table;
            framing.director = director;

            GetOrAdd<ScreenFader>(cam.gameObject);
            CorePrefabs.RecordAll(cam.gameObject);

            return director;
        }

        static void ConfigureRoomMenu(Camera cam, PlayerController player, Transform[] spawns,
            CameraFraming framing, MapCameraDirector director)
        {
            var menu = GetOrAdd<TestRoomMenu>(cam.gameObject);
            menu.setupVersion = CameraSetupVersion;
            menu.player = player;
            menu.director = director;
            menu.framing = framing;
            menu.rooms = new[]
            {
                new TestRoomMenu.Room { name = "기초 기능 테스트 룸", spawn = spawns[0] },
                new TestRoomMenu.Room { name = "카메라 기능 테스트 룸", spawn = spawns[1], cameraRoom = true },
            };

            EditorUtility.SetDirty(framing);
            EditorUtility.SetDirty(director);
            EditorUtility.SetDirty(menu);
            CorePrefabs.RecordAll(cam.gameObject);
        }

        static Transform[] BuildSpawns()
        {
            Transform root = new GameObject(RoomsRootName).transform;
            Transform basic = new GameObject("Spawn_기초 기능 테스트 룸").transform;
            basic.SetParent(root, false);
            basic.position = new Vector3(0f, 0.02f, 0f);
            Transform camera = new GameObject("Spawn_카메라 기능 테스트 룸").transform;
            camera.SetParent(root, false);
            camera.position = new Vector3(CamRoomX, 0.02f, 0f);
            return new[] { basic, camera };
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        // ───────────────────────── 카메라 기능 테스트 룸 ─────────────────────────
        //  직선 코스: 1010 일반 필드 → 1011 아레나 필드 → 1012 보스 필드 (값은 MapCamera 테이블)
        //  카메라 이동 영역: 맵 전체(기본) / CameraArea_1011 (아레나, 천장 12m) / CameraArea_1012 (보스방, 천장 16m)

        static void BuildCameraRoom()
        {
            Transform root = new GameObject(CameraRoomName).transform;
            float X(float v) => CamRoomX + v;

            // 바닥 / 양 끝 벽
            Block(root, "Ground", X(-6f), -3f, X(104f), 0f, GroundColor);
            NoClimb(root, "Wall_Start", X(-6f), 0f, X(-4f), 24f);
            NoClimb(root, "Wall_End", X(100f), 0f, X(102f), 24f);

            // 기본 카메라 영역 = 맵 끝 (index 없음, 구역 영역이 없거나 해제되면 이걸 씀)
            Area(root, "", "카메라 영역 · 맵 전체 (기본)", X(-4f), -3f, X(100f), 30f, EdgeBlockerColor);

            // 2m 간격 바닥 눈금 (지연 거리 확인용)
            Transform marks = new GameObject("Markers (2m)").transform;
            marks.SetParent(root, false);
            for (int i = 0; i <= 50; i++)
            {
                float x = X(-2f + i * 2f);
                if (x > X(99f)) break;
                bool major = i % 5 == 0;
                Block(marks, "Mark", x - 0.04f, 0f, x + 0.04f, major ? 0.5f : 0.25f, MarkerColor, false);
            }

            // ── 1010 · 일반 필드 ──
            Zone(root, "1010", X(-6f), X(40f), new Color(0.3f, 0.6f, 1f, 0.07f));
            Label(root, X(2f), 6.6f, "카메라 기능 테스트 룸  ·  F5 기초 룸 / F6 카메라 룸 / F7 사망 연출 / F8 초기화");
            Label(root, X(2f), 5.6f, "← 맵 끝 = 기본 카메라 영역 끝");
            Label(root, X(18f), 6.6f, "1010 · 일반 필드  —  Offset 0 · 카메라 영역: 맵 전체 (기본)");
            Label(root, X(18f), 5.6f, "가로 4:6 · 돌아선 뒤 2m 이동하면 방향 전환 (0.5초) · 이동 중 최대 1m 지연 · 멈추면 0.5초 안에 따라잡기");
            Label(root, X(18f), 4.8f, "돌진(C)으로 1m 지연 확인 · 바닥 눈금 2m 간격 · F1 가이드 / F2 디버그");
            Block(root, "Platform_3.4m", X(26f), 3.1f, X(30f), 3.4f, WallColor);
            Block(root, "Platform_6.4m (공중 5:5)", X(32f), 6.1f, X(36f), 6.4f, WallColor);
            Label(root, X(34f), 7.6f, "6.4m 발판에서 떨어지기 / 이단 점프 → 공중 5:5");
            Label(root, X(34f), 8.4f, "발 아래 Jump_MaxHeight(3.5m) 안에 바닥이 없을 때만 세로 이동");

            // ── 1011 · 아레나 필드 ──
            Zone(root, "1011", X(40f), X(66f), new Color(1f, 0.55f, 0.15f, 0.07f));
            Area(root, "1011", "카메라 영역 1011 (아레나)", X(40f), -3f, X(66f), 12f, BlockerColor);
            Label(root, X(53f), 6.6f, "1011 · 아레나  —  Offset X_Facing +3 (바라보는 방향) · 카메라 영역 1011 (천장 12m)");
            Label(root, X(53f), 5.6f, "주황 테두리 = 카메라 이동 영역 (이 구역에 있을 때 카메라 화면이 이 안에만 머묾)");
            Block(root, "Arena_Platform_3.4m", X(44f), 3.1f, X(48f), 3.4f, WallColor);
            Block(root, "Arena_Platform_6.4m", X(58f), 6.1f, X(62f), 6.4f, WallColor);
            Label(root, X(60f), 7.6f, "발판 6.4m → 영역 천장 확인");
            GameObject switchGo = Trigger(root, "ArenaClearSwitch (트리거 1)", X(52.5f), 0.6f, X(53.5f), 1.8f, new Color(0.4f, 0.32f, 0.22f));
            switchGo.AddComponent<TriggerSwitch>().triggerIndex = "1";
            Label(root, X(53f), 3.0f, "아레나 클리어 스위치 (공격) → 트리거 1 = TRUE → 카메라 영역 1011 해제 (맵 전체 영역으로)");

            // ── 1012 · 보스 필드 ──
            Zone(root, "1012", X(66f), X(104f), new Color(0.7f, 0.35f, 0.9f, 0.07f));
            Area(root, "1012", "카메라 영역 1012 (보스방)", X(66f), -3f, X(100f), 16f, BlockerColor);
            Label(root, X(83f), 6.6f, "1012 · 보스  —  Offset Y +2 · 카메라 영역 1012 (천장 16m)");
            Block(root, "Boss_Platform_3.4m", X(72f), 3.1f, X(76f), 3.4f, WallColor);
            Block(root, "Boss_Platform_6.4m", X(79f), 6.1f, X(83f), 6.4f, WallColor);
            Block(root, "Boss_Platform_9.3m", X(86f), 9f, X(92f), 9.3f, WallColor);
            Block(root, "Boss_Platform_12.3m", X(94f), 12f, X(98f), 12.3f, WallColor);
            Label(root, X(96f), 13.6f, "끝 · 영역 천장 16m");
        }

        static void Zone(Transform parent, string index, float xMin, float xMax, Color tint)
        {
            GameObject go = Block(parent, "CameraZone_" + index, xMin, -5f, xMax, 30f, tint, false);
            go.GetComponent<SpriteRenderer>().sortingOrder = -20;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = Vector2.one;
            box.isTrigger = true;
            go.AddComponent<CameraZone>().index = index;
        }

        /// <summary>카메라 이동 영역 (BoxCollider2D 크기 = 영역). 테두리는 보이게 얇은 막대로 그림</summary>
        static void Area(Transform parent, string index, string title, float xMin, float yMin, float xMax, float yMax, Color color)
        {
            var go = new GameObject(string.IsNullOrEmpty(index) ? "CameraArea_기본 (맵 전체)" : "CameraArea_" + index);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(xMax - xMin, yMax - yMin);
            box.isTrigger = true;
            go.AddComponent<CameraArea>().index = index;

            const float t = 0.12f;
            Transform edge = go.transform;
            foreach (GameObject bar in new[]
            {
                Block(edge, "Edge_Left", xMin, yMin, xMin + t, yMax, color, false),
                Block(edge, "Edge_Right", xMax - t, yMin, xMax, yMax, color, false),
                Block(edge, "Edge_Top", xMin, yMax - t, xMax, yMax, color, false),
                Block(edge, "Edge_Bottom", xMin, yMin, xMax, yMin + t, color, false),
            })
                bar.GetComponent<SpriteRenderer>().sortingOrder = 3;
            Label(edge, xMin + 4f, yMax - 0.6f, title);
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
            Label(root, 0f, 7f, "시작  ·  F1 가이드  ·  F2 디버그  ·  F3 가상 UI  ·  F4 입력 표시  ·  Esc 환경설정");
            Label(root, -8.5f, 6f, "← 벽타기 (슬라이드 / 벽 점프)");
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
            Label(root, 35f, 6.2f, "간격 10m → 이단 점프 + 공중 돌진");

            // 3. 가시 → 점프 아래 베기 (포고)
            Spikes(root, "SpikeField 20m", 46f, 0f, 66f, 0.5f);
            Label(root, 56f, 4.5f, "가시밭 20m → 공중 ↓ + 공격 (하단 쳐내기)");

            // 4. 나무 → 창 (불)
            var wood = NoClimb(root, "Wood (불로 태우기)", 71f, 0f, 72f, 14f, WoodColor).AddComponent<Breakable>();
            wood.requirement = BreakRequirement.Fire;
            wood.breakDelay = 0.4f;
            Label(root, 69.5f, 6.4f, "나무 → 창(불): ←→ + 스킬");

            // 5. 약한 벽 → 파쇄 (둔기)
            var stone = NoClimb(root, "WeakWall (파쇄)", 77f, 0f, 78.5f, 14f, StoneColor).AddComponent<Breakable>();
            stone.requirement = BreakRequirement.Charged;
            stone.health = 5f;
            Label(root, 75f, 7.4f, "약한 벽 → 파쇄(둔기): 스킬 0.6초 홀드");

            // 6. 전력 연결 → 둔기 (전기)
            GameObject door1 = NoClimb(root, "Door_Power", 87f, 0f, 88f, 14f, DoorColor);
            GameObject nodeGo = Trigger(root, "PowerNode", 82.6f, 0.9f, 83.4f, 1.9f, new Color(0.25f, 0.3f, 0.4f));
            var node = nodeGo.AddComponent<PowerNode>();
            node.deactivateOnPowered = new[] { door1 };
            Label(root, 83f, 3.2f, "전력 노드 → 둔기(전기)로 치면 문 열림: 스킬 탭");

            // 7. 최대 높이 쳐내기 구조물 (주변에 벽 없음) → 점프 돌진
            GameObject door2 = NoClimb(root, "Door_Knock", 100f, 0f, 101f, 4.2f, DoorColor);
            NoClimb(root, "Wall_AboveDoor_Knock", 100f, 4.2f, 101f, 14f);
            GameObject knockGo = Trigger(root, "KnockTarget (돌진)", 94.5f, 3.9f, 95.5f, 4.9f, KnockColor);
            var knock = knockGo.AddComponent<Breakable>();
            knock.requirement = BreakRequirement.Rush;
            knock.flyAway = true;
            knock.deactivateOnBreak = new[] { door2 };
            Label(root, 94f, 6.6f, "최대 높이 구조물 → 점프 후 ←→ + 스킬 (창 돌진)");

            // 8. 천장 부수기 + 아주 높은 곳 → 슈퍼 점프
            Block(root, "Ceiling_L", 101f, 4.2f, 106f, 4.8f, WallColor);
            var ceiling = Block(root, "Ceiling_Break (슈퍼 점프)", 106f, 4.2f, 108f, 4.8f, CeilingBreakColor).AddComponent<Breakable>();
            ceiling.requirement = BreakRequirement.SuperJump;
            Block(root, "Ceiling_R", 108f, 4.2f, 110f, 4.8f, WallColor);
            NoClimb(root, "HighLedge 7m (이단 점프 최대 6.3m)", 110f, 0f, 118f, 7f);
            Label(root, 105.5f, 2.8f, "천장 부수기 → ↑ + 스킬 (검 슈퍼 점프 8m)");

            // 9. 갈고리
            Spikes(root, "Grapple_Pit 14m", 118f, 0f, 132f, 0.5f);
            GrapplePointAt(root, 122f, 10.5f);
            GrapplePointAt(root, 127f, 10.5f);
            NoClimb(root, "Grapple_PlatformEnd", 132f, 0f, 140f, 7f);
            Label(root, 124.5f, 12.8f, "갈고리 (지금 키 없음) — 잡을 수 있는 포인트는 흰색");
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

    /// <summary>
    /// MovementTest 씬을 Play 할 때 카메라 룸 / 룸 이동 메뉴가 없으면 자동으로 추가하고 씬을 저장한다.
    /// (메뉴 Exiled > 카메라 테스트 룸 추가 · 갱신 을 직접 돌리지 않아도 F5~F9 가 동작하도록)
    /// </summary>
    [InitializeOnLoad]
    static class CameraRoomAutoSetup
    {
        static CameraRoomAutoSetup()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TestSceneBuilder.ScenePath || TestSceneBuilder.HasCameraRoom(scene)) return;
            Debug.Log("[Exiled] MovementTest 씬에 카메라 테스트 룸이 없거나 예전 세팅이라 자동으로 다시 만듭니다.");
            TestSceneBuilder.RebuildCameraRoom();
        }
    }
}
