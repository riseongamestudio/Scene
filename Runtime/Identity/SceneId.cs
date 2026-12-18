using System;
using UnityEngine;
using NativeScene = UnityEngine.SceneManagement.Scene;

namespace RiseOn.Scene {
    [Serializable]
    public struct SceneId : IEquatable<SceneId> {
        [SerializeField] private string guid;
        public string Guid => guid ?? "";
        public bool IsEmpty => string.IsNullOrEmpty(guid);
        public SceneId(string guid) {
            if (!System.Guid.TryParseExact(guid, "N", out var value)) throw new ArgumentException("A scene GUID must have 32 hexadecimal characters.", nameof(guid));
            this.guid = value.ToString("N");
        }
        public bool Equals(SceneId other) { return StringComparer.Ordinal.Equals(Guid, other.Guid); }
        public override bool Equals(object obj) { return obj is SceneId other && Equals(other); }
        public override int GetHashCode() { return StringComparer.Ordinal.GetHashCode(Guid); }
        public override string ToString() { return Guid; }
        public static bool operator ==(SceneId left, SceneId right) { return left.Equals(right); }
        public static bool operator !=(SceneId left, SceneId right) { return !left.Equals(right); }
    }

    public readonly struct SceneHandle : IEquatable<SceneHandle> {
        public NativeScene Scene { get; }
        public SceneId Id { get; }
        public ulong Value {
            get {
#if UNITY_6000_7_OR_NEWER
                return Scene.handle.GetRawData();
#else
                return (ulong)Scene.handle;
#endif
            }
        }
        public bool IsLoaded => Scene.IsValid() && Scene.isLoaded;
        internal SceneHandle(NativeScene scene, SceneId id) { Scene = scene; Id = id; }
        public bool Equals(SceneHandle other) { return Value == other.Value; }
        public override bool Equals(object obj) { return obj is SceneHandle other && Equals(other); }
        public override int GetHashCode() { return Value.GetHashCode(); }
        public static bool operator ==(SceneHandle left, SceneHandle right) { return left.Equals(right); }
        public static bool operator !=(SceneHandle left, SceneHandle right) { return !left.Equals(right); }
    }
}