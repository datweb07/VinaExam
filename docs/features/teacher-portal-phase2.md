# Tính năng: Cổng Giáo viên (Teacher Portal) - Phase 2 (Dashboard "Hôm nay" thật)

> **English Summary:** Replaces the static 4-counter Teacher dashboard with a real operational "Today" command center powered by `GET /api/v1/teachers/me/dashboard` (strictly scoped to the authenticated teacher's JWT via `TeacherScopeHelper` with 30-second tenant-scoped `ICacheService` caching). Surfaces today's teaching sessions with 1-tap attendance links, unmarked past sessions, essay & assignment grading queues (counts + oldest pending timestamp), appeals, flagged anti-cheat attempts, pending leave requests, open question issues, live & upcoming exams, and per-class operational snapshots using real data and honest empty states.

## 1. User Stories

- **US-TCH-201 (Việc cần làm trong ngày):** Là `Teacher`, ngay khi mở `/teacher` tôi muốn thấy danh sách buổi dạy hôm nay kèm nút điểm danh nhanh, các buổi quá khứ gần đây bị quên điểm danh, và tổng hợp toàn bộ hàng đợi cần xử lý (bài tự luận/bài tập chờ chấm + bài cũ nhất, kháng nghị, bài nghi gian lận, đơn xin nghỉ, báo lỗi câu hỏi).
- **US-TCH-202 (Theo dõi kỳ thi trực tiếp & sắp tới):** Là `Teacher`, tôi muốn thấy ngay kỳ thi đang diễn ra (số thí sinh đang thi / đã nộp + đường dẫn sang Giám sát trực tiếp) và các kỳ thi sắp mở trong 7 ngày tới.
- **US-TCH-203 (Ảnh chụp nhanh từng lớp):** Là `Teacher`, tôi muốn nhìn nhanh tình trạng từng lớp mình phụ trách (sĩ số đang học, điểm trung bình 30 ngày gần đây, tỷ lệ chuyên cần, tỷ lệ nộp bài tập, và số học viên cần chú ý) để kịp thời hỗ trợ.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập | Rate Limit Policy | Mô tả |
| --- | --- | --- | --- |
| `GET /api/v1/teachers/me/dashboard` | `TeacherOrAdmin` (`401` anonymous, `403` Student/Parent) | `api-default` | Trả về `TeacherDashboardDto` tổng hợp toàn bộ số liệu vận hành trong ngày của giáo viên từ JWT `teacherId` (hoặc toàn tenant đối với `Admin`), cache 30 giây tại khóa `t:{tenantId:N}:teacher-dashboard:{userId:N}`. |

### Nguyên tắc riêng tư, hiệu năng & cô lập
- Danh tính lấy duy nhất từ `ICurrentUser.UserId` (JWT), không nhận `teacherId` từ query/body.
- Mọi tập dữ liệu lọc qua `TeacherScopeHelper` (lớp mình dạy / dạy thay, đề mình tạo / gán lớp mình, báo lỗi câu hỏi của mình / đề mình).
- Toàn bộ ảnh chụp nhanh lớp (`BuildClassSnapshotsAsync`) sử dụng truy vấn gộp theo `classIds` (0 truy vấn N+1).
- Khóa cache theo chuẩn ADR-027 (`CacheKeys.TeacherDashboard(tenantId, userId)`) bảo đảm không bao giờ lẫn cache giữa các tenant hoặc giữa 2 giáo viên trong cùng tenant.

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Cô lập dữ liệu & cache giữa các giáo viên:**
   - *Given* Giáo viên A và Giáo viên B thuộc cùng 1 tenant, mỗi người có khóa cache riêng `t:{tenantId}:teacher-dashboard:{userId}`
   - *When* Giáo viên A và B cùng gọi `GET /api/v1/teachers/me/dashboard`
   - *Then* mỗi giáo viên chỉ nhận buổi dạy, hàng đợi chấm bài, kỳ thi và ảnh chụp lớp thuộc phạm vi của mình.
2. **Số liệu thật & trạng thái trống trung thực:**
   - *Given* Giáo viên mới chưa có buổi dạy hôm nay hoặc chưa có điểm/bài nộp
   - *When* mở `/teacher`
   - *Then* các chỉ số chưa có dữ liệu hiển thị `—` và các khối rỗng hiển thị `EmptyState` kèm nút hành động gợi ý (Xem lịch dạy / Tạo đề thi / Không gian lớp).
3. **Mobile-first 375px & WCAG AA:**
   - *Given* `Teacher` mở `/teacher` trên màn hình 375px ở cả Light và Dark mode
   - *When* thao tác điểm danh buổi hôm nay hoặc xem hàng đợi
   - *Then* không tràn ngang, tối đa 1 nút `variant="accent"`, đạt chuẩn tương phản WCAG AA.

## 4. Ảnh hưởng dữ liệu, Vai trò khác & Migration

- **Migration:** Không có (0 migration, chỉ đọc tổng hợp từ các bảng hiện có).
- **Phân gói (Entitlement):** Thuộc gói **Free** (`lms.core` / `exam.core`).
- **Ảnh hưởng vai trò khác:** Không chạm Landing, Platform Admin, Admin, Student, Parent.
- **Kiểm thử tự động:** `TeacherPortalPhase2Tests` (`tests/VinaExam.UnitTests/Application/TeacherPortal/TeacherPortalPhase2Tests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
