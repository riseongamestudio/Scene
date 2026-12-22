# Transition authoring

[Back to overview](../../README.md)

Artists choose from [six presets](Assets/Presets). Fade changes alpha; Slide uses Transition Offset; Wipe/Iris/Dissolve share a gradient-mask shader. Crossfade captures once into one RGBA8 RT and blends into the target. Capture includes world + Unity HUD/overlays outside the Scene host, excluding Scene indicator/effect; native ads/OS surfaces are outside Unity. Crossfade explicitly requires a graphics device and fails before scene work with `-nographics`. Only Crossfade allocates the RT, cleaned up on success/error/cancellation; Full HD payload is about 7.9 MiB excluding driver/scene memory. Measure capture spikes/GPU/peak memory on devices.

The shader writes explicit Coverage 0/1 endpoints, direction/inversion, aspect-correct iris to the farthest corner, pixel feathering, uGUI stencil/clip, and SrcAlpha/OneMinusSrcAlpha blending. Masks are linear/clamp without Read/Write/mipmaps; baked noise is 256². A binary mask does not replace a gradient. Fade does not threshold masks.

## Without code

1. Duplicate a prefab into Assets and edit color, direction, mask, durations, and child art. Iris without a texture uses aspect-correct radial coverage; choose texture mode for a custom mask. Do not edit package assets.
2. For graphs, duplicate AuthoredCover and edit TransitionSceneEffect.shown through Transition. Save an opaque rest/shown pose; Apply(0) hides and Apply(1) covers. Link belongs to the persistent effect; the clock is linear and modifiers own easing. Cover needs an opaque full-viewport background with logo/art above it; a logo with holes cannot serve as the cover.
3. The Scene page previews Cover→arbitrary hold→Reveal with scrub/Restore/aspect. Preview binding effects and Crossfade in a real scene in Play mode. Dispose restores graph rest without writing the prefab.
4. Assign default/target/directed pair or SceneOptions.Transition. Pure unload uses source overrides. UnloadThenLoad requires an effect independent of the source; Crossfade supports it through its snapshot.

## With code

Authors derive from SceneTransition; see [CustomFade](../../Samples~/CustomEffects/CustomFade.cs). CoverAsync/RevealAsync finish at actual visual endpoints. Cover supplies IsCovered and applies the endpoint before returning. Continuous CoverAsync keeps source/proxy in a valid waiting state; RevealAsync receives typed TargetBinding after frame/layout and hands over. Do not call SceneManager or release input. Use CheckAlive and throw on disable/kill; waiter completion alone is not a visual endpoint.

One instance spans cover/hold/reveal. SceneVisualBinding is optional and found from the exact scene's roots; keep one binding per scene instance. Source is read before CoverAsync, target after activation + the production frame barrier (next-frame/end-of-frame in rendered sessions, two next-frame waits in batch mode). The game authors targets initially hidden and keeps shared backdrop/camera outside replaced content. The [Continuous sample](../../Samples~/CustomEffects/README.md) converts Canvas/camera coordinates and retains one sprite proxy.

Developers choose **Effect View Custom** and **Status View Custom** in Project Settings > RiseOn > Scene; these slots are player-visible views in real builds. Both effect and indicator are passive uGUI views. Set Cover order for the game layout; 15000 and 10000–19999 are the default/recommended range, while Canvas technically allows -32768–32767. Scene keeps the default Sorting Layer.

The default indicator is a rounded progress bar with a spinner and a percentage inside the bar. It uses the native preparation fraction when there is no visible resource step. When resource preparation spans a frame, each stage owns half the range. The percentage never decreases and measures preparation, not elapsed time. The spinner follows unscaled time and stops when the app is paused. Assign a custom status prefab to replace the entire bar. Custom status colors and bound labels remain under the prefab's control.

Scene creates no EventSystem; the pointer blocker relies on the game's valid GraphicRaycaster/EventSystem/input module and does not block raw gameplay input. Gate gameplay through the Scene lifecycle as needed.

The indicator has its own slot, optionally overridden by the effect prefab. Its root requires RectTransform, CanvasGroup, and SceneIndicator; adding SceneIndicator adds the other two required components. The host manages a 350 ms delay and 100 ms fade with no minimum display/hold. The bar respects the safe area; art covers the viewport. App pause stops the LitMotion scalar dispatcher; resume discards background time without changing timeScale. Custom clocks follow context.IsPaused.
