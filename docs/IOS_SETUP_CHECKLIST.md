# Checklist khởi tạo Unity/Cardboard và đưa lên iPhone SE 2022

Phạm vi: chuẩn bị project, kiểm tra cấu hình và lập đường build. **Chưa chạy build hoặc tạo workflow CI trong bước này.** Thiết bị mục tiêu là iPhone SE 2022 landscape, viewer Cardboard không tay cầm.

## A. Windows — khởi tạo project và cấu hình XR

Project scaffold đã nằm ở repo root. `Packages/manifest.json`, `ProjectSettings/`, `.gitignore`, `.gitattributes` và `Assets/Editor/CardboardProjectSetup.cs` đã chuẩn bị cho Unity `6000.6.10f1`. Khi mở project và UPM hoàn tất resolve, script tự cấu hình landscape/IL2CPP, bật Cardboard Loader cho iOS và import sample; nếu chạy quá sớm thì gọi menu `VR School → Setup iOS Cardboard Head Tracking`.

### 1. Tạo project và cài Cardboard XR Plugin

1. Cài Unity 6 theo phiên bản được dự án pin; ở Unity Hub chọn module iOS Build Support (và Android Build Support nếu cần Android). Cài Git để Package Manager lấy package từ Git URL.
2. Tạo project 3D URP. Lưu phiên bản Unity, URP, Cardboard package, iOS SDK target và cách lấy package vào `ProjectSettings/ProjectVersion.txt`/`Packages/packages-lock.json` và hồ sơ build của dự án; tránh nâng cấp package giữa các lần nghiệm thu.
3. Window → Package Manager → `+` → Add package from git URL: `https://github.com/googlevr/cardboard-xr-plugin.git`. Chốt một release/tag cụ thể sau khi xác minh quickstart, thay vì để production phụ thuộc nhánh có thể thay đổi.
4. Sample Hello Cardboard được editor bootstrap import tự động khi package đã resolve; mở scene mẫu và kiểm tra Console, compile errors, shader errors; giữ scene mẫu làm baseline tham chiếu.

**Verification:** Package hiện trong Package Manager; sample mở được, script compile và không có lỗi đỏ. Đây là kiểm tra Editor, chưa chứng minh iOS build hoặc chạy được trên iPhone.

### 2. Bật provider, giữ camera rig chuẩn

1. Edit → Project Settings → XR Plug-in Management → tab iOS → bật Cardboard XR Plugin. Nếu nhắm Android thì bật provider riêng ở tab Android.
2. Tạo scene app bằng cách sao chép rig/sample đã import; giữ XR Origin/Camera và các thành phần Cardboard. Không thêm script tự đọc gyro rồi ghi đè rotation lên XR Camera.
3. Mở XR Plug-in Management → Project Validation và xử lý lỗi đỏ. Lưu `ProjectSettings` cùng project để cấu hình không chỉ tồn tại cục bộ trong máy làm việc.

**Verification:** iOS tab có Cardboard provider; Project Validation không còn lỗi đỏ; Console sạch compile errors. Cảnh báo vàng được ghi nhận và xử lý theo target thiết bị.

### 3. Player Settings iOS và quyền riêng tư

1. File → Build Settings → iOS → Switch Platform; Landscape Left/Right theo cách gắn SE vào viewer. Khóa hướng trong Player Settings để UI và stereo không tự xoay.
2. Điền Bundle Identifier duy nhất; chọn IL2CPP, ARM64, và iOS deployment target tương thích với phiên bản Unity/Cardboard đã chốt. Không copy minimum iOS target từ tài liệu package đời cũ mà chưa kiểm tra.
3. Camera Usage Description chỉ cần khi dùng camera (ví dụ quét QR viewer hoặc facial tracking). Thêm Microphone Usage Description khi thu âm; thêm Speech Recognition usage description nếu tích hợp Speech framework. Chỉ xin quyền ở thời điểm tính năng cần và có UI giải thích.
4. Tạo scene khởi động, đảm bảo scene nằm trong Build Settings/Build Profiles. Kiểm tra layout stereo ở Game view, nhưng coi đây là kiểm tra bố cục chứ không phải mô phỏng quang học viewer.

**Verification:** Bundle ID hợp lệ; landscape đúng; permission strings khớp tính năng; scene khởi động được đưa vào build list; không có cảnh báo cấu hình bắt buộc.

### 4. Ghép không gian và gaze

1. Theo hướng dẫn [môi trường VR và Head Tracking](VR_ENVIRONMENTS_AND_HEADTRACKING.md), thêm `VRSpaceController` vào `EnvironmentRoot`, rồi nối hai mục tiêu gaze với `GazeSpaceSwitchTarget`.
2. Gắn `GazeDwellSelector` lên rig, gán Camera XR và interaction LayerMask. Mỗi vật thể chọn được phải có Collider và component triển khai `IGazeTarget` (ví dụ `GazeTarget` hoặc `GazeSpaceSwitchTarget`).
3. Đặt reticle ở tâm camera, dwell feedback rõ, đặt nút trong safe zone. Nối lệnh recenter với API Cardboard qua sample/provider tương ứng; dùng luồng VR mode/thoát từ sample Cardboard làm chuẩn thay vì tự suy đoán API. Bảo đảm có đường quay lại menu 2D.
4. Play Mode trên Windows chỉ kiểm tra logic ray/dwell và chuyển root; kiểm tra head pose/Cardboard, projection/distortion, permission, nhiệt và thao tác trong hộp bắt buộc chạy trên iPhone thật.

**Verification:** ray chỉ chọn layer cho phép; dwell chỉ kích một lần mỗi lần nhìn; đổi được hai môi trường; recenter/thoát VR có handler nối đúng provider; không có lỗi Console. Play Mode không được đánh dấu là nghiệm thu Head Tracking.

## B. Build iOS: Windows xuất project, macOS/Xcode tạo app

Unity trên Windows có thể sinh thư mục Xcode project, nhưng không thể chạy `xcodebuild` trên Windows. Quy trình iOS của Unity có hai bước: Unity sinh project; Xcode trên macOS compile và ký app. Vì vậy bước “Build IPA” cần máy Mac hoặc runner macOS (GitHub Actions là một lựa chọn), không chỉ workflow Windows.

Workflow đã có tại `.github/workflows/build-ipa.yml`, chạy trên `macos-15`, đọc Xcode export từ `Build/iOS`, bật Git LFS checkout và xuất artifact `VRSchool-unsigned-ipa`. Nó xử lý Podfile tùy chọn và dùng scheme `Unity-iPhone`.

### Đường đi tối thiểu

1. Trên Windows: File → Build Profiles → iOS → Build để xuất Xcode project vào `Build/iOS/`. Tránh chọn thư mục source project làm output. Commit mã nguồn, package lock và Xcode export để workflow chạy mà không cần Unity license trên macOS.
2. Chuyển Xcode project hoặc checkout repository trên macOS. Dùng Xcode/macOS phiên bản tương thích với Unity đã pin; kiểm tra CocoaPods/dependencies nếu package phiên bản đó yêu cầu.
3. GitHub Actions workflow này đã cấu hình macOS runner và cài CocoaPods theo nhu cầu. Nó chỉ chạy `xcodebuild`; Xcode project phải được xuất từ Unity trên Windows và push vào `Build/iOS/` trước.
4. Để cài lên iPhone, app cần code signing hợp lệ và provisioning profile phù hợp với thiết bị/App ID. `CODE_SIGNING_ALLOWED=NO` có thể hữu ích cho compile artifact unsigned, nhưng **không tạo ra IPA cài trực tiếp được lên iPhone**. Đừng lưu certificate/private key/profile dạng plaintext; nếu CI ký app, lưu dưới GitHub Secrets và giới hạn quyền workflow.
5. Cho thử nội bộ, lựa chọn đơn giản là Xcode trên Mac ký và Run trực tiếp vào iPhone đã đăng ký. Nếu muốn tải IPA về Windows, phải tạo gói đã ký/provisioned phù hợp rồi mới sideload. Có thể dùng Sideloadly như công cụ cài đặt/re-sign theo quy trình Apple account của người dùng, nhưng phải kiểm tra lại chữ ký/provisioning và thời hạn cài đặt trên máy thật. Phân phối rộng nên dùng TestFlight/App Store theo chính sách Apple.

**Verification:** Xcode build thành công; IPA đã ký cài được lên iPhone SE 2022; app mở đúng orientation. Workflow chỉ xanh ở bước `CODE_SIGNING_ALLOWED=NO` không đủ để xác nhận thiết bị có thể cài/chạy app.

## C. Nghiệm thu trên iPhone SE 2022

Làm theo thứ tự để khoanh vùng lỗi:

1. Mở app, cấp quyền camera chỉ khi cần scan viewer/facial; quét QR viewer, xác nhận thông số kính được áp dụng.
2. Kiểm tra stereo landscape, vùng text trung tâm và hiệu chỉnh distortion bằng mắt trong viewer; Game view không thay thế bước này.
3. Chạy head-tracking/recenter checklist trong [VR_ENVIRONMENTS_AND_HEADTRACKING.md](VR_ENVIRONMENTS_AND_HEADTRACKING.md).
4. Kiểm tra gaze trên mục tiêu, đổi lớp học/giảng đường, thoát VR và trở lại UI 2D.
5. Chạy soak test 20–30 phút trước khi bật facial tracking, STT/TTS hoặc tích hợp hội nghị. Sau đó bật từng nhóm tính năng và ghi FPS/frame time, nhiệt, độ sáng, trạng thái quyền camera/micro và lỗi log.

## Những việc chưa làm ở bước này

- Chưa chạy Unity build, Xcode build, workflow GitHub Actions, ký IPA hoặc cài qua Sideloadly.
- Chưa tạo GitHub workflow hoặc lưu Apple/Unity secrets. Chỉ bắt đầu khi project, package tag, Bundle ID, runner/macOS-Xcode version và mô hình signing đã được chốt.

## Tài liệu tham khảo chính thức

- [Google Cardboard Unity Quickstart](https://developers.google.com/cardboard/develop/unity/quickstart)
- [Unity: Build for iOS](https://docs.unity3d.com/2023.2/Documentation/Manual/iphone-BuildProcess.html)
- [Unity: iOS environment setup](https://docs.unity3d.com/2023.2/Documentation/Manual/ios-environment-setup.html)
- [GitHub Actions: chọn runner](https://docs.github.com/en/actions/how-tos/write-workflows/choose-where-workflows-run/choose-the-runner-for-a-job)
- [GitHub Actions: ký app Xcode trên macOS runner](https://docs.github.com/en/actions/how-tos/deploy/deploy-to-third-party-platforms/sign-xcode-applications)
- [Apple: development provisioning profile](https://developer.apple.com/help/account/provisioning-profiles/create-a-development-provisioning-profile/)
