# Môi trường VR và kiểm tra Head Tracking

Tài liệu triển khai cho Unity + URP + Google Cardboard XR Plugin trên iPhone SE 2022 landscape. Không dùng controller; chuyển bối cảnh qua gaze UI hoặc gọi API `VRSpaceController.ShowSmallClassroom()` / `ShowAuditorium()`.

## 1. Cấu trúc scene

Tạo scene `TrainingRoom` theo hierarchy:

```text
TrainingRoom
├── XR Origin (từ Cardboard HelloCardboard sample)
│   └── Main Camera (Cardboard/provider điều khiển pose)
├── EnvironmentRoot
│   └── VRSpaceController
├── EventSystem / VR UI (nếu có)
└── Directional Light (chỉ giữ nếu bạn bỏ light do builder tạo)
```

Gắn `VRSpaceController` lên `EnvironmentRoot`, chọn `Start Space`, bật `Build Both Spaces` nếu muốn chuyển tức thời. Tắt tùy chọn này để chỉ dựng lớp học ban đầu; khi gọi chuyển sang auditorium nó sẽ dựng lần đầu rồi giữ nội dung trong bộ nhớ để lần sau chuyển nhanh. Đặt camera XR ở khoảng `(0, 1.6, -2.5)` nhìn theo `+Z`; không gắn script tự xoay lên camera. Provider Cardboard giữ pose/quaternion, còn rig đặt vị trí spawn.

Controller tạo hai root độc lập:

- **SmallClassroom:** phòng 10×14 m, bục thấp, bục giảng, màn chiếu, 3 hàng × 4 NPC.
- **Auditorium:** phòng 18×22 m, sân khấu cao, bục giảng, màn chiếu lớn, 7 hàng × 8 ghế (một số hàng so le còn 7), tối đa 53 NPC.
- Có `PresenterAnchor` và `ScreenAnchor` làm điểm móc cho model/slide thật. Màn chiếu hiện là panel vật liệu; đặt Canvas World Space hoặc quad nội dung vào `ScreenAnchor`.
- NPC low-poly ngồi ghế; đầu/hướng nhìn quay nhẹ về anchor người thuyết trình ở khoảng 10 cập nhật/giây. Đây là hiệu ứng presence nhẹ, không phải AI hành vi.

### Chuyển không gian

UI gaze của sản phẩm chỉ cần gọi một trong hai hàm public. Cách nhanh: gắn `GazeSpaceSwitchTarget` lên collider của hai nút World Space, gán controller và destination; `GazeDwellSelector` gọi `OnGazeSelected()` sau dwell để đổi cảnh. Nếu UI framework hiện có phát UnityEvent/callback riêng, handler có thể gọi trực tiếp:

```csharp
using UnityEngine;

public sealed class SpaceSwitchButton : MonoBehaviour
{
    [SerializeField] private VRSpaceController controller;
    [SerializeField] private VRSpaceController.Space destination;

    public void Select()
    {
        if (controller != null) controller.SwitchTo(destination);
    }
}
```

`SwitchTo` chỉ bật root được chọn. Dựng môi trường trước khi bật root, tránh tạo/destroy geometry mỗi frame. Với UI trong VR, đặt menu lựa chọn gần vùng nhìn trung tâm, chữ lớn, ít nút và có dwell feedback.

## 2. Ánh sáng, vật liệu và hiệu năng

- Mẫu code dùng cube/capsule/sphere low-poly mặc định, ít màu dùng chung, không collider. Ghế/kiến trúc static; NPC là động. Material bật GPU instancing; giữ chung mesh/material để Unity có thể gom instance.
- Builder tạo một directional và một point light không đổ bóng cho từng root. Đây là prototype tiện để chạy ngay. Production nên thay bằng lightmap/baked lighting, ambient probe và tối đa một nguồn realtime; không bật realtime shadow cho crowd.
- Khi scene được art hóa, dùng mesh gộp cho sàn/tường/bục, LOD hoặc impostor cho khán giả xa, static batching cho vật thể tĩnh. Không thêm Animator riêng cho từng NPC; cập nhật hướng nhìn chậm và chỉ trên đầu.
- Mục tiêu baseline: iPhone SE 2022 chạy landscape ở 60 FPS ổn định, không tụt sáng/nhiệt tăng nhanh trong soak test. Bắt đầu với URP render scale 0.8, MSAA 2x, tắt post-processing và shadow; đo rồi tăng/giảm theo máy thật. Render scale là điểm khởi đầu, không phải con số bảo đảm.
- Đo frame time và nhiệt sau 20–30 phút. Nếu frame time tăng: giảm render scale trước, sau đó giảm số NPC, pixel lights, vật liệu trong suốt và overdraw. Với auditorium, dùng khoảng 24–40 NPC xa thay vì phải lấp đủ 53 ghế nếu thiết bị nóng.
- Dựng cả hai root giữ thêm memory. Nếu bộ nhớ/thermal profile không đạt, để `Build Both Spaces` tắt và cân nhắc scene additive/unload inactive root trong bản sản phẩm.

## 3. Kiểm tra Head Tracking trên iPhone SE 2022

### Chuẩn bị

1. Dùng project đã cài Cardboard XR Plugin theo [VR_PLATFORM.md](VR_PLATFORM.md), import Hello Cardboard sample, chạy app ở landscape trên iPhone SE thật trong viewer.
2. Đặt `HeadTrackingCheck` lên Main Camera hoặc object debug và gán `Xr Camera` là Main Camera. Bật Development Build và xem `Player.log` qua Xcode Devices & Simulators (iOS) hoặc Console.app. Không đánh giá tracking chỉ trong Editor.
3. Đặt điện thoại vào viewer, fit kính chắc chắn, nhìn thẳng, khởi động app rồi recenter theo thao tác của viewer/app. Không tự tích phân gyro trong script này; Cardboard provider phải là nguồn pose duy nhất.

### Bài test thủ công

1. **Pose update:** nhìn thẳng 2 giây, sau đó quay đầu chậm trái/phải khoảng 30°, lên/xuống khoảng 20°. Log phải chuyển từ `WAITING_FOR_HEAD_MOVEMENT` sang `POSE_UPDATING`, còn camera world bám quay đầu liền mạch.
2. **Hướng/axis:** quay trái phải không được đảo trục; roll nhẹ đầu không được làm world quay sai hướng. So sánh landmark tĩnh (màn chiếu) qua mắt trái/phải để phát hiện nhảy/horizon lệch.
3. **Drift:** nhìn thẳng sau khi recenter, giữ đầu yên 30–60 giây. Mục tiêu prototype: sai lệch yaw cảm nhận không quá khoảng 3°; ghi model iOS, viewer QR/profile và điều kiện test. Nếu vượt, kiểm tra profile, sensor/runtime và recenter trước khi thêm bất kỳ bộ lọc nào.
4. **Recenter:** quay sang bên, kích hoạt recenter chính thức của Cardboard, nhìn về hướng mới; màn chiếu phải trở thành hướng trung tâm mới. Gọi `HeadTrackingCheck.ResetMeasurement()` nếu cần đặt lại số đo debug.
5. **Mất ứng dụng/khôi phục:** khóa màn hình, nhận cuộc gọi hoặc chuyển app rồi trở lại. Xác nhận VR session không để camera pose đứng cứng; nếu app bị suspend thì pause session và cho người dùng resume/recenter rõ ràng.
6. **Stability:** chạy 20–30 phút trong scene auditorium, quan sát frame pacing, nhiệt/độ sáng, và xác nhận tracking không giật dần theo thời gian.

### Điều kiện đạt ban đầu

- Pose camera cập nhật đúng các hướng và không đảo trục trong toàn bộ bài test.
- Sau recenter, hướng nhìn chuẩn mới được áp dụng; sau 30–60 giây giữ yên không có drift gây chú ý (mục tiêu yaw ≤3° cho prototype).
- Không có frame đứng hình, mất tracking kéo dài hoặc nhiệt khiến giảm sáng/giật hình trong soak test đã chọn.

Các ngưỡng drift/FPS ở đây là tiêu chí prototype nội bộ, cần xác nhận lại bằng thiết bị, viewer và phiên bản Cardboard cố định trước khi dùng làm nghiệm thu sản phẩm.
