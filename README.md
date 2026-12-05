# VinaExam

> Hệ thống **thi trắc nghiệm online** + **quản lý trung tâm (Mini LMS)** — ASP.NET Core 8 · EF Core 8 · SQL Server 2022 · React.
>
> *Online exam platform + mini LMS for language/tutoring centres. Built as a .NET backend portfolio project.*

![CI](https://github.com/datweb07/VinaExam/actions/workflows/ci.yml/badge.svg)

## Tiến độ

| Giai đoạn | Nội dung | Trạng thái |
| --- | --- | --- |
| 0 | Khung solution, Clean Architecture, Docker, CI | ✅ |
| 1 | Auth JWT + refresh token rotation, phân quyền, audit log, rate limiting | ✅ |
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

### Tài khoản demo (tự động seed ở môi trường Development)

| Vai trò | Email | Mật khẩu |
| --- | --- | --- |
| Admin | `admin@vinaexam.vn` | `Admin@123` |
| Teacher | `teacher@vinaexam.vn` | `Teacher@123` |
| Student | `student@vinaexam.vn` | `Student@123` |
| Parent | `parent@vinaexam.vn` | `Parent@123` |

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
  VinaExam.Application     Use case (MediatR command/query), validation, pagination
  VinaExam.Infrastructure  EF Core + SQL Server, JWT, interceptors, seeding
  VinaExam.Api             Controllers, auth policies, rate limiting, Swagger
tests/
  VinaExam.UnitTests          xUnit + FluentAssertions + NSubstitute
  VinaExam.ArchitectureTests  Kiểm tra luật phụ thuộc giữa các layer
  VinaExam.IntegrationTests   WebApplicationFactory + Testcontainers (SQL Server thật)
docs/
  DECISIONS.md             Các quyết định thiết kế (ADR)
```

Xem lý do của từng lựa chọn kỹ thuật trong [docs/DECISIONS.md](docs/DECISIONS.md).
