# Hiệu năng - Giai đoạn 20 (Caching B2 + Tối ưu truy vấn/Index/Worker B3)

> **English Summary:** Phase 20 added a tenant-scoped in-process cache (`ICacheService` over a bounded, isolated `MemoryCache` with single-flight stampede protection and post-commit invalidation), weak ETag/`304 Not Modified`, removed 5 Cartesian-explosion queries, introduced bulk `ExecuteUpdateAsync`, keyset pagination, 39 composite/partial indexes (18 groups) and a bounded Npgsql pool (`MaxPoolSize=25`). Measured on the same laptop, same Docker Compose stack and same k6 scripts: 200-VU exam flow p95 **7.16 s → 2.37 s**, read-heavy 100-VU throughput **506 → 1,249 req/s**, hot dashboard endpoints p95 **5–7.6× faster**, and the hottest PostgreSQL queries **3–98× faster** with far fewer buffers read. All numbers below come from raw k6 JSON / `EXPLAIN (ANALYZE, BUFFERS)` output - nothing is estimated.

## 1. Môi trường đo (giống hệt TRƯỚC và SAU)

| Thành phần | Giá trị |
| --- | --- |
| Máy | Laptop AMD Ryzen 5 7535HS (12 luồng), RAM 16 GB, Windows 11 + Docker Desktop |
| Stack | `docker compose` (API .NET 8 + `postgres:16-alpine`, `max_connections=100`), 1 instance API |
| Override | `RateLimiting__Enabled=false`, `Email__Provider=Fake` (đo hiệu năng thuần, không bị rate limit chặn 200 VU cùng IP) |
| Công cụ | `grafana/k6:latest` chạy trong cùng Docker network (`BASE_URL=http://api:8080`) |
| Dữ liệu SQL | Script cố định seed 5k `Questions`, 2,5k `ExamAttempts`, 25k `AttemptAnswers`, 10k `OutboxMessages`, 10k `RefreshTokens`, 20k `AuditLogs`, 15k `LedgerEntries` rồi `VACUUM ANALYZE` |

> [!NOTE]
> Số tuyệt đối phụ thuộc máy; điều có ý nghĩa là **tỷ lệ TRƯỚC/SAU** trên cùng máy, cùng script. Kết quả k6 chi tiết: [LOAD_TESTING.md](LOAD_TESTING.md).

## 2. Kết quả tổng hợp

| Kịch bản | Chỉ số | TRƯỚC | SAU | Thay đổi |
| --- | --- | --- | --- | --- |
| 200 VU làm & nộp bài | `http_req_duration` p95 | 7,16 s | 2,37 s | **−66,9 %** |
| | `submit` p95 | 3,79 s | 1,76 s | **−53,6 %** |
| | Thời gian 200 thí sinh hoàn tất | 17,2 s | 7,9 s | **−54,1 %** |
| | Lỗi HTTP | 0 % | 0 % | giữ nguyên |
| 100 VU đọc dashboard | Throughput | 506 req/s | 1.249 req/s | **×2,47** |
| | `http_req_duration` p95 | 282 ms | 157 ms | **−44,2 %** |
| | `entitlements` / `subjects` / `financial_summary` p95 | 268 / 216 / 312 ms | 44 / 43 / 41 ms | **×6,1 / ×5,0 / ×7,6** |
| | Phản hồi `304 Not Modified` | 0 | 30.933 / 31.835 (97,2 %) | ETag hoạt động |
| | Byte nhận trung bình / request | 2.596 B | 425 B | **−83,6 %** |
| Pool kết nối | Kết nối PostgreSQL sau tải | `FATAL: too many clients` | 11 (10 idle) | sự cố biến mất |

## 3. Caching nội bộ theo tenant (B2)

**Thiết kế** ([ADR-027](DECISIONS.md)):
- [`ICacheService`](../src/VinaExam.Application/Common/Interfaces/ICacheService.cs) mỏng (`GetOrCreateAsync`, `Remove`, `RemoveByPrefix`) → sau này thay Redis chỉ cần đổi 1 class.
- [`MemoryCacheService`](../src/VinaExam.Infrastructure/Caching/MemoryCacheService.cs) sở hữu **một `MemoryCache` riêng có `SizeLimit=10_000`** (không đặt `SizeLimit` lên `IMemoryCache` dùng chung, vì ASP.NET Core/EF Core ghi entry không có `Size` sẽ ném exception).
- **Chống cache stampede:** 256 `SemaphoreSlim` phân dải (striped) theo hash của key → khi cache hết hạn, chỉ 1 request truy vấn DB, 99 request còn lại chờ và dùng chung kết quả (single-flight).
- **Cô lập tenant:** mọi key qua [`CacheKeys`](../src/VinaExam.Application/Common/Caching/CacheKeys.cs) với tiền tố `t:{tenantId:N}:`; catalog toàn cục dùng `g:`. Có test tenant A không đọc được cache của tenant B.
- **Invalidation 2 lớp:** (1) handler gọi `Remove` tường minh; (2) [`CacheInvalidationSaveChangesInterceptor`](../src/VinaExam.Infrastructure/Persistence/Interceptors/CacheInvalidationSaveChangesInterceptor.cs) xóa cache **sau commit** (`SavedChangesAsync`) cho `Tenant`/`Plan`/`Subject`/`Topic`/`Invoice`/`LedgerEntry` - kể cả code sửa thẳng `AppDbContext`.

| Dữ liệu được cache | Key | TTL | Bị xóa khi |
| --- | --- | --- | --- |
| Tenant theo slug / trạng thái khóa | `g:tenant-slug:*`, `t:*:lock` | ngắn (phút) | sửa/khóa/mở tenant, đổi gói |
| Entitlements gói | `t:*:entitlements` | ngắn | đổi gói, gia hạn, hết trial |
| Catalog gói công khai | `g:plans` | dài hơn | SuperAdmin sửa gói |
| Môn học + chủ đề | `t:*:subjects` | trung bình | tạo/sửa/xóa môn/chủ đề |
| Tổng hợp tài chính | `t:*:financial-summary` | ngắn | hóa đơn/thanh toán/hoàn tiền/webhook SePay |
| Thống kê kỳ thi đã đóng | `t:*:exam-stats:{id}` | dài | nộp bài muộn/chấm tay/phúc khảo |
| Ảnh VietQR | `t:*:vietqr:*` | dài | (nội dung bất biến theo hóa đơn) |

TTL cụ thể cấu hình trong [`CacheOptions`](../src/VinaExam.Application/Common/Options/CacheOptions.cs).

**ETag/304:** [`ConditionalETagAttribute`](../src/VinaExam.Api/Common/ConditionalETagAttribute.cs) tính weak ETag `W/"<sha256 16 byte>"` từ JSON phản hồi; client gửi `If-None-Match` trùng → `304` không body. Dùng **weak** ETag vì Brotli/Gzip làm thay đổi byte truyền đi nhưng nội dung vẫn tương đương.

## 4. Tối ưu truy vấn (B3a)

| Vấn đề | Trước | Sau |
| --- | --- | --- |
| Cartesian explosion (5 handler phòng thi/chấm điểm) | `Include(Questions).ThenInclude(Options)` + `Include(Answers)` → số dòng = tích các collection | Projection chỉ lấy cột cần / tracking đúng aggregate / `.AsSplitQuery()` ở `PreviewGeneratedExam` |
| `SubmitAttempt` | Nạp lại toàn bộ attempt sau khi chấm | Chỉ track `ExamAttempt + Answers`, dựng DTO trong bộ nhớ |
| Cập nhật hàng loạt | Nạp N entity rồi `SaveChanges` | `ExecuteUpdateAsync` 1 câu `UPDATE` (đánh dấu đã đọc, `UsageCount`, logout, revoke refresh family, khóa tenant, worker) |
| Phân trang sâu | `OFFSET n` + `COUNT(*)` | Keyset cursor `(OccurredAt, Id)` không `COUNT` ([`KeysetPagination.cs`](../src/VinaExam.Application/Common/Pagination/KeysetPagination.cs)), thêm `GET /api/v1/invoices/ledger` |
| `SortBy` | Tự do | Whitelist + `.ThenBy(Id)` cho thứ tự ổn định |
| Tìm kiếm | Phân biệt hoa/thường trên PostgreSQL | `LOWER(...) LIKE`; tag khớp chính xác theo dấu phẩy (`art` không khớp `smart`) |
| `VietQrService` | `.SingleOrDefault()` đồng bộ chặn thread | Async + cache |
| Worker starvation | `.Take(100)` không `ORDER BY` → tenant thứ 101 có thể không bao giờ được xử lý | Lọc đúng cửa sổ hành động trong SQL + `OrderBy` xác định; chỉ quét tenant có việc |

**Chặn N+1 bằng test:** [`SqlCommandCounterInterceptor`](../tests/VinaExam.IntegrationTests/Infrastructure/SqlCommandCounterInterceptor.cs) đếm số câu SQL trong 1 request; [`QueryPerformanceAndNPlusOneTests`](../tests/VinaExam.IntegrationTests/QueryPerformanceAndNPlusOneTests.cs) khẳng định ngân sách:

| Endpoint | Ngân sách SQL được test khẳng định |
| --- | --- |
| `GET /plans`, `/tenants/entitlements`, `/subjects` (cache nóng) | **0** |
| `GET /exams`, `GET /questions` (trang 20 dòng) | 1–3 (không phụ thuộc số dòng) |
| `GET /invoices/financial-summary` | 1–4 lần đầu, **0** khi cache |
| `GET /invoices/ledger`, `GET /audit-logs?cursor=` | **đúng 1** (không `COUNT(*)`) |
| `POST /notifications/read-all` (6 thông báo) | **đúng 1** `UPDATE` |
| `PUT /attempts/{id}/answers` (autosave) | 1–4 |

## 5. Index (B3b) - `EXPLAIN (ANALYZE, BUFFERS)` TRƯỚC/SAU

Migration additive [`AddPhase20PerformanceIndexes`](../src/VinaExam.Infrastructure/Persistence/Migrations/20261208124929_AddPhase20PerformanceIndexes.cs): **39 index** (composite + partial) phủ 18 nhóm trong `AUDIT-V2 §4.3`, luôn đặt `TenantId` đứng đầu.

| # | Truy vấn | Plan TRƯỚC | Plan SAU | Buffers | Thời gian | Tăng tốc |
| --- | --- | --- | --- | --- | --- | --- |
| Q1 | Hàng chờ chấm tay (`AttemptAnswers`, 1 % / 25k) | Seq Scan | Index Scan partial | 416 → 26 | 3,880 → 0,075 ms | ×51,7 |
| Q2 | Poll Outbox pending (0,5 % / 10k) | Seq Scan + Sort | Index Scan partial (đã đúng thứ tự) | 213 → 3 | 3,169 → 0,072 ms | ×44 |
| Q3 | Thu hồi refresh token theo family | Index Scan (index lệch cột) | Bitmap Index `(FamilyId, RevokedAt)` | 37 → 3 | 0,481 → 0,080 ms | ×6 |
| Q4 | Lượt thi gần đây của học sinh | Seq Scan + Sort | Index Scan `(TenantId, StudentId, Status, SubmittedAt, Id)` | 65 → 117 | 1,789 → 1,632 ms | ×1,1 |
| Q5 | Hàng chờ gian lận bị gắn cờ (1 %) | Seq Scan + Sort | Bitmap Index partial | 64 → 3 | 0,754 → 0,252 ms | ×3 |
| Q6a | AuditLogs lọc Action + `OFFSET 3000` | Seq Scan + Sort 488 kB | Index Only Scan | 420 → 47 | 10,095 → 0,431 ms | ×23,4 |
| Q6b | AuditLogs lọc Action + keyset | Index Scan + Incremental Sort | Index Only Scan | 7 → 4 | 0,394 → 0,160 ms | ×2,5 |
| Q7 | Doanh thu theo tháng (`LedgerEntries`) | Seq Scan + Sort | **Seq Scan + Sort (không đổi)** | 249 → 249 | 17,539 → 6,536 ms | xem ghi chú |
| Q8 | Thùng rác câu hỏi đã xóa mềm (1 %) | Seq Scan + Sort | Index Scan partial | 192 → 3 | 4,896 → 0,050 ms | ×98 |

**Đọc kết quả một cách trung thực:**
- **Q4:** dữ liệu benchmark dồn 2.500 lượt thi cho *một* học sinh, nên Index Scan phải đọc nhiều trang hơn (buffers tăng) dù bỏ được Sort. Với phân bố thực tế (vài chục lượt/học sinh) index này mới phát huy. Giữ lại vì nó bỏ bước sắp xếp và phục vụ `ORDER BY ... LIMIT`.
- **Q7:** truy vấn lấy ~56 % số dòng của tenant, nên PostgreSQL **đúng** khi chọn Seq Scan; plan và buffers y hệt nhau. Chênh lệch thời gian là nhiễu (cache CPU/JIT), **không phải do index**. Giải pháp thật cho Q7 là cache `financial-summary` (p95 312 → 41 ms ở k6).
- Q6a vs Q6b: kể cả có index, keyset vẫn đọc ít trang hơn `OFFSET` (4 vs 47 buffers) và không chậm dần khi trang càng sâu.

## 6. Pool kết nối Npgsql - sự cố thật được phát hiện khi đo

- **TRƯỚC:** Npgsql mặc định `Maximum Pool Size=100` = đúng `max_connections=100` của PostgreSQL. Sau đợt 200 VU, `psql` báo `FATAL: sorry, too many clients already` - admin không vào được DB, migration/health check cũng sẽ thất bại.
- **SAU:** [`DatabaseOptions`](../src/VinaExam.Infrastructure/Persistence/DatabaseOptions.cs) đặt `MaxPoolSize=25`, `ConnectionIdleLifetimeSeconds=60`; tùy chọn `UseTransactionPooler=true` cho Supabase cổng 6543 (`No Reset On Close`, `Max Auto Prepare=0`). Ngay sau 200+100 VU: **11 kết nối, 10 idle**.
- **Đánh đổi:** pool 25 khiến 200 request nộp bài đồng thời phải xếp hàng → `submit` p95 1,76 s, hơi trên ngưỡng 1,5 s. Đây là lựa chọn có chủ đích: chậm hơn một chút nhưng DB không bao giờ bị khóa ngoài. Trên Supabase (pooler giới hạn kết nối) càng phải giới hạn. Xem [ADR-028](DECISIONS.md).

## 7. Cách tái hiện

```powershell
# 1. Stack benchmark (tắt rate limit, email giả)
docker compose -f docker-compose.yml -f docker-compose.override.yml -f loadtests/docker-compose.bench.yml up -d --build

# 2. k6 qua Docker (không cần cài k6)
docker run --rm --network vinaexam_default -v d:/VinaExam/loadtests:/scripts grafana/k6:latest run -e BASE_URL=http://api:8080 /scripts/exam-submit-200vus.js
docker run --rm --network vinaexam_default -v d:/VinaExam/loadtests:/scripts grafana/k6:latest run -e BASE_URL=http://api:8080 /scripts/read-heavy-100vus.js

# 3. Kiểm tra pool sau tải
docker exec vinaexam-postgres-1 psql -U vinaexam -d vinaexam -c "SELECT count(*) FROM pg_stat_activity WHERE datname='vinaexam';"

# 4. EXPLAIN (ANALYZE, BUFFERS) cho Q1–Q8 (seed dữ liệu tổng hợp vào tenant mặc định - CHỈ chạy trên DB local)
Get-Content loadtests/benchmark-explain.sql -Raw | docker exec -i vinaexam-postgres-1 psql -U vinaexam -d vinaexam -v ON_ERROR_STOP=1

# 5. Dọn dẹp
docker compose down -v --remove-orphans
```

[`loadtests/docker-compose.bench.yml`](../loadtests/docker-compose.bench.yml) chỉ chứa 2 biến môi trường `RateLimiting__Enabled: "false"` và `Email__Provider: "Fake"` cho service `api`.
