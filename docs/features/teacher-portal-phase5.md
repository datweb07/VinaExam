# Tính năng: Cổng Giáo viên (Teacher Portal) - Phase 5 (Ngân hàng Câu hỏi & Đề thi Nâng cao)

> **English Summary:** Upgrades the Question Bank and Exam Manager with folders/collections, ADR-054 explicit sharing scopes (`Private` default for new questions, `Tenant` preserved for legacy), ADR-055 standalone listening audio (`AudioUrl` + `MaxAudioPlays`), duplicate detection & question cloning, bulk `isPracticeEligible` toggle with ADR-050 open-exam warnings, student preview, passage edit/delete UI, CSV import template download, Pro CSV export & review candidates queue (`analytics.item_analysis`), plus Exam calendar, templates library, pre-publish checklist with schedule conflict detection, makeup accommodation preset, and Pro cross-class comparison.

## 1. User Stories

- **US-TCH-501 (Tổ chức & chia sẻ ngân hàng câu hỏi - ADR-054):** Là `Teacher`, tôi muốn phân loại câu hỏi theo thư mục, thẻ, phát hiện câu trùng khi tạo, nhân bản nhanh, và kiểm soát phạm vi chia sẻ (`Private` mặc định khi tạo mới; chuyển sang `Subject`/`Tenant` khi sẵn sàng chia sẻ).
- **US-TCH-502 (Luyện tập an toàn & Đa phương tiện - ADR-055):** Là `Teacher`, tôi muốn bật/tắt hàng loạt `isPracticeEligible` (có cảnh báo nếu câu nằm trong đề thi chưa đóng), xem trước câu hỏi như học viên, gắn âm thanh cho câu nghe lẻ kèm giới hạn lượt nghe (`MaxAudioPlays`, mặc định 2), và sửa/xóa đoạn văn đọc/nghe.
- **US-TCH-503 (Xuất ngân hàng & Câu cần xem lại - gói Pro):** Là `Teacher` thuộc gói Pro (`analytics.item_analysis`), tôi muốn tải file mẫu nhập CSV, xuất ngân hàng câu hỏi ra CSV, và xem danh sách "Câu cần xem lại" (có báo lỗi mở, quá dễ >90% hoặc quá khó <25%).
- **US-TCH-504 (Đề thi nâng cao & So sánh lớp):** Là `Teacher`, tôi muốn xem lịch kỳ thi, tạo đề từ thư viện mẫu (`IsTemplate`), chạy danh sách kiểm tra trước khi xuất bản (tổng điểm, điểm đạt, nguồn câu đã duyệt, xung đột lịch lớp), cấp nhanh lượt thi bù cho học viên vắng, in/xuất báo cáo, và so sánh kết quả ẩn danh giữa các lớp (gói Pro).

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập & Gói | Rate Limit | Mô tả |
| --- | --- | --- | --- |
| `GET/POST/PUT/DELETE /api/v1/questions/folders[/{id}]` | `TeacherOrAdmin` (Free) | `api-default` | Quản lý thư mục câu hỏi cá nhân hoặc chia sẻ. |
| `POST /api/v1/questions/{id}/duplicate` | `TeacherOrAdmin` (Free) | `api-default` | Nhân bản câu hỏi thành bản nháp riêng tư (`Private`). |
| `POST /api/v1/questions/check-duplicates` | `TeacherOrAdmin` (Free) | `api-default` | Phát hiện câu hỏi trùng/tương tự trong cùng môn học. |
| `POST /api/v1/questions/bulk-practice` | `TeacherOrAdmin` (Free) | `api-default` | Bật/tắt `isPracticeEligible` hàng loạt + cảnh báo câu thuộc đề thi chưa đóng (ADR-050). |
| `GET /api/v1/questions/export` | `TeacherOrAdmin` + **Pro (`analytics.item_analysis`)** | `heavy-export` | Xuất ngân hàng câu hỏi khả dụng ra file CSV. |
| `GET /api/v1/questions/review-candidates` | `TeacherOrAdmin` + **Pro (`analytics.item_analysis`)** | `api-default` | Danh sách câu cần xem lại (báo lỗi mở, tỷ lệ đúng <25% hoặc >90%). |
| `GET /api/v1/exams/{id}/prepublish-checklist` | `TeacherOrAdmin` (Free) | `api-default` | Kiểm tra trước khi xuất bản (ma trận, điểm đạt, câu đã duyệt, lớp gán, xung đột lịch). |
| `POST /api/v1/exams/from-template/{templateId}` | `TeacherOrAdmin` (Free) | `api-default` | Tạo đề nháp mới từ đề mẫu (`IsTemplate`). |
| `GET /api/v1/exams/{id}/class-comparison` | `TeacherOrAdmin` + **Pro (`analytics.item_analysis`)** | `api-default` | So sánh điểm TB, cao/thấp nhất, tỷ lệ đạt giữa các lớp (dữ liệu tổng hợp ẩn danh). |

## 3. Ảnh hưởng dữ liệu, Vai trò khác & Migration (Additive-only)

- **Migration:** `20261216024246_AddTeacherPortalPhase5QuestionBankAndExams` + file SQL idempotent cho Supabase tại [`docs/migrations/teacher-portal-phase5-questions-exams.sql`](../migrations/teacher-portal-phase5-questions-exams.sql):
  - Thêm bảng `ITenantEntity`: `QuestionFolders`.
  - Thêm cột additive trên `Questions`: `FolderId?`, `ShareScope` (`DEFAULT 'Tenant'` ở DB cho dữ liệu cũ; câu mới tạo mặc định `Private`), `AudioUrl?`, `MaxAudioPlays` (`DEFAULT 2`).
- **ADR liên quan:** [ADR-054](../DECISIONS.md) (Chia sẻ ngân hàng câu hỏi) & [ADR-055](../DECISIONS.md) (Audio câu nghe lẻ).
- **Ảnh hưởng vai trò khác:** Không thay đổi luồng thi, giám sát trực tiếp, can thiệp, chấm lại hay công bố kết quả hiện có; không chạm Landing, Platform Admin, Admin, Student, Parent.
- **Kiểm thử tự động:** `TeacherPortalPhase5Tests`, `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, CI Release build (`0 warnings / 0 errors`), `npm run build`, `npm test`.
