# Custom effects

[Về tổng quan](../../README.md)

Dev import sample trong Package Manager; tạo prefab CustomFade hoặc SharedSpriteTransition rồi gán ở Scene settings. CustomFade cần CanvasGroup bao opaque full-viewport Image và field cover. Một unscaled clock, token và context.IsPaused; IsCovered kiểm alpha đúng 1.

Để thử ngay, dev lưu/đóng scene chưa có tên rồi bấm **RiseOn > Scene > Create Continuous Demo** trong project thử, thêm SceneDemoSource/SceneDemoTarget vào build list trang Scene, mở Source rồi Play và bấm Next scene. Tool explicit tạo hai scene và prefab trong Assets/SceneDemo, không đổi build list hoặc scene đang mở. Backdrop/camera sống theo app; logo di chuyển qua proxy. Manager stage content/ẩn logo ngay Awake khi scene được load làm đích và giữ một backdrop khi chuyển qua lại.

Continuous cần SharedSpriteBinding ở source/target, Image logo cùng sprite và CanvasGroup content. Source alpha 1/logo enabled; target author alpha 0/logo disabled trước activation. Shared backdrop/camera nằm trong additive độc lập do game giữ. Không match string/tag.

Exit tạo proxy trong host, lấy bounds qua CanvasScaler/camera, giấu source logo khi proxy nhận visual, fade source content. Enter lấy target bounds sau layout, tween cùng proxy, fade target content tại chỗ, bật target logo lúc bàn giao rồi dọn. Source còn tới hết Enter. Không Covered: UI/game cần choreography riêng. Sample chỉ axis-aligned uGUI sprite cùng art/color; rotation/world object/morph/lighting thuộc game.
