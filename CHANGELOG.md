# Lịch sử thay đổi

Theo [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Người dùng đọc trước khi nâng package.

## [Unreleased]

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
