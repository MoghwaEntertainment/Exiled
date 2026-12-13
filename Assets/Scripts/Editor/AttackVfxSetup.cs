using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Exiled.EditorTools
{
    /// <summary>
    /// 이펙트 — 그림 임포트 설정 + 플레이어에 PlayerAttackVfx · PlayerMoveVfx 자동 연결 + 갤러리 메뉴.
    ///   그림: Assets/Resources/Vfx/&lt;묶음&gt;/&lt;이름&gt;.png (프레임 시트) + &lt;묶음 소문자&gt;_vfx.json
    ///         Attack = slash_vfx.py, Move · Enemy = extra_vfx.py (Tools/ArtPipeline/vfx/)
    ///   임포트: 일반 텍스처(스프라이트는 실행 중에 칸마다 만듦), 크기 그대로(2의 거듭제곱으로 안 늘림), 밉맵, 고품질 압축
    /// </summary>
    public class AttackVfxSetup : AssetPostprocessor
    {
        public const string VfxFolder = "Assets/Resources/Vfx";
        const int ImportVersion = 2;

        public override uint GetVersion() => ImportVersion;

        static bool IsVfx(string path) =>
            path.StartsWith(VfxFolder + "/") && path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase);

        void OnPreprocessTexture()
        {
            if (!IsVfx(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            Apply(ti);
        }

        static bool Apply(TextureImporter ti)
        {
            bool changed = false;
            void Set<T>(T current, T value, System.Action<T> set)
            {
                if (Equals(current, value)) return;
                set(value);
                changed = true;
            }
            Set(ti.textureType, TextureImporterType.Default, v => ti.textureType = v);
            Set(ti.alphaSource, TextureImporterAlphaSource.FromInput, v => ti.alphaSource = v);
            Set(ti.alphaIsTransparency, true, v => ti.alphaIsTransparency = v);
            Set(ti.sRGBTexture, true, v => ti.sRGBTexture = v);
            Set(ti.npotScale, TextureImporterNPOTScale.None, v => ti.npotScale = v);
            Set(ti.mipmapEnabled, true, v => ti.mipmapEnabled = v);
            Set(ti.wrapMode, TextureWrapMode.Clamp, v => ti.wrapMode = v);
            Set(ti.filterMode, FilterMode.Trilinear, v => ti.filterMode = v);
            Set(ti.isReadable, false, v => ti.isReadable = v);
            Set(ti.maxTextureSize, 4096, v => ti.maxTextureSize = v);
            Set(ti.textureCompression, TextureImporterCompression.CompressedHQ, v => ti.textureCompression = v);
            return changed;
        }

        /// <summary>스크립트보다 그림이 먼저 들어와 설정이 안 맞으면 다시 임포트</summary>
        internal static void EnsureImportSettings()
        {
            if (!AssetDatabase.IsValidFolder(VfxFolder)) return;
            int fixedCount = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { VfxFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!IsVfx(path)) continue;
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null || !Apply(ti)) continue;
                ti.SaveAndReimport();
                fixedCount++;
            }
            if (fixedCount > 0) Debug.Log("[Exiled] 공격 이펙트 그림 임포트 설정을 맞췄습니다 (" + fixedCount + "개)");
        }

        [MenuItem("Exiled/공격 이펙트 연결 (현재 씬)", priority = 6)]
        public static void AttachMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Exiled", "Play 를 멈춘 뒤 실행하세요.", "확인");
                return;
            }
            var combat = Object.FindAnyObjectByType<PlayerCombat>();
            if (combat == null)
            {
                EditorUtility.DisplayDialog("Exiled", "플레이어가 있는 씬(MovementTest)을 열고 실행하세요.", "확인");
                return;
            }
            Attach(combat);
            EditorSceneManager.MarkSceneDirty(combat.gameObject.scene);
            EditorSceneManager.SaveScene(combat.gameObject.scene);
            Selection.activeGameObject = combat.gameObject;
        }

        internal static PlayerAttackVfx Attach(PlayerCombat combat)
        {
            var vfx = combat.GetComponent<PlayerAttackVfx>();
            if (vfx == null) vfx = combat.gameObject.AddComponent<PlayerAttackVfx>();
            vfx.combat = combat;
            EditorUtility.SetDirty(vfx);
            Debug.Log("[Exiled] 공격 이펙트를 연결했습니다 (" + combat.gameObject.scene.name + ")");
            return vfx;
        }

        internal static PlayerMoveVfx AttachMove(PlayerController pc)
        {
            var mv = pc.GetComponent<PlayerMoveVfx>();
            if (mv == null) mv = pc.gameObject.AddComponent<PlayerMoveVfx>();
            mv.controller = pc;
            EditorUtility.SetDirty(mv);
            Debug.Log("[Exiled] 이동 바람 이펙트를 연결했습니다 (" + pc.gameObject.scene.name + ")");
            return mv;
        }

        /// <summary>열린 씬의 플레이어에 이펙트가 없으면 붙인다. 씬에 저장 안 된 다른 변경이 없었으면 바로 저장</summary>
        internal static void AutoAttach(bool forceSave)
        {
            if (!AssetDatabase.IsValidFolder(VfxFolder)) return;
            var combat = Object.FindAnyObjectByType<PlayerCombat>();
            var pc = combat != null ? combat.GetComponent<PlayerController>() : Object.FindAnyObjectByType<PlayerController>();
            bool needAttack = combat != null && combat.GetComponent<PlayerAttackVfx>() == null;
            bool needMove = pc != null && pc.GetComponent<PlayerMoveVfx>() == null;
            if (!needAttack && !needMove) return;
            var scene = (combat != null ? combat.gameObject : pc.gameObject).scene;
            if (string.IsNullOrEmpty(scene.path)) return;
            bool wasDirty = scene.isDirty;
            if (needAttack) Attach(combat);
            if (needMove) AttachMove(pc);
            EditorSceneManager.MarkSceneDirty(scene);
            if (forceSave || !wasDirty) EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("Exiled/이펙트 갤러리 배치 (현재 씬)", priority = 7)]
        public static void GalleryMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Exiled", "Play 를 멈춘 뒤 실행하세요.", "확인");
                return;
            }
            var gallery = Object.FindAnyObjectByType<VfxGallery>(FindObjectsInactive.Include);
            if (gallery == null)
            {
                var go = new GameObject("VfxGallery");
                gallery = go.AddComponent<VfxGallery>();
                Undo.RegisterCreatedObjectUndo(go, "이펙트 갤러리");
            }
            gallery.gameObject.SetActive(true);
            EditorSceneManager.MarkSceneDirty(gallery.gameObject.scene);
            Selection.activeGameObject = gallery.gameObject;
            Debug.Log("[Exiled] 이펙트 갤러리를 놓았습니다. Play 하면 카메라 가운데에 적 이펙트가 반복 재생됩니다 (group 을 Move 로 바꾸면 이동 이펙트). 다 보면 VfxGallery 를 지우세요.");
        }
    }

    [InitializeOnLoad]
    static class AttackVfxAutoSetup
    {
        static AttackVfxAutoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                AttackVfxSetup.EnsureImportSettings();
                AttackVfxSetup.AutoAttach(false);
            };
            EditorSceneManager.sceneOpened += (scene, mode) =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) AttackVfxSetup.AutoAttach(false);
            };
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) AttackVfxSetup.AutoAttach(true);
            };
        }
    }
}
