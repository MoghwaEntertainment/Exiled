using System;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    /// <summary>
    /// Assets/UI 의 일시정지 UI 리소스를 게임에 연결한다.
    ///  - Assets/Resources/UI/PauseUiSkin.asset 을 만들고 빈 칸에 PNG 를 연결 (이미 넣은 칸은 그대로)
    ///  - PNG 가져오기 설정을 README 권장값으로: Sprite (2D and UI) · Single · Alpha Is Transparency · 압축 없음 · Bilinear · Mip Maps 끔
    ///    (Screens 폴더의 시안 통이미지는 제외)
    /// 처음 한 번은 자동으로 실행. 다시 하려면 메뉴 Exiled > 일시정지 UI 리소스 연결.
    /// </summary>
    public static class PauseUiSkinSetup
    {
        const string UiFolder = "Assets/UI";
        const string SkinPath = "Assets/Resources/UI/PauseUiSkin.asset";

        [InitializeOnLoadMethod]
        static void AutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!AssetDatabase.IsValidFolder(UiFolder)) return;
                bool firstTime = AssetDatabase.LoadAssetAtPath<PauseUiSkin>(SkinPath) == null;
                if (firstTime) FixImportSettings();
                LinkSkin();
            };
        }

        [MenuItem("Exiled/일시정지 UI 리소스 연결", priority = 23)]
        static void Menu()
        {
            if (!AssetDatabase.IsValidFolder(UiFolder))
            {
                EditorUtility.DisplayDialog("일시정지 UI", UiFolder + " 폴더가 없습니다.", "확인");
                return;
            }
            int changed = FixImportSettings();
            int linked = LinkSkin();
            EditorUtility.DisplayDialog("일시정지 UI",
                $"가져오기 설정 변경 {changed}개 · 새로 연결 {linked}칸\n{SkinPath}", "확인");
        }

        /// <summary>README 권장 가져오기 설정. 바꾼 파일 수</summary>
        static int FixImportSettings()
        {
            int changed = 0;
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { UiFolder });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                    if (path.StartsWith(UiFolder + "/Screens/", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;

                    bool dirty = false;
                    if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
                    if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                    if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                    if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                    if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
                    if (imp.filterMode != FilterMode.Bilinear) { imp.filterMode = FilterMode.Bilinear; dirty = true; }
                    if (!dirty) continue;
                    imp.SaveAndReimport();
                    changed++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            if (changed > 0) Debug.Log($"[Exiled] {UiFolder} PNG {changed}개 가져오기 설정을 README 권장값으로 바꿨습니다.");
            return changed;
        }

        /// <summary>스킨 에셋의 빈 칸에 PNG 연결. 새로 연결한 칸 수</summary>
        static int LinkSkin()
        {
            var skin = AssetDatabase.LoadAssetAtPath<PauseUiSkin>(SkinPath);
            if (skin == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                if (!AssetDatabase.IsValidFolder("Assets/Resources/UI")) AssetDatabase.CreateFolder("Assets/Resources", "UI");
                skin = ScriptableObject.CreateInstance<PauseUiSkin>();
                AssetDatabase.CreateAsset(skin, SkinPath);
            }

            int n = 0;
            n += Link(ref skin.background, "Backgrounds/bg_pause.png");
            n += Link(ref skin.panelFilled, "Common/Frames/ui_panel_filled.png");
            n += Link(ref skin.panelBorder, "Common/Frames/ui_panel_border.png");
            n += Link(ref skin.tabNormal, "Common/Frames/ui_tab_normal.png");
            n += Link(ref skin.tabSelected, "Common/Frames/ui_tab_selected.png");
            n += Link(ref skin.keycap, "Common/Frames/ui_keycap.png");
            n += Link(ref skin.cursorRing, "Common/Frames/ui_cursor_ring.png");
            n += Link(ref skin.arrowDown, "Common/Frames/ui_arrow_down.png");
            n += Link(ref skin.slotNormal, "Common/Frames/ui_slot_normal.png");
            n += Link(ref skin.slotSelected, "Common/Frames/ui_slot_selected.png");
            n += Link(ref skin.rowNormal, "Common/Frames/ui_row_normal.png");
            n += Link(ref skin.rowSelected, "Common/Frames/ui_row_selected.png");
            n += Link(ref skin.circleNormal, "Common/Frames/ui_circle_normal.png");
            n += Link(ref skin.circleSelected, "Common/Frames/ui_circle_selected.png");
            n += Link(ref skin.descriptionPanel, "Common/Frames/ui_description_panel.png");
            n += Link(ref skin.divider, "Common/Frames/ui_divider.png");
            n += Link(ref skin.arrowLeft, "Common/Frames/ui_arrow_left.png");
            n += Link(ref skin.close, "Common/Frames/ui_close.png");
            n += Link(ref skin.currentPosition, "Characters/character_knight_walk.png");
            n += Link(ref skin.positionDot, "Maps/Markers/icon_map_position.png");
            n += Link(ref skin.memoryIcon, "Maps/Markers/icon_map_memory.png");
            n += Link(ref skin.defaultMemoryCapture, "Maps/memory_capture.png");
            n += CollectIcons(skin);

            // 테두리 기본값 변경 (v2: 줄 · 설명창 장식이 늘어나 보이던 문제) — 에셋에 저장된 예전 값을 한 번만 맞춤
            if (skin.defaultsVersion < PauseUiSkin.CurrentDefaultsVersion)
            {
                skin.tabBorderXPx = 42;
                skin.rowNormalBorderPx = 32;
                skin.rowSelectedBorderPx = 28;
                skin.descriptionBorderPx = 28;
                skin.frameScale = 0.75f;
                skin.defaultsVersion = PauseUiSkin.CurrentDefaultsVersion;
                n++;
            }

            if (n > 0)
            {
                EditorUtility.SetDirty(skin);
                AssetDatabase.SaveAssetIfDirty(skin);
                Debug.Log($"[Exiled] 일시정지 UI 리소스 {n}칸 연결 → {SkinPath}");
            }
            return n;
        }

        /// <summary>Assets/UI/Icons 아래 PNG 를 파일 이름으로 목록에 추가 (이미 있는 이름은 그대로). 추가한 수</summary>
        static int CollectIcons(PauseUiSkin skin)
        {
            if (!AssetDatabase.IsValidFolder(UiFolder + "/Icons")) return 0;
            var names = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PauseUiSkin.NamedIcon i in skin.icons)
                if (i != null && !string.IsNullOrEmpty(i.name) && i.texture != null) names.Add(i.name);
            skin.icons.RemoveAll(i => i == null || i.texture == null || string.IsNullOrEmpty(i.name));

            int added = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiFolder + "/Icons" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (names.Contains(name)) continue;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null) continue;
                skin.icons.Add(new PauseUiSkin.NamedIcon { name = name, texture = tex });
                names.Add(name);
                added++;
            }
            if (added > 0) skin.icons.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return added;
        }

        static int Link(ref Texture2D field, string relative)
        {
            if (field != null) return 0;
            field = AssetDatabase.LoadAssetAtPath<Texture2D>(UiFolder + "/" + relative);
            if (field == null)
            {
                Debug.LogWarning($"[Exiled] 일시정지 UI 리소스가 없습니다: {UiFolder}/{relative}");
                return 0;
            }
            return 1;
        }
    }
}
