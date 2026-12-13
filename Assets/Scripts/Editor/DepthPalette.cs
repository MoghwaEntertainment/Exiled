using System.IO;
using UnityEditor;
using UnityEngine;

namespace Exiled.EditorTools
{
    public sealed class DepthPalette : EditorWindow
    {
        static readonly string[] Names = { "앞 장식", "캐릭터 · 충돌 지형", "배경 언덕", "목화밭", "농가", "하늘 · 달" };
        internal static readonly float[] Defaults = { .85f, 1f, .38f, .55f, .48f, .85f };
        internal static string PathFor(int i) => $"Assets/Art/Depth/L{i}.mat";
        internal static Material Get(int i) => AssetDatabase.LoadAssetAtPath<Material>(PathFor(i));

        [MenuItem("Exiled/레이어별 채도", priority = 12)]
        static void Open() => GetWindow<DepthPalette>("레이어별 채도").minSize = new Vector2(380, 310);

        internal const string CliffPath = "Assets/Art/Depth/L1Cliff.mat";
        static Material Cliff => AssetDatabase.LoadAssetAtPath<Material>(CliffPath);

        void OnEnable() => Undo.undoRedoPerformed += Repaint;
        void OnDisable() => Undo.undoRedoPerformed -= Repaint;
        void OnGUI()
        {
            EditorGUILayout.LabelField("가까운 곳 → 먼 곳", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("같은 머티리얼을 쓰는 모든 씬에 적용됩니다. 0은 흑백, 1은 원색입니다. 알파와 물리 판정은 유지됩니다.", MessageType.Info);
            for (int i = 0; i < Names.Length; i++)
            {
                var m = Get(i);
                if (!m) { EditorGUILayout.HelpBox(PathFor(i) + " 누락", MessageType.Error); continue; }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("L" + i, GUILayout.Width(34))) EditorGUIUtility.PingObject(m);
                    GUILayout.Label(Names[i], GUILayout.Width(122));
                    EditorGUI.BeginChangeCheck();
                    float next = EditorGUILayout.Slider(m.GetFloat("_Saturation"), 0, 1.5f);
                    if (EditorGUI.EndChangeCheck()) Set(m, next);
                }
            }
            GUILayout.Space(8);
            if (GUILayout.Button("목화밭 기본값 복원"))
                for (int i = 0; i < Names.Length; i++) if (Get(i)) Set(Get(i), Defaults[i]);
            if (GUILayout.Button("머티리얼 저장"))
            {
                for (int i = 0; i < Names.Length; i++) if (Get(i)) AssetDatabase.SaveAssetIfDirty(Get(i));
                if (Cliff) AssetDatabase.SaveAssetIfDirty(Cliff);
            }
        }

        static void Set(Material m, float value)
        {
            Undo.RecordObject(m, "레이어 채도");
            m.SetFloat("_Saturation", value);
            EditorUtility.SetDirty(m);
            if (m == Get(1) && Cliff)
            {
                Undo.RecordObject(Cliff, "레이어 채도");
                Cliff.SetFloat("_Saturation", value);
                EditorUtility.SetDirty(Cliff);
            }
            SceneView.RepaintAll();
        }

        internal static void Assign(Transform root)
        {
            var mats = new Material[Names.Length];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = Get(i) ?? throw new FileNotFoundException(PathFor(i));
            foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!r.sprite || !r.sharedMaterial || !r.sharedMaterial.shader.name.Contains("Sprite-Lit-Default")) continue;
                int layer = r.sortingOrder switch
                {
                    <= -90 => 5,
                    <= -80 => 4,
                    <= -50 => 3,
                    <= -10 => 2,
                    >= 30 => 0,
                    _ => 1
                };
                if (r.GetComponentInParent<PlayerController>(true)) layer = 1;
                r.sharedMaterial = r.sprite.name == "SolidCliff" ? Cliff : mats[layer];
                if (r.sprite.name == "Hill" || r.sprite.name == "Farm")
                {
                    Color c = r.color;
                    c.a = 1;
                    r.color = c;
                }
                if (PrefabUtility.IsPartOfPrefabInstance(r))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }
    }
}
