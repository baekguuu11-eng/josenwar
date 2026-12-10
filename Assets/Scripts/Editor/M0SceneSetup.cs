#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using JoseonWar.Core;

namespace JoseonWar.EditorTools
{
    /// <summary>메뉴 한 번으로 M0 테스트 씬(700x400m 평원 + 전투 카메라)을 만든다.</summary>
    public static class M0SceneSetup
    {
        [MenuItem("JoseonWar/M0 씬 만들기")]
        public static void CreateM0Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Plane 기본 크기는 10x10m 이므로 700x400m 로 확대
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(350f, 0f, 200f);
            ground.transform.localScale = new Vector3(70f, 1f, 40f);

            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }
            cam.farClipPlane = 2000f;
            if (cam.GetComponent<RtsCameraController>() == null)
                cam.gameObject.AddComponent<RtsCameraController>();

            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/M0.unity");
            Debug.Log("M0 씬을 만들었습니다: Assets/Scenes/M0.unity");
        }
    }
}
#endif
