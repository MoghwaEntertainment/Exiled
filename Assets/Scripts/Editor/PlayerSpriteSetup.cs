using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Exiled.EditorTools
{
    /// <summary>
    /// 플레이어 프레임 PNG 임포트 설정 + 씬 연결.
    /// Assets/Resources/PlayerAnim/ 아래 PNG 는 자동으로: 스프라이트(Single), 피벗 = 아래 가운데(발), PPU, 압축 없음, 밉맵 없음.
    /// 프레임은 모두 "발 바닥 = 이미지 맨 아래 줄, 몸 중심 = 가로 가운데"로 정렬해서 넣는다.
    /// 메뉴: Exiled > 플레이어 스프라이트 연결 (현재 씬) — 열린 씬의 플레이어에 PlayerSpriteAnimator + Sprite 자식을 붙이고 저장
    /// </summary>
    public class PlayerSpriteSetup : AssetPostprocessor
    {
        const string FrameFolder = "Assets/Resources/" + PlayerSpriteAnimator.ResourceRoot;

        /// <summary>
        /// 4K 기준: 서 있는 키 270px = 1.5m → 180. 프레임은 Tools/ArtPipeline/sprite_sheet.py 로 이 크기에 맞춰 넣는다.
        /// 값을 바꾸면 GetVersion 도 올려서 다시 임포트되게 한다.
        /// </summary>
        public const float PixelsPerUnit = 180f;

        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(FrameFolder + "/", StringComparison.Ordinal)) return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = PixelsPerUnit;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(settings);
        }

        [MenuItem("Exiled/플레이어 스프라이트 연결 (현재 씬)", priority = 2)]
        public static void AttachToOpenScene()
        {
            ReimportFrames();
            var player = Object.FindAnyObjectByType<PlayerController>();
            if (player == null)
            {
                EditorUtility.DisplayDialog("Exiled", "플레이어가 있는 씬(MovementTest)을 열고 실행하세요.", "확인");
                return;
            }
            Attach(player.gameObject);
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            EditorSceneManager.SaveScene(player.gameObject.scene);
            Selection.activeGameObject = player.gameObject;
            Debug.Log("[Exiled] 플레이어 스프라이트 연결 완료 — 프레임: " + FrameFolder + "/<클립>/ (Idle, Skill_SwordLunge ...)");
        }

        /// <summary>플레이어에 PlayerSpriteAnimator 와 Sprite 자식을 붙인다 (이미 있으면 참조만 다시 맞춤)</summary>
        internal static PlayerSpriteAnimator Attach(GameObject player)
        {
            var anim = player.GetComponent<PlayerSpriteAnimator>();
            if (anim == null) anim = player.AddComponent<PlayerSpriteAnimator>();
            anim.controller = player.GetComponent<PlayerController>();
            anim.combat = player.GetComponent<PlayerCombat>();
            anim.spriteRenderer = PlayerSpriteAnimator.FindOrCreateRenderer(player.transform);
            anim.spriteRenderer.sortingOrder = PlayerSpriteAnimator.SortingOrder;

            // 편집 화면에서도 캐릭터가 보이게 Idle 첫 프레임을 넣고 자리 잡기용 사각형은 끔 (실행 중 표시는 애니메이터가 정함)
            Sprite[] idle = PlayerSpriteAnimator.LoadFrames(PlayerSpriteAnimator.IdleClip);
            if (idle != null)
            {
                anim.spriteRenderer.sprite = idle[0];
                if (anim.hidePlaceholder && anim.controller != null)
                {
                    if (anim.controller.bodyRenderer != null)
                    {
                        anim.controller.bodyRenderer.enabled = false;
                        EditorUtility.SetDirty(anim.controller.bodyRenderer);
                    }
                    SpriteRenderer facing = anim.controller.facingIndicator != null
                        ? anim.controller.facingIndicator.GetComponent<SpriteRenderer>() : null;
                    if (facing != null)
                    {
                        facing.enabled = false;
                        EditorUtility.SetDirty(facing);
                    }
                }
            }

            EditorUtility.SetDirty(anim);
            EditorUtility.SetDirty(anim.spriteRenderer);
            return anim;
        }

        /// <summary>
        /// 열린 씬의 플레이어에 PlayerSpriteAnimator 가 없으면 붙인다 (Idle 프레임이 있을 때만).
        /// 씬에 저장 안 된 다른 변경이 없었으면 바로 저장, 있었으면 변경 표시만 하고 저장은 사용자에게 맡김.
        /// </summary>
        internal static bool AutoAttach(bool forceSave)
        {
            if (PlayerSpriteAnimator.LoadFrames(PlayerSpriteAnimator.IdleClip) == null) return false;
            var player = Object.FindAnyObjectByType<PlayerController>();
            if (player == null || player.GetComponent<PlayerSpriteAnimator>() != null) return false;
            if (player.GetComponent<PlayerRigAnimator>() != null) return false; // 리그 모델을 쓰는 중 (PlayerRigBuilder.cs)
            var scene = player.gameObject.scene;
            if (string.IsNullOrEmpty(scene.path)) return false; // 저장 안 된 새 씬은 건드리지 않음
            bool wasDirty = scene.isDirty;
            Attach(player.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            if (forceSave || !wasDirty) EditorSceneManager.SaveScene(scene);
            Debug.Log("[Exiled] 플레이어에 스프라이트 애니메이션을 자동으로 연결했습니다 (" + scene.name + ")");
            return true;
        }

        /// <summary>프레임 PNG 를 지금 설정으로 다시 임포트 (PPU 등을 바꾼 뒤)</summary>
        static void ReimportFrames()
        {
            if (!AssetDatabase.IsValidFolder(FrameFolder)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { FrameFolder }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        }
    }

    /// <summary>
    /// 메뉴를 직접 돌리지 않아도 연결되게: 컴파일 직후 · 씬을 열 때 · Play 직전에 플레이어를 확인한다.
    /// (CameraRoomAutoSetup 과 같은 방식)
    /// </summary>
    [InitializeOnLoad]
    static class PlayerSpriteAutoSetup
    {
        static PlayerSpriteAutoSetup()
        {
            EditorApplication.delayCall += CheckOpenScene;
            EditorSceneManager.sceneOpened += (scene, mode) => CheckOpenScene();
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) PlayerSpriteSetup.AutoAttach(true);
            };
        }

        static void CheckOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            PlayerSpriteSetup.AutoAttach(false);
        }
    }
}
