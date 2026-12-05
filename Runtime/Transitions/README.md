# Transition authoring

[Về tổng quan](../../README.md)

Artist chọn [sáu preset](Assets/Presets). Fade đổi alpha; Slide dùng Transitions Offset; Wipe/Iris/Dissolve dùng chung shader gradient-mask. Crossfade chụp một lần vào một RT RGBA8 rồi hòa vào target. Capture gồm world + Unity HUD/overlays ngoài host Scene, loại indicator/effect Scene; native ad/OS nằm ngoài Unity. RT chỉ cấp khi chọn Crossfade, dọn cả lỗi/hủy; Full HD payload khoảng 7.9 MiB chưa driver/scene. Cần đo capture spike/GPU/peak trên thiết bị.

Shader ghi Coverage 0/1 explicit, direction/inversion, iris aspect-correct tới góc xa nhất, feather theo pixel, stencil/clip uGUI và blend SrcAlpha/OneMinusSrcAlpha. Mask linear/clamp, không Read/Write/mipmap; noise bake 256². Mask nhị phân không thay gradient. Fade không threshold mask.

## Không code

1. Dev duplicate prefab vào Assets, sửa color, direction, mask, duration và art con. Iris không texture dùng radial aspect-correct; custom mask chọn texture mode. Không sửa package asset.
2. Graph: duplicate AuthoredCover, sửa TransitionSceneEffect.shown bằng Transitions. Lưu rest/shown kín, Apply(0) ẩn, Apply(1) kín. Link thuộc effect persistent; clock linear, easing ở modifier. Cover là opaque full-viewport background; logo/art nằm trên nền, không dùng logo có lỗ làm cover.
3. Trang Scene preview Exit→hold tùy ý→Enter, scrub/Restore/aspect. Binding effects và Crossfade preview trong scene thật ở Play mode. Dispose khôi phục graph rest, không ghi prefab.
4. Gán default/target/directed pair hoặc SceneOptions.Transition. Pure unload dùng source override. UnloadThenLoad chỉ khi effect không cần source; Crossfade có snapshot nên hỗ trợ.

## Có code

Tác giả kế thừa SceneTransition; xem [CustomFade](../../Samples~/CustomEffects/CustomFade.cs). ExitAsync/EnterAsync xong theo visual thật. Cover cung cấp IsCovered và ghi endpoint trước return. Continuous Exit giữ source/proxy ở trạng thái chờ hợp lệ; Enter nhận typed TargetBinding sau frame/layout rồi bàn giao. Không SceneManager hoặc nhả input. CheckAlive và throw khi disable/kill; waiter hoàn tất không tự là endpoint.

Một instance xuyên exit/hold/enter. SceneVisualBinding tùy chọn, tìm từ roots của exact scene; mỗi scene instance một binding. Source lấy trước Exit, target sau activation + next-frame/end-of-frame. Game author target chưa lộ, shared backdrop/camera ngoài content bị thay. [Continuous sample](../../Samples~/CustomEffects/README.md) quy đổi Canvas/camera và giữ một proxy sprite.

Dev chọn **Effect View Prefab** và **Status View Prefab** tại Project Settings > RiseOn > Scene; các slot này là view người chơi thấy trong build thật. Cả effect và indicator là view thụ động uGUI. Dev đặt Cover order theo layout game; 15000 và dải 10000–19999 là mặc định/khuyến nghị, giới hạn kỹ thuật Canvas là -32768–32767. Scene giữ Sorting Layer mặc định.

Status mặc định dùng surface/text sáng hoặc tối theo Android uiMode, iOS appearance, Windows app theme và Editor skin, cập nhật trong lúc chờ kể cả khi progress đứng yên. Dev dùng Player ngoài Android/iOS/Windows phải gán Status View Prefab riêng; status mặc định kiểm appearance trước khi tạo GameObject và ném ArgumentOutOfRangeException khi platform chưa hỗ trợ, không giả định theme sáng. Artist tự định màu prefab status; pack chỉ áp theme lên status mặc định. Fade nghệ thuật và failure safety cover không theo theme. Scene không tạo EventSystem; pointer blocker dựa GraphicRaycaster/EventSystem và input module hợp lệ của game, không chặn raw gameplay input. Dev gate gameplay theo lifecycle Scene khi cần.

Indicator là slot riêng, effect có thể override prefab. Root prefab cần RectTransform, CanvasGroup và SceneIndicator; thêm SceneIndicator tự thêm hai component cần thiết. Host quản delay 350 ms, fade 100 ms, không minimum display/hold. Text theo safe area, art phủ viewport. App pause dừng LitMotion scalar dispatcher, resume bỏ khoảng nền, không đổi timeScale; custom clock theo context.IsPaused.