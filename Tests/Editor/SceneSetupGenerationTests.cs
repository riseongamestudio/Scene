using System.IO;
using System.Linq;
using NUnit.Framework;

namespace RiseOn.Scene.Editor.Tests {
    [UnityEngine.TestTools.PrebuildSetup(typeof(SceneTestSetup))]
    public sealed class SceneSetupGenerationTests {
        [Test, Category("UnityRequired")]
        public void PreviewUsesOfficialOutputBytesAndSecondApplyIsNoOp() {
            SceneBuild.Generate();
            var original = File.ReadAllBytes(SceneBuild.AssemblyPath);
            try {
                File.WriteAllText(SceneBuild.AssemblyPath, "stale");
                var before = File.ReadAllBytes(SceneBuild.AssemblyPath);
                var preview = SceneCatalogEditing.PreviewGeneration();
                CollectionAssert.AreEqual(before, File.ReadAllBytes(SceneBuild.AssemblyPath));
                Assert.AreEqual(2, preview.Count, "Only the changed assembly and its rollback checkpoint are written.");
                Assert.IsTrue(preview.Any(file => file.path == "Library/RiseOn/Scene/Revert.json"));
                Assert.IsTrue(SceneBuild.Generate());
                foreach (var change in preview) {
                    var actual = SceneSetupBackend.Change(change.path, null, File.ReadAllBytes(change.path));
                    Assert.AreEqual(change.afterHash, actual.afterHash, change.path);
                }
                Assert.IsEmpty(SceneCatalogEditing.PreviewGeneration());
                Assert.IsFalse(SceneBuild.Generate());
            } finally { File.WriteAllBytes(SceneBuild.AssemblyPath, original); }
        }
    }
}