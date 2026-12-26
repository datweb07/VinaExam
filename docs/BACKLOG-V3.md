# Việc chưa làm sau V3

## P1 chưa xong

| ID | Còn thiếu | Hướng làm |
|---|---|---|
| T7 | Nhóm điểm tùy chỉnh (hiện có 4 nhóm cố định) | Thêm bảng `GradeCategory` (tên, trọng số, số điểm thấp nhất bỏ qua); chuyển 4 trọng số cũ thành 4 nhóm mặc định; `GradebookCalculator.Average` đã nhận trọng số từng điểm |
| T8 | Chọn câu cố định, kết hợp ma trận, chia phần | Thêm `ExamFixedQuestion` (đề, phiên bản câu hỏi, phần, thứ tự); bộ tạo đề lấy câu cố định trước rồi mới bốc theo ma trận |
| A7 | Test đầu vào cho khách tiềm năng | Lead chưa có tài khoản nên cần liên kết một lần có hạn, lượt làm bài gắn `AdmissionLeadId`, gợi ý lớp theo khoảng điểm. Đây là lối vào thi không cần đăng nhập, phải rà bảo mật riêng |
| A12 | Kỳ học, năm học | Bảng `AcademicTerm`; lớp trỏ tới kỳ (có thể trống); lọc báo cáo và khóa sổ điểm theo kỳ |
| N4 | Tính năng mỗi trung tâm đã dùng, bước thiết lập còn thiếu ở màn nền tảng | Đếm từ bảng đang có, không ghi thêm nhật ký hành vi học sinh |
| N8 | Bộ dữ liệu demo tạo và xóa bằng một nút | Đánh dấu từng bản ghi bằng mã đợt demo; chỉ cho phép khi trung tâm chưa có dữ liệu thật; việc xóa cần kiểm thử kỹ trước khi mở |

## Giới hạn đã biết

- Mỗi giáo viên có một mức lương hiện hành. Ngày hiệu lực được lưu nhưng không dùng để tính; hãy chốt kỳ trước khi đổi mức.
- Giáo viên chưa xem được lương của mình (giữ ADR-053).
- Khóa sổ điểm không chặn điểm danh và bài thi chấm tự động.
- Gói JavaScript chính còn khoảng 928 kB (292 kB nén).
- Endpoint chưa có giao diện: `admin/exams/overview`, `platform-billing/admin/revenue-report` và `webhooks`, `platform/audit-logs/export.csv`, `platform/growth/tickets` (POST), `platform/tenants/export.csv`, `questions/export`, `questions/review-candidates`.

## P2: chỉ thiết kế

- **T11.** Câu hỏi nhanh dùng phiên có mã tham gia và đếm phiếu bằng truy vấn định kỳ. Moodle XML/GIFT đi qua bộ import câu hỏi hiện có, thêm bộ đọc định dạng. Giờ có thể dạy là khung tuần của giáo viên, đưa vào `ScheduleConflictDetector` dưới dạng cảnh báo.
- **S9.** Ghi chú theo tài liệu là bảng riêng tư theo `(học sinh, mục nội dung, vị trí)`. Huy hiệu tính từ dữ liệu có sẵn, chỉ học sinh nhìn thấy.
- **A15.** Ba interface `IZaloNotificationSender`, `IElectronicInvoiceProvider`, `IAttendanceDeviceImporter`, mặc định tắt. Cần tài khoản trả phí nên chưa viết.
- **N9.** API key lưu dạng băm, có phạm vi quyền và hạn; webhook ký HMAC, gửi qua outbox. SSO theo OIDC cho từng trung tâm. LTI 1.3 trước, SCORM sau vì cần tên miền tách riêng để chạy nội dung.
