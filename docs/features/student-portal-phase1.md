# Tính năng: Cổng Học viên (Student Portal) - Phase 1 (Nối UI cho Backend đã có)

> **English Summary:** Wires existing VinaExam backend APIs into dedicated Student UI screens-My Schedule (`/student/schedule` with iCal export and Google/Apple Calendar guide), per-exam attempt summary (`my-summary` with strict `ResultPolicy` enforcement), class session progress and Contact Book acknowledgment in `ClassWorkspacePage`, full paginated Notifications page (`/student/notifications`), and GDPR / Decree 13 self-service personal data export & two-step account anonymization in `ProfilePage`-while tightening student enrollment scoping on `GET /classes` and `GET /sessions`.

## 1. User Stories

- **US-STU-101 (Lịch học & iCal):** Là `Student`, tôi muốn xem lịch học tuần/tháng/danh sách của các lớp mình ghi danh, thấy rõ buổi hủy/dời/dạy bù/dạy thay, phòng học, giáo viên, thẻ "Buổi học kế tiếp" và "Bài thi sắp tới", và tải/đăng ký lịch `.ics` về Google/Apple Calendar.
- **US-STU-102 (Tóm tắt từng bài thi):** Là `Student`, tôi muốn xem ngay trên danh sách bài thi số lần đã làm/còn lại, điểm chính thức (khi chính sách cho phép), trạng thái "Chờ công bố kết quả" (khi chưa được xem), và thời điểm được làm lại khi đang trong thời gian chờ (`CooldownMinutes`).
- **US-STU-103 (Tiến độ lớp & Sổ liên lạc):** Là `Student`, tôi muốn xem tiến độ số buổi đã học của từng lớp và đọc/xác nhận đã đọc nhận xét của giáo viên trong Sổ liên lạc.
- **US-STU-104 (Trang Thông báo đầy đủ):** Là `Student`, tôi muốn xem toàn bộ thông báo có phân trang, lọc chưa đọc và theo loại, đánh dấu đã đọc từng mục hoặc tất cả, và đi thẳng tới mục liên quan.
- **US-STU-105 (Quyền dữ liệu cá nhân):** Là `Student`, tôi muốn tự tải bản sao dữ liệu cá nhân (`JSON`) và có thể yêu cầu ẩn danh tài khoản với cảnh báo rõ hậu quả, quy định lưu trữ kế toán/học vụ và xác nhận hai bước (email + mật khẩu).

## 2. Ma trận phân quyền & Củng cố bảo mật API

| Method & Route | Quyền truy cập | Củng cố ở Phase 1 |
| --- | --- | --- |
| `GET /api/v1/classes` | `[Authorize]` | Khi `Role == Student`, tự động lọc chỉ trả lớp mà học viên đang ghi danh (`Active` hoặc `OnHold`). |
| `GET /api/v1/sessions` | `[Authorize]` | Khi `Role == Student`, tự động lọc theo các lớp học viên đang ghi danh; mở rộng `ClassSessionDto` (additive) thêm `TeacherName`, `Status`, `IsMakeup`, `HasSubstituteTeacher`, `CancelReason`. |
| `GET /api/v1/sessions/ical` | `[Authorize]` | Tải lịch `.ics` RFC 5545 + hướng dẫn Google/Apple Calendar trên `/student/schedule`. |
| `GET /api/v1/exams/{id}/my-summary` | `[Authorize]` | Kiểm tra `exam.AreResultsVisibleToStudent(now)`; khi chưa được phép xem điểm, ẩn `OfficialScore` (`null`), `IsPassed = false` và đặt `ResultsVisible = false`. |
| `GET /api/v1/classes/{id}/session-progress` | `[Authorize]` | Nối vào thanh tiến độ buổi học trong `ClassWorkspacePage`. |
| `GET /api/v1/classes/{id}/contact-book` & `POST /api/v1/contact-book/{entryId}/acknowledge` | `[Authorize]` | Đã lọc theo `studentId` từ token; nối tab Sổ liên lạc và nút xác nhận đã đọc cho Student. |
| `GET /api/v1/notifications`, `POST .../read`, `POST .../read-all` | `[Authorize]` | Nối trang `/student/notifications` đầy đủ. |
| `GET /api/v1/privacy/my-data`, `POST /api/v1/privacy/anonymize-me` | `[Authorize]` | Nối thẻ Quyền riêng tư trong `ProfilePage`. |

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Cô lập lịch học & lớp học (IDOR):**
   - *Given* Học viên chưa ghi danh lớp nào (hoặc chỉ ghi danh lớp A)
   - *When* gọi `GET /api/v1/classes` hoặc `GET /api/v1/sessions`
   - *Then* chỉ trả về lớp/buổi của lớp A, không lộ lớp B của học viên khác.
2. **Tôn trọng `ResultPolicy` trên `my-summary`:**
   - *Given* Kỳ thi có `ResultPolicy = Hidden` (hoặc `AfterExamCloses` khi chưa đóng và chưa công bố)
   - *When* Học viên đã nộp bài và mở `/student/exams` (gọi `GET /api/v1/exams/{id}/my-summary`)
   - *Then* API trả `resultsVisible = false`, `officialScore = null`, và giao diện hiển thị badge "Chờ công bố kết quả", tuyệt đối không lộ điểm.
3. **Sổ liên lạc & xác nhận đã đọc:**
   - *Given* Giáo viên đã ghi nhận xét cho Học viên A trong lớp
   - *When* Học viên A mở tab Sổ liên lạc và bấm "Xác nhận đã đọc"
   - *Then* gọi `POST /api/v1/contact-book/{entryId}/acknowledge` và cập nhật trạng thái đã xác nhận kèm ngày.
4. **Dữ liệu cá nhân & Ẩn danh 2 bước:**
   - *Given* Học viên mở Hồ sơ → Dữ liệu cá nhân & Quyền riêng tư
   - *When* bấm "Tải dữ liệu (JSON)" hoặc mở hộp thoại ẩn danh
   - *Then* tải được file JSON kèm tóm tắt số lượng bản ghi; ẩn danh yêu cầu nhập khớp email + mật khẩu hiện tại và hiển thị rõ thông báo lưu giữ hóa đơn/điểm theo pháp luật.

## 4. Ảnh hưởng dữ liệu & Migration

- **Migration:** Không thêm bảng hoặc cột mới.
- **Tương thích ngược DTO:** Mọi trường mới trên `ClassSessionDto` và `StudentExamSummaryDto` đều là optional parameter có giá trị mặc định ở cuối record.
- **Vai trò khác:** Không thay đổi Landing, Platform Admin, Teacher, Parent (`ScheduleCalendar` nâng cấp additive giữ nguyên hành vi cho `AdminSchedulePage`).
- **Kiểm thử tự động:** `StudentPortalPhase1Tests` (`tests/VinaExam.IntegrationTests/StudentPortalPhase1Tests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
