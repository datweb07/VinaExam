# Tính năng: Cổng Học viên (Student Portal) - Phase 4 (Luyện tập & Tự học)

> **English Summary:** Introduces a safe, exam-isolated Student Practice & Mistake Notebook module (`/student/practice`) backed by additive tables `PracticeSessions`, `StudentMistakeNotes`, and `Questions.IsPracticeEligible` (default `false`), enforcing ADR-050 so upcoming/active exam questions are never leaked, supporting Study (instant feedback) and MockExam (timed) modes, spaced-repetition review suggestions, toggleable weekly goals/streak without leaderboards, and Max-plan AI Study Plan integration.

## 1. User Stories

- **US-STU-401 (Luyện tập an toàn 2 chế độ):** Là `Student`, tôi muốn tạo bài luyện tập theo môn/chủ đề/độ khó/số câu ở chế độ *Học* (xem lời giải ngay) hoặc *Mô phỏng thi* (tính giờ, xem phân tích theo chủ đề khi hoàn tất) mà không ảnh hưởng đến điểm thi chính thức.
- **US-STU-402 (Sổ tay câu sai & Ôn tập ngắt quãng):** Là `Student`, tôi muốn câu làm sai trong kỳ thi (được phép xem đáp án) và bài luyện tập tự động tập hợp vào Sổ tay câu sai, có thể ghi chú cá nhân, đánh dấu "Đã nắm", lọc "Cần ôn hôm nay" và làm lại chỉ các câu sai.
- **US-STU-403 (Mục tiêu nhẹ & Không bảng xếp hạng):** Là `Student`, tôi muốn đặt mục tiêu số phiên luyện tập mỗi tuần và xem chuỗi ngày học tinh tế (có công tắc tắt/bật), không có bảng xếp hạng gây áp lực.
- **US-STU-404 (Lộ trình AI gói Max):** Là `Student` thuộc trung tâm gói Max, tôi muốn đi thẳng tới Trợ lý AI lộ trình học tập từ Sổ tay câu sai mà không gửi dữ liệu cá nhân thừa.

## 2. Ma trận phân quyền & Hợp đồng API

Tất cả endpoint dưới `/api/v1/students/me/*` yêu cầu `StudentOnly` và lấy `studentId` từ JWT.

| Method & Route | Rate Limit Policy | Mô tả |
| --- | --- | --- |
| `POST /api/v1/students/me/practice/sessions` | `exam-start-submit` | Tạo phiên luyện tập (`Study` / `MockExam` hoặc từ sổ tay câu sai), lọc nghiêm ngặt theo ADR-050. |
| `GET /api/v1/students/me/practice/sessions` | `api-default` | Lịch sử 20 phiên gần nhất + số phiên trong tuần + chuỗi ngày học. |
| `POST /api/v1/students/me/practice/sessions/{id}/answer` | `api-default` | Chấm và trả lời giải ngay cho 1 câu trong chế độ `Study`, tự cập nhật sổ tay câu sai. |
| `POST /api/v1/students/me/practice/sessions/{id}/complete` | `api-default` | Hoàn tất phiên, chấm tổng kết bằng `ExamGrader`, cập nhật `StudentMistakeNotes`, trả phân tích theo chủ đề. |
| `GET /api/v1/students/me/mistakes` | `api-default` | Danh sách sổ tay câu sai (lọc môn/chủ đề/đã nắm/cần ôn), tự đồng bộ câu sai từ bài thi `ResultsVisible && ShowCorrectAnswers`. |
| `PUT /api/v1/students/me/mistakes/{questionId}` | `api-default` | Cập nhật ghi chú cá nhân và trạng thái `IsMastered`. |

## 3. Ảnh hưởng dữ liệu, Vai trò khác & Migration

- **Migration (Additive-only):** `AddStudentPortalPhase4Practice`:
  - Thêm cột `Questions.IsPracticeEligible` (`boolean`, default `false`).
  - Tạo bảng `PracticeSessions` (`ITenantEntity`, index `(TenantId, StudentId, StartedAt)`).
  - Tạo bảng `StudentMistakeNotes` (`ITenantEntity`, unique index `(TenantId, StudentId, QuestionId)`, index `(TenantId, StudentId, IsMastered, NextReviewAt)`).
- **Chạm tối thiểu vai trò Teacher/Admin:** Thêm tham số optional `IsPracticeEligible` (mặc định `false`) trên `CreateQuestionCommand`, `UpdateQuestionCommand` và `QuestionDto` để giáo viên/admin đánh dấu câu hỏi cho phép luyện tập.
- **ADR:** [ADR-050](../DECISIONS.md#adr-050-bộ-luyện-tập-an-toàn-không-lộ-đề-ispracticeeligible-practicesessions-studentmistakenotes-student-portal-phase-4).
- **Kiểm thử tự động:** `PracticePoolSafetyTests` (`tests/VinaExam.UnitTests/PracticePoolSafetyTests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
