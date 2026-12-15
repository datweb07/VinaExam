# Tính năng: Cổng Giáo viên (Teacher Portal) - Phase 4 (Dạy học trong lớp - LMS)

> **English Summary:** Completes daily classroom LMS operations for Teachers: full edit/archive/delete & cross-class content cloning for announcements, materials, and assignments; session logbooks ("Sổ đầu bài") linked to attendance with student-visible homework toggle and printable PDF view; Pro-tier structured Lesson Plans (`lms.lesson_plans`) compared against actual `session-progress`; teacher leave/reschedule requests with a minimal Admin approval queue; and ADR-053 read-only "My Teaching Hours" separated from `AdminOnly` payroll with zero pay-rate/salary exposure.

## 1. User Stories

- **US-TCH-401 (Quản lý & sao chép nội dung lớp):** Là `Teacher`, tôi muốn sửa, lưu trữ hoặc xóa thông báo, tài liệu, bài tập trong lớp của mình (kèm thứ tự, hẹn giờ, ngày mở), và sao chép nhanh bộ học liệu/bài tập từ lớp khác hoặc học kỳ trước.
- **US-TCH-402 (Sổ đầu bài / Nhật ký buổi học):** Là `Teacher`, sau mỗi buổi dạy tôi muốn ghi lại chủ đề, nội dung đã dạy, bài tập về nhà, nhận xét chung kèm danh sách học viên vắng tự động từ điểm danh, in/xuất PDF để đối chiếu với Admin, và chọn bật chia sẻ nội dung/bài tập về nhà cho học viên.
- **US-TCH-403 (Kế hoạch bài giảng & giáo trình - gói Pro):** Là `Teacher` thuộc gói Pro (`lms.lesson_plans`), tôi muốn xây dựng khung chương trình theo buổi học, gắn tài liệu/bài tập, đánh dấu hoàn thành và đối chiếu tiến độ với số buổi đã dạy thực tế.
- **US-TCH-404 (Xin nghỉ / Đổi lịch dạy):** Là `Teacher`, tôi muốn gửi đơn xin nghỉ (đề xuất giáo viên dạy thay) hoặc đổi lịch (đề xuất buổi dạy bù) để Admin duyệt và nhận thông báo kết quả tự động.
- **US-TCH-405 (Giờ dạy của tôi - ADR-053):** Là `Teacher`, tôi muốn xem chỉ đọc tổng số buổi và tổng số giờ dạy hàng tháng của chính mình (Thường / Dạy thay / Dạy bù) lấy từ cùng nguồn dữ liệu với bảng lương, không lộ đơn giá hay tiền lương.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập & Gói | Rate Limit | Mô tả |
| --- | --- | --- | --- |
| `PUT/DELETE /api/v1/announcements/{id}`, `POST .../archive` | `TeacherOrAdmin` (Free, chủ lớp) | `api-default` | Sửa, lưu trữ, xóa mềm thông báo lớp. |
| `PUT/DELETE /api/v1/materials/{id}`, `POST .../archive` | `TeacherOrAdmin` (Free, chủ lớp) | `api-default` | Sửa, lưu trữ, xóa mềm tài liệu lớp (kèm thứ tự & ngày mở). |
| `PUT/DELETE /api/v1/assignments/{id}`, `POST .../archive` | `TeacherOrAdmin` (Free, chủ lớp) | `api-default` | Sửa nội dung, lưu trữ, xóa mềm bài tập lớp. |
| `POST /api/v1/classes/{id}/clone-content` | `TeacherOrAdmin` (Free, truy cập cả 2 lớp) | `api-default` | Sao chép thông báo, tài liệu, bài tập, giáo trình từ lớp nguồn sang lớp đích. |
| `GET /api/v1/classes/{id}/logbook`, `PUT /api/v1/sessions/{id}/logbook` | `[Authorize]` (xem) / `TeacherOrAdmin` (ghi) | `api-default` | Sổ đầu bài liên kết điểm danh; `Student` chỉ thấy buổi bật `ShareHomeworkWithStudents` và bị ẩn nhận xét chung + danh sách vắng. |
| `GET/POST/PUT/DELETE /api/v1/classes/{id}/lesson-plan`, `POST /api/v1/lesson-plan/{id}/toggle-completed` | `TeacherOrAdmin` + **Pro (`lms.lesson_plans`)** | `api-default` | Quản lý khung chương trình & theo dõi tiến độ theo buổi. |
| `GET/POST /api/v1/teachers/me/schedule-requests` | `TeacherOrAdmin` (Free) | `api-default` | Giáo viên xem & gửi đơn xin nghỉ/đổi lịch dạy; tự thông báo Admin. |
| `GET /api/v1/teachers/me/schedule-requests/admin`, `POST .../resolve` | **`AdminOnly`** | `api-default` | Hàng đợi duyệt tối thiểu cho Admin; khi duyệt tự gán dạy thay hoặc tạo buổi dạy bù + hủy buổi cũ. |
| `GET /api/v1/teachers/me/teaching-hours?year=&month=` | `TeacherOrAdmin` (Free, **ADR-053**) | `api-default` | Chỉ đọc số buổi (Thường/Dạy thay/Dạy bù) và tổng giờ dạy của chính giáo viên từ JWT; **không trả đơn giá/lương**. |

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Giờ dạy của tôi bảo mật lương (ADR-053):**
   - *Given* `Teacher` gọi `GET /api/v1/teachers/me/teaching-hours?year=2026&month=12`
   - *When* phản hồi trả về
   - *Then* chỉ chứa buổi dạy của chính `teacherId` từ JWT (loại trừ buổi `Cancelled`) với số buổi và tổng số giờ, không chứa trường đơn giá hay số tiền; `PayrollController` vẫn giữ `AdminOnly`.
2. **Riêng tư Sổ đầu bài với Học viên:**
   - *Given* giáo viên ghi sổ đầu bài có `GeneralRemarks` (nhận xét nội bộ) và `ShareHomeworkWithStudents = true`
   - *When* `Student` gọi `GET /api/v1/classes/{id}/logbook`
   - *Then* học viên thấy `TopicTaught`, `LessonSummary`, `HomeworkAssigned`, nhưng `GeneralRemarks = null` và `AbsentStudentNames = []`.
3. **Phân gói Pro cho Kế hoạch bài giảng:**
   - *Given* trung tâm đang ở gói Free
   - *When* giáo viên tạo/sửa/đánh dấu mục kế hoạch bài giảng
   - *Then* `IEntitlementService.EnsureFeatureAsync("lms.lesson_plans")` chặn trả `403`.

## 4. Ảnh hưởng dữ liệu, Vai trò khác & Migration (Additive-only)

- **Migration:** `20261215091033_AddTeacherPortalPhase4LmsTeaching` + SQL idempotent cho Supabase tại [`docs/migrations/teacher-portal-phase4-lms-teaching.sql`](../migrations/teacher-portal-phase4-lms-teaching.sql):
  - Thêm 3 bảng `ITenantEntity`: `SessionLogbooks` (unique `(TenantId, ClassSessionId)`), `LessonPlanItems`, `TeacherScheduleRequests`.
  - Thêm cột additive trên `ClassAnnouncements` (`ScheduledPublishAt`, `IsArchived`, `AttachmentsJson`), `LearningMaterials` (`SortOrder`, `UnlockAt`, `IsArchived`, `AttachmentsJson`), `Assignments` (`IsArchived`, `AttachmentsJson`).
- **ADR liên quan:** [ADR-053](../DECISIONS.md#adr-053-giờ-dạy-của-tôi-chỉ-đọc-tách-biệt-khỏi-quyền-bảng-lương-adminonly-teacher-portal-phase-4).
- **Chạm tối thiểu vai trò khác:**
  - `Admin`: thêm tab **"Đề xuất của GV / Teacher Requests"** trong `AdminSchedulePage.tsx` gọi `GET/POST /teachers/me/schedule-requests/admin` (`AdminOnly`) để duyệt đơn xin nghỉ/đổi lịch.
  - `Student`: thêm tab đọc chỉ **Sổ đầu bài & BTVN** trong `ClassWorkspacePage.tsx` (chỉ hiển thị buổi giáo viên bật chia sẻ, không lộ nhận xét nội bộ hay học viên vắng).
- **Kiểm thử tự động:** `TeacherPortalPhase4Tests` (`tests/VinaExam.UnitTests/Application/TeacherPortal/TeacherPortalPhase4Tests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
