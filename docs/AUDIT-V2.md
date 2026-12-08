# Báo Cáo Khảo Sát Hệ Thống V2 — Tiền Triển Khai Giai Đoạn 19–26 (`AUDIT-V2`)

> **Trạng thái:** Khảo sát chỉ đọc (Bước 0) — **chưa chỉnh sửa mã nguồn**.  
> **Phạm vi:** Toàn bộ solution `.NET 8` (`Domain`, `Application`, `Infrastructure`, `Api`, 3 project test), frontend `web/` (32 trang React/TS), Docker Compose, GitHub Actions CI, k6 load tests và toàn bộ thư mục `docs/`.
>
> **English Summary:** Comprehensive read-only baseline audit of **VinaExam** prior to Phases 19–26 (operational readiness for 50–100 real users). Verifies or corrects every baseline claim against source code, inventories all **154 API endpoints across 25 controllers** (144 currently unprotected by rate limiting), exposes critical database/query bottlenecks (**5 Cartesian-explosion `.Include()` queries**, N+1 loops, **18 missing composite index groups**, unbounded lists, and Supabase pooler gaps), audits all **32 frontend pages** against the 4 UI states (Loading/Empty/Error/Success) + exam-room timer/autosave bugs + i18n gaps, documents all **docs/config drifts** (including broken SQL Server `docker-compose*.yml` and `appsettings.Development.json`), lists **high-severity pre-existing bugs** discovered in code, and proposes a refined Phase 19–26 execution sequence awaiting user confirmation.

---

## 0. Số Liệu Thực Tế Đã Xác Minh Từ Mã Nguồn (Ground-Truth Snapshot)

| Thành phần | Số lượng thực tế | Bằng chứng trong mã nguồn |
| --- | --- | --- |
| **Backend Controllers / Action Endpoints** | **25 controllers / 154 endpoints** (+ `/health/live`, `/health/ready`, `/swagger`) | `src/VinaExam.Api/Controllers/V1/*.cs`, `src/VinaExam.Api/DependencyInjection.cs:78-105` |
| **Endpoint có Rate Limiting** | **10 / 154** (`auth`: 7, `registration`: 3) — **144 chưa có** | `src/VinaExam.Api/DependencyInjection.cs:146-202` |
| **Domain Entities / `DbSet<T>`** | **47** (**37** `ITenantEntity` + **5** `IOptionalTenantEntity` + **5** Global) | `src/VinaExam.Infrastructure/Persistence/AppDbContext.cs` |
| **Entity có Optimistic Concurrency (`xmin`)** | **4 / 47** (`ExamAttempt`, `Invoice`, `User`, `TenantSignupRequest`) | `ExamAttempt.cs:74`, `Invoice.cs:120`, `User.cs:39`, `TenantSignupRequest.cs:80` |
| **Database Provider & Migrations** | **PostgreSQL 16 (Npgsql 8.0.11)**, **8 migrations** (`InitialPostgres` → ...) | `Directory.Packages.props:19`, `Infrastructure/DependencyInjection.cs:116` |
| **Background Services** | **5 workers** (`AutoSubmit`, `OutboxEmail`, `OverdueInvoice`, `ExpiredRegistration`, `TenantSignupLifecycle`) | `src/VinaExam.Infrastructure/DependencyInjection.cs:76-80` |
| **Frontend Pages (`web/src/pages/`)** | **32 trang** (React 18.3, Vite 6, TS 5.7 strict, Tailwind 3.4, TanStack Query 5) | `web/src/App.tsx`, `web/package.json` |
| **Backend Tests (`tests/`)** | **43 file / 133 `[Fact]`/`[Theory]`** (2 Arch/7, 26 Unit/100, 15 Integration/26) | `tests/VinaExam.*Tests/` (Testcontainers `postgres:16-alpine`) |
| **Frontend Tests / Linter** | **0 test** (không có Vitest, Playwright, ESLint) | `web/package.json:6-10` |

---

## 1. Xác Nhận / Bác Bỏ Từng Điểm Ở Mục 0

| # | Nhận định ở Mục 0 | Kết luận | Bằng chứng & Chi tiết bổ sung từ mã nguồn |
| --- | --- | :---: | --- |
| 1 | Backend .NET 8, Clean Architecture 4 project, MediatR + FluentValidation + **Mapster** | **Xác nhận 1 phần / Bác bỏ Mapster** | .NET 8 (`net8.0`, SDK `8.0.402`), 4 project được NetArchTest kiểm tra, `MediatR` 12.4.1 + `ValidationBehavior`, `FluentValidation` 11.11.0. **Tuy nhiên `Mapster` 7.4.0 có khai báo ở `Directory.Packages.props:14` & `VinaExam.Application.csproj:16` nhưng có `0` lượt sử dụng trong toàn bộ `src/`** (mọi DTO đều map thủ công). |
| 2 | EF Core 8 + **PostgreSQL (Npgsql)**; docs cũ còn nhắc SQL Server | **Xác nhận + PHÁT HIỆN NGHIÊM TRỌNG** | Code dùng `UseNpgsql` 8.0.11. **Không chỉ docs lệch**, mà `docker-compose.yml`, `docker-compose.override.yml`, `docker-compose.prod.yml`, `.env.example`, `src/VinaExam.Api/appsettings.Development.json:4` và `.github/workflows/ci.yml:93-94` **vẫn cấu hình SQL Server 2022** → lệnh `docker compose up` hiện **đang hỏng**! |
| 3 | Multi-tenant (`TenantId` + global query filter + interceptor + NetArchTest) | **Xác nhận (có 2 lỗ hổng nhỏ)** | 37 `ITenantEntity` + 5 `IOptionalTenantEntity` có filter kết hợp `TenantId` + `!IsDeleted`. `TenancyArchitectureTests` bảo vệ `DbSet` và cấm `.IgnoreQueryFilters()` ở `Application`. **Lưu ý:** (a) `TenantSaveChangesInterceptor.cs:91-101` chưa chặn đổi `TenantId` mới sang tenant khác trên `IOptionalTenantEntity` khi `Modified`; (b) `PlatformSubscriptionInvoice` có `TenantId` nhưng là bảng global nên phụ thuộc lọc tay. |
| 4 | JWT + refresh rotation, Outbox email, 5 BackgroundService, ProblemDetails, API versioning, Serilog, `/health/live` & `/health/ready`, Testcontainers | **Xác nhận (kèm điểm yếu)** | Đủ cả 8 thành phần. **Điểm yếu phát hiện:** (a) `RefreshToken` thiếu `xmin` (race condition khi 2 tab refresh cùng lúc); (b) `ProcessSePayWebhook.cs:103` vẫn gửi email trực tiếp qua `IEmailSender` với tiêu đề `[VinaExam]` cứng, chưa qua Outbox; (c) `/health/ready` mới kiểm tra mỗi DB; (d) `AddDataProtection()` (`Infrastructure/DependencyInjection.cs:83`) chưa persist key vào DB → restart container Render/Docker prod (`read_only: true`) sẽ không giải mã được `Tenants.SePayApiKeyEncrypted`! |
| 5 | Frontend React + Vite + TS + Tailwind (Vercel), API Render, DB Supabase, Cloudinary, SePay + VietQR | **Xác nhận** | `web/vercel.json`, `CloudinaryFileStorageService`, `VietQrService`, `WebhooksController` (tenant + platform). **Phát hiện thêm:** `LocalFileStorageService` trả `/uploads/...` nhưng API chưa gọi `app.UseStaticFiles()`; `MaxStorageBytes` chưa được theo dõi/chặn thật; giá gói trên Landing Page (`legalEntity.ts`) lệch với DB (`DevDataSeeder.cs`). |
| 6 | Rate limiting hiện chỉ có 2 policy fixed-window theo IP (`AuthPolicyName`, `RegistrationPolicyName`) | **Xác nhận + Đính chính nhẹ** | Đúng 2 policy (`Api/DependencyInjection.cs:175-198`): `auth` theo IP (`15/60s`) và `registration` theo **`{slug}:{ip}`** (không chỉ IP). Chỉ áp cho **10/154 endpoint**; 429 thiếu header `Retry-After`. **Quan trọng:** `app.UseRateLimiter()` (dòng 85) đang chạy **trước** `UseAuthentication()` (dòng 86) & `TenantResolutionMiddleware` (dòng 87) → bắt buộc đổi thứ tự pipeline khi phân vùng theo `userId`/`tenantId`. |
| 7 | Chưa có: caching, response compression, correlation id, Idempotency-Key, 2FA, `UseForwardedHeaders`, `ExecuteUpdate`/`ExecuteDelete`, `AsSplitQuery`, coverage gate, E2E test; `LOAD_TESTING.md` bảng trống | **Xác nhận 10/11; Đính chính Idempotency-Key** | - Caching, Response Compression, `X-Request-Id`, 2FA, `UseForwardedHeaders`, `ExecuteUpdate`/`ExecuteDelete`, `AsSplitQuery`, Coverage gate (CI chỉ collect, không có ngưỡng/ReportGenerator), E2E Playwright, Vitest: **0 chỗ (xác nhận 100%)**.<br>- **Idempotency-Key:** Chưa có HTTP middleware (`Idempotency-Key` header), nhưng đã có idempotency ở tầng DB cho `LedgerEntry` và `PlatformSubscriptionInvoice`.<br>- `docs/LOAD_TESTING.md:33-34`: Cả 2 dòng đều ghi `*(chưa chạy)*`. |
| 8 | API kỳ thi: có tạo/xem/publish/preview/thống kê/item-analysis/accommodations; chưa có sửa/xóa/nhân bản, gán nhiều lớp, đổi đáp án chấm lại, giám sát trực tiếp | **Xác nhận + 3 bug tiềm ẩn** | Đủ 12 endpoint `ExamsController` + 6 `AttemptsController` + 7 `GradingController`. Chưa có `PUT/DELETE/clone/archive/regrade/live-monitor/question-report/multi-assign`. `Exam.Unpublish()` có sẵn ở Domain nhưng **0 caller**. **Bug phát hiện:** (1) `Exam.ResultPolicy` & `ShowCorrectAnswers` **không hề được kiểm tra** trong `GetAttemptResult.cs`; (2) `ExamAttempt.Start` không kẹp `ExpiresAt <= Exam.EndsAt`; (3) sửa câu hỏi (`PUT /questions/{id}`) xóa cứng `QuestionOptions` cũ làm hỏng dữ liệu bài thi lịch sử! |
| 9 | API lớp học: có tạo lớp/buổi (đơn & lặp)/ghi danh/điểm danh/điểm quá trình/waitlist/iCal; chưa có sửa/hủy lớp, dời/hủy buổi, dạy thay, dạy bù, chuyển lớp, bảo lưu, nghỉ lễ | **Xác nhận + Đính chính nhẹ** | `ScheduleConflictDetector` đã có và đã nối (dù batch check chưa check trùng giáo viên nội bộ batch). **Dạy thay:** hiện chỉ chọn được `SubstituteTeacherId` **lúc tạo buổi**, chưa đổi được trên buổi đã tạo và chưa tách GV chính/dạy thay. **Waitlist/OnHold/Dropped:** Domain đã viết sẵn `PromoteFromWaitlist()`, `PutOnHold()`, `Drop()`, `Complete()` nhưng **0 caller**! **iCal:** bắt buộc JWT (không subscribe được qua token) và khi bỏ trống `classGroupId` sẽ xuất lịch toàn trung tâm. |

---

## 2. Các Lỗi Tiềm Ẩn Nghiêm Trọng Phát Hiện Trong Lúc Khảo Sát (Pre-Existing Bugs)

Ngoài các thiếu sót trong danh sách Mục 0, quá trình đọc code phát hiện **12 lỗi/rủi ro thực tế đang tồn tại trong hệ thống**:

| Mức độ | Vị trí | Mô tả lỗi | Giai đoạn xử lý đề xuất |
| :---: | --- | --- | :---: |
| **P0 (Blocker)** | `docker-compose*.yml`, `.env.example`, `appsettings.Development.json:4` | Toàn bộ cấu hình Docker & Dev connection string vẫn trỏ **SQL Server**, trong khi API chạy **Npgsql (PostgreSQL)** → `docker compose up` lỗi ngay khi khởi động. | **GĐ 19 (đầu tiên)** |
| **P0 (Bảo mật)** | `src/VinaExam.Application/Features/Attempts/GetAttemptResult.cs:61-73` | `Exam.ResultPolicy` (`Hidden`, `AfterExamCloses`) và `Exam.ShowCorrectAnswers` **không bao giờ được kiểm tra** → học sinh luôn xem được điểm và đáp án đúng ngay cả khi giáo viên ẩn kết quả! | **GĐ 21 / 22** (hoặc hotfix sớm ở GĐ 19) |
| **P0 (Toàn vẹn DL)** | `src/VinaExam.Application/Features/Questions/ManageQuestions.cs:140-153` | `PUT /questions/{id}` xóa cứng `QuestionOptions` và sửa trực tiếp `Question` → làm hỏng snapshot/kết quả các bài thi đã làm trước đó. | **GĐ 21 (A2)** |
| **P0 (Phòng thi)** | `web/src/pages/TakeExamPage.tsx:121-134, 159-169` | (1) `saveAnswers()` nuốt lỗi không throw lại → bấm Nộp bài khi autosave fail vẫn gửi `POST /submit` với đáp án cũ trên server; (2) `useEffect` timer đặt `[remainingSeconds, submitMutation]` làm clear/recreate `setInterval` liên tục mỗi lần gõ phím gây lệch giờ; (3) Hết giờ mà submit lỗi sẽ tạo vòng lặp gọi API liên tục (retry storm). | **GĐ 22 (A3)** |
| **P0 (Vận hành)** | `src/VinaExam.Infrastructure/DependencyInjection.cs:83`, `docker-compose.prod.yml` | `AddDataProtection()` lưu khóa cục bộ trong container ephemeral (`read_only: true` ở prod) → restart container trên Render sẽ không giải mã được `Tenants.SePayApiKeyEncrypted` của trung tâm. | **GĐ 19** |
| **P1 (Vận hành)** | `src/VinaExam.Api/Common/TenantLockEnforcementMiddleware.cs:27-32` | Suffix allowlist ghi `"/report.csv"` và `"/gradebook.csv"`, nhưng route thực tế là `/report/csv` và `/gradebook/csv` → Admin tenant bị `Locked` bị chặn export CSV dù nằm trong narrow zone! | **GĐ 19** |
| **P1 (Worker)** | `src/VinaExam.Infrastructure/BackgroundServices/TenantSignupLifecycleWorker.cs:124-129, 183-188` | `.Take(100)` **không có `.OrderBy()` và không lọc ngày hết hạn** → khi có >100 tenant Trial/Paid, các tenant quá hạn phía sau có thể bị bỏ sót vĩnh viễn (starvation). | **GĐ 20 / 26** |
| **P1 (Routing)** | `web/src/App.tsx:82-89`, `web/src/i18n/index.ts:38-56`, `OverdueInvoiceReminderWorker.cs:93` | (1) `replaceLocaleInPath()` chỉ xử lý `/:lang/...`, bấm đổi ngôn ngữ tại `/t/sunshine/en/login` sinh URL sai `/vi/t/sunshine/en/login`; (2) Email nhắc nợ sinh link `/t/{slug}/vi/student/invoices` nhưng `App.tsx` chỉ map route auth dưới `/t/:slug/:lang` nên bị redirect về trang chủ. | **GĐ 19 / 23** |
| **P1 (Nghiệp vụ)** | `src/VinaExam.Application/Features/Lms/LmsLearningFeatures.cs:449-452` | `GetClassGradebookQueryHandler` tính điểm thi bằng trung bình **tất cả** bài thi của học sinh trong tenant, không lọc theo lớp (`Exam.AssignedClassGroupId`). | **GĐ 23 (A4)** |
| **P1 (UI/i18n)** | `web/src/components/Layout.tsx:239, 423`, `web/src/pages/VerifyEmailPage.tsx:46` | (1) `navItems` `useMemo` thiếu `pendingCount`/`pendingSignupCount` nên badge số đơn chờ duyệt không bao giờ cập nhật; (2) thiếu key `roles.SuperAdmin` trong `vi.json`/`en.json`; (3) `VerifyEmailPage` & `VerifySignupEmailPage` đưa `isEn` vào deps `useEffect` → đổi ngôn ngữ sẽ POST lại token dùng 1 lần. | **GĐ 19 / 25** |
| **P1 (Kinh doanh)** | `web/src/config/legalEntity.ts:88-137` vs `DevDataSeeder.cs:94-116` | Giá & hạn mức gói trên Landing Page (Pro 490k/5GB, Max 990k/2000 users/20GB) **lệch** với giá thanh toán thật ở Backend (Pro 499k/10GB, Max 1.290k/5000 users/100GB). | **GĐ 19** |
| **P1 (Bảo mật)** | `src/VinaExam.Infrastructure/Persistence/Interceptors/TenantSaveChangesInterceptor.cs:91-101` | Chưa kiểm tra `newTenantId != currentTenantId` trên `IOptionalTenantEntity` khi `Modified` (nguy cơ đổi `TenantId` bản ghi sang tenant khác nếu handler quên chặn). | **GĐ 19** |

---

## 3. Kiểm Toán Rate Limiting — Danh Sách Đầy Đủ 154 Endpoint (144 Chưa Có Rate Limit)

### 3.1 Hiện trạng
- **Chỉ 10 / 154 endpoint** có `[EnableRateLimiting]`:
  - Policy `"auth"` (FixedWindow, `IP`, 15 req / 60s): `POST /auth/login`, `POST /auth/refresh`, `POST /auth/forgot-password`, `POST /auth/reset-password`, `POST /onboarding/invitations/accept`, `POST /registration/verify-email`, `POST /signup/verify-email`.
  - Policy `"registration"` (FixedWindow, `{slug}:{ip}`, 15 req / 60s): `POST /registration/register`, `POST /signup`, `POST /signup/resend-verification`.
- **144 / 154 endpoint còn lại KHÔNG có bất kỳ giới hạn nào** (không có `GlobalLimiter`, không giới hạn AI, upload file, export CSV, autosave, start/submit thi, webhook SePay, hay endpoint công khai `GET /plans`, `GET /tenants/public/{slug}`, `GET /system/info`).
- **Điểm nghẽn kiến trúc cần sửa trước khi thêm policy (GĐ 19):**
  1. Thiếu `UseForwardedHeaders` → sau proxy của Render, mọi request đều chung 1 IP của proxy (`10.x.x.x`), khiến 1 user bị khóa sẽ khóa luôn toàn bộ người dùng khác!
  2. `app.UseRateLimiter()` đang nằm **trước** `app.UseAuthentication()` và `TenantResolutionMiddleware` (`Api/DependencyInjection.cs:85-88`) → cần chuyển xuống **sau** `TenantResolutionMiddleware` để policy `api-default`, `exam-autosave`, `exam-start-submit`, `heavy-export`, `ai`, `upload`, `live-monitor` có thể partition theo `userId` và `tenantId` (vẫn dùng IP/slug cho các endpoint anonymous).
  3. `OnRejected` chưa trả header `Retry-After` và chưa có mã lỗi ổn định trong `ProblemDetails`.

### 3.2 Bảng toàn bộ 25 Controllers & 144 Endpoint chưa có Rate Limit (kèm đề xuất ánh xạ Policy B1)

| Controller | Tổng EP | Đã có RL | Chưa có RL | Danh sách Endpoint chưa có Rate Limit | Policy B1 đề xuất |
| --- | :---: | :---: | :---: | --- | --- |
| `AdminController` | 2 | 0 | **2** | `GET /admin/deleted-records`, `POST /admin/deleted-records/{entityType}/{id}/restore` | `api-default` |
| `AiAssistantController` | 4 | 0 | **4** | `GET /ai/quota` (`api-default`); `POST /ai/generate-questions`, `POST /ai/assist-grading`, `POST /ai/study-plan` | `ai` (Sliding window / `tenantId`) |
| `AttemptsController` | 6 | 0 | **6** | `POST /exams/{id}/attempts/start`, `POST /attempts/{id}/submit` (`exam-start-submit`); `PUT /attempts/{id}/answers`, `POST /attempts/{id}/suspicious-events` (`exam-autosave`); `GET /attempts/{id}`, `GET /attempts/{id}/result` (`api-default`) | `exam-start-submit`, `exam-autosave`, `api-default` |
| `AuditLogsController` | 1 | 0 | **1** | `GET /audit-logs` | `api-default` |
| `AuthController` | 9 | 4 | **5** | `POST /auth/logout` (`auth` hoặc `api-default`), `POST /auth/change-password`, `GET /auth/me`, `PUT /auth/me` (`api-default`), `POST /auth/me/avatar` (`upload`) | `api-default`, `upload` |
| `ClassesController` | 8 | 0 | **8** | `GET/POST /classes`, `GET /sessions`, `POST /classes/{id}/sessions`, `POST /classes/{id}/sessions/recurring`, `POST /classes/{id}/enrollments`, `PUT /sessions/{id}/attendance`, `POST /classes/{id}/grades` | `api-default` |
| `CoursesController` | 4 | 0 | **4** | `GET/POST /courses`, `GET/POST /classrooms` | `api-default` |
| `ExamsController` | 12 | 0 | **12** | `GET /exams/{id}/report/csv` (`heavy-export`); 11 endpoint còn lại (`GET/POST /exams`, `GET /{id}`, `POST /{id}/publish`, `GET /{id}/preview`, `statistics`, `question-analytics`, `item-analysis`, `GET/PUT/DELETE accommodations`) | `heavy-export`, `api-default` |
| `GradingController` | 7 | 0 | **7** | `GET /grading/queue`, `POST /grading/answers/{id}`, `POST/GET /appeals`, `POST /appeals/{id}/resolve`, `GET /attempts/flagged`, `POST /attempts/{id}/review` | `api-default` |
| `InvoicesController` | 12 | 0 | **12** | `GET /invoices/financial-summary` (`heavy-export`); 11 endpoint còn lại (`GET/POST /invoices`, `GET /{id}`, `discount`, `payments`, `refunds`, `GET/POST installments`, `GET/POST refund-requests`, `resolve`) | `heavy-export`, `api-default` |
| `LmsLearningController` | 14 | 0 | **14** | `GET /classes/{id}/gradebook/csv`, `GET /sessions/ical` (`heavy-export`); 12 endpoint còn lại (announcements, materials, assignments, submissions, grade, gradebook, weights, waitlist) | `heavy-export`, `api-default` |
| `NotificationsController` | 5 | 0 | **5** | `GET /notifications`, `POST /{id}/read`, `POST /read-all`, `GET/PUT /preferences` | `api-default` |
| `OnboardingController` | 10 | 1 | **9** | `GET/POST /invitations`, `POST /invitations/{id}/revoke`, `GET/POST /classes/{id}/join-codes`, `POST /join-codes/{id}/revoke`, `POST /join-class`, `POST /students/{id}/parent-link-code`, `POST /parent-link` | `api-default` |
| `ParentPortalController` | 2 | 0 | **2** | `POST /parents/links`, `GET /parents/me/children` | `api-default` |
| `PlansController` | 1 | 0 | **1** | `GET /plans` *(Anonymous)* | `public-form` / `api-default` (IP) |
| `PlatformBillingController` | 5 | 0 | **5** | `POST /checkout`, `GET /invoices`, `GET /invoices/{id}/receipt`, `GET /admin/invoices`, `POST /admin/invoices/{id}/confirm` | `api-default` |
| `PlatformTenantsController` | 15 | 0 | **15** | Tất cả 15 endpoint `/platform/tenants/*`, `/platform/signups/*`, `/platform/audit-logs` | `api-default` |
| `QuestionsController` | 7 | 0 | **7** | `POST /questions/{id}/image` (`upload`), `POST /questions/import` (`heavy-export`); `GET/POST /questions`, `GET/PUT/DELETE /questions/{id}` (`api-default`) | `upload`, `heavy-export`, `api-default` |
| `RegistrationController` | 9 | 2 | **7** | `GET /pending`, `POST /approve`, `POST /reject`, `GET/PUT /settings`, `GET /failed-emails`, `POST /failed-emails/{id}/retry` | `api-default` |
| `SubjectsController` | 3 | 0 | **3** | `GET/POST /subjects`, `POST /subjects/{id}/topics` | `api-default` |
| `SystemController` | 1 | 0 | **1** | `GET /system/info` *(Anonymous)* | `api-default` (IP) |
| `TenantsController` | 5 | 0 | **5** | `GET /tenants/public/{slug}` *(Anonymous -> `public-form` hoặc IP)*; `GET /entitlements`, `GET /settings`, `PUT /settings/branding`, `PUT /settings/payment` (`api-default`) | `public-form`, `api-default` |
| `TenantSignupController` | 3 | 3 | **0** | *(Đã gắn `registration` và `auth`; ở B1 sẽ chuyển `verify-email` / `resend-verification` sang `public-form` cho nhất quán)* | `register`, `public-form` |
| `UsersController` | 6 | 0 | **6** | `POST /users/import` (`heavy-export`); `GET/POST /users`, `GET /users/{id}`, `POST /users/{id}/suspend`, `POST /users/{id}/unsuspend` (`api-default`) | `heavy-export`, `api-default` |
| `WebhooksController` | 3 | 0 | **3** | `POST /webhooks/sepay`, `POST /webhooks/sepay/platform`, `POST /webhooks/sepay/{tenantSlug}` *(Anonymous — cũng thiếu `[RequestSizeLimit]`)* | `webhook` (Fixed window rộng theo nguồn/slug) |
| **Tổng cộng** | **154** | **10** | **144** | *(Lưu ý: `live-monitor` sẽ gắn cho endpoint giám sát thi mới ở GĐ 22; `public-form` gắn thêm cho form tư vấn `/t/{slug}/consult` ở GĐ 25)* | **11 policies** |

---

## 4. Kiểm Toán Hiệu Năng Cơ Sở Dữ Liệu & Truy Vấn

### 4.1 Truy vấn có nguy cơ Tích Đề-các (Cartesian Explosion) do nhiều `.Include()` mà thiếu `.AsSplitQuery()`

Toàn bộ mã nguồn có **`0` lượt dùng `.AsSplitQuery()`**, **`0` lượt dùng `ExecuteUpdateAsync`/`ExecuteDeleteAsync`**, và **`0` lượt dùng keyset pagination**.

| Mức độ | File & Dòng | Truy vấn hiện tại | Hậu quả thực tế (ví dụ đề 50 câu × 4 đáp án) | Cách khắc phục (GĐ 20) |
| :---: | --- | --- | --- | --- |
| **Nghiêm trọng** | `Features/Attempts/GetAttemptResult.cs:37-45` | `ExamAttempts.Include(Exam).Include(Questions).ThenInclude(Question).ThenInclude(Options).Include(Answers).Include(SuspiciousActivities)` | **Tích 4 collection** (`50 × 4 × 50 × 10 = 100.000 dòng SQL`) chỉ để tải 1 bài thi! | Dùng `.AsSplitQuery()` hoặc 3 truy vấn projection `Select` song song/tuần tự nhẹ |
| **Nghiêm trọng** | `Features/Attempts/StartOrResumeAttempt.cs:184-191` | `ExamAttempts.Include(Exam).Include(Questions).ThenInclude(Question).ThenInclude(Options).Include(Answers)` | **Tích 3 collection** (`50 × 4 × 50 = 10.000 dòng SQL`) mỗi lần bắt đầu/F5 phòng thi | `.AsSplitQuery()` + projection bỏ cột thừa |
| **Nghiêm trọng** | `Features/Attempts/SubmitAttempt.cs:69-75, 147` | Tracked **tích 3 collection** khi chấm điểm, sau đó dòng 147 gọi tiếp `AttemptResultLoader.LoadResultAsync` (**tích 4 collection**) | Nhân đôi độ trễ nộp bài ở tải cao 200 VU; tracking thừa `Exam`/`Question`/`QuestionOption` | Tách truy vấn `AsNoTracking` cho dữ liệu chấm điểm, chỉ track `ExamAttempt` + `AttemptAnswer`, trả DTO trực tiếp không tải lại |
| **Cao** | `Features/Attempts/SaveAttemptAnswers.cs:38-41` | `ExamAttempts.Include(Questions).Include(Answers)` | **Tích 2 collection** (`2.500 dòng SQL`) lặp lại **mỗi 15 giây × 100 học sinh** trong giờ thi! | Bỏ `.Include(Questions)`, chỉ `Select(q => q.QuestionId)` để kiểm tra hợp lệ |
| **Cao** | `Features/Grading/ManualGradingAndAppeals.cs:136-140` | `ExamAttempts.Include(Exam).Include(Questions).Include(Answers)` | Tích 2 collection chỉ để lấy điểm 1 câu và cộng tổng `EarnedPoints` | Projection `Select` điểm câu hỏi + `SumAsync` |

### 4.2 Truy vấn Over-fetching, N+1, Synchronous I/O & Truy vấn lặp theo mỗi request

| Loại vấn đề | Vị trí (File:Dòng) | Chi tiết |
| --- | --- | --- |
| **Truy vấn DB trên MỌI request** | `TenantLockEnforcementMiddleware.cs:49-53`, `TenantResolutionMiddleware.cs:64-68`, `EntitlementService.cs:13-33` (`AiAssistantFeatures.cs:404-405` gọi 2 lần liên tiếp) | Không cache `Tenant`/`Plan` → mọi HTTP request đã đăng nhập đều bắn thêm ít nhất 1 query `SELECT ... FROM "Tenants"` (AI request bắn 4–6 query trùng!). |
| **Blocking Synchronous DB I/O** | `Infrastructure/Billing/VietQrService.cs:28-38` | Gọi `.SingleOrDefault()` **đồng bộ** (chặn thread pool) khi truy vấn `dbContext.Tenants`. |
| **Tải toàn bộ ngân hàng vào RAM** | `StartOrResumeAttempt.cs:101-105`, `PreviewGeneratedExam.cs:28-32` | `.Include(q => q.Options).Where(subject + topics).ToListAsync()` tải toàn bộ câu hỏi của các chủ đề (kèm 4KB `Content`/`Explanation`) vào RAM mỗi lần sinh đề. |
| **N+1 trong Background Workers** | `AutoSubmitExpiredAttemptsWorker.cs:67-107`, `OverdueInvoiceReminderWorker.cs:79-147`, `ExpiredRegistrationCleanupWorker.cs:79-103`, `TenantSignupLifecycleWorker.cs:131-296`, `OutboxEmailWorker.cs:73-76` | Lặp theo từng tenant bắn query riêng; `AutoSubmit` gọi `Send` tuần tự từng bài hết giờ; `OutboxEmailWorker` mỗi 10s tải toàn bộ bảng `Tenants` kể cả khi có **0** email đang chờ; `TenantSignupLifecycleWorker` gọi query thu hồi token bên trong `foreach (tenant)`. |
| **Chạy lặp truy vấn giống nhau / Over-fetch** | `ManualGradingAndAppeals.cs:49-104` (chạy 3 lần cùng 1 JOIN 5 bảng); `BillingExtensionsFeatures.cs:129-181` (tải toàn bộ `Invoices` + `LedgerEntries` mọi thời đại vào RAM rồi `.TakeLast(12)` bằng C#!); `ItemAnalysisAndReport.cs:45-62` (lặp cột `Content` 4KB theo từng lượt làm); `LmsLearningFeatures.cs:400-498` (7 roundtrip tuần tự + 4 vòng lọc O(N×M) trong RAM); `TenantSignupFeatures.cs:447-474` (tải toàn bộ `Tenants` rồi `.Any()` lồng nhau); `ProcessSePayWebhook.cs:54-56` & `ResolveRefundApprovalRequest:317-319` (`.Include(LedgerEntries)` toàn bộ lịch sử sổ cái không dùng tới). | Cần thay bằng SQL `GroupBy`, projection `Select`, và `ExecuteUpdateAsync` (ví dụ: `Notifications.cs:98-110` `MarkAllNotificationsRead`, `StartOrResumeAttempt.cs:120-127` tăng `UsageCount`, thu hồi hàng loạt `RefreshTokens`). |
| **Danh sách không phân trang (Unbounded `.ToListAsync()`)** | **16+ query handler** không phân trang: `GetDeletedRecords`, `GetClasses`, `GetClassSessions` (khi bỏ `from/to`), `GetCourses`, `GetClassrooms`, `GetClassAnnouncements`, `GetLearningMaterials`, `GetClassAssignments`, `GetAssignmentSubmissions`, `ExportSessionsICal`, `GetMyChildrenOverview` (tải hết điểm/bài thi mọi thời đại rồi mới `.Take(10)` trên RAM!), `GetExamAccommodations`, `GetPendingApprovals`, `GetClassJoinCodes`, `GetPlatformTenants`, `GetSubjects`, `ImportUsersCsv` (tải toàn bộ email tenant). Ngoài ra 8 endpoint khác cắt cứng `.Take(50/100/200)` không có metadata phân trang. | Chuẩn hóa phân trang có giới hạn `pageSize <= 100`, thêm keyset pagination cho `AuditLogs`, `Notifications`, `LedgerEntries`; gắn tiebreaker `.ThenBy(x => x.Id)`. |
| **Tìm kiếm `.Contains()` phân biệt hoa thường trên PostgreSQL** | `GetUsers.cs:36`, `GetQuestions.cs:53`, `ManageExams.cs:47`, `ManageInvoices.cs:57`, `TenantSignupFeatures.cs:435-438` | Npgsql dịch `.Contains()` thành `STRPOS`/`LIKE` **phân biệt hoa/thường** (khác SQL Server CI collation) và không tận dụng index; lọc `TagsCsv.Contains("art")` còn dính nhầm `"smart"`. |
| **SortBy bị bỏ qua âm thầm** | `GetAuditLogs`, `GetInvoices`, `GetExams`, `GetMyNotifications`, `GetPlatformAuditLogs` | Kế thừa `PagedRequest` nhận `SortBy`/`SortDesc` nhưng handler bỏ qua không dùng. (Lưu ý: không có lỗi sort injection vì `GetUsers`/`GetQuestions` dùng `switch` tĩnh). |
| **Pitfall `.Include()` + Soft Delete** | `GetAttemptResult.cs:41`, `SubmitAttempt.cs:72`, `StartOrResumeAttempt.cs:188`, `RefreshSession.cs:36` | Entity không soft-delete (`AttemptQuestion`, `RefreshToken`) `.Include()` sang entity có `ISoftDeletable` (`Question`, `User`) tạo `INNER JOIN ... AND NOT "IsDeleted"` → xóa mềm câu hỏi/user sẽ làm mất câu hỏi khỏi bài thi đã nộp! |

### 4.3 Danh sách 18 Nhóm Composite Index Còn Thiếu (đặt `TenantId` đứng đầu)

Hiện tại 47 bảng đã có các index cơ bản tốt (hầu hết đã đặt `TenantId` ở đầu), **nhưng đối chiếu trực tiếp với `WHERE`/`ORDER BY` thực tế của các handler còn thiếu 18 nhóm index quan trọng:**

1. **`AttemptAnswers` (Rất gấp):** `(TenantId, RequiresManualGrading)` (partial `WHERE "RequiresManualGrading" = true OR "ManuallyGradedAt" IS NOT NULL`) — `GetManualGradingQueue` đang **full table scan** bảng lớn nhất hệ thống!
2. **`ExamAttempts`:** `(TenantId, StudentId, Status, SubmittedAt DESC)` (ParentPortal, Gradebook); partial `(TenantId, ExamId, SuspicionScore DESC) WHERE "FlaggedForReview" = true OR "SuspiciousEventCount" > 0` (`GetFlaggedAttempts`).
3. **`RefreshTokens`:** `(FamilyId, RevokedAt)` (dùng cho `Logout` & `RefreshToken` reuse detection — index cũ `(TenantId, UserId, FamilyId)` không seek được theo `FamilyId`); partial `(TenantId) WHERE "RevokedAt" IS NULL` (thu hồi phiên khi khóa tenant).
4. **`OutboxMessages` (Rất gấp):** Partial global `(Type, OccurredAt) WHERE "ProcessedAt" IS NULL` — worker chạy xuyên tenant nên index cũ `(TenantId, ProcessedAt, OccurredAt)` **không được dùng**!
5. **`Users`:** `(TenantId, Status, CreatedAt)` (`ExpiredRegistrationCleanupWorker`, `GetPendingApprovals`); `(TenantId, Role, Status, IsActive)`; `(TenantId, CreatedAt DESC)`.
6. **`Exams`:** `(TenantId, IsPublished, CreatedAt DESC)` (học sinh xem danh sách đề không lọc môn); `(TenantId, CreatedAt DESC)`; `(TenantId, AssignedClassGroupId)`.
7. **`Questions`:** `(TenantId, CreatedAt DESC)`; `(TenantId, SubjectId, TopicId, Type)`; cân nhắc GIN trigram `pg_trgm` cho tìm kiếm nội dung & chuẩn hóa tag ở GĐ 21.
8. **`LedgerEntries`:** `(TenantId, Type, OccurredAt)` (báo cáo doanh thu theo tháng).
9. **`Invoices`:** `(TenantId, CreatedAt DESC)`; `(TenantId, ClassGroupId)` (doanh thu theo lớp).
10. **`GradeAppeals`:** `(TenantId, StudentId, CreatedAt DESC)`.
11. **`Enrollments`:** `(TenantId, ClassGroupId, Status)` (đếm sĩ số đang học, waitlist).
12. **`ClassGroups`:** `(TenantId, CourseId)`, `(TenantId, StartDate DESC)`.
13. **`ClassSessions`:** `(TenantId, StartsAt, EndsAt)` (xem lịch tuần/tháng toàn bộ lớp).
14. **`ProgressGrades`:** `(TenantId, StudentId, GradedAt DESC)`.
15. **`AuditLogs`:** `(TenantId, Action, OccurredAt DESC)`, `(TenantId, UserId, OccurredAt DESC)`, và global `(OccurredAt DESC)` cho SuperAdmin.
16. **`TenantInvitations` & `ClassJoinCodes`:** `(TenantId, CreatedAt DESC)` và `(TenantId, ClassGroupId, CreatedAt DESC)`.
17. **Global tables (`Tenants`, `PlatformSubscriptionInvoices`):** `Tenants(Status, PlanType, TrialEndsAt)`, `Tenants(Status, PlanExpiresAt)`, `Tenants(Status, LockedAt)`; `PlatformSubscriptionInvoices(Status, CreatedAt DESC)`.
18. **Soft-delete partial indexes:** `0/13` bảng `ISoftDeletable` có điều kiện `WHERE "IsDeleted" = false` trong index, và màn hình Thùng rác (`ManageDeletedRecords`) thiếu index `(TenantId, DeletedAt DESC) WHERE "IsDeleted" = true`.

### 4.4 Tương thích Npgsql với Supabase Pooler (Supavisor)
- `Infrastructure/DependencyInjection.cs:116-121` hiện truyền thẳng connection string mà chưa xử lý:
  - **Transaction Pooling (cổng 6543):** chưa cấu hình/ghi chú `No Reset On Close=true` và đảm bảo `Max Auto Prepare=0`.
  - **Pool size:** mặc định Npgsql là `Maximum Pool Size=100` — kết hợp 5 `BackgroundService` dễ chạm trần kết nối gói Free/Pro của Supabase; cần cấu hình pool size hợp lý (ví dụ 15–20 cho 1 instance Render) và `Connection Idle Lifetime`.
  - **Migration connection tách biệt:** EF Core migration dùng `pg_advisory_lock` (session-level) sẽ lỗi qua Transaction Pooler cổng 6543 → cần tài liệu hóa rõ dùng Direct/Session pooler cổng 5432 cho `efbundle` (B8).

---

## 5. Kiểm Toán Frontend — 32 Màn Hình, 4 Trạng Thái, Phòng Thi & i18n

### 5.1 Đánh giá tổng thể
- **Hệ thống màu / Dark mode:** Rất tốt — 32/32 trang dùng CSS variable semantic tokens (`bg-bg`, `text-fg`, `border-border`…), dark mode hoạt động nhất quán (chỉ 2 `bg-white` có chủ đích cho mã QR).
- **Thiếu sót toàn cục (0 / 32 trang):**
  - **Chưa hiển thị `X-Request-Id` / `traceId`** khi báo lỗi (`web/src/lib/api.ts` không đọc header/field này).
  - **Chưa xử lý thân thiện `429` (`Retry-After`), `412` (`ETag`/`If-Match`), `409` (Conflict)** — toàn bộ rơi về chuỗi lỗi chung.
  - **Thiếu React `ErrorBoundary`** trong `main.tsx`/`App.tsx` (lỗi tải lazy chunk hoặc runtime error làm trắng trang).
  - **TanStack Query (`main.tsx:12-16`)** đặt `retry: 1` mù quáng, retry cả lỗi `4xx`/`429`.
  - **Security headers trên `web/vercel.json` và `web/nginx.conf`: BẰNG 0** (không có CSP, HSTS, X-Frame-Options, X-Content-Type-Options, Referrer-Policy, Permissions-Policy, hay cache immutable cho `/assets/*`).

### 5.2 Ma trận kiểm toán 4 trạng thái (Loading / Empty / Error / Success) — Toàn bộ 32 trang

| # | Trang (`web/src/pages/`) | Loading | Empty | Error (Fetch) | Đánh giá 4 trạng thái | Ghi chú i18n & Bug đáng chú ý |
| --- | --- | :---: | :---: | :---: | :---: | --- |
| 1 | `AdminDashboardPage.tsx` | ✅ | ✅ | ✅ | **Đủ 4/4** | Sạch `t()` |
| 2 | `AdminAuditLogsPage.tsx` | ✅ | ✅ | ✅ | **Đủ 4/4** | Chưa hiện `traceId`; nhãn chip filter hardcode tiếng Anh |
| 3 | `AdminUsersPage.tsx` | ✅ | ✅ | ✅ | **Đủ 4/4** | Trộn 49 `t()` + 12 ternary `locale === 'en'` + 1 toast VI cứng |
| 4 | `StudentDashboardPage.tsx` | ✅ | ✅ | ✅ | **Đủ 4/4** | Card mã tham gia lớp hardcode VI/EN |
| 5 | `StudentExamsPage.tsx` | ✅ | ✅ | ✅ | **Đủ 4/4** | Sạch `t()` (tìm kiếm/lọc môn đang chạy client-side trên trang 12 item) |
| 6 | `TeacherDashboardPage.tsx` | ✅ | ✅ | ✅ | **Đủ 4/4** | Sạch `t()` |
| 7 | `TeacherGradingPage.tsx` | ✅ | ✅ | ✅ | **Đủ 4/4** | Thiếu prop `retryLabel` nên nút thử lại mặc định tiếng Anh `'Retry'` |
| 8 | `ParentDashboardPage.tsx` | ✅ | ✅ | ✅ | **Đủ 4/4** | Card liên kết phụ huynh hardcode VI/bilingual |
| 9 | `AttemptResultPage.tsx` | ✅ | ⚠️ | ✅ | **Gần đủ** | Thiếu EmptyState nếu `questions[]` rỗng |
| 10 | `TakeExamPage.tsx` | ✅ | ⚠️ | ✅ | **Gần đủ** | **Nhiều bug phòng thi** (xem mục 5.3); nút Lưu nháp bị ẩn trên mobile (`hidden sm:inline-flex`) |
| 11 | `AdminApprovalsPage.tsx` | ❌ | ✅ | ❌ | **THIẾU NẶNG** | 3 query đều không check `isLoading`/`isError` (lỗi mạng hiện nhầm EmptyState); bảng `<table>` thô; **0 `t()`** (36 ternary) |
| 12 | `AdminBillingPage.tsx` | ❌ | ⚠️ | ❌ | **THIẾU NẶNG** | 3 query đều không check `isLoading`/`isError`; thiếu EmptyState cho danh sách gói; bảng `<table>` thô; **0 `t()`** (43 ternary) |
| 13 | `AdminTenantSettingsPage.tsx` | ❌ | N/A | ❌ | **THIẾU NẶNG** | Không check `isLoading`/`isError` → form hiện trắng tinh khi tải hoặc lỗi; **0 `t()`** (27 ternary) |
| 14 | `AiAssistantPage.tsx` | ❌ | N/A | ❌ | **THIẾU NẶNG** | `quotaQuery` không check `isLoading`/`isError` → nút AI bị disable âm thầm; **0 `t()`** (46 ternary) |
| 15 | `RegisterPage.tsx` | ❌ | ✅ | ❌ | **THIẾU NẶNG** | `tenantQuery` không check `isLoading`/`isError` (form nháy lên dù tenant tắt tự đăng ký hoặc slug sai); **0 `t()`** (11 ternary) |
| 16 | `ClassWorkspacePage.tsx` | ✅ | ✅ | ❌ | **THIẾU ERROR** | **Cả 5 query không check `isError`** → lỗi API hiển thị nhầm là "Không có dữ liệu"; bảng Gradebook `<table>` thô |
| 17 | `PlatformTenantsPage.tsx` | ⚠️ | ⚠️ | ❌ | **THIẾU NẶNG** | **Cả 5 query bỏ qua `isError`**; 4/5 query bỏ qua `isLoading`; tab Audit thiếu EmptyState; **0 `t()` (105 ternary!)** |
| 18 | `AdminClassesPage.tsx` | ⚠️ | ⚠️ | ⚠️ | **Thiếu 1 phần** | Bỏ qua loading/error của `coursesQuery`/`usersQuery`; thiếu EmptyState cho Courses/Classrooms |
| 19 | `AdminInvoicesPage.tsx` | ⚠️ | ✅ | ⚠️ | **Thiếu 1 phần** | `detailQuery` lỗi hiện nhầm EmptyState; `financialQuery`/`installments`/`refundRequests` không có loading/error |
| 20 | `ProfilePage.tsx` | ✅ | ⚠️ | ⚠️ | **Thiếu 1 phần** | `prefsQuery` không check `isError`; thiếu key `roles.SuperAdmin` |
| 21 | `TeacherExamsPage.tsx` | ⚠️ | ✅ | ⚠️ | **Thiếu 1 phần** | `statsQuery`/`qAnalytics`/`itemAnalysis`/`accommodations` thiếu loading/error; `deleteAccomMutation` không có `onError` |
| 22 | `TeacherQuestionsPage.tsx` | ⚠️ | ✅ | ⚠️ | **Thiếu 1 phần** | `subjectsQuery` không hiện loading/error |
| 23 | `VerifyEmailPage.tsx` | ⚠️ | ✅ | ⚠️ | **Thiếu 1 phần** | Loading chỉ là text trần, error không có nút thử lại; **bug re-POST token khi đổi ngôn ngữ** (`isEn` trong deps); **0 `t()`** |
| 24 | `VerifySignupEmailPage.tsx` | ⚠️ | ✅ | ⚠️ | **Thiếu 1 phần** | Tương tự #23 (**bug re-POST token khi đổi ngôn ngữ**); **0 `t()`** |
| 25 | `AcceptInvitePage.tsx` | ✅ (submit) | ✅ | ✅ (submit) | **Form OK** | Thiếu nút chuyển ngôn ngữ/theme; **0 `t()`** (12 ternary) |
| 26 | `ForgotPasswordPage.tsx` | ✅ (submit) | N/A | ✅ (submit) | **Form OK** | Sạch `t()`; thiếu nút chuyển ngôn ngữ/theme |
| 27 | `LoginPage.tsx` | ✅ (submit) | N/A | ✅ (submit) | **Form OK** | Chủ yếu `t()` + 5 ternary inline |
| 28 | `ResetPasswordPage.tsx` | ✅ (submit) | ✅ | ✅ (submit) | **Form OK** | Sạch `t()`; thiếu nút chuyển ngôn ngữ/theme |
| 29 | `TenantSignupPage.tsx` | ✅ (submit) | N/A | ✅ (submit) | **Form OK** | Chưa map field errors (`extractFieldErrors`); chỉ 2 `t()`, 22 ternary |
| 30 | `LandingPage.tsx` | ✅ (static) | N/A | ✅ (`OfficeMap`) | **Static OK** | **0 `t()`** (61 ternary); link `#security` hỏng; CTA giá Admin trỏ `/admin/settings` thay vì `/admin/billing`; `[CẦN ĐIỀN: ...]` rò vào bản EN |
| 31 | `LegalPage.tsx` | ✅ (static) | N/A | N/A | **Static OK** | **0 `t()`** (22 ternary); `[CẦN ĐIỀN: ...]` rò vào bản EN |
| 32 | `DesignSystemPage.tsx` | ✅ | ✅ | ✅ | **Dev-only OK** | Chỉ mount ở `DEV` |

> **Tóm tắt 4 trạng thái:** Trong **21 trang có fetch dữ liệu** (`useQuery`), chỉ **8 trang** đạt đủ 4 trạng thái sạch; **7 trang thiếu nặng** (`AdminApprovals`, `AdminBilling`, `AdminTenantSettings`, `AiAssistant`, `Register`, `ClassWorkspace`, `PlatformTenants`); **6 trang thiếu 1 phần** trên các query phụ.

### 5.3 Kiểm toán sâu Phòng thi (`web/src/pages/TakeExamPage.tsx`)
- **Không có thư mục `web/src/hooks/`** — toàn bộ logic đồng hồ + autosave nằm dồn trong 1 component, chưa test được bằng Vitest.
- **Không có hàng đợi offline (IndexedDB / localStorage):** Đáp án chưa lưu chỉ nằm trên RAM React state; rớt mạng hoặc reload tab mất bài ngay.
- **3 lỗi kỹ thuật cần sửa ở GĐ 22:** (1) `saveAnswers()` nuốt exception nên bấm Nộp bài khi mất mạng vẫn gửi `POST /submit` với dữ liệu cũ; (2) `setInterval` bị reset liên tục theo `[remainingSeconds, submitMutation]` và không tính offset từ `paper.serverTimeUtc`/`paper.expiresAt` (trễ giờ khi chuyển tab nền); (3) Hết giờ mà submit fail sẽ tạo vòng lặp gọi `submitMutation.mutate()` liên tục.

### 5.4 Kiểm toán i18n (`web/src/messages/vi.json` & `en.json`)
- **Cân bằng JSON:** Cả `vi.json` và `en.json` có đúng **556 leaf key**, **0 key lệch** giữa 2 file, **0 lệch placeholder `{{...}}`**, **0 chuỗi rỗng**, nhưng có **31 key thừa chưa dùng** và **chưa có script kiểm tra i18n trong CI**.
- **2 lỗi i18n đang hiển thị sai:**
  1. Thiếu `roles.SuperAdmin` trong cả 2 file JSON → SuperAdmin thấy chữ thô `"roles.SuperAdmin"`.
  2. **11 trang có `0` lời gọi `t()`**, viết hơn **395 biểu thức `isEn ? ... : ...`** trực tiếp trong JSX (tập trung ở các màn hình GĐ 17–18: `PlatformTenantsPage`, `LandingPage`, `AiAssistantPage`, `AdminBillingPage`, `AdminApprovalsPage`, `AdminTenantSettingsPage`, v.v.).

---

## 6. Kiểm Toán Tài Liệu & Cấu Hình Lệch So Với Mã Nguồn (Docs & Config Drift)

| Tệp | Mức độ lệch | Các điểm lệch cụ thể (File:Dòng) |
| --- | :---: | --- |
| **`docker-compose.yml`, `docker-compose.override.yml`, `docker-compose.prod.yml`, `.env.example`** | **HỎNG CHẠY THẬT** | Dùng `mcr.microsoft.com/mssql/server:2022-latest`, `MSSQL_SA_PASSWORD`, `Server=sqlserver,1433;...` trong khi backend dùng **Npgsql (PostgreSQL 16)**! `.env.example` đặt `TenantSignup__TrialDays=14` (code default `7`), thiếu biến `POSTGRES_*`, `PlatformBilling__*`, `Ai__*`, `Billing__*`, `Email__*`. |
| **`src/VinaExam.Api/appsettings.Development.json:4`** | **HỎNG CHẠY THẬT** | Connection string `Server=localhost,1433;...User Id=sa...` của SQL Server. |
| **`.github/workflows/ci.yml`** | **Nặng** | Dòng 9: `# pull_request:` bị comment (không chạy CI trên PR!). Dòng 50, 93–94: vẫn ghi SQL Server (`MSSQL_SA_PASSWORD`, `Server=sqlserver`). Thiếu coverage gate, `dotnet format --verify-no-changes`, `npm ci` + cache, ESLint/Vitest/Playwright, và toàn bộ security scan (`dotnet list package --vulnerable`, Dependabot, CodeQL, gitleaks, `npm audit`, Trivy). |
| **`README.md`** | **Nặng** | Chỉ vỏn vẹn **4 dòng**! Thiếu hoàn toàn giới thiệu kiến trúc, quickstart `docker compose up`, danh sách tính năng, test/load test, link docs, badge coverage. |
| **`docs/ARCHITECTURE.md`** | **Nặng** | Dòng 15, 18, 102, 135 ghi `SQL Server 2022` (mâu thuẫn với dòng 196 `PostgreSQL 16` trong chính file đó); ERD chỉ có 20/47 bảng và ghi `binary RowVersion` thay vì `uint xmin`; trùng tiêu đề `## 6.` (dòng 172 & 182); dòng 229 đổi sang tiếng Anh không đánh số; bảng OWASP thiếu `SuperAdminOnly` và các endpoint rate limit mới; narrow-zone thiếu `/tenants/public/`. |
| **`docs/DEPLOYMENT.md`** | **Nặng** | Dòng 12, 15, 26, 80–105 vẫn hướng dẫn cài SQL Server (`sa`, `Encrypt=True`, bảng hosting & cả Mục 5 hướng dẫn "chuyển sang PostgreSQL") trong khi dòng 112 nói "đã chuyển hoàn toàn sang PostgreSQL 16"; mâu thuẫn `TenantSignup__TrialDays` (`14` ở dòng 135 vs `7` ở dòng 146); dòng 138 mô tả sai hành vi hết Trial (thực tế chuyển `Locked`, giữ phiên Admin, nhắc trước 3 ngày và 1 ngày); thiếu hướng dẫn Supabase pooler. |
| **`docs/DECISIONS.md`** | **Trung bình** | ADR-004 ghi dùng Mapster (0 lượt dùng); ADR-005 chưa đánh dấu Superseded sang PostgreSQL; ADR-015 nhắc `RowVersion`/SQL Server; ADR-016 ghi `IdempotencyKey` unique toàn cục (thực tế theo `(TenantId, IdempotencyKey)`); ADR-018 nhắc SQL Server & nói `web/.env.example` chỉ có 1 biến (thực tế 12 biến); ADR-020 thiếu `FullscreenExit => 15`; ADR-023 ghi sai số bảng (31 thay vì 37+5+5=47), sai tên test, thiếu 2 worker; thiếu ADR cho GĐ 18 (Plans/Entitlements, Narrow-zone Lock, Platform Billing, AI Wrapper). |
| **`docs/LOAD_TESTING.md` & `loadtests/exam-submit-200vus.js`** | **Trung bình** | Bảng kết quả (dòng 33–34) trống `*(chưa chạy)*`; ghi chạy trên `Docker Compose (API + PostgreSQL 16)` nhưng compose đang là SQL Server; nhắc `RowVersion`; script dòng 112 ghi chú test submit trùng nhưng thực tế chỉ gửi 1 request `POST /submit`, và dòng 47 lấy đề đầu tiên không lọc `IsPublished`. |
| **`docs/SEPAY-SETUP.md`** | **Nhẹ** | Dòng 48 trỏ URL `/t/{slug}/vi/admin/settings` (không tồn tại trong `App.tsx`, đúng là `/vi/admin/settings`); dòng 70 dùng cổng `localhost:5000` (local là `5080`, Docker là `8080`). |
| **`docs/AI-SETUP.md`** | **Nhẹ** | Dòng 69 liệt kê 3 endpoint AI, sót `GET /api/v1/ai/quota`. |
| **`docs/AUDIT.md` & `docs/AUDIT-TENANCY.md`** | **Lịch sử (chưa gắn nhãn)** | Là ảnh chụp cũ (GĐ 8 và trước GĐ 17a) nhưng chưa gắn banner `[Archived / Historical]`, gây nhầm lẫn về số bảng (23/36 vs 47), số controller (13 vs 25), 43 `.IgnoreQueryFilters()` (nay còn 8 ở 2 file). Ngoài ra `AUDIT-TENANCY.md:163` đề xuất chuyển email biên lai SePay tenant sang Outbox nhưng **vẫn chưa làm**. |
| **Comment trong mã nguồn** | **Nhẹ** | `Api/DependencyInjection.cs:100` (`SQL Server`), `SmokeTests.cs:25` (`HealthReady_WithRealSqlServer_ReturnsHealthy`), `SubmitAttempt.cs:141` (`RowVersion`), `TenantSaveChangesInterceptor.cs:12` (ghi sai thứ tự đăng ký interceptor). |

---

## 7. Đề Xuất Thứ Tự Thực Hiện (Tinh Chỉnh Giai Đoạn 19–26 Dựa Trên Khảo Sát)

Thứ tự **GĐ 19 → 26** trong yêu cầu gốc rất hợp lý. Dựa trên các lỗi nghiêm trọng vừa phát hiện ở Bước 0, đề xuất **bổ sung vài điểm sửa nền tảng sớm ngay ở GĐ 19–20** để toàn bộ các giai đoạn sau đứng trên nền sạch:

### GĐ 19 — Nền tảng vận hành & Sửa nền tảng hỏng (Ưu tiên cao nhất, hiệu quả CV nhanh)
1. **Khôi phục `docker compose up` một lệnh với PostgreSQL 16** (`docker-compose.yml`, `override`, `prod`, `.env.example`, `appsettings.Development.json`, `ci.yml` + mở lại `pull_request` trigger).
2. **Sửa 4 lỗi nền tảng ngay lập tức:** (a) Persist ASP.NET Core Data Protection keys vào PostgreSQL (để restart Render/Docker prod không hỏng giải mã SePay key); (b) Sửa allowlist CSV trong `TenantLockEnforcementMiddleware` (`/report/csv`, `/gradebook/csv`); (c) Sửa lỗ hổng `TenantSaveChangesInterceptor` trên `IOptionalTenantEntity`; (d) Hotfix `GetAttemptResult.cs` tôn trọng `Exam.ResultPolicy` & `ShowCorrectAnswers` (hoặc gộp sang GĐ 21 nếu bạn muốn tách sạch nghiệp vụ thi).
3. **`UseForwardedHeaders`** (cấu hình proxy tin cậy + test giả mạo header `X-Forwarded-For`).
4. **Bộ 11 Rate Limiting Policy (B1):** Đảo `UseRateLimiter()` xuống sau `TenantResolutionMiddleware`, áp cho toàn bộ 154 endpoint, thêm `Retry-After` + `ProblemDetails` + metric/log có cấu trúc + token bucket chiều đi cho `OutboxEmailWorker` + `docs/RATE-LIMITING.md` + integration test từng policy.
5. **Quan sát & chẩn đoán (B5):** Middleware Correlation ID (`X-Request-Id`), structured request logging + cảnh báo truy vấn/request chậm, health check chi tiết (`/health/ready` gồm DB + worker heartbeat + external nhẹ có khóa nội bộ), `System.Diagnostics.Metrics` cơ bản.
6. **Response Compression** (Brotli/Gzip), **Bảng mã lỗi chuẩn** `docs/ERROR-CODES.md`, **dọn đồng bộ docs lệch** (SQL Server → PostgreSQL ở `ARCHITECTURE.md`, `DEPLOYMENT.md`, `DECISIONS.md`, `SEPAY-SETUP.md`, gắn nhãn `[Archived]` cho `AUDIT.md` & `AUDIT-TENANCY.md`, đồng bộ giá gói `legalEntity.ts` với DB, quyết định giữ hay gỡ `Mapster`).
7. **Frontend nền tảng GĐ 19:** Hiển thị `X-Request-Id` khi lỗi, xử lý 429/409/412 thân thiện, thêm React `ErrorBoundary`, không retry 4xx trong TanStack Query, sửa lỗi `replaceLocaleInPath` cho `/t/:slug/:lang`, thêm key `roles.SuperAdmin`, thêm security headers cho `web/vercel.json` & `web/nginx.conf`.

### GĐ 20 — Hiệu năng, Caching & Baseline Load Test (B2 + B3)
1. **Tầng Cache nhẹ theo tenant (`ICacheService` + `IMemoryCache`):** Cache tenant metadata/branding/lock status (xóa bỏ DB hit trên mọi request!), danh sách gói `Plans`, `Entitlements`, `Subjects/Topics`, dashboard/thống kê kỳ thi đã đóng; invalidation rõ ràng + test chống rò rỉ chéo tenant; **ETag + `If-None-Match` (304)** cho danh sách lớn; `Cache-Control` cho endpoint công khai.
2. **Tối ưu truy vấn EF Core & PostgreSQL:**
   - Sửa toàn bộ **5 truy vấn Cartesian explosion** bằng `.AsSplitQuery()` / projection `Select`.
   - Bổ sung **18 nhóm composite index** còn thiếu (có `EXPLAIN (ANALYZE)` trước/sau ghi vào `docs/PERFORMANCE.md`).
   - Áp `ExecuteUpdateAsync`/`ExecuteDeleteAsync` cho các thao tác hàng loạt (`MarkAllNotificationsRead`, tăng `UsageCount`, thu hồi `RefreshTokens`).
   - Sửa blocking sync DB call ở `VietQrService`, sửa `.Take(100)` không `OrderBy` ở `TenantSignupLifecycleWorker`, sửa tìm kiếm case-insensitive (`EF.Functions.ILike`), chuẩn hóa phân trang + **keyset pagination** cho `AuditLogs`/`Notifications`/`LedgerEntries`.
   - Thêm **Interceptor đếm SQL phát hiện N+1** trong Integration Tests.
   - Ghi hướng dẫn cấu hình Npgsql + **Supabase Transaction/Session Pooler** vào `docs/DEPLOYMENT.md`.
3. **Chạy k6 đo trước/sau** (200 VU nộp bài + 100 VU đọc nặng + kịch bản rate limit) và điền số liệu thật vào `docs/LOAD_TESTING.md` & `docs/PERFORMANCE.md`.

### GĐ 21 — Vòng đời Kỳ thi & Ngân hàng Câu hỏi Chuyên nghiệp (A1 + A2)
- Viết `docs/features/exam-lifecycle.md` & `docs/features/question-bank-v2.md` trước khi code.
- **A1:** Sửa/xóa mềm/lưu trữ/nhân bản/hủy xuất bản kỳ thi (theo trạng thái đã có attempt hay chưa), bảng `ExamAssignment` gán nhiều lớp/học sinh (tương thích `AssignedClassGroupId`), chính sách thi lại (cooldown, cách tính điểm Cao nhất/Lần cuối/Trung bình, mở thêm lượt), vào muộn (`min(ExpiresAt, EndsAt)` có unit test `FakeTimeProvider`), worker nhắc lịch thi 24h & 1h (idempotent), chế độ luyện tập + sổ tay câu sai (P1), gắn kỳ thi vào chương/lớp (P1).
- **A2:** `QuestionVersion` (bất biến câu hỏi đã dùng, chấm dứt bug xóa cứng `QuestionOptions` khi sửa!), trạng thái duyệt `Draft → Approved`, báo lỗi câu hỏi + **Chấm lại hàng loạt an toàn (`RegradeRun`, batch + `xmin` + idempotent + audit + notification)**, nhóm câu hỏi đoạn văn/audio (P1), thao tác hàng loạt + phát hiện trùng lặp + xuất Excel (P1), KaTeX/code block (P2).

### GĐ 22 — Ngày thi Vận hành & Chống Mất Mạng (A3 + B4 áp dụng ngay cho luồng thi)
- **A3:** Màn hình giám sát thi trực tiếp **Live Monitor** (polling 5–10s có ETag/304 + policy `live-monitor`), can thiệp trong lúc thi (cộng giờ cá nhân/cả kỳ thi, force submit, mở lại attempt, cho thi lại, ghi chú sự cố — có audit + thông báo), **hàng đợi đáp án offline bằng IndexedDB** + tách hook `useExamTimer`/`useExamAutosave` sửa triệt để 3 bug của `TakeExamPage.tsx` (kèm Vitest), công bố kết quả có kiểm soát (`Publish results`), điều chỉnh điểm/quy đổi thang điểm (P1), chống gian lận nâng cao + dòng thời gian bằng chứng (P1), phiếu điểm/chứng chỉ PDF có mã `/verify/{code}` (P1 — chọn thư viện PDF mở như QuestPDF Community hoặc Typst/HTML-PDF ghi rõ ADR).

### GĐ 23 — Vận hành Lớp học & Trung tâm (A4)
- **A4:** Vòng đời lớp (sửa/hủy/đóng lớp, nối `PromoteFromWaitlist()` tự động), quản lý buổi học (sửa/dời/hủy có chạy lại `ScheduleConflictDetector`, dạy thay trên buổi có sẵn, buổi học bù, lịch nghỉ lễ theo tenant), đếm buổi đã học/còn lại + cảnh báo sắp hết buổi, chuyển lớp/bảo lưu (`OnHold`)/nghỉ học (`Dropped` + quy tắc hoàn tiền) có lịch sử, trang Hồ sơ học viên 360°, Sổ liên lạc + báo cáo học tập PDF, nâng cấp Cổng phụ huynh + cảnh báo vắng/điểm thấp, sửa bug Gradebook chỉ tính đề của lớp, đổi iCal sang token riêng có thể thu hồi (không dùng JWT), Kiểm tra đầu vào (P1), điểm danh nâng cao (P1), bài tập nâng cao (P1), thảo luận lớp (P1).

### GĐ 24 — Tài chính & Nhân sự Trung tâm (A5)
- **A5:** Bảng giá khóa học + tự động tạo hóa đơn khi ghi danh, mã giảm giá/học bổng (%, cố định, anh/chị em, hạn/lượt dùng), thu tiền mặt/POS/CK thủ công + biên nhận PDF thương hiệu tenant, **hàng đợi đối soát giao dịch SePay cấp tenant** (giao dịch không khớp/thiếu/thừa), báo cáo tài chính (doanh thu theo ngày/tháng/lớp/khóa/GV, công nợ theo độ tuổi 0–30/31–60/60+, xuất Excel streaming), chuyển email biên lai SePay tenant sang Outbox, **Lương giáo viên** (P1: tính từ buổi dạy thực tế & dạy thay, phiếu lương PDF/Excel, chốt kỳ lương bất biến), nhắc nợ nhiều mức (P1).

### GĐ 25 — Tuyển sinh (CRM), Dashboard theo Role, Quyền Riêng Tư & Thông báo (A6 + A7 + A8)
- **A6:** Lead pipeline + chuyển đổi 1 bước sang Học viên/Ghi danh/Hóa đơn, form tư vấn công khai `/t/{slug}/consult` (rate limit `public-form` + honeypot + `ICaptchaVerifier`), báo cáo phễu tuyển sinh.
- **A7:** Endpoint dashboard tổng hợp riêng cho 5 role (Admin, Teacher, Student, Parent, SuperAdmin) tối ưu projection + cache ngắn, bản đồ nhiệt kiến thức theo chủ đề (P1).
- **A8:** Quyền dữ liệu cá nhân (tải "Dữ liệu của tôi" JSON/ZIP, yêu cầu xóa/ẩn danh có duyệt Admin vẫn giữ sổ cái ẩn danh, xuất toàn bộ dữ liệu tenant khi chấm dứt hợp đồng), nâng cấp trung tâm thông báo (gom nhóm, mẫu tùy biến theo tenant, thông báo hàng loạt, `ISmsNotificationSender` Fake), hoàn thiện 4 trạng thái & dọn i18n cho 7 trang Frontend đang thiếu (đặc biệt `PlatformTenants`, `AdminApprovals`, `AdminBilling`, `AdminTenantSettings`, `AiAssistant`, `ClassWorkspace`, `Register`).

### GĐ 26 — Độ Tin Cậy (B4), Bảo Mật (B6), Kiểm Thử & CI (B7), DevOps & Hồ Sơ Phỏng Vấn (B8)
- **B4:** HTTP `Idempotency-Key` middleware, Optimistic concurrency `ETag/If-Match` (412/409) + thêm `xmin` cho các entity nhạy cảm (`Exam`, `Question`, `ClassGroup`, `RefreshToken`, `PlatformSubscriptionInvoice`, `Tenant`), Polly/`Microsoft.Extensions.Http.Resilience` cho AI/Cloudinary/SMTP, **PostgreSQL advisory lock** + `FOR UPDATE SKIP LOCKED` cho 5+ worker (kèm test chạy 2 worker song song), Domain Events nội bộ cho luồng nhiều tác vụ phụ.
- **B6:** 2FA TOTP + quản lý phiên/thiết bị (P1), kiểm tra magic bytes + theo dõi `StorageUsedBytes` khi upload, xoay khóa JWT có `kid`, chống replay & giới hạn body webhook, chính sách mật khẩu phổ biến, CI security scan (`dotnet list package --vulnerable`, Dependabot, CodeQL, gitleaks, `npm audit`), IDOR test toàn diện cho controller mới.
- **B7:** Coverage gate CI (≥70% Domain + Application + ReportGenerator), `dotnet format --verify-no-changes`, OpenAPI snapshot test, Playwright E2E (4–5 luồng cốt lõi), Vitest + Testing Library + script kiểm tra thiếu/lệch khóa i18n trong CI, kiểm tra Lighthouse ≥ 90 cho Landing Page.
- **B8 & Hồ sơ CV/Phỏng vấn:** Runbook sao lưu/khôi phục Supabase (`docs/RUNBOOK.md`), kế hoạch dung lượng (`docs/CAPACITY.md`), checklist ngày thi + warm-up Render, `CHANGELOG.md`, cập nhật `README.md`, `docs/CV-HIGHLIGHTS.md`, `docs/INTERVIEW-QA.md`.

---

## 8. Các Câu Hỏi Cần Bạn Xác Nhận Trước Khi Bắt Đầu Code Giai Đoạn 19

1. **Xác nhận thứ tự & phạm vi GĐ 19:** Bạn đồng ý đưa việc **sửa `docker-compose*.yml` sang PostgreSQL 16**, **persist Data Protection keys vào DB**, **sửa allowlist CSV của `TenantLockEnforcementMiddleware`**, và **hotfix `Exam.ResultPolicy`/`ShowCorrectAnswers`** ngay vào GĐ 19 (cùng với `UseForwardedHeaders`, bộ 11 rate-limit policy B1, Correlation ID + health check chi tiết B5, Response Compression, `ERROR-CODES.md`, và sửa docs lệch) không?
2. **Gói `Mapster` đang không được dùng (`0` lượt gọi trong `src/`):** Bạn muốn **gỡ bỏ `Mapster`** khỏi `Directory.Packages.props` & `VinaExam.Application.csproj` (cập nhật ADR-004 là "chuyển sang projection thủ công để tối ưu EF Core SQL và tránh phụ thuộc thừa" — điểm cộng khi phỏng vấn) hay giữ lại?
3. **Lệch giá gói giữa Landing Page và Backend DB:** Hiện DB đang seed Pro **499.000đ / 10 GB** và Max **1.290.000đ / 5.000 users / 100 GB**, còn `web/src/config/legalEntity.ts` hiển thị Pro **490.000đ / 5 GB** và Max **990.000đ / 2.000 users / 20 GB**. Bạn muốn **đồng bộ Landing Page theo giá DB Backend** (hoặc fetch trực tiếp `GET /api/v1/plans` để không bao giờ lệch nữa)?
4. **Thư viện sinh PDF cho GĐ 22–24** (phiếu điểm, chứng chỉ, báo cáo học tập, biên nhận, phiếu lương): Bạn ưu tiên **QuestPDF** (Community License miễn phí cho dự án/doanh thu < \$1M USD, thuần C# Fluent API rất đẹp cho CV .NET) hay xuất HTML → in PDF phía trình duyệt?
