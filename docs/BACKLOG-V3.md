# Việc chưa làm sau V3

## P1

Đã viết xong toàn bộ, gồm sáu mục còn lại: T7, T8, A7, A12, N4, N8. Phần chưa kiểm nằm trong `TEST-REPORT-V3.md`.

## Giới hạn đã biết

- Mỗi giáo viên có một mức lương hiện hành. Ngày hiệu lực được lưu nhưng không dùng để tính; hãy chốt kỳ trước khi đổi mức.
- Giáo viên chưa xem được lương của mình (giữ ADR-053).
- Khóa sổ điểm không chặn điểm danh và bài thi chấm tự động.
- Gói JavaScript chính còn khoảng 928 kB (292 kB nén).
- Chưa có màn hình sửa đề thi đã tạo; muốn đổi phần hoặc câu cố định thì tạo đề mới.
- Bài kiểm tra đầu vào không chấm câu tự luận; nhân viên đọc trong "Xem bài làm".
- Thông báo lỗi nghiệp vụ từ API vẫn bằng tiếng Anh.

## P2: chỉ thiết kế

- **T11.** Câu hỏi nhanh dùng phiên có mã tham gia và đếm phiếu bằng truy vấn định kỳ. Moodle XML/GIFT đi qua bộ import câu hỏi hiện có, thêm bộ đọc định dạng. Giờ có thể dạy là khung tuần của giáo viên, đưa vào `ScheduleConflictDetector` dưới dạng cảnh báo.
- **S9.** Ghi chú theo tài liệu là bảng riêng tư theo `(học sinh, mục nội dung, vị trí)`. Huy hiệu tính từ dữ liệu có sẵn, chỉ học sinh nhìn thấy.
- **A15.** Ba interface `IZaloNotificationSender`, `IElectronicInvoiceProvider`, `IAttendanceDeviceImporter`, mặc định tắt. Cần tài khoản trả phí nên chưa viết.
- **N9.** API key lưu dạng băm, có phạm vi quyền và hạn; webhook ký HMAC, gửi qua outbox. SSO theo OIDC cho từng trung tâm. LTI 1.3 trước, SCORM sau vì cần tên miền tách riêng để chạy nội dung.
