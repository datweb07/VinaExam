# Tính năng A4: Vận hành Lớp học & Trung tâm (Class Operations)

> **English Summary:** Complete operational lifecycle for classes and sessions: class edit/cancel + session progress counter, session reschedule/cancel/substitute/makeup with full conflict detection, tenant holiday calendar auto-skipped by recurring schedule generation, student transfer/hold/resume/drop workflows, teacher-parent contact book (`ContactBookEntry`) with parent acknowledgment, 360° student profile summary, and fixing the class gradebook bug so exam scores filter strictly to exams assigned to that class.

## 1. User Stories
- **US-A4.1 (Vòng đời lớp & đếm buổi):** Là Admin, tôi muốn sửa thông tin lớp, hủy lớp kèm lý do (tự động hủy các buổi tương lai và báo học viên/giáo viên) và theo dõi tiến độ số buổi đã dạy / còn lại so với tổng số buổi của khóa học.
- **US-A4.2 (Dời/Hủy/Dạy thay/Dạy bù & Ngày nghỉ lễ):** Là Admin, tôi muốn khai báo ngày nghỉ lễ của trung tâm để lịch lặp tự động bỏ qua; khi có phát sinh tôi có thể dời buổi, hủy buổi, gán giáo viên dạy thay hoặc tạo buổi dạy bù mà vẫn kiểm tra trùng lịch phòng/giáo viên/học viên.
- **US-A4.3 (Chuyển lớp / Bảo lưu / Nghỉ học):** Là Admin, tôi muốn bảo lưu (`OnHold` có hạn), khôi phục, cho nghỉ học (`Dropped`), hoặc chuyển học viên sang lớp mới (kiểm tra sĩ số và trùng lịch) kèm thông báo tự động.
- **US-A4.4 (Sổ liên lạc & Hồ sơ học viên 360°):** Là Giáo viên, tôi muốn ghi nhận xét sổ liên lạc cho từng học viên gửi thẳng tới phụ huynh (phụ huynh xác nhận đã đọc); và xem hồ sơ tổng hợp của học viên (lớp học, chuyên cần, điểm thi, sổ liên lạc).
- **US-A4.5 (Sửa lỗi Sổ điểm lọc đúng theo lớp):** Là Giáo viên, khi xem sổ điểm lớp A, cột điểm thi chỉ tính các kỳ thi được gán cho lớp A (qua `AssignedClassGroupId` hoặc `ExamAssignments`), không lẫn điểm thi của học viên từ lớp B.

## 2. Ma trận phân quyền

| Hành động | Admin | Teacher (lớp mình) | Teacher (khác) | Student | Parent |
| --- | --- | --- | --- | --- | --- |
| Sửa / Hủy lớp, Dời / Hủy / Dạy thay / Dạy bù, Ngày nghỉ lễ | Có | Xem tiến độ | Xem | Xem lịch lớp mình | Xem lịch con |
| Chuyển lớp / Bảo lưu / Khôi phục / Nghỉ học | Có | Không (403) | Không (403) | Không (403) | Không (403) |
| Ghi sổ liên lạc (`POST /classes/{id}/contact-book`) | Có | Có | Không (403) | Không (403) | Không (403) |
| Xem & xác nhận đã đọc sổ liên lạc | Xem | Xem | Xem | Xem & xác nhận của mình | Xem & xác nhận của con |
| Xem hồ sơ học viên (`GET /students/{id}/profile`) | Có | Có | Có | Chỉ của mình | Chỉ của con liên kết |

## 3. Tiêu chí chấp nhận (Given / When / Then)
1. **Ngày nghỉ lễ tự động bỏ qua khi tạo lịch lặp:**
   - *Given* trung tâm khai báo ngày lễ `2026-09-02` (Quốc Khánh).
   - *When* Admin tạo 3 buổi lặp bắt đầu từ Thứ Tư `2026-09-02` vào các Thứ Tư.
   - *Then* hệ thống tự động bỏ qua `2026-09-02` và tạo đủ 3 buổi vào `09/09`, `16/09`, `23/09`.
2. **Dời buổi & Dạy thay kiểm tra trùng lịch:**
   - *Given* buổi S1 của lớp A trùng giờ phòng P1 hoặc giáo viên T2 đang dạy lớp B.
   - *When* Admin dời S1 vào khung giờ đó hoặc gán T2 dạy thay.
   - *Then* trả `409 Conflict` nêu rõ xung đột phòng/giáo viên.
3. **Chuyển lớp an toàn:**
   - *Given* học viên đang `Active` ở lớp A, lớp B còn chỗ và không trùng lịch.
   - *When* Admin gọi `POST /api/v1/enrollments/{id}/transfer` sang lớp B.
   - *Then* enrollment cũ chuyển `Dropped`, tạo enrollment mới `Active` ở lớp B (`TransferredFromClassId = A`), học viên & phụ huynh nhận thông báo.
4. **Sửa lỗi Sổ điểm lọc đúng theo lớp:**
   - *Given* học viên S học cả lớp A và lớp B; S thi kỳ thi E_A (gán lớp A, đạt 10/10) và E_B (gán lớp B, đạt 2/10).
   - *When* giáo viên gọi `GET /api/v1/classes/{A}/gradebook`.
   - *Then* `ExamScore10` của S trong lớp A là `10.0` (không bị kéo xuống `6.0` bởi E_B).

## 4. Ảnh hưởng dữ liệu cũ & Migration (Additive-only)
- `ClassGroups`: thêm `Status (varchar 32, default 'Active')`, `CancellationReason (varchar 500?)`, `CancelledAt (timestamptz?)`.
- `ClassSessions`: thêm `Status (varchar 32, default 'Scheduled')`, `IsMakeup (bool, default false)`, `OriginalSessionId (uuid?)`, `SubstituteTeacherId (uuid?)`, `CancelReason (varchar 500?)`.
- `Enrollments`: thêm `HoldUntil (date?)`, `StatusReason (varchar 500?)`, `TransferredFromClassId (uuid?)`.
- Bảng mới (`ITenantEntity`): `TenantHolidays`, `ContactBookEntries`.
