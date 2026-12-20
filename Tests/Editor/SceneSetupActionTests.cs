using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RiseOn.Core.Editor;

namespace RiseOn.Scene.Editor.Tests {
    public sealed class SceneSetupActionTests {
        sealed class Backend : ISceneSetupBackend {
            internal string revision = "before";
            internal bool playing;
            internal int writes;
            internal Exception failure;
            internal List<FileChange> changes = new() { new FileChange("Assets/RiseOn/Scene/Generated/Scenes.g.cs", "old", "new", "update") };
            public string Revision => revision;
            public bool Playing => playing;
            public List<FileChange> Preview(string id) => changes.ConvertAll(change => new FileChange(change.path, change.beforeHash, change.afterHash, change.operation));
            public bool Apply(string id) { writes++; if (failure != null) throw failure; return true; }
        }
        [Test] public void PreviewListsRealOutputsWithoutMutationAndApplyDelegatesOnce() {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            var plan = action.Preview("{}");
            Assert.AreEqual(0, backend.writes); Assert.AreEqual("Assets/RiseOn/Scene/Generated/Scenes.g.cs", plan.changes[0].path);
            Assert.IsTrue(plan.requiresRecompile); Assert.IsTrue(action.Descriptor.headless);
            var result = action.Apply(plan, "before");
            Assert.AreEqual("applied", result.status); Assert.IsTrue(result.changed); Assert.IsTrue(result.requiresRecompile); Assert.AreEqual(1, backend.writes);
        }
        [Test] public void EmptyOutputIsANoOpWithoutCallingWriter() {
            var backend = new Backend { changes = new List<FileChange>() }; var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            var plan = action.Preview("{}"); var result = action.Apply(plan, plan.revision);
            Assert.AreEqual("noOp", result.status); Assert.IsFalse(result.changed); Assert.IsFalse(result.requiresRecompile);
            Assert.IsFalse(plan.requiresRecompile); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void NewProjectRevisionRejectsEvenMatchingExpectedPlanRevision() {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            var plan = action.Preview("{}"); backend.revision = "edited";
            Assert.AreEqual("stalePlan", action.Apply(plan, plan.revision).status); Assert.AreEqual(0, backend.writes);
        }
        [TestCase(null)][TestCase("")][TestCase("different")]
        public void MissingOrWrongExpectedRevisionCannotWrite(string expected) {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            Assert.AreEqual("stalePlan", action.Apply(action.Preview("{}"), expected).status); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void DisplayedOutputCannotBeForgedEvenWithCurrentRevision() {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            var plan = action.Preview("{}"); plan.changes[0].path = "Assets/Unrelated.asset";
            Assert.AreEqual("stalePlan", action.Apply(plan, plan.revision).status); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void LocalCheckpointEditsAreDetectedOutsideTheProjectRevision() {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            var plan = action.Preview("{}"); backend.changes[0].beforeHash = "other";
            Assert.AreEqual("stalePlan", action.Apply(plan, plan.revision).status); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void PreviewActionStaysReadOnlyWhenApplied() {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.PreviewCatalog, backend);
            var result = action.Apply(action.Preview("{}"), "before");
            Assert.AreEqual("previewed", result.status); Assert.IsFalse(result.changed); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void PlayModeCannotApplyAndAnotherActionCannotReuseThePlan() {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            var plan = action.Preview("{}"); backend.playing = true;
            Assert.AreEqual("unsupportedMode", action.Apply(plan, "before").status);
            backend.playing = false; plan.actionId = SceneSetupAction.Settings;
            Assert.AreEqual("invalidInput", action.Apply(plan, "before").status); Assert.AreEqual(0, backend.writes);
        }
        [TestCase("{\"force\":true}")][TestCase("[]")][TestCase("null")]
        public void UnknownFieldsAndNonObjectsAreRejectedBeforeWriting(string json) {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            Assert.Throws<ArgumentException>(() => action.Preview(json)); Assert.AreEqual(0, backend.writes);
        }
        [Test] public void OfficialSafetyRefusalIsNeedsInputAndIoFailureIsSanitized() {
            var backend = new Backend { failure = new InvalidOperationException("Fix a referenced scene before applying.") };
            var action = new SceneSetupAction(SceneSetupAction.ApplyCatalog, backend);
            Assert.AreEqual("needsInput", action.Apply(action.Preview("{}"), "before").status);
            backend.failure = new IOException("private absolute path");
            var result = action.Apply(action.Preview("{}"), "before");
            Assert.AreEqual("writeFailed", result.status); Assert.IsFalse(result.message.Contains("private"));
        }
        [Test] public void SettingsCreationIsTypedHeadlessAndDoesNotRequireCompilation() {
            var backend = new Backend(); var action = new SceneSetupAction(SceneSetupAction.Settings, backend);
            var batch = new List<ICoreAction>(); var typed = ProviderRegistry.Register<EmptyActionInput>(action, batch);
            Assert.IsInstanceOf<ITypedCoreAction>(typed); Assert.IsTrue(typed.Descriptor.headless);
            Assert.IsTrue(typed.Descriptor.requiresRequestId); Assert.IsFalse(typed.Descriptor.requiresRecompile);
        }
    }
}