# Tính năng: Cổng Giáo viên (Teacher Portal) - Phase 1 (Vận hành Lớp học & Kết nối Backend)

> **English Summary:** Connects all existing teacher-eligible backend capabilities to dedicated, mobile-first Teacher UI pages (`/teacher/schedule`, `/teacher/attendance`, `/teacher/gradebook`, `/teacher/students`, `/teacher/communications`) and enhances `ExamAnalyticsDialog` with direct attempt review, score adjustment, and review-flagging. Enforces strict Teacher scoping via `TeacherScopeHelper` across classes, sessions, exams, student profiles, leave requests, discussions, and grading queues, while implementing ADR-052 (7-day attendance edit lock + parent absence alerts + strict payroll isolation).

## 1. User Stories

- **US-TCH-101 (Lịch dạy của tôi):** Là `Teacher`, tôi muốn xem lịch dạy tuần/tháng/danh sách, thấy ngay thẻ "Buổi dạy kế tiếp" (kèm trạng thái dời/hủy/dạy thay/dạy bù), bấm sang điểm danh chỉ 1 chạm và xuất/đăng ký lịch iCal (`.ics`).
- **US-TCH-102 (Điểm danh nhanh 375px & khóa sửa ADR-052):** Là `Teacher`, tôi muốn điểm danh tại lớp trên điện thoại bằng một tay (mặc định Có mặt, nút Tất cả có mặt, chạm đổi Vắng/Có phép/Trễ, tự lưu nháp local), xem lịch sử và tỷ lệ chuyên cần của lớp, tự động cảnh báo phụ huynh khi học viên vắng, và bảo đảm điểm danh không làm sai bảng lương nhờ khóa sửa sau 7 ngày (sửa muộn bắt buộc lý do hoặc Admin mở khóa).
- **US-TCH-103 (Sổ điểm thành phần, trọng số & dán Excel/CSV):** Là `Teacher`, tôi muốn nhập/sửa trực tiếp điểm thành phần (kiểm tra thang điểm và ghi `AuditLog`), cấu hình trọng số sổ điểm kèm xem trước chênh lệch điểm tổng kết trước khi lưu, nhập hàng loạt bằng cách dán từ Excel/CSV có báo lỗi từng dòng, và xuất CSV.
- **US-TCH-104 (Danh sách lớp, hồ sơ 360° & mã tham gia/phụ huynh):** Là `Teacher`, tôi muốn xem danh sách học viên theo trạng thái (đang học/bảo lưu/nghỉ/chờ), mở hồ sơ 360° giới hạn trong các lớp tôi dạy (không hiển thị học phí), và tạo/thu hồi mã tham gia lớp cùng mã liên kết phụ huynh.
- **US-TCH-105 (Can thiệp bài thi từ thống kê):** Là `Teacher`, từ bảng thống kê kỳ thi tôi muốn mở ngay bài làm của từng học viên (`/student/attempts/:id/result`), điều chỉnh điểm (bắt buộc lý do + xem lịch sử can thiệp) và gắn/bỏ cờ xem xét (`review-flag`).
- **US-TCH-106 (Hàng đợi duyệt xin nghỉ & Sổ liên lạc):** Là `Teacher`, tôi muốn duyệt/từ chối đơn xin nghỉ của học viên trong lớp mình kèm lý do (tự động gửi thông báo) và ghi sổ liên lạc cho phụ huynh ngay tại `/teacher/communications`.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập | Rate Limit | Mô tả |
| --- | --- | --- | --- |
| `GET /api/v1/sessions/{sessionId}/attendance` | `TeacherOrAdmin` (siết theo lớp/buổi của GV) | `api-default` | Lấy bảng điểm danh buổi học (danh sách lớp gộp bản ghi đã chấm + trạng thái khóa sửa ADR-052). |
| `PUT /api/v1/sessions/{sessionId}/attendance` | `TeacherOrAdmin` (siết theo lớp/buổi của GV) | `api-default` | Lưu điểm danh; quá hạn 7 ngày bắt buộc `lateEditReason` (`422 ATTENDANCE_EDIT_LOCKED`), gửi thông báo phụ huynh nếu vắng. |
| `POST /api/v1/sessions/{sessionId}/attendance/unlock` | `AdminOnly` | `api-default` | Admin mở khóa tạm thời quyền sửa điểm danh buổi đã quá hạn (1–168 giờ). |
| `GET /api/v1/classes/{classId}/attendance/history` | `TeacherOrAdmin` (siết theo lớp GV) | `api-default` | Lịch sử điểm danh theo buổi và tỷ lệ chuyên cần của từng học viên trong lớp. |
| `GET /api/v1/classes/{classId}/grades` | `TeacherOrAdmin` (siết theo lớp GV) | `api-default` | Danh sách điểm thành phần (`ProgressGrade`) của lớp. |
| `PUT /api/v1/classes/{classId}/grades/{gradeId}` | `TeacherOrAdmin` (chủ lớp/Admin) | `api-default` | Sửa điểm thành phần (kiểm tra `0..MaxScore`, ghi `AuditLog`). |
| `POST /api/v1/classes/{classId}/grades/batch` | `TeacherOrAdmin` (chủ lớp/Admin) | `api-default` | Nhập hàng loạt điểm thành phần (tối đa 200 dòng/lần, kiểm tra ghi danh). |
| *(Siết phạm vi các API có sẵn)* | `TeacherOrAdmin` | `api-default` | Siết scoping `TeacherId` từ JWT trên `GET /classes`, `GET /sessions`, `GET /exams`, `GET /classes/{id}/enrollments`, `GET /students/{id}/profile`, `GET/PUT /classes/{id}/gradebook`, `GET /classes/leave-requests`, `resolve`, `discussions/{id}/moderate`, `grading/queue`, `appeals`, `attempts/flagged`. `GET /questions` giữ dùng chung toàn trung tâm ở Phase 1. |

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Khóa sửa điểm danh sau 7 ngày & bảo toàn bảng lương (ADR-052):**
   - *Given* buổi học kết thúc cách đây 8 ngày và `Tenant.AttendanceEditWindowDays = 7`
   - *When* `Teacher` gọi `PUT /sessions/{id}/attendance` không có `lateEditReason`
   - *Then* trả về `422` với `errorCode = "ATTENDANCE_EDIT_LOCKED"`; khi gửi kèm `lateEditReason` (hoặc Admin mở khóa) thì lưu thành công, ghi `AuditLog`, và `ClassSession.Status` không bị thay đổi.
2. **Cô lập dữ liệu giữa các giáo viên (IDOR):**
   - *Given* Giáo viên A sở hữu Lớp 1, Giáo viên B sở hữu Lớp 2 trong cùng tenant
   - *When* Giáo viên B gọi `GET /classes`, `GET /sessions`, `GET /classes/{class1}/enrollments`, `GET /students/{studentOfClass1}/profile` hoặc `POST /classes/leave-requests/{req1}/resolve`
   - *Then* danh sách chỉ trả về dữ liệu của Lớp 2, và truy cập trực tiếp tài nguyên Lớp 1 trả về `403 Forbidden`.
3. **Thông báo phụ huynh khi vắng mặt:**
   - *Given* `Tenant.NotifyParentsOnAbsence = true` và học viên có liên kết phụ huynh
   - *When* Giáo viên lưu điểm danh chuyển trạng thái học viên sang `Absent`
   - *Then* hệ thống tạo `Notification` thông báo vắng mặt cho phụ huynh liên kết.
4. **Mobile-first 375px & Tự lưu nháp:**
   - *Given* `Teacher` mở `/teacher/attendance` trên màn hình 375px
   - *When* chạm đổi trạng thái học viên nhưng tải lại trang trước khi bấm Lưu
   - *Then* không tràn ngang và bản nháp được khôi phục tự động từ `localStorage`.

## 4. Ảnh hưởng dữ liệu, Vai trò khác & Migration (Additive-only)

- **Migration:** `AddTeacherPortalPhase1AttendanceLock` (additive-only):
  - `Tenants`: thêm `AttendanceEditWindowDays` (`int`, default `7`), `NotifyParentsOnAbsence` (`bool`, default `true`).
  - `ClassSessions`: thêm `AttendanceUnlockedUntil` (`timestamptz?`), `AttendanceUnlockedByAdminId` (`uuid?`).
  - `AttendanceRecords`: thêm `LateEditReason` (`varchar(500)?`), bật `IAuditLogged`.
- **ADR liên quan:** [ADR-052](../DECISIONS.md#adr-052-khóa-sửa-điểm-danh-theo-thời-hạn--tách-biệt-với-bảng-lương-teacher-portal-phase-1).
- **Phân gói (Entitlement):** Toàn bộ tính năng Phase 1 thuộc gói **Free** (`lms.core` / `exam.core`).
- **Chạm tối thiểu vai trò khác:**
  - `Admin`: thêm endpoint `POST /api/v1/sessions/{sessionId}/attendance/unlock` (`AdminOnly`) và prop tùy chọn `hideInvoices?: boolean` (mặc định `false`) trên `StudentProfileDrawer.tsx` để giữ nguyên 100% hành vi Admin.
  - `Parent`: nhận thông báo in-app tự động khi học viên bị đánh dấu vắng mặt (nếu `NotifyParentsOnAbsence = true`).
- **Kiểm thử tự động:** `TeacherPortalPhase1Tests` (`tests/VinaExam.UnitTests/Application/TeacherPortal/TeacherPortalPhase1Tests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
