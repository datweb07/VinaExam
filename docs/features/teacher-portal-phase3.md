# Tính năng: Cổng Giáo viên (Teacher Portal) - Phase 3 (Chấm bài & Phản hồi Nâng cao)

> **English Summary:** Upgrades Teacher grading into a split-screen workspace with keyboard shortcuts (`J`/`K`, `Alt+Up`/`Down`, `Ctrl+Enter`), question-by-question grading, anonymous grading, local auto-draft persistence, reusable Comment Bank snippets, configurable assignment policies (late penalty %/day, resubmission toggle, `Immediate` / `ManualBatch` / `Scheduled` grade release), immutable `GradeChangeLogs`, Pro-tier reusable `GradingRubrics` (`grading.rubrics`), and human-in-the-loop Max-tier AI grading assistance (`ai.essay_assist`).

## 1. User Stories

- **US-TCH-301 (Không gian chấm bài chia đôi & phím tắt):** Là `Teacher`, tôi muốn chấm bài tập và câu tự luận trên giao diện chia đôi (bài làm bên trái / điểm & nhận xét bên phải), chuyển học viên nhanh bằng phím tắt, hỗ trợ chấm theo từng câu, bật chấm ẩn danh và tự lưu nháp để không mất dữ liệu.
- **US-TCH-302 (Rubric tái sử dụng - gói Pro):** Là `Teacher` thuộc trung tâm gói Pro trở lên, tôi muốn tạo, nhân bản và gắn thang chấm (tiêu chí × mức điểm) vào bài tập để tự động cộng điểm và giúp học viên thấy rõ tiêu chí chấm trước khi nộp và sau khi chấm.
- **US-TCH-303 (Ngân hàng nhận xét - gói Free):** Là `Teacher`, tôi muốn lưu các câu nhận xét mẫu cá nhân hoặc dùng chung toàn trung tâm, tìm nhanh theo từ khóa và chèn 1 chạm khi chấm bài.
- **US-TCH-304 (Chính sách nộp bài & công bố điểm):** Là `Teacher`, tôi muốn cấu hình hạn nộp, giảm điểm nộp trễ theo %/ngày, bật/tắt nộp lại, và chọn chính sách công bố điểm (`Immediate`, `ManualBatch`, `Scheduled`) để rà soát xong mới công bố hàng loạt cho học viên.
- **US-TCH-305 (Nhật ký thay đổi điểm):** Là `Teacher`, mọi lần chấm hoặc chỉnh sửa điểm bài tập/tự luận đều được lưu bất biến vào `GradeChangeLogs` (cũ/mới, lý do, người sửa, thời điểm); sửa điểm đã công bố bắt buộc có lý do và gửi thông báo cho học viên.
- **US-TCH-306 (Trợ lý AI gợi ý chấm - gói Max):** Là `Teacher` thuộc gói Max, tôi muốn gọi AI gợi ý điểm + nhận xét ngay trong không gian chấm bài và luôn là người quyết định cuối cùng (AI không tự lưu).

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập & Gói | Rate Limit | Mô tả |
| --- | --- | --- | --- |
| `GET /api/v1/teachers/me/rubrics` | `TeacherOrAdmin` (Free/Pro/Max xem) | `api-default` | Danh sách rubric của bản thân và rubric chia sẻ toàn trung tâm. |
| `POST/PUT/DELETE /api/v1/teachers/me/rubrics[/{id}]` & `POST .../clone` | `TeacherOrAdmin` + **Pro (`grading.rubrics`)** | `api-default` | Tạo, sửa, nhân bản, xóa mềm rubric (kiểm tra chủ sở hữu/Admin). |
| `GET/POST/PUT/DELETE /api/v1/teachers/me/comment-bank[/{id}]` | `TeacherOrAdmin` (**Free**) | `api-default` | Quản lý ngân hàng nhận xét mẫu cá nhân hoặc chia sẻ. |
| `GET /api/v1/teachers/me/grade-history` | `TeacherOrAdmin` (**Free**, siết phạm vi GV) | `api-default` | Tra cứu nhật ký thay đổi điểm bất biến (`GradeChangeLogs`) theo bài hoặc học viên. |
| `PUT /api/v1/assignments/{id}/policy` | `TeacherOrAdmin` (chủ lớp/Admin) | `api-default` | Cấu hình hạn nộp, phạt trễ %/ngày, cho nộp lại, gắn rubric (Pro), chính sách công bố điểm. |
| `POST /api/v1/assignments/{id}/publish-grades` | `TeacherOrAdmin` (chủ lớp/Admin) | `api-default` | Công bố hàng loạt điểm bài tập đã chấm và gửi thông báo cho học viên (idempotent). |
| `POST /api/v1/assignments/submissions/{id}/grade` | `TeacherOrAdmin` (chủ lớp/Admin) | `api-default` | Chấm bài tập kèm điểm rubric, tự áp phạt nộp trễ, bắt buộc `changeReason` nếu sửa sau công bố, ghi `GradeChangeLog`. |
| `POST /api/v1/ai/assist-grading` | `TeacherOrAdmin` + **Max (`ai.essay_assist`)** | `ai` | Gợi ý điểm & nhận xét trong không gian chấm bài; chỉ trả gợi ý, không tự lưu. |

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Chính sách công bố điểm & phạt nộp trễ:**
   - *Given* bài tập cấu hình `GradeReleasePolicy = ManualBatch` và `LatePenaltyPercentPerDay = 10`
   - *When* học viên nộp trễ 2 ngày và giáo viên chấm `8/10`
   - *Then* điểm thực nhận là `6.4/10` (`LatePenaltyApplied = 1.6`), học viên chưa thấy điểm cho tới khi giáo viên bấm `publish-grades`.
2. **Toàn vẹn điểm sau công bố:**
   - *Given* bài tập đã công bố điểm cho học viên
   - *When* giáo viên sửa điểm mà không nhập `changeReason`
   - *Then* hệ thống từ chối (`422`); khi có `changeReason`, ghi bản ghi mới vào `GradeChangeLogs` (`WasPublishedAtChange = true`) và gửi thông báo cho học viên.
3. **Phân gói Pro cho Rubric & Max cho AI:**
   - *Given* trung tâm đang ở gói Free (`Trial`)
   - *When* giáo viên gọi tạo/sửa/nhân bản Rubric
   - *Then* `IEntitlementService.EnsureFeatureAsync("grading.rubrics")` chặn trả `403`, trong khi Không gian chấm chia đôi, Ngân hàng nhận xét và Nhật ký điểm vẫn hoạt động bình thường.

## 4. Ảnh hưởng dữ liệu, Vai trò khác & Migration (Additive-only)

- **Migration:** `20261215083535_AddTeacherPortalPhase3GradingAndRubrics` + file SQL idempotent sẵn sàng cho Supabase tại [`docs/migrations/teacher-portal-phase3-grading-rubrics.sql`](../migrations/teacher-portal-phase3-grading-rubrics.sql):
  - Thêm 3 bảng `ITenantEntity`: `GradingRubrics`, `CommentBankEntries`, `GradeChangeLogs` (kèm composite index có `TenantId` đứng đầu).
  - Thêm cột additive trên `Assignments` (`LatePenaltyPercentPerDay`, `AllowResubmission`, `RubricId`, `GradeReleasePolicy`, `GradesPublishedAt`) và `AssignmentSubmissions` (`LatePenaltyApplied`, `RubricScoresJson`, `IsGradePublished` mặc định `true` để tương thích ngược dữ liệu cũ).
- **Phân gói (Entitlement):**
  - Free (`lms.core`): Không gian chấm chia đôi, Ngân hàng nhận xét, Chính sách nộp trễ/công bố điểm, Nhật ký điểm.
  - Pro (`grading.rubrics`): Rubric nâng cao (tạo/sửa/nhân bản/gắn vào bài tập).
  - Max (`ai.essay_assist`): AI gợi ý chấm tự luận ngay trong không gian chấm.
- **Chạm tối thiểu vai trò khác:**
  - `Student`: `GET /classes/{id}/assignments` trả thêm thông tin rubric (để xem trước khi nộp) và ẩn `MyScore` nếu bài tập chưa công bố theo `GradeReleasePolicy`; tôn trọng `AllowResubmission` khi nộp lại.
- **Kiểm thử tự động:** `TeacherPortalPhase3Tests` (`tests/VinaExam.UnitTests/Application/TeacherPortal/TeacherPortalPhase3Tests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
