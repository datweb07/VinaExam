# Hướng dẫn Chuẩn bị & Triển khai Production - VinaExam

> **English Summary:** Production deployment checklist, full environment variable reference, EF Core migration bundle workflow, **PostgreSQL 16 / Supabase pooler** (Transaction port `6543` vs Direct/Session port `5432`) configuration, Render + Vercel hosting guide (including `UseForwardedHeaders`, PostgreSQL Data Protection key ring, and CSP headers), and Docker Compose production template.

---

## 1. Checklist trước khi đưa lên Production

- [ ] **Tạo secret mạnh** (tuyệt đối không dùng lại giá trị dev trong `appsettings.Development.json`):
  - `Jwt__SecretKey`: chuỗi ngẫu nhiên ≥ 32 ký tự (`openssl rand -base64 48`).
  - `Billing__SePayApiKey` và `PlatformBilling__SePayApiKey`: khớp SePay Dashboard.
  - `Observability__DiagnosticsApiKey`: chuỗi bí mật nội bộ để đọc `/health/ready` chi tiết và `GET /api/v1/system/metrics`.
  - Tài khoản PostgreSQL riêng cho ứng dụng với quyền tối thiểu (`SELECT, INSERT, UPDATE, DELETE`, không cấp quyền `SUPERUSER`/DDL ở runtime).
- [ ] **Tắt auto-migration & dev seed khi app khởi động:** `Database__ApplyMigrationsOnStartup=false`, `Database__SeedDevData=false`, `Database__EnableSensitiveDataLogging=false`.
- [ ] **Chạy EF Core Migration Bundle như một bước deploy riêng** qua kết nối **Direct / Session (cổng 5432)** (xem Mục 3 & 4). Khi khởi động với `ApplyMigrationsOnStartup=false`, `DatabaseInitializer` sẽ tự ghi cảnh báo `Warning` liệt kê các migration đang chờ nếu DB chưa được cập nhật.
- [ ] **Tham khảo sổ tay vận hành:** xem thêm [`docs/RUNBOOK-OPERATIONS.md`](RUNBOOK-OPERATIONS.md) cho quy trình Backup/Restore drill, Capacity Plan (50–100 users) và Checklist Ngày thi.
- [ ] **Bật HTTPS / TLS** ở Reverse Proxy (Render / Cloudflare / Nginx) và đặt `SSL Mode=Require` trong `ConnectionStrings__Database`.
- [ ] **Cấu hình `ForwardedHeaders__*` đúng với hạ tầng proxy:** đặt `ForwardedHeaders__KnownProxies` / `KnownNetworks` cho Nginx/VPS, hoặc `ForwardedHeaders__TrustAllProxies=true` + `ForwardLimit=1` trên Render (xem [`docs/RATE-LIMITING.md`](RATE-LIMITING.md)).
- [ ] **Tắt Swagger ở Production** (`Swagger__Enabled=false`) và giới hạn `Cors__AllowedOrigins__0` đúng domain frontend Vercel/custom domain.
- [ ] **Bật dịch vụ ngoài thật:** `Storage__Provider=Cloudinary`, `Email__Provider=Smtp` (Resend / Brevo / Gmail App Password), và `Ai__*` (nếu bật trợ lý AI cho gói Max).

---

## 2. Danh sách Biến môi trường (Environment Variables)

Xem đầy đủ mẫu tại [`.env.example`](../.env.example).

| Biến môi trường | Bắt buộc (Prod) | Giá trị mẫu / Mặc định | Mô tả |
| --- | :---: | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | ✅ | `Production` | Tắt trang lỗi chi tiết & dev fallback |
| `ConnectionStrings__Database` | ✅ | `Host=...;Port=6543;Database=postgres;Username=...;Password=...;SSL Mode=Require;No Reset On Close=true;Maximum Pool Size=20` | Chuỗi kết nối PostgreSQL 16 / Supabase (Npgsql 8) |
| `Database__ApplyMigrationsOnStartup` | | `false` | Tắt ở Production; dùng `efbundle` riêng |
| `Database__MaxRetryCount` / `CommandTimeoutSeconds` | | `5` / `30` | Retry lỗi mạng tạm thời & timeout lệnh SQL |
| `Jwt__SecretKey` | ✅ | *(≥ 32 ký tự ngẫu nhiên)* | Khóa ký HMAC-SHA256 cho JWT |
| `Jwt__Issuer` / `Jwt__Audience` | | `VinaExam.Api` / `VinaExam.Client` | Issuer & Audience claim |
| `Jwt__AccessTokenMinutes` / `RefreshTokenDays` | | `15` / `7` | Thời hạn access & refresh token |
| `Cors__AllowedOrigins__0` | ✅ | `https://vinaexam.vercel.app` | Origin frontend được phép gọi API |
| `Swagger__Enabled` | | `false` | Tắt Swagger ở production |
| `ForwardedHeaders__Enabled` / `ForwardLimit` | | `true` / `1` | Đọc `X-Forwarded-For/Proto` từ proxy tin cậy |
| `ForwardedHeaders__KnownNetworks__0` / `TrustAllProxies` | | `[]` / `false` | Khai báo CIDR proxy nội bộ (hoặc `TrustAllProxies=true` chỉ trên Render PaaS) |
| `RateLimiting__Enabled` | | `true` | Đặt `false` chỉ khi chạy k6 benchmark cục bộ (11 policy xem [`RATE-LIMITING.md`](RATE-LIMITING.md)) |
| `Observability__DiagnosticsApiKey` | ✅ (khuyến nghị) | *(chuỗi bí mật)* | Khóa header `X-Diagnostics-Key` cho `/health/ready` chi tiết & `/api/v1/system/metrics` |
| `Observability__SlowRequestThresholdMs` / `SlowQueryThresholdMs` | | `500` / `200` | Ngưỡng ghi Warning cho request chậm & SQL chậm |
| `Observability__EnableHttpsCompression` | | `false` | Giữ `false` chống BREACH khi Kestrel terminate TLS; Render/Nginx terminate TLS trước HTTP Kestrel nên JSON vẫn nén Brotli/Gzip bình thường |
| `Storage__Provider` | | `Local` / `Cloudinary` | Lưu ảnh câu hỏi & avatar (`CloudinaryCloudName`, `ApiKey`, `ApiSecret`) |
| `Email__Provider` / `Host` / `Port` / `UseSsl` | | `Smtp` / `smtp.resend.com` / `587` / `true` | Gửi email qua MailKit (`Username`, `Password`, `FromEmail`, `FromName`) |
| `Email__MaxEmailsPerMinute` / `OutboundBurstLimit` | | `60` / `20` | Token bucket chiều đi trong `OutboxEmailWorker` |
| `Billing__*` (`VietQrProvider`, `BankCode`, `AccountNumber`, `AccountName`, `QrTemplate`, `SePayApiKey`) | ✅ | `VietQr` / `MB` / ... | Tài khoản mặc định & webhook học phí (`VEX...`) |
| `PlatformBilling__*` | ✅ | *(xem [`SEPAY-SETUP.md`](SEPAY-SETUP.md))* | Tài khoản & SePay key cho gói SaaS Pro/Max (`SUB...`) |
| `TenantSignup__TrialDays` / `GracePeriodDays` / `DataRetentionDays` | | `7` / `7` / `30` | Vòng đời dùng thử 7 ngày, ân hạn 7 ngày, lưu giữ 30 ngày sau khóa |
| `TenantSignup__SuspendOnTrialExpired` | | `true` | Hết Trial tự chuyển `TenantStatus.Locked` (giữ Admin narrow zone, thu hồi token non-Admin, gửi nhắc trước 3 ngày và 1 ngày) |
| `TenantSignup__PublicBaseUrl` | ✅ | `https://vinaexam.vercel.app` | Base URL sinh link xác thực/mời trong email |
| `Ai__*` (`Provider`, `BaseUrl`, `ApiKey`, `Model`, `TimeoutSeconds`, `MaxTokens`, `Temperature`) | Khi bật AI | *(xem [`AI-SETUP.md`](AI-SETUP.md))* | Multi-provider AI wrapper cho gói Max |

---

## 3. Chạy EF Core Migration ở Production (Tách bước bằng `efbundle`)

Không bật `ApplyMigrationsOnStartup` ở Production (tránh nhiều instance tranh nhau migrate, giảm thiểu thời gian khởi động container và không phải cấp quyền DDL cho user runtime). Thay vào đó, tạo **EF Core Migration Bundle** chạy riêng trước khi rollout container API mới:

```bash
# 1. Khôi phục đúng phiên bản dotnet-ef 8.0.11 của repo
dotnet tool restore

# 2. Tạo file thực thi migration self-contained (không cần .NET SDK trên máy đích)
dotnet tool run dotnet-ef migrations bundle \
  --project src/VinaExam.Infrastructure \
  --startup-project src/VinaExam.Api \
  --output ./efbundle \
  --self-contained -r linux-x64

# 3. Chạy bundle bằng kết nối Direct / Session Pooler (cổng 5432, KHÔNG dùng cổng 6543)
./efbundle --connection "$MIGRATION_DB_CONNECTION_STRING"
```

---

## 4. Cấu hình PostgreSQL 16 & Supabase Pooler (Supavisor)

VinaExam chạy hoàn toàn trên **PostgreSQL 16 (Npgsql 8.0.11)**. Khi triển khai trên **Supabase**, cần phân biệt rõ 2 cổng kết nối:

| Mục đích | Cổng Supabase | Chế độ Supavisor | Lưu ý cấu hình Npgsql |
| --- | :---: | --- | --- |
| **Runtime API (`ConnectionStrings__Database`)** | **`6543`** | **Transaction Pooling** | Bắt buộc bật `Database__UseTransactionPooler=true` (code tự áp `No Reset On Close=true;Max Auto Prepare=0`) kết hợp `Database__MaxPoolSize=25` và `Database__ConnectionIdleLifetimeSeconds=60` (hoặc ghi trực tiếp trong connection string; giữ pool ở mức 15–25 cho 1 instance Render để 5 background worker + HTTP request không làm cạn kết nối như mặc định 100 của Npgsql). |
| **Migration (`efbundle` / `dotnet ef`)** | **`5432`** | **Direct hoặc Session Pooling** | EF Core migration sử dụng `pg_advisory_lock` ở mức **session**, sẽ lỗi nếu chạy qua cổng Transaction Pooler `6543`. Luôn dùng cổng `5432` khi chạy `efbundle` hoặc `pg_dump`. |

**Mẫu connection string runtime cho Supabase Transaction Pooler (Render):**
```text
Host=aws-0-ap-southeast-1.pooler.supabase.com;Port=6543;Database=postgres;Username=postgres.<project-ref>;Password=<strong-password>;SSL Mode=Require;No Reset On Close=true;Max Auto Prepare=0;Maximum Pool Size=20;Minimum Pool Size=0;Connection Idle Lifetime=60
```

---

## 5. Kiến trúc Hosting Miễn phí / Chi phí thấp (50–100 người dùng)

| Thành phần | Nền tảng đề xuất | Chi phí | Ghi chú triển khai |
| --- | --- | --- | --- |
| **Database** | **Supabase** hoặc **Neon** (PostgreSQL 16) | Miễn phí (500 MB) | Bật SSL, dùng cổng `6543` cho API và `5432` cho migration/backup. |
| **Backend (.NET Docker)** | **Render** (Docker từ `src/VinaExam.Api/Dockerfile`) | Free / ~\$7/tháng | Ảnh `aspnet:8.0-jammy-chiseled-extra` non-root (`UID 1654`); đặt `ForwardedHeaders__TrustAllProxies=true`, `ForwardLimit=1`; health check trỏ `/health/live` hoặc `/health/ready`. |
| **Frontend (React SPA)** | **Vercel** (`web/`) | Miễn phí | Đặt `VITE_API_BASE_URL=https://<api>.onrender.com/api/v1` và các biến `VITE_LEGAL_ENTITY_*`. Security headers + CSP + cache `/assets/*` đã cấu hình sẵn trong `web/vercel.json`. |
| **Google login** | **Render + Vercel** | | Render: `Google__Enabled=true`, `Google__ClientId=<web client id>`; Vercel: `VITE_GOOGLE_CLIENT_ID=<same client id>`. Bật theo từng tenant trong Cài đặt. Xem [Google Login Setup](GOOGLE-LOGIN-SETUP.md). |
| **Ảnh & Email** | **Cloudinary** + **Resend / Brevo** | Free tier | Bật qua env `Storage__Provider=Cloudinary`, `Email__Provider=Smtp`. |
| **All-in-one VPS** | Docker Compose (`docker-compose.prod.yml`) | ~\$4–6/tháng | `docker compose -f docker-compose.yml -f docker-compose.prod.yml --env-file .env up -d` (đã chạy PostgreSQL 16 + API read-only hardened + Nginx có CSP/gzip). |

---

## 6. Multi-Tenant Routing & Bảo Toàn Data Protection Keys

### 6.1 Định tuyến Tenant (Path Routing vs Wildcard Subdomain)
- **Path Routing (khuyên dùng cho Render/Vercel free tier):**
  - Trung tâm mặc định: `https://your-app.vercel.app/vi/login`
  - Trung tâm khác (`sunshine`): `https://your-app.vercel.app/t/sunshine/vi/login`, `/t/sunshine/vi/register`
  - Webhook SePay riêng từng trung tâm: `https://your-api.onrender.com/api/v1/webhooks/sepay/{tenantSlug}`
- **Wildcard Subdomain (khi có tên miền riêng):** trỏ `*.yourdomain.com` về Vercel/proxy và bổ sung origin vào `Cors__AllowedOrigins`. `TenantResolutionMiddleware` và frontend tự trích subdomain `{slug}` (tự bỏ qua `www`, `api`, `localhost`, `.onrender.com`, `.vercel.app`).

### 6.2 Bảo toàn Khóa Mã hóa SePay (PostgreSQL Data Protection Key Ring)
- Từ GĐ 19.2a, `AddDataProtection().SetApplicationName("VinaExam").PersistKeysToDbContext<AppDbContext>()` lưu toàn bộ key ring vào bảng **`DataProtectionKeys`** trong PostgreSQL.
- Nhờ đó, container chạy trên Render ephemeral disk hoặc Docker `read_only: true` vẫn giải mã chính xác `Tenants.SePayApiKeyEncrypted` sau mọi lần restart/redeploy hoặc khi chạy 2 instance.
- **Lưu ý nâng cấp từ bản cũ (trước GĐ 19):** Nếu DB cũ đã lưu `SePayApiKeyEncrypted` bằng khóa cục bộ trước khi có bảng `DataProtectionKeys`, Admin trung tâm chỉ cần lưu lại SePay API key 1 lần tại `/vi/admin/settings` để mã hóa lại theo key ring PostgreSQL mới.
