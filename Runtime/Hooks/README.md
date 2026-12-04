# App hooks

[Về tổng quan](../../README.md)

Tác giả pack/app reset state/subscription ở SubsystemRegistration, gọi SceneSdk.Register(new SceneHooks { ... }) ở AfterAssembliesLoaded, giữ IDisposable theo app. Mỗi subscriber trong delegate multicast (kể cả dùng `+=`) được giữ theo thứ tự khi Register; sửa SceneHooks sau Register không đổi đăng ký. Registry freeze trước request đầu. Không đăng ký từ scene Awake/OnEnable/sceneLoaded; không init SDK khác trong callback đăng ký.

| Hook | Owner thực hiện |
|---|---|
| TransitionStarted | Khóa input + Back bằng lease riêng; IsTransitioning đã true |
| PrepareDestination | Await asset đích theo SceneId; chưa có objects target; báo fraction hữu hạn 0–1; dọn phần dở khi throw/cancel |
| Covered | Đồng bộ đóng instant nội dung nguồn, chỉ khi Cover đã kín |
| SourceUnloaded | Nhả acquisition exact source instance sau native unload hoàn tất, gồm Unload explicit |
| TransitionEnded | Nhả target acquisition chưa được nhận; chuyển khóa lỗi nếu !ReadyForInput; nhả đúng transition lease |

Prepare tuần tự theo đăng ký và thứ tự subscriber trong từng multicast delegate; fraction trung bình, việc chưa xong=0. Hoàn tất asset work trước native activation gate để tránh tự khóa queue. Không await Scene request khác trong hook. Reporter chỉ sống trong delegate.

Notifications gọi đủ subscriber, gom exception. Started/Covered lỗi chặn destructive work; SourceUnloaded lỗi vẫn ghi hậu điều kiện nguồn đã mất và tiếp tục settle. Ended gọi đủ owner để dọn. Async void không phải gate.

Reload source/target trùng GUID: acquisition theo operation ID/exact handle, không release theo GUID mù. Continuous không Covered; game/effect author panel nguồn rời bằng binding/API trước handoff.
