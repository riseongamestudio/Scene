# Lịch sử thay đổi

Theo [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Người dùng đọc trước khi nâng package.

## [Unreleased]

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