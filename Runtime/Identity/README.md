# Identity

[Về tổng quan](../../README.md)

Dev serialize SceneId, struct GUID 32 ký tự của `.unity`; không build index hoặc scene name. `Scenes.Gameplay` là static readonly, không dùng làm case hằng; dùng == hoặc when. Giữ .meta khi move/rename.

Generated class global Scenes và GUID→full path nằm cùng file/fingerprint, assembly riêng. Member chỉ có enabled scenes. Đổi profile có thể đổi API. Invalid/duplicate input tạo compile error thay vì giữ API cũ. Build validator kiểm cả effective list và actual BuildPlayerOptions.scenes; custom list khác bị chặn.

SceneHandle chứa exact Unity Scene instance và SceneId. Value chuyển native handle thành int để log/compare; không lưu vào save. Reload cùng SceneId tạo handle khác. Không dùng lookup GUID/name thay unload handle.
