using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using RiseOn.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace RiseOn.Scene.Editor {
    internal static class SceneCatalogEditing {
        internal const string MappingPath = "ProjectSettings/RiseOnSceneNames.json";
        private const string CheckpointPath = "Library/RiseOn/Scene/Revert.json";
        [Serializable] internal sealed class Name { public string guid; public string name; }
        [Serializable] private sealed class Mapping { public Name[] names; }
        [Serializable] private sealed class FileState { public string path; public string before; public string after; }
        [Serializable] private sealed class Checkpoint { public FileState[] files; }
        internal sealed class Preview {
            internal SceneBuild.Entry[] entries;
            internal string mapping;
            internal string code;
            internal CodeRename.Plan callers;
            internal string[] removed;
            internal (string From, string To)[] renames;
        }
        internal static SceneBuild.Entry[] Current() { return SceneBuild.Entries(SceneBuild.Effective.Where(scene => scene.enabled).Select(scene => scene.path)); }
        internal static Name[] Applied() {
            if (File.Exists(MappingPath)) return JsonUtility.FromJson<Mapping>(File.ReadAllText(MappingPath)).names;
            // Adopt the existing generated API when upgrading a project, before any asset rename is applied.
            if (!File.Exists(SceneBuild.CodePath)) return Array.Empty<Name>();
            return Regex.Matches(File.ReadAllText(SceneBuild.CodePath), @"public static readonly SceneId (?<name>@?\w+) = new SceneId\(""(?<guid>[a-f0-9]{32})""\);")
                .Cast<Match>().Select(match => new Name { guid = match.Groups["guid"].Value, name = match.Groups["name"].Value }).ToArray();
        }
        internal static (string From, string To)[] Renames(SceneBuild.Entry[] entries) {
            var applied = Applied().ToDictionary(item => item.guid, item => item.name);
            return entries.Where(entry => applied.TryGetValue(entry.Guid, out var name) && name != entry.Name)
                .Select(entry => (applied[entry.Guid].TrimStart('@'), entry.Name.TrimStart('@'))).ToArray();
        }
        internal static Preview PreviewRenames() {
            var entries = Current();
            var renames = Renames(entries);
            var removed = Applied().Where(item => !entries.Any(entry => entry.Guid == item.guid)).Select(item => item.name.TrimStart('@')).ToArray();
            var type = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(assembly => assembly.GetName().Name is "RiseOn.Scene.Generated")?.GetType("Scenes");
            if ((renames.Length > 0 || removed.Length > 0) && type == null) throw new InvalidOperationException("Compile the last applied Scenes API before previewing renames or removals.");
            var callers = type == null ? null : CodeRename.Preview(type, renames);
            var usages = type == null ? Array.Empty<string>() : CodeRename.Preview(type, removed.Select(name => (name, "__Removed_" + name)).ToArray()).Paths.Where(path => Path.GetFullPath(path) != Path.GetFullPath(SceneBuild.CodePath)).ToArray();
            return new Preview { entries = entries, mapping = Bytes(MappingPath), code = Bytes(SceneBuild.CodePath), callers = callers, removed = usages, renames = renames };
        }
        private static string RenderMapping(SceneBuild.Entry[] entries) => JsonUtility.ToJson(new Mapping { names = entries.Select(entry => new Name { guid = entry.Guid, name = entry.Name }).ToArray() }, true);
        // The CLI previews the exact bytes consumed by Generate, including its local rollback receipt.
        internal static List<FileChange> PreviewGeneration() {
            var preview = PreviewRenames();
            if (preview.renames.Length > 0) throw new InvalidOperationException("Scene members were renamed. Preview and refactor callers explicitly before generating the catalog.");
            if (preview.removed.Length > 0) throw new InvalidOperationException("Remove scene usages before applying:\n" + string.Join("\n", preview.removed));
            var outputs = new[] {
                (Path: SceneBuild.CodePath, Bytes: SceneBuild.Encode(SceneBuild.Render(preview.entries))),
                (Path: SceneBuild.AssemblyPath, Bytes: SceneBuild.Encode(SceneBuild.AssemblySource)),
                (Path: MappingPath, Bytes: Encoding.UTF8.GetBytes(RenderMapping(preview.entries)))
            };
            var files = outputs.Select(file => new FileState { path = Path.GetFullPath(file.Path), before = Bytes(file.Path), after = Convert.ToBase64String(file.Bytes) }).ToArray();
            var changes = outputs.Where((file, index) => files[index].before != files[index].after)
                .Select(file => SceneSetupBackend.Change(file.Path, File.Exists(file.Path) ? File.ReadAllBytes(file.Path) : null, file.Bytes)).ToList();
            if (changes.Count > 0) changes.Add(SceneSetupBackend.Change(CheckpointPath, File.Exists(CheckpointPath) ? File.ReadAllBytes(CheckpointPath) : null,
                Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Checkpoint { files = files }))));
            return changes;
        }
        internal static bool Apply(Preview preview = null) {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Apply the catalog outside Play mode.");
            var entries = Current();
            var renames = Renames(entries);
            if (preview == null) {
                if (renames.Length > 0) throw new InvalidOperationException("Scene members were renamed. Use Preview renames, then Refactor and Apply.");
                preview = PreviewRenames();
            }
            if (SceneBuild.Fingerprint(entries) != SceneBuild.Fingerprint(preview.entries) || Bytes(MappingPath) != preview.mapping || Bytes(SceneBuild.CodePath) != preview.code)
                throw new InvalidOperationException("Scene preview is stale. Preview again before applying.");
            if (preview.removed.Length > 0) throw new InvalidOperationException("Remove these scene usages before applying:\n" + string.Join("\n", preview.removed));
            var files = new[] { SceneBuild.CodePath, SceneBuild.AssemblyPath, MappingPath }
                .Concat(preview.callers?.Paths ?? Array.Empty<string>()).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).Select(path => new FileState { path = path, before = Bytes(path) }).ToArray();
            var checkpoint = new Checkpoint { files = files };
            AssetDatabase.StartAssetEditing();
            try {
                if (preview.callers != null) CodeRename.Apply(preview.callers);
                System.IO.Directory.CreateDirectory(SceneBuild.Directory);
                SceneBuild.Write(SceneBuild.CodePath, SceneBuild.Render(entries));
                SceneBuild.Write(SceneBuild.AssemblyPath, SceneBuild.AssemblySource);
                File.WriteAllText(MappingPath, RenderMapping(entries));
                foreach (var file in files) file.after = Bytes(file.path);
                if (files.All(file => file.before == file.after)) return false;
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(CheckpointPath));
                File.WriteAllText(CheckpointPath, JsonUtility.ToJson(checkpoint));
            } catch {
                foreach (var file in files) Restore(file.path, file.before);
                throw;
            } finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
            return true;
        }
        internal static string RevertProblem() {
            if (!File.Exists(CheckpointPath)) return "This machine has no Scene apply checkpoint.";
            var checkpoint = JsonUtility.FromJson<Checkpoint>(File.ReadAllText(CheckpointPath));
            var changed = checkpoint.files.Where(file => Bytes(file.path) != file.after).Select(file => file.path).ToArray();
            return changed.Length is 0 ? null : "Files changed since Apply; Revert would overwrite edits:\n" + string.Join("\n", changed);
        }
        internal static void Revert() {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Revert the catalog outside Play mode.");
            var problem = RevertProblem();
            if (problem != null) throw new InvalidOperationException(problem);
            var checkpoint = JsonUtility.FromJson<Checkpoint>(File.ReadAllText(CheckpointPath));
            AssetDatabase.StartAssetEditing();
            try {
                foreach (var file in checkpoint.files) Restore(file.path, file.before);
                File.Delete(CheckpointPath);
            } finally { AssetDatabase.StopAssetEditing(); AssetDatabase.Refresh(); }
        }
        private static string Bytes(string path) { return File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : null; }
        private static void Restore(string path, string bytes) { if (bytes == null) File.Delete(path); else File.WriteAllBytes(path, Convert.FromBase64String(bytes)); }
    }
}