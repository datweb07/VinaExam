# Hướng dẫn Chuẩn bị & Triển khai Production - VinaExam

> Dự án được thiết kế để chạy local bằng `docker compose up`, nhưng đóng gói sẵn sàng production: cấu hình 100% qua biến môi trường, ảnh Docker non-root, tách bước migration, healthcheck liveness/readiness.

---

## 1. Checklist trước khi đưa lên Production

- [ ] **Tạo secret mạnh** (tuyệt đối không dùng lại giá trị dev trong `appsettings.Development.json`):
  - `JWT_SECRET_KEY`: chuỗi ngẫu nhiên ≥ 32 ký tự (`openssl rand -base64 48`).
  - `BILLING_SEPAY_API_KEY`: API key khớp cấu hình trên trang quản trị SePay.
  - Tài khoản DB riêng ít đặc quyền (`db_datareader`, `db_datawriter` - không dùng `sa` cho app).
- [ ] **Tắt auto-migration khi app khởi động**: `Database__ApplyMigrationsOnStartup=false`, `Database__SeedDevData=false`, `Database__EnableSensitiveDataLogging=false`.
- [ ] **Chạy Migration Bundle như một bước deploy riêng** (xem Mục 3).
- [ ] **Bật HTTPS / TLS** ở Reverse Proxy (Nginx / Caddy / Cloudflare / Platform load balancer) và đặt `Encrypt=True;TrustServerCertificate=False` trong connection string.
- [ ] **Tắt Swagger ở Production** (`Swagger__Enabled=false`) và giới hạn `Cors__AllowedOrigins__0` đúng domain frontend.
- [ ] **Bật External Services thật**: `Storage__Provider=Cloudinary`, `Email__Provider=Smtp` (Resend / Brevo / Gmail App Password).

---

## 2. Danh sách Biến môi trường (Environment Variables)

| Biến môi trường | Bắt buộc (Prod) | Giá trị mẫu / Mặc định | Mô tả |
| --- | :---: | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | ✅ | `Production` | Tắt trang lỗi chi tiết & auto-seed |
| `ConnectionStrings__Database` | ✅ | `Server=...;Database=VinaExam;...` | Chuỗi kết nối SQL Server |
| `Jwt__SecretKey` | ✅ | *(≥ 32 ký tự ngẫu nhiên)* | Khóa ký HMAC-SHA256 cho JWT |
| `Jwt__Issuer` | | `VinaExam.Api` | Issuer claim |
| `Jwt__Audience` | | `VinaExam.Client` | Audience claim |
| `Jwt__AccessTokenMinutes` | | `15` | Thời hạn access token (phút) |
| `Jwt__RefreshTokenDays` | | `7` | Thời hạn refresh token (ngày) |
| `Cors__AllowedOrigins__0` | ✅ | `https://vinaexam.example.com` | Origin frontend được phép gọi API |
| `Swagger__Enabled` | | `false` | Tắt Swagger ở production |
| `RateLimiting__AuthPermitLimit` | | `15` | Số request login/refresh tối đa mỗi cửa sổ |
| `Storage__Provider` | | `Local` / `Cloudinary` | Chọn nơi lưu ảnh câu hỏi |
| `Storage__CloudinaryCloudName` | Khi dùng Cloudinary | | Cloud name |
| `Storage__CloudinaryApiKey` | Khi dùng Cloudinary | | API key |
| `Storage__CloudinaryApiSecret` | Khi dùng Cloudinary | | API secret |
| `Billing__VietQrProvider` | | `VietQr` / `Fake` | Sinh mã VietQR |
| `Billing__BankCode` | | `MB` | Mã ngân hàng theo chuẩn VietQR |
| `Billing__AccountNumber` | ✅ | `0123456789` | Số tài khoản nhận học phí |
| `Billing__AccountName` | ✅ | `VINAEXAM EDUCATION` | Tên chủ tài khoản |
| `Billing__SePayApiKey` | ✅ | *(chuỗi bí mật)* | Xác thực webhook `Authorization: Apikey` |
| `Email__Provider` | | `Smtp` / `Fake` | Chọn adapter gửi email |
| `Email__Host` / `Email__Port` | Khi dùng SMTP | `smtp.resend.com` / `587` | Máy chủ SMTP |
| `Email__UseSsl` | | `true` | Bật STARTTLS ở production |
| `Email__Username` / `Email__Password` | Khi dùng SMTP | | Thông tin đăng nhập SMTP |

---

## 3. Chạy EF Core Migration ở Production (Tách bước)

Không bật `ApplyMigrationsOnStartup` ở Production (tránh nhiều instance tranh nhau migrate hoặc app user phải có quyền DDL). Thay vào đó, build một **EF Core Migration Bundle** thực thi độc lập trong pipeline deploy:

```bash
# 1. Cài/khôi phục đúng phiên bản dotnet-ef 8.0.11 của repo
dotnet tool restore

# 2. Tạo file thực thi migration (self-contained, không cần SDK trên server đích)
dotnet tool run dotnet-ef migrations bundle \
  --project src/VinaExam.Infrastructure \
  --startup-project src/VinaExam.Api \
  --output ./efbundle \
  --self-contained -r linux-x64

# 3. Chạy bundle trước khi rollout container API mới (dùng user DB có quyền DDL)
./efbundle --connection "$MIGRATION_DB_CONNECTION_STRING"
```

Triển khai mẫu bằng Docker Compose trên VPS:
```bash
cp .env.example .env   # điền đầy đủ biến môi trường thật
docker compose -f docker-compose.yml -f docker-compose.prod.yml --env-file .env up -d
```

---

## 4. So sánh các lựa chọn Hosting Miễn phí / Chi phí thấp

| Thành phần | Nền tảng | Giá tham khảo | Hỗ trợ SQL Server? | Ghi chú & Đánh đổi |
| --- | --- | --- | :---: | --- |
| **Database** | **Azure SQL Database (Free Offer)** | Miễn phí (100k vCore-sec/tháng, 32 GB) | ✅ **SQL Server** | Giữ nguyên 100% code & migrations hiện tại. Cần thẻ để tạo tài khoản Azure. |
| **Database** | **Somee / MonsterASP.NET** | Miễn phí (giới hạn dung lượng nhỏ) | ✅ **SQL Server** | Tốt để demo ngắn hạn cho nhà tuyển dụng; không phù hợp tải lớn. |
| **Database** | **Supabase / Neon (PostgreSQL)** | Miễn phí vĩnh viễn (500 MB) | ❌ **PostgreSQL** | Ổn định, không ngủ đông đột ngột, dễ dùng nhất - **cần chuyển provider sang Npgsql** (xem Mục 5). |
| **Backend (.NET Docker)** | **Render / Koyeb / Fly.io** | Miễn phí / ~\$5/tháng | Tùy DB chọn | Deploy trực tiếp từ `src/VinaExam.Api/Dockerfile`. Gói free của Render có cold start (~30s). |
| **Backend + DB (All-in-one)** | **VPS (Hetzner / Vietnix / DigitalOcean)** | ~\$4–6/tháng | ✅ (Docker container) | Chạy thẳng `docker-compose.prod.yml`; toàn quyền kiểm soát, không cold start. |
| **Frontend (React SPA)** | **Vercel / Cloudflare Pages / Netlify** | Miễn phí | N/A | Build thư mục `web/`, đặt `VITE_API_BASE_URL=https://api.domain.com/api/v1`. |
| **Ảnh & Email** | **Cloudinary + Resend / Brevo** | Miễn phí (free tier rộng) | N/A | Bật qua biến môi trường, không sửa code. |

---

## 5. Các bước chuyển đổi từ SQL Server sang PostgreSQL (nếu dùng Supabase / Neon miễn phí)

Nhờ viết EF Core độc lập provider (ADR-005), việc chuyển sang PostgreSQL chỉ cần **4 bước gọn**:

1. **Thay NuGet package** trong `Directory.Packages.props` và `VinaExam.Infrastructure.csproj`:
   - Thay `Microsoft.EntityFrameworkCore.SqlServer` → `Npgsql.EntityFrameworkCore.PostgreSQL` (8.0.x).
2. **Đổi 1 dòng trong `src/VinaExam.Infrastructure/DependencyInjection.cs`**:
   - Thay `options.UseSqlServer(connectionString, ...)` → `options.UseNpgsql(connectionString, ...)`.
3. **Đổi cơ chế `RowVersion` trên 2 entity (`ExamAttempt` và `Invoice`)**:
   - SQL Server dùng cột `byte[] RowVersion` với `.IsRowVersion()`.
   - Trên PostgreSQL (Npgsql 8), dùng system column `xmin`: thay `byte[] RowVersion` bằng `uint Version` và cấu hình `builder.Property(x => x.Version).IsRowVersion();` (Npgsql tự ánh xạ sang `xmin`).
4. **Tạo lại Migrations**:
   - Xóa thư mục `src/VinaExam.Infrastructure/Persistence/Migrations` cũ (vì migration sinh cho SQL Server có kiểu `uniqueidentifier`/`datetimeoffset`) và chạy lại `dotnet tool run dotnet-ef migrations add InitialPostgres ...`.
   - Lưu ý: Toàn bộ unique index (`ActiveSlot`, `IdempotencyKey`, `NormalizedEmail`...) đã được thiết kế không dùng cú pháp filtered index đặc thù T-SQL nên chạy thẳng trên PostgreSQL mà không cần sửa.


---

## 6. Triển khai Multi-Tenant (Free-Tier Path Routing vs Wildcard Subdomain)

Hệ thống đã chuyển hoàn toàn sang **PostgreSQL 16 (Npgsql 8)** và hỗ trợ đồng thời 2 chế độ định tuyến tenant mà không cần sửa code:

### 6.1. Chế độ Path Routing (Khuyên dùng cho Free Tier Render / Vercel)
- Không cần cấu hình Wildcard DNS hay SSL wildcard:
  - Trung tâm mặc định: `https://your-app.vercel.app/vi/login`
  - Trung tâm thứ 2 (`sunshine`): `https://your-app.vercel.app/t/sunshine/vi/login`, `/t/sunshine/vi/register`
  - Webhook SePay riêng từng trung tâm: `https://your-api.onrender.com/api/v1/webhooks/sepay/{tenantSlug}`

### 6.2. Chế độ Wildcard Subdomain (Production với tên miền riêng)
1. Trỏ bản ghi DNS Wildcard `*.yourdomain.com` (CNAME/A) về frontend/reverse proxy (Cloudflare / Nginx).
2. `TenantResolutionMiddleware` và frontend `resolveTenantSlugFromLocation()` tự động đọc subdomain `{slug}.yourdomain.com` (tự động bỏ qua `www`, `api`, `localhost`, `.onrender.com`, `.vercel.app`).
3. Bổ sung origin cho phép trong `Cors__AllowedOrigins`.

### 6.3. Bảo toàn Khóa Mã hóa Secret Thanh toán (ASP.NET Core Data Protection)
- Khóa `SePayApiKey` riêng của từng trung tâm được mã hóa trong cột `Tenants.SePayApiKeyEncrypted` bằng `IDataProtectionProvider`.
- Trên Production nhiều replica hoặc container ephemeral, hãy mount volume bền vững (hoặc cấu hình PersistKeysToDbContext/Redis) cho Data Protection keys để không mất khả năng giải mã sau khi restart container.


### 6.4. Cấu hình Đăng ký Trung tâm công khai (`TenantSignup__*`)
| Biến môi trường | Mặc định | Ý nghĩa |
| --- | --- | --- |
| `TenantSignup__Enabled` | `true` | Bật/tắt trang công khai `/signup` |
| `TenantSignup__AutoApprove` | `false` | Bật = tự duyệt áp gói Trial ngay sau khi xác thực email |
| `TenantSignup__TrialDays` | `14` | Số ngày dùng thử của gói `Trial` |
| `TenantSignup__PendingExpiryDays` | `7` | Tự chuyển `Expired` nếu chưa xác thực email quá N ngày |
| `TenantSignup__BlockDisposableEmails` | `true` | Chặn các tên miền email dùng một lần |
| `TenantSignup__SuspendOnTrialExpired` | `true` | Tự tạm khóa & thu hồi phiên khi hết hạn Trial (nhắc trước 3 ngày) |
| `TenantSignup__NotifyEmails` | *(rỗng)* | Email bổ sung nhận thông báo khi có trung tâm mới đăng ký |
| `TenantSignup__ReservedSlugs` | `admin,api,www,...` | Danh sách slug hệ thống cấm đăng ký |


## Phase 18 Environment Variables (Platform Billing & Real AI)
- **Platform SaaS VietQR / SePay**: See [`docs/SEPAY-SETUP.md`](SEPAY-SETUP.md) (`PlatformBilling__BankCode`, `PlatformBilling__AccountNumber`, `PlatformBilling__AccountName`, `PlatformBilling__SePayApiKey`).
- **Real Multi-Provider AI Wrapper (Max Plan)**: See [`docs/AI-SETUP.md`](AI-SETUP.md) (`Ai__Provider`, `Ai__BaseUrl`, `Ai__ApiKey`, `Ai__Model`, `Ai__SiteUrl`, `Ai__SiteName`).
- **Trial & Data Retention**: `TenantSignup__TrialDays` (default `7`), `TenantSignup__GracePeriodDays` (default `7`), `TenantSignup__DataRetentionDays` (default `30`).
