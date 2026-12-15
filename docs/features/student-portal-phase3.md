# Tính năng: Cổng Học viên (Student Portal) - Phase 3 (Nâng cấp Trải nghiệm Làm bài)

> **English Summary:** Upgrades VinaExam's core exam-taking experience by adding a Pre-Exam Lobby (`/student/exams/:examId/prepare`), decomposing `TakeExamPage.tsx` into modular components (`QuestionRenderer` supporting all 7 question types, `PassageSplitPane` with audio play-limit & image lightbox, client-side `ExamToolbar`, `ExamNavigator`, `PreSubmitReviewDialog`, and `ResultPolicy`-compliant submission receipt), and hardening `AttemptPaperLoader` so `FillInTheBlank`, `Matching`, and `Ordering` never expose answer keys while preserving all existing safety mechanisms (server clock, autosave, IndexedDB offline queue, heartbeat, anti-cheat).

## 1. User Stories

- **US-STU-301 (Trang chuẩn bị trước khi thi):** Là `Student`, tôi muốn xem đầy đủ thông tin bài thi, mức hỗ trợ cá nhân (thời gian/lượt cộng thêm), cảnh báo vào muộn, quy định phòng thi, kiểm tra mạng/lệch đồng hồ và xác nhận đồng ý trước khi bắt đầu.
- **US-STU-302 (Đủ 7 loại câu hỏi & a11y):** Là `Student`, tôi muốn giao diện đúng cho từng loại câu (trắc nghiệm đơn/nhiều/Đúng-Sai, điền chỗ trống, tự luận đếm từ, nối cặp Matching, sắp xếp Ordering kéo-thả & nút Lên/Xuống bằng bàn phím/cảm ứng) khớp chính xác với bộ chấm.
- **US-STU-303 (Đoạn đọc hiểu & Media):** Là `Student`, tôi muốn xem đoạn đọc hiểu chia đôi màn hình (hoặc thu gọn trên mobile), nghe audio có đếm lượt nghe và phóng to hình ảnh rõ nét.
- **US-STU-304 (Công cụ làm bài & Rà soát trước khi nộp):** Là `Student`, tôi muốn chỉnh cỡ chữ, bật tương phản cao, gạch bỏ đáp án, ghi chú nháp, dùng máy tính cơ bản, rà soát lưới câu bỏ trống/gắn cờ với xác nhận 2 bước và nhận biên nhận nộp bài tuân thủ `ResultPolicy`.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập | Rate Limit Policy | Mô tả |
| --- | --- | --- | --- |
| `GET /api/v1/students/me/exams/{examId}/lobby` | `StudentOnly` | `api-default` | Trả thông tin chuẩn bị trước khi thi, hỗ trợ cá nhân (`ExamAccommodations`), `ServerTimeUtc` để kiểm tra lệch đồng hồ, trạng thái `ActiveAttemptId`. |
| `POST /api/v1/exams/{examId}/attempts/start` & `GET /api/v1/attempts/{attemptId}` | `StudentOnly` | `exam-start-submit` / `api-default` | Mở rộng `AttemptQuestionViewDto` (additive) thêm `Passage` (`AttemptPassageViewDto`), `MatchingLeftItems`/`MatchingRightItems` (đã xáo trộn), `OrderingItems` (đã xáo trộn) và ẩn `Options` cho `FillInTheBlank`/`Matching`/`Ordering`. |

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Không lộ đáp án trong payload đề thi:**
   - *Given* đề thi có câu `FillInTheBlank`, `Matching`, `Ordering`
   - *When* học viên bắt đầu hoặc tiếp tục lượt thi
   - *Then* `Options` trả về mảng rỗng; `MatchingRightItems` và `OrderingItems` được xáo trộn deterministic và đáp án JSON từ UI chấm đúng 100% qua `MatchingGradingStrategy` & `OrderingGradingStrategy`.
2. **Bảo toàn cơ chế an toàn thi cử:**
   - *Given* học viên đang làm bài thi
   - *When* mất mạng, gõ đáp án, chuyển tab hoặc hết giờ
   - *Then* `ExamAutosaveController` + IndexedDB offline queue, heartbeat 15s, cảnh báo 10/5/1 phút, `beforeunload`, ghi nhận sự kiện nghi vấn và tự nộp bài theo đồng hồ server vẫn hoạt động nguyên vẹn.
3. **Biên nhận nộp bài tôn trọng `ResultPolicy`:**
   - *Given* kỳ thi có `ResultPolicy = Hidden` hoặc `AfterExamCloses`
   - *When* học viên xác nhận nộp bài
   - *Then* hiển thị màn biên nhận (mã lượt thi, thời gian nộp) kèm thông báo chờ công bố kết quả, tuyệt đối không lộ điểm.

## 4. Ảnh hưởng dữ liệu, ADR & Kiểm thử

- **Migration:** Không thêm bảng hoặc cột mới (tái sử dụng `QuestionPassages` đã có).
- **ADR:** [ADR-049](../DECISIONS.md#adr-049-truyền-đề-thi-an-toàn-passage--audio--matching--ordering--công-cụ-làm-bài-thuần-client-student-portal-phase-3).
- **Kiểm thử tự động:** `AttemptPaperSafetyTests` (`tests/VinaExam.UnitTests/AttemptPaperSafetyTests.cs`), `examAnswerHelpers.test.ts`, `useExamAutosave.test.ts`, `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
