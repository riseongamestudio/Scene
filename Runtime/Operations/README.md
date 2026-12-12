# Operations

[Back to overview](../../README.md)

Developers can await Task<SceneResult> multiple times. Load replaces Current through additive loading, SetActiveScene, and exact source unload. AlreadyCurrent leaves it unchanged; Reload creates a new instance. LoadAdditive retains independent scenes across Load/Reload without changing active/Current; duplicates return AlreadyLoaded with the same handle. Independent additives cannot become Current, and multiple instances of the same asset are not exposed. Unload accepts only an exact independent handle.

Ownership is acquired synchronously; Busy emits neither Started nor Ended and does not change the first operation's snapshot. There is no queue/join/retarget. Calling from the wrong thread is a programming error.

Snapshots are immutable by Version, with separate resource fraction and native prepare /0.9; activation/rendering are stages. Results preserve the failure phase, original/aggregate exception, actual handles, and ReadyForInput. Ended follows native/visual settling with IsTransitioning=false.

Request tokens cancel cooperatively. Before commit: drain native work with the gate open, unload the target, and restore the source before returning Canceled. Target Awake can run during draining. After commit (source unload or Continuous handoff): settle with an internal token and report the actual target and CancellationTooLate. Callers that only want to stop waiting use a separate waiter token.

Failures that cannot reveal safely retain the cover/blocker and return ReadyForInput=false; new requests return NotReady. The app acquires an error lock in Ended before releasing its transition lease. Scene does not show popups or retry the engine.

UnloadThenLoad requires a source-independent Cover. An empty carrier avoids unloading the last ordinary scene and is then removed; independent additives remain. The package does not call GC.Collect/UnloadUnusedAssets.
