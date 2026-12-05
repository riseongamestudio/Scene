using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Utils.Editor;
using RiseOn.Utils.Editor.SearchWindow;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace RiseOn.Scene.Editor {
    internal sealed class SceneSettingsProvider : SettingsProvider {
        private Vector2 scroll;
        private SceneEffectPreview preview;
        private string focus;
        private string catalogError;
        private SceneCatalogEditing.Preview renamePreview;
        internal SceneSettingsProvider() : base("Project/RiseOn/Scene", SettingsScope.Project) { label = "Scene"; }
        [SettingsProvider] private static SettingsProvider Create() { return new SceneSettingsProvider(); }
        [MenuItem("RiseOn/Scene/Settings")]
        private static void Open() { SettingsService.OpenProjectSettings("Project/RiseOn/Scene"); }
        public override void OnDeactivate() { preview?.Dispose(); preview = null; }
        public override void OnGUI(string searchContext) {
            EditorGUIUtility.labelWidth = Mathf.Min(150, EditorGUIUtility.currentViewWidth * .4f);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            var settings = SceneSettings.Current;
            if (catalogError != null) EditorGUILayout.HelpBox(catalogError, MessageType.Error);
            if (renamePreview != null) foreach (var path in renamePreview.removed) EditorGUILayout.HelpBox("Remove scene usages: " + path, MessageType.Error);
            foreach (var issue in SceneValidator.Issues()) {
                EditorGUILayout.HelpBox(issue.Message, MessageType.Error);
                if (GUILayout.Button(issue.Field is "build" ? "Fix build scenes" : issue.Owner is SceneBootSettings ? "Fix Boot settings" : "Fix " + ObjectNames.NicifyVariableName(issue.Field))) Navigate(this, issue);
            }
            try { SceneBuild.Entries(SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path)); }
            catch (Exception error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); if (GUILayout.Button("Open Build Profiles")) OpenProfiles(); }
            if (!AssetDatabase.Contains(settings)) {
                EditorGUILayout.HelpBox("Defaults work without an asset. Create project settings to save your effects and overrides.", MessageType.Info);
                if (GUILayout.Button("Create Scene settings")) SaveSettings(settings, SceneSettings.ResourcePath);
            }
            DrawScenes(this);
            using (var section = Section.Foldout("RiseOn.Scene.Presentation", "Transition", "The Scene overlay covers the full viewport. The indicator uses the safe area.")) {
                if (section.Open) {
                    var data = new SerializedObject(settings); data.Update();
                    GUI.SetNextControlName("transition"); EditorGUILayout.PropertyField(data.FindProperty("transition"), new GUIContent("Effect View Prefab", "Empty uses Fade, exit 150 ms / enter 200 ms."));
                    GUI.SetNextControlName("sortingOrder"); EditorGUILayout.PropertyField(data.FindProperty("sortingOrder"), new GUIContent("Cover order", "Default 15000 in the recommended 10000–19999 cover band. Editable across the Canvas range -32768–32767."));
                    GUI.SetNextControlName("indicator"); EditorGUILayout.PropertyField(data.FindProperty("indicator"), new GUIContent("Status View Prefab", "Passive uGUI view. Empty uses the built-in light/dark stage label. Appears after 350 ms of waiting, fading for 100 ms."));
                    if (data.ApplyModifiedProperties()) DeferredSave.Request(settings);
                    if (GUILayout.Button("Create effect presets")) {
                        var folder = EditorUtility.SaveFolderPanel("Create editable Scene presets", "Assets", "SceneTransitions");
                        if (!string.IsNullOrEmpty(folder)) {
                            var relative = FileUtil.GetProjectRelativePath(folder);
                            if (!relative.StartsWith("Assets/", StringComparison.Ordinal)) throw new InvalidOperationException("Choose a folder inside Assets.");
                            ScenePresetAssets.Create(relative);
                        }
                    }
                }
            }
            DrawOverrides(settings);
            using (var section = Section.Foldout("RiseOn.Scene.Preview", "Preview", "Exit to a sealed hold, wait as long as needed, then enter. Scrub restores rest on close.", open: false)) {
                if (section.Open) { preview ??= new SceneEffectPreview(); preview.Draw(settings.transition); }
            }
            using (var section = Section.Foldout("RiseOn.Scene.Boot", "Boot", "Scene owns its two Boot steps. Configure them on Bootstrapper.")) {
                if (section.Open && GUILayout.Button("Boot: edit in Bootstrapper")) SettingsService.OpenProjectSettings("Project/RiseOn/Bootstrapper");
            }
            if (Application.isPlaying) {
                using (var section = new Section("Runtime", "Latest immutable Scene snapshot; progress domains are separate.")) {
                    var state = SceneSdk.Snapshot;
                    EditorGUILayout.LabelField("Operation", state.OperationId + " / " + state.Operation);
                    EditorGUILayout.LabelField("Phase", state.Phase.ToString());
                    EditorGUILayout.LabelField("Resources", state.ResourceProgress.ToString("P0"));
                    EditorGUILayout.LabelField("Native prepare", state.NativePrepareProgress.ToString("P0"));
                    EditorGUILayout.LabelField("Outcome", state.Result?.Outcome.ToString() ?? "Running");
                    RepaintUtils.Request();
                }
            }
            if (focus != null && Event.current.type is EventType.Repaint) { EditorGUI.FocusTextInControl(focus); focus = null; }
            DeferredSave.Request(settings); EditorGUILayout.EndScrollView();

            static void DrawScenes(SceneSettingsProvider context) {
                using var section = new Section("Build scenes", "This is the effective Build Profile list, not a second catalog.");
                var profile = BuildProfile.GetActiveBuildProfile();
                EditorGUILayout.LabelField("Active profile", profile != null ? profile.name : "Global scene list");
                if (profile != null) {
                    EditorGUI.BeginChangeCheck();
                    var own = EditorGUILayout.Toggle("Override global scenes", profile.overrideGlobalScenes);
                    if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(profile, "Override scene list"); profile.overrideGlobalScenes = own; EditorUtility.SetDirty(profile); DeferredSave.Request(profile); }
                }
                EditorGUILayout.HelpBox(profile != null && profile.overrideGlobalScenes ? "Editing this profile's scene list. Switching profiles can change the generated Scenes API." : "Editing the shared global scene list. Switching profiles can change the generated Scenes API.", MessageType.Info);
                var scenes = SceneBuild.Effective;
                foreach (var scene in scenes) {
                    using (new EditorGUILayout.HorizontalScope()) {
                        var enabled = EditorGUILayout.Toggle(scene.enabled, GUILayout.Width(18));
                        if (enabled != scene.enabled) SetScenes(scenes.Select(item => new EditorBuildSettingsScene(item.path, item == scene ? enabled : item.enabled)).ToArray());
                        var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path);
                        var picked = (SceneAsset)EditorGUILayout.ObjectField(asset, typeof(SceneAsset), false);
                        if (picked != asset) {
                            if (picked == null) {
                                if (EditorUtility.DisplayDialog("Remove build scene?", scene.path + "\nGenerated callers and SceneId references may need updating.", "Remove", "Keep")) SetScenes(scenes.Where(item => item != scene).ToArray());
                            } else {
                                var path = AssetDatabase.GetAssetPath(picked);
                                if (scenes.Any(item => item.path == path)) EditorUtility.DisplayDialog("Scene already listed", path + " is already in this build list.", "OK");
                                else SetScenes(scenes.Select(item => item == scene ? new EditorBuildSettingsScene(path, item.enabled) : item).ToArray());
                            }
                        }
                        if (GUILayout.Button("First", GUILayout.Width(40))) SetScenes(new[] { new EditorBuildSettingsScene(scene.path, true) }.Concat(scenes.Where(item => item != scene)).ToArray());
                        if (GUILayout.Button("×", GUILayout.Width(20)) && EditorUtility.DisplayDialog("Remove build scene?", scene.path + "\nGenerated callers and SceneId references may need updating.", "Remove", "Keep")) SetScenes(scenes.Where(item => item != scene).ToArray());
                    }
                }
                var drop = GUILayoutUtility.GetRect(0, 32, GUILayout.ExpandWidth(true));
                GUI.Box(drop, "Drop Scene assets to add");
                if (drop.Contains(Event.current.mousePosition) && Event.current.type is EventType.DragUpdated or EventType.DragPerform) {
                    var assets = DragAndDrop.objectReferences.OfType<SceneAsset>().Select(AssetDatabase.GetAssetPath).Where(path => !scenes.Any(scene => scene.path == path)).Distinct().ToArray();
                    DragAndDrop.visualMode = assets.Length > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                    if (Event.current.type is EventType.DragPerform && assets.Length > 0) { DragAndDrop.AcceptDrag(); SetScenes(scenes.Concat(assets.Select(path => new EditorBuildSettingsScene(path, true))).ToArray()); }
                    Event.current.Use();
                }
                var order = EditorGUILayout.GetControlRect();
                if (GUI.Button(order, "Order and enable scenes")) ChoiceSearchWindow.OpenOrder(order, "Build scenes", scenes.Select(scene => new SearchChoice<string>(SceneBuild.Identifier(scene.path), scene.path)),
                    () => SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path).ToList(), ordered => {
                        var current = SceneBuild.Effective;
                        SetScenes(ordered.Select(path => new EditorBuildSettingsScene(path, true)).Concat(current.Where(scene => !ordered.Contains(scene.path)).Select(scene => new EditorBuildSettingsScene(scene.path, false))).ToArray());
                    });
                using (new EditorGUILayout.HorizontalScope()) {
                    if (GUILayout.Button("Build Profiles")) OpenProfiles();
                    if (profile != null && GUILayout.Button("Ping profile")) EditorGUIUtility.PingObject(profile);
                }
                var stale = false;
                try { SceneBuild.Validate(scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray()); }
                catch { stale = true; }
                EditorGUILayout.LabelField("Generated API", stale ? "Apply required" : "Up to date");
                EditorGUILayout.HelpBox("Apply writes the catalog. Preview renames lists symbol-bound caller edits; Refactor and Apply writes those callers and the catalog together. Revert restores the last apply, including callers; asset names and build lists stay as edited.", MessageType.Info);
                if (GUILayout.Button("Preview renames")) EditCatalog(context, () => context.renamePreview = SceneCatalogEditing.PreviewRenames());
                if (context.renamePreview != null) {
                    foreach (var rename in context.renamePreview.renames) EditorGUILayout.LabelField(rename.From + " → " + rename.To, EditorStyles.wordWrappedLabel);
                    foreach (var path in context.renamePreview.callers?.Paths ?? Array.Empty<string>()) EditorGUILayout.LabelField(path, EditorStyles.wordWrappedLabel);
                    if (GUILayout.Button("Refactor and Apply")) EditCatalog(context, () => { SceneCatalogEditing.Apply(context.renamePreview); context.renamePreview = null; });
                }
                if (GUILayout.Button("Apply")) EditCatalog(context, () => { SceneBuild.Generate(); context.renamePreview = null; });
                var revertProblem = SceneCatalogEditing.RevertProblem();
                using (new EditorGUI.DisabledScope(revertProblem != null)) {
                    if (GUILayout.Button(new GUIContent("Revert", revertProblem ?? "Restore the last catalog apply and its caller edits."))) EditCatalog(context, () => { SceneCatalogEditing.Revert(); context.renamePreview = null; });
                }
            }
            static void EditCatalog(SceneSettingsProvider context, Action action) {
                try { action(); context.catalogError = null; }
                catch (Exception error) { context.catalogError = error.Message; Debug.LogException(error); }
            }
            static void DrawOverrides(SceneSettings settings) {
                using var section = Section.Foldout("RiseOn.Scene.Overrides", "Overrides", "Request → directed source/target pair → target → default. Pure unload uses source → default.", buttons: 1, open: false);
                if (section.Button(0, SdfIconType.Plus, "Add an effect override")) { Undo.RecordObject(settings, "Add scene effect override"); settings.overrides.Add(new SceneOverride()); EditorUtility.SetDirty(settings); DeferredSave.Request(settings); }
                if (!section.Open) return;
                for (var i = 0; i < settings.overrides.Count; i++) {
                    var data = new SerializedObject(settings); data.Update(); var item = data.FindProperty("overrides").GetArrayElementAtIndex(i);
                    using (new EditorGUILayout.HorizontalScope()) {
                        EditorGUILayout.LabelField("Override " + (i + 1));
                        if (GUILayout.Button("Remove", GUILayout.Width(65))) { Undo.RecordObject(settings, "Remove scene effect override"); settings.overrides.RemoveAt(i); EditorUtility.SetDirty(settings); DeferredSave.Request(settings); break; }
                    }
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("useSource"), new GUIContent("Directed pair"));
                    if (item.FindPropertyRelative("useSource").boolValue) {
                        using (new EditorGUI.IndentLevelScope()) EditorGUILayout.PropertyField(item.FindPropertyRelative("source"), new GUIContent("Source"));
                    }
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("target"), new GUIContent("Target / unload source"));
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("transition"), new GUIContent("Effect"));
                    ChoiceFieldUtils.Enum(new GUIContent("Memory policy"), item.FindPropertyRelative("memoryPolicy"));
                    if (data.ApplyModifiedProperties()) DeferredSave.Request(settings);
                }
            }
            static void Navigate(SceneSettingsProvider context, SceneValidator.Issue issue) {
                if (issue.Field is "build") { OpenProfiles(); return; }
                if (issue.Owner is SceneBootSettings) { RiseOn.Bootstrapper.Editor.BootSettingsNavigation.Open(SceneSdk.Boot.Load); return; }
                if (issue.Owner is SceneAsset) { AssetDatabase.OpenAsset(issue.Owner); return; }
                Selection.activeObject = issue.Owner; EditorGUIUtility.PingObject(issue.Owner);
                if (issue.Owner is not SceneSettings) return;
                SessionState.SetBool(issue.Field is "overrides" ? "RiseOn.Scene.Overrides" : "RiseOn.Scene.Presentation", true);
                context.focus = issue.Field; context.scroll = new Vector2(0, issue.Field is "overrides" ? float.MaxValue : 0);
                RepaintUtils.Request();
            }
        }
        internal static void SetScenes(EditorBuildSettingsScene[] scenes) {
            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile != null && profile.overrideGlobalScenes) { Undo.RecordObject(profile, "Edit build scenes"); profile.scenes = scenes; EditorUtility.SetDirty(profile); DeferredSave.Request(profile); }
            else {
                var settings = UnityEngine.Resources.FindObjectsOfTypeAll<EditorBuildSettings>().FirstOrDefault();
                if (settings == null) throw new InvalidOperationException("Unity's global build settings object is unavailable for Undo.");
                Undo.RegisterCompleteObjectUndo(settings, "Edit global build scenes");
                EditorBuildSettings.scenes = scenes;
            }
        }
        internal static void SaveSettings(ScriptableObject settings, string name) {
            var path = EditorUtility.SaveFilePanelInProject("Save Scene settings in Resources", name, "asset", "Choose an Assets/Resources folder.");
            if (string.IsNullOrEmpty(path)) return;
            if (!path.Contains("/Resources/") || System.IO.Path.GetFileNameWithoutExtension(path) != name) throw new InvalidOperationException("Use " + name + ".asset in a Resources folder.");
            settings.hideFlags = HideFlags.None; AssetDatabase.CreateAsset(settings, path); AssetDatabase.SaveAssetIfDirty(settings);
        }
        private static void OpenProfiles() { EditorApplication.ExecuteMenuItem("File/Build Profiles"); }
    }
}