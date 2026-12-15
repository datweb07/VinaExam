# Tính năng: Cổng Học viên (Student Portal) - Phase 5 (Chiều sâu LMS & Tự phục vụ)

> **English Summary:** Delivers full LMS depth and self-service workflows for Students: cross-class Assignments (`/student/assignments`) with resubmission before grading, cross-class Materials (`/student/materials`) with personal completion & favorites, moderated Class Q&A discussions, Leave/Makeup & Open-Class/Hold/Transfer self-service requests with minimal staff approval queues + notifications, and SHA-256 anonymous class feedback surveys.

## 1. User Stories

- **US-STU-501 (Bài tập tập trung & nộp lại):** Là `Student`, tôi muốn xem toàn bộ bài tập các lớp kèm trạng thái, hạn nộp, điểm và nhận xét của giáo viên, và có thể nộp lại khi bài chưa chấm và còn hạn.
- **US-STU-502 (Tài liệu & tiến độ cá nhân):** Là `Student`, tôi muốn tìm kiếm, lọc tài liệu theo lớp/loại/yêu thích và đánh dấu "Đã học xong" để theo dõi tiến độ tự học.
- **US-STU-503 (Hỏi đáp có kiểm duyệt):** Là `Student`, tôi muốn hỏi đáp theo lớp (không lộ email/SĐT cá nhân) và báo cáo nội dung không phù hợp để giáo viên kiểm duyệt.
- **US-STU-504 (Xin nghỉ & Ghi danh tự phục vụ):** Là `Student`, tôi muốn gửi yêu cầu xin nghỉ/đổi buổi, xem danh mục lớp mở, gửi yêu cầu ghi danh/bảo lưu/chuyển lớp và nhận thông báo khi giáo viên/admin duyệt.
- **US-STU-505 (Đánh giá ẩn danh):** Là `Student`, tôi muốn gửi đánh giá 1–5 sao ẩn danh cho lớp học mà không bị lộ danh tính.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập | Rate Limit | Mô tả |
| --- | --- | --- | --- |
| `GET /api/v1/students/me/assignments` | `StudentOnly` | `api-default` | Tổng hợp bài tập tất cả lớp của học viên. |
| `POST /api/v1/assignments/{id}/submissions` | `StudentOnly` | `api-default` | Nộp mới hoặc **nộp lại** (khi chưa chấm và còn hạn/cho phép nộp trễ). |
| `GET /api/v1/students/me/materials` & `PUT .../progress` | `StudentOnly` | `api-default` | Tài liệu các lớp + đánh dấu đã học xong / yêu thích. |
| `GET/POST /api/v1/classes/{id}/discussions`, `POST .../report` | `[Authorize]` | `api-default` | Hỏi đáp lớp (kiểm tra enrollment cho Student) & báo cáo nội dung. |
| `POST /api/v1/classes/discussions/{postId}/moderate` | `TeacherOrAdmin` | `api-default` | Ẩn/hiện bài đăng vi phạm. |
| `GET/POST /api/v1/students/me/leave-requests` | `StudentOnly` | `api-default` | Học viên gửi & xem trạng thái xin nghỉ/đổi buổi. |
| `GET /api/v1/classes/leave-requests`, `POST .../resolve` | `TeacherOrAdmin` | `api-default` | Hàng đợi duyệt xin nghỉ tối thiểu cho giáo viên/admin + gửi `Notification`. |
| `GET /api/v1/students/me/open-classes`, `GET/POST .../enrollment-requests` | `StudentOnly` | `api-default` | Danh mục lớp mở & gửi yêu cầu ghi danh/bảo lưu/chuyển lớp. |
| `GET /api/v1/classes/enrollment-requests`, `POST .../resolve` | `AdminOnly` | `api-default` | Hàng đợi duyệt ghi danh/bảo lưu/chuyển lớp tối thiểu cho admin + gửi `Notification`. |
| `POST /api/v1/students/me/classes/{id}/feedback` | `StudentOnly` | `api-default` | Khảo sát 1–5 sao ẩn danh (SHA-256 chống gửi trùng). |

## 3. Ảnh hưởng dữ liệu, Vai trò khác & Migration

- **Migration (Additive-only):** `AddStudentPortalPhase5LmsSelfService` (5 bảng `ITenantEntity`: `StudentMaterialProgresses`, `ClassDiscussionPosts`, `StudentLeaveRequests`, `StudentEnrollmentRequests`, `ClassFeedbackSurveys`).
- **Chạm tối thiểu vai trò Teacher/Admin (nêu rõ):** Thêm các endpoint hàng đợi duyệt tối thiểu trên `LmsLearningController` (`moderate`, `leave-requests` + `resolve` cho `TeacherOrAdmin`; `enrollment-requests` + `resolve` cho `AdminOnly`) và nút ẩn/hiện kiểm duyệt trong tab Hỏi đáp của `ClassWorkspacePage`. Không đổi Landing, Platform Admin, Parent.
- **ADR:** [ADR-051](../DECISIONS.md#adr-051-chiều-sâu-lms-học-viên-kiểm-duyệt-hỏi-đáp-hàng-đợi-duyệt-xin-nghỉghi-danh--khảo-sát-ẩn-danh-sha-256-student-portal-phase-5).
- **Kiểm thử tự động:** `StudentLmsSelfServiceTests` (`tests/VinaExam.UnitTests/StudentLmsSelfServiceTests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
