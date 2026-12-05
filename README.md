# VinaExam

> Hệ thống **thi trắc nghiệm online** + **quản lý trung tâm (Mini LMS)** — ASP.NET Core 8 · EF Core 8 · SQL Server 2022 · React.
>
> *Online exam platform + mini LMS for language/tutoring centres. Built as a .NET backend portfolio project.*

![CI](https://github.com/datweb07/VinaExam/actions/workflows/ci.yml/badge.svg)

> [!NOTE]
> Dự án đang được xây dựng theo từng giai đoạn. README đầy đủ (ảnh demo, tài khoản demo...) sẽ hoàn thiện ở giai đoạn cuối.

## Tiến độ

| Giai đoạn | Nội dung | Trạng thái |
| --- | --- | --- |
| 0 | Khung solution, Clean Architecture, Docker, CI | ✅ |
| 1 | Auth JWT + refresh token, phân quyền, audit log | ⏳ |
| 2 | Ngân hàng câu hỏi, import, ma trận đề, sinh đề | ⏳ |
| 3 | Làm bài, timer server, nộp bài đồng thời, chấm, auto-submit | ⏳ |
| 4 | Thống kê phổ điểm, phân tích câu hỏi | ⏳ |
| 5 | LMS: lớp, lịch, xung đột lịch, ghi danh, điểm danh | ⏳ |
| 6 | Học phí, ledger, VietQR, webhook SePay | ⏳ |
| 7 | Frontend React | ⏳ |
| 8 | Tài liệu, bảo mật, DEPLOYMENT.md | ⏳ |

## Chạy nhanh (chỉ cần Docker)

```bash
git clone https://github.com/datweb07/VinaExam.git
cd VinaExam
docker compose up --build
```

| Dịch vụ | URL |
| --- | --- |
| API + Swagger | http://localhost:8080/swagger |
| Health (liveness / readiness) | http://localhost:8080/health/live · http://localhost:8080/health/ready |
| Mailpit (hộp thư giả) | http://localhost:8025 |
| SQL Server | `localhost,1433` — user `sa`, mật khẩu dev `VinaExam@Dev123` |

Không cần file `.env` cho môi trường dev. Muốn đổi port/mật khẩu: `cp .env.example .env` rồi sửa.

## Chạy không dùng Docker cho API

Yêu cầu: .NET SDK 8.0.4xx, SQL Server (có thể chỉ chạy `docker compose up sqlserver`).

```bash
dotnet run --project src/VinaExam.Api       # http://localhost:5080/swagger
```

## Kiểm thử

```bash
dotnet test                                   # tất cả (integration test cần Docker đang chạy)
dotnet test tests/VinaExam.UnitTests
dotnet test tests/VinaExam.ArchitectureTests
dotnet test tests/VinaExam.IntegrationTests  # Testcontainers tự bật SQL Server 2022
```

## Cấu trúc

```
src/
  VinaExam.Domain          Entity, quy tắc nghiệp vụ — không phụ thuộc framework
  VinaExam.Application     Use case (MediatR command/query), validation
  VinaExam.Infrastructure  EF Core + SQL Server, dịch vụ ngoài
  VinaExam.Api             Controllers, middleware, Swagger — composition root
tests/
  VinaExam.UnitTests          xUnit + FluentAssertions + NSubstitute
  VinaExam.ArchitectureTests  Kiểm tra luật phụ thuộc giữa các layer
  VinaExam.IntegrationTests   WebApplicationFactory + Testcontainers (SQL Server thật)
docs/
  DECISIONS.md             Các quyết định thiết kế (ADR)
```

Xem lý do của từng lựa chọn kỹ thuật trong [docs/DECISIONS.md](docs/DECISIONS.md).
