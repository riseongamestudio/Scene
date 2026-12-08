# RiseOn Scene

Gọi Unity scene bằng SceneId, giữ đúng instance và phối hợp chuyển cảnh qua hai lịch Cover / Continuous. Dev cấu hình build list, hiệu ứng và overrides tại **Project Settings > RiseOn > Scene**.

Package `com.riseon.scene`, namespace `RiseOn.Scene`. Một Current và các additive độc lập; game giữ route, save, camera, audio và input gateway.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Version | Cách có | Dùng cho |
|---|---|---|---|
| Unity | 6000.3 | Cài Unity Hub | Build Profile, additive scene API và frame barrier |
| Odin Inspector | SDK có license | Cài tay từ Asset Store | Mọi assembly RiseOn yêu cầu Odin; thiếu chỉ báo Requirements |
| `com.riseon.utils` | 6.0.0 | Tự cài theo `package.json`, registry RiseOn | Settings controls, Undo, deferred save và CodeRename |
| `com.riseon.transitions` | 1.1.0 | Tự cài theo `package.json`, registry RiseOn | Graph authoring, rest, mixer và Slide Offset |
| `com.riseon.bootstrapper` | 4.0.0 | Tự cài theo `package.json`, registry RiseOn | Assembly facade và hai bước Boot |
| `com.annulusgames.lit-motion` | 2.0.2 | Tự cài theo `package.json`, OpenUPM | Scalar clock unscaled, dừng khi app nền |
| `com.unity.ugui` | 2.0.0 | Tự cài theo `package.json`, Unity Registry | Canvas, Graphic và indicator |
| `com.unity.modules.screencapture` | 1.0.0 | Module Unity, theo `package.json` | Một GPU snapshot khi chọn Crossfade |
| `com.unity.modules.androidjni` | 1.0.0 | Module Unity, theo `package.json` | Đọc theme Android |
| `com.unity.modules.imgui` | 1.0.0 | Module Unity, theo `package.json` | Project Settings |

“Tự cài” là Package Manager lấy version dependency từ registry của project, kể cả khi cài bằng Git URL. Dev cài Bootstrapper tối thiểu 4.0.0 từ registry RiseOn; dev phát triển đồng thời dependency có thể chủ động dùng file: trong manifest project thử.

## Cài đặt

Dev thêm registry và dependency vào `Packages/manifest.json`:

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.annulusgames", "com.cysharp"] }
  ],
  "dependencies": { "com.riseon.scene": "3.0.0" }
}
```
<!-- /riseon:self-install -->

Dev cài bằng registry theo cấu hình trên. Git URL: `https://github.com/riseongamestudio/Scene.git`; local: `"com.riseon.scene": "file:D:/Unity/Projects/Scene"`. Git vẫn lấy dependency theo version từ registry; phụ thuộc RiseOn gián tiếp gồm Serializables và Utils.LitMotion. Người phát hành đọc [CONTRIBUTING](https://github.com/riseongamestudio/Scene/blob/v2.0.0/CONTRIBUTING.md).

## Tổng quan

`Scenes` sinh trong `Assets/RiseOn/Scene/Generated` từ scene enabled của effective Build Profile. GUID giữ identity khi move/rename giữ `.meta`. Dev bấm **Apply scene catalog** để sinh catalog; đổi tên scene dùng **Preview renames → Refactor callers and apply catalog** để sửa đúng symbol trong caller và sinh API cùng lượt. Pack giữ tên đã áp dụng theo GUID tại `ProjectSettings/RiseOnSceneNames.json`; không tự sinh khi asset/list/profile đổi. **Revert last catalog and callers** phục hồi caller, catalog và mapping của lần Apply gần nhất trên máy này; tên asset/build list giữ nguyên, dev hoàn tác chúng riêng khi cần. Revert từ chối nếu file đã bị sửa sau Apply. Trùng identifier là lỗi có hai asset, không alias hay gắn số. Inspector SceneId có dropdown và nhận thả SceneAsset enabled.

Dev rời trang khi còn sửa build list hoặc rename preview phải chọn **Apply catalog and callers** hoặc **Discard build list edits**. Discard khôi phục global list khi mở trang và từng profile tại lần đầu chỉnh sửa trên trang, gồm cả Override mode; chuyển profile đơn thuần không tính là chỉnh sửa. Discard giữ active profile và không hoàn tác tên scene asset, file đã Apply hay settings transition; Undo các phần đó riêng.

Một request nhận quyền trước await đầu; request chồng trả **Busy ngay**. Prepare được await trước native load giữ activation. Cover phát Covered khi kín thật rồi unload nguồn dưới che; Continuous giữ nguồn tới Enter bàn giao, không Covered. Dev kiểm `SceneResult.Outcome` và `ReadyForInput` sau await.

Canvas Screen Space Overlay của Scene mặc định sortingOrder **15000**, thuộc dải **10000–19999**, chỉnh tại trang Scene. [Quy ước chung](https://github.com/riseongamestudio/PackageTemplate/blob/main/CONTRIBUTING.md#sorting-order) thuộc PackageTemplate. Pointer blocker không thay input gateway: app/UI dùng Started/Ended để khóa polling, Input Actions và Back. Lỗi có ReadyForInput=false cần khóa lỗi trước khi nhả khóa transition.

Fade mặc định exit **150 ms**, enter **200 ms**, Linear; minimum hold / indicator display đều **0**. Sau **350 ms** còn chờ, indicator fade **100 ms**; ready thì enter ngay. Duration là lựa chọn thiết kế tham khảo [Material motion tokens](https://m3.material.io/styles/motion/easing-and-duration/tokens-specs); delay indicator là lựa chọn UX chưa benchmark. Không ETA hay timeout-success.

## Hướng dẫn nhanh

1. Dev thả scene vào build list, bật/tắt, chọn First hoặc kéo thứ tự trong **Order and enable scenes**. Trang ghi rõ global list/profile override. Dev bấm **Apply scene catalog** sau khi sửa list/profile; rename dùng **Preview renames → Refactor callers and apply catalog**. Preview liệt kê caller trước khi ghi; xóa/tắt scene còn caller thì Apply liệt kê file và chặn để dev sửa trước.
2. Game dùng pack không gọi thẳng SceneManager; mọi chuyển scene qua SceneSdk trên Unity thread. Warning **RSC001** chỉ lời gọi thay thế cho `LoadScene` / `LoadSceneAsync` / `SetActiveScene` / `UnloadScene` / `UnloadSceneAsync` (mọi overload, alias và method group) trong assembly tham chiếu `RiseOn.Scene` hoặc `RiseOn.Scene.Core`; các assembly của chính pack được miễn. Dev có thể tắt cục bộ bằng `#pragma warning disable RSC001` rồi bật lại bằng `#pragma warning restore RSC001`.

Nếu Current hoặc additive handle bị gỡ ngoài SDK, request trả NotReady với GUID/exact handle và ReadyForInput=false trước Started/native work. Dev sửa luồng gọi scene; pack giữ ownership để lỗi hiện rõ, không nhận lại active scene hoặc load bù.

```csharp
using RiseOn.Scene;

SceneResult result = await SceneSdk.Load(Scenes.Gameplay);
if (result.Outcome is not SceneOutcome.Succeeded) return;
await SceneSdk.Reload();
SceneResult shared = await SceneSdk.LoadAdditive(Scenes.SharedWorld);
await SceneSdk.Unload(shared.Handle);
```

3. Dev chọn Effect View Prefab/Status View Prefab và Cover order tại Project Settings > RiseOn > Scene (mặc định 15000, dải che khuyến nghị 10000–19999; sửa được trong phạm vi Canvas). View chỉ vẽ giữ uGUI; status mặc định theo theme Android/iOS/Windows/Editor, custom prefab tự định art. Scene không tạo EventSystem; pointer blocker cần EventSystem/module của game và game tự gate raw input. Default Fade dùng ngay; dev bấm Create Scene settings để lưu tại `Assets/RiseOn/Scene/Resources/RiseOnSceneSettings.asset`. Dev bấm Create Scene Boot settings ở owner Scene trên trang Bootstrapper để lưu `RiseOnSceneBootSettings.asset` cùng thư mục Resources. Chọn [preset](Runtime/Transitions/Assets/Presets); **Create effect presets** tạo bản project tại `Assets/RiseOn/Scene/Presets` để sửa. Ưu tiên request → directed pair → target → default; pure Unload dùng source → default.
4. Artist/tác giả effect đọc [authoring](Runtime/Transitions/README.md), duplicate prefab hoặc import [Custom Effects](Samples~/CustomEffects/README.md) trong Package Manager.
5. Dev bật cặp duy nhất `RiseOn.Scene.SceneSdk.Boot.Load` / `.Activate` tại Bootstrapper, gán LoadingSceneBinding và BootLoadingExit. Scene sở hữu scene API, loading và đích; Bootstrapper chỉ điều phối step, không có facade/cặp scene step khác. Home load dưới loading; loading rời sau readiness. Xem [Boot](Runtime/Boot/README.md).

Game author target Continuous chưa lộ; tự quản camera/listener/EventSystem và async readiness. Scene không tự ẩn roots hoặc đợi async Start. Next-frame + end-of-frame là engine barrier; logic test batchmode không chứng minh GPU/display hoặc no-flash.

## Thành phần

| Thành phần | Người đọc và nhiệm vụ |
|---|---|
| [Identity](Runtime/Identity/README.md) | Dev dùng SceneId và generated Scenes |
| [Operations](Runtime/Operations/README.md) | Dev xử lý kết quả, cancellation, lifetime |
| [Hooks](Runtime/Hooks/README.md) | Tác giả pack sống theo app |
| [Transitions](Runtime/Transitions/README.md) | Artist và tác giả effect |
| [Boot](Runtime/Boot/README.md) | Dev phối hợp startup/native ad |
| [Editor](Editor/README.md) | Dev cấu hình/custom build |
| [Tests](Tests/README.md) | Người kiểm batchmode và giới hạn |

## Lịch sử thay đổi

Người nâng cấp đọc [CHANGELOG.md](CHANGELOG.md).

## Profile khởi động

Dev cấu hình bật/tắt, chặn/nền, predecessor, weight, text, action lỗi và ngưỡng chậm trong **Project Settings > RiseOn > Bootstrapper**, theo từng profile. Pack chỉ khai `CreateDefaults()` và dependency bắt buộc; settings nghiệp vụ vẫn thuộc pack này.

Auto mặc định kích hoạt boot một lần từ scene đầu tiên (scene chưa gán dùng Default). Dev muốn kích hoạt chủ động tắt Auto và gọi `BootSdk.Start(BootProfiles.Gameplay)` sau khi Apply profile keys; hàm trả ngay cùng `BootRun` khi gọi lại cùng profile. Dev `await BootSdk.Completed` để chờ bước chặn hoặc gọi `WhenReady()` trên BootStep tương ứng của pack để đọc kết quả bước. Chờ trước kích hoạt hoặc bước bị tắt báo lỗi rõ; profile khác sau kích hoạt bị từ chối. Dev đọc Snapshot/Report để xem cả bước nền.

## Giấy phép

[MIT](LICENSE.md), RiseOn Game Studio.
