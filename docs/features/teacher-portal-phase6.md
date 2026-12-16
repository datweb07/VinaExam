# Tính năng: Cổng Giáo viên (Teacher Portal) - Phase 6 (Học viên, Liên lạc & Báo cáo lớp)

> **English Summary:** Delivers real-data at-risk student detection with configurable per-class thresholds, strictly author-only pedagogical private notes (ADR-056 — hidden from Students, Parents, other Teachers, and Admins), batch contact book messaging with template variables, targeted class notifications with recipient preview and anti-spam cap, and Pro-tier (`certificates.pdf`) branded student report cards with draft-to-publish batch approval and print/PDF export. Consistent with ADR-051 minor safety, free 1-1 messaging is intentionally omitted.

## 1. User Stories

- **US-TCH-601 (Học viên cần chú ý):** Là `Teacher`, tôi muốn phát hiện sớm học viên vắng nhiều/vắng liên tiếp, điểm giảm dưới ngưỡng hoặc thiếu bài tập theo ngưỡng cấu hình từng lớp, xếp theo mức độ kèm lý do cụ thể và hành động nhanh (xem hồ sơ 360°, ghi chú riêng, ghi sổ liên lạc), tuyệt đối không gắn nhãn tiêu cực hiển thị cho học viên/phụ huynh.
- **US-TCH-602 (Ghi chú riêng của giáo viên - ADR-056):** Là `Teacher`, tôi muốn ghi chú sư phạm riêng tư về học viên mà chỉ duy nhất bản thân tôi đọc/sửa/xóa được (tách bạch hoàn toàn với Sổ liên lạc; khóa cứng cả với Student, Parent, giáo viên khác và Admin).
- **US-TCH-603 (Sổ liên lạc hàng loạt & Thông báo theo nhóm):** Là `Teacher`, tôi muốn gửi nhận xét sổ liên lạc hàng loạt theo mẫu có biến (`{{studentName}}`, `{{className}}`) và gửi thông báo theo nhóm đối tượng (cả lớp, vắng buổi gần nhất, chưa nộp bài, điểm dưới ngưỡng) có xem trước danh sách người nhận và giới hạn chống spam.
- **US-TCH-604 (Phiếu điểm & Nhận xét học viên - gói Pro `certificates.pdf`):** Là `Teacher` thuộc gói Pro trở lên, tôi muốn tự động tạo nháp phiếu điểm tổng hợp theo trọng số + chuyên cần cho cả lớp, biên tập nhận xét, duyệt công bố hàng loạt cho học viên/phụ huynh và in/xuất PDF có thương hiệu trung tâm.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập & Gói | Rate Limit | Mô tả |
| --- | --- | --- | --- |
| `GET /api/v1/teachers/me/at-risk-students?classGroupId=` | `TeacherOrAdmin` (Free, siết lớp GV) | `api-default` | Danh sách học viên cần chú ý từ dữ liệu thật kèm lý do và mức độ (`High`/`Medium`/`Low`). |
| `PUT /api/v1/teachers/me/classes/{id}/at-risk-thresholds` | `TeacherOrAdmin` (Free, chủ lớp) | `api-default` | Cấu hình ngưỡng cảnh báo vắng (`1..30`) và điểm tối thiểu (`0..10`) cho lớp. |
| `GET/POST/PUT/DELETE /api/v1/teachers/me/private-notes[/{id}]` | `TeacherOrAdmin` (**ADR-056: chỉ chính tác giả**) | `api-default` | Ghi chú riêng tư của giáo viên; mọi truy vấn khóa cứng `AuthorTeacherId == callerId`. |
| `POST /api/v1/teachers/me/classes/{id}/contact-book/batch` | `TeacherOrAdmin` (Free, chủ lớp) | `api-default` | Ghi sổ liên lạc hàng loạt theo mẫu có biến `{{studentName}}`, `{{className}}` + thông báo phụ huynh. |
| `GET .../targeted-notifications/preview`, `POST .../targeted-notifications` | `TeacherOrAdmin` (Free, chủ lớp) | `api-default` | Xem trước & gửi thông báo theo nhóm đối tượng (`All`, `AbsentLastSession`, `MissingAssignments`, `LowScore`), trần chống spam 100 người nhận/lượt. |
| `GET/POST .../report-cards`, `POST .../generate`, `PUT .../remark`, `POST .../publish` | `TeacherOrAdmin` + **Pro (`certificates.pdf`)** | `api-default` | Tạo nháp, sửa nhận xét, duyệt công bố hàng loạt phiếu điểm/nhận xét và thông báo học viên + phụ huynh. |

## 3. Ảnh hưởng dữ liệu, Vai trò khác & Migration (Additive-only)

- **Migration:** `20261216032719_AddTeacherPortalPhase6StudentsAndReportCards` + file SQL idempotent sẵn sàng cho Supabase tại [`docs/migrations/teacher-portal-phase6-students-reportcards.sql`](../migrations/teacher-portal-phase6-students-reportcards.sql):
  - Thêm 2 bảng `ITenantEntity`: `TeacherPrivateNotes`, `StudentReportCards`.
  - Thêm 2 cột additive trên `ClassGroups`: `AtRiskAbsenceThreshold` (`DEFAULT 3`), `AtRiskMinScore10` (`DEFAULT 5.0`).
- **ADR liên quan:** [ADR-056](../DECISIONS.md) (Ghi chú riêng khóa cứng theo tác giả) và [ADR-051](../DECISIONS.md) (Không mở nhắn tin 1–1 tự do để bảo vệ trẻ vị thành niên).
- **Ảnh hưởng vai trò khác:** Không lộ nhãn cảnh báo hay ghi chú riêng cho `Student`/`Parent`/`Admin`; `Student` và `Parent` chỉ nhận thông báo khi giáo viên gửi Sổ liên lạc / Thông báo lớp / Công bố Phiếu điểm.
- **Kiểm thử tự động:** `TeacherPortalPhase6Tests`, `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, CI Release build (`0 warnings / 0 errors`), `npm run build`, `npm test`.
