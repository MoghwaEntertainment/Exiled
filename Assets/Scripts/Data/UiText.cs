namespace Exiled
{
    /// <summary>
    /// LOCALIZE_CONTENTS.xlsm 에 등록한 UI 텍스트 키 (C 열 'UI', 인덱스 2000002~).
    /// 테이블에서 읽고, 테이블이 아직 없거나 키가 빠졌으면 여기 적힌 한국어를 쓴다.
    /// 키를 추가할 때는 엑셀에 행을 먼저 넣고 여기에 같은 번호로 추가.
    /// </summary>
    public readonly struct UiKey
    {
        public readonly int id;
        public readonly string fallback;

        public UiKey(int id, string fallback)
        {
            this.id = id;
            this.fallback = fallback;
        }

        public string Text => Localize.Get(id, fallback);
        public override string ToString() => Text;
    }

    public static class UiText
    {
        public static readonly UiKey TabStats = new UiKey(2000002, "캐릭터 스탯");
        public static readonly UiKey TabInventory = new UiKey(2000003, "소지품");
        public static readonly UiKey TabMonsters = new UiKey(2000004, "몬스터 정보");
        public static readonly UiKey TabMap = new UiKey(2000005, "맵");
        public static readonly UiKey TabSettings = new UiKey(2000006, "설정");

        public static readonly UiKey Equipment = new UiKey(2000011, "장비");
        public static readonly UiKey Abilities = new UiKey(2000012, "능력");
        public static readonly UiKey WeaponUpgrade = new UiKey(2000013, "무기 강화");
        public static readonly UiKey Skill = new UiKey(2000014, "스킬");
        public static readonly UiKey Relic = new UiKey(2000015, "유물");
        public static readonly UiKey VigorUpgrade = new UiKey(2000016, "체력 강화");
        public static readonly UiKey WillUpgrade = new UiKey(2000017, "의지 강화");
        public static readonly UiKey LevelUp = new UiKey(2000018, "레벨업");
        public static readonly UiKey Empty = new UiKey(2000019, "비어 있음");

        public static readonly UiKey StatHp = new UiKey(2000021, "HP");
        public static readonly UiKey StatFp = new UiKey(2000022, "FP");
        public static readonly UiKey StatAttack = new UiKey(2000023, "공격력");
        public static readonly UiKey StatImpact = new UiKey(2000024, "충격력");
        public static readonly UiKey StatNegation = new UiKey(2000025, "감소율");
        public static readonly UiKey StatElementNegation = new UiKey(2000026, "속성 감소율");
        public static readonly UiKey StatStrength = new UiKey(2000027, "힘");
        public static readonly UiKey StatDexterity = new UiKey(2000028, "민");

        public static readonly UiKey SkillSwordName = new UiKey(2000031, "슈퍼 점프");
        public static readonly UiKey SkillSwordDesc = new UiKey(2000032, "↑ + 스킬. 위로 찌르며 높이 뛰어오른다. 천장을 부술 수 있다.");
        public static readonly UiKey SkillHammerName = new UiKey(2000033, "파쇄");
        public static readonly UiKey SkillHammerDesc = new UiKey(2000034, "스킬 홀드. 힘을 모았다가 떼면 내려친다. 끝까지 모으면 단단한 돌을 부순다.");
        public static readonly UiKey SkillSpearName = new UiKey(2000035, "돌진");
        public static readonly UiKey SkillSpearDesc = new UiKey(2000036, "←→ + 스킬. 불을 두르고 앞으로 돌진한다. 나무를 태우고 쳐내기 구조물을 친다.");

        public static readonly UiKey RelicSelect = new UiKey(2000041, "유물 선택");
        public static readonly UiKey Effect = new UiKey(2000042, "효과");
        public static readonly UiKey Equipped = new UiKey(2000043, "장착 중");

        public static readonly UiKey CategoryKeyItem = new UiKey(2000051, "키 아이템");
        public static readonly UiKey CategoryConsumable = new UiKey(2000052, "소모품");
        public static readonly UiKey CategoryWeapon = new UiKey(2000053, "무기");

        public static readonly UiKey Filter = new UiKey(2000061, "필터");
        public static readonly UiKey SortStage = new UiKey(2000062, "스테이지 순");
        public static readonly UiKey SortName = new UiKey(2000063, "이름 순");
        public static readonly UiKey Lore = new UiKey(2000064, "로어");

        public static readonly UiKey CurrentPosition = new UiKey(2000071, "현위치");
        public static readonly UiKey Memory = new UiKey(2000072, "기억");
        public static readonly UiKey QuickMap = new UiKey(2000073, "퀵맵");

        public static readonly UiKey SetGame = new UiKey(2000081, "게임 설정");
        public static readonly UiKey SetGraphics = new UiKey(2000082, "그래픽");
        public static readonly UiKey SetAudio = new UiKey(2000083, "오디오");
        public static readonly UiKey SetLanguage = new UiKey(2000084, "언어");
        public static readonly UiKey SetQuit = new UiKey(2000085, "게임 종료");

        public static readonly UiKey OptVibration = new UiKey(2000091, "진동");
        public static readonly UiKey OptScreenShake = new UiKey(2000092, "화면 흔들림");
        public static readonly UiKey OptReduceFlash = new UiKey(2000093, "섬광 줄이기");
        public static readonly UiKey OptInputDisplay = new UiKey(2000094, "입력 표시");
        public static readonly UiKey OptKeyBinding = new UiKey(2000095, "키 배치");
        public static readonly UiKey OptResolution = new UiKey(2000096, "해상도");
        public static readonly UiKey OptScreenMode = new UiKey(2000097, "화면 모드");
        public static readonly UiKey OptVSync = new UiKey(2000098, "수직 동기화");
        public static readonly UiKey OptBrightness = new UiKey(2000099, "밝기");

        public static readonly UiKey OptFrameLimit = new UiKey(2000100, "프레임 제한");
        public static readonly UiKey OptMasterVolume = new UiKey(2000101, "전체 음량");
        public static readonly UiKey OptBgm = new UiKey(2000102, "BGM");
        public static readonly UiKey OptSfx = new UiKey(2000103, "효과음");
        public static readonly UiKey OptTextLanguage = new UiKey(2000104, "텍스트 언어");
        public static readonly UiKey OptToTitle = new UiKey(2000105, "타이틀로");
        public static readonly UiKey OptToDesktop = new UiKey(2000106, "바탕화면으로");

        public static readonly UiKey ValueOn = new UiKey(2000111, "켬");
        public static readonly UiKey ValueOff = new UiKey(2000112, "끔");
        public static readonly UiKey ValueChange = new UiKey(2000113, "변경");
        public static readonly UiKey ValueFullScreen = new UiKey(2000114, "전체 화면");
        public static readonly UiKey ValueWindowed = new UiKey(2000115, "창 모드");
        public static readonly UiKey ValueBorderless = new UiKey(2000116, "테두리 없는 창");
        public static readonly UiKey ValueUnlimited = new UiKey(2000117, "제한 없음");
        public static readonly UiKey ValueKorean = new UiKey(2000118, "한국어");
        public static readonly UiKey ValueEnglish = new UiKey(2000119, "English");

        public static readonly UiKey ValueSelect = new UiKey(2000120, "선택");
        public static readonly UiKey ValueDefault = new UiKey(2000121, "기본값");

        public static readonly UiKey DescVibration = new UiKey(2000131, "패드 진동을 켜거나 끈다.");
        public static readonly UiKey DescScreenShake = new UiKey(2000132, "타격 · 폭발 때 화면이 흔들리는 효과를 켜거나 끈다.");
        public static readonly UiKey DescReduceFlash = new UiKey(2000133, "화면이 번쩍이는 효과를 약하게 한다.");
        public static readonly UiKey DescInputDisplay = new UiKey(2000134, "누르는 버튼을 화면에 표시한다.");
        public static readonly UiKey DescKeyBinding = new UiKey(2000135, "키보드 · 패드의 버튼 배치를 바꾼다.");
        public static readonly UiKey DescResolution = new UiKey(2000136, "화면 해상도를 바꾼다.");
        public static readonly UiKey DescScreenMode = new UiKey(2000137, "전체 화면 · 테두리 없는 창 · 창 모드를 바꾼다.");
        public static readonly UiKey DescVSync = new UiKey(2000138, "화면 찢김을 줄인다.");
        public static readonly UiKey DescBrightness = new UiKey(2000139, "화면 밝기를 조절한다.");

        public static readonly UiKey DescFrameLimit = new UiKey(2000140, "최대 프레임을 제한한다.");
        public static readonly UiKey DescMasterVolume = new UiKey(2000141, "모든 소리의 크기를 조절한다.");
        public static readonly UiKey DescBgm = new UiKey(2000142, "배경 음악의 크기를 조절한다.");
        public static readonly UiKey DescSfx = new UiKey(2000143, "효과음의 크기를 조절한다.");
        public static readonly UiKey DescTextLanguage = new UiKey(2000144, "화면에 표시되는 글자의 언어를 바꾼다.");
        public static readonly UiKey DescToTitle = new UiKey(2000145, "타이틀 화면으로 돌아간다.");
        public static readonly UiKey DescToDesktop = new UiKey(2000146, "게임을 끝내고 바탕화면으로 나간다.");

        public static readonly UiKey PadLB = new UiKey(2000151, "LB");
        public static readonly UiKey PadRB = new UiKey(2000152, "RB");
        public static readonly UiKey PadLT = new UiKey(2000153, "LT");
        public static readonly UiKey PadRT = new UiKey(2000154, "RT");
        public static readonly UiKey PadA = new UiKey(2000155, "A");
        public static readonly UiKey PadB = new UiKey(2000156, "B");
        public static readonly UiKey PadY = new UiKey(2000157, "Y");
        public static readonly UiKey PadStart = new UiKey(2000158, "Start");
        public static readonly UiKey PadSelect = new UiKey(2000159, "Select");

        public static readonly UiKey KeyQ = new UiKey(2000161, "Q");
        public static readonly UiKey KeyE = new UiKey(2000162, "E");
        public static readonly UiKey KeyA = new UiKey(2000163, "A");
        public static readonly UiKey KeyS = new UiKey(2000164, "S");
        public static readonly UiKey KeyZ = new UiKey(2000165, "Z");
        public static readonly UiKey KeyX = new UiKey(2000166, "X");
        public static readonly UiKey KeyC = new UiKey(2000167, "C");
        public static readonly UiKey KeyEnter = new UiKey(2000168, "Enter");
        public static readonly UiKey KeyTab = new UiKey(2000169, "Tab");

        /// <summary>연결한 입력 장치에 맞춘 버튼 표기 (패드 / 키보드)</summary>
        public static string Button(UiKey pad, UiKey keyboard, bool usingPad) => usingPad ? pad.Text : keyboard.Text;
    }
}
