# Tính năng A1: Vòng đời Kỳ thi (Exam Lifecycle)

> **English Summary:** Full operational exam lifecycle: safe editing (locked once attempts exist), archive/unpublish/duplicate/template workflows, multi-class & per-student assignments (`ExamAssignment`), retake policy (cooldown + Highest/Latest/Average scoring), late-entry cutoff with server-enforced `min(StartedAt + Duration, EndsAt)`, and idempotent 24h/1h exam reminder background worker.

## 1. User Stories
- **US-A1.1 (Sửa/Nhân bản/Lưu trữ):** Là Giáo viên, tôi muốn sửa, hủy xuất bản, lưu trữ hoặc nhân bản kỳ thi (kèm ma trận câu hỏi) để tái sử dụng đề cho nhiều lớp mà không làm hỏng dữ liệu bài thi cũ.
- **US-A1.2 (Gán nhiều đối tượng):** Là Giáo viên/Admin, tôi muốn gán một kỳ thi cho nhiều lớp và/hoặc từng học sinh cụ thể để học sinh chỉ nhìn thấy kỳ thi dành cho mình và nhận thông báo ngay khi được gán.
- **US-A1.3 (Chính sách thi lại):** Là Giáo viên, tôi muốn cấu hình thời gian chờ giữa các lần thi lại (`CooldownMinutes`), cách tính điểm cuối (`Highest` / `Latest` / `Average`), và mở thêm lượt thi cho từng học sinh khi có sự cố.
- **US-A1.4 (Vào muộn):** Là Giáo viên, tôi muốn giới hạn thời gian vào thi trễ tối đa `N` phút sau giờ mở (`StartsAt`) và tự động cắt trần thời gian làm bài tại `EndsAt` để đảm bảo công bằng.
- **US-A1.5 (Nhắc lịch tự động):** Là Học sinh, tôi muốn nhận thông báo trong app và email khi được gán kỳ thi, cũng như nhắc trước 24 giờ và 1 giờ để không bỏ lỡ giờ thi.

## 2. Ma trận phân quyền

| Hành động | SuperAdmin | Admin | Teacher (chủ sở hữu) | Teacher (khác) | Student | Parent |
| --- | --- | --- | --- | --- | --- | --- |
| Xem danh sách kỳ thi | - (platform) | Tất cả | Tất cả trong tenant | Tất cả trong tenant | Chỉ đề đã xuất bản, chưa lưu trữ, được gán | Đề của con |
| Sửa / Hủy xuất bản / Xóa / Lưu trữ | - | Có | Có | Không (403) | Không (403) | Không (403) |
| Nhân bản kỳ thi | - | Có | Có | Có (tạo bản nháp thuộc mình) | Không (403) | Không (403) |
| Gán lớp / học sinh (`ExamAssignment`) | - | Có | Có | Không (403) | Không (403) | Không (403) |
| Xem tổng kết điểm cá nhân (`my-summary`) | - | Có | Có | Có | Có (bài của mình) | Có (bài của con) |

## 3. Tiêu chí chấp nhận (Given / When / Then) & Quy tắc biên

1. **Sửa kỳ thi chưa có attempt:**
   - *Given* kỳ thi ở trạng thái Nháp hoặc Đã xuất bản nhưng `attemptCount == 0`.
   - *When* giáo viên gửi `PUT /api/v1/exams/{id}` đổi `MatrixRules`, `DurationMinutes`, `PassScore`.
   - *Then* cập nhật thành công (`200 OK`), ghi `AuditLog`.
2. **Sửa kỳ thi đã có attempt:**
   - *Given* kỳ thi có `attemptCount >= 1`.
   - *When* giáo viên chỉ đổi trường an toàn (`Title`, `Description`, `EndsAt`, `ResultPolicy`, `ShowCorrectAnswers`, `AccessCode`, `MaxAttempts`, `CooldownMinutes`, `ScoringMethod`, `LateEntryMinutes`, `IsTemplate`).
   - *Then* cập nhật thành công (`200 OK`).
   - *When* giáo viên cố đổi `MatrixRules`, `DurationMinutes`, hoặc `PassScore`.
   - *Then* trả về `422 Unprocessable Entity` với `errorCode = EXAM_LOCKED_BY_ATTEMPTS`.
3. **Xóa vs Lưu trữ:**
   - *Given* kỳ thi đã có attempt.
   - *When* gọi `DELETE /api/v1/exams/{id}` hoặc `POST /api/v1/exams/{id}/unpublish`.
   - *Then* trả `422` (`EXAM_LOCKED_BY_ATTEMPTS`), hướng dẫn dùng `POST /api/v1/exams/{id}/archive`.
4. **Gán nhiều lớp / học sinh:**
   - *Given* kỳ thi được gán cho Lớp A và Học sinh X.
   - *When* Học sinh Y (thuộc Lớp B, không phải X) gọi `GET /api/v1/exams` hoặc `POST /attempts/start`.
   - *Then* Học sinh Y không thấy kỳ thi trong danh sách và bị từ chối `403 Forbidden` nếu gọi thẳng API start.
   - *When* kỳ thi không có bất kỳ `ExamAssignment` nào và `AssignedClassGroupId == null`.
   - *Then* mọi học sinh trong cùng tenant đều thấy và vào thi được (tương thích ngược).
5. **Chính sách thi lại (Cooldown + ScoringMethod):**
   - *Given* `MaxAttempts = 3`, `CooldownMinutes = 30`, học sinh vừa nộp lần 1 lúc `10:00`.
   - *When* học sinh bấm bắt đầu lần 2 lúc `10:15`.
   - *Then* trả `422` (`EXAM_RETAKE_COOLDOWN`) báo rõ còn 15 phút nữa mới được thi lại.
   - *When* học sinh hoàn thành 2 lần với điểm `6.0` và `8.5`:
     - `Highest` → `8.5`, `Latest` → `8.5`, `Average` → `7.25`.
6. **Vào muộn & cắt trần `EndsAt`:**
   - *Given* `StartsAt = 09:00`, `EndsAt = 10:00`, `DurationMinutes = 45`, `LateEntryMinutes = 15`.
   - *When* học sinh vào thi lúc `09:20` → bị chặn `422` (`EXAM_LATE_ENTRY_CLOSED`).
   - *When* học sinh vào thi lúc `09:30` (giả sử `LateEntryMinutes = null` hoặc `35`) → `ExpiresAt = min(09:30 + 45p, 10:00) = 10:00` (chỉ còn 30 phút làm bài).
7. **Nhắc lịch thi (idempotent):**
   - *Given* kỳ thi đã xuất bản, chưa lưu trữ, `StartsAt` còn 23h50p (hoặc 50p).
   - *When* `ExamReminderWorker` quét 2 lần liên tiếp (hoặc 2 instance chạy song song).
   - *Then* nhờ unique index `(TenantId, ExamId, StudentId, ReminderKind)` trên bảng `ExamReminderDispatches`, mỗi học sinh nhận đúng **1** thông báo + **1** email cho mốc 24h và **1** cho mốc 1h.

## 4. Ảnh hưởng dữ liệu cũ & Migration (Additive-only)
- Bảng `Exams`: thêm các cột `IsArchived (bool, default false)`, `IsTemplate (bool, default false)`, `LateEntryMinutes (int?)`, `CooldownMinutes (int, default 0)`, `ScoringMethod (int, default 1 = Highest)`.
- Bảng mới: `ExamAssignments` và `ExamReminderDispatches` (cả 2 đều implement `ITenantEntity`).
- Backfill trong migration: `INSERT INTO "ExamAssignments"` cho toàn bộ bản ghi `Exams` cũ có `AssignedClassGroupId IS NOT NULL`. Giữ nguyên cột `AssignedClassGroupId` để tương thích ngược API/DTO cũ.

## 5. Dữ liệu mẫu seed demo (`DevDataSeeder`)
- Seed 1 kỳ thi mẫu (`IsTemplate = true`), 1 kỳ thi có `CooldownMinutes = 15`, `LateEntryMinutes = 15`, `ScoringMethod = Highest` và gán qua `ExamAssignments` cho lớp demo Sunshine.
