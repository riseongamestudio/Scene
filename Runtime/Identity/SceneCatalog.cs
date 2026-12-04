using System;
using System.Collections.Generic;
using System.ComponentModel;
using UnityEngine;

namespace RiseOn.Scene {
    /// <summary>Generated project code supplies the effective build list before the first scene request.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static class SceneCatalog {
        private static readonly Dictionary<SceneId, string> paths = new();
        internal static string fingerprint;
        public static void Install(string hash, SceneId[] ids, string[] scenePaths) {
            if (ids.Length != scenePaths.Length) throw new ArgumentException("Invalid generated scene catalog.");
            paths.Clear();
            for (var i = 0; i < ids.Length; i++) paths.Add(ids[i], scenePaths[i]);
            fingerprint = hash;
        }
        internal static string Path(SceneId id) {
            return paths.TryGetValue(id, out var path) ? path : throw new InvalidOperationException("Scene GUID is missing from the enabled build list: " + id);
        }
        internal static SceneId Identify(string path) {
            foreach (var pair in paths) if (pair.Value == path) return pair.Key;
            return default;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { paths.Clear(); fingerprint = null; }
    }
}