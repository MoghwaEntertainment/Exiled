using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    // 설정 탭 (기획서 12p)
    //  분류: LT · RT / A · S 로 이동 — 게임 설정 · 그래픽 · 오디오 · 언어 · 게임 종료
    //  항목: 값은 ◀ ▶ (좌우)로 변경, Y / C 기본값 복원, 아래에 선택한 항목 설명
    //  구현은 일단 형태만 (값만 바뀌고 게임에는 반영 안 함). 키 배치만 기존 키 배치 창을 연다
    public partial class PauseMenu
    {
        struct OptValue
        {
            public UiKey? key;
            public string raw;
            public string Text => key.HasValue ? key.Value.Text : raw;

            public static implicit operator OptValue(UiKey k) => new OptValue { key = k };
            public static implicit operator OptValue(string s) => new OptValue { raw = s };
        }

        enum OptAction { None, KeyBinding, ToTitle, ToDesktop }

        class Option
        {
            public UiKey label, desc;
            public OptValue[] values;
            public OptAction action;
            public int value, defaultValue;

            public string ValueText =>
                action == OptAction.KeyBinding ? UiText.ValueChange.Text :
                action != OptAction.None ? UiText.ValueSelect.Text :
                values != null && values.Length > 0 ? values[Mathf.Clamp(value, 0, values.Length - 1)].Text : string.Empty;
        }

        static readonly UiKey[] SettingCategoryNames = { UiText.SetGame, UiText.SetGraphics, UiText.SetAudio, UiText.SetLanguage, UiText.SetQuit };

        List<Option>[] settingOptions;
        int settingCategory;
        int settingCursor;

        static OptValue[] OnOff => new OptValue[] { UiText.ValueOn, UiText.ValueOff };

        static OptValue[] Steps(int min, int max)
        {
            var v = new OptValue[max - min + 1];
            for (int i = 0; i < v.Length; i++) v[i] = (min + i).ToString();
            return v;
        }

        static Option Opt(UiKey label, UiKey desc, OptValue[] values, int defaultValue) =>
            new Option { label = label, desc = desc, values = values, value = defaultValue, defaultValue = defaultValue };

        static Option Act(UiKey label, UiKey desc, OptAction action) => new Option { label = label, desc = desc, action = action };

        List<Option>[] SettingOptions
        {
            get
            {
                if (settingOptions != null) return settingOptions;
                settingOptions = new[]
                {
                    new List<Option>
                    {
                        Opt(UiText.OptVibration, UiText.DescVibration, OnOff, 0),
                        Opt(UiText.OptScreenShake, UiText.DescScreenShake, OnOff, 0),
                        Opt(UiText.OptReduceFlash, UiText.DescReduceFlash, OnOff, 1),
                        Opt(UiText.OptInputDisplay, UiText.DescInputDisplay, OnOff, 1),
                        Act(UiText.OptKeyBinding, UiText.DescKeyBinding, OptAction.KeyBinding),
                    },
                    new List<Option>
                    {
                        Opt(UiText.OptResolution, UiText.DescResolution,
                            new OptValue[] { "1280 × 720", "1600 × 900", "1920 × 1080", "2560 × 1440", "3840 × 2160" }, 2),
                        Opt(UiText.OptScreenMode, UiText.DescScreenMode,
                            new OptValue[] { UiText.ValueFullScreen, UiText.ValueBorderless, UiText.ValueWindowed }, 0),
                        Opt(UiText.OptVSync, UiText.DescVSync, OnOff, 0),
                        Opt(UiText.OptBrightness, UiText.DescBrightness, Steps(0, 10), 5),
                        Opt(UiText.OptFrameLimit, UiText.DescFrameLimit,
                            new OptValue[] { "30", "60", "120", "144", UiText.ValueUnlimited }, 1),
                    },
                    new List<Option>
                    {
                        Opt(UiText.OptMasterVolume, UiText.DescMasterVolume, Steps(0, 10), 10),
                        Opt(UiText.OptBgm, UiText.DescBgm, Steps(0, 10), 10),
                        Opt(UiText.OptSfx, UiText.DescSfx, Steps(0, 10), 10),
                    },
                    new List<Option>
                    {
                        Opt(UiText.OptTextLanguage, UiText.DescTextLanguage, new OptValue[] { UiText.ValueKorean, UiText.ValueEnglish }, 0),
                    },
                    new List<Option>
                    {
                        Act(UiText.OptToTitle, UiText.DescToTitle, OptAction.ToTitle),
                        Act(UiText.OptToDesktop, UiText.DescToDesktop, OptAction.ToDesktop),
                    },
                };
                return settingOptions;
            }
        }

        void UpdateSettings(Vector2Int nav, bool submit)
        {
            List<Option>[] all = SettingOptions;
            if (input.SubPrev.WasPressedThisFrame()) SelectSettingCategory(settingCategory - 1);
            if (input.SubNext.WasPressedThisFrame()) SelectSettingCategory(settingCategory + 1);

            List<Option> list = all[settingCategory];
            if (list.Count == 0) return;
            if (nav.y != 0) settingCursor = Mathf.Clamp(settingCursor - nav.y, 0, list.Count - 1);
            Option opt = list[settingCursor];
            if (nav.x != 0 && opt.action == OptAction.None && opt.values != null)
                opt.value = Mathf.Clamp(opt.value + nav.x, 0, opt.values.Length - 1);

            if (input.ResetDefault.WasPressedThisFrame())
                foreach (Option o in list) o.value = o.defaultValue;

            if (submit && opt.action == OptAction.KeyBinding) OpenKeyBinding();
            // 타이틀로 · 바탕화면으로 는 형태만 (기능 없음)
        }

        void SelectSettingCategory(int c)
        {
            int n = SettingCategoryNames.Length;
            int next = (c % n + n) % n;
            if (next == settingCategory) return;
            settingCategory = next;
            settingCursor = 0;
        }

        void DrawSettings()
        {
            if (UseSkinFrames)
            {
                DrawSettingsSkinned();
                return;
            }

            List<Option>[] all = SettingOptions;

            // 분류
            const float catW = 250f, y = 124f;
            float x0 = (1920f - catW * SettingCategoryNames.Length) * 0.5f;
            ButtonGlyph(V(x0 - 100f, y + 10f, 70f, 44f), UiText.Button(UiText.PadLT, UiText.KeyA, UsingPad));
            ButtonGlyph(V(x0 + catW * SettingCategoryNames.Length + 30f, y + 10f, 70f, 44f), UiText.Button(UiText.PadRT, UiText.KeyS, UsingPad));
            for (int i = 0; i < SettingCategoryNames.Length; i++)
            {
                Rect r = V(x0 + catW * i + 6f, y, catW - 12f, 64f);
                bool on = i == settingCategory;
                Fill(r, on ? EquippedBg : CellColor);
                Label(r, SettingCategoryNames[i].Text, 24, on ? Accent : SubText, TextAnchor.MiddleCenter, on);
            }

            // 항목
            List<Option> list = all[settingCategory];
            for (int i = 0; i < list.Count; i++)
            {
                Option o = list[i];
                float ry = 226f + i * 84f;
                Rect row = V(160f, ry, 1600f, 74f);
                Fill(row, CellColor);
                Label(V(200f, ry, 700f, 74f), o.label.Text, 26, TextColor);
                bool canChange = o.action == OptAction.None;
                Label(V(1300f, ry, 380f, 74f), canChange ? "◀     " + o.ValueText + "     ▶" : o.ValueText, 26,
                    i == settingCursor ? Accent : TextColor, TextAnchor.MiddleCenter, i == settingCursor);
                if (i == settingCursor) DrawCursor(row);
            }

            // 선택한 항목 설명
            Rect desc = V(160f, 880f, 1600f, 140f);
            Fill(desc, new Color(0f, 0f, 0f, 0.25f));
            if (list.Count > 0)
                Label(V(190f, 890f, 1540f, 120f), list[Mathf.Clamp(settingCursor, 0, list.Count - 1)].desc.Text, 24, SubText, TextAnchor.MiddleLeft, false, true);
            ButtonGlyph(V(1560f, 1032f, 64f, 36f), UiText.Button(UiText.PadY, UiText.KeyC, UsingPad));
            Label(V(1636f, 1032f, 124f, 36f), UiText.ValueDefault.Text, 22, SubText);
        }
    }
}
