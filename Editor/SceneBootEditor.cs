using System;
using RiseOn.Bootstrapper;
using RiseOn.Bootstrapper.Editor;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Scene.Editor {
    internal sealed class SceneBootEditor : IBootStepEditor {
        public bool Supports(BootStep step) { return step is SceneSdk.Boot.LoadStep or SceneSdk.Boot.ActivateStep; }
        public void Draw(BootStep step) {
            var settings = SceneBootSettings.Current;
            if (!AssetDatabase.Contains(settings) && GUILayout.Button("Create Scene Boot settings")) SceneSettingsProvider.SaveSettings(settings, SceneBootSettings.ResourcePath);
            if (step is SceneSdk.Boot.LoadStep) {
                var data = new SerializedObject(settings); data.Update();
                EditorGUILayout.PropertyField(data.FindProperty("loading"), new GUIContent("Loading scene"));
                EditorGUILayout.PropertyField(data.FindProperty("destination"), new GUIContent("Initial destination"));
                EditorGUILayout.PropertyField(data.FindProperty("loadingExit"), new GUIContent("Loading exit"));
                if (data.ApplyModifiedProperties()) {
                    if (!AssetDatabase.Contains(settings)) SceneSettingsProvider.SaveSettings(settings, SceneBootSettings.ResourcePath);
                    DeferredSave.Request(settings);
                }
                EditorGUILayout.HelpBox("Prepare Unity assets for intervening steps before Load closes the native activation gate. Activate requires Load and every enabled blocking startup step. Configure Enabled and Background on Bootstrapper; a blocking step after Activate is a dependency cycle. An Ads launch step may run between them and must await actual dismissal.", MessageType.Info);
            }
        }
    }
}