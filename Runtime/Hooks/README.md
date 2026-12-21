# App hooks

[Back to overview](../../README.md)

Package/app authors reset state/subscriptions at SubsystemRegistration, call SceneSdk.Register(new SceneHooks { ... }) at AfterAssembliesLoaded, and retain IDisposable for the app lifetime. Every multicast delegate subscriber (including `+=`) is captured in order at Register; later SceneHooks edits do not change registration. The registry freezes before the first request. Do not register from scene Awake/OnEnable/sceneLoaded or initialize other SDKs in the registration callback.

| Hook | Owner action |
|---|---|
| TransitionStarted | Acquire a dedicated input + Back lease; IsTransitioning is already true |
| PrepareDestination | Await destination assets by SceneId before target objects exist; report a finite 0–1 fraction; clean up partial work on throw/cancel |
| Covered | Synchronously close source content instantly, only after Cover is fully opaque |
| SourceUnloaded | Release acquisition of the exact source instance after native unload completes, including explicit Unload |
| TransitionEnded | Release unaccepted target acquisition; transfer to an error lock if !ReadyForInput; release the exact transition lease |

With a Cover effect, Covered runs after an opaque frame has been presented and before PrepareDestination. Continuous effects prepare without a Covered event.

Prepare runs sequentially in registration order and subscriber order within each multicast delegate; fractions are averaged, with unfinished work at 0. Finish asset work before the native activation gate to avoid blocking the queue on itself. Do not await another Scene request inside a hook. Reporters live only for their delegate invocation.

Notification invoke every subscriber and aggregate exceptions. Started/Covered failures prevent destructive work; SourceUnloaded failures still record that the source is gone and continue settling. Ended invokes all owners for cleanup. Async void is not a gate.

Reload uses the same source/target GUID: acquire by operation ID/exact handle, never release blindly by GUID. Continuous emits no Covered; the game/effect author removes source panels through bindings/APIs before handoff.
