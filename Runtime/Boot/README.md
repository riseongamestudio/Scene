# Bootstrapper integration

[Về tổng quan](../../README.md)

Dev mở Bootstrapper, bấm Create Scene Boot settings để tạo `Assets/RiseOn/Scene/Resources/RiseOnSceneBootSettings.asset`, bật cả Scene: prepare Home và Scene: present Home. Dev dùng duy nhất `RiseOn.Scene.SceneSdk` và cặp step này; Bootstrapper chỉ điều phối, không giữ pipeline/settings scene riêng. Gán loading, initial destination (thường Home), BootLoadingExit prefab; loading đứng đầu effective build list. Loading scene có đúng một SceneVisualBinding, là LoadingSceneBinding trỏ CanvasGroup chứa art trong chính scene đó, nền khớp Home. Validator kiểm scene asset đã lưu và cho nút mở scene khi thiếu binding hoặc reference. Không thêm cover đen loading→Home.

Load giữ Started/input, await Prepare, Exit tới waiting visual, load additive tới 0.9 giữ activation. App owner giữ context/handle/host. Dev đặt các SDK cần trước gameplay thành Enabled và không Background trên Bootstrapper. Activate dùng contract RequiresBlockingSteps để tự tạo dependency thật tới Load và mọi step đang bật, không chạy nền; danh sách After có thể để trống. Dev xem các dòng Required trên Activate; nếu một blocking step phụ thuộc ngược Activate, validator báo Dependency cycle và dev phải bỏ predecessor ngược hoặc đặt công việc sau gameplay thành Background. Scene không tham chiếu nội bộ SDK.

Activate requires Load và các blocking step: mở gate, activation + frame/layout, Enter outro 200 ms, nhận Home, unload exact loading, SourceUnloaded, frame cuối/cleanup/Ended.

Ads.Launch có thể ở giữa; Ads/Boot đợi closed thật. Unity assets cho bước chen giữa cần load trước gate. Scene không chọn pacing/eligibility hoặc coi focus là ad dismissal. Bước route có kiểu trước Load gọi SceneSdk.Boot.SetInitialDestination(Scenes.Tutorial) đúng một lần; không đổi target prepared. Không await BootSdk.Completed trong step.

Play thẳng gameplay: cả hai Skipped(NotStartedFromLoadingScene), Current nhận active, không reload Home. Retry Load chỉ khi owner cũ settle; không retry giả sau irreversible handoff. Cancel giữa hai bước drain native và Ended sau cleanup.

Core assembly RiseOn.Scene.Core không tham chiếu Boot. Assembly tích hợp RiseOn.Scene chứa facade SceneSdk + nested Boot, tham chiếu Core và RiseOn.Bootstrapper. C# không cho nested partial type trải hai assembly; facade tại integration giữ đúng SceneSdk.Boot và tránh circular references. Consumer tham chiếu cả RiseOn.Scene và RiseOn.Scene.Core.
Dev cấu hình lịch của cả Load/Activate trong từng profile Bootstrapper; SceneBootSettings chỉ giữ Loading, Home và Loading exit. Validator profile bắt cặp cùng bật và blocking. Không cần Loading đứng đầu build list: Auto chọn theo scene đầu thực tế; gameplay trực tiếp giữ nguyên scene và hai bước trả Skipped(NotStartedFromLoadingScene, postcondition: true).
