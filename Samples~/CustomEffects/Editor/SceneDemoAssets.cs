using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RiseOn.Scene.Samples.Editor {
    internal static class SceneDemoAssets {
        [MenuItem("RiseOn/Tools/Create Continuous Scene Demo", priority = 2000)]
        private static void Create() {
            const string folder = "Assets/SceneDemo";
            if (Directory.Exists(folder)) throw new IOException("Assets/SceneDemo already exists. Choose a clean project copy for the sample.");
            for (var i = 0; i < SceneManager.sceneCount; i++) {
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path)) throw new InvalidOperationException("Save or close untitled scenes before creating the Continuous demo.");
            }
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            var effectRoot = new GameObject("Shared sprite", typeof(RectTransform), typeof(SharedSpriteTransition));
            var effectPrefab = UnityEditor.PrefabUtility.SaveAsPrefabAsset(effectRoot, folder + "/SharedSprite.prefab").GetComponent<SharedSpriteTransition>();
            UnityEngine.Object.DestroyImmediate(effectRoot);
            var original = SceneManager.GetActiveScene();
            try {
                CreateScene("SceneDemoSource", true, effectPrefab);
                CreateScene("SceneDemoTarget", false, effectPrefab);
                foreach (var source in new[] { true, false }) {
                    var path = folder + (source ? "/SceneDemoSource.unity" : "/SceneDemoTarget.unity");
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); SceneManager.SetActiveScene(scene);
                    try {
                        var manager = scene.GetRootGameObjects()[0].GetComponentInChildren<SceneDemoManager>(true);
                        var data = new SerializedObject(manager);
                        data.FindProperty("next").FindPropertyRelative("guid").stringValue = AssetDatabase.AssetPathToGUID(folder + (source ? "/SceneDemoTarget.unity" : "/SceneDemoSource.unity"));
                        data.ApplyModifiedPropertiesWithoutUndo(); EditorSceneManager.SaveScene(scene);
                    } finally { EditorSceneManager.CloseScene(scene, true); }
                }
            } finally { if (original.IsValid()) SceneManager.SetActiveScene(original); }
            AssetDatabase.Refresh();

            static void CreateScene(string name, bool source, SceneTransition prefab) {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive); SceneManager.SetActiveScene(scene);
                try {
                    var content = new GameObject("Content", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup), typeof(SharedSpriteBinding), typeof(SceneDemoManager));
                    var canvas = content.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
                    var scaler = content.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
                    var logo = new GameObject("Logo", typeof(RectTransform), typeof(Image)); logo.transform.SetParent(content.transform, false);
                    var rect = (RectTransform)logo.transform; rect.sizeDelta = new Vector2(160, 160); rect.anchoredPosition = source ? new Vector2(-250, -200) : new Vector2(250, 350);
                    var image = logo.GetComponent<Image>(); image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"); image.color = new Color(1, .8f, .2f); image.enabled = source;
                    content.GetComponent<CanvasGroup>().alpha = source ? 1 : 0;
                    var binding = new SerializedObject(content.GetComponent<SharedSpriteBinding>());
                    binding.FindProperty("logo").objectReferenceValue = image; binding.FindProperty("content").objectReferenceValue = content.GetComponent<CanvasGroup>(); binding.ApplyModifiedPropertiesWithoutUndo();
                    var manager = new SerializedObject(content.GetComponent<SceneDemoManager>()); manager.FindProperty("transition").objectReferenceValue = prefab;
                    if (source) {
                        var backdrop = new GameObject("Shared backdrop");
                        var camera = new GameObject("Camera", typeof(Camera)); camera.transform.SetParent(backdrop.transform); camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor; camera.GetComponent<Camera>().backgroundColor = new Color(.08f, .28f, .4f);
                        manager.FindProperty("backdrop").objectReferenceValue = backdrop;
                    }
                    manager.ApplyModifiedPropertiesWithoutUndo(); EditorSceneManager.SaveScene(scene, "Assets/SceneDemo/" + name + ".unity");
                } finally { EditorSceneManager.CloseScene(scene, true); }
            }
        }
    }
}