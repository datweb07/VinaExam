# Đặc tả Nghiệp vụ: Quyền Dữ liệu Cá nhân, Xuất Dữ liệu Tenant & Độ tin cậy (A8 + B4)

> **English Summary:** Functional specification for Phase 25 Personal Data Rights (GDPR / Vietnamese Decree 13/2023/ND-CP self-export & PII anonymization), Tenant Full Data Export (ZIP archive, accessible even when tenant is Locked to avoid vendor lock-in), and B4 multi-instance reliability primitives (PostgreSQL advisory locks for background workers & HTTP `Idempotency-Key` header support).

---

## 1. Bối cảnh & Mục tiêu

- **Quyền dữ liệu cá nhân (Nghị định 13/2023/NĐ-CP & GDPR):** Người dùng cuối (học viên, giáo viên, phụ huynh) có quyền tải về bản sao dữ liệu cá nhân của chính mình (`GET /api/v1/privacy/my-data`) và yêu cầu ẩn danh/xóa tài khoản (`POST /api/v1/privacy/anonymize-me`).
- **Chống khóa chân khách hàng (Anti-Vendor Lock-in):** Khi trung tâm hết hạn dùng thử hoặc gói cước (`TenantStatus.Locked`), Admin trung tâm vẫn được tải toàn bộ dữ liệu gốc (`GET /api/v1/tenants/export-data`, định dạng ZIP chứa các file JSON chuẩn UTF-8) trong "vùng hẹp" (`AdminNarrowZonePrefixes`).
- **Toàn vẹn sổ cái kế toán:** Khi người dùng ẩn danh tài khoản, hệ thống **không bao giờ** hard-delete hóa đơn, `LedgerEntry`, hay bản ghi `ExamAttempt` để không làm sai lệch doanh thu/thống kê thi cử. Thay vào đó, PII trên `User` được thay bằng chuỗi ẩn danh không thể đảo ngược (`deleted-{id}@anonymized.vinaexam.local`, `FullName = "Deleted User"`), 2FA bị tắt và toàn bộ `RefreshToken` bị thu hồi.

---

## 2. Hợp đồng API (Endpoints)

| Method & Route | Quyền truy cập | Rate Limit Policy | Mô tả |
|---|---|---|---|
| `GET /api/v1/privacy/my-data` | `[Authorize]` | `heavy-export` | Xuất JSON dữ liệu cá nhân của user đang đăng nhập (profile, ghi danh, bài thi, hóa đơn, sổ liên lạc, thông báo, phiên đăng nhập). Không bao gồm `PasswordHash`, `TwoFactorSecretEncrypted`, hay token hash. |
| `POST /api/v1/privacy/anonymize-me` | `[Authorize]` | `auth` | Xác nhận email + mật khẩu hiện tại để ẩn danh PII và vô hiệu hóa tài khoản. Chặn `SuperAdmin` và `Admin` duy nhất của tenant. |
| `GET /api/v1/tenants/export-data` | `AdminOnly` | `heavy-export` | Xuất file ZIP (`vinaexam-tenant-{slug}-{yyyyMMdd}.zip`) chứa `manifest.json`, `users.json`, `subjects.json`, `questions.json`, `exams.json`, `classes.json`, `invoices.json`. Được phép gọi ngay cả khi tenant ở trạng thái `Locked`. |

---

## 3. Độ tin cậy Đa phiên bản (B4 Reliability)

### 3.1. PostgreSQL Advisory Locks cho Background Workers
- Khi hệ thống mở rộng từ 1 lên 2+ API instances (ví dụ: 2 container trên Render trong mùa thi cao điểm), các `BackgroundService` như `AutoSubmitExpiredAttemptsWorker` và `ExamReminderWorker` sẽ cùng chạy lịch quét.
- Thay vì dựng thêm Redis cluster/Redlock, VinaExam dùng **`IDistributedLockService`** cài đặt bằng PostgreSQL **`pg_try_advisory_lock(bigint)` / `pg_advisory_unlock(bigint)`** trên một connection chuyên biệt trong suốt chu kỳ quét:
  - Không tốn thêm hạ tầng hay RAM.
  - Nếu instance A giữ khóa và bị crash đột ngột, PostgreSQL tự giải phóng session advisory lock ngay khi TCP connection đóng — không có nguy cơ deadlock vĩnh viễn.
  - Instance B gọi `TryAcquireAsync` nhận `null` và bỏ qua chu kỳ hiện tại một cách êm ái.

### 3.2. HTTP `Idempotency-Key` Header
- Các endpoint ghi trọng yếu (`cash-payment`, `regrade`, `interventions/*`) chấp nhận header chuẩn `Idempotency-Key` (hoặc `X-Idempotency-Key`) làm nguồn fallback khi client không gửi `idempotencyKey` trong JSON body.
