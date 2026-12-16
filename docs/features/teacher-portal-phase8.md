# Teacher Portal — Phase 8: Mở rộng Lớp học Hiện đại (Advanced Classroom Extensions)

## 1. Phạm vi & Kiến trúc (ADR-057 → ADR-062)
Phase 8 triển khai trọn bộ 7 tính năng nâng cao cho vai trò Giáo viên với điểm chạm tối thiểu sang Student/Parent và tuân thủ đầy đủ đa tenant (`ITenantEntity`), tách biệt lương (ADR-052) và an toàn dữ liệu:

1. **Vai trò Trợ giảng (TA) phân quyền theo lớp** (`ADR-057`, bảng `ClassTeachingAssistants`) — 6 cờ quyền hạt mịn theo từng lớp (`CanTakeAttendance`, `CanGradeAssignments`, `CanManageMaterials`, `CanViewRoster`, `CanModerateDiscussions`, `CanEditGradebook`).
2. **Liên kết Zoom/Meet kèm Điểm danh tự động bằng Tracked Join-Link** (`ADR-058`, cột additive trên `ClassSessions`) — miễn phí 100%, không cần Zoom Business/Google Workspace webhook trả phí.
3. **Điểm danh bằng Mã QR động có chữ ký HMAC-SHA256 & hết hạn ngắn** (`ADR-059`, cột `ClassSessions.QrRotationSalt`) — tự xoay mã, hỗ trợ thu hồi tức thì, chống chụp ảnh điểm danh hộ.
4. **Chế độ Ngoại tuyến / PWA cho Điểm danh** (`ADR-060`, `web/public/sw.js` + `web/src/lib/offlineAttendanceQueue.ts`) — lưu hàng đợi IndexedDB khi mất mạng và tự động đồng bộ FIFO khi có kết nối.
5. **Đặt lịch Họp phụ huynh** (`ADR-061`, bảng `ConferenceSlots`) — giáo viên mở khung giờ, phụ huynh đặt/hủy lịch 1-1 cho con đã liên kết, tự động thông báo hai chiều.
6. **Bài tập nhóm** (`ADR-062`, bảng `ClassStudyGroups`, `ClassStudyGroupMembers`, `Assignments.IsGroupAssignment`, `AssignmentSubmissions.StudyGroupId`) — chia nhóm học viên, chấm điểm chung cho cả nhóm kèm `GradeChangeLog`.
7. **Ánh xạ Chuẩn đầu ra học tập (CLO/LO)** (`ADR-062`, bảng `LearningOutcomes`, `LearningOutcomeMappings`) — định nghĩa CLO theo khóa học, ánh xạ sang câu hỏi/bài tập kèm trọng số và tự động tính % mức đạt chuẩn từ dữ liệu thật.

---

## 2. Ma trận Phân quyền, Phân gói (Free / Pro) & Điểm chạm vai trò khác

| # | Tính năng | Gói | Feature Key | Điểm chạm ngoài Teacher |
|---|---|---|---|---|
| 1 | Trợ giảng (TA) phân quyền theo lớp | **Pro** | `lms.teaching_assistants` | Không (TA dùng tài khoản `Teacher` hiện có) |
| 2 | Liên kết Zoom/Meet + Điểm danh tự động | **Free** | `lms.core` | **Student:** nút "Vào lớp trực tuyến" tại `StudentSchedulePage` (`POST /sessions/{id}/online-join`) |
| 3 | Điểm danh bằng Mã QR động | **Free** | `lms.core` | **Student:** ô nhập/quét mã QR (`?qr=...`) tại `StudentSchedulePage` (`POST /sessions/qr-check-in`) |
| 4 | Chế độ Ngoại tuyến / PWA điểm danh | **Free** | `lms.core` | Không (chỉ dùng trong `TeacherAttendancePage`) |
| 5 | Đặt lịch Họp phụ huynh | **Free** | `lms.core` | **Parent:** thẻ "Đặt lịch họp phụ huynh" tại `ParentDashboardPage` (`GET /conferences/available`, `POST /conferences/{id}/book`, `cancel`) |
| 6 | Bài tập nhóm | **Free** | `lms.core` | Không (sử dụng chung luồng bài tập/bài nộp hiện có) |
| 7 | Ánh xạ Chuẩn đầu ra (CLO/LO) | **Pro** | `analytics.clo_mapping` | Không |

> **Admin / Landing / Platform Admin:** không thay đổi giao diện Admin, Landing hay Platform Admin; Admin mặc định có toàn quyền trên các endpoint Teacher tương ứng trong tenant.

---

## 3. API Contract

### Teacher / Admin (`/api/v1/teachers/me/...`)
- `GET /classes/{classGroupId}/teaching-assistants` — danh sách TA & ứng viên (Pro)
- `PUT /classes/{classGroupId}/teaching-assistants` — gán/cập nhật quyền TA (Pro, chỉ GV chính/Admin)
- `DELETE /classes/{classGroupId}/teaching-assistants/{taRecordId}` — gỡ TA
- `PUT /sessions/{sessionId}/online-meeting` — cấu hình link Zoom/Meet, nhà cung cấp, tự động điểm danh, cửa sổ vào sớm (0–120 phút)
- `POST /sessions/{sessionId}/qr-token` — sinh mã QR ký HMAC-SHA256 (`ttlSeconds` 30–300, `rotateSalt`)
- `GET /conferences`, `POST /conferences`, `POST /conferences/{slotId}/status` (`Complete` / `Cancel`)
- `GET /classes/{classGroupId}/study-groups`, `POST /classes/{classGroupId}/study-groups`, `DELETE /study-groups/{studyGroupId}`
- `PUT /assignments/{assignmentId}/group-mode`, `POST /assignments/{assignmentId}/grade-group`
- `GET /courses/{courseId}/learning-outcomes`, `POST /courses/{courseId}/learning-outcomes`, `DELETE /learning-outcomes/{id}` (Pro)
- `POST /learning-outcomes/{id}/mappings`, `DELETE /learning-outcomes/mappings/{mappingId}` (Pro)

### Student / Parent tối thiểu (`/api/v1/...`)
- `POST /sessions/{sessionId}/online-join` (`StudentOnly`)
- `POST /sessions/qr-check-in` (`StudentOnly`)
- `GET /conferences/available`, `POST /conferences/{slotId}/book`, `POST /conferences/{slotId}/cancel` (`ParentOnly`)

---

## 4. Migration & Hướng dẫn Setup (Quan trọng trước khi Deploy)

### Bước 1: Chạy SQL Migration trên Supabase
Chạy file SQL idempotent sau trong **Supabase SQL Editor** trước khi deploy backend mới lên Render:
- [teacher-portal-phase8-advanced-classroom.sql](file:///d:/VinaExam/docs/migrations/teacher-portal-phase8-advanced-classroom.sql)

*(An toàn khi chạy lại nhiều lần nhờ kiểm tra `__EFMigrationsHistory` và bảng/cột additive.)*

### Bước 2: Kích hoạt gói Pro (nếu dùng TA & CLO/LO)
- Mọi tenant gói **Standard (Pro)** hoặc **Enterprise (Max)** được tự động cấp 2 khóa `lms.teaching_assistants` và `analytics.clo_mapping` thông qua `EntitlementService`.
- Nếu muốn mở lẻ cho tenant gói Free/Trial: vào **Platform Admin → Chi tiết Tenant → Entitlement Override** và bật `lms.teaching_assistants` hoặc `analytics.clo_mapping`.

### Bước 3: Sử dụng Zoom / Google Meet & QR Điểm danh (Zero Config)
- **Không cần tạo Zoom App hay Google Webhook.** Giáo viên chỉ cần dán link phòng học (`https://zoom.us/j/...` hoặc `https://meet.google.com/...`) vào nút **Link Zoom/Meet** trên trang Điểm danh.
- **QR Điểm danh:** không cần cấu hình biến môi trường mới — mỗi buổi học tự sinh khóa bí mật ngẫu nhiên 256-bit (`QrRotationSalt`) để ký HMAC-SHA256; bấm **Thu hồi mã cũ** sẽ xoay khóa ngay lập tức.

### Bước 4: Cài đặt & Kiểm thử PWA Ngoại tuyến (Offline Attendance)
- Service Worker (`/sw.js`) chỉ tự động đăng ký ở bản **Production build over HTTPS** (hoặc `localhost`).
- Trên điện thoại (iOS Safari: *Chia sẻ → Thêm vào màn hình chính*; Android Chrome: *Cài đặt ứng dụng*), mở `/teacher/attendance`:
  - Khi tắt mạng (Airplane mode), bấm lưu điểm danh sẽ lưu vào **IndexedDB (`vinaexam_offline_v1`)** và hiển thị thanh trạng thái số bản ghi chờ đồng bộ.
  - Khi bật lại mạng, hệ thống tự động đồng bộ FIFO lên server hoặc giáo viên có thể bấm **Đồng bộ ngay**.
- **Lưu ý bảo mật:** Service Worker chỉ cache vỏ ứng dụng tĩnh, **tuyệt đối không cache** `/api/*`, JWT token hay dữ liệu bài thi.
