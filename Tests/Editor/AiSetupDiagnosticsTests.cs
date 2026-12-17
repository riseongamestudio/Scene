using System;
using System.Linq;
using NUnit.Framework;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Scene.Editor.Tests {
    public sealed class AiSetupDiagnosticsTests {
        private static SettingsIssue Issue(BuildTarget target = BuildTarget.NoTarget) =>
            new SettingsIssue(target, true, "private-profile private-key exception path")
                .WithIdentity("sample.invalid", "configuration", "Review setup.");
        [Test] public void EmptyValidationDoesNotInventDiagnostics() {
            var provider = new SceneIssueProvider(() => Array.Empty<SettingsIssue>(), () => BuildTarget.Android);
            Assert.AreEqual("scene", provider.Id);
            Assert.IsEmpty(provider.Collect(new IssueCollectContext(BuildTarget.NoTarget)));
        }
        [TestCase(true)][TestCase(false)] public void EveryQueryValidatesFreshIncludingRepeatedEmptySuccess(bool empty) {
            int calls = 0;
            var provider = new SceneIssueProvider(() => { calls++; return empty ? Array.Empty<SettingsIssue>() : new[] { Issue() }; }, () => BuildTarget.Android);
            for (int i = 0; i < 4; i++) provider.Collect(new IssueCollectContext(BuildTarget.Android)).ToArray();
            Assert.AreEqual(4, calls);
        }
        [Test] public void ProjectionAggregatesDuplicatesAndOmitsPrivateDataAndActions() {
            bool called = false;
            var issue = new SettingsIssue(BuildTarget.NoTarget, true, "private-profile private-key exception path", "Fix", () => called = true)
                .WithIdentity("sample.invalid", "configuration", "Review setup.");
            var provider = new SceneIssueProvider(() => new[] { issue, issue }, () => BuildTarget.Android);
            var descriptor = provider.Collect(new IssueCollectContext(BuildTarget.NoTarget)).Single();
            Assert.AreEqual("scene/sample.invalid/configuration/all", descriptor.id);
            Assert.AreEqual("Review setup.", descriptor.message);
            Assert.AreEqual("configuration", descriptor.subject);
            Assert.AreEqual("all", descriptor.target); Assert.IsTrue(descriptor.blocking);
            Assert.AreEqual(IssueSeverity.Error, descriptor.severity); Assert.AreEqual("build", descriptor.scope);
            Assert.IsNull(descriptor.edit); Assert.IsEmpty(descriptor.fixes); Assert.IsFalse(called);
            Assert.AreEqual("private-profile private-key exception path", issue.Message); Assert.IsNotNull(issue.Fix);
        }
        [Test] public void AllTargetsKeepsActualTargetWithoutBleedingToAnotherTarget() {
            var provider = new SceneIssueProvider(() => new[] { Issue(BuildTarget.Android) }, () => BuildTarget.Android);
            Assert.AreEqual("Android", provider.Collect(new IssueCollectContext(BuildTarget.NoTarget)).Single().target);
            Assert.Throws<InvalidOperationException>(() => provider.Collect(new IssueCollectContext(BuildTarget.iOS)).ToArray());
            Assert.AreEqual(1, provider.Collect(new IssueCollectContext(BuildTarget.Android)).Count());
        }
        [Test] public void CallerCannotPoisonLaterDescriptors() {
            var provider = new SceneIssueProvider(() => new[] { Issue() }, () => BuildTarget.Android);
            var first = provider.Collect(new IssueCollectContext(BuildTarget.NoTarget)).Single();
            first.message = "poison"; first.edit = new IssueEditLocator("private", "private");
            var second = provider.Collect(new IssueCollectContext(BuildTarget.NoTarget)).Single();
            Assert.AreEqual("Review setup.", second.message); Assert.IsEmpty(second.fixes); Assert.IsNull(second.edit);
        }
        [Test] public void ScanFailureIsSanitizedWithoutFakeIssueAndCanRetry() {
            int calls = 0;
            var provider = new SceneIssueProvider(() => { if (calls++ == 0) throw new Exception("private-key profile-data exception path"); return Array.Empty<SettingsIssue>(); }, () => BuildTarget.Android);
            var error = Assert.Throws<InvalidOperationException>(() => provider.Collect(new IssueCollectContext(BuildTarget.NoTarget)).ToArray());
            Assert.AreEqual("Scene setup diagnostics are unavailable.", error.Message); Assert.IsNull(error.InnerException);
            Assert.IsEmpty(provider.Collect(new IssueCollectContext(BuildTarget.NoTarget))); Assert.AreEqual(2, calls);
        }
        [Test] public void ValidCatalogDoesNotInventIssue() {
            int calls = 0; Assert.IsEmpty(SceneIssueProvider.ValidateCatalog(() => calls++, BuildTarget.Android)); Assert.AreEqual(1, calls);
        }
        [Test] public void OriginalCatalogFailuresAreSafeAndKeepActiveTarget() {
            foreach (var failure in new Exception[] { new InvalidOperationException("private scene identifier"), new UnityEditor.Build.BuildFailedException("private profile path") }) {
                var issue = SceneIssueProvider.ValidateCatalog(() => throw failure, BuildTarget.Android).Single();
                var descriptor = SettingsIssueProjection.Describe("scene", issue);
                Assert.AreEqual(failure is UnityEditor.Build.BuildFailedException ? "scene.catalog.stale" : "scene.catalog.invalid", descriptor.ruleId);
                Assert.AreEqual("Android", descriptor.target); Assert.AreEqual("effective-scenes", descriptor.subject);
                Assert.IsFalse(descriptor.message.Contains("private")); Assert.IsNull(descriptor.edit); Assert.IsEmpty(descriptor.fixes);
            }
        }
        [Test] public void UnexpectedFailureIsNotMisreportedAsValidation() {
            Assert.Throws<System.IO.IOException>(() => SceneIssueProvider.ValidateCatalog(() => throw new System.IO.IOException("private"), BuildTarget.Android));
        }

        [Test] public void SameSizeSameTimestampChangesAreReadOnEveryRequest() {
            var path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Scene-fresh-input.txt");
            var time = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            System.IO.File.WriteAllText(path, "good"); System.IO.File.SetLastWriteTimeUtc(path, time);
            try {
                var provider = new SceneIssueProvider(() => System.IO.File.ReadAllText(path) == "good" ? Array.Empty<SettingsIssue>() : new[] { Issue() }, () => BuildTarget.Android);
                Assert.IsEmpty(provider.Collect(new IssueCollectContext(BuildTarget.Android)));
                var length = new System.IO.FileInfo(path).Length;
                System.IO.File.WriteAllText(path, "bad!"); System.IO.File.SetLastWriteTimeUtc(path, time);
                Assert.AreEqual(length, new System.IO.FileInfo(path).Length);
                Assert.AreEqual(time, System.IO.File.GetLastWriteTimeUtc(path));
                Assert.AreEqual(1, provider.Collect(new IssueCollectContext(BuildTarget.Android)).Count());
                Assert.AreEqual("bad!", System.IO.File.ReadAllText(path));
                Assert.AreEqual(time, System.IO.File.GetLastWriteTimeUtc(path));
                System.IO.File.WriteAllText(path, "good"); System.IO.File.SetLastWriteTimeUtc(path, time);
                Assert.IsEmpty(provider.Collect(new IssueCollectContext(BuildTarget.Android)));
            } finally { System.IO.File.Delete(path); }
        }
        private sealed class CallbackOwner { internal void Fix() { throw new Exception("Must never run"); } }
        private static WeakReference callbackOwner;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static SettingsIssue[] CallbackScan() {
            var owner = new CallbackOwner(); callbackOwner = new WeakReference(owner);
            return new[] { new SettingsIssue(BuildTarget.NoTarget, true, "private", "Fix", owner.Fix).WithIdentity("sample.invalid", "configuration", "Review setup.") };
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void CollectCallback(SceneIssueProvider provider) { provider.Collect(new IssueCollectContext(BuildTarget.Android)).ToArray(); }
        [Test] public void CallbackOwnerIsNotRetainedAfterCollection() {
            var provider = new SceneIssueProvider(CallbackScan, () => BuildTarget.Android);
            CollectCallback(provider);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Assert.IsFalse(callbackOwner.IsAlive);
            GC.KeepAlive(provider);
        }

        [Test] public void UnsupportedTargetNeverScansOrReusesEarlierSuccess() {
            int calls = 0; var active = BuildTarget.Android;
            var provider = new SceneIssueProvider(() => { calls++; return Array.Empty<SettingsIssue>(); }, () => active);
            Assert.IsEmpty(provider.Collect(new IssueCollectContext(BuildTarget.Android)));
            Assert.Throws<InvalidOperationException>(() => provider.Collect(new IssueCollectContext(BuildTarget.iOS)).ToArray());
            Assert.AreEqual(1, calls);
            active = BuildTarget.iOS;
            Assert.IsEmpty(provider.Collect(new IssueCollectContext(BuildTarget.iOS)));
            Assert.AreEqual(2, calls);
            Assert.Throws<InvalidOperationException>(() => provider.Collect(new IssueCollectContext(BuildTarget.Android)).ToArray());
            Assert.IsEmpty(provider.Collect(new IssueCollectContext(BuildTarget.NoTarget)));
            Assert.AreEqual(3, calls);
        }
        [Test] public void RealCatalogValidatorDetectsSameSizeSameTimestampEditsWithoutWriting() {
            var entries = new[] { new SceneBuild.Entry("00000000000000000000000000000001", "Assets/Home.unity", "Home") };
            var path = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "catalog-regression.cs.txt");
            var content = SceneBuild.Render(entries).Replace("\n", "\r\n");
            System.IO.File.WriteAllText(path, content);
            var time = System.IO.File.GetLastWriteTimeUtc(path); var bytes = System.IO.File.ReadAllBytes(path);
            try {
                SceneBuild.ValidateCatalog(entries, path);
                CollectionAssert.AreEqual(bytes, System.IO.File.ReadAllBytes(path));
                Assert.AreEqual(time, System.IO.File.GetLastWriteTimeUtc(path));
                System.IO.File.WriteAllText(path, content.Replace("Home", "Hame")); System.IO.File.SetLastWriteTimeUtc(path, time);
                Assert.AreEqual(bytes.Length, new System.IO.FileInfo(path).Length);
                var changed = System.IO.File.ReadAllBytes(path);
                Assert.Throws<UnityEditor.Build.BuildFailedException>(() => SceneBuild.ValidateCatalog(entries, path));
                CollectionAssert.AreEqual(changed, System.IO.File.ReadAllBytes(path));
                Assert.AreEqual(time, System.IO.File.GetLastWriteTimeUtc(path));
                System.IO.File.WriteAllBytes(path, bytes); System.IO.File.SetLastWriteTimeUtc(path, time);
                SceneBuild.ValidateCatalog(entries, path);
            } finally { System.IO.File.Delete(path); }
            Assert.Throws<UnityEditor.Build.BuildFailedException>(() => SceneBuild.ValidateCatalog(entries, path));
        }
        [TestCase("sortingOrder")][TestCase("settings")][TestCase("overrides")][TestCase("load")]
        [TestCase("destination")][TestCase("loading")][TestCase("loadingBinding")][TestCase("transition")]
        [TestCase("enterSeconds")][TestCase("seconds")][TestCase("featherPixels")][TestCase("exitSeconds")][TestCase("maskShader")][TestCase("mask")][TestCase("texture")][TestCase("color")][TestCase("cover")][TestCase("indicator")]
        public void RealSceneValidationFieldsProjectSafely(string field) {
            var source = new SceneValidator.Issue("private asset path and object name", null, field);
            var descriptor = SettingsIssueProjection.Describe("scene", SceneIssueProvider.DescribeValidation(source, BuildTarget.Android));
            Assert.AreEqual("Android", descriptor.target); Assert.AreEqual(field, descriptor.subject);
            Assert.IsTrue(descriptor.blocking); Assert.IsFalse(descriptor.message.Contains("private"));
            Assert.IsNull(descriptor.edit); Assert.IsEmpty(descriptor.fixes);
        }

        [Test, Category("UnityRequired")]
        public void FreshRealSceneValidationHonorsDisabledBootAndPreservesSerializedState() {
            var settings = SceneSettings.Current; var boot = SceneBootSettings.Current;
            var order = settings.sortingOrder;
            try {
                settings.sortingOrder = 32768;
                var before = UnityEditor.EditorJsonUtility.ToJson(settings);
                var bootBefore = UnityEditor.EditorJsonUtility.ToJson(boot);
                var dirty = UnityEditor.EditorUtility.IsDirty(settings);
                var bootDirty = UnityEditor.EditorUtility.IsDirty(boot);
                for (int i = 0; i < 2; i++) {
                    var issues = SceneValidator.Issues(bootEnabled: false, fresh: true).ToArray();
                    Assert.IsTrue(issues.Any(issue => issue.Field == "sortingOrder"));
                    Assert.IsFalse(issues.Any(issue => issue.Field == "load" || issue.Field == "destination" || issue.Field == "loadingBinding"));
                    Assert.AreEqual(before, UnityEditor.EditorJsonUtility.ToJson(settings));
                    Assert.AreEqual(bootBefore, UnityEditor.EditorJsonUtility.ToJson(boot));
                    Assert.AreEqual(dirty, UnityEditor.EditorUtility.IsDirty(settings));
                    Assert.AreEqual(bootDirty, UnityEditor.EditorUtility.IsDirty(boot));
                }
            } finally { settings.sortingOrder = order; }
        }
    }
}