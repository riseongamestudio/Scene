# Verification

[Về tổng quan](../README.md)

Người kiểm dùng template sandbox trên bản chép và SDK Odin có license, xem CONTRIBUTING. Testables gồm com.riseon.scene và com.riseon.bootstrapper. SceneTestSetup tạo fixture scenes và gọi BootTestSetup để production boot không chạy lẫn test; không thêm runtime fake vào production.

EditMode kiểm GUID serialization, generated identifier/rename/move/duplicate/disabled/stale, override priority, gates và real Boot types. Regression kiểm indicator prefab thường/legacy, loading binding thiếu/rỗng/trùng/hợp lệ và validator giữ nguyên bytes/scene đang mở/dirty state. PlayMode dùng native load/activation/unload để kiểm Busy, Prepare/fractions, exact handles, Reload/persistent, Cover/Continuous, cancel/fault/observer cleanup, Bootstrapper harness và BootLoadingExit thật. Regression kiểm từng multicast Prepare/fraction/reporter, đủ bốn notification khi subscriber throw, barrier sau unload của Continuous Load/Reload/Boot và token riêng của Activate trước commit.

Logic test inject next-frame barrier vì Editor batchmode không đại diện Player rendering. Production dùng next-frame + Awaitable.EndOfFrameAsync. Pass không chứng minh no-flash, GPU shader, ad dismissal, Back interception hay performance. Người phát hành cần Player URP 2D/3D IL2CPP/A30s tiết kiệm pin: aspect/orientation, cold/warm, pause/resume, thermal steady state, CPU/GPU p95/p99/worst, allocations và peak/retained memory.


Người kiểm thay dependency bằng archive phát hành Transitions 1.0.0 và closure phù hợp, xác minh dist SHA-1/SHA-512 theo registry. EditMode kiểm prefab AuthoredCover giữ graph serialize/fade và Slide offset → shown rest tại Apply(1). PlayMode kiểm mất Current/additive ngoài SDK, kể cả request nhắm scene khác: từ chối đồng bộ trước Started/native work, giữ Current/Snapshot/exact handle; cancellation trước acquisition vẫn ưu tiên. Analyzer tests và quy trình build DLL ở [Generator](../Generator~/README.md).

Người kiểm UI chạy SceneUiEditorTests cho giới hạn sortingOrder, theme status không đổi nội dung và custom status giữ màu; SceneUiTests kiểm host giữ EventSystem của game, blocker qua GraphicRaycaster, safety cover đen, capture ẩn indicator và Release dọn host. Test raycast không chứng minh input module thiếu có thể nhận pointer/navigation; game phải cấu hình module đúng backend.


Người kiểm chạy SceneCatalogTests: rename thường/keyword giữ GUID, Preview không ghi, CodeRename xử lý member/static import/alias/nameof nhưng giữ literal và homonym, caller cùng generated source compile trước/sau/refactor/revert bằng Roslyn đi kèm Unity trên Windows. Revert giữ bytes mapping/caller và chặn ghi đè edit; preview catalog lỗi thời chặn ghi. SceneUiEditorTests kiểm platform chưa hỗ trợ (macOS/Linux/WebGL/enum lạ) ném lỗi thay theme sáng.