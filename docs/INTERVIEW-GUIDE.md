# Bộ Câu hỏi Phỏng vấn Kiến trúc & Kinh nghiệm Thực chiến (VinaExam - GĐ 19–26)

> **English Summary:** Battle-tested backend & system design interview Q&A distilled from real architectural trade-offs, benchmarks, and production bugs solved across VinaExam Phases 19–26.

---

## 1. Multi-Tenancy & Cô lập Dữ liệu

### Đăng nhập Google / OIDC

**OIDC ID token là gì?** ID token là JWT do Google phát hành sau khi xác thực người dùng; nó mang các claim về danh tính. Backend phải kiểm tra chữ ký và hạn; `issuer` cho biết bên phát hành đáng tin cậy; `audience` phải đúng OAuth Client ID của ứng dụng để ngăn token phát hành cho app khác được dùng lại.

**Vì sao liên kết bằng `sub`, không phải email?** Google `sub` là mã định danh ổn định của tài khoản trong ngữ cảnh ứng dụng, còn email có thể đổi. VinaExam giới hạn khóa `(TenantId, provider, sub)` để cùng Google account có hồ sơ độc lập ở từng trung tâm.

**Account-linking attack là gì?** Kẻ tấn công có thể chiếm user hiện hữu nếu hệ thống tự gắn danh tính ngoài chỉ dựa trên email do client gửi hoặc email chưa xác minh. VinaExam chỉ dùng claim sau khi xác minh ID token, yêu cầu `email_verified=true`, dò email trong đúng tenant và từ chối Admin/SuperAdmin; nonce một lần chống phát lại token từ flow cũ.

**Vì sao admin bị loại trừ?** Admin là đường khôi phục tenant, thanh toán và quản trị người dùng. Bắt họ dùng email/mật khẩu giữ nguyên ranh giới xác thực hiện tại; nếu Teacher được nâng lên Admin, interceptor gỡ liên kết Google và audit việc thu hồi.

**Q1: VinaExam cô lập dữ liệu nhiều trung tâm (multi-tenant) như thế nào? Làm sao chắc chắn lập trình viên mới không quên lọc `TenantId`?**
- **Cách làm:** Shared-database, shared-schema với cột `TenantId` trên mọi entity thuộc tenant (`ITenantEntity`), tự động áp dụng bằng EF Core **Global Query Filter** trong `AppDbContext` và tự động gán `TenantId` trong `TenantSaveChangesInterceptor`.
- **Lưới an toàn (Guardrail):** `ArchitectureTests` dùng Reflection quét toàn bộ assembly `VinaExam.Domain` - nếu ai thêm entity mới mà không implement `ITenantEntity` (hoặc không nằm trong whitelist global entities như `Plan`, `Tenant`), CI lập tức fail. Ngoài ra còn có bộ `MultiTenantIsolationTests` kiểm tra chéo 2 tenant trên PostgreSQL thật qua Testcontainers.

**Q2: Khi tenant hết hạn dùng thử (`TenantStatus.Locked`), hệ thống xử lý ra sao để không khóa chân khách hàng?**
- `TenantLockEnforcementMiddleware` chặn toàn bộ request thường bằng `403 TENANT_LOCKED`, nhưng mở một **"vùng hẹp" (`AdminNarrowZonePrefixes/Suffixes`)** cho Center Admin: vẫn được đăng nhập, xem entitlements, nâng cấp gói (`/api/v1/platform-billing`), xuất CSV báo cáo/sổ điểm, và tải toàn bộ dữ liệu trung tâm dưới dạng file ZIP (`/api/v1/tenants/export-data`).

---

## 2. Hiệu năng, Caching & Cơ sở dữ liệu (GĐ 20)

**Q3: Tại sao chọn `IMemoryCache` nội bộ thay vì dựng Redis ngay từ đầu?**
- Với quy mô thực tế 50–100 users chạy trên 1 container 512 MB RAM (Render), Redis thêm độ trễ mạng, chi phí vận hành và điểm lỗi mới. VinaExam dùng `ICacheService` (interface trừu tượng hóa) cài đặt bằng `MemoryCacheService` có giới hạn `SizeLimit`, prefix invalidation theo tenant (`t:{tenantId}:`), **striped single-flight lock chống cache stampede**, và tự động xóa cache trong `CacheInvalidationSaveChangesInterceptor`. Khi cần scale ngang nhiều node, chỉ cần thay implementation sang Redis mà không đổi handler.

**Q4: Bạn đã gặp và xử lý những nút cổ chai SQL nào khi đo benchmark k6?**
1. **Cartesian explosion** trên 5 truy vấn `Include` nhiều collection → tách bằng `AsSplitQuery()` hoặc projection DTO.
2. **N+1 queries** → viết `SqlCommandCounterInterceptor` trong integration tests để đặt ngưỡng số câu SQL tối đa cho mỗi endpoint quan trọng.
3. **Npgsql connection pool exhaustion** trên Supabase → giới hạn `MaxPoolSize=25`, bật `NoResetOnClose=true` & `MaxAutoPrepare=0` khi chạy sau Transaction Pooler.
4. **39 composite/partial indexes** (`AddPhase20PerformanceIndexes`) cho các cột lọc nóng (`TenantId + Status + ExpiresAt`, `TenantId + StudentId`, keyset pagination trên sổ cái).

---

## 3. Độ tin cậy Ngày thi & Xử lý Đồng thời (GĐ 21–22 & B4)

**Q5: Làm sao đảm bảo bài thi không bị mất dữ liệu khi thí sinh rớt mạng hoặc bấm nộp bài 2 lần?**
- **Phía Client (React):** Hàng đợi `offlineAnswerQueue` lưu câu trả lời vào **IndexedDB**, tự đồng bộ lại khi có mạng (`useExamAutosave`), tách khỏi timer đếm ngược để tránh race condition.
- **Phía Server (.NET + PostgreSQL):**
  - Chấm bài & nộp bài dùng **Optimistic Concurrency** (`xmin` row version trên PostgreSQL) + retry ngắn có kiểm soát.
  - Các lệnh can thiệp giám thị (`AddTime`, `Reopen`, `ForceSubmit`), chấm lại hàng loạt (`RegradeRun`) và thu tiền mặt tại quầy đều hỗ trợ **`Idempotency-Key`** (qua body hoặc HTTP header `Idempotency-Key`) để retry không tạo bản ghi trùng.

**Q6: Nếu scale lên 2 API instances, `BackgroundService` (`AutoSubmitExpiredAttemptsWorker`, `ExamReminderWorker`) có chạy trùng không?**
- Không. Cả hai worker đều xin khóa phân tán `IDistributedLockService` cài bằng **PostgreSQL Session Advisory Lock** (`pg_try_advisory_lock(bigint)` với FNV-1a 64-bit hash). Nếu instance A đang giữ khóa và bị crash đột ngột, PostgreSQL tự động nhả khóa ngay khi kết nối TCP đóng - không bao giờ bị deadlock vĩnh viễn và không cần Redis.

---

## 4. Nghiệp vụ Kế toán, Bảo mật & Bug Thực tế Đã Bắt Được

**Q7: Tại sao không hard-delete hóa đơn hay tài khoản người dùng khi user yêu cầu xóa dữ liệu (GDPR / NĐ 13)?**
- Sổ cái học phí (`LedgerEntry`) là **append-only** (không sửa/xóa) để bảo toàn đối soát kế toán. Khi user gọi `POST /api/v1/privacy/anonymize-me` (yêu cầu xác nhận email + mật khẩu), hệ thống ẩn danh PII trên `User` (`deleted-{id}@anonymized.vinaexam.local`, `FullName = "Deleted User"`), tắt 2FA, thu hồi toàn bộ `RefreshToken` và soft-delete - giữ nguyên tính toàn vẹn khóa ngoại và báo cáo tài chính.

**Q8: Kể 2 bug thực tế khó chịu bạn từng gặp trong dự án và cách xử lý?**
1. **EF Core CLR-Default Enum Sentinel Bug (GĐ 21):** Khi thêm `Question.ApprovalStatus` có default DB là `Approved (1)`, nhưng giá trị `Draft = 0` trùng với CLR default của enum, EF Core âm thầm bỏ qua cột này khi `INSERT` khiến câu hỏi `Draft` bị lưu thành `Approved`. **Cách sửa:** thêm `.ValueGeneratedNever()` trong `QuestionConfiguration` và viết integration test xác minh câu hỏi mới tạo luôn ở trạng thái `Draft`.
2. **Production Migration Drift (`42703: column u.TwoFactorEnabled does not exist`):** Trên Production (Render), `ApplyMigrationsOnStartup` mặc định là `false` để tránh race condition khi nhiều instance cùng boot, nhưng nếu quên chạy `dotnet ef database update` lên Supabase trước khi deploy code mới, query `Login` sẽ lỗi 500. **Cách sửa:** bổ sung cảnh báo startup trong `DatabaseInitializer` liệt kê rõ các pending migrations ngay lúc boot mà không phá vỡ nguyên tắc an toàn production.

**Q9: 2FA TOTP được triển khai thế nào để vừa chuẩn bảo mật vừa không phình dependency?**
- Viết `TotpAuthenticator` thuần .NET (`System.Security.Cryptography.HMACSHA1`) theo đúng **RFC 6238** (6 chữ số, bước 30 giây, dung sai ±1 step), Base32 secret mã hóa bằng ASP.NET Core **Data Protection** lưu key ring trong PostgreSQL (`PersistKeysToDbContext`), gắn `[AuditMasked]` để không rò rỉ vào `AuditLog`, kèm 8 recovery codes chỉ lưu dạng SHA-256 hash dùng 1 lần.
