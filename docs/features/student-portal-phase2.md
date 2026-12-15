# Tính năng: Cổng Học viên (Student Portal) - Phase 2 (Dashboard cá nhân & Kết quả/Tiến bộ)

> **English Summary:** Adds 6 strictly student-scoped endpoints under `/api/v1/students/me/*` (`dashboard`, `attempts`, `progress`, `grades`, `attendance`, `certificates`) and upgrades the Student Dashboard, Results & Progress (`/student/results`), Certificates (`/student/certificates`), and Attempt Review (`AttemptResultPage`) while strictly enforcing `ResultPolicy`, `ShowCorrectAnswers`, tenant isolation, and minor-safe anonymous class averages (cohort >= 3).

## 1. User Stories

- **US-STU-201 (Dashboard cá nhân thật):** Là `Student`, tôi muốn thấy số liệu về chính mình (điểm TB gần đây, số bài đã hoàn thành, tỷ lệ chuyên cần), danh sách việc cần làm hôm nay/tuần này, lớp đang học + tiến độ, kết quả gần đây và thông báo mới thay cho các thẻ số liệu về danh sách bài thi.
- **US-STU-202 (Lịch sử & Xu hướng tiến bộ):** Là `Student`, tôi muốn xem lịch sử toàn bộ lần làm bài (có phân trang, lọc môn, tôn trọng trạng thái chờ công bố), biểu đồ xu hướng điểm kèm bảng số liệu a11y, phân tích theo môn và chủ đề (chỉ khi đủ ≥ 3 câu để có nghĩa), và so sánh với trung bình ẩn danh của kỳ thi.
- **US-STU-203 (Điểm thành phần & Chuyên cần):** Là `Student`, tôi muốn xem bảng điểm thành phần theo trọng số của từng lớp, điểm tổng kết dự kiến, lịch sử điểm danh từng buổi và cảnh báo thân thiện nếu chuyên cần dưới 80%.
- **US-STU-204 (Chứng chỉ):** Là `Student`, tôi muốn xem danh sách chứng chỉ đã đạt, tải PDF, sao chép liên kết xác thực công khai `/verify/:code` và hiển thị mã QR.
- **US-STU-205 (Xem lại bài làm nâng cao):** Là `Student`, tôi muốn lọc câu sai / câu đã gắn cờ / chưa làm, ghi chú cá nhân cho từng câu, đánh dấu lưu vào sổ tay ôn tập (Phase 4) và truy cập "Hỏi AI giải thích" (gói Max).

## 2. Ma trận phân quyền & Hợp đồng API

Tất cả endpoint dưới `/api/v1/students/me/*` dùng `[Authorize(Policy = Policies.StudentOnly)]` (`401` anonymous, `403` SuperAdmin/Admin/Teacher/Parent) và `[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]`. `studentId` lấy tuyệt đối từ JWT `ICurrentUser.UserId`.

| Method & Route | Mô tả | Rào chắn riêng tư & chính sách |
| --- | --- | --- |
| `GET /api/v1/students/me/dashboard` | Số liệu học viên, việc cần làm 7 ngày, lớp + tiến độ, 5 kết quả gần nhất, 5 thông báo mới. | Ẩn điểm khi `!exam.AreResultsVisibleToStudent(now)`. |
| `GET /api/v1/students/me/attempts` | Lịch sử làm bài phân trang (`page`, `pageSize`, `subjectId`, `examId`, `fromUtc`, `toUtc`). | Ẩn `score`/`percentage`/`isPassed` khi `resultsVisible == false`. |
| `GET /api/v1/students/me/progress` | Xu hướng 20 bài gần nhất, điểm theo môn, phân tích chủ đề. | Chỉ tính bài `resultsVisible`; trung bình lớp ẩn danh chỉ hiện khi ≥ 3 học viên nộp; chủ đề chỉ hiện khi `ShowCorrectAnswers == true` và ≥ 3 câu. |
| `GET /api/v1/students/me/grades` | Điểm thành phần theo trọng số sổ điểm (`GradebookCalculator`) cho các lớp đang học. | Chỉ tính điểm bài thi đã công bố; không trả danh sách bạn học. |
| `GET /api/v1/students/me/attendance` | Tỷ lệ chuyên cần tổng & theo lớp + lịch sử điểm danh 100 buổi gần nhất. | Chỉ bản ghi của chính học viên; gắn `isLowAttendance` khi ≥ 3 buổi và < 80%. |
| `GET /api/v1/students/me/certificates` | Các lượt thi đạt & đã công bố kèm `verificationCode`. | Chỉ trả khi `isPassed == true` và `resultsVisible == true`. |

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Phân quyền `StudentOnly`:**
   - *Given* người dùng là `Admin`, `Teacher`, `Parent` (hoặc chưa đăng nhập)
   - *When* gọi bất kỳ endpoint nào trong 6 endpoint `/api/v1/students/me/*`
   - *Then* trả về `403 Forbidden` (hoặc `401 Unauthorized`).
2. **Bảo vệ học viên vị thành niên & không lộ điểm ẩn:**
   - *Given* kỳ thi có `ResultPolicy = Hidden` hoặc chỉ có < 3 học viên nộp bài
   - *When* học viên xem `/student/results`
   - *Then* kỳ thi bị ẩn chỉ hiện "Chờ công bố kết quả" (không lộ điểm), và đường trung bình lớp ẩn danh không hiển thị khi sĩ số < 3.
3. **Biểu đồ a11y & mobile 375px:**
   - *Given* học viên mở tab Xu hướng & Chủ đề trên điện thoại hoặc bằng trình đọc màn hình
   - *When* bấm nút "Xem bảng số liệu"
   - *Then* biểu đồ SVG chuyển sang bảng HTML chuẩn đầy đủ ngày, điểm và trung bình ẩn danh.

## 4. Ảnh hưởng dữ liệu & Migration

- **Migration:** Không thêm bảng hoặc cột mới.
- **Entitlement:** Nút "Hỏi AI giải thích" trên `AttemptResultPage` chỉ hiển thị khi tenant có quyền `ai.study_plan` (gói Max).
- **Vai trò khác:** Không thay đổi Landing, Platform Admin, Teacher, Parent.
- **Kiểm thử tự động:** `StudentPortalPhase2Tests` (`tests/VinaExam.IntegrationTests/StudentPortalPhase2Tests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
