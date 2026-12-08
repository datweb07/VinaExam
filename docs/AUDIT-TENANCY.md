> [!NOTE]
> **[Archived / Historical Snapshot]** Đây là báo cáo khảo sát tiền triển khai Multi-Tenant trước GĐ 17a. Kiến trúc Multi-Tenant & SaaS đã hoàn tất ở GĐ 17–18; để xem hiện trạng cập nhật nhất, vui lòng đọc [`docs/AUDIT-V2.md`](AUDIT-V2.md).

# Khảo Sát Chuyển Đổi Multi-Tenant & Onboarding (Bước 0)

> **Trạng thái:** Khảo sát tiền triển khai - **chưa chỉnh sửa mã nguồn**.
> **Phạm vi:** Toàn bộ 36 bảng/entity hiện có trong `AppDbContext` (PostgreSQL / Npgsql 8), các MediatR handler (`VinaExam.Application`), dịch vụ hạ tầng (`VinaExam.Infrastructure`), API (`VinaExam.Api`), frontend (`web/`), và bộ load test `k6`.
> **Quyết định đã chốt từ chủ dự án:** Cho phép **trùng email giữa các tenant** - unique index theo cặp `(TenantId, NormalizedEmail)`, xác định tenant khi đăng nhập qua **slug** (`/t/{slug}/...` hoặc header/body `tenantSlug`) / **subdomain** của trung tâm.

---

## 1. Phân loại toàn bộ 36 Entity hiện có + Entity mới cần thêm

### 1.1. Tổng quan chiến lược cột `TenantId`
Trong `AppDbContext` hiện tại, **tất cả 36 entity đều được expose qua `DbSet<T>`** và phần lớn các entity con (`Topics`, `AttemptAnswers`, `LedgerEntries`, `InvoiceInstallments`, `AssignmentSubmissions`, `AttendanceRecords`, `ClassSessions`, `Enrollments`...) đều bị **truy vấn trực tiếp** từ `IAppDbContext` chứ không chỉ đi qua aggregate root.

Nếu entity con chỉ dựa vào khóa ngoại lên entity cha mà không có `TenantId`, thì:
1. EF Core query filter phải JOIN lên bảng cha (chậm, dễ gây lỗi khi bảng cha bị soft-delete).
2. Dễ phát sinh lỗ hổng IDOR khi truy vấn thẳng `dbContext.InvoiceInstallments.FindAsync(id)` hoặc `dbContext.AttemptAnswers.Where(...)`.

Do đó, báo cáo phân loại theo **bản chất nghiệp vụ** (Thuộc tenant / Toàn cục / Gián tiếp - con của entity thuộc tenant), đồng thời khuyến nghị **denormalize `TenantId` trực tiếp lên cả các bảng con** (tự động gán qua `TenantSaveChangesInterceptor` từ `ITenantContext` hoặc từ parent) để **100% bảng nghiệp vụ đều có flat query filter `TenantId = @tenantId`**.

### 1.2. Bảng phân loại chi tiết 36 Entity hiện có

| # | Bảng (Entity) | Nhóm nghiệp vụ | Phân loại Tenancy | Kiểu `TenantId` đề xuất | Interface hiện có | Ghi chú đặc biệt |
|---|---|---|---|---|---|---|
| 1 | `Users` (`User`) | Auth / Identity | **Thuộc tenant + Toàn cục (SuperAdmin)** | `Guid? TenantId` (`null` = SuperAdmin) | `IAuditable`, `ISoftDeletable`, `IAuditLogged` | Cần thêm `AccountStatus` (GĐ 17c). Unique email bằng 2 partial index (xem Mục 2). |
| 2 | `RefreshTokens` (`RefreshToken`) | Auth / Session | **Gián tiếp (con của `User`)** | `Guid? TenantId` (copy từ `User`) | `Entity` | Dùng để thu hồi toàn bộ phiên khi khóa Tenant hoặc khóa User. |
| 3 | `PasswordResetTokens` (`PasswordResetToken`) | Auth / Recovery | **Gián tiếp (con của `User`)** | `Guid? TenantId` (copy từ `User`) | `Entity` | Token phải kiểm tra đúng `TenantId` và trạng thái Tenant `Active`. |
| 4 | `AuditLogs` (`AuditLog`) | Platform / Security | **Thuộc tenant + Toàn cục (Platform)** | `Guid? TenantId` (`null` = thao tác SuperAdmin) | `Entity` | Admin trung tâm chỉ xem `TenantId == current`; SuperAdmin xem được toàn nền tảng (`null` hoặc lọc theo tenant). |
| 5 | `Notifications` (`Notification`) | Notifications | **Thuộc tenant** | `Guid TenantId` | `Entity` | Link điều hướng bên trong phải giữ ngữ cảnh slug/subdomain của tenant. |
| 6 | `NotificationPreferences` (`NotificationPreference`) | Notifications | **Gián tiếp (con của `User`)** | `Guid TenantId` | `Entity` | Unique `(TenantId, UserId, Type)`. |
| 7 | `OutboxMessages` (`OutboxMessage`) | Outbox / Email | **Thuộc tenant + Toàn cục** | `Guid? TenantId` (`null` = email cấp nền tảng) | `Entity` | Worker phải biết `TenantId` để lấy `FromName`, logo/brand, và dừng gửi nếu tenant bị `Suspended`. |
| 8 | `Subjects` (`Subject`) | Question Bank | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | `Code` chuyển sang unique theo `(TenantId, Code)`. |
| 9 | `Topics` (`Topic`) | Question Bank | **Gián tiếp (con của `Subject`)** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | Truy vấn trực tiếp trong `Subjects.cs` và `GetQuestions.cs`. |
| 10 | `Questions` (`Question`) | Question Bank | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | Ngân hàng câu hỏi cô lập tuyệt đối giữa các trung tâm. |
| 11 | `QuestionOptions` (`QuestionOption`) | Question Bank | **Gián tiếp (con của `Question`)** | `Guid TenantId` | `Entity` | Truy vấn trực tiếp khi chấm bài và preview đề. |
| 12 | `Exams` (`Exam`) | Exam | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `ISoftDeletable`, `IAuditLogged` | `AccessCode`, cửa sổ mở đề, cấu hình chấm điểm thuộc riêng tenant. |
| 13 | `ExamMatrixRules` (`ExamMatrixRule`) | Exam | **Gián tiếp (con của `Exam`)** | `Guid TenantId` | `Entity` | Bảo vệ chống gắn `TopicId` của tenant khác vào đề thi. |
| 14 | `ExamAccommodations` (`ExamAccommodation`) | Exam | **Gián tiếp (con của `Exam`)** | `Guid TenantId` | `IAuditable`, `IAuditLogged` | Bảo vệ chống cấp thêm giờ cho `StudentId` tenant khác. |
| 15 | `ExamAttempts` (`ExamAttempt`) | Attempts | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `Version` (`xmin`) | Worker `AutoSubmitExpiredAttemptsWorker` phải xử lý theo từng tenant `Active`. |
| 16 | `AttemptQuestions` (`AttemptQuestion`) | Attempts | **Gián tiếp (con của `ExamAttempt`)** | `Guid TenantId` | `Entity` | Truy vấn trực tiếp trong `ItemAnalysisAndReport` và `GetExamQuestionAnalytics`. |
| 17 | `AttemptAnswers` (`AttemptAnswer`) | Attempts | **Gián tiếp (con của `ExamAttempt`)** | `Guid TenantId` | `Entity` | Truy vấn trực tiếp trong `ManualGradingAndAppeals` và `SaveAttemptAnswers`. |
| 18 | `SuspiciousActivityLogs` (`SuspiciousActivityLog`) | Anti-Cheat | **Gián tiếp (con của `ExamAttempt`)** | `Guid TenantId` | `Entity` | Truy vấn trực tiếp trong dòng thời gian gian lận. |
| 19 | `GradeAppeals` (`GradeAppeal`) | Grading / Appeals | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `IAuditLogged` | Danh sách phúc khảo của giáo viên/admin phải cô lập theo tenant. |
| 20 | `Courses` (`Course`) | LMS | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | `Code` chuyển sang unique theo `(TenantId, Code)`. |
| 21 | `Classrooms` (`Classroom`) | LMS | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | `Code` chuyển sang unique theo `(TenantId, Code)`. |
| 22 | `ClassGroups` (`ClassGroup`) | LMS | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `ISoftDeletable`, `IAuditLogged` | `Code` chuyển sang unique theo `(TenantId, Code)`. |
| 23 | `ClassSessions` (`ClassSession`) | LMS | **Gián tiếp (con của `ClassGroup`)** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | Kiểm tra trùng lịch phòng/GV chỉ trong phạm vi tenant. |
| 24 | `Enrollments` (`Enrollment`) | LMS | **Gián tiếp (con của `ClassGroup`)** | `Guid TenantId` | `IAuditable`, `IAuditLogged` | Gồm cả `Waitlist` / chuyển lớp / học bù. |
| 25 | `AttendanceRecords` (`AttendanceRecord`) | LMS | **Gián tiếp (con của `ClassSession`)** | `Guid TenantId` | `IAuditable` | Truy vấn trực tiếp theo `StudentId` và `ClassSessionId`. |
| 26 | `ProgressGrades` (`ProgressGrade`) | LMS | **Gián tiếp (con của `ClassGroup`)** | `Guid TenantId` | `IAuditable`, `IAuditLogged` | Truy vấn trực tiếp trong Gradebook & Parent Portal. |
| 27 | `ParentStudentLinks` (`ParentStudentLink`) | LMS / Parent | **Thuộc tenant** | `Guid TenantId` | `IAuditable` | Liên kết phụ huynh–học viên chỉ hợp lệ trong cùng tenant. |
| 28 | `ClassAnnouncements` (`ClassAnnouncement`) | LMS Learning | **Gián tiếp (con của `ClassGroup`)** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | Thông báo lớp học. |
| 29 | `LearningMaterials` (`LearningMaterial`) | LMS Learning | **Gián tiếp (con của `ClassGroup`)** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | File upload tài liệu phải nằm dưới thư mục theo tenant. |
| 30 | `Assignments` (`Assignment`) | LMS Learning | **Gián tiếp (con của `ClassGroup`)** | `Guid TenantId` | `IAuditable`, `ISoftDeletable` | Bài tập lớp học. |
| 31 | `AssignmentSubmissions` (`AssignmentSubmission`) | LMS Learning | **Gián tiếp (con của `Assignment`)** | `Guid TenantId` | `IAuditable`, `IAuditLogged` | Nộp bài và chấm điểm bài tập. |
| 32 | `GradebookWeightConfigs` (`GradebookWeightConfig`) | LMS Learning | **Gián tiếp (con của `ClassGroup`)** | `Guid TenantId` | `IAuditable` | Trọng số sổ điểm theo lớp. |
| 33 | `Invoices` (`Invoice`) | Billing | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `IAuditLogged`, `Version` (`xmin`) | `InvoiceCode` unique theo `(TenantId, InvoiceCode)` (hoặc mang prefix slug để SePay phân biệt). |
| 34 | `LedgerEntries` (`LedgerEntry`) | Billing | **Gián tiếp (con của `Invoice`)** | `Guid TenantId` | `Entity` (append-only) | `IdempotencyKey` chuyển sang unique `(TenantId, IdempotencyKey)`. |
| 35 | `InvoiceInstallments` (`InvoiceInstallment`) | Billing | **Gián tiếp (con của `Invoice`)** | `Guid TenantId` | `IAuditable` | Worker `OverdueInvoiceReminderWorker` quét theo từng tenant `Active`. |
| 36 | `RefundApprovalRequests` (`RefundApprovalRequest`) | Billing | **Thuộc tenant** | `Guid TenantId` | `IAuditable`, `IAuditLogged` | Quy trình duyệt hoàn tiền cô lập theo tenant. |

### 1.3. Các Entity mới sẽ bổ sung ở GĐ 17a–17d
- **`Tenants`** (**Toàn cục** - không có `TenantId`, có `Id`, `Name`, `Slug` unique, `Status` (`Active`/`Suspended`), branding `LogoUrl`/`AccentColor`/`Timezone`/`DefaultLocale`/`ContactEmail`/`ContactPhone`, `FromName`, giới hạn gói `MaxUsers`/`MaxStorageBytes`, cấu hình tự đăng ký `AllowSelfRegistration`/`RequireApproval`/`AllowedSelfRegRoles`/`AllowedEmailDomains`, cấu hình thanh toán riêng `VietQrBankCode`/`VietQrAccountNumber`/`VietQrAccountName`/`VietQrTemplate`/`SePayApiKeyEncrypted` lưu mã hóa bằng `IDataProtectionProvider` hoặc AES-GCM).
- **`TenantInvitations`** (**Thuộc tenant** - GĐ 17b): thư mời qua email (token hash SHA-256 dùng 1 lần, hạn dùng, vai trò, danh sách `ClassGroupId` gán sẵn).
- **`ClassJoinCodes`** (**Thuộc tenant** - GĐ 17b): mã/link tham gia lớp do giáo viên tạo (có hạn, giới hạn lượt `MaxUses`/`UsedCount`, cờ thu hồi `IsRevoked`).
- **`ParentLinkCodes`** (**Thuộc tenant** - GĐ 17b): mã liên kết phụ huynh–học viên do trung tâm cấp (có hạn, dùng 1 lần).
- **`AccountStatusHistory`** (**Thuộc tenant** - GĐ 17c): lịch sử chuyển trạng thái tài khoản (`PendingEmailVerification` → `PendingApproval` → `Active` / `Rejected` / `Suspended` + lý do bắt buộc khi từ chối/khóa).

---

## 2. Danh sách Unique Constraint / Index & Hiệu năng Truy vấn

### 2.1. Các Unique Index bắt buộc chuyển sang theo từng Tenant

| Bảng | Unique Index hiện tại | Unique Index mới sau chuyển đổi | Lý do & Lưu ý PostgreSQL |
|---|---|---|---|
| `Users` | `NormalizedEmail` | **2 Partial Unique Index:**<br>1. `(TenantId, NormalizedEmail) WHERE "TenantId" IS NOT NULL`<br>2. `(NormalizedEmail) WHERE "TenantId" IS NULL` | **Bẫy PostgreSQL:** Trong PostgreSQL mặc định `NULL != NULL`, nên một unique index thường `(TenantId, NormalizedEmail)` sẽ **không chặn** 2 SuperAdmin trùng email. Hai partial index xử lý triệt để cả 2 trường hợp (trùng email giữa các tenant OK; trùng email trong cùng tenant hoặc trùng email SuperAdmin bị chặn). |
| `Subjects` | `Code` | `(TenantId, Code)` | Hai trung tâm đều có thể tạo môn `IELTS-01` hoặc `MATH-12`. |
| `Courses` | `Code` | `(TenantId, Code)` | Hai trung tâm đều có thể dùng mã khóa học `IELTS-FND`. |
| `Classrooms` | `Code` | `(TenantId, Code)` | Hai trung tâm đều có phòng `P101`, `LAB-A`. |
| `ClassGroups` | `Code` | `(TenantId, Code)` | Hai trung tâm đều có mã lớp `IELTS-K01`. |
| `Invoices` | `InvoiceCode` | `(TenantId, InvoiceCode)` | Hai trung tâm có thể tự sinh mã hóa đơn riêng (xem mục Webhook SePay bên dưới về định tuyến tenant). |
| `LedgerEntries` | `IdempotencyKey` | `(TenantId, IdempotencyKey)` | Chống xung đột key giữa 2 cổng ngân hàng của 2 tenant khác nhau. |
| `NotificationPreferences` | `(UserId, Type)` | `(TenantId, UserId, Type)` | Đặt `TenantId` đứng đầu để khớp query filter. |
| `ExamAttempts` | `(ExamId, StudentId, ActiveSlot)` | `(TenantId, ExamId, StudentId, ActiveSlot)` | Giữ nguyên bảo đảm concurrency 1 bài thi đang làm + index có `TenantId` đầu. |
| `ExamMatrixRules` | `(ExamId, TopicId, Difficulty)` | `(TenantId, ExamId, TopicId, Difficulty)` | Đưa `TenantId` lên đầu index. |
| `ExamAccommodations` | `(ExamId, StudentId)` | `(TenantId, ExamId, StudentId)` | Đưa `TenantId` lên đầu index. |
| `AttemptQuestions` | `(AttemptId, QuestionId)` | `(TenantId, AttemptId, QuestionId)` | Đưa `TenantId` lên đầu index. |
| `AttemptAnswers` | `(AttemptId, QuestionId)` | `(TenantId, AttemptId, QuestionId)` | Đưa `TenantId` lên đầu index. |
| `Enrollments` | `(ClassGroupId, StudentId)` | `(TenantId, ClassGroupId, StudentId)` | Đưa `TenantId` lên đầu index. |
| `AttendanceRecords` | `(ClassSessionId, StudentId)` | `(TenantId, ClassSessionId, StudentId)` | Đưa `TenantId` lên đầu index. |
| `AssignmentSubmissions` | `(AssignmentId, StudentId)` | `(TenantId, AssignmentId, StudentId)` | Đưa `TenantId` lên đầu index. |
| `ParentStudentLinks` | `(ParentId, StudentId)` | `(TenantId, ParentId, StudentId)` | Đưa `TenantId` lên đầu index. |
| `GradebookWeightConfigs` | `ClassGroupId` | `(TenantId, ClassGroupId)` | Đưa `TenantId` lên đầu index. |
| `InvoiceInstallments` | `(InvoiceId, InstallmentNumber)` | `(TenantId, InvoiceId, InstallmentNumber)` | Đưa `TenantId` lên đầu index. |
| `RefreshTokens` | `TokenHash` | Giữ nguyên `TokenHash` (global unique - 64 byte random) + thêm index `(TenantId, UserId, FamilyId)` | Refresh token là chuỗi 512-bit ngẫu nhiên, lookup theo `TokenHash` không cần slug và vẫn xác định được `TenantId` từ record. |
| `PasswordResetTokens` | `TokenHash` | Giữ nguyên `TokenHash` (global unique - 32 byte random) + thêm index `(TenantId, UserId, ExpiresAt)` | Tương tự RefreshToken, hash 256-bit ngẫu nhiên là duy nhất toàn cục. |
| `Tenants` (mới) | - | `Slug` (Unique, lowercase `[a-z0-9-]`) | Định danh tenant trên URL `/t/{slug}` và subdomain `{slug}.domain`. |

### 2.2. Index hiệu năng cho truy vấn thống kê & vận hành (đặt `TenantId` đứng đầu)
Vì mọi truy vấn từ EF Core đều có điều kiện `WHERE "TenantId" = @p0`, các non-unique index quan trọng cần có `TenantId` làm cột dẫn đầu (leading column) để PostgreSQL thực hiện **Index Scan** thay vì Sequential Scan / Bitmap Filter:
- `ExamAttempts`: `(TenantId, ExamId, Status)`, `(TenantId, Status, ExpiresAt)` (phục vụ `GetExamStatistics`, `ItemAnalysisAndReport`, `AutoSubmitExpiredAttemptsWorker`).
- `Questions`: `(TenantId, SubjectId, TopicId, Difficulty)`, `(TenantId, CreatedByTeacherId)` (phục vụ sinh đề ma trận).
- `Exams`: `(TenantId, SubjectId, IsPublished)`, `(TenantId, CreatedByTeacherId)`.
- `Invoices`: `(TenantId, StudentId, Status)`, `(TenantId, DueDate, Status)` (phục vụ báo cáo doanh thu/công nợ và `OverdueInvoiceReminderWorker`).
- `ClassSessions`: `(TenantId, ClassroomId, StartsAt, EndsAt)`, `(TenantId, TeacherId, StartsAt, EndsAt)`, `(TenantId, ClassGroupId, StartsAt)`.
- `AuditLogs`: `(TenantId, OccurredAt)`, `(TenantId, EntityName, EntityId)`.
- `Notifications`: `(TenantId, UserId, IsRead, CreatedAt)`.
- `OutboxMessages`: `(TenantId, ProcessedAt, OccurredAt)`.
- `GradeAppeals` & `RefundApprovalRequests`: `(TenantId, Status, CreatedAt)`.

---

## 3. Kiểm toán Toàn bộ Điểm Có Thể Rò Rỉ Chéo Tenant (Leak Surfaces)

### 3.1. CỰC KỲ NGHIÊM TRỌNG - 43 lời gọi `.IgnoreQueryFilters()` hiện có
Quét toàn bộ `src/` phát hiện **43 chỗ** đang gọi `.IgnoreQueryFilters()` (trong `ManageDeletedRecords`, `GetExamStatistics`, `GetExamQuestionAnalytics`, `ItemAnalysisAndReport`, `BillingExtensionsFeatures`, `ManageInvoices`, `ProcessSePayWebhook`, `ExamAccommodations`, `ManualGradingAndAppeals`, `ClassesAndSchedules`, `CoursesAndClassrooms`, `EnrollmentsAndAttendance`, `LmsLearningFeatures`, `Subjects`, `CreateUser`, `ImportUsersCsv`, `OverdueInvoiceReminderWorker`, `DevDataSeeder`).

- **Nguyên nhân:** Trước đây `AppDbContext` chỉ có 1 query filter duy nhất là `!e.IsDeleted`. Các handler gọi `.IgnoreQueryFilters()` chỉ để đọc tên user/question/class đã soft-delete hoặc kiểm tra trùng `Code`/`Email` kể cả bản ghi đã xóa mềm.
- **Nguy cơ rò rỉ:** Trong EF Core 8, mỗi entity chỉ có **một** biểu thức `HasQueryFilter`. Khi ghép `TenantId` vào cùng filter với `!e.IsDeleted`, **toàn bộ 43 chỗ gọi `.IgnoreQueryFilters()` này sẽ vô tình tắt luôn bộ lọc `TenantId`**, dẫn đến rò rỉ dữ liệu chéo tenant nghiêm trọng (ví dụ: `ManageDeletedRecords` của Admin tenant A thấy & khôi phục được user/exam bị xóa của tenant B; `CreateUser` bị báo trùng email với tenant khác; `ManageInvoices` join nhầm user).
- **Giải pháp bắt buộc:**
  1. Tạo extension method an toàn `IgnoreSoftDeleteFilter(tenantId)` (bên trong gọi `.IgnoreQueryFilters().Where(e => e.TenantId == tenantId)`) cho các truy vấn cần đọc bản ghi đã xóa mềm trong đúng tenant.
  2. Chuyển toàn bộ 40/43 chỗ trong `VinaExam.Application` sang dùng helper này.
  3. Viết **Architecture / Reflection Test** (hoặc Roslyn/source scan test) cảnh báo/fail CI nếu có lời gọi `.IgnoreQueryFilters()` trần bên ngoài danh sách ngoại lệ được phê duyệt (`SuperAdmin`, `BackgroundServices`, `SePayWebhook`, `DevDataSeeder`, `IgnoreSoftDeleteFilter`).

### 3.2. Raw SQL / Stored Query
- **Hiện trạng:** Quét toàn bộ `src/` - **0 chỗ** dùng `FromSqlRaw`, `FromSqlInterpolated`, `ExecuteSqlRaw`, `ExecuteSqlInterpolated`. Toàn bộ truy vấn đi qua LINQ EF Core.
- **Rủi ro tương lai:** Nếu về sau bổ sung raw SQL cho báo cáo, bắt buộc có `WHERE "TenantId" = @tenantId` (cấm phụ thuộc EF query filter vì raw SQL không áp dụng filter).

### 3.3. Thống kê, Báo cáo & Export (CSV / iCal / PDF)
- **Thống kê & Item Analysis** (`GetExamStatistics.cs`, `GetExamQuestionAnalytics.cs`, `ItemAnalysisAndReport.cs`): đều có `.IgnoreQueryFilters()` khi join `Users` / `Questions` → cần chuyển sang `IgnoreSoftDeleteFilter(tenantId)`. Ngoài ra cần kiểm tra `examId` thuộc đúng tenant (query filter sẽ tự trả `404 NotFound` nếu khác tenant - chống đoán ID).
- **Báo cáo tài chính** (`BillingExtensionsFeatures.cs` - `GetFinancialSummary`): tổng hợp doanh thu theo tháng/lớp và công nợ; phải lọc theo `TenantId` và thay `.IgnoreQueryFilters()` khi lấy tên `ClassGroups`.
- **Export CSV** (`ExamsController.ExportReport`, `LmsLearningController.ExportGradebook`): chỉ xuất dữ liệu của tenant hiện tại; kiểm tra `classGroupId`/`examId` nằm trong tenant.
- **Export iCal (`.ics`)** (`LmsLearningController.ExportIcal`): hiện đang hardcode `PRODID:-//VinaExam//LMS Schedule//EN` → cần đổi theo thương hiệu/tên tenant và chỉ xuất buổi học thuộc tenant hiện tại.
- **Hóa đơn / Biên lai PDF**: hiện tại thực hiện qua chế độ in PDF trên frontend (`AdminInvoicesPage.tsx` - `window.print()`) → GĐ 17d sẽ hiển thị logo, tên, thông tin liên hệ và màu nhấn của tenant hiện tại.
- **Chứng chỉ PDF & Tìm kiếm toàn cục:** Hiện trạng codebase **chưa có** module sinh chứng chỉ PDF hay endpoint tìm kiếm toàn cục; nếu bổ sung sau này phải kế thừa trực tiếp `AppDbContext` có `TenantId` filter và gắn thương hiệu tenant.

### 3.4. Caching (In-Memory / Redis) & Realtime (SignalR / SSE)
- **Hiện trạng:** Quét toàn bộ `src/` - **chưa có** `IMemoryCache`, `IDistributedCache`, Redis, SignalR Hub, hay SSE endpoint (thông báo hiện dùng polling 30s qua REST API).
- **Quy ước bắt buộc khi thêm cache (ví dụ cache `TenantInfo` theo `slug`/`id`):**
  - Mọi cache key nghiệp vụ phải có tiền tố `t:{tenantId}:{module}:{key}`.
  - Riêng cache metadata tenant (cho Tenant Resolution Middleware) dùng key `platform:tenant:slug:{slug}` và `platform:tenant:id:{id}`, **phải invalidate ngay** khi SuperAdmin sửa branding, thanh toán, hoặc đổi trạng thái `Active` ↔ `Suspended`.

### 3.5. Background Services (3 worker hiện có + 1 worker mới)
| Worker | Hiện trạng | Nguy cơ khi Multi-Tenant | Cách xử lý chuẩn |
|---|---|---|---|
| `AutoSubmitExpiredAttemptsWorker` | Query thẳng `dbContext.ExamAttempts` không có `HttpContext` / `TenantContext`. | Query filter sẽ trả rỗng (nếu `CurrentTenantId == null`) hoặc xử lý cả attempt của tenant đang bị `Suspended`. | Lấy danh sách `TenantId` có `Status == Active` (bypass có chú thích), vòng lặp theo từng tenant, tạo `AsyncScope`, set `ITenantContext.SetTenant(tenantId)` rồi mới query & dispatch `AutoSubmitAttemptCommand`. |
| `OverdueInvoiceReminderWorker` | Query `Invoices`, `InvoiceInstallments`, `Users.IgnoreQueryFilters()`, hardcode `"VinaExam - ..."` và link `"/vi/student/invoices"`. | Lẫn dữ liệu giữa tenant, nhắc nợ cả tenant `Suspended`, email sai thương hiệu & thiếu slug tenant. | Lặp theo từng tenant `Active`, set `ITenantContext`, dùng `Tenant.Name`, `Tenant.DefaultLocale`, `PublicBaseUrl` + slug/subdomain, và gán `TenantId` vào `Notification` + `OutboxMessage`. |
| `OutboxEmailWorker` | Query `OutboxMessages` không phân biệt tenant, gửi bằng 1 `EmailOptions.FromName = "VinaExam"` duy nhất. | Gửi email của tenant đang `Suspended`; hiển thị sai tên trung tâm ở `FromName`; retry chưa có exponential backoff. | Đọc `OutboxMessages` (bypass có chú thích) kèm `TenantId`, bỏ qua/hoãn message của tenant `Suspended`, lấy `FromName` theo tenant (fallback `EmailOptions.FromName`), bổ sung `NextRetryAt` (exponential backoff) để tránh spam SMTP. |
| `ExpiredRegistrationCleanupWorker` (mới ở GĐ 17c) | Chưa có. | Quét tài khoản `PendingEmailVerification` hết hạn. | Lặp theo từng tenant `Active` để dọn dẹp và ghi `AuditLog` đúng `TenantId`. |

### 3.6. Webhook SePay & Thanh toán VietQR
- **Hiện trạng:**
  - `WebhooksController.ReceiveSePay` xác thực bằng **1 key dùng chung duy nhất** `BillingOptions.SePayApiKey`.
  - `VietQrService` đọc **1 tài khoản ngân hàng duy nhất** `BillingOptions.{BankCode, AccountNumber, AccountName}`.
  - `ProcessSePayWebhook` tìm `Invoice` theo `InvoiceCode` toàn cục và gửi email biên lai trực tiếp qua `IEmailSender` (hardcode `[VinaExam]`, chưa đi qua Outbox).
- **Nguy cơ rò rỉ nghiêm trọng:**
  - Webhook là request anonymous từ SePay (không có JWT). Nếu dùng 1 endpoint `/api/v1/webhooks/sepay` chung, 2 tenant có thể trùng `InvoiceCode` hoặc tenant A gửi giả webhook với key của mình để gạch nợ hóa đơn tenant B!
- **Giải pháp đề xuất:**
  1. Chuyển endpoint webhook sang theo tenant: `POST /api/v1/webhooks/sepay/{tenantSlug}` (giữ route cũ `/api/v1/webhooks/sepay` fallback về tenant mặc định chỉ để tương thích ngược nếu cần, hoặc cấu hình rõ ràng).
  2. Resolve `Tenant` từ `{tenantSlug}` → kiểm tra `Tenant.Status == Active` → giải mã `Tenant.SePayApiKeyEncrypted` → so sánh constant-time (`CryptographicOperations.FixedTimeEquals`) với `Authorization: Apikey <key>` của **đúng tenant đó**.
  3. Đặt `ITenantContext.SetTenant(tenant.Id)` trước khi gọi `SePayWebhookCommand` → mọi truy vấn `Invoices` và `LedgerEntries` chỉ thấy dữ liệu của đúng tenant đó!
  4. `VietQrService` nhận cấu hình ngân hàng của tenant hiện tại (fallback `BillingOptions` cho tenant mặc định).
  5. Chuyển email xác nhận thanh toán sang `OutboxMessages` gắn thương hiệu tenant.

### 3.7. File Upload (Local & Cloudinary)
- **Hiện trạng:**
  - `CloudinaryFileStorageService`: lưu vào `Folder = $"vinaexam/{folder}"` (không có `TenantId` / `slug`).
  - `LocalFileStorageService`: lưu vào `{LocalBasePath}/{safeFolder}/{guid}{ext}` (không có `TenantId` / `slug`), `DeleteAsync` chỉ kiểm tra nằm trong `rootPath` mà không kiểm tra `publicId` có thuộc tenant hiện tại hay không!
- **Nguy cơ:** Trộn lẫn file giữa các tenant; nếu một API truyền `publicId` để xóa file, user tenant A có thể xóa file của tenant B; không tính được dung lượng (`MaxStorageBytes`) theo từng tenant.
- **Giải pháp:**
  - Prefix tự động theo tenant trong `IFileStorageService`: `vinaexam/tenants/{tenantId}/{folder}` (Cloudinary) và `{LocalBasePath}/tenants/{tenantId}/{safeFolder}/{guid}{ext}` (Local).
  - `DeleteAsync` kiểm tra `publicId` bắt buộc bắt đầu bằng prefix của `currentTenantId`.
  - Theo dõi `StorageUsedBytes` trên `Tenant` (hoặc tổng `FileSizeBytes` khi upload/xóa) để kiểm tra giới hạn gói `MaxStorageBytes`.

### 3.8. Auth, JWT, Refresh Token, Password Reset & Authorization Policies
- **Login (`Login.cs`):** Hiện lookup `Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail)`. Khi cho phép trùng email giữa các tenant:
  - Phải xác định tenant trước khi query `Users` (từ route/header/subdomain `tenantSlug`).
  - **SuperAdmin login:** Đăng nhập ở cổng platform (không có `tenantSlug` hoặc slug đặc biệt như `platform` / endpoint `/api/v1/platform/auth/login`), chỉ match user có `TenantId == null && Role == SuperAdmin`.
  - **Tenant Suspended:** Chặn đăng nhập ngay với thông báo rõ ràng (403/401).
- **JWT Claims (`JwtTokenService.cs` & `CurrentUser.cs`):**
  - Bổ sung claim `tenant_id` (rỗng/không có nếu `SuperAdmin`) và `tenant_slug`.
  - **Quy tắc bất biến:** Đối với mọi request đã xác thực (có JWT), `ITenantContext.CurrentTenantId` **CHỈ lấy từ JWT claim `tenant_id`**, **KHÔNG BAO GIỜ tin `X-Tenant-Id` hay `tenantId` từ body/query của client**. Nếu URL/header có `tenantSlug` khác với `tenant_slug` trong JWT → trả `403 Forbidden` ngay tại middleware.
- **Refresh Token (`RefreshSession.cs`):**
  - Lookup theo `TokenHash` (bypass filter để tìm đúng token), sau đó kiểm tra: `existingToken.User.IsActive`, `existingToken.User.Status == Active`, và nếu `existingToken.TenantId != null` thì kiểm tra `Tenant.Status == Active`. Nếu Tenant bị `Suspended` → thu hồi token & từ chối refresh.
  - Khi SuperAdmin tạm khóa Tenant → thu hồi hàng loạt (`Revoke`) tất cả `RefreshTokens` đang hoạt động của `TenantId` đó.
- **Authorization Policies (`Api/Auth/Policies.cs` & `DependencyInjection.cs`):**
  - Bổ sung `UserRole.SuperAdmin` và policy `Policies.SuperAdminOnly`.
  - `ResourceOwnerAuthorizationHandler`: kiểm tra thêm `resource.TenantId == currentTenantId` (Admin trung tâm chỉ quản lý resource của **chính trung tâm mình**, không được đụng sang trung tâm khác).
- **Password Reset (`PasswordResetAndProfile.cs`):**
  - `ForgotPasswordCommand` phải chạy trong ngữ cảnh tenant hiện tại (resolved từ slug/subdomain) để không nhầm 2 user trùng email ở 2 tenant khác nhau; link reset xây dựng từ `PublicBaseUrl` + slug/subdomain của tenant đó (không hardcode `http://localhost:5173/vi/reset-password`).
- **Rate Limiting (`Api/DependencyInjection.cs`):**
  - Hiện chỉ partition theo IP (`RemoteIpAddress`). Ở GĐ 17c (tự đăng ký), bổ sung partition theo `(IP, TenantSlug)` và theo `(TenantSlug, Email)` để 1 tenant bị spam không ảnh hưởng tenant khác.

### 3.9. Audit Log, Seed Data & Email Templates
- **AuditLog (`AuditableEntityInterceptor.cs` & `GetAuditLogs.cs`):**
  - Interceptor hiện không gán `TenantId` cho `AuditLog`. Cần gán `TenantId = currentTenantContext.CurrentTenantId` (hoặc lấy từ entity nếu là `ITenantEntity`).
  - `GetAuditLogs`: Admin trung tâm chỉ thấy log có `TenantId == currentTenantId` (không thấy log của tenant khác hay log SuperAdmin); SuperAdmin có màn hình Platform Audit Logs riêng.
  - Ghi log cho **mọi thao tác của SuperAdmin** (tạo tenant, khóa/mở tenant, đổi giới hạn gói).
- **Seed Data (`DevDataSeeder.cs`):**
  - Hiện kiểm tra trùng theo global `IgnoreQueryFilters()`. Cần nâng cấp để:
    1. Seed 1 tài khoản `SuperAdmin` (`superadmin@vinaexam.vn`, `TenantId = null`).
    2. Seed **Tenant mặc định (`default`)** chứa dữ liệu demo cũ (`admin@vinaexam.vn`, `teacher@vinaexam.vn`, `student@vinaexam.vn`, `parent@vinaexam.vn`, khóa IELTS...) để không phá bất kỳ kịch bản/test cũ nào.
    3. Seed **Tenant thứ 2 (`sunshine` - Trung tâm Anh ngữ Sunshine)** với dữ liệu riêng biệt (giáo viên, học viên, khóa học, đề thi, hóa đơn, màu nhấn riêng, thậm chí có 1 email học viên trùng với tenant `default` để demo thực tế email trùng giữa 2 tenant!).
- **Email Templates:**
  - Hiện đang hardcode `"VinaExam"` rải rác trong `PasswordResetAndProfile.cs`, `OverdueInvoiceReminderWorker.cs`, `ProcessSePayWebhook.cs`. Cần gom về 1 `ITenantEmailTemplateRenderer` song ngữ `vi`/`en` gắn tên, logo, màu nhấn, và `PublicBaseUrl` của từng tenant.

### 3.10. Frontend (`web/`)
- **Routing hiện tại:** `/:lang/...` (`/vi/login`, `/en/admin/...`).
- **Cần mở rộng (không phá route cũ):**
  - Hỗ trợ xác định tenant qua **subdomain** (`sunshine.vinaexam.vn`) HOẶC **path prefix** (`/t/:tenantSlug/:lang/login`, `/t/:tenantSlug/:lang/register`) + giữ `/vi/login` mặc định trỏ về tenant `default` (hoặc cho phép nhập/chọn mã trung tâm trên trang Login) để dev local `localhost:5173` chạy mượt không cần sửa file `hosts`.
  - `api.ts`: gửi header `X-Tenant-Slug` trên các request public (login, forgot-password, register, public tenant branding) - còn các request đã đăng nhập thì backend vẫn lấy `TenantId` từ JWT claim.
  - `localStorage` key (`vinaexam_auth`): lưu kèm `tenantSlug` và kiểm tra khớp khi chuyển giữa 2 tenant trên cùng trình duyệt; khi 401 redirect về đúng trang login của tenant đó.
  - White-label (GĐ 17d): nạp `GET /api/v1/tenants/public/{slug}` để áp CSS variable `--accent` (với kiểm tra tự động độ tương phản WCAG AA trên nền trắng/đen), logo, tên trung tâm, ngôn ngữ mặc định.

### 3.11. Load Test (`loadtests/exam-submit-200vus.js`)
- Hiện đăng nhập `POST /api/v1/auth/login` không truyền `tenantSlug`. Cần hỗ trợ `TENANT_SLUG` (mặc định `default`) và chạy lại k6 ở cuối GĐ 17a để so sánh độ trễ `p(95)` trước/sau khi thêm `TenantId` và index mới vào `docs/LOAD_TESTING.md`.

---

## 4. Rủi Ro Chính & Biện Pháp Giảm Thiểu

| Mức độ | Rủi ro | Giảm thiểu |
|---|---|---|
| **Cao** | **43 lời gọi `.IgnoreQueryFilters()` cũ làm thủng cô lập tenant** | Thay thế toàn bộ bằng `IgnoreSoftDeleteFilter(tenantId)` + thêm Architecture Test fail CI nếu có `.IgnoreQueryFilters()` trần không nằm trong whitelist. |
| **Cao** | **Thêm entity mới trong tương lai mà quên gắn `ITenantEntity` hoặc query filter** | Viết Automated Reflection Test (`TenancyFilterCoverageTests`) quét toàn bộ `Model.GetEntityTypes()` trong `AppDbContext`: mọi entity có `TenantId` bắt buộc có QueryFilter chứa `TenantId`, và mọi `DbSet` ngoài danh sách global (`Tenant`) bắt buộc implement `ITenantEntity` hoặc `IOptionalTenantEntity` - fail CI ngay nếu thiếu. |
| **Cao** | **IDOR chéo tenant khi truyền ID trực tiếp, hoặc gán FK chéo tenant** (VD: tạo `Exam` ở tenant A nhưng truyền `SubjectId` của tenant B) | Query filter tự chặn khi handler validate `await dbContext.Subjects.AnyAsync(s => s.Id == req.SubjectId)` → trả `404`. Viết Integration Test cô lập bắt buộc cho **tất cả các module** (Exam, Question, Attempt, Grading, Appeal, Analytics, LMS, Attendance, Gradebook, Assignment, Material, Notification, Billing/Webhook, AuditLog, Export). |
| **Cao** | **Migration dữ liệu cũ thất bại do NOT NULL `TenantId` hoặc phá unique constraint cũ** | Migration 3 bước trong cùng 1 transaction: (1) tạo bảng `Tenants` + insert tenant `default` với `Guid` cố định; (2) thêm cột `TenantId` nullable → `UPDATE` toàn bộ bản ghi cũ gán `default` → `ALTER COLUMN SET NOT NULL` (trừ 5 bảng nullable); (3) drop unique index cũ → tạo unique index mới theo `(TenantId, ...)`. |
| **Trung bình** | **PostgreSQL `NULL` uniqueness trên `Users(TenantId, NormalizedEmail)`** | Dùng 2 partial unique index (`WHERE "TenantId" IS NOT NULL` và `WHERE "TenantId" IS NULL`) thay vì 1 unique index thường. |
| **Trung bình** | **BackgroundService chạy không có `HttpContext` nên `CurrentTenantId` là `null`** | Tạo `ITenantContext` (scoped) có `SetTenant(Guid)` và `BeginBypassScope(string reason)` tách biệt với `ICurrentUser`; mọi worker đều lặp theo danh sách tenant `Active` và tạo scope riêng cho từng tenant. |
| **Trung bình** | **Rò rỉ secret thanh toán SePay trong DB / AuditLog** | Mã hóa `SePayApiKeyEncrypted` bằng ASP.NET Core Data Protection (hoặc AES-256-GCM với master key từ env), đánh dấu `[AuditMasked]`, không bao giờ trả về plaintext trên API. |

---

## 5. Đề Xuất Thứ Tự Triển Khai (GĐ 17a → 17d)

1. **Giai đoạn 17a - Lõi Multi-Tenant, Migration, Test Cô lập & Load Test:**
   - Thêm entity `Tenant`, interface `ITenantEntity` / `IOptionalTenantEntity`, `ITenantContext`, `TenantResolutionMiddleware`, `TenantSaveChangesInterceptor`.
   - Thêm `TenantId` vào toàn bộ 36 entity, gộp query filter `(TenantId + IsDeleted)` trong `AppDbContext`, sửa toàn bộ 43 chỗ `.IgnoreQueryFilters()`.
   - Cập nhật JWT (`tenant_id`, `tenant_slug`), `Login` (theo `tenantSlug`/subdomain, cho phép trùng email giữa tenant), `RefreshSession`, `ForgotPassword`, `WebhooksController` (`/sepay/{tenantSlug}`), `FileStorageService` (prefix theo tenant), 3 BackgroundWorkers, `DevDataSeeder` (2 tenant demo `default` & `sunshine` + `SuperAdmin`).
   - Tạo migration PostgreSQL an toàn (giữ nguyên 100% dữ liệu cũ trong tenant `default`), cập nhật toàn bộ unique & composite index có `TenantId` đứng đầu.
   - Viết **Test tự động quét entity thiếu filter** (`TenancyFilterCoverageTests`), **Test cô lập chéo tenant cho từng module**, ghi **ADR-023** vào `docs/DECISIONS.md`, và chạy lại k6 load test so sánh trước/sau.
2. **Giai đoạn 17b - SuperAdmin & Luồng Onboarding Chính:**
   - Vai trò `SuperAdmin` + giao diện quản lý Tenant (tạo trung tâm + gửi thư mời Admin đầu tiên, khóa/mở tenant thu hồi refresh token & dừng job, thống kê sử dụng, chỉnh giới hạn gói `MaxUsers`/`MaxStorageBytes`, Platform Audit Logs).
   - Thư mời qua email (`TenantInvitations`) gán sẵn vai trò/lớp, nâng cấp Import CSV/Excel theo tenant (tôn trọng giới hạn gói + gửi mời hàng loạt), mã/link tham gia lớp (`ClassJoinCodes`), mã liên kết phụ huynh (`ParentLinkCodes`).
3. **Giai đoạn 17c - Tự Đăng Ký Tùy Chọn, Duyệt Tài Khoản & Email/Thông Báo Theo Tenant:**
   - `AccountStatus` (`PendingEmailVerification`, `PendingApproval`, `Active`, `Rejected`, `Suspended`) + `AccountStatusHistory` + migration đặt user cũ là `Active`.
   - Trang `/t/{slug}/register` (tôn trọng cấu hình `AllowSelfRegistration`, `RequireApproval`, domain email, chống Admin), captcha interface (có `FakeCaptchaVerifier`), rate limit theo `(IP, Tenant, Email)`, anti-enumeration, worker dọn đăng ký hết hạn.
   - Màn hình duyệt/từ chối hàng loạt cho Admin trung tâm (optimistic concurrency, lý do bắt buộc khi từ chối, badge chờ duyệt trên sidebar/dashboard).
   - Nâng cấp Outbox + `ITenantEmailTemplateRenderer` song ngữ vi/en, `FromName` theo tenant, retry/backoff, màn hình xem email lỗi cho Admin tenant.
4. **Giai đoạn 17d - White-Label Nhẹ, Thanh Toán Riêng, Rà Bảo Mật & Tài Liệu:**
   - Giao diện cấu hình thương hiệu trung tâm (logo, tên, màu nhấn với kiểm tra tự động WCAG AA, ngôn ngữ/múi giờ mặc định) áp lên Login, AppShell, Email, Hóa đơn in PDF, iCal.
   - Giao diện cấu hình VietQR + SePay API key riêng (lưu mã hóa) cho từng trung tâm.
   - Rà soát bảo mật OWASP & IDOR chéo tenant; cập nhật `README.md`, `docs/ARCHITECTURE.md` (sơ đồ tenancy + state machine Mermaid), `docs/DECISIONS.md`, `docs/DEPLOYMENT.md` (biến môi trường mới, wildcard subdomain/DNS).

---

## 6. Điểm Cần Xác Nhận Trước Khi Code GĐ 17a

1. **Cách định danh tenant khi đăng nhập / truy cập:** Bạn đã chốt cho phép trùng email giữa các tenant và xác định tenant qua **slug/subdomain**. Mình đề xuất hỗ trợ **cả hai** (ưu tiên subdomain `{slug}.domain` ở Production; fallback đường dẫn `/t/{slug}/:lang/...` và/hoặc ô chọn/nhập mã trung tâm ở local dev `localhost:5173`, mặc định `default` cho URL `/vi/login` cũ) - bạn có đồng ý không?
2. **Webhook SePay:** Chuyển sang `POST /api/v1/webhooks/sepay/{tenantSlug}` để xác thực đúng `SePayApiKey` của từng trung tâm (và giữ route cũ `/api/v1/webhooks/sepay` map về tenant `default` để không phá tích hợp cũ) - bạn có đồng ý không?
3. **Denormalize `TenantId` lên toàn bộ bảng con:** Để mọi `DbSet<T>` đều có flat query filter và index nhanh không cần JOIN bảng cha - bạn xác nhận triển khai theo phương án này chứ?
