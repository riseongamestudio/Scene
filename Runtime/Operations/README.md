# Operations

[Về tổng quan](../../README.md)

Dev await Task<SceneResult> nhiều lần được. Load thay Current bằng additive load, SetActiveScene và exact unload nguồn. AlreadyCurrent giữ nguyên; Reload tạo mới. LoadAdditive giữ scene độc lập qua Load/Reload, không đổi active/Current; duplicate trả AlreadyLoaded cùng handle. Không nhận additive độc lập làm Current, không expose nhiều instance cùng asset. Unload chỉ nhận exact independent handle.

Quyền nhận đồng bộ; Busy không Started/Ended, không đổi snapshot của operation đầu. Không queue/join/retarget. Thread sai là lỗi lập trình.

Snapshot bất biến theo Version, resource fraction riêng native prepare /0.9; activation/render là stage. Result giữ phase lỗi, exception gốc/aggregate, actual handles, ReadyForInput. Ended sau native/visual settle và IsTransitioning=false.

Token request hủy hợp tác. Trước commit: drain native với gate mở, unload target, khôi phục source rồi mới Canceled. Awake target có thể chạy khi drain. Sau commit (unload nguồn hoặc Continuous handoff): settle bằng token nội bộ, phản ánh actual target và CancellationTooLate. Caller chỉ ngừng await dùng waiter token riêng.

Lỗi không thể reveal an toàn giữ cover/blocker, ReadyForInput=false; request mới NotReady. App giữ khóa lỗi trong Ended trước khi nhả transition lease. Scene không popup/retry engine.

UnloadThenLoad chỉ cho source-independent Cover. Carrier rỗng tránh unload ordinary scene cuối rồi được dọn; independent additives không bị dọn. Không tự GC.Collect/UnloadUnusedAssets.
