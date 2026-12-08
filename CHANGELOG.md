# Lịch sử thay đổi

Theo [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Người dùng đọc trước khi nâng package.

## [Unreleased]

## [3.0.0] - 2026-12-08


### Thay đổi

- Dev cấu hình lịch boot theo profile của Bootstrapper 4.0.0; pack khai mặc định qua `CreateDefaults()` và giữ cấu hình nghiệp vụ riêng.
- Consumer nhận lỗi rõ khi chờ trước kích hoạt hoặc khi profile tắt step; dependency RiseOn khớp các version đã kiểm trong sandbox local.

## [2.0.1] - 2026-12-07

### Thay đổi

- Dev tích hợp cài `com.riseon.utils` tối thiểu 5.1.3 để rename trong settings (Preview/Refactor/Undo qua CodeRename) chạy tiến trình phân tích bằng GC workstation, không vượt giới hạn 60 giây ở lần chạy đầu.

- Dev cài Bootstrapper tối thiểu 3.1.0; Scene Activate tự phụ thuộc mọi step đang bật và không Background trước khi bàn giao Home, gồm Consent mặc định. Dev đặt dữ liệu cần trước gameplay thành blocking trên Bootstrapper; validator báo vòng phụ thuộc nếu blocking step chờ ngược Activate. Loading prefab giữ định dạng import hợp lệ.

## [2.0.0] - 2026-12-06

### Changed

- Dev dùng `RiseOn.Scene.SceneSdk` và cặp Scene Boot Load/Activate duy nhất; dev không cần tắt common steps của Bootstrapper. Contract BootStep không đổi.
- Dev tạo Scene settings và Scene Boot settings bằng một nút tại `Assets/RiseOn/Scene/Resources`; preset project tạo tại `Assets/RiseOn/Scene/Presets`, catalog sinh tại `Assets/RiseOn/Scene/Generated`.
- Dev xóa build scene bằng IconButton/SdfIconType.X chung, tooltip Remove build scene; xác nhận vẫn nêu ảnh hưởng tới caller.
- Dev đọc đúng phạm vi nút Apply scene catalog, Refactor callers and apply catalog, Revert last catalog and callers; Revert hỏi xác nhận và giữ tên asset/build list. Dev rời trang còn sửa build list/preview chọn Apply catalog and callers hoặc Discard build list edits; Discard giữ nguyên scene assets và file đã Apply.
- Dev Discard build list để khôi phục global list qua `globalScenes` và từng profile đã sửa cùng Override mode, kể cả sau khi chuyển profile. Đổi profile đơn thuần không tính là chỉnh sửa; Discard không đổi active profile và không ghi catalog.
- Dev cài Utils 5.1.1 và Bootstrapper 3.0.0 tối thiểu; Bootstrapper 3.0.0 được cài từ registry. Dev build desktop/WebGL qua validator cấu hình, không có chặn theo target.

### Nâng cấp

- Dev chuyển generated folder cũ `Assets/Generated/RiseOn/Scene` sang `Assets/RiseOn/Scene/Generated`, giữ `.meta`, trước khi Apply scene catalog để tránh hai assembly/generated type trùng nhau.
- Dev chuyển `RiseOnSceneSettings.asset` và `RiseOnSceneBootSettings.asset` từ Resources cũ sang `Assets/RiseOn/Scene/Resources`, giữ `.meta`. Tool không tự chuyển file cũ.
- Dev nâng Bootstrapper lên 3.0.0; thay predecessor dùng facade cũ của Bootstrapper bằng `RiseOn.Scene.SceneSdk.Boot.Load` / `.Activate` và cấu hình loading/đích trong owner Scene.

## [1.1.1] - 2026-12-05

### Changed

- Dev bảo trì Editor dùng field lowerCamelCase trong preview catalog và các chỗ truy cập tương ứng; giữ nguyên workflow Apply, refactor và Revert.
- Dev cài Bootstrapper 2.0.0 đã phát hành từ registry cùng đợt; giữ nguyên hai bước Boot của Scene.

## [1.1.0] - 2026-12-05

### Changed

- Dev Apply catalog theo thao tác explicit; rename giữ GUID có Preview renames / Refactor and Apply bằng Utils CodeRename / Revert cho caller, generated code và mapping. Apply chặn xóa/tắt scene còn caller và preview lỗi thời.
- Dev dùng status mặc định trên platform chưa hỗ trợ nhận lỗi appearance rõ trước khi tạo view; dùng Status View Prefab riêng cho các platform đó.

- Dev cấu hình Effect View Prefab và Status View Prefab tại Project Settings > RiseOn > Scene cho view thụ động xuất hiện trong build thật; preset/custom effect và indicator giữ uGUI.
- Người chơi thấy status mặc định có surface/text light/dark theo Android uiMode, iOS appearance, Windows app theme hoặc Editor skin; status cập nhật cả khi progress không đổi. Fade nghệ thuật và failure safety cover giữ màu của effect/màu đen bảo vệ.
- Dev sửa Cover order ngoài dải khuyến nghị 10000–19999; mặc định vẫn 15000. Validator chỉ chặn số vượt phạm vi Canvas -32768–32767.

### Upgrade

- Dev cập nhật Utils tối thiểu 5.0.0 để dùng CodeRename.Preview/Apply. Dev bấm Apply sau khi sửa build list/profile, commit mapping `ProjectSettings/RiseOnSceneNames.json` cùng generated code; project có catalog cũ được nhận mapping từ GUID/member hiện có trước khi áp dụng rename. SceneBuild.Generate giữ chữ ký, nay chặn rename cần preview thay vì tự phá caller.
- Dev giữ nguyên prefab, SceneIndicator.Render và cấu hình đã serialize; không đổi API runtime. Artist muốn giữ art status riêng gán Status View Prefab; pack không áp theme lên prefab đó.

## [1.0.0] - 2026-12-04

### Added

- SceneId GUID, exact handles và generated Scenes theo effective Build Profile.
- Load, Reload, LoadAdditive, Unload, Busy, snapshot và app hooks.
- Cover/Continuous; sáu preset; shader gradient-mask; delayed indicator.
- BootLoadingExit, Transitions graph authoring, prefab presets và custom effect samples.
- Hai Bootstrapper steps thật, Scene settings owner, Project Settings và validator.
- EditMode/native PlayMode tests; Odin gates và template tooling.
- Analyzer RSC001 cảnh báo native scene switching trong assembly dùng Scene, hỗ trợ pragma disable.

### Changed

- Pin Transitions 1.0.0; kiểm adapter graph/slide với artifact phát hành.

### Fixed

- Lỗi lúc nhận operation giữ đúng phase, kết quả đã settle và toàn bộ lỗi observer cho caller.
- Wipe nhận texture mask tùy biến khi artist gán vào prefab.
- Preview mask giải phóng material đúng vòng đời EditMode.
- Multicast Prepare await từng subscriber theo thứ tự, giữ fraction/lifetime riêng; notification gọi đủ subscriber và gom lỗi.
- Indicator tự yêu cầu RectTransform/CanvasGroup; validator chặn prefab thiếu component cần thiết.
- Continuous replacement giữ input/blocker qua frame barrier sau SourceUnloaded, gồm Reload và Boot.
- BootLoadingExit kiểm LoadingSceneBinding/CanvasGroup trong loading scene đã lưu; diagnostic mở đúng scene.
- Token riêng của Boot Activate được liên kết với token Load tới commit/settle.
- Current chỉ nhận initial scene một lần; request từ chối Current/additive mất ngoài SDK trước hooks/native work, giữ nguyên ownership.
- Thu hẹp ba getter preset về internal; Source thụt dưới Directed pair và helper Settings nằm trong OnGUI.