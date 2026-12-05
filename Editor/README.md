# Settings and build validation

[Về tổng quan](../README.md)

Dev cấu hình Project Settings > RiseOn > Scene. Mở trang chỉ đọc; Create lưu asset project trong Resources. Sửa có Undo/DeferredSave. Scene list chính là global EditorBuildSettings hoặc active BuildProfile.scenes khi explicit override; Utils order dropdown có drag/toggle; First đưa scene lên đầu enabled.

Dev bấm **Apply scene catalog** để ghi catalog từ effective list; asset/list/profile/Undo không tự ghi generated code. Đầu vào trùng/không hợp lệ báo lỗi trước khi ghi. Dev giữ `ProjectSettings/RiseOnSceneNames.json` trong version control cùng generated code: mapping GUID → tên đã áp dụng được giữ qua domain reload. Project nâng cấp chưa có mapping đọc tên từ catalog hiện có, rồi lưu mapping khi Apply.

Dev đổi tên scene giữ `.meta`, bấm **Preview renames** để xem tên cũ/mới và mọi file caller; **Refactor callers and apply catalog** dùng Utils CodeRename theo symbol và sinh catalog trong cùng giao dịch. Apply đơn lẻ chặn rename. Chuỗi/comment và symbol trùng tên không bị đổi. Xóa/tắt scene còn caller sẽ liệt kê file và chặn Apply. Preview lỗi thời chặn ghi. **Revert last catalog and callers** phục hồi bytes caller/generated/mapping trước lần Apply gần nhất; checkpoint nằm trong Library của máy này, không ghi đè file đã sửa sau Apply. Revert không đổi asset/build list; dev Undo các thao tác đó riêng trước khi build. Catalog stale bị validator chặn; giữ API đã áp dụng cho đến thao tác explicit. Drawer ChoiceFieldUtils/ChoiceSearchWindow: missing đỏ, chỉ nhận thả enabled SceneAsset.

Tác giả custom build dùng cùng effective list, gọi SceneBuild.Generate trước compile rồi để Unity compile xong. SceneBuild.Validate(finalScenePaths) kiểm output; BuildPlayerProcessor kiểm BuildPlayerOptions.scenes. Không sinh API khác muộn ở prebuild rồi chạy assembly cũ.

Validator read-only kiểm catalog, Scene order, overrides, duration, prefab, mask import/memory policy. Không quét Canvas/layer pack khác. Boot fields chỉ vẽ qua IBootStepEditor ở Bootstrapper; Scene có nút tới đó.

Preview dùng preview scene riêng, Dispose khôi phục rest. Batchmode có thể không tạo SettingsWindow: thiếu ảnh thì pixel/theme/DPI/narrow layout phải ghi chưa kiểm.