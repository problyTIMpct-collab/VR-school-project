# Bản thử nhận diện vi/en

## Mục đích

Đưa cùng một lượt âm thanh từ micro vào hai tác vụ `SFSpeechRecognizer` (`vi-VN` và `en-US`) đồng thời, rồi so sánh bản chép lời trên iPhone. Bản này không gọi AI, không tổng hợp giọng nói và không lưu âm thanh.

## Mức độ chưa xác nhận trước khi chạy

- **Hai tác vụ đồng thời:** chưa xác nhận Apple cho phép/duy trì ổn định hai tác vụ live trên mọi thiết bị và tài khoản. Bản thử tạo hai request, nối cùng buffer micro vào cả hai; lỗi từ từng tác vụ được hiển thị.
- **Confidence:** chưa xác nhận chất lượng/độ ổn định của confidence trên thiết bị. Nếu transcript có segment, giao diện hiện trung bình không trọng số; điểm 0 vẫn có thể là confidence thấp, không được coi như "không có". Đây là tín hiệu thử nghiệm, không phải xác suất hiệu chỉnh.
- **Máy chủ Apple:** chưa xác nhận giới hạn/điều tiết số tác vụ hoặc thời lượng áp dụng cho trường hợp này. Mỗi recognizer sẽ dùng nhận diện trên thiết bị nếu iOS báo `supportsOnDeviceRecognition`; nếu không, request có thể cần mạng và Apple xử lý âm thanh. Hai locale có thể có khả năng offline khác nhau.
- **Chọn ngôn ngữ:** hiện dùng confidence khả dụng làm heuristic và chỉ để tham khảo. Khi confidence thiếu/hòa hoặc một bộ không nhận được, lựa chọn không đáng tin. Ghi lựa chọn cùng hai transcript, không coi đó là kết luận chính xác.
- **Âm thanh Unity:** plugin lưu và khôi phục category/mode/options AVAudioSession sau lượt, nhưng chưa thể đảm bảo mọi thiết bị/route giữ nguyên hành vi Unity. Kiểm tra loa, tai nghe và chuyển app/cuộc gọi.
- **Nguồn xử lý:** giao diện báo khả năng on-device của từng locale. Khi iOS hỗ trợ, request bắt buộc on-device; nếu không hỗ trợ, request cho phép xử lý qua mạng Apple. Đây cho biết chế độ được yêu cầu, không phải bằng chứng độc lập về nơi máy chủ xử lý.
- **Kết thúc lượt:** sau khi chạm dừng, app đợi mỗi tác vụ báo kết quả cuối hoặc lỗi; nếu quá 8 giây sẽ ghi timeout. Mỗi callback mang ID lượt để bỏ kết quả cũ. Đây là giới hạn chờ của bản thử, không phải giới hạn phiên Apple.

## Cách dùng

Sau khi Unity import script, mở `SampleScene` và chạy Editor: HUD chữ ẩn lúc đầu. Chạm/nhấn chuột vào nút `[ LỜI NÓI ]` world-space để hiện/ẩn bảng; khi bảng mở, chạm ngắn ngoài nút để bắt đầu rồi chạm lần nữa để kết thúc. Phím Space mô phỏng lượt (không dùng mic thật). Trên iPhone thao tác tương tự bằng chạm. Chạm ở góc trên bên phải bị bỏ qua; thao tác giữ khoảng 3 giây trở lên cũng bị bỏ qua để tránh recenter. Nút và bảng được tạo trước camera chính.

`RuntimeDiagnostics` cũng ẩn lúc đầu; trong Editor nhấn F9 để hiện/ẩn bảng chẩn đoán. Phím tắt này dùng Input System mới.

Quyền micro và Speech chỉ được hỏi ở lần chạm bắt đầu đầu tiên. Nếu đã từ chối, bật lại trong Settings của iPhone. Bản thử khai báo lời giải thích tiếng Việt trong Info.plist khi export iOS.

## Tiêu chí đạt đề xuất

Đọc mỗi câu một lần, giọng nói tự nhiên, ở cùng khoảng cách và độ ồn; đánh giá câu được chọn phải giữ đúng ý và các từ nội dung quan trọng, bỏ qua khác biệt dấu câu/viết hoa. Đạt nếu **ít nhất 9/10 câu tiếng Việt và 9/10 câu tiếng Anh** được chọn đúng ngôn ngữ và chép đúng ý; đồng thời không có crash hoặc lỗi kết thúc phiên lặp lại. Đây là ngưỡng thực dụng cho thử nghiệm nhỏ, không phải kiểm định thống kê. Nếu không đạt, không tích hợp AI/TTS: chuyển sang đánh giá nhận diện đám mây (phương án 2), có thông báo và đồng thuận về việc gửi âm thanh.

| # | Ngôn ngữ đọc | Câu đọc | vi-VN transcript | vi confidence | en-US transcript | en confidence | Chọn đúng? | Ghi chú (ghi route on-device/mạng cho cả hai) |
|---:|---|---|---|---:|---|---|---|---|
| 1 | VI |  |  |  |  |  |  |  |
| 2 | VI |  |  |  |  |  |  |  |
| 3 | VI |  |  |  |  |  |  |  |
| 4 | VI |  |  |  |  |  |  |  |
| 5 | VI |  |  |  |  |  |  |  |
| 6 | VI |  |  |  |  |  |  |  |
| 7 | VI |  |  |  |  |  |  |  |
| 8 | VI |  |  |  |  |  |  |  |
| 9 | VI |  |  |  |  |  |  |  |
| 10 | VI |  |  |  |  |  |  |  |
| 11 | EN |  |  |  |  |  |  |  |
| 12 | EN |  |  |  |  |  |  |  |
| 13 | EN |  |  |  |  |  |  |  |
| 14 | EN |  |  |  |  |  |  |  |
| 15 | EN |  |  |  |  |  |  |  |
| 16 | EN |  |  |  |  |  |  |  |
| 17 | EN |  |  |  |  |  |  |  |
| 18 | EN |  |  |  |  |  |  |  |
| 19 | EN |  |  |  |  |  |  |  |
| 20 | EN |  |  |  |  |  |  |  |

## Ưu tiên khi thử

Trong `SampleScene`, đã xác nhận `ClassroomSceneBuilder.litTemplate` trỏ tới `Assets/Settings/ClassroomLit.mat`. Điều đó giúp giữ URP/Lit shader trong build, nhưng **chưa xác nhận đã hết màu hồng trên iPhone**; cần quan sát bản IPA. Scene cũng có component `CardboardStartup` từ sample. Nếu hình ảnh/cardboard controls chưa ổn, xử lý chúng trước khi đánh giá transcript, nhưng giữ tất cả thay đổi trong cùng lần export/build iPhone như yêu cầu.

## Nếu lỗi, gửi lại

1. Nếu Unity không compile: toàn bộ lỗi Console đầu tiên và 20 dòng tiếp theo, cùng Unity version đầy đủ.
2. Nếu iPhone không xin quyền/crash: ảnh trang quyền app trong Settings, model iPhone/iOS, và log thiết bị ngay sau khi chạm bắt đầu.
3. Nếu Xcode build fail: đoạn log đầu tiên có `error:` cùng khoảng 30 dòng trước/sau từ GitHub Actions, tên step và link run (không gửi token/secret).
4. Nếu transcript không ổn: ảnh HUD cho mỗi lượt, câu đã đọc, route (loa/tai nghe), môi trường ồn/yên, và bảng 20 câu đã điền.
5. Nếu lớp học hồng hoặc Cardboard không hoạt động: ảnh iPhone qua kính và log Unity có `[ClassroomSceneBuilder]`/`[Cardboard Setup]`.
