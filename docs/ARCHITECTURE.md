# Kiến trúc hệ thống - VinaExam

> **English Summary:** High-level system architecture for **VinaExam** (.NET 8 Clean Architecture + PostgreSQL 16 / Npgsql 8 + React 18 / Vite / TypeScript / Tailwind). Covers Clean Architecture dependency rules enforced by NetArchTest, shared-DB multi-tenant isolation (`TenantId` + combined global query filters + interceptors across 60 `DbSet<T>` entities), optimistic concurrency via PostgreSQL `xmin`, append-only tuition & SaaS subscription ledgers with idempotent SePay webhooks, 6 hosted `BackgroundService` workers protected by PostgreSQL advisory locks (`IDistributedLockService`), SaaS entitlements & narrow-zone locking (with tenant ZIP export), real multi-provider AI wrapper, 11 rate-limiting policies across 227 endpoints (29 controllers), bounded multi-tenant `IMemoryCache` + `ETag/304`, 39 composite/partial performance indexes, QuestPDF scorecards, RFC 6238 2FA TOTP, and lightweight operational observability.

---

## 1. Kiến trúc Clean Architecture & Luật phụ thuộc

Phụ thuộc chỉ đi theo một chiều **từ ngoài vào trong** và được kiểm tra tự động trong CI bởi [`VinaExam.ArchitectureTests`](../tests/VinaExam.ArchitectureTests/LayerDependencyTests.cs) (`NetArchTest` + EF Core model reflection).

```mermaid
flowchart LR
    Web["React 18 SPA + Nginx / Vercel<br/>(web/, CSP + i18n VI/EN + IndexedDB Offline Queue)"] -->|"HTTP/JSON + JWT + X-Request-Id"| Api["VinaExam.Api<br/>29 Controllers (227 EP), ForwardedHeaders,<br/>11 Rate-Limit Policies, ETag/304, Compression"]
    Api --> App["VinaExam.Application<br/>MediatR CQRS, FluentValidation, ICacheService,<br/>Manual LINQ Projections, Keyset Pagination"]
    Api -.->|"DI Wiring"| Infra["VinaExam.Infrastructure<br/>EF Core 8 + PostgreSQL 16 (Npgsql MaxPool=25),<br/>4 Interceptors, IMemoryCache, 6 Workers + Advisory Locks,<br/>DataProtection Key Ring, QuestPDF, Storage/SePay/AI/MailKit"]
    Infra --> App
    App --> Domain["VinaExam.Domain<br/>60 Entities, ErrorCodes, TotpAuthenticator,<br/>ExamPaperGenerator, ExamGrader,<br/>ScheduleConflictDetector"]
    Infra --> Pg[("PostgreSQL 16<br/>(Supabase / Docker)")]
    Infra --> Ext["External Adapters<br/>(Local/Cloudinary, VietQR/SePay,<br/>Mailpit/SMTP, OpenRouter/Groq/Gemini)"]
```

### Google login theo tenant

```mermaid
sequenceDiagram
    actor User
    participant Web as React Login/Profile
    participant API as AuthController
    participant Google as Google Identity Services
    participant Verify as Google.Apis.Auth verifier
    participant DB as PostgreSQL
    User->>Web: Chọn tenant và bắt đầu Google
    Web->>API: POST /auth/google/nonce
    API->>DB: Lưu hash nonce (tenant, hết hạn 5 phút)
    API-->>Web: nonce
    Web->>Google: GIS sign-in(client_id, nonce)
    Google-->>Web: ID token
    Web->>API: POST /auth/google(ID token, tenantSlug, role/terms)
    API->>Verify: Verify signature, issuer, audience, expiry
    Verify-->>API: sub, verified email, name, nonce
    API->>DB: Consume nonce một lần; lookup user/link trong tenant
    API->>DB: Check role/status, audit, refresh-token family
    API-->>Web: AuthResponse
```

---

## 2. Sơ đồ thực thể lõi (Core ERD — 48 `DbSet<T>` trong `AppDbContext`)

Hệ thống hiện gồm **48 bảng**: **37 `ITenantEntity`** (cô lập cứng theo `TenantId`), **5 `IOptionalTenantEntity`** (`Users`, `RefreshTokens`, `PasswordResetTokens`, `AuditLogs`, `OutboxMessages`), và **6 bảng nền tảng toàn cục** (`Tenants`, `Plans`, `PlatformSubscriptionInvoices`, `TenantSignupRequests`, `TenantSignupStatusHistories`, `DataProtectionKeys`).

```mermaid
erDiagram
    Tenants ||--o{ Users : "contains"
    Plans ||--o{ Tenants : "governs quotas"
    Tenants ||--o{ PlatformSubscriptionInvoices : "SaaS SUB..."
    Tenants ||--o{ TenantAiUsages : "AI quota"
    Users ||--o{ RefreshTokens : "rotating sessions"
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
    Exams ||--o{ ExamAccommodations : "extra time/attempts"
    Exams ||--o{ ExamAttempts : "attempted in"
    ExamAttempts ||--o{ AttemptQuestions : "snapshots"
    ExamAttempts ||--o{ AttemptAnswers : "autosaves"
    ExamAttempts ||--o{ SuspiciousActivityLogs : "logs"
    ExamAttempts ||--o{ GradeAppeals : "appeals"

    Courses ||--o{ ClassGroups : "instantiated as"
    ClassGroups ||--o{ ClassSessions : "scheduled"
    Classrooms ||--o{ ClassSessions : "hosts"
    ClassGroups ||--o{ Enrollments : "has students"
    ClassSessions ||--o{ AttendanceRecords : "tracks"
    ClassGroups ||--o{ ProgressGrades : "grades"
    ClassGroups ||--o{ Assignments : "assigns"
    Assignments ||--o{ AssignmentSubmissions : "submitted"

    Invoices ||--o{ LedgerEntries : "append-only"
    Invoices ||--o{ InvoiceInstallments : "installments"
    Invoices ||--o{ RefundApprovalRequests : "2-step refunds"

    ExamAttempts {
        guid Id PK
        guid TenantId FK
        guid ExamId FK
        guid StudentId FK
        int Seed
        timestamptz StartedAt
        timestamptz ExpiresAt
        string Status
        guid ActiveSlot "Unique with (TenantId, ExamId, StudentId)"
        numeric Score
        xid xmin "PostgreSQL Optimistic Concurrency"
    }

    Invoices {
        guid Id PK
        guid TenantId FK
        string InvoiceCode "Unique per TenantId"
        guid StudentId FK
        numeric OriginalAmount
        numeric DiscountAmount
        numeric PaidAmount
        numeric RefundedAmount
        string Status
        xid xmin "PostgreSQL Optimistic Concurrency"
    }

    LedgerEntries {
        guid Id PK
        guid TenantId FK
        guid InvoiceId FK
        string Type "Charge/Discount/Payment/Refund"
        numeric Amount
        numeric SignedAmount
        string IdempotencyKey "Unique per TenantId"
    }
```

---

## 3. Luồng Nộp bài đồng thời (Idempotency + PostgreSQL `xmin` + Auto-submit)

Hàng trăm học sinh nộp bài cùng lúc, hoặc học sinh bấm nộp trùng thời điểm `AutoSubmitExpiredAttemptsWorker` quét hết giờ:

```mermaid
sequenceDiagram
    participant S1 as Student Request #1
    participant S2 as Student Request #2 / Worker
    participant API as SubmitAttemptHandler
    participant DB as PostgreSQL 16 (ExamAttempts)

    par Concurrent Submit
        S1->>API: POST /api/v1/attempts/{id}/submit
        S2->>API: POST /api/v1/attempts/{id}/submit
    end

    API->>DB: Load ExamAttempt (Status=InProgress, xmin=101)
    API->>DB: Load ExamAttempt (Status=InProgress, xmin=101)

    Note over API: Pure Domain Service ExamGrader<br/>computes score across 7 question types

    API->>DB: UPDATE ExamAttempts SET Status=Submitted, ActiveSlot=Id<br/>WHERE Id=@id AND xmin=101
    DB-->>API: 1 row affected (Request #1 WINS)
    API-->>S1: 200 OK (AttemptResultDto respecting ResultPolicy)

    API->>DB: UPDATE ExamAttempts SET Status=Submitted, ActiveSlot=Id<br/>WHERE Id=@id AND xmin=101
    DB-->>API: 0 rows affected -> DbUpdateConcurrencyException
    Note over API: ClearChangeTracker() & reload persisted result
    API->>DB: SELECT graded AttemptResultDto
    DB-->>API: Persisted result (no double-grading)
    API-->>S2: 200 OK (Same AttemptResultDto - Idempotent)
```

---

## 4. Luồng Thanh toán VietQR & Webhook SePay (Tenant Học phí + Platform SaaS)

```mermaid
sequenceDiagram
    participant User as Học viên / Admin trung tâm
    participant API as VinaExam API
    participant Bank as Ngân hàng / SePay
    participant DB as PostgreSQL 16
    participant Outbox as OutboxEmailWorker

    User->>API: GET /api/v1/invoices/{id} (hoặc POST /platform-billing/checkout)
    API-->>User: Invoice + VietQR (VEX... cho học phí | SUB... cho gói SaaS)
    User->>Bank: Quét QR & chuyển khoản

    Bank->>API: POST /api/v1/webhooks/sepay/{tenantSlug} (hoặc /sepay/platform)<br/>Header: Authorization: Apikey <secret>
    Note over API: Rate limit (webhook) + Constant-time FixedTimeEquals<br/>Giải mã SePayApiKeyEncrypted qua DataProtection DB key ring
    API->>DB: Check IdempotencyKey (Tenant: SEPAY-<Ref> | Platform: PLAT-SEPAY-<Ref>)
    alt Lần đầu nhận giao dịch
        API->>DB: INSERT LedgerEntry / UPDATE Invoice + Unlock Tenant (nếu SUB)
        DB-->>API: OK
        API->>Outbox: Enqueue receipt email (Platform) / send receipt
        API-->>Bank: 200 OK (Processed=true)
    else Webhook gửi trùng
        DB-->>API: Already exists / Unique violation
        API-->>Bank: 200 OK (AlreadyProcessed=true, Idempotent)
    end
```

---

## 5. Bảo mật thực dụng (OWASP Top 10 Checklist)

| Hạng mục | Biện pháp đã triển khai trong VinaExam |
| --- | --- |
| **Broken Access Control (A01)** | 5 Role policies (`SuperAdminOnly`, `AdminOnly`, `TeacherOrAdmin`, `StudentOnly`, `ParentOnly`) + `ResourceOwnerAuthorizationHandler` + kiểm soát `ResultPolicy`/`ShowCorrectAnswers` trên kết quả thi + cô lập multi-tenant bắt buộc bởi `TenancyArchitectureTests` và `TenantSaveChangesInterceptor`. |
| **Cryptographic Failures (A02)** | Mật khẩu băm bằng PBKDF2-HMAC-SHA512 (`PasswordHasher<User>`), Refresh/Reset/Verify token chỉ lưu **SHA-256 hash**, so sánh API key & Diagnostics key bằng `CryptographicOperations.FixedTimeEquals`, bí mật SePay từng trung tâm mã hóa bằng ASP.NET Core Data Protection với key ring lưu trên PostgreSQL (`DataProtectionKeys`). |
| **Injection (A03)** | Toàn bộ truy vấn dùng EF Core LINQ parameterized queries (0 raw SQL nối chuỗi); Correlation ID `X-Request-Id` validate nghiêm ngặt `[A-Za-z0-9._-]` ≤ 64 ký tự chống log/header injection. |
| **Auth & Abuse Protection (A07)** | JWT ngắn hạn + Refresh Token Rotation + **Family Reuse Detection** + Account Lockout (5 lần sai) + **`UseForwardedHeaders`** (chỉ tin proxy cấu hình) + **11 policy Rate Limiting** bảo vệ 156/156 endpoint (kèm `RateLimitingArchitectureTests` fail CI nếu quên). |
| **Security Misconfiguration (A05)** | Security headers trên API lẫn SPA (`vercel.json` / `nginx.conf` có CSP, HSTS, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `Permissions-Policy`), `ProblemDetails` chuẩn hóa mã lỗi [`docs/ERROR-CODES.md`](ERROR-CODES.md) không lộ stack trace, Docker API chạy non-root (`UID 1654`) trên ảnh chiseled không shell, Swagger tắt ở Production, `/health/ready` ẩn chi tiết nội bộ nếu thiếu `X-Diagnostics-Key`. |
| **Logging & Monitoring (A09)** | Correlation ID `X-Request-Id` đồng bộ qua Response Header + Serilog `LogContext` + `ProblemDetails.traceId` + `AuditLogs`; cảnh báo request chậm (`>= 500ms`) và SQL chậm (`>= 200ms`, không log tham số); `WorkerHeartbeatHealthCheck` theo dõi 5 background worker; `System.Diagnostics.Metrics` + endpoint bảo vệ `GET /api/v1/system/metrics`; `[AuditMasked]` che trường nhạy cảm. |

---

## 6. Mở rộng Nghiệp vụ (GĐ 9–16)

- **Frontend Production (`web/`):** Design System CSS variables (Light/Dark) + Radix UI primitives + `react-i18next` (`/:lang/...` và `/t/:tenantSlug/:lang/...`) + `React.lazy` code-splitting + `ErrorBoundary` + hiển thị `X-Request-Id` và xử lý 429/409/412 thân thiện + Focus Mode cho phòng thi.
- **Strategy Grading & Psychometrics:** 7 loại câu hỏi (`IQuestionGradingStrategy`), chấm tay tự luận + phúc khảo có `AuditLog`, điểm nghi ngờ có trọng số (`SuspicionScore`), và `ItemAnalysisCalculator` (độ khó $p$, độ phân biệt $D$ theo nhóm 27%).
- **LMS Learning & Gradebook:** Thông báo lớp, Tài liệu theo chương, Bài tập + nộp/chấm, Sổ điểm tổng hợp theo trọng số (`GradebookCalculator`), Waitlist và xuất lịch RFC 5545 `.ics`.
- **Financial & Background Workers (5 workers):** `AutoSubmitExpiredAttemptsWorker`, `OutboxEmailWorker` (có token bucket chiều đi bảo vệ quota SMTP), `OverdueInvoiceReminderWorker`, `ExpiredRegistrationCleanupWorker`, `TenantSignupLifecycleWorker`.

---

## 7. Kiến trúc Multi-Tenant & Luồng Xác định Tenant (GĐ 17a–17d)

```mermaid
flowchart TD
    Req["HTTP Request"] --> FH["UseForwardedHeaders + CorrelationId"]
    FH --> Auth["JwtBearer Authentication"]
    Auth --> TRM["TenantResolutionMiddleware"]
    TRM -->|"Authenticated (Tenant User)"| JWT["Lấy tenant_id từ JWT Claim<br/>Chặn 403 TENANT_CONTEXT_MISMATCH nếu X-Tenant-Slug lệch"]
    TRM -->|"Authenticated (SuperAdmin)"| SA["Platform Scope (TenantId = null)<br/>Chỉ bypass qua BeginBypassScope()"]
    TRM -->|"Anonymous (Login/Register/Webhook)"| Anon["Resolve slug: Route -> X-Tenant-Slug -> Subdomain -> default"]
    JWT --> RL["UseRateLimiter (11 policies: userId/tenantId/IP/slug)"]
    SA --> RL
    Anon --> RL
    RL --> Lock["TenantLockEnforcementMiddleware<br/>(Suspended -> 403; Locked -> Admin Narrow Zone)"]
    Lock --> EF["AppDbContext Global Query Filter<br/>!IsDeleted AND (Bypass OR TenantId == CurrentTenantId)"]
    Lock --> Int["TenantSaveChangesInterceptor<br/>Auto-stamp TenantId & Block Cross-Tenant Writes/Reassign"]
    EF --> PG[("PostgreSQL 16<br/>Composite Indexes: (TenantId, ...)")]
    Int --> PG
```

---

## 8. Máy trạng thái Tài khoản (`AccountStatus`) & Đăng ký Trung tâm (`TenantSignupRequest`)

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

```mermaid
stateDiagram-v2
    [*] --> PendingEmailVerification: Trung tâm nộp form công khai (/signup)
    PendingEmailVerification --> Expired: Quá hạn xác thực (PendingExpiryDays)
    PendingEmailVerification --> PendingApproval: Xác thực email (AutoApprove = false)
    PendingEmailVerification --> Approved: Xác thực email (AutoApprove = true -> gói Trial)
    PendingApproval --> Approved: SuperAdmin duyệt (1 transaction: Tenant + Admin Invite + Seed mẫu)
    PendingApproval --> Rejected: SuperAdmin từ chối (bắt buộc lý do, cho phép đăng ký lại)
```

---

## 9. SaaS Thương mại hóa, Platform Billing, AI Wrapper & Nền tảng Vận hành (GĐ 18–19)

- **Entitlements & Narrow-Zone Locking:** `IEntitlementService` giải mã hạn mức và cờ tính năng từ bảng `Plans` + `Tenants`. `TenantLockEnforcementMiddleware` chặn tenant `Suspended` (`TENANT_SUSPENDED`) và giới hạn tenant `Locked` chỉ cho phép Admin trung tâm truy cập narrow zone (`/api/v1/auth/`, `/api/v1/tenants/entitlements`, `/api/v1/tenants/public/`, `/api/v1/tenants/settings`, `/api/v1/plans`, `/api/v1/platform-billing`, cùng `GET` export `/report/csv`, `/gradebook/csv`, `/ical`).
- **Platform SaaS Billing (`PlatformSubscriptionInvoices`):** Tách biệt khỏi học phí (`VEX...`), dùng mã `SUB...`, sinh VietQR từ `PlatformBillingOptions`, đối soát idempotent tại `POST /api/v1/webhooks/sepay/platform`, tự động mở khóa và gia hạn gói.
- **Multi-Provider Real AI Wrapper (`ConfigurableAiProvider`):** Đọc `AiOptions` động qua `IOptionsMonitor<AiOptions>`, hỗ trợ `OpenAiCompatible` (`/chat/completions`) và `Gemini` (`:generateContent` với header `x-goog-api-key`), giới hạn gói Max + 500 lượt/tháng theo `TenantAiUsages` + rate limit policy `ai`.
- **Nền tảng Vận hành GĐ 19:** `UseForwardedHeaders`, 11 rate-limit policies ([`RATE-LIMITING.md`](RATE-LIMITING.md)), Correlation ID `X-Request-Id`, `SlowQueryLoggingInterceptor`, `WorkerHeartbeatHealthCheck`, `VinaExamMetrics` (`GET /api/v1/system/metrics`), Response Compression (Brotli/Gzip), bảng mã lỗi chuẩn ([`ERROR-CODES.md`](ERROR-CODES.md)), và Data Protection key ring lưu trên PostgreSQL.
- **Hiệu năng & Caching GĐ 20:** `MemoryCacheService` có `SizeLimit` + single-flight lock chống stampede + `CacheInvalidationSaveChangesInterceptor` (xóa cache sau commit), `[ConditionalETag]` (`304 Not Modified`), loại bỏ 5 truy vấn Cartesian explosion, `ExecuteUpdateAsync`, keyset pagination (`AuditLogs`, `Notifications`, `Invoices`, `GET /api/v1/invoices/ledger`), **39 composite/partial indexes**, giới hạn `Npgsql MaxPoolSize = 25`, và `SqlCommandCounterInterceptor` kiểm soát N+1 (xem [`PERFORMANCE.md`](PERFORMANCE.md) & [`LOAD_TESTING.md`](LOAD_TESTING.md)).
