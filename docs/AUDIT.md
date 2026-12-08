> [!NOTE]
> **[Archived / Historical Snapshot]** Đây là báo cáo khảo sát sau Giai đoạn 8 (thời điểm hệ thống còn chạy SQL Server, 13 controller, 9 trang). Để xem hiện trạng chính xác sau GĐ 18–19 (PostgreSQL 16, Multi-Tenant, 25 controller, 32 trang), vui lòng đọc [`docs/AUDIT-V2.md`](AUDIT-V2.md).

# Báo cáo Khảo sát Hiện trạng Hệ thống (Audit Report)

> **English Summary:** Full baseline audit of the **VinaExam / EduFlow** codebase (ASP.NET Core 8 Clean Architecture + SQL Server + React/Vite/TS/Tailwind) after Phases 1–8. Covers existing frontend screens, backend API endpoints, domain entities, production-blocking mock UI to remove, i18n (`/vi/...`, `/en/...`) readiness, UI/UX gaps, half-implemented features (backend-only vs UI), and the proposed Phase 9–16 execution order.

---

## 1. Hiện trạng hệ thống (Current State)

### 1.1. Kiến trúc & Công nghệ
- **Backend:** ASP.NET Core 8 (`VinaExam.Domain`, `VinaExam.Application`, `VinaExam.Infrastructure`, `VinaExam.Api`), EF Core 8 + SQL Server 2022, MediatR 12.x, FluentValidation, Mapster, ClosedXML, MailKit (Mailpit local), VietQR + SePay webhook.
- **Frontend (`web/`):** React 18.3, Vite 6, TypeScript 5.7, Tailwind CSS 3.4, TanStack Query 5, Axios, React Router 6. Chưa cài thư viện icon (`lucide-react`), UI primitives (`@radix-ui/*`), hay i18n (`react-i18next`).
- **Hạ tầng & Kiểm thử:** `docker compose up` (SQL Server + API + Web + Mailpit qua `docker-compose.override.yml`), GitHub Actions CI (`build-test`, `build-web`, `docker`), 13 file Unit Tests, 7 file Integration Tests (Testcontainers), Architecture Tests (NetArchTest).

### 1.2. Các màn hình Frontend hiện có (9 trang + 1 Layout)

| Route hiện tại | File | Vai trò | Chức năng hiện có |
| --- | --- | --- | --- |
| `/login` | `LoginPage.tsx` | Public | Form đăng nhập + **khối nút điền nhanh tài khoản demo (mock)** |
| `/student/exams` | `StudentExamsPage.tsx` | Student | Liệt kê kỳ thi đã publish, nút bắt đầu/tiếp tục |
| `/student/attempts/:attemptId` | `TakeExamPage.tsx` | Student | Làm bài toàn trang, đồng hồ đếm ngược, autosave 15s, log chuyển tab, nút nộp bài |
| `/student/attempts/:attemptId/result` | `AttemptResultPage.tsx` | Student | Hiển thị tổng điểm, đạt/chưa đạt, danh sách câu đúng/sai + giải thích |
| `/teacher/questions` | `TeacherQuestionsPage.tsx` | Teacher, Admin | Thêm nhanh câu hỏi `SingleChoice`, lọc độ khó, import `.xlsx`/`.csv`, liệt kê 50 câu |
| `/teacher/exams` | `TeacherExamsPage.tsx` | Teacher, Admin | Tạo nhanh kỳ thi (cố định 1 rule Easy), publish, xem thống kê cơ bản + histogram + phân tích câu hỏi |
| `/admin/classes` | `AdminClassesPage.tsx` | Admin | Form xếp 1 buổi học + danh sách buổi học dạng text |
| `/admin/invoices` | `AdminInvoicesPage.tsx` | Admin | Danh sách hóa đơn, chi tiết VietQR, lịch sử ledger + **nút mô phỏng SePay (mock)** |
| `/parent` | `ParentDashboardPage.tsx` | Parent | Xem tên con, lớp học, tổng hợp điểm danh, danh sách điểm thi gần đây |

### 1.3. Các Endpoint Backend hiện có (13 Controllers)

| Controller | Prefix | Endpoints |
| --- | --- | --- |
| `AuthController` | `/api/v1/auth` | `POST login`, `POST refresh`, `POST logout`, `POST change-password`, `GET me` |
| `UsersController` | `/api/v1/users` | `GET /`, `GET /{id}`, `POST /` |
| `AuditLogsController` | `/api/v1/audit-logs` | `GET /` |
| `SubjectsController` | `/api/v1/subjects` | `GET /`, `POST /`, `POST /{subjectId}/topics` |
| `QuestionsController` | `/api/v1/questions` | `GET /`, `GET /{id}`, `POST /`, `PUT /{id}`, `DELETE /{id}`, `POST /{id}/image`, `POST /import` |
| `ExamsController` | `/api/v1/exams` | `GET /`, `GET /{id}`, `POST /`, `POST /{id}/publish`, `GET /{id}/preview`, `GET /{id}/statistics`, `GET /{id}/question-analytics` |
| `AttemptsController` | `/api/v1` | `POST exams/{id}/attempts/start`, `GET attempts/{id}`, `PUT attempts/{id}/answers`, `POST attempts/{id}/submit`, `POST attempts/{id}/suspicious-events`, `GET attempts/{id}/result` |
| `CoursesController` | `/api/v1` | `GET/POST courses`, `GET/POST classrooms` |
| `ClassesController` | `/api/v1` | `GET/POST classes`, `GET sessions`, `POST classes/{id}/sessions`, `POST classes/{id}/sessions/recurring`, `POST classes/{id}/enrollments`, `PUT sessions/{id}/attendance`, `POST classes/{id}/grades` |
| `ParentPortalController` | `/api/v1/parents` | `POST links`, `GET me/children` |
| `InvoicesController` | `/api/v1/invoices` | `GET /`, `GET /{id}`, `POST /`, `POST /{id}/discount`, `POST /{id}/payments`, `POST /{id}/refunds` |
| `WebhooksController` | `/api/v1/webhooks` | `POST sepay` |
| `SystemController` | `/api/v1/system` | `GET info` |

### 1.4. Các Entity Domain hiện có (23 bảng trong `AppDbContext`)
- **Identity & Audit:** `User`, `RefreshToken`, `AuditLog`.
- **Question Bank & Exam:** `Subject`, `Topic`, `Question`, `QuestionOption`, `Exam`, `ExamMatrixRule`.
- **Exam Taking & Grading:** `ExamAttempt`, `AttemptQuestion`, `AttemptAnswer`, `SuspiciousActivityLog`.
- **Mini LMS:** `Course`, `Classroom`, `ClassGroup`, `ClassSession`, `Enrollment`, `AttendanceRecord`, `ProgressGrade`, `ParentStudentLink`.
- **Billing & Ledger:** `Invoice`, `LedgerEntry`.

---

## 2. Danh sách vấn đề phát hiện

### 2.1. Thành phần Mock UI / Demo cần LOẠI BỎ khỏi Production
1. **`LoginPage.tsx` (dòng 7–12, 30–31, 90–108):**
   - Khối `DEMO_ACCOUNTS` ("Điền nhanh tài khoản demo" với 4 nút `Học sinh`, `Giáo viên`, `Admin`, `Phụ huynh`).
   - State khởi tạo hardcode sẵn `student@vinaexam.vn` / `Student@123`.
   - **Yêu cầu:** Xóa hoàn toàn khối nút demo và để trống ô email/mật khẩu trên production.
2. **`AdminInvoicesPage.tsx` (dòng 29–54, 102–111):**
   - Nút `"Mô phỏng SePay (+1tr)"` gọi thẳng `POST /webhooks/sepay` kèm **API key bí mật hardcode trong bundle client** (`Apikey VinaExam-Local-Dev-SePay-Key`) - lỗ hổng bảo mật nghiêm trọng trên production.
   - Thông báo thành công nhắc `Mailpit http://localhost:8025` và mô tả trang có chữ `"mô phỏng webhook SePay"`.
   - **Yêu cầu:** Xóa hoàn toàn `mockSePayMutation` và nút mô phỏng; thay bằng các thao tác nghiệp vụ thật (`Tạo hóa đơn`, `Áp dụng giảm giá`, `Ghi nhận thanh toán thủ công`, `Hoàn tiền`) đã có sẵn API backend.
3. **`AdminClassesPage.tsx` (dòng 10–11, 65):**
   - Dòng mô tả mang tính hướng dẫn demo kỹ thuật (`"Thử xếp một buổi học trùng giờ... (HTTP 409)"`) và ngày mặc định hardcode `2026-12-10T19:00`.
   - **Yêu cầu:** Thay bằng giao diện quản lý lịch học production thực tế (mặc định ngày hiện tại, mô tả hướng người dùng cuối).

### 2.2. Thiếu Đa ngôn ngữ (`react-i18next`) & URL theo ngôn ngữ (`/vi/...`, `/en/...`)
- Toàn bộ text giao diện đang viết cứng tiếng Việt, xen lẫn các giá trị enum tiếng Anh thô (`Published`, `TooHard`, `SingleChoice`, `InProgress`, `Issued`, `PartiallyPaid`).
- Chưa cài `i18next` + `react-i18next`, chưa có cấu trúc `web/src/messages/vi.json` và `web/src/messages/en.json`.
- Router chưa hỗ trợ prefix ngôn ngữ `/:lang/...` (`/vi/...`, `/en/...`), chưa đồng bộ `i18n.language` với URL, và `api.ts` đang dùng `window.location.href = '/login'` (làm mất prefix ngôn ngữ khi hết phiên).
- `web/nginx.conf` đã có `try_files $uri $uri/ /index.html;` nên sẵn sàng cho SPA route `/vi/...` và `/en/...`.

### 2.3. Vấn đề UI/UX & Kiến trúc Frontend
1. **Chưa có Design System:** Dùng màu `indigo-600`/`slate-*` rải rác, không có CSS variables design tokens, không hỗ trợ Dark mode, dùng emoji (`⏱`, `📝`, `🎯`, `⚠`, `←`) thay vì bộ icon chuẩn (`lucide-react`).
2. **Layout & Điều hướng yếu:**
   - Top bar đơn giản, không có sidebar thu gọn, không có mobile drawer (nav tràn trên mobile).
   - Thiếu ô tìm kiếm toàn cục, trung tâm thông báo, menu avatar (Hồ sơ, Đổi mật khẩu, Chuyển ngôn ngữ, Chuyển Dark/Light mode).
   - Thiếu `RoleGuard` / phân quyền route trên frontend (học sinh có thể gõ trực tiếp `/admin/invoices` và nhận lỗi 403 thay vì được điều hướng đúng).
3. **Thiếu 4 trạng thái chuẩn (Loading / Empty / Error / Success):**
   - Trạng thái loading chỉ là text trần (`"Đang tải..."`), không có `Skeleton`.
   - Hầu hết trang không có `EmptyState` khi danh sách rỗng (màn hình trắng).
   - Nhiều `useQuery` không bắt `isError` / không có `ErrorState` kèm nút "Thử lại".
4. **Form & Tương tác chưa đạt chuẩn production:**
   - Không map lỗi chi tiết từng trường từ `ProblemDetails.errors` của backend vào đúng ô input.
   - Không có cảnh báo khi rời trang đang nhập dở.
   - Không có `ConfirmDialog` cho thao tác nhạy cảm (đặc biệt: bấm `"Nộp bài"` trong `TakeExamPage` nộp ngay lập tức không hỏi xác nhận!).
   - Không có phân trang (`Pagination`) dù backend trả về `PagedResult<T>` (đang hardcode `page=1&pageSize=50`).
5. **Các màn hình đặc biệt chưa đạt chuẩn:**
   - **`TakeExamPage`:** Vẫn hiển thị bên trong `Layout` có top menu; hiển thị tất cả câu hỏi theo chiều dọc không có bảng điều hướng lưới số; chưa có nút đánh dấu câu xem lại; chưa phân biệt trạng thái autosave ("Đang lưu..." / "Đã lưu lúc..." / "Mất kết nối"); đồng hồ chỉ đổi đỏ ở 60s (thiếu mức cam ở 5 phút).
   - **`AttemptResultPage`:** Chưa có biểu đồ so sánh với trung bình lớp; chưa hiển thị đáp án học sinh chọn so với đáp án đúng.
   - **`TeacherExamsPage`:** Form tạo kỳ thi bị giới hạn cứng 1 rule `Easy`, tự lấy `subjects[0]` và `topics[0]`, không cho cấu hình nhiều dòng ma trận; chưa render bảng xếp hạng (`leaderboard`) dù API đã trả về; biểu đồ màu indigo chưa theo phong cách tối giản đơn sắc.
   - **`AdminClassesPage`:** Chỉ hiển thị danh sách text, chưa có lịch tuần/tháng dạng Google Calendar.
   - **`AdminInvoicesPage`:** Bố cục chưa giống hóa đơn thực tế, chưa tự refresh khi trạng thái thanh toán thay đổi.

### 2.4. Chức năng "nửa vời" (Backend đã có API nhưng Frontend chưa có UI)

| Module | Endpoint Backend đã có | Tình trạng Frontend |
| --- | --- | --- |
| **Auth / Profile** | `GET /auth/me`, `POST /auth/change-password` | Chưa có màn hình Hồ sơ & Đổi mật khẩu |
| **Users (Admin)** | `GET /users`, `GET /users/{id}`, `POST /users` | Hoàn toàn chưa có UI |
| **Audit Logs** | `GET /audit-logs` | Hoàn toàn chưa có UI |
| **Subjects & Topics** | `POST /subjects`, `POST /subjects/{id}/topics` | Chưa có UI tạo môn học / chủ đề |
| **Questions** | `PUT /questions/{id}`, `DELETE /questions/{id}`, `POST /questions/{id}/image`, hỗ trợ `MultipleChoice`, `explanation`, filter `search`/`topicId`/`type` | UI chỉ tạo được `SingleChoice`, không sửa/xóa, không upload ảnh, không nhập giải thích, không tìm kiếm/phân trang, chỉ hiện lỗi dòng đầu khi import |
| **Exams** | `GET /exams/{id}`, `GET /exams/{id}/preview`, `leaderboard` trong `statistics` | Chưa có chi tiết/xem trước đề, chưa cấu hình ma trận đầy đủ, chưa hiện leaderboard |
| **Courses & Classrooms** | `GET/POST /courses`, `POST /classrooms` | Chưa có UI quản lý khóa học & phòng học |
| **Classes & Schedule** | `POST /classes`, `POST /classes/{id}/sessions/recurring`, `POST /classes/{id}/enrollments`, `PUT /sessions/{id}/attendance`, `POST /classes/{id}/grades` | Chưa có UI tạo lớp, xếp lịch định kỳ, ghi danh, điểm danh buổi học, nhập điểm quá trình |
| **Parent Portal** | `POST /parents/links`, `progressGrades` trong `GET /parents/me/children`, `GET /invoices` (đã hỗ trợ Parent) | Chưa có UI liên kết phụ huynh–học sinh; trang phụ huynh chưa hiển thị `progressGrades` và hóa đơn học phí của con |
| **Invoices & Billing** | `POST /invoices`, `POST /invoices/{id}/discount`, `POST /invoices/{id}/payments`, `POST /invoices/{id}/refunds`, `GET /invoices` cho Student/Parent | Admin chưa có UI tạo hóa đơn / giảm giá / thu tiền mặt / hoàn tiền; Student & Parent chưa có trang xem hóa đơn của mình |
| **Dashboards** | Dữ liệu từ các endpoint hiện có | Chưa có trang Dashboard tổng quan riêng cho từng role (`Admin`, `Teacher`, `Student`, `Parent`) |

---

## 3. Đề xuất thứ tự thực hiện (Roadmap Giai đoạn 9 → 16)

Để không phải làm lại hai lần, **`react-i18next` + định tuyến `/vi/...`, `/en/...` (`messages/vi.json`, `messages/en.json`)** và việc **loại bỏ toàn bộ mock UI** sẽ được tích hợp ngay từ **Giai đoạn 9 & 10**:

1. **Giai đoạn 9 - Nền tảng UI, i18n & Production Auth/Dashboard (chưa đổi backend):**
   - Cài đặt `lucide-react`, `@radix-ui/*`, `i18next`, `react-i18next`, `clsx`, `tailwind-merge`.
   - Thiết lập Design System chuẩn Google tối giản (`--bg`, `--surface`, `--border`, `--text`, semantic colors, typography Inter, pill buttons, Dark mode toggle + `prefers-color-scheme`) và thư mục `web/src/components/ui/` đầy đủ các component bắt buộc + trang `/dev/design-system` (chỉ bật ở `import.meta.env.DEV`).
   - Thiết lập `react-i18next` với `web/src/messages/vi.json` và `web/src/messages/en.json`, cấu trúc route `/:lang/...` (`/vi/...`, `/en/...`), tự động redirect `/` → `/vi/...`, giữ nguyên ngôn ngữ khi refresh/401, có nút chuyển đổi `VI / EN` trên top bar.
   - Xây dựng AppShell mới (top app bar tối giản + collapsible sidebar + mobile drawer + role-based menu + `RoleGuard`).
   - Làm lại `LoginPage` (**xóa sạch `DEMO_ACCOUNTS` và credentials hardcode**), xây dựng 4 trang Dashboard riêng theo role (`Admin`, `Teacher`, `Student`, `Parent`) và trang Hồ sơ / Đổi mật khẩu (dùng API `GET /auth/me`, `POST /auth/change-password` có sẵn).

2. **Giai đoạn 10 - Làm lại toàn bộ module hiện có theo Design System & hoàn thiện UI cho các API đã có:**
   - **Exam (Student):** Làm lại `StudentExamsPage`, `TakeExamPage` (focus mode không menu thừa, đồng hồ 3 mức màu, lưới điều hướng câu hỏi, đánh dấu xem lại, trạng thái autosave/offline, `ConfirmDialog` tóm tắt câu chưa làm), `AttemptResultPage` (điểm lớn, biểu đồ so sánh, chi tiết câu hỏi + giải thích).
   - **Exam & Question Bank (Teacher):** Hoàn thiện `TeacherQuestionsPage` (tạo/sửa/xóa, `MultipleChoice`, giải thích, upload ảnh, tìm kiếm/lọc/phân trang, quản lý môn/chủ đề, báo cáo lỗi import đầy đủ theo dòng) và `TeacherExamsPage` (cấu hình ma trận nhiều dòng, xem trước đề `preview`, biểu đồ đơn sắc, bảng xếp hạng).
   - **LMS (Admin/Teacher/Parent):** Hoàn thiện quản lý Khóa học, Phòng học, Lớp học, Ghi danh, Xếp lịch đơn & định kỳ (bỏ text demo), Lịch dạng tuần/tháng kiểu Google Calendar, Điểm danh buổi học, Nhập điểm quá trình, Liên kết phụ huynh, và bổ sung điểm quá trình + hóa đơn vào `ParentDashboardPage`.
   - **Billing (Admin/Student/Parent):** **Xóa sạch nút mô phỏng SePay & API key hardcode**, thay bằng UI nghiệp vụ thật (tạo hóa đơn, giảm giá, ghi nhận thanh toán thủ công, hoàn tiền, giao diện hóa đơn chuẩn + VietQR + tự động polling cập nhật trạng thái thanh toán), mở màn hình hóa đơn cho Student & Parent.
   - **Admin Users:** Bổ sung màn hình quản lý người dùng (`GET/POST /users`) đã có sẵn API.

3. **Giai đoạn 11 - B3 P0 Nền tảng:**
   - Hệ thống thông báo (in-app + Outbox + email Mailpit, chuông thông báo, bật/tắt theo loại), Quên mật khẩu / Đặt lại mật khẩu / Xác thực email, Hồ sơ cá nhân + Avatar, Audit Log UI (`GET /audit-logs`), Import người dùng từ CSV, khôi phục bản ghi soft-delete, Dashboard tổng quan số liệu thật cho Admin.

4. **Giai đoạn 12 - B1 Ngân hàng câu hỏi & Cấu hình kỳ thi (P0):**
   - Loại câu hỏi mới theo Strategy pattern (`TrueFalse`, `FillInTheBlank`, `Essay`, `Matching`, `Ordering`), Tag/nhãn + đếm số lần sử dụng, cửa sổ mở/đóng đề, số lần làm tối đa, điểm âm tùy chọn, chính sách hiển thị kết quả, gán kỳ thi theo lớp/học sinh + mã truy cập (`accessCode`), thời gian bổ sung (`accommodation`).

5. **Giai đoạn 13 - B1 Chấm tay, Phúc khảo, Chống gian lận & Phân tích (P0 + P1 chọn lọc):**
   - Hàng đợi chấm tự luận + audit log, quy trình phúc khảo (appeal), mở rộng sự kiện chống gian lận + điểm nghi ngờ (suspicion score) + dòng thời gian sự kiện + chặn đăng nhập đồng thời nhiều thiết bị khi làm bài, Item Analysis (độ khó, độ phân biệt, tần suất đáp án nhiễu, thời gian trung bình), báo cáo Excel/PDF, chứng chỉ PDF (P1).

6. **Giai đoạn 14 - B2 Học tập & Lớp học mở rộng (P0):**
   - Thông báo lớp (announcements), tài liệu học tập theo chương (upload Local/Cloudinary), bài tập (assignment) + chấm điểm, Sổ điểm tổng hợp (Gradebook) + xuất Excel, lịch tuần/tháng theo role + xuất `.ics`, giới hạn sĩ số + danh sách chờ (waitlist) + chuyển lớp/bảo lưu/học bù, điểm danh mở rộng + cảnh báo chuyên cần.

7. **Giai đoạn 15 - B2 Tài chính mở rộng (P0 + P1 chọn lọc):**
   - Kế hoạch trả góp (installment plan), BackgroundService nhắc hạn & đánh dấu quá hạn, biên lai/hóa đơn PDF, báo cáo doanh thu theo tháng/lớp/giáo viên + công nợ + dashboard tài chính, quy trình duyệt hoàn tiền (P1).

8. **Giai đoạn 16 - P1/P2 chọn lọc, Tối ưu hiệu năng, Bảo mật & Hoàn thiện tài liệu:**
   - Tìm kiếm toàn cục, KaTeX/code block, đọc hiểu theo đoạn văn (P1), kiểm tra index/N+1 query, bảo mật, cập nhật đầy đủ `README.md`, `ARCHITECTURE.md`, `DECISIONS.md`, `DEPLOYMENT.md`, seed data demo đầy đủ cho các tính năng mới, chạy lại load test k6.

---

## 4. Các điểm cần xác nhận trước khi bắt đầu Giai đoạn 9

1. **Định tuyến đa ngôn ngữ (`react-i18next`):**
   - Mặc định truy cập `/` sẽ tự động chuyển hướng sang `/vi/...` (và hỗ trợ `/en/...`, lưu lựa chọn ngôn ngữ của người dùng vào `localStorage`), toàn bộ chuỗi UI đọc từ `web/src/messages/vi.json` và `web/src/messages/en.json`. Bạn có đồng ý cấu trúc này không?
2. **Thương hiệu hiển thị trên UI:**
   - Repo hiện dùng tên **VinaExam** (trong code, API, Docker, mã hóa đơn `VEX...`), còn đề bài gọi là **EduFlow**. Bạn muốn giữ tên hiển thị trên UI là **VinaExam** hay đổi tên hiển thị sang **EduFlow** (vẫn giữ nguyên namespace/API `VinaExam` ở backend)?
3. **Thứ tự Giai đoạn 9 → 10:**
   - Xác nhận triển khai **Giai đoạn 9** trước (Design System + `react-i18next` + `/vi/...` + AppShell mới + Login production không mock + 4 Dashboard + trang Hồ sơ/Đổi mật khẩu), sau đó sang **Giai đoạn 10** (làm lại toàn bộ Exam, LMS, Billing, Users & xóa sạch nút mock SePay).
