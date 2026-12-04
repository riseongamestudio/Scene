using System;
using RiseOn.Bootstrapper;
using RiseOn.Bootstrapper.Editor;
using RiseOn.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Scene.Editor {
    [InitializeOnLoad]
    internal sealed class SceneBootEditor : IBootStepEditor {
        static SceneBootEditor() { BootEditorCatalog.Register(new SceneBootEditor()); }
        public bool Supports(BootStep step) { return step is SceneSdk.Boot.LoadStep or SceneSdk.Boot.ActivateStep; }
        public void Draw(BootStep step) {
            var settings = SceneBootSettings.Current;
            if (!AssetDatabase.Contains(settings) && GUILayout.Button("Create Scene Boot settings")) SceneSettingsProvider.SaveSettings(settings, SceneBootSettings.ResourcePath);
            var common = RiseOn.Bootstrapper.SceneSdk.Boot.Load.Settings.Enabled || RiseOn.Bootstrapper.SceneSdk.Boot.Activate.Settings.Enabled;
            if (settings.load.Enabled && common) EditorGUILayout.HelpBox("Disable Bootstrapper's common scene steps when enabling the Scene pair.", MessageType.Error);
            if (step is SceneSdk.Boot.LoadStep) {
                var data = new SerializedObject(settings); data.Update();
                EditorGUILayout.PropertyField(data.FindProperty("loading"), new GUIContent("Loading scene"));
                EditorGUILayout.PropertyField(data.FindProperty("destination"), new GUIContent("Initial destination"));
                EditorGUILayout.PropertyField(data.FindProperty("loadingExit"), new GUIContent("Loading exit"));
                if (data.ApplyModifiedProperties()) DeferredSave.Request(settings);
                EditorGUILayout.HelpBox("Prepare Unity assets for intervening steps before Load closes the native activation gate. Activate requires Load. An Ads launch step may run between them and must await actual dismissal.", MessageType.Info);
            }
            DeferredSave.Request(settings);
        }
    }
}