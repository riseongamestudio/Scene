# Custom effects

[Back to overview](../../README.md)

Developers import the sample in Package Manager, create a CustomFade or SharedSpriteTransition prefab, and assign it in Scene settings. CustomFade needs a CanvasGroup around an opaque full-viewport Image and its cover field. It uses one unscaled clock, cancellation token, and context.IsPaused; IsCovered checks alpha exactly 1.

For a quick trial, save/close any unnamed scene, then click **RiseOn > Scene > Create Continuous Demo** in a test project. Add SceneDemoSource/SceneDemoTarget to the Scene page's build list, open Source, enter Play, and click Next scene. This explicit tool creates two scenes and a prefab in Assets/SceneDemo without changing the build list or open scene. The backdrop/camera live for the app; a proxy moves the logo. The manager stages content/hides the logo in Awake when loaded as the destination and keeps one backdrop across repeated transitions.

Continuous needs SharedSpriteBinding in source/target, a logo Image with the same sprite, and a content CanvasGroup. Source has alpha 1/logo enabled; author target with alpha 0/logo disabled before activation. The game owns the shared backdrop/camera in an independent additive scene. No string/tag matching is used.

CoverAsync creates a proxy in the host, calculates bounds through CanvasScaler/camera, hides the source logo as the proxy acquires the visual, and fades source content. RevealAsync reads target bounds after layout, tweens the same proxy, fades target content in place, enables the target logo at handoff, then cleans up. The source remains until RevealAsync finishes. There is no Covered event: UI/game choreography is separate. The sample supports axis-aligned uGUI sprites with the same art/color; rotation/world objects/morphing/lighting belong to the game.
