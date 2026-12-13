---
name: exiled-resource-intake
description: 메트로배니아(Exiled) 프로젝트에 스프라이트 시트·이미지 등 리소스를 받았을 때 사용. 검사, 파일명 규칙 적용, 정리·정렬 후 Unity 프로젝트에 넣고 연결까지 한다.
---

# Exiled 리소스 받기

> 이 파일은 claude.ai 계정 스킬 `exiled-resource-intake` 의 레포 사본이다 (`Docs/skills/exiled-resource-intake/SKILL.md`). 에이전트는 `CLAUDE.md` · `AGENTS.md` 를 따라 이 파일을 읽는다.
> 로컬 Claude Code 에서 스킬로 자동 인식시키려면 이 폴더를 `.claude/skills/exiled-resource-intake/` 로 복사한다.
> 내용을 바꾸면 claude.ai 쪽 스킬과 `Docs/리소스-파일-규칙.md` · claude.ai 프로젝트 문서 `claude/리소스-파일-규칙.md` 를 같이 맞춘다.

사용자가 리소스(캐릭터 애니 시트, 이미지 등)를 주면 묻지 않고 규칙대로 이름을 짓고 넣고 연결한다. 문제가 있어도 임시로 넣고 문제를 보고한다. 다른 캐릭터이거나 용도를 전혀 알 수 없을 때만 먼저 묻는다.

- 규칙 원문: 레포 `Docs/리소스-파일-규칙.md` (먼저 읽는다)
- Unity 프로젝트 = 이 레포 (`E:\6.GIT\Exiled\Exiled`)
- 처리 도구: `Tools/ArtPipeline/sprite_sheet.py` (analyze · export · sheet · enhance · preview), `Tools/ArtPipeline/scarf.py` (목도리 꼬리 크기 맞춤), 리그 `Tools/ArtPipeline/rig/`, 이펙트 `Tools/ArtPipeline/vfx/`

## 핵심 규칙 (요약)
- 원본 · 정렬 시트 · 미리보기: `ArtSource/<분류>/<클립>/original_<YYYYMMDD>_<열>x<행>.png`, `aligned_<날짜>_<칸W>x<칸H>.png`, `preview_<날짜>.gif`
- 플레이어 프레임 (예전 방식, 지금은 리그): `Assets/Resources/PlayerAnim/<클립>/<클립>_<NN>_<원본칸 RxCy>.png` (이름 순서 = 재생 순서)
- 클립 이름: `Idle`, `Run`, `Jump`, `Fall`, `Land`, `Dash`, `WallSlide`, `Attack_<Sword|Spear|Hammer>_<Fwd|Up|Down|Dash|Air>[_n]`, `Swap_<...>`, `Skill_<CombatSkill 이름>` (파고베기 = `Skill_SwordLunge`). 단계는 `_Windup` · `_Loop` · `_End`
- 오른쪽 보기, 피벗 = 아래 가운데(발 바닥 = 맨 아래 줄), 서 있는 키 270px = 1.5m (PPU 180, 4K 기준). 원본이 작으면 `enhance` 로 확대
- 원본 + 도구로 다시 만들 수 있는 프레임은 덮어쓴다. 다시 만들 수 없는 것(손으로 고친 것 등)만 `ArtSource/<분류>/<클립>/old_<날짜>/` 로 옮긴다 (지우지 않음)
- 적 · UI · 이펙트 · 배경 폴더와 이름은 규칙 문서 2 · 3 · 10절
- git 커밋은 요청할 때만

## 절차
1. **용도 확인**: 사용자가 말한 용도, 없으면 그림 내용으로 추정하고 추정을 밝힌다. 해당 동작의 실제 수치를 코드 · 테이블로 확인한다 (판정 시작 · 유지 시간, 이동 거리, 쿨다운: `Assets/Table/SKILL.xlsm`, `PlayerCombatStats`). 기획 문서는 `CLAUDE.md` 12절 위치.
2. **도구 실행 환경**: 파이썬 도구는 numpy · Pillow · scipy 가 필요하다. 로컬에 scipy 가 없으면 설치하거나(사용자에게 확인), claude.ai 클라우드 세션에서는 도구를 작업공간으로 가져와 `python3 -I` 로 실행한다. 받은 이미지는 경로를 그대로 인자로 넘긴다.
3. **검사**: `analyze <sheet> <work>` → `report.txt` 확인 (프레임 수, 알파 노이즈, 행별 발 기준선, 키 범위, 끝→처음 차이). `sheet` 결과 이미지를 직접 보고 프레임 일관성(디테일 떨림, 크기 변화)과 동작 내용을 확인한다. 캐릭터가 왼쪽을 보면 `--flip`.
4. **기존 리소스와 비교**: 같은 캐릭터의 `Idle` 첫 프레임과 겹쳐 보고 키 · 체형 · 목도리 차이를 확인한다. 기준은 서 있는 키. 목도리 꼬리가 크면 `scarf.py measure` 로 꼬리 길이를 비교해 `--s` 를 정한다 (Idle 길이 ÷ 새 클립 길이 근처, 2026-12-10 파고베기는 0.72).
5. **프레임 고르기**:
   - 반복 동작: 끝→처음 차이가 연속 프레임 평균과 비슷하면 전부 쓴다.
   - 1회 동작: 기획의 판정 시작 시점에 타격 프레임이 오도록 고른다 (30fps 기준). 원본의 긴 선딜 · 후딜은 줄인다.
6. **내보내기**:
   - 손볼 것이 없으면: `export <work> <tmp> <클립> --keys ... --ref <서 있는 자세 칸> --anchor <mid|front>` (기본 `--height 270`) → `enhance <tmp>/<클립> <out>/<클립>` (선명화만)
   - 목도리 등을 고칠 때: `export ... --scale 1` (원래 해상도) → `scarf.py shrink` → `enhance --scale <270 ÷ ref 키>`
   - 제자리 동작 = `mid`, 발을 벌리는 공격 = `front` (앞발 고정)
   - `sheet` 로 정렬 시트, `preview` 로 GIF (`preview out.gif <Idle폴더>:24 <새클립폴더>:30 <Idle폴더>:24`)
7. **넣기**: 결과를 규칙 문서 2절 폴더에 넣는다. 교체되는 기존 프레임 중 다시 만들 수 없는 것은 먼저 `old_<날짜>/` 로 옮긴다.
8. **연결**:
   - 플레이어는 지금 컷아웃 리그(규칙 문서 8절). 프레임 애니를 쓰는 경우만 아래
   - `Idle`, 이미 연결된 `Skill_*`: 폴더만 바꾸면 끝
   - 새 전투 스킬: `PlayerCombat.Skills.cs` 의 그 스킬이 실제로 나가는 지점에 `CombatSkillStarted?.Invoke(s);` 추가
   - 그 외 클립: `PlayerSpriteAnimator` 에 상태 → 클립 재생 코드를 추가한다 (범위를 사용자에게 알린다)
   - 클립별 fps 가 필요하면 `fpsOverrides` 사용 (기본 1회 30fps, Idle 24fps)
9. **확인**: Unity 가 열려 있으면(`Temp/` 존재) `Library/ScriptAssemblies/Assembly-CSharp*.dll` 시간 · 크기로 컴파일을, PNG `.meta` 에서 `spritePixelsToUnits: 180`, `alignment: 7` 을 확인한다. 안 열려 있으면 컴파일 확인을 못 했다고 말한다.
10. **보고** (결론 먼저): 무엇을 어디에 넣었는지, 프레임 구성(원본 칸 · 길이), 문제점(기획과 안 맞는 부분, 크기 · 체형 차이, 해상도), 사용자가 할 일. 추가 · 변경 제안은 메시지로만 한다. 미리보기 GIF 는 `ArtSource` 경로로 안내한다.

## 주의
- AI 생성 이미지는 시트끼리 체형 · 크기 · 목도리가 다를 수 있다. 키로 맞추고, 목도리는 `scarf.py` 로 맞추고, 남는 차이(투구 크기 등)는 보고한다.
- AI 업스케일러는 없다. `enhance` 는 외곽만 또렷하게 하므로, 해상도가 낮으면 칸당 270px 이상으로 나눠 받는 방법을 알린다.
- 기존 리소스 이름(예: `UI/PauseIcons/sword.png`)은 코드가 이름으로 불러오므로 바꾸지 않는다.
- 새 분류(적 · UI · 이펙트 · 배경)를 처음 받으면 규칙 문서의 폴더 규칙을 따르고, 연결 코드는 그때 정해서 규칙 문서에 추가한다.
