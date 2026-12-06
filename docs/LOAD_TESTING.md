# Load Testing (k6) — Mô phỏng 200 học sinh nộp bài đồng thời

Script: [`loadtests/exam-submit-200vus.js`](../loadtests/exam-submit-200vus.js)

## Kịch bản kiểm thử
1. `setup()` đăng nhập Admin, lấy kỳ thi đã publish và tạo 200 tài khoản học sinh tạm.
2. 200 Virtual Users (VUs) chạy đồng thời:
   - `POST /api/v1/auth/login`
   - `POST /api/v1/exams/{id}/attempts/start` (sinh đề theo ma trận + ghi snapshot)
   - `PUT /api/v1/attempts/{id}/answers` (autosave toàn bộ đáp án)
   - `POST /api/v1/attempts/{id}/submit` (nộp bài + chấm điểm đồng thời với `RowVersion`)

## Cách chạy trên máy local
```powershell
# 1. Nâng tạm giới hạn rate limit login cho localhost IP khi benchmark
# (hoặc đặt biến môi trường RateLimiting__AuthPermitLimit=1000 cho service api)
docker compose up -d

# 2. Chạy k6 (cài đặt: winget install k6) — hỗ trợ biến TENANT_SLUG (mặc định: default)
k6 run -e BASE_URL=http://localhost:8080 -e TENANT_SLUG=default loadtests/exam-submit-200vus.js
```

## Ngưỡng mục tiêu (Thresholds)
- `http_req_failed`: `< 1%`
- `http_req_duration{step:submit}`: `p(95) < 1500ms`
- Không có lỗi `500`, không có deadlock, không có attempt bị chấm trùng.

## Kết quả ghi nhận (Trước & Sau Multi-Tenant)
*(Chạy script trên máy cá nhân khi bật Docker Desktop rồi điền bảng so sánh thực tế vào đây)*

| Phiên bản | VUs | Môi trường | `http_req_failed` | `submit` p95 / p99 | Ghi chú index |
| --- | --- | --- | --- | --- | --- |
| Single-tenant | 200 | Docker Compose (API + PostgreSQL 16) | *(chưa chạy)* | *(chưa chạy)* | Index cũ không có `TenantId` |
| Multi-tenant (GĐ 17a) | 200 | Docker Compose (API + PostgreSQL 16) | *(chưa chạy)* | *(chưa chạy)* | Toàn bộ index đặt `TenantId` đứng đầu (`(TenantId, ExamId, StudentId, ActiveSlot)`, `(TenantId, ExamId, Status)`) |
