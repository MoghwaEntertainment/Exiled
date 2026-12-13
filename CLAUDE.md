# Exiled — Claude 작업 지침

이 저장소에서 일을 시작하기 전에 이 파일을 끝까지 읽는다. 여기 적힌 규칙은 사용자(문민주)와 정한 것이고, 코드 · 문서 · 테이블을 고칠 때 모두 따른다.
GPT(Codex)도 같은 저장소에서 작업한다 → `AGENTS.md` 가 이 파일을 가리킨다. 규칙을 바꾸면 이 파일만 고친다.
마지막 정리: 2026-12-13 (Claude)

---

## 1. 프로젝트 한눈에
- 2D 메트로배니아 (실크송 · 할로우 나이트 계열), 1인 개발. 개발 과정은 유튜브 개발로그로 올림
- Unity **6000.6.8f1**, URP 2D, 새 Input System. 저장소 루트 = Unity 프로젝트 루트 (`E:\6.GIT\Exiled\Exiled`)
- 단위: **1 유닛 = 1m**, 화면 16 × 9m (ortho 4.5), 캐릭터 1 × 1.5m, **피벗 = 발 바닥**, 시간은 초
- 무기 3종: 검(기본) · 창(불) · 망치(전기). 교체 스킬을 쓰면 그 무기로 바뀜. 무기마다 전투 스킬 3개
- 세계관: 쇠락하는 태양을 숭배하는 태양교에 복수하는 추방된 사제, 5챕터

## 2. 사용자 · 작업 방식
- 사용자는 전투 · 밸런스 기획자. 한국어로 답하고 전문 용어는 영어를 같이 적는다. 결론부터, 사족 없이. 확실하지 않으면 모른다고 말한다
- **주간 기획 메모 엑셀**(유튜브 폴더 `N주차_*.xlsx`)은 사용자의 메모장 → **절대 고치지 않는다**
- 기획서 PPT: 엑셀 메모(열 = 대단위 / 소단위)를 `0.PPT양식.pptx` 형식으로 옮긴다. 텍스트를 도식화하고 카테고리별로 옅은 색 배경 도형을 깐다. 폰트 기본 11
  - **PPT에는 사용자가 쓴 내용만** 넣는다. Claude의 추가 제안, 장르 일반 구현과 다른 점, 질문은 PPT에 넣지 말고 채팅으로만 알린다
  - PPT 작업은 `moonplan` 스킬을 따른다
- 문서를 직접 고칠 때는 원본을 `0.백업` 폴더에 복사해 두고 고친다 (이름이 겹치면 날짜 시간을 붙임)
- 리소스(스프라이트 · 이미지)를 받으면 묻지 않고 `Docs/skills/exiled-resource-intake/SKILL.md`(절차) + `Docs/리소스-파일-규칙.md`(규칙) 대로 이름 짓고 넣고 연결한다
- 기획 · 결정 사항은 claude.ai 프로젝트 문서(`claude/*.md`)에 남긴다 (12절). 사용자가 레포에 `plan/` 폴더(기획 문서)를 만들 예정 — 생기면 12절을 그쪽 기준으로 바꾼다

## 3. 같이 작업하는 AI와 git
- Claude와 GPT가 **같은 작업 폴더**를 고친다. 서로의 작업을 덮어쓰지 않도록:
  1. 시작할 때 `git status` · `git log -5` 로 다른 쪽의 커밋 안 된 변경이 있는지 본다
  2. 고치기 직전에 파일을 다시 읽는다 (예전에 읽은 내용으로 덮어쓰지 않음)
  3. 남이 만든 시스템은 고치기 전에 이 파일 · 해당 클래스 머리 주석을 먼저 읽는다
- **커밋은 사용자가 요청할 때만** 한다. 작업 하나가 끝나면 커밋하라고 권한다 (되돌릴 지점)

## 4. 폴더 지도
| 위치 | 내용 |
|---|---|
| `Assets/Scripts/Core` | 입력(`GameInput`), 전투 타입(`CombatTypes`), 테이블 속성(`TableKey` · `SkillKey`), `GameConfigStats`, 디버그 모드, 트리거 |
| `Assets/Scripts/Player` | 이동(`PlayerController`), 전투(`PlayerCombat` + `.Skills`), 피격(`PlayerHurt`), 수치 에셋 클래스, 리그 애니, 이펙트 연결 |
| `Assets/Scripts/Enemy` | 몬스터 `Enemy`(partial: 몸 · 이동 · 비행 · 피격 / `.Brain` 시야 · 어그로 / `.Skills` 스킬 실행 / `.Debug` 기록 · 표시), 투사체 `EnemyProjectile`, 엄폐물 `EnemyCover`, 소환 패널 `MonsterTestPanel`(F10) |
| `Assets/Scripts/Camera` | 화면 구성(`CameraFraming`), 맵 카메라(`MapCameraDirector` · `CameraZone` · `CameraArea`), 디버그 가이드, `CameraPlayerLink` |
| `Assets/Scripts/UI` | IMGUI 임시 UI: 일시정지(`PauseMenu.*`), 환경설정, 가상 HUD, 화면 전환, 테스트 룸 메뉴 |
| `Assets/Scripts/World` | 길막 · 기믹 (`Breakable` · `PowerNode` · `Spikes` · `GrapplePoint` · `TriggerSwitch` …) |
| `Assets/Scripts/Vfx` | 이펙트 재생 입구 `Vfx.Play` · 갤러리 |
| `Assets/Scripts/Data` | 런타임 테이블 클래스: `SkillTable`(SKILL · PROJECTILE 전체), `MonsterTable`, 아이템 · 어빌리티 · 로컬 (일시정지 메뉴용), `UiText` |
| `Assets/Scripts/Editor` | 테이블 임포터, 씬 · 맵 생성기, 프리팹 도구, 리그 · 이펙트 설정 |
| `Assets/Table` | 데이터 테이블 `.xlsm` (5절) |
| `Assets/Data` | 수치 에셋 (`PlayerMovementStats` · `PlayerCombatStats` · `MapCameraTable`) |
| `Assets/Resources/Tables` | 런타임에 읽는 테이블 에셋 (`SkillTable` · `MonsterTable` · `GameConfigStats` · 로컬 · 아이템 · 어빌리티) |
| `Assets/Prefabs` | `Player.prefab` · `MainCamera.prefab` (7절) |
| `Assets/Art` | 플레이어 리그(`Player/Rig`), 목화밭 테스트 아트, 플레이스홀더 |
| `Assets/Resources/Vfx` | 이펙트 시트 (`Attack` · `Move` · `Enemy`) |
| `Maps/*.xlsx` | 엑셀로 그리는 맵 원본 (7절) |
| `TableBackup/` | 테이블을 고치기 전 백업 |
| `ArtSource/`, `Tools/ArtPipeline/` | 아트 원본 · 처리 파이썬 도구 (리그 · 이펙트 생성) |
| `Docs/` | 문서 홈(`index.html`), 4K 아트 규격(`ResourceSpec.html`), 검 캐릭터(`Sword45/index.html`), 엑셀 맵 설명(`ExcelMap.html`), 리소스 규칙(`리소스-파일-규칙.md`), 스킬 사본(`skills/`) |

## 5. 데이터 흐름 — 수치는 엑셀이 원본
엑셀 저장 → Unity로 돌아오면 임포터가 그 테이블을 자동 반영 (전부 다시: 메뉴 Exiled > 테이블 → 게임 반영 (전체)) → 에셋 → **에셋을 참조하는 모든 씬에 같은 값**. 흐름은 한 방향이라 인스펙터에서 바꾼 값은 다음 반영 때 덮인다. 수치를 바꾸라는 요청은 테이블을 고치는 것으로 처리한다.

| 테이블 | 형식 | 무엇 | 받는 곳 | 코드 연결 | 수동 메뉴 |
|---|---|---|---|---|---|
| `ActionConfig.xlsm` / ActionConfig 시트 | 키-값 | 이동 · 점프 · 대시 · 입력 · 콤보, 창 돌진 공중 횟수 | `PlayerMovementStats` · `PlayerCombatStats` | `[TableKey("키")]` | 테이블 → 게임 반영 (전체) |
| `GameConfig.xlsm` / GameConfig 시트 | 키-값 | 게임 공통: 몬스터 감지 · 어그로(`Aggro_*`), 플레이어 피격(`Hurt_*` 넉백 · 경직 · 무적, `HitStop_PlayerHurt`), 몬스터 무너짐 시간(`Stagger_BreakTime`) | `Resources/Tables/GameConfigStats.asset` (`GameConfigStats.Instance`) | `[TableKey]` | (GameConfig) |
| `SKILL.xlsm` / SKILL 시트 | **1행 = 공격 · 스킬 1개** | 판정 박스 · 시간 · 이동 · 피해 · 배율 · 히트스톱 · 몬스터용 열(Move_Type · Hit_Origin · Parry_Type · Repeat_Count · Vfx · Pattern · Tell_Vfx · Rest_Time · Knockback · Stun_Time · Hold_Time). 플레이어 24행 + 몬스터 18행(`MON_*` = 무기 기획서의 적 공격 형태 18종, Skill_Type MONSTER_ATK) | 플레이어: `PlayerCombatStats` · `PlayerMovementStats` / 전체: `Resources/Tables/SkillTable.asset` | 플레이어 `[SkillKey("행")]` = AttackDefinition 전체, `[SkillKey("행", "열")]` = 값 하나 / 몬스터 `SkillTable.Instance.Get(Index)` | (SKILL) |
| `SKILL.xlsm` / PROJECTILE 시트 | 1행 = 투사체 1종 | 속도 · 판정 · 수명 · 중력 · 발사 위치 · 이펙트 · 조준(Aim) · 되받아치기(Hit_Back · Back_Stagger). SKILL `Projectile_ID` 가 Index 를 가리킴 | `SkillTable.asset` (`GetProjectile`) | 같은 임포터 | (SKILL) |
| `MONSTER.xlsm` / Monster · Monster_Moveset · Monster_Group 시트 | 1행 = 몬스터 1종 / 무브셋 노드 1개 / 무리의 한 마리 | 몸 크기 · 눈 높이 · 비행 높이(Hover_Height) · 이동 속도 · HP · 스태거 · 출혈 · 갑옷(Armor) / 무브셋(GroupIndex → Skill_Id · Weight) / 무리(Group_ID · Monster_Id · Offset_X · AI_Mode) | `Resources/Tables/MonsterTable.asset` | `MonsterTable.Instance` | (MONSTER) |
| `MapCamera.xlsm` | 행 | 구역별 카메라 오프셋 · 영역 · 트리거 | `Data/MapCameraTable.asset` | `MapCameraImporter` | (MapCamera) |
| `ITEM` · `ABILITY` · `LOCALIZE_CONTENTS.xlsm` | 행 | 일시정지 메뉴(소지품 · 스탯 · 문구) | `Resources/Tables/*` | `GameTableImporter` | (아이템 · 어빌리티 · 로컬) |

- 임포터: `Editor/ActionConfigImporter.cs`(ActionConfig · GameConfig), `Editor/SkillTableImporter.cs`(SKILL · PROJECTILE), `Editor/MonsterTableImporter.cs`, `Editor/MapCameraImporter.cs`, `Editor/GameTableImporter.cs`. xlsx 읽기는 `XlsxReader`(ActionConfigImporter.cs 안), 행 표 읽기 공통은 `Editor/TableRows.cs`(2줄 머리글 · is_use · 숫자 / 10만분율 / enum 읽기)
- 새 수치를 추가하는 순서: 필드 + `[TableKey]`/`[SkillKey]` → 테이블에 행 · 열 추가 → 반영. 테이블에 없으면 반영 때 "테이블에 없는 키" 경고가 뜨고 에셋 값이 유지된다
- 무엇을 어디에: 캐릭터 조작감 = ActionConfig / 공격 · 스킬 하나에 딸린 값(몬스터 공격 포함) = SKILL / 투사체 = SKILL 의 PROJECTILE 시트 / 게임 전체 공통 = GameConfig / 몬스터마다 다른 값 = MONSTER
- SKILL 규칙: 1 · 2행 머리글(묶음 / 열 이름), 시간은 **초**, 10만분율 열(`Motion_Value` · `*_Rate`)은 100000 = 1, 빈칸 = Default(Repeat_Count 는 1). 기본 공격은 지금 세 무기 공용 행(`Weapon_Type` COMMON)
- 글자 값 열(Move_Type · Hit_Origin · Parry_Type · Body_Type · AI_Mode)은 밑줄을 빼고 C# enum 이름에 맞춘다: `DASH_THROUGH` → `SkillMoveType.DashThrough`. 새 값을 넣으면 `~Validation_List` 와 enum 둘 다 추가

## 6. 엑셀 테이블 다루기 (`.xlsm`)
- 사용자의 테이블 틀: `~TableLoad`(LoadAll 버튼 매크로로 다른 테이블 시트를 복사해 옴), `Template_<이름>`(열 정의: FieldName · UsePart · ValueType · ValueRange · Default · Description), `~Validation_List`(드롭다운 목록), 데이터 시트
  - `~` 로 시작하는 시트 · 열은 설명용 → 임포터가 읽지 않음. `is_use` = None 인 행은 건너뜀. `Value_Type` RATE = 100000분율
- **openpyxl 로 저장하지 않는다**: 매크로 버튼(폼 컨트롤) · x14 데이터 유효성 · 주석이 사라진다. 고칠 때는 zip 안의 시트 XML(`xl/worksheets/sheetN.xml`)과 `sharedStrings.xml` 만 바꾼다. 읽기 확인은 openpyxl(read_only) 로
- 고치기 전: 같은 폴더에 `~$파일명` (엑셀이 열어 둔 표시)이 있으면 멈추고 사용자에게 닫아 달라고 한다. 원본을 `TableBackup/<이름>_before_<목적>_<YYYYMMDD>.xlsm` 으로 복사
- 데이터 테이블(Assets/Table)은 사용자가 허락한 범위에서만 고친다. 주간 기획 메모 엑셀은 어떤 경우에도 고치지 않는다
- VBA(`vbaProject.bin`)는 읽을 도구가 없어 내용을 모른다 → 시트 이름 · 구조를 바꿀 때는 사용자에게 매크로 영향 여부를 확인한다

## 7. 씬 · 프리팹
- **플레이어와 카메라는 프리팹** (`Editor/CorePrefabs.cs`)
  - `Assets/Prefabs/Player.prefab`: 입력 · 이동 · 전투 · 능력 · 일시정지 · 환경설정 · 리그(`PlayerRig.prefab` 중첩) · 공격 / 이동 이펙트
  - `Assets/Prefabs/MainCamera.prefab`: 화면 구성 · 맵 카메라 · 화면 전환 · 가상 HUD · 디버그 가이드 · `CameraPlayerLink`(비어 있는 플레이어 참조를 Play 때 채움)
  - 공통 구성 · 기본값은 **프리팹을 고친다**. 씬에만 필요한 것(테스트 룸 메뉴 등)은 씬 인스턴스에 덧붙인다
  - 스크립트로 프리팹 인스턴스 값을 바꾸면 `CorePrefabs.RecordAll(go)` 로 기록한다 (안 하면 다시 열 때 사라질 수 있음)
  - SerializedObject 로 참조를 일괄 바꿀 때 Transform 은 건너뛴다 (부모의 m_Children 까지 바뀌면 "Transform child is linked multiple times" · `childIter != childIndices.end()` 오류)
  - 메뉴: Exiled > 프리팹 > 프리팹 만들기 / 열린 씬을 프리팹으로 바꾸기 / 모든 씬을 프리팹으로 바꾸기
- 새 오브젝트 종류도 처음부터 프리팹 + 공용 컴포넌트 + 테이블 수치로 만든다. 몬스터는 리소스가 없어 지금은 코드로 만드는 도형(`Enemy.Spawn`) — 리소스가 오면 프리팹으로 옮긴다
- 플레이어 프리팹에는 `PlayerHurt` 가 들어간다 (예전 씬 · 프리팹에 없으면 몬스터가 처음 때릴 때 붙임)
- 씬
  | 씬 | 만드는 곳 | 용도 |
  |---|---|---|
  | `MovementTest` | Exiled > 테스트 씬 생성 (`TestSceneBuilder`) | 기초 기능 룸(x 0) + 카메라 룸(x 300), F5 ~ F9 테스트 룸 메뉴 |
  | `MovementTest_Cotton` | (MovementTest 복사본으로 보임, 확인 필요) | 목화밭 아트 시험 |
  | `ExcelMaps/*` | Exiled > 엑셀 맵 생성 · 갱신 (`ExcelMapImporter`, 원본 `Maps/*.xlsx`) | 엑셀로 그린 맵. `[Exiled.ExcelMap] Generated Terrain` 루트 아래는 갱신 때 통째로 교체 → 손으로 놓는 것은 루트 밖에 |
  | `ExcelMaps/CombatTest` | 원본 `Maps/CombatTest.xlsx` (100×22m) | 몬스터 · 스킬 전투 테스트. A 평지(x 2~64) · B 기둥 + 높은 발판(시야 · 층 차이) · C 단차. `~안내` 시트에 설명 |
  | `CottonNight_Hills` | GPT 작업 | 목화밭 배경 시험 |
  | `SampleScene` | Unity 기본 | 테스트 씬 생성의 템플릿 (지우지 않음) |
  | `test` | 불명 | 비어 있음 |
- 엑셀 맵 형식(`Docs/ExcelMap.html`): Map 시트 A1 = 씬 이름, A2부터 1칸 = 1m. 0 빈칸 · 1 바닥 · 2 등반벽 · 3 비등반벽 · 10 시작점(플레이어 + 카메라 생성). Camera · Decor 시트는 선택 (Decor A1 `CottonNight` = 목화밭 테마)
- 자동으로 붙는 것: 리그 · 공격/이동 이펙트(씬 열 때 · Play 직전, 없으면), 일시정지 · 환경설정 메뉴(`GameInput`, 없으면), 디버그 모드 토글(Play 시작)

## 8. 코드 규칙
- 네임스페이스 `Exiled` (런타임), `Exiled.EditorTools` (에디터)
- 모든 클래스 위에 **한국어 요약 주석**: 무엇을 하는지, 조작 키 · 메뉴, 값의 원본(어느 테이블), 아직 임시인 것. 고치면 주석도 맞춘다
- 메뉴는 `Exiled/` 아래. 씬을 바꾸는 메뉴는 확인 창 + Undo 지원
- 버전 상수로 자동 재설정: `TestSceneBuilder.CameraSetupVersion`(카메라 수치), `PlayerRigBuilder.BuildVersion`(리그). 만드는 방식을 바꾸면 올린다
- 큰 클래스는 partial 로 나눈다 (`PlayerCombat.Skills.cs`, `PauseMenu.*.cs`)
- 파일: UTF-8(BOM 없음), LF. `.meta` 는 Unity가 만든다 (새 스크립트의 meta는 직접 만들지 않음)
- UI는 지금 IMGUI 임시판. 저장 · 로직은 UI와 분리해 둔다 (`InputBindingStore` 처럼)
- 디버그 표시는 디버그 모드(` 키)일 때만 (`DebugMode.On`)

## 9. 전투 요점
- 공격 판정: `PlayerCombat.Spawn` → `Physics2D.OverlapBox` → 맞은 콜라이더의 부모에서 `IHittable.TakeHit(in HitInfo)` → `HitResult`(Damaged · Blocked · Pogo)
- `HitInfo`: damage · stagger(피해 × 무기 비율 × 스킬 배율) · bleed · bonus · element · weapon · flags(`HitFlags`: Charged · Rush · DownSlash · Skill · Launch · BreakBonus · Shockwave · Counter · Pierce …) · direction · point · source
- 길막(`Breakable` · `PowerNode` · `TriggerSwitch` · `Spikes`)과 몬스터(`Enemy`) · 몬스터 투사체(`EnemyProjectile`, 되받아치기) · 엄폐물(`EnemyCover`)이 IHittable 을 구현. **체력 · 사망 · 일반 경직은 아직 없음** (몬스터는 피해 · 스태거 · 출혈을 숫자로 쌓고, 스태거 무너짐만 있음)
- `HitInfo.hitStop` = 맞은 쪽만 멈추는 시간(SKILL HitStop). 몬스터는 자기 시간(`LocalTime`)을 멈춤
- 몬스터 → 플레이어: 플레이어는 IHittable 이 아니다(자기 공격에 맞지 않게). 몬스터 판정이 `PlayerHurt.TakeEnemyHit(EnemyHit)` 를 직접 부른다 → 흘려베기(`PlayerCombat.TryParry`, Parry_Type PARRY · REFLECT) / 무적이면 무시 / 아니면 히트스톱 → `PlayerController.Hurt`(Frozen 상태 재사용: 경직 동안 넉백) → 무적 깜빡임
- 몬스터 몸 콜라이더는 **트리거** + Kinematic Rigidbody2D: 플레이어 땅 검사(트리거 무시)에 안 걸려 밟히지 않고, 플레이어 공격(트리거 포함)에는 맞는다. 땅 · 벽은 몬스터가 레이로 직접 찾는다
- 몬스터 상태(Combat 모드): 대기 → 전투 → 수색 / 경계 → 복귀 (`몬스터-감지-어그로-기획.md`, 수치 GameConfig `Aggro_*`). 모드 Dummy(서서 맞기) · SkillLoop(바로 추적, 지정 스킬만 반복)는 테스트용
- 몬스터 스킬 (`Enemy.Skills.cs` 머리 주석이 기준): (이동) → 예고(Hit_Time, Tell_Vfx 없으면 `Enemy_Tell` 금색 / `Enemy_Tell_Unblockable` 붉은색) → 판정 · 발사 · 돌진 · 급강하 → 후딜(Lag_Time) × Repeat_Count → 휴식(Rest_Time) → Cooldown
  - Move_Type: DASH(앞에서 멈춤) · DASH_THROUGH(지나쳐 감) · RETREAT(가까우면 물러난 뒤 준비) · DIVE(비행형 급강하 → 땅에 박힘). LEAP 은 미사용
  - Hit_Origin: SELF · TARGET(예고 시작 때 플레이어 발밑 땅) · BOTH(앞뒤 양쪽). Pattern: GUARD_COUNTER(앞쪽 방어 → 반격, 돌아보지 않음) · COVER_PEEK(엄폐물 생성 → 나와서 공격 → 복귀, 망치로 엄폐물 파괴)
  - 잡기 = Hold_Time (플레이어를 붙잡아 둔 뒤 Knockback 만큼 던짐). Knockback · Stun_Time 빈칸 = GameConfig 기본값 (`EnemyHit.From`)
  - 투사체(`EnemyProjectile`): REFLECT 는 흘려베기로 반사, Hit_Back HAMMER 는 망치로 되받아침 → 되돌아간 탄이 몬스터를 맞힘(Back_Stagger)
- 몬스터 몸: 비행형은 중력 없이 Hover_Height 유지, 휴식 때 1.3m 로 내려옴. 갑옷 = 타격마다 Armor 감산. 스태거가 Stagger_Endurance 에 닿으면 무너짐(Stagger_BreakTime 동안 행동 불가 · 스킬 취소 · 갑옷 파괴 · 비행형 추락). 무너진 적에게 BreakBonus(분쇄격) 배율 적용
- 무리(호위 뒤 준비 공격 · 소형 군집 포위)는 MONSTER Monster_Group 시트 → 소환 패널 "무리 소환"
- 판정 박스는 디버그 모드에서만 보임. 판정이 생길 때 `PlayerCombat.HitboxSpawned` 이벤트 → 공격 이펙트
- 이펙트: `Vfx.Play(이름, 위치, facing, 각도)` · `PlayFollow` · `PlayAtGround`. 적 공격 형태별 이펙트 25종(`Enemy_*`)이 이미 있음 (`리소스-파일-규칙.md` 10절)

## 10. 자주 쓰는 메뉴 · 키
- 메뉴: 테스트 씬 생성 / 카메라 테스트 룸 추가 · 갱신 / 엑셀 맵 생성 · 갱신 / 테이블 → 게임 반영 (전체) (`TableImportAll`, 하나만은 테이블 개별 반영/…) / 프리팹 / 플레이어 리그 만들기 / 이펙트 갤러리 배치 / 레이어별 채도
- Play 중: ` 디버그 모드(몬스터 시야 · 이동 한계 · 판정도 그림), F1 화면 가이드, F2 디버그 HUD, F3 가상 UI, F4 입력 표시, F5 ~ F9 테스트 룸, F10 몬스터 소환 패널, Start · Enter 일시정지 메뉴

## 11. 리소스 · 아트
- 규칙: 레포 `Docs/리소스-파일-규칙.md` (파일 이름, 폴더, 리그, 이펙트), 받는 절차: `Docs/skills/exiled-resource-intake/SKILL.md`
  - 같은 내용이 claude.ai 프로젝트 문서 `claude/리소스-파일-규칙.md` 와 claude.ai 계정 스킬 `exiled-resource-intake` 에도 있다. 바꾸면 레포 사본과 claude.ai 쪽을 같이 고친다 (claude.ai 쪽은 Claude 가 맞춤)
- 기존 플레이어 리그(파츠 21개, `Assets/Art/Player/Rig`): 동작은 `Tools/ArtPipeline/rig/` 파이썬으로 생성 → `rig_motions.json` → 클립. 되돌릴 때 씀
- 검 45도 시험 리그는 별도 관리. 제작 기준은 `Docs/ResourceSpec.html`, 미리보기는 `Docs/Sword45/index.html` 또는 Exiled > 검 45도 > 미리보기. 짧고 각진 바이저 · 분리된 눈구멍 두 개 · 옆 경첩의 금빛 태양 문장 · 목도리 앞주름이 투구 위 · 뿔과 안광 없음 · 금속에 약한 반사광. 720px / 480 PPU · 이동 6종 + 검 스킬 9클립(파고베기 · 연환참 3타 · 흘려베기 3분기 · 슈퍼 점프 2단계). `Tools/ArtPipeline/Sword45/build.cjs` → `Assets/Art/Player/Sword45/rig.json` → Sword45Builder.
  - 2026-12-13 밤부터 **플레이어 모델 = 검 45도 리그** (규칙 문서 8-7). `more.cjs` 가 동작 43개를 더해 기존 리그와 같은 이름 · 길이의 동작 58개(60fps). 투구는 원본에서 가로만 82% (192×178, `helmetWide`)
  - 컴파일 후 rig.json 이 바뀌었으면(해시) 프리팹 · 클립 · 컨트롤러 · 윗몸 마스크를 자동으로 다시 만들고, 처음 한 번 `Player.prefab` 의 `Rig` 를 이 리그로 바꿈. 되돌리기: Exiled > 검 45도 > 기존 리그로 되돌리기
  - 무기 기본 각도: 칼 0° · 창 15° · 망치 -45°(자루 위쪽을 잡음). 창 · 망치 그림은 임시. 검토: `render.py`(프레임 시트) · `ground.py`(땅 아래로 내려간 깊이)
  - `Docs/ResourceSpec.html` · `Docs/Sword45/Sword45_Unity_20261213.zip` 은 이 변경 전 내용 (zip 은 15동작판)
- 몬스터 리소스는 아직 없음 → 도형으로 대신한다 (몸 = 상태별 색 사각형, 흰 점 = 바라보는 쪽, 맞으면 흰색 번쩍)

## 12. 기획 문서가 있는 곳
- claude.ai 프로젝트 "메트로배니아 게임 개발" 문서 (Claude가 정리, 결정 사항의 기준). **레포에는 없고 claude.ai 의 Claude 만 읽을 수 있다** — 다른 에이전트는 내용이 필요하면 사용자에게 요청 (기획 문서는 `plan/` 폴더로 옮겨질 예정):
  `캐릭터-조작-화면구성-사양.md`(조작 · 카메라 · 화면 사양, 구현 위치) · `무기-시스템-기획.md` · `스킬-테이블.md` · `몬스터-감지-어그로-기획.md` · `몬스터-스킬-테스트-계획.md`(M1 ~ M5 단계) · `맵-배치-시스템-기획.md` · `기획-요소-초안.md`(미정 요소 제안값) · `기획-요소-작업툴-정리.md` · `세계관-챕터-몬스터-초안.md` · `리소스-파일-규칙.md`
  - `캐릭터-조작-화면구성-사양.md` 의 "GameConfig 시트 / Atk_ 키" 표기는 2026-12-13 이전 내용 → 지금은 5절 표가 맞다
- 유튜브 폴더 `E:\OneDrive_m0428\OneDrive\0.주요폴더\2.작업\1.유투브_개발_메트로배니아`: 주차별 메모 엑셀(수정 금지) · 기획서 PPT/PDF · `0.PPT양식.pptx` · `0.백업`

## 13. 모르는 것 · 확인 안 된 것 (작업 전에 확인)
- VBA 매크로 내용 (`.xlsm` 의 LoadAll 등) — 읽지 못함
- 2026-12-13 에 바꾼 코드(SKILL 임포터 · GameConfig · 프리팹 도구 · 몬스터 · 피격 · MONSTER 임포터)는 Unity에서 컴파일 · 실행 확인 전. 첫 작업 때 Console 에러부터 본다
- `MovementTest_Cotton` · `CottonNight_Hills` · `test` 씬의 정확한 용도, 목화밭 관련 코드(`CottonNightBuilder` · `CottonParallax` · `DepthPalette` · `TrialResponse`)의 세부 — GPT 작업
- 일시정지 메뉴 각 탭의 데이터 연결 상태 (`PauseMenu.*`)
- 무기별 스태거 · 출혈 비율(`Stagger_*Rate` · `Bleed_SpearPerHit`)은 코드 기본값만 있고 테이블에 없음
- SKILL 열 중 플레이어 쪽에 아직 연결 안 된 것: Damage_Type · Super_Armor · Projectile_ID · Effective_Range · Name/Desc_Key · FP_Cost (몬스터 쪽은 Super_Armor 표시 · Effective_Range · Projectile_ID 읽음)
- MONSTER 의 HP · *_Negation 은 읽기만 하고 아직 안 씀 (체력 · 사망 없음). Prev_Node_ID(연계)도 미연결
- 2026-12-13 오후에 넣은 적 공격 18종 코드(투사체 · 비행 · 방어 · 엄폐 · 무너짐 · 무리)도 Unity 확인 전
- 검 45도 리그를 플레이어로 바꾼 것(`Sword45Builder` 자동 생성 · 교체, 동작 58개)도 Unity 컴파일 · 플레이 확인 전. Console 에 `[Sword45]` 로그 두 줄(생성 · 교체)이 나와야 함
- 기획 미정 (임시값으로 구현): FP 비용, 히트스톱 0.01초(60fps 1프레임보다 짧음), 어그로 감속 · 복귀 속도, 몬스터가 흘려베기 당했을 때 멈춤(`Enemy.parriedStunTime` 0.5초), 무너짐 2초, 갑옷 파괴 조건(무너질 때), 비행형 휴식 높이 1.3m, 되돌아간 탄 속도 1.5배, 몬스터 체력 · 일반 경직

## 14. 작업을 끝낼 때
1. 바꾼 클래스의 머리 주석 · 이 파일 · 관련 프로젝트 문서를 맞춘다
2. Unity에서 확인할 것(컴파일, 메뉴 실행, 씬 저장)을 사용자에게 분명히 말한다 — Claude는 Unity를 실행할 수 없다
3. 커밋을 권한다 (직접 하지는 않음)
