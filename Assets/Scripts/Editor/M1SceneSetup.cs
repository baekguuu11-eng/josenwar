#if UNITY_EDITOR
using System.Collections.Generic;
using JoseonWar.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JoseonWar.EditorTools
{
    /// <summary>
    /// 메뉴 한 번으로 M1 테스트 씬을 만든다: M0 씬(평원 + 전투 카메라)을 복사하고 "Battle" 오브젝트(BattleBootstrap)를 붙인다.
    /// 병사·미리보기 재질(GPU Instancing 켬)을 Assets/Materials에 만들어 연결한다(빌드에 셰이더가 포함되게).
    /// M1의 나머지는 BattleBootstrap이 실행 중에 만든다.
    /// </summary>
    public static class M1SceneSetup
    {
        const string M0Path = "Assets/Scenes/M0.unity";
        const string M1Path = "Assets/Scenes/M1.unity";
        const string MaterialFolder = "Assets/Materials";
        const string SoldierMaterialPath = MaterialFolder + "/M1_Soldier.mat";
        const string PreviewMaterialPath = MaterialFolder + "/M1_Preview.mat";

        [MenuItem("JoseonWar/M1 씬 만들기")]
        public static void CreateM1Scene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(M1Path) != null &&
                !EditorUtility.DisplayDialog("M1 씬 만들기", "M1 씬이 이미 있습니다. 새로 만들어 덮어쓸까요?", "덮어쓰기", "취소"))
                return;

            Material soldier = GetOrCreateMaterial(SoldierMaterialPath, "Universal Render Pipeline/Lit");
            Material preview = GetOrCreateMaterial(PreviewMaterialPath, "Universal Render Pipeline/Unlit");
            if (soldier == null || preview == null) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(M0Path) == null) M0SceneSetup.CreateM0Scene();

            var scene = EditorSceneManager.OpenScene(M0Path, OpenSceneMode.Single);
            var battle = new GameObject("Battle");
            var bootstrap = battle.AddComponent<BattleBootstrap>();
            bootstrap.soldierMaterial = soldier;
            bootstrap.previewMaterial = preview;

            // 다른 경로로 저장하면 M0 파일은 그대로 두고 지금 열린 씬이 M1이 된다.
            EditorSceneManager.SaveScene(scene, M1Path);
            AddToBuildFirst(M1Path);
            Debug.Log("M1 씬을 만들었습니다: " + M1Path + " (빌드 목록 맨 앞에 추가됨)");
        }

        static Material GetOrCreateMaterial(string path, string shaderName)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
            {
                if (!mat.enableInstancing)
                {
                    mat.enableInstancing = true;
                    EditorUtility.SetDirty(mat);
                }
                return mat;
            }

            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("셰이더 '" + shaderName + "'를 찾을 수 없습니다. URP가 설치되어 있는지 확인하세요");
                return null;
            }
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets", "Materials");

            mat = new Material(shader) { enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SaveAssets();
            return mat;
        }

        static void AddToBuildFirst(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == path);
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
