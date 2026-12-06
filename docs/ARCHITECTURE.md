# Kiến trúc hệ thống - VinaExam

> Tài liệu mô tả kiến trúc tổng thể, sơ đồ dữ liệu (ERD) và các luồng kỹ thuật trọng tâm của VinaExam.

---

## 1. Kiến trúc Clean Architecture & Luật phụ thuộc

Phụ thuộc chỉ đi theo một chiều **từ ngoài vào trong** và được kiểm tra tự động trong CI bởi [`VinaExam.ArchitectureTests`](../tests/VinaExam.ArchitectureTests/LayerDependencyTests.cs).

```mermaid
flowchart LR
    Web["React SPA + Nginx<br/>(web/)"] -->|"HTTP/JSON + JWT"| Api["VinaExam.Api<br/>Controllers, Auth Policies,<br/>Rate Limiting, Swagger, ProblemDetails"]
    Api --> App["VinaExam.Application<br/>MediatR CQRS, ValidationBehavior,<br/>Interfaces (IAppDbContext, IVietQrService...)"]
    Api -.->|"DI Wiring"| Infra["VinaExam.Infrastructure<br/>EF Core 8 + SQL Server,<br/>Interceptors, Background Worker,<br/>Storage / SePay / MailKit"]
    Infra --> App
    App --> Domain["VinaExam.Domain<br/>Entities, Value Objects,<br/>ExamPaperGenerator, ExamGrader,<br/>ScheduleConflictDetector"]
    Infra --> Sql[("SQL Server 2022")]
    Infra --> Ext["External Adapters<br/>(Local/Cloudinary, VietQR/SePay, Mailpit/SMTP)"]
```

---

## 2. Sơ đồ thực thể - quan hệ (ERD)

```mermaid
erDiagram
    Users ||--o{ RefreshTokens : "has sessions"
    Users ||--o{ ParentStudentLinks : "parent / student"
    Users ||--o{ ExamAttempts : "takes"
    Users ||--o{ Enrollments : "enrolls"
    Users ||--o{ Invoices : "billed"

    Subjects ||--o{ Topics : "contains"
    Subjects ||--o{ Questions : "owns"
    Subjects ||--o{ Exams : "has"
    Topics ||--o{ Questions : "categorizes"
    Questions ||--o{ QuestionOptions : "has options"

    Exams ||--o{ ExamMatrixRules : "defines"
    Topics ||--o{ ExamMatrixRules : "targets"
    Exams ||--o{ ExamAttempts : "attempted in"
    ExamAttempts ||--o{ AttemptQuestions : "snapshots"
    ExamAttempts ||--o{ AttemptAnswers : "autosaves"
    ExamAttempts ||--o{ SuspiciousActivityLogs : "logs"

    Courses ||--o{ ClassGroups : "instantiated as"
    ClassGroups ||--o{ ClassSessions : "scheduled"
    Classrooms ||--o{ ClassSessions : "hosts"
    ClassGroups ||--o{ Enrollments : "has students"
    ClassSessions ||--o{ AttendanceRecords : "tracks"
    ClassGroups ||--o{ ProgressGrades : "grades"

    Invoices ||--o{ LedgerEntries : "append-only"

    ExamAttempts {
        guid Id PK
        guid ExamId FK
        guid StudentId FK
        int Seed
        datetimeoffset StartedAt
        datetimeoffset ExpiresAt
        string Status
        guid ActiveSlot "Unique with (ExamId, StudentId)"
        decimal Score
        binary RowVersion "Optimistic Concurrency"
    }

    Invoices {
        guid Id PK
        string InvoiceCode UK
        guid StudentId FK
        decimal OriginalAmount
        decimal DiscountAmount
        decimal PaidAmount
        decimal RefundedAmount
        string Status
        binary RowVersion
    }

    LedgerEntries {
        guid Id PK
        guid InvoiceId FK
        string Type "Charge/Discount/Payment/Refund"
        decimal Amount
        decimal SignedAmount
        string IdempotencyKey UK
    }
```

---

## 3. Luồng Nộp bài đồng thời (Idempotency + `RowVersion` + Auto-submit)

Hàng trăm học sinh nộp bài cùng lúc, hoặc học sinh bấm nộp trùng thời điểm `AutoSubmitExpiredAttemptsWorker` quét hết giờ:

```mermaid
sequenceDiagram
    participant S1 as Student Request #1
    participant S2 as Student Request #2 / Worker
    participant API as SubmitAttemptHandler
    participant DB as SQL Server (ExamAttempts)

    par Concurrent Submit
        S1->>API: POST /api/v1/attempts/{id}/submit
        S2->>API: POST /api/v1/attempts/{id}/submit
    end

    API->>DB: Load ExamAttempt (Status=InProgress, RowVersion=0x01)
    API->>DB: Load ExamAttempt (Status=InProgress, RowVersion=0x01)

    Note over API: Pure Domain Service ExamGrader<br/>computes score (incl. partial credit)

    API->>DB: UPDATE ExamAttempts SET Status=Submitted, ActiveSlot=Id<br/>WHERE Id=@id AND RowVersion=0x01
    DB-->>API: 1 row affected (Request #1 WINS)
    API-->>S1: 200 OK (AttemptResultDto)

    API->>DB: UPDATE ExamAttempts SET Status=Submitted, ActiveSlot=Id<br/>WHERE Id=@id AND RowVersion=0x01
    DB-->>API: 0 rows affected -> DbUpdateConcurrencyException
    Note over API: ClearChangeTracker() & reload persisted result
    API->>DB: SELECT graded AttemptResultDto
    DB-->>API: Persisted result (no double-grading)
    API-->>S2: 200 OK (Same AttemptResultDto - Idempotent)
```

---

## 4. Luồng Thanh toán VietQR & Webhook SePay (Idempotent + Append-only Ledger)

```mermaid
sequenceDiagram
    participant Student as Học viên / Phụ huynh
    participant API as VinaExam API
    participant Bank as Ngân hàng / SePay
    participant DB as SQL Server (Invoices + LedgerEntries)
    participant Mail as Email (Mailpit / SMTP)

    Student->>API: GET /api/v1/invoices/{id}
    API-->>Student: InvoiceDetail + VietQR (nội dung CK = InvoiceCode)
    Student->>Bank: Quét QR & chuyển khoản

    Bank->>API: POST /api/v1/webhooks/sepay<br/>Header: Authorization: Apikey <secret>
    Note over API: Constant-time API key verification<br/>Extract InvoiceCode via InvoiceCodeParser
    API->>DB: Check IdempotencyKey = "SEPAY-<RefCode>"
    alt Lần đầu nhận giao dịch
        API->>DB: BEGIN TX -> INSERT LedgerEntry (Payment, -Amount)<br/>UPDATE Invoice (PaidAmount, Status) -> COMMIT
        DB-->>API: OK
        API->>Mail: Send receipt email (best-effort)
        API-->>Bank: 200 OK (Processed=true)
    else Webhook gửi trùng (hoặc đồng thời va UNIQUE INDEX)
        DB-->>API: Already exists / Unique violation
        API-->>Bank: 200 OK (AlreadyProcessed=true, Idempotent)
    end
```

---

## 5. Bảo mật cơ bản (OWASP Top 10 Checklist)

| Hạng mục | Biện pháp đã triển khai trong VinaExam |
| --- | --- |
| **Broken Access Control (A01)** | Role-based policies (`AdminOnly`, `TeacherOrAdmin`, `StudentOnly`, `ParentOnly`) + `ResourceOwnerAuthorizationHandler` kiểm tra quyền sở hữu tài nguyên (GV chỉ sửa câu hỏi/lớp của mình, PH chỉ xem con mình). |
| **Cryptographic Failures (A02)** | Mật khẩu băm bằng PBKDF2-HMAC-SHA512 (`PasswordHasher<User>`), Refresh token chỉ lưu **SHA-256 hash**, so sánh webhook API key bằng `CryptographicOperations.FixedTimeEquals`. |
| **Injection (A03)** | Toàn bộ truy vấn dùng EF Core LINQ parameterized queries (không nối chuỗi SQL). |
| **Auth & Session (A07)** | JWT ngắn hạn + Refresh Token Rotation + **Family Reuse Detection** + Account Lockout (5 lần sai) + Rate Limiting theo IP trên `/auth/login`, `/auth/refresh`. |
| **Security Misconfiguration (A05)** | Security headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`), `ProblemDetails` không lộ stack trace, Docker chạy non-root user (`UID 1654`) trên ảnh chiseled không shell, Swagger tắt mặc định ở Production. |
| **Logging & Monitoring (A09)** | Serilog structured logging kèm `traceId`, bảng `AuditLogs` ghi nhận trước/sau thao tác nhạy cảm và tự động che `[AuditMasked]` (không bao giờ lộ `PasswordHash`). |


---

## 6. Mở rộng Kiến trúc Giai đoạn 9–16

- **Frontend Production Architecture (`web/`):** Design System CSS variables (Light/Dark) + Radix UI primitives + `react-i18next` định tuyến `/:lang/...` (`/vi/...`, `/en/...`) + `React.lazy` route code-splitting + Focus Mode cho màn hình làm bài. Toàn bộ secret được giữ tuyệt đối ở backend (`.env` gốc).
- **Strategy Grading & Psychometrics:** 7 loại câu hỏi (`IQuestionGradingStrategy`), chấm tay tự luận + phúc khảo có `AuditLog`, chống gian lận có trọng số (`SuspicionScore`), và `ItemAnalysisCalculator` (độ khó $p$, độ phân biệt $D$ theo nhóm 27%).
- **LMS Learning & Gradebook:** Thông báo lớp, Tài liệu theo chương, Bài tập + nộp bài/chấm điểm, Sổ điểm tổng hợp tính theo trọng số (`GradebookCalculator`), Waitlist và xuất lịch RFC 5545 `.ics`.
- **Financial & Platform Reliability:** Kế hoạch trả góp exact-sum (`InvoiceInstallment`), `OverdueInvoiceReminderWorker` (nhắc hạn quá hạn idempotent), `OutboxEmailWorker` (Transactional Outbox), quy trình duyệt hoàn tiền hai bước vẫn bảo toàn `LedgerEntries` append-only, và công cụ Admin khôi phục bản ghi soft-delete.


---

## 6. Kiến trúc Multi-Tenant & Luồng Xác định Tenant (GĐ 17a–17d)

```mermaid
flowchart TD
    Req["HTTP Request"] --> Auth["JwtBearer Authentication"]
    Auth --> TRM["TenantResolutionMiddleware"]
    TRM -->|"Authenticated (Tenant User)"| JWT["Lấy tenant_id từ JWT Claim<br/>Chặn 403 nếu X-Tenant-Slug lệch"]
    TRM -->|"Authenticated (SuperAdmin)"| SA["Platform Scope (TenantId = null)<br/>Chỉ bypass qua BeginBypassScope()"]
    TRM -->|"Anonymous (Login/Register/Webhook)"| Anon["Resolve slug: Route -> X-Tenant-Slug -> Subdomain -> default"]
    JWT --> TC["Scoped ITenantContext"]
    SA --> TC
    Anon --> TC
    TC --> EF["AppDbContext Global Query Filter<br/>!IsDeleted AND (Bypass OR TenantId == CurrentTenantId)"]
    TC --> Int["TenantSaveChangesInterceptor<br/>Auto-stamp TenantId & Block Cross-Tenant Writes"]
    EF --> PG[("PostgreSQL 16<br/>Composite Indexes: (TenantId, ...)")]
    Int --> PG
```

## 7. Máy trạng thái Tài khoản & Tự đăng ký (`AccountStatus`)

```mermaid
stateDiagram-v2
    [*] --> PendingEmailVerification: Tự đăng ký (/t/{slug}/register)
    [*] --> Active: Admin tạo / Chấp nhận thư mời
    PendingEmailVerification --> PendingApproval: Xác thực email (RequireApproval = true)
    PendingEmailVerification --> Active: Xác thực email (RequireApproval = false)
    PendingEmailVerification --> [*]: ExpiredRegistrationCleanupWorker (>48h)
    PendingApproval --> Active: Admin trung tâm duyệt (xmin concurrency)
    PendingApproval --> Rejected: Admin từ chối (bắt buộc lý do)
    Active --> Suspended: Admin khóa / thu hồi toàn bộ RefreshToken
    Suspended --> Active: Admin mở khóa
```


## 8. Máy trạng thái Đăng ký Trung tâm (`TenantSignupRequest` - Mục 2b)

```mermaid
stateDiagram-v2
    [*] --> PendingEmailVerification: Trung tâm nộp form công khai (/signup)
    PendingEmailVerification --> Expired: Quá hạn xác thực (24h token / PendingExpiryDays)
    PendingEmailVerification --> PendingApproval: Xác thực email (AutoApprove = false)
    PendingEmailVerification --> Approved: Xác thực email (AutoApprove = true -> gói Trial)
    PendingApproval --> Approved: SuperAdmin duyệt (1 transaction: Tenant + Admin Invite + Seed mẫu)
    PendingApproval --> Rejected: SuperAdmin từ chối (bắt buộc lý do, cho phép đăng ký lại)
```


## Phase 18: SaaS Commercialization, Platform Billing & Real AI Wrapper
- **Entitlements & Narrow-Zone Locking**: `IEntitlementService` resolves active plan quotas and feature flags from global `Plans` + `Tenants`. `TenantLockEnforcementMiddleware` blocks `Suspended` tenants (`TENANT_SUSPENDED`) and confines `Locked` tenants to Center Admins inside an explicit narrow zone (`/auth`, `/tenants/entitlements`, `/tenants/settings`, `/plans`, `/platform-billing`, and CSV/iCal exports).
- **Platform SaaS Billing (`PlatformSubscriptionInvoices`)**: Separate from tenant tuition (`VEX...`), platform subscription invoices use `SUB...` transfer codes, generate VietQR payloads strictly from `PlatformBillingOptions`, reconcile idempotently via `POST /api/v1/webhooks/sepay/platform` (constant-time `Apikey` verification + unique partial index on `IdempotencyKey`), and automatically unlock/extend tenant plans.
- **Multi-Provider Real AI Wrapper (`ConfigurableAiProvider`)**: Reads `AiOptions` via `IOptionsMonitor<AiOptions>` supporting both `OpenAiCompatible` (`/chat/completions`) and `Gemini` (`:generateContent` with `x-goog-api-key` header). Every AI endpoint enforces Max-plan feature entitlements and monthly quotas tracked in tenant-scoped `TenantAiUsages`.
