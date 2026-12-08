# Tính năng A2: Ngân hàng Câu hỏi Chuyên nghiệp (Question Bank Pro)

> **English Summary:** Immutable question versioning (`QuestionVersion`) so editing a question never corrupts historical attempts (fixing the hard-delete `QuestionOptions` bug), Draft → Approved/Rejected workflow gating exam generation, student issue reporting (`QuestionIssueReport`), safe batch/idempotent exam regrading (`RegradeRun`) with PostgreSQL `xmin` concurrency & notifications, reading/audio passage grouping (`QuestionPassage`), and bulk question actions.

## 1. User Stories
- **US-A2.1 (Bất biến câu hỏi & lịch sử phiên bản):** Là Giáo viên, khi tôi sửa nội dung hoặc đáp án một câu hỏi đã từng dùng trong bài thi cũ, hệ thống tạo phiên bản mới (`QuestionVersion`) và giữ nguyên nội dung/đáp án phiên bản cũ cho các bài thi đã nộp.
- **US-A2.2 (Trạng thái duyệt câu hỏi):** Là Admin/Giáo viên trưởng, tôi muốn duyệt (`Approved`) hoặc từ chối (`Rejected`) câu hỏi `Draft` trước khi cho phép đưa vào ma trận sinh đề thật để đảm bảo chất lượng đề thi.
- **US-A2.3 (Báo lỗi câu hỏi):** Là Học sinh, sau khi xem kết quả bài thi, tôi muốn báo cáo câu hỏi bị sai/mơ hồ kèm lý do ngắn để giáo viên kiểm tra.
- **US-A2.4 (Chấm lại kỳ thi an toàn):** Là Giáo viên/Admin, khi phát hiện đáp án sai hoặc câu hỏi lỗi sau khi học sinh đã nộp bài, tôi muốn đổi đáp án đúng / chấp nhận nhiều đáp án / hủy câu (cộng điểm cho tất cả) và chấm lại toàn bộ bài đã nộp theo lô an toàn, có nhật ký `RegradeRun` và tự động thông báo cho học sinh bị thay đổi điểm.
- **US-A2.5 (Nhóm đoạn văn & Thao tác hàng loạt):** Là Giáo viên, tôi muốn gom nhiều câu hỏi đọc hiểu/nghe vào một `QuestionPassage` (có đoạn văn + audio/ảnh) để khi sinh đề các câu luôn đứng liền nhau, và thực hiện đổi độ khó/chủ đề/duyệt hàng loạt.

## 2. Ma trận phân quyền

| Hành động | SuperAdmin | Admin | Teacher (tác giả) | Teacher (khác) | Student | Parent |
| --- | --- | --- | --- | --- | --- | --- |
| Tạo / Sửa câu hỏi | — | Có | Có | Không (403) | Không (403) | Không (403) |
| Xem lịch sử `QuestionVersion` | — | Có | Có | Có | Không (403) | Không (403) |
| Duyệt / Từ chối câu hỏi (`Approve`/`Reject`) | — | Có | Không (403) | Không (403) | Không (403) | Không (403) |
| Báo lỗi câu hỏi (`report-issue`) | — | Không | Không | Không | Có (trên attempt đã nộp của mình) | Không |
| Xem & xử lý báo lỗi | — | Có | Có | Có | Không (403) | Không (403) |
| Chấm lại kỳ thi (`regrade`) & xem `RegradeRun` | — | Có | Có (kỳ thi của mình) | Không (403) | Không (403) | Không (403) |
| Quản lý `QuestionPassage` & Bulk action | — | Có | Có | Xem / bulk chỉ câu mình tạo | Không (403) | Không (403) |

## 3. Tiêu chí chấp nhận (Given / When / Then) & Quy tắc biên

1. **Bất biến câu hỏi & sửa lỗi xóa cứng `QuestionOptions`:**
   - *Given* câu hỏi Q (v1, đáp án đúng A) đã nằm trong bài thi đã nộp của học sinh S (đạt 1đ).
   - *When* giáo viên gọi `PUT /api/v1/questions/{id}` đổi nội dung/đáp án sang B.
   - *Then* hệ thống tạo `QuestionVersion` v2, tăng `Question.CurrentVersion = 2`, **không** làm mất snapshot v1. Khi xem kết quả bài thi cũ của S (`GET /api/v1/attempts/{id}/result`), S vẫn thấy đúng nội dung/đáp án v1 và điểm cũ không tự nhảy.
2. **Trạng thái duyệt:**
   - *Given* chủ đề T có 2 câu `Approved` và 3 câu `Draft`.
   - *When* giáo viên publish kỳ thi cần 3 câu ở chủ đề T.
   - *Then* bị từ chối `422` vì chỉ có 2 câu `Approved` đủ điều kiện.
   - *When* Admin gọi `POST /api/v1/questions/{id}/approve` cho 1 câu `Draft`.
   - *Then* câu chuyển sang `Approved`, giáo viên tạo câu nhận `Notification`, kỳ thi publish được.
3. **Báo lỗi câu hỏi:**
   - *Given* học sinh S đã nộp attempt A chứa câu Q.
   - *When* S gọi `POST /api/v1/attempts/{A}/questions/{Q}/report-issue` với lý do.
   - *Then* tạo `QuestionIssueReport` trạng thái `Open` (chặn báo trùng cùng `(AttemptId, QuestionId)` đang `Open`).
4. **Chấm lại hàng loạt (`RegradeRun`) — Idempotent & Concurrency-safe:**
   - *Given* kỳ thi E có 3 bài đã nộp chứa câu Q; giáo viên chọn `Action = VoidQuestionAwardAll` (hoặc `ChangeCorrectOptions` / `AcceptMultipleOptions`) kèm `Reason` và `IdempotencyKey`.
   - *When* gọi `POST /api/v1/exams/{E}/regrade`.
   - *Then* hệ thống xử lý theo lô 50 attempt, cập nhật `AttemptAnswer.EarnedPoints` & `ExamAttempt.Score`/`IsPassed` dưới kiểm soát `xmin` (`DbUpdateConcurrencyException` retry tối đa 3 lần), lưu 1 bản ghi `RegradeRun` (có `AffectedAttemptCount`, `ScoreChangedCount`, `SummaryJson`), gửi `Notification(GradePublished)` cho học sinh đổi điểm, xóa cache thống kê kỳ thi, ghi `AuditLog`.
   - *When* gửi lại cùng `IdempotencyKey` lần 2 → trả lại đúng kết quả `RegradeRun` cũ, không chấm lại và không gửi trùng thông báo.
5. **Nhóm đoạn văn (`QuestionPassage`):**
   - *Given* 3 câu hỏi cùng gắn `PassageId = P`.
   - *When* `ExamPaperGenerator.Generate` sinh đề có `shuffleQuestions = true`.
   - *Then* 3 câu thuộc đoạn văn P vẫn đứng liền kề nhau theo thứ tự gốc trong bài thi.

## 4. Ảnh hưởng dữ liệu cũ & Migration (Additive-only)
- Bảng `Questions`: thêm `CurrentVersion (int, default 1)`, `ApprovalStatus (int, default 1 = Approved)`, `ReviewedByUserId (uuid?)`, `ReviewedAt (timestamptz?)`, `ReviewNotes (varchar 500?)`, `PassageId (uuid?)`.
- Bảng `AttemptQuestions`: thêm `QuestionVersionId (uuid?)`.
- Bảng mới (đều `ITenantEntity`): `QuestionVersions`, `QuestionIssueReports`, `RegradeRuns`, `QuestionPassages`.
- Vì `ApprovalStatus` mặc định là `1 (Approved)`, toàn bộ dữ liệu câu hỏi cũ & seed tiếp tục sinh đề bình thường không cần sửa thủ công.

## 5. Dữ liệu mẫu seed demo (`DevDataSeeder`)
- Seed 1 `QuestionPassage` đọc hiểu TOEIC (Part 7) gắn 2 câu hỏi con, 1 câu hỏi `Draft` để Admin duyệt thử, và 1 `QuestionIssueReport` mẫu ở trạng thái `Open`.
