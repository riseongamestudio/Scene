# Scene analyzer

Người bảo trì dùng .NET SDK 8.0.408: chạy `dotnet restore Generator~/RiseOn.Scene.Analyzer.csproj`, `dotnet restore Generator~/Tests/AnalyzerChecks.csproj` khi đổi dependencies, commit hai lockfile; chạy `tools/build-analyzer.ps1` để đóng gói DLL rồi `tools/build-analyzer.ps1 -Check` để so byte deterministic. Chạy `dotnet restore Generator~/Tests/AnalyzerChecks.csproj --locked-mode` rồi `dotnet run --project Generator~/Tests/AnalyzerChecks.csproj -c Release --no-restore` để kiểm semantics. CI chạy build/check và tests.

Project netstandard2.0/Roslyn 4.3.1 theo hạ tầng generator RiseOn. Unity nạp `Runtime/Analyzer/RiseOn.Scene.Analyzer.dll` bằng RoslynAnalyzer label; DLL tắt mọi platform runtime, không kèm dependency Roslyn. Source trong Generator~ không được Unity import.

RSC001 xét symbol của UnityEngine.SceneManagement.SceneManager, cả invocation và method reference. Các API chuyển scene gồm LoadScene, LoadSceneAsync, UnloadScene, UnloadSceneAsync, SetActiveScene; mọi overload được xét theo cùng method symbol owner/name. Read/query và các hàm cấu trúc scene CreateScene/MergeScenes/MoveGameObjectToScene không phải API chuyển scene trong quy tắc này. Assembly phải tham chiếu trực tiếp RiseOn.Scene hoặc RiseOn.Scene.Core; miễn đúng tám assembly của pack (runtime/editor/requirements/tests/samples), không miễn cả namespace prefix. Generated code được bỏ qua. Dev tắt cục bộ qua pragma RSC001 khi chủ động nhận trách nhiệm cho native operation.

Tests tạo compilation riêng có/không runtime reference, kiểm overload/alias/static import/full name/method group, read/query/lookalike symbol, assembly scope/exemption và pragma. Kiểm batchmode bổ sung dùng DLL Unity thật để xác nhận discovery/diagnostic trong consumer assembly.
