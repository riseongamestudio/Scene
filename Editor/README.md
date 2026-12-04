# Settings and build validation

[Về tổng quan](../README.md)

Dev cấu hình Project Settings > RiseOn > Scene. Mở trang chỉ đọc; Create lưu asset project trong Resources. Sửa có Undo/DeferredSave. Scene list chính là global EditorBuildSettings hoặc active BuildProfile.scenes khi explicit override; Utils order dropdown có drag/toggle; First đưa scene lên đầu enabled.

Generator theo list, asset rename/move/delete, Undo và active profile; bytes không đổi thì không ghi. Duplicate normalized names là compile error có asset paths; rename bỏ API cũ, không sửa callsite. Drawer ChoiceFieldUtils/ChoiceSearchWindow: missing đỏ, chỉ nhận thả enabled SceneAsset.

Tác giả custom build dùng cùng effective list, gọi SceneBuild.Generate trước compile rồi để Unity compile xong. SceneBuild.Validate(finalScenePaths) kiểm output; BuildPlayerProcessor kiểm BuildPlayerOptions.scenes. Không sinh API khác muộn ở prebuild rồi chạy assembly cũ.

Validator read-only kiểm catalog, Scene order, overrides, duration, prefab, mask import/memory policy. Không quét Canvas/layer pack khác. Boot fields chỉ vẽ qua IBootStepEditor ở Bootstrapper; Scene có nút tới đó.

Preview dùng preview scene riêng, Dispose khôi phục rest. Batchmode có thể không tạo SettingsWindow: thiếu ảnh thì pixel/theme/DPI/narrow layout phải ghi chưa kiểm.
