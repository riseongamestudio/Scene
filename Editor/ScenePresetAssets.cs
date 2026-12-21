using System;
using System.IO;
using RiseOn.Transition;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene.Editor {
    internal static class ScenePresetAssets {
        internal static void Create(string folder) {
            if (!folder.StartsWith("Assets/", StringComparison.Ordinal) && !folder.StartsWith("Packages/com.riseon.scene/", StringComparison.Ordinal)) throw new ArgumentException("Choose a project Assets folder.");
            Directory.CreateDirectory(folder);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.riseon.scene/Runtime/Shaders/GradientMask.shader");
            var noise = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.riseon.scene/Runtime/Transitions/Assets/Noise.png");
            foreach (ScenePreset preset in Enum.GetValues(typeof(ScenePreset))) {
                var path = folder + "/" + preset + ".prefab";
                if (File.Exists(path)) throw new IOException("Preset already exists: " + path);
                var root = new GameObject(preset.ToString(), typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(PresetSceneEffect));
                try {
                    SceneHost.Fill((RectTransform)root.transform);
                    var effect = root.GetComponent<PresetSceneEffect>(); var data = new SerializedObject(effect);
                    data.FindProperty("preset").enumValueIndex = (int)preset;
                    data.FindProperty("maskShader").objectReferenceValue = shader;
                    if (preset is ScenePreset.Dissolve) data.FindProperty("mask").objectReferenceValue = noise;
                    if (preset is ScenePreset.Crossfade or ScenePreset.Dissolve) { data.FindProperty("exitSeconds").floatValue = .15f; data.FindProperty("enterSeconds").floatValue = .2f; }
                    else if (preset is ScenePreset.Wipe or ScenePreset.Iris or ScenePreset.Slide) { data.FindProperty("exitSeconds").floatValue = .2f; data.FindProperty("enterSeconds").floatValue = .25f; }
                    data.ApplyModifiedPropertiesWithoutUndo(); effect.SetupEditor(); UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, path);
                } finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            var authored = new GameObject("Authored cover", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(TransitionSceneEffect));
            try {
                SceneHost.Fill((RectTransform)authored.transform); var group = authored.GetComponent<CanvasGroup>();
                authored.GetComponent<Image>().color = Color.black;
                var effect = authored.GetComponent<TransitionSceneEffect>(); effect.ConfigureEditor(authored.GetComponent<Image>(), group);
                UnityEditor.PrefabUtility.SaveAsPrefabAsset(authored, folder + "/AuthoredCover.prefab");
            } finally { UnityEngine.Object.DestroyImmediate(authored); }
            var boot = new GameObject("Boot loading exit", typeof(RectTransform), typeof(BootLoadingExit));
            try { SceneHost.Fill((RectTransform)boot.transform); UnityEditor.PrefabUtility.SaveAsPrefabAsset(boot, folder + "/BootLoadingExit.prefab"); }
            finally { UnityEngine.Object.DestroyImmediate(boot); }
            AssetDatabase.Refresh();
        }
    }
}