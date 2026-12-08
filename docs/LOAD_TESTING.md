# Load Testing (k6)

> **English Summary:** Three k6 scripts cover the hottest flows: 200 students taking and submitting an exam at once, 100 admins hammering read-heavy dashboard endpoints, and a rate-limit burst smoke test. Measured BEFORE/AFTER Phase 20 on the same laptop and Docker Compose stack: exam flow p95 7.16 s → 2.37 s (0 % errors both times), read-heavy throughput 506 → 1,249 req/s with 97 % of responses served as `304 Not Modified`. Query/index details: [PERFORMANCE.md](PERFORMANCE.md).

## Các script

| Script | Mục đích | Ngưỡng (thresholds) |
| --- | --- | --- |
| [`exam-submit-200vus.js`](../loadtests/exam-submit-200vus.js) | 200 học sinh đồng thời: login → bắt đầu bài → autosave → nộp bài → nộp lại lần 2 (kiểm tra idempotent, không chấm trùng) | `http_req_failed < 1%`, `submit p95 < 1500ms` |
| [`read-heavy-100vus.js`](../loadtests/read-heavy-100vus.js) | 100 admin mở dashboard liên tục trong 25 s: plans, tenant công khai, entitlements, subjects, danh sách/thống kê kỳ thi, audit log, thông báo, tổng hợp tài chính — gửi lại `If-None-Match` để đo ETag | `p95 < 500ms` (entitlements, subjects), `< 800ms` (financial summary), lỗi `< 1%` |
| [`rate-limit-burst.js`](../loadtests/rate-limit-burst.js) | 80 lần đăng nhập sai liên tiếp từ 1 IP, **bật** rate limit | Phải có `429`, kèm `Retry-After` và `errorCode = RATE_LIMIT_EXCEEDED` |

## Cách chạy (không cần cài k6 — dùng Docker)

```powershell
# Benchmark hiệu năng thuần: tắt rate limit + email giả bằng override
docker compose -f docker-compose.yml -f docker-compose.override.yml -f loadtests/docker-compose.bench.yml up -d --build

docker run --rm --network vinaexam_default -v d:/VinaExam/loadtests:/scripts grafana/k6:latest run -e BASE_URL=http://api:8080 /scripts/exam-submit-200vus.js
docker run --rm --network vinaexam_default -v d:/VinaExam/loadtests:/scripts grafana/k6:latest run -e BASE_URL=http://api:8080 /scripts/read-heavy-100vus.js

# Kiểm tra rate limit: khởi động lại API KHÔNG có override (rate limit bật mặc định)
docker compose up -d api
docker run --rm --network vinaexam_default -v d:/VinaExam/loadtests:/scripts grafana/k6:latest run -e BASE_URL=http://api:8080 /scripts/rate-limit-burst.js

docker compose down -v --remove-orphans
```

Nếu đã cài k6 (`winget install k6`): `k6 run -e BASE_URL=http://localhost:8080 -e TENANT_SLUG=default loadtests/<script>.js`. Thêm `--summary-export=result.json` để lưu số liệu.

## Kết quả đo thực tế — TRƯỚC / SAU Giai đoạn 20

Môi trường: laptop Ryzen 5 7535HS, 16 GB RAM, Docker Desktop, 1 instance API + `postgres:16-alpine`.

### 200 VU làm & nộp bài (`exam-submit-200vus.js`)

| Chỉ số | TRƯỚC | SAU | Thay đổi |
| --- | --- | --- | --- |
| Checks đạt | 1.401 / 1.401 | 1.401 / 1.401 | — |
| `http_req_failed` | 0,00 % | 0,00 % | — |
| Thời gian toàn bộ kịch bản | 17,2 s | 7,9 s | −54,1 % |
| Throughput | 38,6 req/s | 56,7 req/s | +46,6 % |
| `http_req_duration` med / p95 / max | 2,28 s / 7,16 s / 15,30 s | 1,10 s / 2,37 s / 3,52 s | p95 −66,9 %, max −77,0 % |
| `submit` med / p95 | 3,05 s / **3,79 s** ✗ | 1,31 s / **1,76 s** | p95 −53,6 % |
| `iteration_duration` p95 | 17,03 s | 7,85 s | −53,9 % |

> [!NOTE]
> `submit p95 = 1,76 s` vẫn hơi vượt ngưỡng 1,5 s. Nguyên nhân có chủ đích: pool Npgsql giới hạn 25 kết nối nên 200 transaction nộp bài cùng lúc phải xếp hàng, đổi lại PostgreSQL không bao giờ cạn kết nối (TRƯỚC: `FATAL: too many clients already`). Thực tế 200 học sinh hiếm khi bấm nộp trong cùng 1 giây; nếu cần, tăng `Database__MaxPoolSize` theo giới hạn của gói Supabase. Xem [ADR-028](DECISIONS.md).

### 100 VU đọc dashboard (`read-heavy-100vus.js`, 25 s)

| Chỉ số | TRƯỚC | SAU | Thay đổi |
| --- | --- | --- | --- |
| Tổng request | 13.196 | 31.835 | ×2,41 |
| Throughput | 506 req/s | 1.249 req/s | ×2,47 |
| Vòng lặp hoàn tất | 1.466 | 3.537 | ×2,41 |
| `http_req_failed` | 0,00 % | 0,00 % | — |
| `http_req_duration` avg / p95 | 182 ms / 282 ms | 68 ms / 157 ms | p95 −44,2 % |
| `entitlements` p95 | 267,8 ms | 43,6 ms | ×6,1 |
| `subjects` p95 | 216,1 ms | 42,9 ms | ×5,0 |
| `financial_summary` p95 | 311,9 ms | 41,1 ms | ×7,6 |
| Phản hồi `304 Not Modified` | 0 | 30.933 (97,2 %) | — |
| Dữ liệu nhận | 34,26 MB (2.596 B/req) | 13,53 MB (425 B/req) | −83,6 % mỗi request |

### Rate limit burst (`rate-limit-burst.js`, rate limit bật)

| Chỉ số | Kết quả |
| --- | --- |
| Request gửi | 80 (10 VU, 1 IP) |
| `401` (sai mật khẩu, còn trong hạn mức) | 60 |
| `429 Too Many Requests` | 20 — tất cả có `Retry-After` và `errorCode = RATE_LIMIT_EXCEEDED` |
| Checks | 100 / 100 |

### Kết nối PostgreSQL sau tải

| | TRƯỚC | SAU |
| --- | --- | --- |
| `pg_stat_activity` ngay sau 200 + 100 VU | `FATAL: sorry, too many clients already` | 11 kết nối (10 idle) |
