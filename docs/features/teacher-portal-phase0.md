# Tính năng: Cổng Giáo viên (Teacher Portal) - Phase 0 (Điều hướng & Khung)

> **English Summary:** Replaces the flat Teacher sidebar with a 6-group collapsible navigation shell (`Overview`, `My Classes`, `Assessments`, `Students`, `Reports`, `Tools & Account`), adds a mobile-first bottom navigation bar (`Today`, `Classes`, `Grading`, `Exams`, `More`), introduces a strictly teacher-scoped live badge endpoint (`GET /api/v1/teachers/me/nav-badges`), and decomposes the three largest teacher/shared pages (`TeacherExamsPage`, `TeacherQuestionsPage`, `ClassWorkspacePage`) into modular `pages/teacher/<module>/` folders with zero behavioral changes.

## 1. User Stories

- **US-TCH-001 (Điều hướng gom nhóm):** Là `Teacher`, tôi muốn thanh điều hướng bên trái được gom thành 6 nhóm rõ ràng (*Tổng quan*, *Lớp của tôi*, *Thi cử*, *Học viên*, *Báo cáo*, *Công cụ & Tài khoản*) với trạng thái thu gọn được lưu lại, để nhanh chóng chuyển giữa lịch dạy, điểm danh, sổ điểm, ngân hàng câu hỏi, đề thi và chấm bài.
- **US-TCH-002 (Huy hiệu số trực tiếp):** Là `Teacher`, tôi muốn nhìn thấy ngay số lượng bài chờ chấm, kháng nghị, bài nghi gian lận, đơn xin nghỉ chờ duyệt và báo lỗi câu hỏi mở ngay trên thanh điều hướng — chỉ tính trên lớp/đề/câu hỏi thuộc phạm vi của tôi.
- **US-TCH-003 (Điều hướng di động 375px):** Là `Teacher` sử dụng điện thoại tại lớp học, tôi muốn có thanh điều hướng dưới (bottom nav) với 5 mục (*Hôm nay*, *Lớp*, *Chấm bài*, *Thi*, *Thêm*) để thao tác một tay nhanh chóng mà không bị tràn ngang.
- **US-TCH-004 (Kiến trúc module hóa):** Là đội ngũ phát triển, tôi muốn tách `TeacherExamsPage` (1.596 dòng), `TeacherQuestionsPage` (1.154 dòng) và `ClassWorkspacePage` (684 dòng) thành các thư mục module nhỏ (`pages/teacher/exams/`, `pages/teacher/questions/`, `pages/teacher/workspace/`) giữ nguyên 100% hành vi và route cũ để sẵn sàng mở rộng ở Phase 1–7.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập | Rate Limit Policy | Mô tả |
| --- | --- | --- | --- |
| `GET /api/v1/teachers/me/nav-badges` | `TeacherOrAdmin` (`401` anonymous, `403` Student/Parent) | `api-default` | Trả về bộ đếm riêng cho giáo viên từ JWT `teacherId` (hoặc toàn tenant với `Admin`): `pendingGradingCount`, `pendingAppealsCount`, `flaggedAttemptsCount`, `pendingLeaveRequestsCount`, `openQuestionIssuesCount`. |

### Nguyên tắc riêng tư & bảo mật
- `GetTeacherNavBadgesQueryHandler` lấy danh tính duy nhất từ `ICurrentUser.UserId` (JWT), không nhận `teacherId` từ client.
- `TeacherScopeHelper` tập trung hóa phạm vi dữ liệu của `Teacher`:
  - Lớp thuộc phạm vi: `ClassGroup.TeacherId == teacherId` hoặc `ClassSession` có `TeacherId == teacherId || SubstituteTeacherId == teacherId`.
  - Đề thi thuộc phạm vi: `Exam.CreatedByTeacherId == teacherId` hoặc đề gán cho lớp thuộc phạm vi (`AssignedClassGroupId` / `ExamAssignments`).
  - Báo lỗi câu hỏi: gắn với đề thi thuộc phạm vi hoặc câu hỏi do giáo viên đó tạo (`Question.CreatedBy == teacherId`).
- Mọi truy vấn chạy qua Global Query Filter `TenantId` + `IsDeleted` của `AppDbContext`.

### Cấu trúc điều hướng Teacher (giữ nguyên toàn bộ route cũ)
- **Tổng quan:** Hôm nay (`/teacher`)
- **Lớp của tôi:** Lớp học (`/classes/workspace`), Lịch dạy (`/teacher/schedule`), Điểm danh (`/teacher/attendance`), Sổ điểm (`/teacher/gradebook`), Bài tập (`/teacher/assignments`), Sổ đầu bài (`/teacher/logbook`)
- **Thi cử:** Ngân hàng câu hỏi (`/teacher/questions` — huy hiệu báo lỗi câu hỏi), Đề thi (`/teacher/exams`), Chấm bài & kháng nghị (`/teacher/grading` — huy hiệu tổng bài chờ chấm + kháng nghị + bài nghi gian lận)
- **Học viên:** Danh sách & hồ sơ (`/teacher/students`), Cần chú ý (`/teacher/at-risk`), Liên lạc (`/teacher/communications` — huy hiệu đơn xin nghỉ chờ duyệt)
- **Báo cáo:** Phân tích giảng dạy (`/teacher/analytics`)
- **Công cụ & Tài khoản:** Trợ lý AI (`/ai` — kiểm tra quyền gói Max `ai.question_gen` / `ai.essay_assist`), Tài khoản (`/profile`)

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Phân quyền & phạm vi endpoint huy hiệu:**
   - *Given* người dùng là `Student`, `Parent` hoặc chưa đăng nhập
   - *When* gọi `GET /api/v1/teachers/me/nav-badges`
   - *Then* trả về `401 Unauthorized` hoặc `403 Forbidden`.
2. **Cô lập dữ liệu giữa các giáo viên (IDOR):**
   - *Given* Giáo viên A sở hữu lớp/đề có bài chờ chấm và đơn xin nghỉ; Giáo viên B không được phân lớp/đề đó trong cùng tenant
   - *When* Giáo viên B gọi `GET /api/v1/teachers/me/nav-badges`
   - *Then* các bộ đếm của Giáo viên B không bao gồm dữ liệu của Giáo viên A.
3. **Tương thích ngược khi tách module:**
   - *Given* `Teacher` hoặc `Admin` mở `/teacher/exams`, `/teacher/questions`, `/classes/workspace`
   - *When* sử dụng mọi chức năng hiện có (ma trận đề, giám sát trực tiếp, can thiệp, chấm lại, công bố kết quả, ngân hàng câu hỏi, hỏi đáp lớp)
   - *Then* hành vi giữ nguyên 100%, không lỗi biên dịch hay mất tính năng.
4. **Mobile-first 375px:**
   - *Given* `Teacher` mở ứng dụng trên màn hình `< lg`
   - *When* di chuyển giữa các màn hình
   - *Then* thanh điều hướng dưới hiển thị 5 mục (*Hôm nay*, *Lớp*, *Chấm bài*, *Thi*, *Thêm*) kèm huy hiệu số, vùng nội dung có đệm đáy tránh bị che khuất.

## 4. Ảnh hưởng dữ liệu & Migration

- **Migration:** Không thêm bảng hoặc cột mới (0 migration).
- **Entitlement:** Kiểm tra `ai.question_gen` / `ai.essay_assist` (gói Max) để hiển thị trạng thái khóa trên mục Trợ lý AI ở sidebar.
- **Dữ liệu cũ & Vai trò khác:** Không ảnh hưởng dữ liệu cũ; không thay đổi Landing, Platform Admin, Admin, Student, Parent (chỉ tách nội bộ `ClassWorkspacePage` dùng chung nhưng giữ nguyên toàn bộ prop/hành vi cho cả Admin/Teacher/Student).
- **Kiểm thử tự động:** `TeacherPortalPhase0Tests` (`tests/VinaExam.UnitTests/Application/TeacherPortal/TeacherPortalPhase0Tests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
