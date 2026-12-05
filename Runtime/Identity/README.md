# Identity

[Về tổng quan](../../README.md)

Dev serialize SceneId, struct GUID 32 ký tự của `.unity`; không build index hoặc scene name. `Scenes.Gameplay` là static readonly, không dùng làm case hằng; dùng == hoặc when. Giữ .meta khi move/rename.

Generated class global Scenes và GUID→full path nằm cùng file/fingerprint, assembly riêng. Member chỉ có enabled scenes. Đổi profile có thể đổi API. Dev bấm Apply để sinh code; invalid/duplicate input báo lỗi và chặn Apply/build. Dev rename theo GUID qua Preview renames → Refactor callers and apply catalog ở trang Scene; Revert phục hồi caller/catalog/mapping, không đổi asset/build list. Mapping nằm tại ProjectSettings/RiseOnSceneNames.json, cần commit cùng generated code. Build validator kiểm cả effective list và actual BuildPlayerOptions.scenes; custom list khác bị chặn.

SceneHandle chứa exact Unity Scene instance và SceneId. Value chuyển native handle thành int để log/compare; không lưu vào save. Reload cùng SceneId tạo handle khác. Không dùng lookup GUID/name thay unload handle.