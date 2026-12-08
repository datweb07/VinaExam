# VinaExam — Nền Tảng Thi Trực Tuyến, Mini LMS & Quản Lý Trung Tâm Đa Tenant

> **English Summary:** **VinaExam** is a production-oriented, multi-tenant **Online Examination, Mini LMS, Tuition Billing & SaaS Platform** built with **ASP.NET Core 8 (Clean Architecture + MediatR CQRS + EF Core 8 + PostgreSQL 16)** and **React 18 + TypeScript + Vite + Tailwind CSS**. Designed for real education centers (50–100+ concurrent users), featuring 11 rate-limiting policies across 155 API endpoints, trusted-proxy forwarded headers, optimistic concurrency (`xmin`), append-only financial ledger with VietQR/SePay reconciliation, multi-provider AI assistant, and 203 automated tests (Unit, Architecture, and Testcontainers PostgreSQL Integration tests).

---

## 1. Tính năng nổi bật

- **Multi-Tenant SaaS & Onboarding:** Cô lập dữ liệu chặt theo `TenantId` (EF Core global query filter + `TenantSaveChangesInterceptor` + NetArchTest/Reflection CI guardrail), hỗ trợ trùng email giữa các trung tâm, white-label (logo, màu nhấn chuẩn WCAG AA, email `FromName`), tự đăng ký + duyệt tài khoản, thư mời, mã vào lớp, mã liên kết phụ huynh, đăng ký trung tâm `/signup` (1 transaction nguyên tử), gói cước Free/Pro/Max và khóa narrow-zone `Locked`.
- **Thi Trực Tuyến & Chống Gian Lận:** Ngân hàng 7 loại câu hỏi (`IQuestionGradingStrategy`), sinh đề theo ma trận Fisher-Yates có `Seed` tái lập được, đồng hồ server-time, nộp bài an toàn đồng thời (idempotent + `ActiveSlot` + PostgreSQL `xmin`), kiểm soát `ResultPolicy` (`Immediate` / `AfterExamCloses` / `Hidden`) & `ShowCorrectAnswers`, chấm tự luận + phúc khảo có `AuditLog`, và phân tích câu hỏi trắc nghiệm học **Item Analysis** (độ khó $p$, độ phân biệt $D$ nhóm 27%).
- **Mini LMS & Cổng Phụ Huynh:** Khóa học, phòng học, lớp học, xếp lịch đơn/định kỳ kiểm tra xung đột (`ScheduleConflictDetector`), điểm danh, sổ điểm tổng hợp theo trọng số (`GradebookCalculator`), tài liệu, bài tập, waitlist, xuất lịch RFC 5545 `.ics`, cổng phụ huynh theo dõi con.
- **Tài chính Bất biến & VietQR/SePay:** Sổ cái học phí append-only (`LedgerEntries`), kế hoạch trả góp exact-sum, duyệt hoàn tiền 2 bước, đối soát webhook SePay idempotent tách riêng 2 luồng học phí trung tâm (`VEX...`) và gói SaaS nền tảng (`SUB...`).
- **Trợ lý AI Đa nhà cung cấp (Gói Max):** `ConfigurableAiProvider` hỗ trợ OpenRouter, Groq, Google Gemini, OpenAI, Ollama qua biến môi trường + hạn mức 500 lượt/tháng theo tenant.
- **Vận hành & Bảo mật Production (GĐ 19):** `UseForwardedHeaders` an toàn, **11 policy Rate Limiting** phủ **155/155 endpoint**, token bucket chiều đi cho `OutboxEmailWorker`, Data Protection key ring lưu trên PostgreSQL, Correlation ID `X-Request-Id`, structured request logging + cảnh báo SQL chậm, `WorkerHeartbeatHealthCheck` trên `/health/ready`, `System.Diagnostics.Metrics` (`/api/v1/system/metrics`), Response Compression (Brotli/Gzip giảm ~64–72% payload JSON), CSP & security headers trên Vercel/Nginx.

---

## 2. Kiến trúc tổng quan

```text
VinaExam.sln
├── src/
│   ├── VinaExam.Domain          # Entities (48), ErrorCodes, Pure Domain Services (ExamGrader, ExamPaperGenerator, ScheduleConflictDetector)
│   ├── VinaExam.Application     # MediatR CQRS, FluentValidation, Manual LINQ Projections, VinaExamMetrics, WorkerHeartbeatRegistry
│   ├── VinaExam.Infrastructure  # EF Core 8 + PostgreSQL 16 (Npgsql), 3 Interceptors, 5 Background Workers, DataProtection DB, Cloudinary/MailKit/AI
│   └── VinaExam.Api             # 25 V1 Controllers (155 endpoints), ForwardedHeaders, 11 Rate-Limit Policies, CorrelationId, Compression, Swagger
├── tests/
│   ├── VinaExam.UnitTests       # 147 test cases (Domain, Application, API, FakeTimeProvider)
│   ├── VinaExam.ArchitectureTests # 9 guardrails (Clean Architecture, Multi-Tenant Filters, 100% Rate-Limit Coverage)
│   └── VinaExam.IntegrationTests # 47 end-to-end tests chạy trên PostgreSQL 16 thật (Testcontainers)
├── web/                         # React 18 + Vite 6 + TS strict + Tailwind + Radix UI + react-i18next (VI/EN) + Dark Mode
├── loadtests/                   # k6 concurrent exam submission script (200 VUs)
└── docs/                        # ARCHITECTURE, DECISIONS (ADR 001–026), DEPLOYMENT, RATE-LIMITING, ERROR-CODES, CV-HIGHLIGHTS...
```

---

## 3. Khởi chạy nhanh bằng 1 lệnh (Quickstart)

Yêu cầu: **Docker Desktop** (chạy được ngay không cần tạo `.env`, toàn bộ cấu hình local dev đã có mặc định an toàn).

```powershell
docker compose up --build
```

Sau khi khởi động thành công:
- **Web App (React SPA + Nginx):** `http://localhost:3000` (tự động chuyển về `/vi`)
- **Backend API & Swagger UI:** `http://localhost:8080/swagger`
- **Health Checks:** `http://localhost:8080/health/live` & `http://localhost:8080/health/ready`
- **Mailpit Web Inbox (xem email outbox local):** `http://localhost:8025`
- **PostgreSQL 16:** `localhost:5432` (`vinaexam` / `VinaExam@Dev123`)

### Tài khoản Demo (tự động seed ở môi trường `Development`)

| Vai trò | Tenant (`slug`) | Email | Mật khẩu |
| --- | --- | --- | --- |
| **SuperAdmin** | `platform` (`/vi/login`, chọn/nhập slug `platform`) | `superadmin@vinaexam.vn` | `SuperAdmin@123` |
| **Admin trung tâm** | `default` | `admin@vinaexam.vn` | `Admin@123` |
| **Giáo viên** | `default` | `teacher@vinaexam.vn` | `Teacher@123` |
| **Học viên** | `default` | `student@vinaexam.vn` | `Student@123` |
| **Phụ huynh** | `default` | `parent@vinaexam.vn` | `Parent@123` |
| **Admin trung tâm #2** | `sunshine` (`/t/sunshine/vi/login`) | `admin@sunshine.edu.vn` | `Admin@123` |
| **Học viên #2 (trùng email)** | `sunshine` (`/t/sunshine/vi/login`) | `student@vinaexam.vn` | `Student@123` |

---

## 4. Chạy Kiểm thử & Load Test

```powershell
# Chạy toàn bộ 203 bài test backend (yêu cầu Docker chạy để Testcontainers khởi tạo PostgreSQL 16)
dotnet test VinaExam.sln -p:TreatWarningsAsErrors=true

# Build kiểm tra TypeScript strict & Vite bundle cho frontend
cd web && npm ci && npm run build

# Chạy load test k6 200 học sinh nộp bài đồng thời (xem chi tiết tại docs/LOAD_TESTING.md)
# Đặt RateLimiting__Enabled=false cho service api khi đo hiệu năng thuần
k6 run -e BASE_URL=http://localhost:8080 -e TENANT_SLUG=default loadtests/exam-submit-200vus.js
```

---

## 5. Tài liệu Kỹ thuật

| Tài liệu | Nội dung |
| --- | --- |
| [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) | Sơ đồ Clean Architecture, ERD, luồng nộp bài đồng thời, VietQR/SePay, Multi-Tenant & OWASP |
| [`docs/DECISIONS.md`](docs/DECISIONS.md) | 26 Architecture Decision Records (`ADR-001` → `ADR-026`) giải thích *vì sao* chọn từng thiết kế |
| [`docs/RATE-LIMITING.md`](docs/RATE-LIMITING.md) | 11 policy Rate Limiting, bảng ánh xạ 155 endpoint, `UseForwardedHeaders`, Outbox token bucket |
| [`docs/ERROR-CODES.md`](docs/ERROR-CODES.md) | Bảng mã lỗi chuẩn RFC 7807 (`errorCode` + `traceId` / `X-Request-Id`) |
| [`docs/DEPLOYMENT.md`](docs/DEPLOYMENT.md) | Triển khai Production trên Render + Vercel + Supabase Pooler (`6543` vs `5432`) + `efbundle` |
| [`docs/LOAD_TESTING.md`](docs/LOAD_TESTING.md) | Hướng dẫn & kết quả benchmark k6 200 VUs |
| [`docs/SEPAY-SETUP.md`](docs/SEPAY-SETUP.md) | Cấu hình VietQR + Webhook SePay cho Platform (`SUB...`) và từng Trung tâm (`VEX...`) |
| [`docs/AI-SETUP.md`](docs/AI-SETUP.md) | Cấu hình Multi-Provider AI Wrapper (OpenRouter, Groq, Gemini, OpenAI, Ollama) |
| [`docs/AUDIT-V2.md`](docs/AUDIT-V2.md) | Báo cáo kiểm toán toàn hệ thống tiền triển khai GĐ 19–26 |
| [`docs/CV-HIGHLIGHTS.md`](docs/CV-HIGHLIGHTS.md) | Gạch đầu dòng CV dựa trên số liệu đo thật kèm bằng chứng trong repo |
