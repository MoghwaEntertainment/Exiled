# AGENTS.md

이 저장소의 작업 규칙은 **`CLAUDE.md`** 에 있다. GPT(Codex) 등 다른 에이전트도 작업 전에 `CLAUDE.md` 를 끝까지 읽고 그대로 따른다.

가장 중요한 것만 다시 적는다:
- Claude와 같은 작업 폴더를 함께 고친다. 시작할 때 `git status` 로 남의 커밋 안 된 변경을 확인하고, 고치기 직전에 파일을 다시 읽는다
- 수치는 엑셀 테이블이 원본이다 (`Assets/Table`). 공격 · 스킬 값은 `SKILL.xlsm`(1행 = 공격 하나, `[SkillKey]`, 몬스터 공격 · 투사체 포함), 몬스터는 `MONSTER.xlsm`, 조작감은 `ActionConfig.xlsm`, 게임 공통은 `GameConfig.xlsm`. 같은 값을 두 곳에 두지 않는다
- `.xlsm` 은 openpyxl 로 저장하지 않는다 (매크로 버튼 · 유효성 검사가 사라짐). 고치기 전에 `TableBackup/` 에 백업
- 주간 기획 메모 엑셀(유튜브 폴더 `N주차_*.xlsx`)은 고치지 않는다
- 리소스(스프라이트 · 이미지)를 받으면 `Docs/skills/exiled-resource-intake/SKILL.md` 절차와 `Docs/리소스-파일-규칙.md` 규칙대로 넣는다
- `CLAUDE.md` 12절의 claude.ai 프로젝트 문서는 레포에 없다 (필요하면 사용자에게 요청, 기획 문서는 `plan/` 폴더 예정)
- 플레이어 · 카메라는 `Assets/Prefabs` 프리팹. 공통 구성은 프리팹을 고친다
- 커밋은 사용자가 요청할 때만
- 규칙을 바꾸거나 새로 알게 된 구조는 `CLAUDE.md` 에 반영한다
