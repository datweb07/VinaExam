# Sổ tay Vận hành Thực chiến (Backup/Restore, Capacity Plan & Checklist Ngày thi)

> **English Summary:** Operational runbook for running VinaExam in production for 50-100 active users on Render (512 MB RAM) + Supabase PostgreSQL 16 + Vercel. Covers Backup & Restore drills, Data Protection key ring preservation, Capacity Planning & scaling triggers, and a step-by-step Exam Day Operations Checklist.

---

## 1. Quy trình Backup & Restore (Supabase PostgreSQL 16)

### 1.1. Chiến lược sao lưu
| Tầng dữ liệu | Cơ chế | Tần suất | RPO / RTO mục tiêu |
|---|---|---|---|
| **PostgreSQL Database** | Supabase automated daily backups + manual `pg_dump` trước mỗi đợt release migration lớn | Hàng ngày + trước release | RPO ≤ 24h (hoặc PITR nếu dùng Supabase Pro), RTO ≤ 30 phút |
| **Data Protection Key Ring** | Lưu ngay trong bảng `"DataProtectionKeys"` của PostgreSQL (`PersistKeysToDbContext<AppDbContext>()`) | Đi kèm DB backup | Tự động khôi phục cùng DB (không mất key giải mã `SePayApiKey` / `TwoFactorSecretEncrypted`) |
| **File đính kèm (Avatar, tài liệu)** | Cloudinary (Production) hoặc volume `/app/uploads` | Managed by Cloudinary | Không bị mất khi container Render restart |
| **Tenant Export tự phục vụ** | `GET /api/v1/tenants/export-data` (ZIP JSON) | Theo yêu cầu Admin (kể cả khi tenant `Locked`) | Không khóa chân khách hàng |

### 1.2. Lệnh Backup thủ công trước khi chạy Migration
```bash
# Dùng Direct Connection (port 5432) của Supabase, KHÔNG dùng Transaction Pooler (6543)
pg_dump "postgresql://postgres:<PASSWORD>@db.<PROJECT_REF>.supabase.co:5432/postgres?sslmode=require" \
  --format=custom --no-owner --no-privileges \
  --file="vinaexam-backup-$(date +%Y%m%d-%H%M).dump"
```

### 1.3. Quy trình Diễn tập Restore (Restore Drill - khuyến nghị 1 lần/tháng)
1. Tạo database staging rỗng (local Docker PostgreSQL 16 hoặc nhánh Supabase staging):
   ```bash
   pg_restore --clean --if-exists --no-owner --no-privileges \
     --dbname="postgresql://postgres:postgres@localhost:5432/vinaexam_restore_drill" \
     vinaexam-backup-YYYYMMDD-HHMM.dump
   ```
2. Chạy kiểm tra tính toàn vẹn:
   - Xác nhận bảng `"__EFMigrationsHistory"`, `"DataProtectionKeys"`, `"Tenants"`, `"Users"`, `"LedgerEntries"` đủ số dòng.
   - Khởi động API trỏ vào DB vừa restore, gọi `GET /health/ready` → phải trả `200 OK` (`database: Healthy`, `workers: Healthy`).
   - Đăng nhập thử tài khoản có bật 2FA TOTP để xác nhận key giải mã `"DataProtectionKeys"` hoạt động bình thường.

---

## 2. Capacity Plan (Quy mô 50-100 người dùng thực tế)

### 2.1. Cấu hình khuyến nghị (Render Starter/Free 512 MB + Supabase)
- **API Container (1 instance, 512 MB RAM):**
  - `Database__MaxPoolSize=25` (tránh cạn connection limit của Supabase Free/Starter).
  - `Database__UseTransactionPooler=true` nếu dùng cổng `6543` của Supabase (`NoResetOnClose=true`, `MaxAutoPrepare=0`).
  - `Cache__SizeLimit=10000` (giới hạn `IMemoryCache` an toàn trong ~30-50 MB RAM).
  - `RateLimiting__Enabled=true` (11 policies bảo vệ auth, autosave, heavy-export, live-monitor).
- **Thông lượng đã đo thực tế bằng k6 (Giai đoạn 20 - `docs/PERFORMANCE.md`):**
  - **200 VU nộp bài đồng thời:** p95 latency giảm từ Baseline xuống mức an toàn với 0% lỗi 5xx.
  - **100 VU đọc nặng + ETag 304:** băng thông giảm mạnh nhờ cache nội bộ theo tenant + Brotli/Gzip compression.

### 2.2. Ngưỡng kích hoạt mở rộng (Scaling Triggers)
| Chỉ số quan sát | Ngưỡng cảnh báo | Hành động |
|---|---|---|
| RAM API container | > 400 MB / 512 MB kéo dài > 10 phút | Nâng gói Render lên 1 GB RAM hoặc giảm `Cache__SizeLimit` |
| `SlowQueryLoggingInterceptor` | Query > 500 ms xuất hiện lặp lại | Chạy `EXPLAIN (ANALYZE, BUFFERS)` và bổ sung partial/composite index |
| Số thí sinh thi đồng thời | > 200 thí sinh/ca hoặc cần Zero-Downtime deploy | Bật **2 API instances**: PostgreSQL Advisory Lock (`IDistributedLockService`) đã bảo vệ sẵn `AutoSubmitExpiredAttemptsWorker` & `ExamReminderWorker` khỏi chạy trùng |
| `WorkerHeartbeatHealthCheck` | `/health/ready` trả `503 Degraded/Unhealthy` | Kiểm tra log worker và connection pool Supabase |

---

## 3. Checklist Vận hành Ngày Thi (Exam Day Operations)

### T-24 giờ (Trước ngày thi 1 ngày)
- [ ] Kiểm tra trạng thái đề thi: `IsPublished = true`, đúng danh sách lớp/học viên được gán (`ExamAssignments`), đã thiết lập `LateEntryCutoffMinutes` và `ResultPolicy`.
- [ ] Xác nhận `ExamReminderWorker` đã gửi nhắc lịch T-24h (`ExamReminderDispatches`).
- [ ] Kiểm tra `/health/ready` (`database: Healthy`, `workers: Healthy`) và đảm bảo không còn pending migration trên DB production.

### T-1 giờ (Trước giờ mở phòng thi)
- [ ] Giáo viên/Giám thị mở màn hình **Live Monitor** (`GET /api/v1/exams/{id}/live-monitor`, polling 6s có ETag).
- [ ] Kiểm tra log không có cảnh báo slow query hay 5xx từ API.
- [ ] Nhắc thí sinh đăng nhập sớm 10 phút; kiểm tra trường hợp thí sinh bật 2FA có sẵn mã TOTP/recovery code.

### T-0 (Trong giờ thi)
- [ ] Theo dõi **Live Monitor**: thí sinh rớt mạng sẽ được IndexedDB (`offlineAnswerQueue`) giữ bài cục bộ và tự đồng bộ khi có mạng lại.
- [ ] Xử lý sự cố bằng 5 công cụ can thiệp có `Idempotency-Key` và ghi vết `AttemptIntervention`:
  - Mất điện / rớt mạng cục bộ → **Cộng thêm giờ** (`AddTime`).
  - Thí sinh bấm nộp nhầm sớm → **Mở lại bài thi** (`Reopen`).
  - Lỗi thiết bị không thể tiếp tục → **Nộp hộ / Khóa bài** (`ForceSubmit` / `Invalidate`).
- [ ] Xem timeline **bằng chứng gian lận** (`SuspiciousActivityLog`: chuyển tab, mở nhiều phiên đồng thời, đổi IP/User-Agent) và đánh dấu đã rà soát (`ReviewFlag`).

### Sau giờ thi
- [ ] Đợi `AutoSubmitExpiredAttemptsWorker` tự động khóa các bài quá giờ (+ grace period).
- [ ] Chấm xong câu tự luận (nếu có) và giải quyết phúc khảo (`GradeAppeal`).
- [ ] Bấm **Công bố kết quả** (`POST /api/v1/exams/{id}/publish-results`) để mở điểm hàng loạt cho thí sinh.
- [ ] Thí sinh tải **Phiếu điểm / Chứng chỉ PDF** (`GET /api/v1/attempts/{id}/certificate.pdf`); bên thứ ba tra cứu mã xác minh công khai tại `/verify/{code}`.

---

## 5. Vận hành khẩn cấp Platform Admin (SuperAdmin)
- **Bật chế độ bảo trì khẩn cấp:** Vào `/platform/announcements` → tạo cửa sổ bảo trì (toàn nền tảng hoặc theo trung tâm). `PlatformMaintenanceMiddleware` (ADR-038) chặn thao tác ghi nhưng vẫn giữ SuperAdmin, thao tác đọc và toàn bộ bài thi đang làm (`/api/v1/attempts/*`) hoạt động bình thường.
- **Thu hồi toàn bộ phiên Hỗ trợ truy cập (Impersonation):** Vào `/platform/security` → nhấn **Thu hồi tất cả phiên hỗ trợ** (`POST /api/v1/platform/security/support-sessions/revoke-all`).
- **Khóa khẩn cấp một trung tâm bị xâm nhập:** Vào `/platform/security` → **Khóa khẩn cấp trung tâm** (`POST /api/v1/platform/security/emergency-lock-tenant`) để đình chỉ tenant, thu hồi toàn bộ refresh token và tự động đóng mọi phiên hỗ trợ.
- **Kiểm toán chuỗi nhật ký chống chỉnh sửa:** Vào `/platform/security` → tab **Chuỗi nhật ký SHA-256** → nhấn **Kiểm tra toàn vẹn** (`GET /api/v1/platform/security/audit-chain/verify`).
- **Xử lý hàng đợi xóa dữ liệu (Offboarding Purge):** Vào `/platform/data-queue` → xác nhận không có `LegalHold` / `PreventAutoPurge`, xác nhận đã có bản xuất dữ liệu (`Verify Export`), sau đó thực hiện xác nhận 2 bước nhập `slug` và lưu lại mã chứng từ `PURGE-...`.
