# Nền tảng VR điện thoại đặt trong kính

## Ràng buộc phần cứng chuẩn — iPhone SE (thế hệ 3, 2022)

- Thiết bị nghiệm thu cố định: iPhone SE 2022, A15 Bionic, màn LCD 4.7 inch 1334×750, camera trước 7 MP RGB thường, không có TrueDepth/Face ID; đặt landscape trong viewer không tay cầm. Theo chiều landscape, ảnh stereo side-by-side có khoảng 667×750 px lý thuyết mỗi mắt trước phần che của viewer và vùng distortion.
- UI VR tối giản: chữ lớn, tương phản cao, thông tin thiết yếu ở safe zone trung tâm (bắt đầu với 60–70% giữa khung mỗi mắt, rồi hiệu chỉnh bằng test trong viewer). Không đặt chữ nhỏ hoặc nút quan trọng sát rìa.
- Chạy stereo, camera mặt và audio đồng thời có thể gây nóng, giảm xung hoặc tự giảm sáng. 60 FPS và render scale 0.75–0.85 chỉ là điểm bắt đầu để đo trên máy thật, không phải cam kết; facial inference mục tiêu 15–20 FPS. Throttle theo nhiệt/tải và ưu tiên duy trì tracking/render ổn định.
- Bắt buộc calibration facial nhanh ở đầu phiên, kiểm tra sáng, độ che khuất và vị trí mặt; hiệu chuẩn neutral theo người. Khi nói, không kích hoạt từ khẩu hình đơn thuần: dùng speech-active gating, dwell/hysteresis, confidence, dead-zone và xác nhận cho lệnh quan trọng.
- Kiến trúc phân biệt rõ xử lý foreground trên iPhone với hội nghị bên ngoài qua bot/server/API/luồng do host cấp quyền. Không dựa vào việc lấy camera/micro đang được Zoom/Discord sử dụng; xử lý interruption và app suspension.

> Ghi chú tương thích quan trọng: Không có TrueDepth nghĩa là không có depth capture, nhưng không đồng nghĩa bắt buộc bỏ ARKit. Từ iOS 14, Apple ghi nhận face tracking trên thiết bị có Neural Engine; A15 SE 2022 có thể chạy `ARFaceTrackingConfiguration` nếu `isSupported` trả true và cấp quyền camera. Kiểm tra trên máy/OS thực tế. Nếu không khả dụng hoặc tracker bị vách/fit kính làm suy giảm, dùng Vision `VNDetectFaceLandmarksRequest` (2D landmarks) làm fallback. ARKit face tracking đòi hỏi camera trước và session riêng; xác nhận tương thích lifecycle với Cardboard render trước khi chốt.

## Quyết định kiến trúc

**Runtime:** Unity 6 (6000.0.23f1 trở lên) + URP + Google Cardboard XR Plugin for Unity, với iPhone SE landscape là thiết bị chuẩn duy nhất để nghiệm thu. Đây là cấu hình phone-in-viewer, không phải OpenXR cho kính VR độc lập. Plugin chịu trách nhiệm stereo, pose đầu, phép chiếu/distortion và thông số viewer; không tự dựng hai camera hoặc tự tích phân gyro trong gameplay. Tự tích phân gyro dễ drift, còn tự hiệu chỉnh lens/IPD bằng con số cố định sẽ sai theo viewer. iPhone SE có nhiều thế hệ với hiệu năng và màn hình khác nhau; ghi rõ model/OS trong hồ sơ thiết bị và đo trên chính máy được triển khai.

Mỗi scene VR có một XR Origin/rig, một Camera do provider điều khiển, một renderer nhẹ và lớp tương tác gaze. Game world đứng yên; chỉ camera/rig xoay theo pose. Không di chuyển người dùng bằng joystick giả hoặc camera smoothing nặng. Recenter là thao tác chủ động.

### Luồng dữ liệu

```text
Gyroscope + accelerometer (+ sensor fusion hệ điều hành)
              ↓
       Cardboard XR provider ── pose (rotation/position) ──> XR Camera
              │                                          └── forward ray
Viewer profile / QR ── optics + eye projection                    ↓
       └── stereo/distortion rendering                     GazeDwellSelector
                                                               ↓ select
                                                        IGazeTarget event
```

Cardboard viewer chủ yếu cung cấp tracking quay đầu; không giả định có tracking vị trí 6DoF hay IPD đo trực tiếp. QR/profile của viewer chứa thông số quang học cần để provider tính projection/distortion. Không bù distortion lần hai ở shader.

## Cấu hình Unity

1. Tạo 3D URP project; thêm Android/iOS Build Support. Package Manager → Add package from git URL: `https://github.com/googlevr/cardboard-xr-plugin.git`. Import sample Hello Cardboard.
2. XR Plug-in Management → bật Cardboard XR Plugin cho từng build target. Bắt đầu scene từ rig/sample của plugin, giữ đúng XR Origin/Camera và cấu hình stereo của provider.
3. Android: Landscape Left/Right, Input System Package (New), IL2CPP, ARM64 (thêm ARMv7 nếu cần), min API theo yêu cầu SDK; dùng OpenGLES3 làm baseline và chỉ bật Vulkan sau kiểm thử thiết bị. Tắt Optimized Frame Pacing nếu hướng dẫn Cardboard hiện hành yêu cầu. iOS: khai báo Camera Usage Description chỉ khi dùng camera/QR; head tracking tự nó không cần quyền camera.
4. Chạy app, mở cài đặt viewer và quét QR của kính tương thích. Có nút “Recenter” gọi API của Cardboard, và nút thoát VR/khôi phục UI 2D.
5. Đặt `GazeDwellSelector` lên rig, gán Camera XR, reticle UI nằm giữa tầm nhìn; tạo collider cho đối tượng tương tác và thêm `GazeTarget`. Layer mask chỉ chứa đối tượng có thể chọn.

> Phiên bản Unity/SDK và các giá trị Android target API thay đổi theo thời gian; chốt theo quickstart của đúng bản Cardboard package trước khi khóa CI. Không tự chép dependency Gradle mẫu cũ nếu package đã khai báo dependency tương ứng.

## Hợp đồng gaze cho các module tiếp theo

- Input: `Camera` pose từ XR provider, physics collider trên layer tương tác, dwell duration và cờ `Enabled`.
- Output: `GazeChanged(target)`, `GazeProgress(target, 0..1)`, `GazeSelected(target)`; target được nhận diện bằng `IGazeTarget`.
- Quy tắc: chỉ chọn sau dwell liên tục trên cùng target; mất target hoặc chuyển target thì reset. Tắt selector khi facial input đã nhận một lệnh hợp lệ; bật lại khi facial input unavailable/ambiguous. Module này không suy luận biểu cảm và không phát lệnh gameplay trực tiếp.

## UI, hiệu năng và say VR trên iPhone SE

- Chạy landscape cố định. Mỗi mắt chỉ nhận nửa màn hình, vì vậy nội dung quan trọng phải nằm trong vùng trung tâm an toàn, tương phản rõ, ít chi tiết nhỏ; dùng câu ngắn, chữ lớn và ít lựa chọn cùng lúc. Tránh đặt chữ/điều khiển sát rìa FOV vì lens và vị trí mắt trong hộp làm giảm độ nét.
- Mục tiêu ban đầu: giữ frame pacing ổn định ở refresh rate thiết bị; ưu tiên 60 FPS ổn định hơn peak cao. Đo trên iPhone SE sau 20–30 phút liên tục, theo dõi nhiệt, pin và giảm xung; giảm render scale/chất lượng hiệu ứng theo ngưỡng nếu cần.
- URP: Forward, MSAA 2x/4x theo GPU, hạn chế post-processing, realtime shadows, transparencies và draw calls; dùng baked lighting, texture compression, LOD và fixed foveation chỉ khi plugin/runtime hỗ trợ.
- Không thêm low-pass smoothing tùy tiện lên head pose: nó tạo trễ cảm nhận. Chỉ lọc tín hiệu cho gaze dwell/gesture, không lọc pose render do runtime cấp.
- Giữ horizon/world ổn định, tránh acceleration nhân tạo, chuyển cảnh bằng fade, cung cấp recenter và nghỉ/thoát VR. Không có thuật toán nào loại bỏ hoàn toàn say VR.

## Facial tracking trên điện thoại trong hộp

Facial tracking là module độc lập, không nằm trong đường pose/gaze bắt buộc. Camera trước có thể bị lệch khỏi mặt, quá gần, tối hoặc bị khung kính/mũi che khi máy nằm ngang. Trước mỗi phiên cần wizard calibration nhanh: kiểm tra mặt đủ sáng và nhìn thấy, lấy neutral baseline, yêu cầu vài biểu cảm mẫu riêng biệt, rồi cho người dùng xác nhận độ nhạy. Nếu confidence thấp/che khuất, facial control chuyển `Unavailable` và gaze vẫn dùng được.

Trên SE 2022, thử ARKit face tracking trước (kiểm tra `ARFaceTrackingConfiguration.isSupported`); A15/Neural Engine được Apple hỗ trợ cho face tracking từ iOS 14, dù camera trước không cung cấp depth. Kiểm tra trực tiếp khả năng camera trong hộp và xung đột session với Cardboard. Nếu ARKit không chạy ổn hoặc không đáp ứng pipeline, dùng Vision landmarks; không giả định một lựa chọn sẽ nhẹ/nhiệt thấp hơn trước khi benchmark. Giới hạn inference ban đầu 15–20 FPS, xử lý ngoài main thread và chỉ gửi feature/event cần thiết sang Unity.

Khi đang nói/thuyết trình, không ánh xạ trực tiếp miệng mở, nháy mắt đơn lẻ hay chuyển động mặt ngắn thành lệnh. Dùng confidence + thời gian giữ ổn định, ngưỡng riêng theo người, vùng neutral/dead-zone, yêu cầu gesture chủ ý (ví dụ giữ biểu cảm lâu hơn) và khóa lệnh trong speech-active window. Lệnh rủi ro cao cần xác nhận thứ hai bằng gaze/dwell. Phát state/event chuẩn: `CalibrationRequired`, `Calibrated`, `FaceOccluded`, `ConfidenceChanged`, `SpeechActive`, `GestureCandidate`, `GestureConfirmed`, `Unavailable`.

## Rủi ro / giới hạn quan trọng

- **Không phụ thuộc truy cập camera/micro của Zoom/Discord từ app VR:** iOS sandbox và quyền sở hữu capture session không đảm bảo hai app cùng dùng camera/micro. Tách rõ (A) xử lý trực tiếp trên iPhone foreground: VR, IMU, gaze, facial camera khi app có quyền, microphone/STT/TTS riêng; (B) tích hợp hội nghị bên ngoài: bot/server hoặc luồng audio/video được người dùng/host/API chính thức cấp quyền. Không kỳ vọng đọc camera/âm thanh nội bộ của Zoom/Discord. Khi chuyển sang app hội nghị, coi facial tracking trên iPhone là unavailable và duy trì gaze/VR chỉ khi app còn foreground; khi bị suspend thì pause phiên sạch sẽ.
- Camera trước nhìn mặt khi điện thoại đã nằm trong viewer thường bị che hoặc góc nhìn không phù hợp. Xác minh quang học và nhiệt trước khi đặt facial control làm đường điều khiển chính.
- Dwell dài làm chậm, dwell ngắn dễ kích nhầm; hiệu chỉnh theo UX và có phản hồi reticle/audio. Khóa chọn lặp đến khi gaze rời target.
- Sensor quality, refresh rate, FOV, nhiệt và khả năng QR/viewer khác nhau giữa thiết bị. Duy trì danh sách thiết bị kiểm thử và fallback 2D.

## Thứ tự triển khai

1. Hello Cardboard chạy trên ít nhất một Android và một iPhone mục tiêu; xác nhận stereo, distortion, recenter, xoay đầu.
2. Thêm scene lớp học tĩnh, gaze ray/dwell và event contract ở dưới; đo FPS/nhiệt trên điện thoại thực.
3. Tích hợp nội dung/lớp học và UI không cần tay cầm; bổ sung onboarding quét viewer, hướng dẫn fit kính, pause/exit.
4. Trên iPhone SE thực, đo vị trí camera trước trong hộp và triển khai calibration/occlusion fallback; xác minh gesture không kích nhầm lúc nói.
5. Sau khi nền tảng VR ổn định mới thử facial tracking/STT/TTS trong các mode quyền camera riêng. Tích hợp Zoom/Discord qua bot/server/API chính thức ở phase riêng; không để lỗi camera/micro làm hỏng head tracking/gaze.

## Mã mẫu

Hai script trong `Assets/Scripts/VR/` triển khai hợp đồng gaze. Script dùng `Physics.Raycast` từ tâm Camera do Cardboard điều khiển; lựa chọn độc lập với cách lấy pose. Xem phần Inspector setup ở trên.

Hướng dẫn dựng lớp học/giảng đường, chuyển không gian và bài test Head Tracking trên iPhone SE nằm trong [VR_ENVIRONMENTS_AND_HEADTRACKING.md](VR_ENVIRONMENTS_AND_HEADTRACKING.md). `HeadTrackingCheck` chỉ ghi nhận pose từ camera để chẩn đoán; nó không thay thế Cardboard tracker hoặc tự hiệu chỉnh gyro.

Checklist từ khởi tạo Unity/Cardboard trên Windows đến ký/cài iOS nằm trong [IOS_SETUP_CHECKLIST.md](IOS_SETUP_CHECKLIST.md). Unity trên Windows chỉ xuất Xcode project; cần macOS/Xcode để compile iOS, và app cần signing/provisioning để cài trên iPhone.
