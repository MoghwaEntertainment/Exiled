# Exiled 일시정지 UI 리소스

게임 조립용 PNG 66개와 비교용 화면 PNG 7개입니다. 현재 실제 게임에 동작을 연결한 프리팹은 포함하지 않습니다.

## 분류

- Common/Frames: 패널, 탭, 버튼, 선택 테두리, 커서 등 17개
- Icons: 무기, 아이템, 유물, 스탯, 스킬, 탭, 몬스터
- Characters: 중갑기사와 몬스터 전신
- Backgrounds: UI 배경, 인게임 배경
- Maps: 시안용 방 연결 그림, 기억 캡처, 마커
- Screens: ui_pause_stat, ui_pause_relics 등 7개 통이미지. 비교·확인용입니다.
- Layouts: 화면별 좌표, 크기, 표시 순서, 텍스트, PNG 참조

## 조립 기준

기준 캔버스는 1672×941, 좌측 상단이 (0,0)입니다. x는 오른쪽, y는 아래쪽으로 증가합니다. PNG는 비율을 유지하고, 프레임만 Sliced 방식으로 늘립니다. manifest.json에 PNG 실제 크기와 9-slice 초기 권장값을 기록했습니다.

ui_pause_relics는 ui_pause_stat을 상속합니다. navigation과 equipment를 그대로 두고 ability 그룹을 가린 뒤 relic_popup만 올립니다. PPT의 두 화면도 팝업 영역 밖 픽셀은 동일합니다.

퀵맵 순서는 배경 → 플레이어 → 반투명 패널 → 맵 → 텍스트입니다. UI Canvas가 플레이어보다 위에서 그려져야 합니다.

한국어·수치·버튼 이름은 Layouts의 텍스트를 게임 UI 텍스트로 표시합니다. 실제 문자열과 스탯은 기획서의 테이블 연결 규칙을 따릅니다. Screens의 글자는 이미지에 포함되어 있으므로 게임 조립용으로 사용하지 않습니다.

## Unity 가져오기

아이콘과 프레임은 Texture Type을 Sprite (2D and UI), Sprite Mode를 Single로 두고 Alpha Is Transparency를 켭니다. 프로토타입 확인 시 압축은 None, Filter Mode는 Bilinear, Mip Maps는 끔으로 시작합니다. 프레임의 border는 Sprite Editor에 manifest 값을 입력한 후 실제 크기에서 조정합니다. 메타 파일과 GUID는 이 프로젝트에서 생성하도록 제공하지 않았습니다.

배경 및 게임 캡처는 불투명 PNG입니다. 투명 아이콘·프레임·맵·캐릭터는 실제 알파 채널을 포함합니다.

## 범위와 한계

원본 시안은 한 장으로 생성된 이미지이므로 숨겨진 원래 레이어가 존재하지 않습니다. 투명 부품은 같은 디자인으로 재구성했으며, 원본 픽셀을 그대로 분리한 결과는 아닙니다. 시안과 일부 세부 형태가 다릅니다. 9-slice 수치는 초기 권장값이고 Unity에서 실행 검증하지 않았습니다. 캐릭터는 정지 이미지 1장으로, 애니메이션 시트가 아닙니다. 방 연결 PNG는 예시이며 실제 월드 데이터로 교체해야 합니다.

preview.html을 열면 분리 PNG로 조립한 화면과 원본 시안을 번갈아 볼 수 있습니다. asset_list.csv는 파일 목록입니다.
