# Chiến Lược Rate Limiting & Reverse Proxy Real IP (`UseForwardedHeaders`)

> **English Summary:** Complete specification of VinaExam's 11 ASP.NET Core rate-limiting policies (Fixed Window, Sliding Window, Token Bucket, and Concurrency Limiter) protecting **100% of API endpoints (227 endpoints across all 29 controllers as of Phase 25)**, backed by trusted-proxy `UseForwardedHeaders` resolution, an RFC 7807 `429 Too Many Requests` + `Retry-After` contract, structured logging + `System.Diagnostics.Metrics` counters, an outbound SMTP token bucket in `OutboxEmailWorker`, and an automated CI reflection guardrail (`RateLimitingArchitectureTests`).

---

## 1. Kiến trúc Middleware & Xử lý IP thật sau Reverse Proxy

### 1.1 Thứ tự Middleware trong `src/VinaExam.Api/DependencyInjection.cs`
```text
UseForwardedHeaders()          <-- 1. Giải mã X-Forwarded-For / X-Forwarded-Proto từ proxy tin cậy
  → UseSecurityHeaders()
  → UseExceptionHandler()
  → UseStatusCodePages()
  → UseSerilogRequestLogging()
  → UseCors("Frontend")        <-- Expose header "Retry-After", "X-Request-Id", "ETag" cho SPA
  → UseAuthentication()        <-- 2. Xác thực JWT -> có claim sub (userId) & tenant_id
  → TenantResolutionMiddleware <-- 3. Resolve ITenantContext (JWT hoặc slug/subdomain ẩn danh)
  → UseRateLimiter()           <-- 4. Chạy SAU auth & tenant -> partition theo userId/tenantId/IP/slug
  → TenantLockEnforcementMiddleware <-- Request spam đã bị chặn trong RAM trước khi chạm DB!
  → UseAuthorization()
  → MapControllers()
```

**Vì sao phải đảo `UseRateLimiter()` xuống sau `UseAuthentication()` & `TenantResolutionMiddleware`?**
- Trước GĐ 19, `UseRateLimiter()` chạy trước xác thực nên chỉ đọc được IP (`Connection.RemoteIpAddress`).
- Sau khi đảo thứ tự: endpoint ẩn danh vẫn partition theo `IP` hoặc `slug:IP`, trong khi mọi endpoint đã đăng nhập partition theo `userId` hoặc `tenantId` → hai học sinh ngồi cùng mạng Wi-Fi phòng máy không bao giờ ảnh hưởng lẫn nhau, và một trung tâm bị spam AI/export không ảnh hưởng trung tâm khác.
- Đặt `UseRateLimiter()` **sau** `UseCors()` để trình duyệt SPA (Vercel) đọc được phản hồi `429` + header `Retry-After` thay vì bị lỗi CORS.

### 1.2 Cấu hình `UseForwardedHeaders` an toàn (`ForwardedHeadersSettings`)
- Mặc định ASP.NET Core chỉ tin proxy tại loopback (`127.0.0.1`, `::1`). Mọi header `X-Forwarded-For` gửi từ peer không nằm trong `KnownProxies` / `KnownNetworks` đều bị **bỏ qua hoàn toàn** (chống kẻ tấn công giả mạo IP để vượt rate limit).
- **Docker / VPS sau Nginx nội bộ:** cấu hình `ForwardedHeaders__KnownNetworks__0=172.16.0.0/12` hoặc IP chính xác của Nginx trong `ForwardedHeaders__KnownProxies__0`.
- **Render (managed PaaS proxy không có CIDR tĩnh):** bật `ForwardedHeaders__TrustAllProxies=true` kết hợp `ForwardedHeaders__ForwardLimit=1` (chỉ dùng khi container **không thể** truy cập trực tiếp từ internet bỏ qua proxy của Render).
- Tất cả IP/CIDR được validate ngay lúc khởi động (`ValidateDataAnnotations().ValidateOnStart()`).

---

## 2. Bảng 11 Policy Rate Limiting & Lý Do Chọn Thuật Toán / Ngưỡng

Toàn bộ cấu hình nằm trong section `RateLimiting` ([RateLimitSettings.cs](../src/VinaExam.Api/Common/RateLimitSettings.cs)), validate khi khởi động và có thể tắt toàn bộ khi chạy benchmark k6 bằng **`RateLimiting__Enabled=false`**.

| # | Policy | Thuật toán | Partition Key | Mặc định Production | Mặc định Development | Lý do chọn thuật toán & ngưỡng (quy mô 50–100 người dùng thật) |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | `auth` | **Fixed Window** | `ip` | 15 req / 60s | 60 req / 60s | Chặn brute-force đăng nhập / refresh / reset mật khẩu; 15 req/phút đủ cho vài người gõ sai hoặc cùng mạng NAT trường học mà không chặn nhầm. |
| 2 | `registration` | **Fixed Window** | `tenantSlug:ip` | 10 req / 60s | 50 req / 60s | Cô lập spam tự đăng ký / tạo trung tâm / chấp nhận lời mời theo từng trung tâm + IP. |
| 3 | `public-form` | **Sliding Window** (4 đoạn) | `ip:tenantSlug` | 20 req / 60s | 100 req / 60s | Làm mượt burst ở ranh giới cửa sổ cho xác thực email, gửi lại email, tra thương hiệu/gói công khai và form tư vấn `/t/{slug}/consult`. |
| 4 | `api-default` | **Token Bucket** | `userId` (fallback `ip`) | Bucket 120, nạp 60 / 30s | Bucket 300, nạp 150 / 30s | Mặc định cho mọi API nghiệp vụ: cho phép burst ngắn khi tải trang (5–10 query song song) nhưng ghìm mức bền vững ở 120 req/phút/người. |
| 5 | `exam-autosave` | **Token Bucket** (rộng) | `attemptId:userId` | Bucket 30, nạp 10 / 30s | Bucket 60, nạp 20 / 30s | Phòng thi autosave mỗi 15s (2 req/30s) + lưu tay + log chống gian lận + đồng bộ sau khi có mạng lại → 30 token burst + 20 req/phút đảm bảo **không bao giờ chặn nhầm thí sinh thật**. |
| 6 | `exam-start-submit` | **Fixed Window** | `userId` (fallback `ip`) | 10 req / 60s | 30 req / 60s | Chống spam nút Bắt đầu / Nộp bài nhưng vẫn đủ rộng cho double-click idempotent hoặc mạng chập chờn retry. |
| 7 | `heavy-export` | **Concurrency Limiter** | `tenantId` (fallback `ip`) | 3 đồng thời / tenant (`QueueLimit=0`) | 5 đồng thời / tenant | Bảo vệ CPU, RAM (512MB) và connection pool Supabase khi xuất CSV/iCal, tính báo cáo tài chính, hoặc import hàng loạt Excel/CSV. |
| 8 | `ai` | **Sliding Window** (4 đoạn) | `tenantId` (fallback `userId`) | 20 req / 60s / tenant | 40 req / 60s / tenant | Bổ sung lớp bảo vệ chống burst chi phí LLM & lỗi 429 từ nhà cung cấp ngoài, song song với hạn mức tháng của gói Max. |
| 9 | `upload` | **Fixed Window** | `userId` (fallback `ip`) | 15 req / 60s | 40 req / 60s | Ngăn spam upload ảnh câu hỏi/avatar tiêu tốn băng thông & dung lượng Cloudinary. |
| 10 | `webhook` | **Fixed Window** (rộng) | `source(slug/platform):ip` | 120 req / 60s | 240 req / 60s | Đủ rộng để đợt đóng học phí cao điểm từ SePay không bao giờ bị từ chối nhầm (2 giao dịch/giây liên tục cho mỗi trung tâm), vẫn chặn được flood. |
| 11 | `live-monitor` | **Token Bucket** | `userId` (fallback `ip`) | Bucket 20, nạp 12 / 60s | Bucket 60, nạp 30 / 60s | Khớp chu kỳ polling 5–10 giây (6–12 req/phút) + làm mới thủ công cho màn hình Giám sát thi trực tiếp (GĐ 22). |
| 12 | `public-chat` | **Sliding Window** (4 đoạn) + trần ngày theo IP | `ip` | 8 req / 60s & 60 req / ngày / IP | 8 req / 60s & 60 req / ngày / IP | Bảo vệ endpoint chatbot công khai `POST /api/v1/public/assistant/chat` khỏi spam & lạm dụng khóa AI; kết hợp trần toàn cục `PublicChat__DailyRequestLimit`. |

---

## 3. Ánh Xạ Đầy Đủ Toàn Bộ 156 Endpoint ↔ Policy (25 Controllers)

Mọi endpoint mới thêm trong tương lai **bắt buộc** có `[EnableRateLimiting]` (ở cấp action hoặc controller) hoặc `[DisableRateLimiting]` tường minh - nếu quên, test kiến trúc [`RateLimitingArchitectureTests`](../tests/VinaExam.ArchitectureTests/RateLimitingArchitectureTests.cs) sẽ **làm đỏ CI ngay lập tức**.

| Controller (Route prefix) | Số EP | Policy cấp Class | Action ghi đè Policy chuyên biệt |
| --- | :---: | --- | --- |
| `AdminController` (`/api/v1/admin`) | 2 | `api-default` | - |
| `AiAssistantController` (`/api/v1/ai`) | 4 | `api-default` | `POST generate-questions`, `POST assist-grading`, `POST study-plan` → **`ai`** (`GET quota` giữ `api-default`) |
| `AttemptsController` (`/api/v1`) | 6 | `api-default` | `POST exams/{examId}/attempts/start`, `POST attempts/{attemptId}/submit` → **`exam-start-submit`**; `PUT attempts/{attemptId}/answers`, `POST attempts/{attemptId}/suspicious-events` → **`exam-autosave`** (`GET attempts/{id}`, `GET attempts/{id}/result` giữ `api-default`) |
| `AuditLogsController` (`/api/v1/audit-logs`) | 1 | `api-default` | - |
| `AuthController` (`/api/v1/auth`) | 9 | `api-default` | `POST login`, `POST refresh`, `POST logout`, `POST forgot-password`, `POST reset-password` → **`auth`**; `POST me/avatar` → **`upload`** (`POST change-password`, `GET me`, `PUT me` giữ `api-default`) |
| `ClassesController` (`/api/v1`) | 8 | `api-default` | - |
| `CoursesController` (`/api/v1`) | 4 | `api-default` | - |
| `ExamsController` (`/api/v1/exams`) | 12 | `api-default` | `GET {id}/report/csv` → **`heavy-export`** (11 endpoint còn lại giữ `api-default`) |
| `GradingController` (`/api/v1`) | 7 | `api-default` | - |
| `InvoicesController` (`/api/v1/invoices`) | 13 | `api-default` | `GET financial-summary` → **`heavy-export`** (12 endpoint còn lại kể cả `GET ledger` giữ `api-default`) |
| `LmsLearningController` (`/api/v1`) | 14 | `api-default` | `GET classes/{classId}/gradebook/csv`, `GET sessions/ical` → **`heavy-export`** (12 endpoint còn lại giữ `api-default`) |
| `NotificationsController` (`/api/v1/notifications`) | 5 | `api-default` | - |
| `OnboardingController` (`/api/v1/onboarding`) | 10 | `api-default` | `POST invitations/accept` → **`registration`** (9 endpoint còn lại giữ `api-default`) |
| `ParentPortalController` (`/api/v1/parents`) | 2 | `api-default` | - |
| `PlansController` (`/api/v1/plans`) | 1 | **`public-form`** | `GET /api/v1/plans` → **`public-form`** |
| `PlatformBillingController` (`/api/v1/platform-billing`) | 5 | `api-default` | - |
| `PlatformTenantsController` (`/api/v1/platform`) | 15 | `api-default` | - |
| `QuestionsController` (`/api/v1/questions`) | 7 | `api-default` | `POST {id}/image` → **`upload`**; `POST import` → **`heavy-export`** (5 endpoint CRUD giữ `api-default`) |
| `RegistrationController` (`/api/v1/registration`) | 9 | `api-default` | `POST register` → **`registration`**; `POST verify-email` → **`public-form`** (7 endpoint Admin giữ `api-default`) |
| `SubjectsController` (`/api/v1/subjects`) | 3 | `api-default` | - |
| `SystemController` (`/api/v1/system`) | 2 | `api-default` | `GET info`, `GET metrics` → `api-default` |
| `TenantsController` (`/api/v1/tenants`) | 5 | `api-default` | `GET public/{slug}` → **`public-form`** (4 endpoint nội bộ giữ `api-default`) |
| `TenantSignupController` (`/api/v1/signup`) | 3 | *(per-action)* | `POST /` → **`registration`**; `POST verify-email`, `POST resend-verification` → **`public-form`** |
| `UsersController` (`/api/v1/users`) | 6 | `api-default` | `POST import` → **`heavy-export`** (5 endpoint còn lại giữ `api-default`) |
| `WebhooksController` (`/api/v1/webhooks`) | 3 | **`webhook`** | `POST sepay`, `POST sepay/platform`, `POST sepay/{tenantSlug}` → **`webhook`** |
| **Tổng cộng (GĐ 19 baseline)** | **156** | | **Đến GĐ 25: 227 / 227 endpoint trên 29 controller** *(bổ sung `PassagesController`, `VerifyController`, `PayrollController`, `PrivacyController`, và các endpoint GĐ 21–25: `live-monitor`, `heavy-export` cho PDF/ZIP/GDPR, `auth` cho 2FA & anonymize - 100% kiểm tra tự động bởi `RateLimitingArchitectureTests`)* |

> **Phân bổ tổng theo policy hiện tại:** `api-default`: **125**, `heavy-export`: **6**, `auth`: **5**, `public-form`: **5**, `registration`: **3**, `ai`: **3**, `webhook`: **3**, `exam-start-submit`: **2**, `exam-autosave`: **2**, `upload`: **2**, `live-monitor`: **đã đăng ký & test, sẵn sàng gắn vào GĐ 22** *(tổng = **156** action trên 25 controllers)*.

---

## 4. Hợp Đồng Phản Hồi HTTP `429`, Logging & Metrics

**Google login endpoints:** `POST /api/v1/auth/google/nonce` và `POST /api/v1/auth/google` dùng policy `auth` (cùng giới hạn với login mật khẩu); `GET /api/v1/auth/google/link`, `POST /api/v1/auth/google/link`, `DELETE /api/v1/auth/google` dùng `api-default`. Bộ reflection test tiếp tục yêu cầu policy trên từng action.

Khi vượt giới hạn, API luôn trả về:
- **HTTP Status:** `429 Too Many Requests`
- **HTTP Header:** `Retry-After: <số giây nguyên >= 1>` (riêng `ConcurrencyLimiter` không tự sinh `MetadataName.RetryAfter` sẽ trả `HeavyExportRetryAfterSeconds`, mặc định `5` giây).
- **Body (`application/problem+json`):**
```json
{
  "type": "https://tools.ietf.org/html/rfc6585#section-4",
  "title": "Too many requests.",
  "status": 429,
  "detail": "Rate limit exceeded. Please wait before trying again.",
  "instance": "/api/v1/auth/login",
  "traceId": "0HNQL21JSP6I5",
  "errorCode": "RATE_LIMIT_EXCEEDED",
  "policy": "auth",
  "retryAfterSeconds": 60
}
```
- **Structured Log (`Warning`):** ghi nhận `Policy`, `TenantId`, `UserId`, `Endpoint` (route template chuẩn hóa, không chứa GUID thô), `RemoteIp`, `RetryAfterSeconds`.
- **Metric (`System.Diagnostics.Metrics`):** counter `vinaexam.rate_limit.rejected` (meter `VinaExam`) gắn tag `policy`, `endpoint`.

---

## 5. Rate Limit Chiều Đi Cho Email (`OutboxEmailWorker`)

Để tránh chạm giới hạn tốc độ của nhà cung cấp SMTP (Resend / Brevo / Gmail) khi trung tâm gửi lời mời hoặc nhắc nợ hàng loạt, [`OutboxEmailWorker`](../src/VinaExam.Infrastructure/BackgroundServices/OutboxEmailWorker.cs) dùng **`TokenBucketRateLimiter`**:
- Cấu hình qua `EmailOptions` (`Email__EnableOutboundRateLimit=true`, `Email__MaxEmailsPerMinute=60`, `Email__OutboundBurstLimit=20`).
- Khi hết token trong chu kỳ, worker dừng gửi phần còn lại của batch, ghi warning log + tăng metric `vinaexam.email.outbound_rate_limited`, **giữ nguyên các bản ghi còn lại ở trạng thái chờ (`ProcessedAt = null`, `Attempts = 0`)** để gửi tiếp ở tick 10s sau mà không đánh lỗi giả.

---

## 6. Cách Kiểm Thử & Tắt/Nới Ngưỡng Khi Load Test

### Chạy test tự động
```powershell
# Kiểm tra kiến trúc (đảm bảo 100% endpoint có policy hợp lệ)
dotnet test tests/VinaExam.ArchitectureTests/VinaExam.ArchitectureTests.csproj

# Kiểm tra validation cấu hình ForwardedHeaders
dotnet test tests/VinaExam.UnitTests/VinaExam.UnitTests.csproj --filter ForwardedHeadersSettingsTests

# Kiểm tra tích hợp toàn bộ 11 policy, giả mạo X-Forwarded-For, cô lập user/tenant & Outbox token bucket
dotnet test tests/VinaExam.IntegrationTests/VinaExam.IntegrationTests.csproj --filter RateLimitingAndForwardedHeadersTests
```

### Tắt hoặc nới ngưỡng khi chạy benchmark k6
- **Khuyến nghị cho benchmark hiệu năng (đo độ trễ DB/API thuần):**
  ```powershell
  # Truyền vào service api trong docker-compose hoặc môi trường local
  $env:RateLimiting__Enabled = "false"
  ```
- **Hoặc nới riêng từng policy** (ví dụ vẫn giữ bảo vệ chung nhưng nới `auth` cho 200 VU từ localhost):
  ```powershell
  $env:RateLimiting__AuthPermitLimit = "1000"
  $env:RateLimiting__ApiDefaultTokenLimit = "2000"
  $env:RateLimiting__ExamStartSubmitPermitLimit = "1000"
  ```
