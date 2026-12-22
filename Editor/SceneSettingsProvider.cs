using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using RiseOn.Core.Editor.SearchWindow;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace RiseOn.Scene.Editor {
    internal sealed class SceneSettingsProvider : SettingsProvider {
        private readonly SectionRows buildRows = new();
        private bool buildBarLit;
        private int pickRevision;
        private bool pageActive;
        private SceneEffectPreview preview;
        private readonly SectionRows overrideRows = new();
        private readonly Dictionary<SceneOverride, bool> overrideOpen = new();
        private string catalogError;
        private SceneCatalogEditing.Preview renamePreview;
        internal SceneSettingsProvider() : base("Project/RiseOn/Scene", SettingsScope.Project) { label = "Scene"; }
        [SettingsProvider] private static SettingsProvider Create() { return new SceneSettingsProvider(); }
        [MenuItem("RiseOn/Scene", priority = 1000)]
        private static void Open() { SettingsService.OpenProjectSettings("Project/RiseOn/Scene"); }
        private EditorBuildSettingsScene[] initialGlobalScenes;
        private readonly Dictionary<BuildProfile, (EditorBuildSettingsScene[] Scenes, bool Override)> initialProfiles = new();
        public override void OnActivate(string searchContext, UnityEngine.UIElements.VisualElement rootElement) { pickRevision++; pageActive = true; AcceptBuildList(); }
        internal bool HasPendingBuildList => initialGlobalScenes != null && (!SameScenes(EditorBuildSettings.globalScenes, initialGlobalScenes)
            || initialProfiles.Any(pair => pair.Key != null && (pair.Key.overrideGlobalScenes != pair.Value.Override || !SameScenes(pair.Key.scenes, pair.Value.Scenes))));
        private void AcceptBuildList() {
            initialGlobalScenes = CopyScenes(EditorBuildSettings.globalScenes);
            initialProfiles.Clear(); CaptureProfile();
        }
        private void CaptureProfile() {
            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile != null && !initialProfiles.ContainsKey(profile)) initialProfiles.Add(profile, (CopyScenes(profile.scenes), profile.overrideGlobalScenes));
        }
        private static bool SameScenes(EditorBuildSettingsScene[] first, EditorBuildSettingsScene[] second) {
            return first.Select(scene => (scene.path, scene.enabled)).SequenceEqual(second.Select(scene => (scene.path, scene.enabled)));
        }
        private static EditorBuildSettingsScene[] CopyScenes(EditorBuildSettingsScene[] scenes) {
            return scenes.Select(scene => new EditorBuildSettingsScene(scene.path, scene.enabled)).ToArray();
        }
        internal void ResolvePendingBuildList(bool apply) {
            if (apply) SceneCatalogEditing.Apply(SceneCatalogEditing.PreviewRenames());
            else {
                if (!SameScenes(EditorBuildSettings.globalScenes, initialGlobalScenes)) {
                    var global = UnityEngine.Resources.FindObjectsOfTypeAll<EditorBuildSettings>().FirstOrDefault();
                    if (global == null) throw new InvalidOperationException("Unity's global build settings object is unavailable for Undo.");
                    Undo.RegisterCompleteObjectUndo(global, "Discard unapplied global scene list edits");
                    EditorBuildSettings.globalScenes = CopyScenes(initialGlobalScenes);
                }
                foreach (var pair in initialProfiles) {
                    var profile = pair.Key;
                    if (profile == null || (profile.overrideGlobalScenes == pair.Value.Override && SameScenes(profile.scenes, pair.Value.Scenes))) continue;
                    Undo.RegisterCompleteObjectUndo(profile, "Discard unapplied profile scene list edits");
                    profile.scenes = CopyScenes(pair.Value.Scenes);
                    profile.overrideGlobalScenes = pair.Value.Override;
                    EditorUtility.SetDirty(profile); DeferredSave.Request(profile);
                }
            }
            renamePreview = null; AcceptBuildList();
        }
        public override void OnDeactivate() {
            pickRevision++; pageActive = false;
            try {
                if (HasPendingBuildList || renamePreview != null) {
                    var apply = EditorUtility.DisplayDialog("Unapplied Scene catalog edits", "Apply the current scene catalog and any previewed caller renames, or discard build list edits made on this page. Discard leaves scene assets, already applied files and transition settings unchanged.", "Apply catalog and callers", "Discard build list edits");
                    ResolvePendingBuildList(apply);
                }
            } catch (Exception error) { Debug.LogException(error); }
            finally { preview?.Dispose(); preview = null; }
        }
        public override void OnGUI(string searchContext) {
            using var page = SettingsPage.Begin();
            var settings = SceneSettings.Current;
            if (catalogError != null) EditorGUILayout.HelpBox(catalogError, MessageType.Error);
            if (renamePreview != null) foreach (var path in renamePreview.removed) EditorGUILayout.HelpBox("Remove scene usages: " + path, MessageType.Error);
            foreach (var issue in SceneValidator.Issues()) {
                EditorGUILayout.HelpBox(issue.Message, MessageType.Error);
                if (GUILayout.Button(issue.Field is "build" ? "Fix build scenes" : issue.Owner is SceneBootSettings ? "Fix Bootstrap settings" : "Fix " + ObjectNames.NicifyVariableName(issue.Field))) Navigate(this, issue);
            }
            try { SceneBuild.Entries(SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path)); }
            catch (Exception error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); if (GUILayout.Button("Open Build Profiles")) OpenProfiles(); }
            RiseOn.Bootstrap.Editor.BootSettingsNavigation.DrawLink(SceneSdk.Boot.Load);
            if (!AssetDatabase.Contains(settings)) {
                EditorGUILayout.HelpBox("Defaults work without an asset. Create project settings to save your effects and overrides.", MessageType.Info);
                if (GUILayout.Button("Create Scene settings")) SaveSettings(settings, SceneSettings.ResourcePath);
            }
            DrawScenes(this);
            using (var section = Section.Foldout("RiseOn.Scene.Presentation", "Transition", "The Scene overlay covers the full viewport. The indicator uses the safe area.")) {
                if (section.Open) {
                    var data = new SerializedObject(settings); data.Update();
                    var effectView = data.FindProperty("customEffectView");
                    EditorGUILayout.PropertyField(effectView, new GUIContent("Custom Effect View", "Empty uses Fade, exit 300 ms / enter 300 ms."));
                    SettingsFocus.Drawn(settings, "customEffectView", GUILayoutUtility.GetLastRect());
                    if (effectView.objectReferenceValue == null) EditorGUILayout.HelpBox("Empty uses the built-in view, a fade.", MessageType.None);
                    EditorGUILayout.PropertyField(data.FindProperty("sortingOrder"), new GUIContent("Cover order", "Default 15000 in the recommended 10000–19999 cover band. Editable across the Canvas range -32768–32767."));
                    SettingsFocus.Drawn(settings, "sortingOrder", GUILayoutUtility.GetLastRect());
                    var statusView = data.FindProperty("customStatusView");
                    EditorGUILayout.PropertyField(statusView, new GUIContent("Custom Status View", "Passive uGUI view. Empty shows a progress bar with a spinner and percentage. Appears after 350 ms of waiting, fading for 100 ms."));
                    SettingsFocus.Drawn(settings, "customStatusView", GUILayoutUtility.GetLastRect());
                    if (statusView.objectReferenceValue == null) EditorGUILayout.HelpBox("Empty uses the built-in view, a progress bar.", MessageType.None);
                    if (data.ApplyModifiedProperties()) DeferredSave.Request(settings);
                    if (GUILayout.Button("Create effect presets")) {
                        ScenePresetAssets.Create("Assets/RiseOn/Scene/Presets");
                    }
                }
            }
            DrawOverrides(settings);
            using (var section = Section.Foldout("RiseOn.Scene.Preview", "Preview", "Cover to a sealed hold, wait as long as needed, then reveal. Scrub restores rest on close.", open: false)) {
                if (section.Open) { preview ??= new SceneEffectPreview(); preview.Draw(settings.customEffectView); }
            }
            if (Application.isPlaying) {
                using (var section = new Section("Runtime", "Latest immutable Scene snapshot; progress domains are separate.")) {
                    var state = SceneSdk.Snapshot;
                    EditorGUILayout.LabelField("Operation", state.OperationId + " / " + state.Operation);
                    EditorGUILayout.LabelField("Phase", state.Phase.ToString());
                    EditorGUILayout.LabelField("Resources", state.ResourceProgress.ToString("P0"));
                    EditorGUILayout.LabelField("Native prepare", state.NativePrepareProgress.ToString("P0"));
                    EditorGUILayout.LabelField("Outcome", state.Result?.Code.ToString() ?? "Running");
                    RepaintUtility.Request();
                }
            }
            DeferredSave.Request(settings);

            static void DrawScenes(SceneSettingsProvider context) {
                using (var configuration = new Section("Build configuration", "Uses the effective Build Profile list, not a second catalog.")) {
                    context.CaptureProfile();
                    var configurationProfile = BuildProfile.GetActiveBuildProfile();
                    var pickedProfile = (BuildProfile)EditorGUILayout.ObjectField(new GUIContent("Active profile", "Choose a Build Profile here. None edits the global scene list."), configurationProfile, typeof(BuildProfile), false);
                    if (pickedProfile != configurationProfile) { context.SelectProfile(pickedProfile); GUIUtility.ExitGUI(); }
                    if (configurationProfile != null) {
                        EditorGUI.BeginChangeCheck();
                        var own = EditorGUILayout.Toggle("Override global scenes", configurationProfile.overrideGlobalScenes);
                        if (EditorGUI.EndChangeCheck()) context.SetOverride(own);
                    }
                    EditorGUILayout.HelpBox(configurationProfile != null && configurationProfile.overrideGlobalScenes ? "Editing this profile's scene list. Switching profiles can change the generated Scenes API." : "Editing the shared global scene list. Switching profiles can change the generated Scenes API.", MessageType.Info);
                    using (new EditorGUILayout.HorizontalScope()) {
                        if (GUILayout.Button("Build Profiles")) OpenProfiles();
                        if (configurationProfile != null && GUILayout.Button("Ping profile")) EditorGUIUtility.PingObject(configurationProfile);
                    }
                }
                var profile = BuildProfile.GetActiveBuildProfile();
                var scenes = SceneBuild.Effective;
                var eventType = Event.current.type;
                Rect buildBar;
                using (var list = Section.Foldout("RiseOn.Scene.BuildScenes", "Build scenes", "Drag to reorder; toggle scenes to include them in this build. First also enables a scene.", open: false, buttons: 1, padded: false, showArrow: scenes.Length > 0)) {
                    buildBar = list.Bar;
                    var revision = context.pickRevision;
                    var profileList = profile != null && profile.overrideGlobalScenes;
                    if (list.Button(0, SdfIconType.Plus, "Add a Scene asset")) ObjectSearchWindow.Open(list.ButtonRect(0), "Add build scene", node => {
                        if (!context.pageActive || revision != context.pickRevision || !GUI.enabled || node.Data is not SceneAsset sceneAsset) return;
                        if (BuildProfile.GetActiveBuildProfile() != profile || profileList != (profile != null && profile.overrideGlobalScenes)) context.catalogError = "The active Build Profile changed. Choose the scene again for the current list.";
                        else context.InsertSceneAssets(SceneBuild.Effective.Length, new[] { sceneAsset });
                        RepaintUtility.Request();
                    }, typeof(SceneAsset), allowSceneObjects: false);
                    if (list.Open) context.buildRows.Draw(scenes.Length, index => {
                        var scene = scenes[index];
                        var row = BuildSceneRowRects(EditorGUILayout.GetControlRect(), EditorStyles.miniButton);
                        var enabled = EditorGUI.Toggle(row.Enabled, scene.enabled);
                        if (enabled != scene.enabled) context.SetScenes(scenes.Select(item => new EditorBuildSettingsScene(item.path, item == scene ? enabled : item.enabled)).ToArray());
                        var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path);
                        var picked = (SceneAsset)EditorGUI.ObjectField(row.Asset, asset, typeof(SceneAsset), false);
                        if (picked != asset) {
                            if (picked == null) Remove(index);
                            else {
                                var path = AssetDatabase.GetAssetPath(picked);
                                if (scenes.Any(item => item.path == path)) EditorUtility.DisplayDialog("Scene already listed", path + " is already in this build list.", "OK");
                                else context.SetScenes(scenes.Select(item => item == scene ? new EditorBuildSettingsScene(path, item.enabled) : item).ToArray());
                            }
                        }
                        if (GUI.Button(row.First, new GUIContent("First", "Enable this scene and move it before the other build scenes."), EditorStyles.miniButton)) context.SetScenes(FirstScene(scenes, index));
                    }, "Add a Scene asset with + or drop it here.", (from, to) => {
                        var ordered = scenes.ToList(); var item = ordered[from]; ordered.RemoveAt(from); ordered.Insert(to, item); context.SetScenes(ordered.ToArray());
                    }, Remove, "Remove build scene", takes: context.CanInsertScene, drop: (index, assets) => context.InsertSceneAssets(index, assets));
                }
                context.HandleBuildSceneBarDrop(buildBar, eventType);
                void Remove(int index) {
                    var scene = scenes[index];
                    if (EditorUtility.DisplayDialog("Remove build scene?", scene.path + "\nGenerated callers and SceneId references may need updating.", "Remove", "Keep")) context.SetScenes(scenes.Where((item, at) => at != index).ToArray());
                }
                using var catalog = new Section("Scene catalog", "Generated API and caller changes for the effective build scenes.");
                var stale = false;
                try { SceneBuild.Validate(scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray()); }
                catch { stale = true; }
                EditorGUILayout.LabelField("Generated API", stale ? "Apply required" : "Up to date");
                EditorGUILayout.HelpBox("Apply writes the catalog. Preview renames lists symbol-bound caller edits; Refactor and Apply writes those callers and the catalog together. Revert last catalog and callers restores the last apply; scene assets and the build list keep their current edits.", MessageType.Info);
                if (GUILayout.Button("Preview renames")) EditCatalog(context, () => context.renamePreview = SceneCatalogEditing.PreviewRenames());
                if (context.renamePreview != null) {
                    foreach (var rename in context.renamePreview.renames) EditorGUILayout.LabelField(rename.From + " → " + rename.To, EditorStyles.wordWrappedLabel);
                    foreach (var path in context.renamePreview.callers?.Paths ?? Array.Empty<string>()) EditorGUILayout.LabelField(path, EditorStyles.wordWrappedLabel);
                    if (GUILayout.Button("Refactor callers and apply catalog")) EditCatalog(context, () => { SceneCatalogEditing.Apply(context.renamePreview); context.renamePreview = null; context.AcceptBuildList(); });
                }
                if (GUILayout.Button("Apply scene catalog")) EditCatalog(context, () => { SceneBuild.Generate(); context.renamePreview = null; context.AcceptBuildList(); });
                var revertProblem = SceneCatalogEditing.RevertProblem();
                using (new EditorGUI.DisabledScope(revertProblem != null)) {
                    if (GUILayout.Button(new GUIContent("Revert last catalog and callers", revertProblem ?? "Restore the last catalog apply and its caller edits."))) {
                        if (EditorUtility.DisplayDialog("Revert last catalog and callers?", "Restore generated catalog, name mapping and caller files from the last Apply. Scene assets and the build list keep their current edits.", "Revert catalog and callers", "Keep current files"))
                            EditCatalog(context, () => { SceneCatalogEditing.Revert(); context.renamePreview = null; });
                    }
                }
            }
            static void EditCatalog(SceneSettingsProvider context, Action action) {
                try { action(); context.catalogError = null; }
                catch (Exception error) { context.catalogError = error.Message; Debug.LogException(error); }
            }
            static void Navigate(SceneSettingsProvider context, SceneValidator.Issue issue) {
                if (issue.Field is "build") { OpenProfiles(); return; }
                if (issue.Owner is SceneBootSettings) { RiseOn.Bootstrap.Editor.BootSettingsNavigation.Open(SceneSdk.Boot.Load); return; }
                if (issue.Owner is SceneAsset) { AssetDatabase.OpenAsset(issue.Owner); return; }
                Selection.activeObject = issue.Owner; EditorGUIUtility.PingObject(issue.Owner);
                if (issue.Owner is not SceneSettings) return;
                SessionState.SetBool(issue.Field is "overrides" ? "RiseOn.Scene.Overrides" : "RiseOn.Scene.Presentation", true);
                if (issue.Field is "overrides" && ((SceneSettings)issue.Owner).overrides.Count > 0) {
                    context.overrideOpen[((SceneSettings)issue.Owner).overrides[0]] = true;
                    SettingsFocus.Request(issue.Owner, "overrides.Array.data[0].target");
                } else SettingsFocus.Request(issue.Owner, issue.Field);
                RepaintUtility.Request();
            }
        }
        private void DrawOverrides(SceneSettings settings) {
            using var section = Section.Foldout("RiseOn.Scene.Overrides", "Overrides",
                "Request → directed source/target pair → target → default. Pure unload uses source → default.",
                buttons: 1, open: false, padded: false, showArrow: settings.overrides.Count > 0);
            if (section.Button(0, SdfIconType.Plus, "Add an effect override")) {
                var item = AddOverride(settings);
                overrideOpen[item] = true;
            }
            if (settings.overrides.Count == 0) SettingsFocus.Drawn(settings, "overrides", section.Bar);
            if (!section.Open) return;
            overrideRows.Draw(settings.overrides.Count, index => {
                var value = settings.overrides[index];
                var data = new SerializedObject(settings); data.Update();
                var item = data.FindProperty("overrides").GetArrayElementAtIndex(index);
                var header = SectionRows.MarkFirstRow(EditorGUILayout.GetControlRect());
                overrideOpen.TryGetValue(value, out var expanded);
                overrideOpen[value] = EditorGUI.Foldout(header, expanded, "Override " + (index + 1), true);
                if (GUI.enabled && Event.current.type is EventType.ContextClick && header.Contains(Event.current.mousePosition)) {
                    var revision = pickRevision;
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Duplicate"), false, () => {
                        if (!pageActive || revision != pickRevision || !GUI.enabled || settings != SceneSettings.Current) return;
                        var current = settings.overrides.IndexOf(value);
                        if (current >= 0) overrideOpen[DuplicateOverride(settings, current)] = true;
                    });
                    menu.ShowAsContext(); Event.current.Use();
                }
                if (!overrideOpen[value]) return;
                EditorGUILayout.PropertyField(item.FindPropertyRelative("useSource"), new GUIContent("Directed pair"));
                if (item.FindPropertyRelative("useSource").boolValue)
                    EditorGUILayout.PropertyField(item.FindPropertyRelative("source"), new GUIContent("Source"));
                EditorGUILayout.PropertyField(item.FindPropertyRelative("target"), new GUIContent("Target / unload source"));
                SettingsFocus.Drawn(settings, item.propertyPath + ".target", GUILayoutUtility.GetLastRect());
                EditorGUILayout.PropertyField(item.FindPropertyRelative("transition"), new GUIContent("Effect"));
                ChoiceFieldUtility.Enum(new GUIContent("Memory policy"), item.FindPropertyRelative("memoryPolicy"));
                if (data.ApplyModifiedProperties()) DeferredSave.Request(settings);
            }, "Add an effect override with +.",
                (from, to) => MoveOverride(settings, from, to),
                index => {
                    var removed = settings.overrides[index];
                    RemoveOverride(settings, index); overrideOpen.Remove(removed);
                }, "Remove effect override", marksFirstRow: true);
        }
        internal static SceneOverride AddOverride(SceneSettings settings) {
            Undo.RecordObject(settings, "Add scene effect override");
            var item = new SceneOverride(); settings.overrides.Add(item);
            ChangedOverrides(settings); return item;
        }
        internal static SceneOverride DuplicateOverride(SceneSettings settings, int index) {
            Undo.RecordObject(settings, "Duplicate scene effect override");
            var source = settings.overrides[index];
            var copy = new SceneOverride { useSource = source.useSource, source = source.source, target = source.target,
                transition = source.transition, memoryPolicy = source.memoryPolicy };
            settings.overrides.Insert(index + 1, copy);
            ChangedOverrides(settings); return copy;
        }
        internal static void MoveOverride(SceneSettings settings, int from, int to) {
            if (from == to) return;
            Undo.RecordObject(settings, "Reorder scene effect overrides");
            var item = settings.overrides[from]; settings.overrides.RemoveAt(from); settings.overrides.Insert(to, item);
            ChangedOverrides(settings);
        }
        internal static void RemoveOverride(SceneSettings settings, int index) {
            Undo.RecordObject(settings, "Remove scene effect override");
            settings.overrides.RemoveAt(index); ChangedOverrides(settings);
        }
        private static void ChangedOverrides(SceneSettings settings) {
            EditorUtility.SetDirty(settings); DeferredSave.Request(settings);
            SessionState.SetBool("RiseOn.Scene.Overrides", true); RepaintUtility.Request();
        }
        internal void SelectProfile(BuildProfile profile) {
            CaptureProfile();
            BuildProfile.SetActiveBuildProfile(profile);
            CaptureProfile();
            RepaintUtility.Request();
        }
        internal bool CanInsertScene(UnityEngine.Object asset) {
            return asset is SceneAsset && !SceneBuild.Effective.Any(scene => scene.path == AssetDatabase.GetAssetPath(asset));
        }
        internal bool InsertSceneAssets(int index, IEnumerable<UnityEngine.Object> assets) {
            var scenes = SceneBuild.Effective;
            var seen = new HashSet<string>(scenes.Select(scene => scene.path), StringComparer.Ordinal);
            var paths = assets.OfType<SceneAsset>().Select(AssetDatabase.GetAssetPath).Where(path => !string.IsNullOrEmpty(path) && seen.Add(path)).ToArray();
            if (paths.Length == 0) return false;
            index = Mathf.Clamp(index, 0, scenes.Length);
            SetScenes(scenes.Take(index).Concat(paths.Select(path => new EditorBuildSettingsScene(path, true))).Concat(scenes.Skip(index)).ToArray());
            SessionState.SetBool("RiseOn.Scene.BuildScenes", true);
            RepaintUtility.Request();
            return true;
        }
        internal void HandleBuildSceneBarDrop(Rect bar, EventType type) {
            var current = Event.current;
            var wasLit = buildBarLit;
            if (!GUI.enabled || type is EventType.DragExited || SectionRows.HasDragEnded(type)) buildBarLit = false;
            else if (type is EventType.DragUpdated or EventType.DragPerform) {
                var assets = current.type is EventType.Used || !bar.Contains(current.mousePosition) ? Array.Empty<UnityEngine.Object>() : DragAndDrop.objectReferences.Where(CanInsertScene).ToArray();
                buildBarLit = assets.Length > 0;
                if (buildBarLit) {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (type is EventType.DragPerform) {
                        DragAndDrop.AcceptDrag();
                        buildBarLit = false;
                        InsertSceneAssets(SceneBuild.Effective.Length, assets);
                    }
                    current.Use();
                }
            }
            if (buildBarLit) Section.DrawDropLight(GUILayoutUtility.GetLastRect());
            if (buildBarLit != wasLit) RepaintUtility.Request();
        }
        internal static EditorBuildSettingsScene[] FirstScene(EditorBuildSettingsScene[] scenes, int index) {
            return new[] { new EditorBuildSettingsScene(scenes[index].path, true) }.Concat(scenes.Where((scene, at) => at != index)).ToArray();
        }
        internal static (Rect Enabled, Rect Asset, Rect First) BuildSceneRowRects(Rect line, GUIStyle buttonStyle) {
            const float gap = 2, toggleWidth = 18;
            // Include the active font/skin's own padding and round up before allocating the hit rect.
            var buttonWidth = Mathf.Ceil(buttonStyle.CalcSize(new GUIContent("First")).x) + 4;
            var first = new Rect(line.xMax - buttonWidth, line.y, buttonWidth, line.height);
            var enabled = new Rect(line.x, line.y, toggleWidth, line.height);
            var asset = Rect.MinMaxRect(enabled.xMax + gap, line.y, Mathf.Max(enabled.xMax + gap, first.xMin - gap), line.yMax);
            return (enabled, asset, first);
        }
        internal void SetOverride(bool value) {
            CaptureProfile();
            var profile = BuildProfile.GetActiveBuildProfile();
            Undo.RecordObject(profile, "Override scene list"); profile.overrideGlobalScenes = value;
            EditorUtility.SetDirty(profile); DeferredSave.Request(profile);
        }
        internal void SetScenes(EditorBuildSettingsScene[] scenes) {
            CaptureProfile();
            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile != null && profile.overrideGlobalScenes) { Undo.RecordObject(profile, "Edit build scenes"); profile.scenes = scenes; EditorUtility.SetDirty(profile); DeferredSave.Request(profile); }
            else {
                var settings = UnityEngine.Resources.FindObjectsOfTypeAll<EditorBuildSettings>().FirstOrDefault();
                if (settings == null) throw new InvalidOperationException("Unity's global build settings object is unavailable for Undo.");
                Undo.RegisterCompleteObjectUndo(settings, "Edit global build scenes");
                EditorBuildSettings.globalScenes = scenes;
            }
        }
        internal static void SaveSettings(ScriptableObject settings, string name) {
            if (AssetDatabase.Contains(settings)) return;
            const string directory = "Assets/RiseOn/Scene/Resources";
            var path = directory + "/" + name + ".asset";
            if (System.IO.File.Exists(path)) throw new InvalidOperationException("A different asset already exists at " + path);
            System.IO.Directory.CreateDirectory(directory); AssetDatabase.Refresh();
            settings.hideFlags = HideFlags.None; AssetDatabase.CreateAsset(settings, path); AssetDatabase.SaveAssetIfDirty(settings);
        }
        private static void OpenProfiles() { EditorApplication.ExecuteMenuItem("File/Build Profiles"); }
    }
}