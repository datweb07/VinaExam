# Tính năng A3: Ngày thi Vận hành (Exam Day Operations + B4 Reliability)

> **English Summary:** Operational exam-day toolkit: Live Monitor (5–10s polling with weak ETag, no SignalR), audited & idempotent proctor interventions (extend time, force submit, reopen, incident notes, score adjustment), anti-cheat evidence timeline & session/IP tracking, controlled bulk result publishing with student/parent notifications, client-side offline IndexedDB answer queue with Vitest tests, and tenant-branded PDF score certificates (via `IPdfDocumentGenerator` / QuestPDF) with public `/verify/{code}` verification.

## 1. User Stories
- **US-A3.1 (Giám sát trực tiếp):** Là Giáo viên/Admin, tôi muốn theo dõi trực tiếp bảng thí sinh (chưa vào / đang làm / đã nộp / bị gắn cờ), tiến độ trả lời, thời gian còn lại và nhịp tim cuối (`LastHeartbeatAt`) qua polling 5–10 giây có ETag để phát hiện sự cố mà không cần dựng hạ tầng SignalR.
- **US-A3.2 (Can thiệp có kiểm soát):** Là Giáo viên/Admin, khi thí sinh gặp sự cố (mất điện, rớt mạng, bấm nộp nhầm), tôi muốn cộng thêm giờ (cho 1 em hoặc cả phòng), nộp bài thay, mở lại bài nộp nhầm, ghi chú sự cố hoặc điều chỉnh điểm - mọi thao tác đều có lý do, audit log, `IdempotencyKey` và thông báo cho thí sinh.
- **US-A3.3 (Chịu mất mạng phía client):** Là Học sinh, nếu mạng chập chờn khi đang làm bài, đáp án của tôi phải được xếp hàng an toàn trong IndexedDB và tự động đồng bộ ngay khi có mạng trở lại, luôn hiển thị trạng thái đã lưu/chờ đồng bộ và tuyệt đối dùng đồng hồ từ server.
- **US-A3.4 (Công bố kết quả có kiểm soát):** Là Giáo viên, tôi muốn giữ kết quả ở trạng thái chưa công bố rồi bấm "Công bố kết quả" hàng loạt (idempotent) để gửi thông báo đồng loạt tới học sinh và phụ huynh liên kết.
- **US-A3.5 (Bằng chứng gian lận & Phiếu điểm PDF):** Là Giáo viên, tôi muốn xem dòng thời gian bằng chứng gian lận (chuyển tab, phiên song song, đổi IP/UA) và ghi kết luận xử lý; là Học sinh/Phụ huynh, tôi muốn tải phiếu điểm/chứng chỉ PDF mang thương hiệu trung tâm có mã xác minh công khai `/verify/{code}`.

## 2. Ma trận phân quyền

| Hành động | SuperAdmin | Admin | Teacher (chủ sở hữu) | Teacher (khác) | Student | Parent / Public |
| --- | --- | --- | --- | --- | --- | --- |
| Live Monitor (`GET /exams/{id}/live-monitor`) | - | Có | Có | Có | Không (403) | Không |
| Can thiệp (cộng giờ, nộp thay, mở lại, sự cố, chỉnh điểm) | - | Có | Có | Không (403) | Không (403) | Không |
| Công bố kết quả (`POST /exams/{id}/publish-results`) | - | Có | Có | Không (403) | Không (403) | Không |
| Xem dòng thời gian bằng chứng & kết luận cờ | - | Có | Có | Có (xem) / Không (sửa) | Không (403) | Không |
| Heartbeat phòng thi (`POST /attempts/{id}/heartbeat`) | - | Không | Không | Không | Có (bài của mình) | Không |
| Tải phiếu điểm PDF (`GET /attempts/{id}/certificate.pdf`) | - | Có | Có | Có | Có (khi kết quả đã công bố) | Không |
| Xác minh chứng chỉ (`GET /api/v1/verify/{code}`) | Công khai | Công khai | Công khai | Công khai | Công khai | **Công khai (`AllowAnonymous`)** |

## 3. Tiêu chí chấp nhận (Given / When / Then) & Quy tắc biên (B4)
1. **Live Monitor polling nhẹ có ETag:**
   - *Given* kỳ thi có 3 thí sinh (1 chưa vào, 1 đang làm đã trả lời 2/5 câu, 1 đã nộp).
   - *When* giáo viên gọi `GET /api/v1/exams/{id}/live-monitor` lần 1 → `200 OK` kèm header `ETag`; gọi lại với `If-None-Match` khi không có thay đổi → `304 Not Modified`.
2. **Can thiệp cộng giờ idempotent:**
   - *Given* thí sinh đang làm bài (`ExpiresAt = T`).
   - *When* giáo viên gọi `POST /exams/{id}/interventions/extend-time` cộng 10 phút kèm `IdempotencyKey = "ext-1"`.
   - *Then* `ExpiresAt = T + 10m`, ghi `AttemptIntervention` + thông báo học sinh. Gọi lại cùng `IdempotencyKey` → không cộng thêm 10 phút lần 2!
3. **Mở lại attempt nộp nhầm & bảo vệ chống 2 attempt `InProgress`:**
   - *Given* attempt A vừa nộp, học sinh chưa có attempt `InProgress` nào khác trên cùng kỳ thi.
   - *When* giáo viên gọi `POST /attempts/{A}/interventions/reopen` (+10 phút).
   - *Then* attempt A chuyển về `InProgress`, `ActiveSlot = Guid.Empty`, `ExpiresAt = max(ExpiresAt, now + 10m)`, học sinh nhận thông báo và vào làm tiếp được.
4. **Phát hiện phiên song song & đổi IP/UA qua Heartbeat:**
   - *Given* học sinh đang thi với `sessionToken = "tab-1"`.
   - *When* một thiết bị/tab khác gửi heartbeat với `sessionToken = "tab-2"` → hệ thống tự ghi `SuspiciousEventType.ConcurrentSession` (+40 điểm nghi ngờ, tự bật `FlaggedForReview = true`).
5. **Công bố kết quả có kiểm soát:**
   - *Given* kỳ thi có `ResultPolicy = Hidden`; học sinh gọi `GET /attempts/{id}/result` bị chặn `403 EXAM_RESULT_HIDDEN`.
   - *When* giáo viên gọi `POST /exams/{id}/publish-results`.
   - *Then* `Exam.ResultsPublishedAt` được ghi, học sinh & phụ huynh nhận `Notification(GradePublished)`, học sinh gọi lại `GET /attempts/{id}/result` nhận `200 OK`.
6. **Phiếu điểm PDF & Xác minh công khai `/verify/{code}`:**
   - *Given* attempt đã nộp và kết quả được phép xem.
   - *When* gọi `GET /api/v1/attempts/{id}/certificate.pdf` → trả `200 OK`, `Content-Type: application/pdf`, bytes bắt đầu bằng `%PDF-`, sinh `VerificationCode`.
   - *When* người ngoài gọi `GET /api/v1/verify/{code}` không cần JWT → trả `200 OK` với tên trung tâm, tên thí sinh, tên kỳ thi, điểm số, kết quả đạt/chưa đạt, ngày nộp. Mã không tồn tại → `404`.
7. **Hàng đợi đáp án offline (IndexedDB) + Vitest:**
   - *Given* học sinh chọn đáp án khi `navigator.onLine === false`.
   - *When* mạng trở lại (`online` event) → hook tự động gửi gói đáp án xếp hàng lên server, cập nhật `remainingSeconds` từ server và xóa hàng đợi offline.

## 4. Ảnh hưởng dữ liệu cũ & Migration (Additive-only)
- Bảng `Exams`: thêm `ResultsPublishedAt (timestamptz?)`, `ResultsPublishedByUserId (uuid?)`.
- Bảng `ExamAttempts`: thêm `LastHeartbeatAt (timestamptz?)`, `ActiveSessionToken (varchar 64?)`, `LastClientIp (varchar 64?)`, `LastUserAgent (varchar 300?)`, `IncidentNotes (varchar 2000?)`, `ScoreAdjustmentDelta (numeric(10,2), default 0)`, `ScoreAdjustmentReason (varchar 1000?)`, `VerificationCode (varchar 32?)` + unique index `IX_ExamAttempts_VerificationCode_Unique` (`WHERE "VerificationCode" IS NOT NULL`).
- Bảng mới: `AttemptInterventions` (`ITenantEntity`, `IAuditLogged`, unique index `(TenantId, IdempotencyKey)` khi không null).
