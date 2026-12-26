# Architecture Decision Records (ADR)

Mỗi quyết định thiết kế quan trọng được ghi lại ngắn gọn: **bối cảnh → quyết định → đánh đổi**.
Mục đích: người đọc (và chính mình khi đi phỏng vấn) hiểu *vì sao*, không chỉ *cái gì*.

| #   | Quyết định                                              | Giai đoạn |
| --- | ------------------------------------------------------- | --------- |
| 001 | Clean Architecture 4 project                            | 0         |
| 002 | CQRS nhẹ với MediatR 12.x (bản Apache-2.0 cuối cùng)    | 0         |
| 003 | Tự quản lý User + `PasswordHasher<T>` thay vì Identity  | 0 (áp dụng ở GĐ1) |
| 004 | ~~Mapster~~ → Map thủ công / LINQ projection (`Superseded` GĐ 19) | 0 → 19 |
| 005 | ~~SQL Server~~ → PostgreSQL 16 / Npgsql 8 (`Superseded` GĐ 17a) | 0 → 17a |
| 006 | `TimeProvider` thay vì `DateTime.UtcNow`                | 0         |
| 007 | Migration: tự động ở Dev, tách bước ở Production        | 0         |
| 008 | Controllers thay vì Minimal APIs                        | 0         |
| 009 | Ảnh runtime chiseled, chạy non-root                     | 0         |
| 010 | Central Package Management + analyzers + warnings-as-errors ở CI | 0 |
| 011 | `IAppDbContext` thay vì Generic Repository | 1 |
| 012 | Refresh Token Rotation + Family Reuse Detection (chỉ lưu SHA-256 hash) | 1 |
| 013 | Tự động ghi `AuditLog` qua EF `SaveChangesInterceptor` + `[AuditMasked]` | 1 |
| 014 | Sinh đề theo ma trận bằng Fisher-Yates có Seed + Storage Strategy (Local/Cloudinary) | 2 |
| 015 | An toàn đồng thời khi làm/nộp bài: `ActiveSlot`, `RowVersion` và chấm điểm một phần | 3 |
| 016 | Sổ cái học phí bất biến (Append-only Ledger) & Webhook SePay Idempotent | 6 |
| 017 | Design System tối giản kiểu Google (CSS Tokens + Radix UI) & Đa ngôn ngữ `react-i18next` (`/:lang/...`) | 9 |
| 018 | Transactional Outbox cho Email, Thông báo Polling 30s, SHA-256 Reset Token & Ranh giới `.env` Frontend | 11 |
| 019 | Strategy Pattern cho Chấm điểm 7 Loại Câu hỏi (`IQuestionGradingStrategy`) & Cấu hình Kỳ thi Mở rộng | 12 |
| 020 | Psychometric Item Analysis (Nhóm 27% Cao/Thấp), Điểm Nghi ngờ Có Trọng số & Phúc khảo Audited | 13 |
| 021 | Sổ điểm Tổng hợp (Gradebook) Tính theo Trọng số, Học tập Lớp học & Xuất lịch RFC 5545 iCal (`.ics`) | 14 |
| 022 | Kế hoạch Trả góp Exact-Sum, Worker Nhắc hạn Quá hạn Idempotent & Quy trình Duyệt Hoàn tiền | 15 |
| 023 | Kiến trúc Multi-Tenant Shared-DB + `TenantId`, Global Query Filter, SuperAdmin & Background Jobs | 17a |
| 024 | Đăng ký Trung tâm (`/signup`): Xác thực Email trước khi Duyệt & Khởi tạo Tenant trong 1 Transaction | 17d / 2b |
| 025 | SaaS Commercialization: Plans/Entitlements, Narrow-Zone `Locked`, Platform Billing (`SUB...`) & Real AI Wrapper | 18 |
| 026 | Nền tảng Vận hành: 11 Rate-Limit Policies, `UseForwardedHeaders`, Data Protection DB Key Ring, Correlation ID & Lightweight Metrics | 19 |
| 027 | Multi-Tenant `IMemoryCache` (`ICacheService`), Post-Commit Interceptor & HTTP `ETag`/`304` | 20 |
| 028 | 39 Composite/Partial Indexes, Tách Truy vấn Chống Cartesian Explosion, Keyset Pagination & Npgsql Pool Cap | 20 |
| 029 | Bất biến `QuestionVersion`, Chấm lại Theo lô Idempotent (`RegradeRun`) & `ExamReminderDispatch` | 21 |
| 030 | Sinh Phiếu điểm / Chứng chỉ PDF bằng QuestPDF sau Interface `IPdfDocumentGenerator` | 22 |
| 031 | Khóa Phân tán PostgreSQL Advisory Locks cho Multi-Instance Workers & Ẩn danh PII Bảo toàn Sổ cái | 25 |
| 032 | Hệ màu Thương hiệu Royal (`--accent` vs `--accent-solid`), Dark-Mode Royal Sáng hơn & Tenant Dual-Variant WCAG | 26 |
| 033 | Google GIS ID Token, tenant-scoped `sub`, nonce một lần & loại trừ tài khoản quản trị | 27 |
| 034 | Pipeline Tuyển sinh & Học thử (`AdmissionLead`) | Phase 3 |
| 035 | Phân quyền Nhân sự bằng Permission Set (`StaffPermissionSet` + `UserPermissionGrant`) thay vì thêm Role cứng | Phase 3 |
| 036 | Đa cơ sở / Chi nhánh (`Branch` + additive `BranchId?`) & Báo cáo So sánh | Phase 3 |
| 037 | Thu phí Định kỳ (`RecurringBillingSchedule`) & Nhắc Thanh toán Tự động Idempotent | Phase 3 |

---

## ADR-001: Clean Architecture 4 project

**Bối cảnh.** Dự án có nhiều nghiệp vụ (thi, LMS, học phí) và nhiều dịch vụ ngoài (Cloudinary, SePay, SMTP). Cần tách logic nghiệp vụ khỏi framework để test dễ và thay dịch vụ ngoài không ảnh hưởng lõi.

**Quyết định.** `Domain` ← `Application` ← `Infrastructure` ← `Api`. Phụ thuộc chỉ hướng vào trong. Luật này được **kiểm tra tự động** bằng `tests/VinaExam.ArchitectureTests` (NetArchTest) - vi phạm là CI đỏ.

**Đánh đổi.** Nhiều project/file hơn một Web API đơn khối. Chấp nhận vì đây là portfolio thể hiện tư duy phân lớp; nhưng **không** tách thêm (không có project `Contracts`, `Shared`... khi chưa cần).

## ADR-002: CQRS nhẹ với MediatR 12.x

**Bối cảnh.** Cần chỗ thống nhất cho cross-cutting (validation, logging, transaction) quanh mỗi use case. MediatR từ v13 (2025) chuyển sang license thương mại.

**Quyết định.** Dùng **MediatR 12.4.1** (Apache-2.0, pin trong `Directory.Packages.props`). Mỗi use case = 1 command/query + 1 handler (`internal sealed`, được architecture test kiểm tra). Cross-cutting bằng `IPipelineBehavior` (hiện có `ValidationBehavior`).

"CQRS nhẹ" nghĩa là: **tách model đọc/ghi ở mức code**, *không* tách database đọc/ghi, *không* event sourcing.

**Đánh đổi.** Thêm một tầng gián tiếp (controller không gọi thẳng service). Lợi ích: controller rất mỏng, handler test độc lập, behavior áp dụng đồng loạt. Nếu sau này cần bỏ MediatR, mỗi handler vốn là một class thuần nên dễ chuyển thành service.

## ADR-003: Tự quản lý User + `PasswordHasher<T>`

**Bối cảnh.** ASP.NET Core Identity rất đầy đủ nhưng kéo theo `IdentityDbContext`, nhiều bảng (`AspNetUserClaims`, `AspNetUserLogins`...) và cách dùng riêng (`UserManager`), lấn vào domain.

**Quyết định.** Tự định nghĩa entity `User`/`Role` gọn trong Domain; băm mật khẩu bằng `PasswordHasher<T>` của Identity (PBKDF2-HMAC-SHA512, salt ngẫu nhiên, có version để nâng cấp thuật toán). Không tự viết thuật toán băm.

**Đánh đổi.** Phải tự làm lockout, đổi mật khẩu, refresh token. Đổi lại domain sạch và mọi bước auth đều hiểu/giải thích được.

## ADR-004: ~~Mapster~~ → Gỡ bỏ, ưu tiên Map thủ công & LINQ Projection (Superseded ở GĐ 19)

**Bối cảnh.** Ban đầu cài `Mapster` 7.4.0 (MIT) thay AutoMapper. Tuy nhiên qua khảo sát GĐ 19 (`AUDIT-V2`), thực tế toàn bộ `src/` có **0 lượt sử dụng** `Mapster` - mọi truy vấn đọc đều viết projection `Select(...)` trực tiếp sang DTO và mọi command map tường minh để EF Core sinh câu SQL gọn nhất và đảm bảo kiểm tra kiểu lúc biên dịch.

**Quyết định (GĐ 19.6).** Gỡ bỏ hoàn toàn gói `Mapster` khỏi `Directory.Packages.props` và `VinaExam.Application.csproj`. Tiếp tục dùng projection LINQ `Select` + constructor DTO tường minh.

**Đánh đổi.** Viết thêm vài dòng gán trường khi thêm DTO mới; đổi lại giảm phụ thuộc thừa, không có lỗi reflection lúc runtime, kiểm soát tuyệt đối các cột SQL được SELECT và dễ giải thích khi phỏng vấn.

## ADR-005: ~~SQL Server~~ → Chuyển hoàn toàn sang PostgreSQL 16 / Npgsql 8 (Superseded ở GĐ 17a)

**Bối cảnh.** Giai đoạn 0 khởi tạo trên SQL Server nhưng thiết kế EF Core độc lập provider để sẵn sàng chuyển sang hosting PostgreSQL miễn phí (Supabase/Neon). Đến GĐ 17a, dự án đã chuyển hoàn toàn sang **PostgreSQL 16 (Npgsql 8.0.11)** và GĐ 19.1 đã đồng bộ toàn bộ Docker Compose, `appsettings.Development.json`, CI và Testcontainers sang `postgres:16-alpine`.

**Quyết định hiện hành.**
- Dùng duy nhất `Npgsql.EntityFrameworkCore.PostgreSQL` (`UseNpgsql`) trong `Infrastructure/DependencyInjection.cs`.
- Concurrency token dùng system column `xmin` của PostgreSQL (`uint Version` + `.IsRowVersion()`).
- Toàn bộ timestamp UTC được chuẩn hóa bằng `UtcDateTimeOffsetConverter` trong `AppDbContext.ConfigureConventions`.
- Chi tiết cấu hình Supabase Transaction Pooler (`6543`) vs Session/Direct (`5432`) xem trong [`docs/DEPLOYMENT.md`](DEPLOYMENT.md).

## ADR-006: `TimeProvider` thay vì `DateTime.UtcNow`

**Bối cảnh.** Hệ thống thi phụ thuộc nặng vào thời gian (`ExpiresAt`, grace period, auto-submit). Code gọi trực tiếp `DateTime.UtcNow` không test được.

**Quyết định.** Dùng `TimeProvider` có sẵn trong .NET 8 (đăng ký `TimeProvider.System`). Test dùng `FakeTimeProvider` để "đóng băng" hoặc "tua nhanh" thời gian. Không tự tạo interface `IDateTimeProvider` vì framework đã có chuẩn.

## ADR-007: Migration tự động ở Dev, tách bước ở Production

**Quyết định.** Cờ `Database:ApplyMigrationsOnStartup` = `true` chỉ trong `appsettings.Development.json`. Production dùng **EF Core migration bundle** chạy như một bước deploy riêng.

**Lý do.** Ở production, nhiều instance khởi động cùng lúc sẽ tranh nhau migrate; migration lỗi làm app không khởi động được; tài khoản DB của app không nên có quyền DDL.

## ADR-008: Controllers thay vì Minimal APIs

**Quyết định.** Dùng Controllers. Phổ biến nhất trong doanh nghiệp VN, hỗ trợ sẵn filter, model binding, API versioning, XML doc cho Swagger. Minimal APIs gọn hơn nhưng với ~50+ endpoint thì controller tổ chức rõ ràng hơn.

## ADR-009: Ảnh runtime chiseled, non-root

**Quyết định.** Runtime `aspnet:8.0-jammy-chiseled-extra`: không shell, không package manager (bề mặt tấn công nhỏ, ~110 MB), mặc định user non-root `app` (UID 1654). Biến thể `-extra` có ICU + tzdata (cần cho định dạng tiếng Việt và múi giờ `Asia/Ho_Chi_Minh`).

**Đánh đổi.** Không có `curl` trong container ⇒ không dùng `HEALTHCHECK` kiểu `curl` trong Dockerfile; healthcheck do orchestrator gọi HTTP `/health/live`, `/health/ready`. Không `docker exec ... bash` để debug được (dùng log).

## ADR-010: Central Package Management, analyzers, warnings-as-errors ở CI

**Quyết định.** Mọi version NuGet nằm trong `Directory.Packages.props`. Bật .NET analyzers (`AnalysisMode=Recommended`) + code style từ `.editorconfig`. `TreatWarningsAsErrors` chỉ bật khi `CI=true` để local không bị chặn khi đang code dở, nhưng code vào `main` luôn sạch cảnh báo.

Thư viện bị pin vì license: **MediatR 12.x**, **FluentAssertions 7.x** (v8 thương mại).

## ADR-011: `IAppDbContext` thay vì Generic Repository

**Bối cảnh.** EF Core `DbContext` vốn đã là Unit of Work và `DbSet<T>` vốn đã là Repository. Bọc thêm `IRepository<T>` + `IUnitOfWork` thường làm mất sức mạnh của LINQ projection (`Select` chỉ lấy cột cần), tăng boilerplate mà không mang lại khả năng đổi ORM thực tế.

**Quyết định.** `Application` khai báo `IAppDbContext` (chứa `DbSet<T>` và `SaveChangesAsync`), `AppDbContext` ở `Infrastructure` implement trực tiếp. Nếu sau này có truy vấn phức tạp/raw SQL (ví dụ thống kê GĐ4), sẽ tạo read-store/query interface riêng cho nghiệp vụ đó.

## ADR-012: Refresh Token Rotation + Family Reuse Detection

**Bối cảnh.** JWT access token ngắn hạn (15-30 phút) nên cần refresh token lưu DB để duy trì phiên. Nếu refresh token bị đánh cắp, kẻ tấn công có thể dùng lại để lấy access token mới.

**Quyết định.**
- Chỉ lưu **SHA-256 hash** của refresh token trong DB (lộ DB cũng không tạo được request refresh).
- Mỗi lần gọi `/auth/refresh`: token cũ bị thu hồi (`RevokedAt`, `ReplacedByTokenHash`) và cấp token mới trong cùng `FamilyId`.
- Nếu một token **đã bị thu hồi** bị gửi lên lần nữa → hệ thống coi là dấu hiệu bị đánh cắp, lập tức thu hồi **toàn bộ token đang hoạt động** cùng `FamilyId` và ghi `AuditLog` (`TokenReuseDetected`).

## ADR-013: Tự động ghi `AuditLog` qua `SaveChangesInterceptor`

**Bối cảnh.** Cần biết ai sửa dữ liệu nhạy cảm, lúc nào, giá trị trước/sau là gì - mà không phải lặp code ghi log ở từng handler.

**Quyết định.** Dùng EF Core `AuditableEntityInterceptor` tự động: (1) điền `CreatedAt`/`CreatedBy`/`UpdatedAt`/`UpdatedBy`, (2) biến `Delete` trên `ISoftDeletable` thành soft delete (`IsDeleted = true`), (3) với entity đánh dấu `IAuditLogged`, chụp JSON `OldValues`/`NewValues` vào `AuditLogs` trong cùng transaction. Thuộc tính nhạy cảm như `PasswordHash` được gắn `[AuditMasked]` để luôn ghi `***`.

## ADR-014: Sinh đề theo ma trận bằng Fisher-Yates có Seed + Storage Strategy

**Bối cảnh.** Mỗi học sinh cần nhận một đề ngẫu nhiên đúng tỉ lệ `(Topic, Difficulty)` theo ma trận và đảo thứ tự câu/đáp án, nhưng vẫn phải tái hiện lại chính xác đề đó khi cần phúc khảo hoặc tiếp tục làm bài. Ảnh đính kèm câu hỏi cần chạy được hoàn toàn offline ở local (Docker) nhưng đổi sang Cloudinary không sửa code nghiệp vụ.

**Quyết định.**
- `ExamPaperGenerator` là **Pure Domain Service** (không phụ thuộc DB/EF): sắp xếp cố định `matrixRules`, tập câu hỏi theo `(Id, Content)` và đáp án theo `(DisplayOrder, Id)` trước khi xáo trộn bằng **Fisher-Yates** với `Random(seed)`. Cùng `seed` luôn cho ra đúng một đề và đúng thứ tự đáp án bất kể thứ tự dòng SQL trả về.
- `IFileStorageService` áp dụng Strategy pattern: `Storage:Provider = Local` dùng `LocalFileStorageService` (lưu file cục bộ), `Storage:Provider = Cloudinary` dùng `CloudinaryFileStorageService`.
- Import câu hỏi từ `.xlsx` (ClosedXML) và `.csv` chạy **atomic**: validate toàn bộ dòng trước, nếu có lỗi trả danh sách lỗi theo số dòng mà không ghi dở dang vào DB.

## ADR-015: An toàn đồng thời khi làm/nộp bài (`ActiveSlot` + PostgreSQL `xmin`)

**Bối cảnh.** Hai tình huống tranh chấp (race condition) dễ gây bug nặng nhất trong hệ thống thi online: (1) học sinh bấm "Bắt đầu thi" 2 lần cùng lúc sinh ra 2 bài thi song song; (2) 200 học sinh nộp cùng lúc hoặc học sinh bấm nộp trùng lúc `AutoSubmitExpiredAttemptsWorker` chạy gây chấm trùng hoặc lỗi 500.

**Quyết định.**
- **1 attempt `InProgress` duy nhất (độc lập DB provider)**: Thay vì dùng filtered unique index đặc thù T-SQL (`WHERE Status = 'InProgress'`), `ExamAttempt` có cột `ActiveSlot` (`Guid.Empty` khi `InProgress`, đổi thành `Id` khi đã nộp) + `UNIQUE INDEX (TenantId, ExamId, StudentId, ActiveSlot)`. Nếu 2 request `start` va nhau, request thứ 2 bắt `DbUpdateException` và trả về attempt đang chạy.
- **Nộp bài idempotent + Optimistic Concurrency (`xmin`)**: `ExamAttempt` dùng `uint Version` ánh xạ tới system column `xmin` của PostgreSQL qua `.IsRowVersion()`. Nếu request nộp bài đã thấy `IsFinished == true` thì trả ngay kết quả cũ; nếu 2 request cùng chấm đồng thời, PostgreSQL chỉ cho 1 request update thành công, request còn lại bắt `DbUpdateConcurrencyException`, xóa change tracker và đọc lại kết quả đã lưu trả HTTP 200 (vẫn tuân thủ `Exam.ResultPolicy` & `ShowCorrectAnswers` từ GĐ 19.2d).
- **Chấm điểm một phần `MultipleChoice`**: `netCorrect = correctSelected - wrongSelected`; điểm = `Points * (netCorrect / totalCorrect)` nếu `netCorrect > 0`, ngược lại `0`. Công bằng cho người biết một phần và chặn hành vi tích chọn tất cả đáp án.

## ADR-016: Sổ cái học phí bất biến (Append-only Ledger) & SePay Idempotency

**Bối cảnh.** Dữ liệu tài chính không được phép sửa đè hoặc xóa để tránh thất thoát/sai lệch đối soát. Webhook ngân hàng (SePay) có thể gửi lại nhiều lần cùng một giao dịch khi mạng chập chờn.

**Quyết định.**
- Mọi biến động tiền (`Charge`, `Discount`, `Payment`, `Refund`) đều ghi thành dòng mới trong `LedgerEntries` (append-only). `AuditableEntityInterceptor` chặn cứng mọi thao tác `Modified`/`Deleted` lên `LedgerEntry`.
- `LedgerEntry.IdempotencyKey` có composite `UNIQUE INDEX (TenantId, IdempotencyKey)` (ví dụ `SEPAY-<RefCode>`). Nếu webhook SePay gọi trùng 2 lần (kể cả đồng thời), hệ thống chỉ ghi tiền đúng 1 lần và trả HTTP 200 idempotent.
- Xác thực webhook dùng `CryptographicOperations.FixedTimeEquals` trên header `Authorization: Apikey <secret>` để tránh timing attack. Email biên lai gửi best-effort qua `IEmailSender` (MailKit trỏ vào Mailpit ở local).

## ADR-017: Design System tối giản kiểu Google & Đa ngôn ngữ `react-i18next` (`/:lang/...`)

**Bối cảnh.** Giao diện ban đầu (GĐ7) dùng màu `indigo`/`slate` rải rác, thiếu component chuẩn, thiếu dark mode, còn các nút mock demo (`DEMO_ACCOUNTS`, nút mô phỏng SePay) và hardcode toàn bộ chuỗi tiếng Việt. Cần chuẩn hóa giao diện production tối giản, nhất quán, hỗ trợ đa ngôn ngữ `vi`/`en` qua URL (`/vi/...`, `/en/...`).

**Quyết định.**
- **Design Tokens qua CSS Variables + Tailwind:** Định nghĩa tập token nền tảng (`--bg`, `--surface`, `--border`, `--text`, `--primary` đen `#202124`) và màu ngữ nghĩa (`--success`, `--warning`, `--danger`, `--info`) cho cả Light/Dark mode (`.dark` kết hợp `prefers-color-scheme`). Không dùng gradient hay đổ bóng nặng; bóng chỉ áp dụng cho popover/dialog.
- **Radix UI Primitives + `lucide-react`:** Xây dựng `web/src/components/ui/` dùng Radix UI cho các thành phần tương tác phức tạp (Dialog, Drawer, Select, DropdownMenu, Tabs, Tooltip, Switch, Checkbox, RadioGroup) để đạt sẵn accessibility (keyboard navigation, focus trap, ARIA) mà không kéo theo CSS framework cồng kềnh. Trang `/design-system` chỉ được mount khi `import.meta.env.DEV === true`.
- **Đa ngôn ngữ với `react-i18next` & URL Prefix `/:lang/...`:** Lưu từ điển tập trung tại `web/src/messages/vi.json` và `web/src/messages/en.json`. `LocaleWrapper` đồng bộ `:lang` giữa URL, `i18n.language`, `document.documentElement.lang` và `localStorage`; mọi đường dẫn cũ không có prefix (ví dụ `/student/exams`) tự động chuyển hướng sang `/vi/student/exams` để giữ tương thích ngược 100%.

**Đánh đổi.** Thêm một lớp bọc route `/:lang` nên các liên kết nội bộ dùng helper `useLocale().to(...)`. Đổi lại URL rõ ràng, chia sẻ link giữ đúng ngôn ngữ và sẵn sàng cho SEO/đa khu vực.

## ADR-018: Transactional Outbox cho Email, Thông báo Polling 30s & Ranh giới `.env` Frontend

**Bối cảnh.** Chức năng Quên mật khẩu và Thông báo cần gửi email đáng tin cậy qua Mailpit/SMTP mà không làm chậm hoặc gây lỗi transaction chính; đồng thời cần hiển thị thông báo in-app ở top bar mà không over-engineer.

**Quyết định.**
- **Transactional Outbox (`OutboxMessages` + `OutboxEmailWorker`):** Thay vì gọi SMTP trực tiếp trong HTTP request handler, handler lưu `OutboxMessage` trong cùng transaction DB với thay đổi nghiệp vụ. `OutboxEmailWorker` (`BackgroundService`) quét định kỳ mỗi 10 giây, gửi qua `IEmailSender` và retry tối đa 5 lần nếu SMTP tạm thời gián đoạn.
- **Thông báo Polling 30s thay vì SignalR/SSE:** Ở quy mô trung tâm đào tạo, polling `GET /api/v1/notifications` mỗi 30 giây qua TanStack Query (`refetchInterval: 30000`) đơn giản, stateless, không cần sticky session hay Redis backplane khi scale ngang API. Khi cần real-time dưới 1 giây có thể bổ sung SSE sau.
- **Password Reset Token chỉ lưu SHA-256 hash:** Áp dụng cùng nguyên tắc với `RefreshToken` (ADR-012) - token gốc gửi qua email, DB chỉ giữ hash + hạn 30 phút, dùng 1 lần và thu hồi toàn bộ refresh token đang hoạt động sau khi đặt lại mật khẩu; `POST /auth/forgot-password` luôn trả 204 để chống dò email (email enumeration).
- **Ranh giới bảo mật `.env` Frontend:** Mọi API key/secret (`SePay`, `SMTP`, `Cloudinary`, `JWT`, `PostgreSQL`, `Ai__ApiKey`) chỉ tồn tại ở backend (`D:\VinaExam\.env`). `web/.env.example` chỉ chứa cấu hình công khai (`VITE_API_BASE_URL`, `VITE_OFFICE_*`, `VITE_LEGAL_ENTITY_*` - 12 biến công khai) vì Vite nhúng mọi biến `VITE_*` thẳng vào JS bundle trình duyệt.

## ADR-019: Strategy Pattern cho Chấm điểm 7 Loại Câu hỏi (`IQuestionGradingStrategy`)

**Bối cảnh.** Hệ thống cần mở rộng từ 2 loại câu hỏi trắc nghiệm sang 7 loại (`SingleChoice`, `MultipleChoice`, `TrueFalse`, `FillInTheBlank`, `Essay`, `Matching`, `Ordering`), hỗ trợ điểm âm tùy chọn và chấm tay cho tự luận mà không biến `ExamGrader` thành một khối `switch/if-else` phình to khó bảo trì.

**Quyết định.**
- Định nghĩa `IQuestionGradingStrategy` trong tầng `Domain` với `SupportedType` và `Grade(GradableQuestion, SubmittedAnswerPayload, wrongPenaltyRatio)`. Mỗi loại câu hỏi là một class strategy riêng biệt, thuần túy (pure domain logic, không phụ thuộc DB/EF).
- `ExamGrader` tra cứu strategy theo `Dictionary<QuestionType, IQuestionGradingStrategy>`, áp dụng điểm âm tùy chọn và kẹp tổng điểm tối thiểu `0`. Overload cũ `Grade(questions, selectedAnswers)` được giữ nguyên để đảm bảo tương thích ngược 100%.
- `FillInTheBlankGradingStrategy` chuẩn hóa chuỗi bằng Unicode `FormD` để bỏ dấu tiếng Việt (kể cả `đ`/`Đ`) khi bật chế độ không phân biệt hoa thường/dấu.
- `ExamAccommodation` tách thành bảng riêng `(ExamId, StudentId)` có unique index để cấp thêm thời gian/số lượt thi cho học sinh đặc biệt mà không làm phình bảng `Exams`.

## ADR-020: Item Analysis (27% Upper/Lower), Weighted Suspicion Score & Audited Grade Appeals

**Bối cảnh.** Giáo viên cần đánh giá chất lượng câu hỏi (không chỉ tỉ lệ đúng đơn thuần), chấm tự luận an toàn, xử lý phúc khảo có dấu vết kiểm toán và ưu tiên xem xét các bài thi đáng ngờ nhất.

**Quyết định.**
- **Item Analysis (`ItemAnalysisCalculator`):** Dùng chuẩn trắc nghiệm học (Kelley 27%): Độ khó $p = \frac{\text{số đúng}}{N}$, Độ phân biệt $D = p_{\text{top }27\%} - p_{\text{bottom }27\%}$. Câu hỏi có $D < 0.15$ (không phân loại được học sinh giỏi/yếu) hoặc $p < 0.25$ / $p > 0.90$ tự động gắn cờ `ShouldReview`.
- **Weighted Suspicion Score:** Mỗi sự kiện chống gian lận có trọng số riêng (`ConcurrentSession` +40, `DeviceOrIpChanged` +30, `CopyPasteAttempt` +20, `TabSwitch` +15, `FullscreenExit` +15, `WindowBlur` +10, `RightClick`/`WindowResize` +5) thay vì đếm cào bằng, giúp giáo viên sắp xếp ưu tiên bài rủi ro cao nhất.
- **Chấm tay & Phúc khảo:** Mọi cập nhật điểm tự luận và quyết định phúc khảo đều chạy trong cùng transaction tính lại `ExamAttempt.Score`, ghi `AuditLog` và tạo `Notification` cho học sinh.

## ADR-021: Sổ điểm Tổng hợp (Gradebook) & Xuất lịch iCal (`.ics`)

**Bối cảnh.** Một hệ thống LMS cần gộp nhiều nguồn điểm (chuyên cần, bài tập, bài thi, điểm quá trình) thành điểm tổng kết minh bạch theo trọng số từng lớp và cho phép người dùng đồng bộ lịch học vào Google/Apple Calendar.

**Quyết định.**
- **Gradebook On-Read Aggregation (`GradebookCalculator`):** Thay vì đồng bộ/nhân bản điểm tổng kết vào cột cache dễ lệch khi giáo viên sửa điểm thành phần, sổ điểm tổng hợp chuẩn hóa 4 thành phần về thang `0-10` và nhân trọng số cấu hình trong `GradebookWeightConfigs` (bắt buộc tổng bằng 100%).
- **RFC 5545 iCalendar (`.ics`):** Sinh trực tiếp chuỗi chuẩn `VCALENDAR` / `VEVENT` (UTC `DTSTART`/`DTEND`) không cần thư viện ngoài, tương thích Google Calendar, Outlook và Apple Calendar.

## ADR-022: Kế hoạch Trả góp, Worker Quá hạn Idempotent & Quy trình Duyệt Hoàn tiền

**Bối cảnh.** Trung tâm cần hỗ trợ đóng học phí nhiều đợt (trả góp), tự động đánh dấu quá hạn + gửi nhắc nhở, xem báo cáo doanh thu/công nợ và kiểm soát duyệt hoàn tiền mà vẫn giữ nguyên nguyên tắc sổ cái bất biến (ADR-016).

**Quyết định.**
- **Exact-Sum Installment Split (`InvoiceInstallment.GeneratePlan`):** Làm tròn xuống mỗi kỳ và cộng phần dư vào kỳ cuối để `SUM(Installments) == BalanceDue` chính xác tuyệt đối đến từng đồng VND.
- **Idempotent Overdue Worker (`OverdueInvoiceReminderWorker`):** Quét định kỳ 15 phút, đánh dấu hóa đơn/kỳ trả góp quá hạn, tạo `Notification` và đẩy email nhắc hạn qua `OutboxMessages`. Cờ `ReminderSentAt` đảm bảo mỗi kỳ quá hạn không gửi trùng email.
- **Two-Step Refund Approval (`RefundApprovalRequest`):** Khi Admin duyệt hoàn tiền, hệ thống gọi `Invoice.RecordRefund(...)` ghi thêm dòng `Refund` mới vào `LedgerEntries` trong cùng transaction, không bao giờ sửa hay xóa dòng thanh toán cũ.
- **Biên lai PDF phía Client (`window.print()` + `@media print`):** Tạo bản in/lưu PDF sắc nét trực tiếp từ layout hóa đơn thật mà không kéo thêm thư viện render PDF nặng ở backend.

## ADR-023: Kiến trúc Multi-Tenant Shared-DB + `TenantId`, Global Query Filter, SuperAdmin & Background Jobs

**Bối cảnh.** VinaExam chuyển sang mô hình SaaS cho nhiều trung tâm/trường thuê lại trên cùng hạ tầng (bao gồm môi trường free-tier PostgreSQL như Neon.tech / Supabase và Docker Compose 1 lệnh), nhưng phải đảm bảo cô lập dữ liệu tuyệt đối giữa các tenant, giữ nguyên toàn bộ dữ liệu/chức năng cũ, và không làm suy giảm đáng kể hiệu năng truy vấn.

**Quyết định.**
- **Shared Database, Shared Schema + Cột `TenantId` (Denormalized):** Mọi bảng nghiệp vụ (kể cả bảng con bị truy vấn trực tiếp qua `DbSet<T>`) đều có cột `TenantId` làm cột dẫn đầu trong các composite/unique index. 5 bảng có thể tồn tại ở cấp nền tảng (`Users`, `RefreshTokens`, `PasswordResetTokens`, `AuditLogs`, `OutboxMessages`) dùng `Guid? TenantId` (`IOptionalTenantEntity`); **37** bảng thuần tenant dùng `Guid TenantId` (`ITenantEntity`); **6** bảng toàn cục (`Tenants`, `Plans`, `PlatformSubscriptionInvoices`, `TenantSignupRequests`, `TenantSignupStatusHistories`, `DataProtectionKeys`) - tổng **48** `DbSet<T>`.
- **Kết hợp Global Query Filter (`IsDeleted` + `TenantId`) & Interceptor:** EF Core 8 chỉ cho phép 1 `HasQueryFilter` mỗi entity nên `AppDbContext` gộp cả 2 điều kiện vào một biểu thức tham số hóa theo `ITenantContext` (fail-closed: nếu chưa resolve được tenant thì trả 0 dòng). `TenantSaveChangesInterceptor` tự động gán `TenantId` khi `Added` và chặn mọi ghi/sửa/xóa/đổi `TenantId` chéo tenant (kể cả trên `IOptionalTenantEntity`) ở tầng persistence.
- **Tránh bẫy `.IgnoreQueryFilters()`:** Cấm gọi `.IgnoreQueryFilters()` trần trong các handler nghiệp vụ (vì sẽ vô tình tắt luôn lọc tenant); thay bằng extension `IncludeSoftDeletedForTenant(tenantContext)` và bảo vệ bằng **Architecture Test tự động** trong `TenancyArchitectureTests` (`EveryNonGlobalEntity_ShouldImplementTenancyInterface_AndHaveTenantQueryFilter` + `ApplicationHandlers_ShouldNotCallRawIgnoreQueryFilters_OutsideSafeHelper`).
- **Trùng Email giữa các Tenant & Bẫy `NULL` của PostgreSQL:** Dùng **2 partial unique index** trên `Users`: `(TenantId, NormalizedEmail) WHERE "TenantId" IS NOT NULL` và `(NormalizedEmail) WHERE "TenantId" IS NULL` (chặn 2 SuperAdmin trùng email). Tenant khi đăng nhập được resolve từ subdomain hoặc `/t/{slug}` / `X-Tenant-Slug` (mặc định `default`); sau khi đăng nhập, `TenantId` chỉ lấy từ signed JWT claim `tenant_id`.
- **SuperAdmin & Background Jobs:** `SuperAdmin` nằm ngoài mọi tenant (`TenantId == null`), chỉ bypass filter trong `using (tenantContext.BeginBypassScope("reason"))` tường minh có log. 5 `BackgroundService` (`AutoSubmitExpiredAttemptsWorker`, `OverdueInvoiceReminderWorker`, `OutboxEmailWorker`, `ExpiredRegistrationCleanupWorker`, `TenantSignupLifecycleWorker`) tách scope rõ ràng cho từng tenant `Active`, bỏ qua tenant `Suspended`, và đều báo heartbeat về `WorkerHeartbeatRegistry`.

**Đánh đổi.**
- *So với Database-per-Tenant:* Tiết kiệm chi phí hạ tầng, migration 1 lần cho toàn nền tảng, chạy mượt với 1 DB PostgreSQL free-tier và `docker compose up`. Đánh đổi là cô lập ở tầng logic ứng dụng (phải có test cô lập + architecture test bắt buộc làm lưới an toàn thay cho cô lập vật lý; nếu sau này cần mức cô lập cao hơn có thể bật thêm PostgreSQL Row-Level Security trên chính cột `TenantId` đã có).

## ADR-024: Đăng ký Trung tâm (`/signup`) - Xác thực Email trước khi Duyệt & Khởi tạo Tenant trong 1 Transaction

**Bối cảnh.** Cho phép trung tâm/trường học mới tự nộp đơn đăng ký thuê hệ thống công khai tại `/signup` mà không bị spam hàng chờ SuperAdmin, không lộ mật khẩu sớm, và không bao giờ sinh ra "tenant mồ côi" (có `Tenant` nhưng thiếu Admin/cấu hình mẫu) nếu xảy ra lỗi giữa chừng.

**Quyết định.**
- **Xác thực email trước khi vào hàng chờ SuperAdmin:** Đơn mới ở trạng thái `PendingEmailVerification` (token 1 lần SHA-256 hạn 24h, resend tối đa 3 lần) và **chưa thông báo cho SuperAdmin**. Chỉ sau khi xác thực email thành công mới chuyển `PendingApproval` (hoặc tự duyệt sang `Approved` nếu `TenantSignup:AutoApprove=true`), giúp lọc toàn bộ bot/email giả ngay từ cổng ngoài. Không thu thập mật khẩu ở bước đăng ký - đại diện tự đặt mật khẩu qua thư mời dùng 1 lần sau khi được duyệt.
- **Khởi tạo nguyên tử trong 1 Transaction (`ProvisionApprovedTenantAsync`):** Khi SuperAdmin duyệt, trong **duy nhất 1 `SaveChangesAsync()`** hệ thống tạo `Tenant` (kèm gói `Trial`/`Standard`), tạo `TenantInvitation` cho Admin đầu tiên, seed sẵn `Subject`/`Course` mẫu, đẩy email lời mời vào `OutboxMessages`, ghi `TenantSignupStatusHistory` & `AuditLog`, và cập nhật `TenantSignupRequest.Status = Approved` có bảo vệ `xmin` Optimistic Concurrency. Nếu 2 SuperAdmin bấm duyệt đồng thời, yêu cầu thứ 2 nhận `409 Conflict` và tuyệt đối không tạo 2 tenant trùng.
- **Đánh đổi:** Người đại diện cần thêm 1 bước click xác thực email trước khi đơn vào hàng chờ; đổi lại hàng chờ SuperAdmin sạch rác và dữ liệu khởi tạo tenant luôn nhất quán tuyệt đối (ACID).

## ADR-025: SaaS Plans, Entitlements, Narrow-Zone Locking, Platform Billing & Real AI Wrapper (GĐ 18)

**Bối cảnh.** Để vận hành SaaS thương mại cho các trung tâm thật (Free Trial 7 ngày → Pro → Max), hệ thống cần tách bạch thu tiền nền tảng khỏi học phí từng trung tâm, xử lý trung tâm hết hạn một cách nhân văn (không mất dữ liệu, Admin vẫn nâng cấp và xuất dữ liệu được), và cung cấp trợ lý AI thật không bị khóa vào một nhà cung cấp LLM duy nhất.

**Quyết định.**
- **Catalog `Plans` + `IEntitlementService`:** Lưu hạn mức (`MaxUsers`, `MaxStorageBytes`, `AiMonthlyRequests`) và cờ tính năng (`FeaturesCsv`) trong DB PostgreSQL (`GET /api/v1/plans` là nguồn sự thật duy nhất cho cả Landing Page lẫn màn hình nâng cấp).
- **Narrow-Zone `TenantStatus.Locked`:** Khi hết hạn dùng thử/gói cước, `TenantSignupLifecycleWorker` chuyển trạng thái sang `Locked` (không phải `Suspended`), chỉ thu hồi refresh token của non-Admin; `TenantLockEnforcementMiddleware` giữ quyền cho Admin trung tâm truy cập narrow zone (billing, entitlements, settings, auth, và `GET` export `/report/csv`, `/gradebook/csv`, `/ical`) trong suốt 30 ngày lưu giữ trước khi chuyển `Suspended`.
- **Tách luồng thanh toán Platform (`SUB...`) vs Tenant (`VEX...`):** `PlatformSubscriptionInvoices` dùng mã `SUB...` + webhook `/api/v1/webhooks/sepay/platform` + partial unique `IdempotencyKey` (`PLAT-SEPAY-{id}`), bảo đảm không bao giờ đối soát nhầm với hóa đơn học phí.
- **Multi-Provider AI Wrapper (`ConfigurableAiProvider`):** Đọc `AiOptions` động qua `IOptionsMonitor<AiOptions>` hỗ trợ cả `OpenAiCompatible` (OpenRouter/Groq/OpenAI/Ollama) và `Gemini` (header `x-goog-api-key`), giới hạn gói Max + 500 lượt/tháng theo `TenantAiUsages` (lỗi upstream không trừ quota).

**Đánh đổi.** Quản lý thêm trạng thái `Locked` song song `Suspended` làm middleware phức tạp hơn một chút; đổi lại trải nghiệm gia hạn mượt và tránh rủi ro pháp lý khi khách muốn xuất dữ liệu CSV/iCal sau khi hết gói.

## ADR-026: 11 Rate-Limit Policies, `UseForwardedHeaders`, Data Protection DB Key Ring & Lightweight Observability (GĐ 19)

**Bối cảnh.** Ở mức vận hành thật sau reverse proxy (Render/Nginx) cho 50-100 người dùng: (1) thiếu `UseForwardedHeaders` khiến mọi request dùng chung 1 IP của proxy; (2) 144/154 endpoint chưa có rate limit và `UseRateLimiter()` chạy trước Auth nên không thể partition theo `userId`/`tenantId`; (3) `AddDataProtection()` mặc định lưu key trên ổ đĩa tạm của container khiến restart làm hỏng giải mã `SePayApiKeyEncrypted`; (4) cần chẩn đoán lỗi/request chậm/worker chết mà không dựng hạ tầng nặng (Prometheus/Grafana/Jaeger).

**Quyết định.**
- **Trusted-Proxy `UseForwardedHeaders`:** Đặt đầu pipeline, chỉ tin `KnownProxies`/`KnownNetworks` đã validate lúc khởi động (mặc định loopback; cờ opt-in `TrustAllProxies` chỉ dành cho PaaS proxy như Render). Chặn hoàn toàn giả mạo `X-Forwarded-For` từ nguồn không tin cậy.
- **11 Rate-Limit Policies đặt SAU `UseAuthentication()` & `TenantResolutionMiddleware`:** Dùng đúng thuật toán theo đặc thù nghiệp vụ (Fixed Window cho `auth`/`registration`/`exam-start-submit`/`upload`/`webhook`, Sliding Window cho `public-form`/`ai`, Token Bucket cho `api-default`/`exam-autosave`/`live-monitor`, Concurrency Limiter cho `heavy-export`) + Outbound Token Bucket trong `OutboxEmailWorker` + test kiến trúc `RateLimitingArchitectureTests` fail CI nếu có endpoint nào bị bỏ sót.
- **PostgreSQL Data Protection Key Ring:** `AddDataProtection().SetApplicationName("VinaExam").PersistKeysToDbContext<AppDbContext>()` (bảng `DataProtectionKeys`, migration additive) đảm bảo bí mật mã hóa sống sót qua container restart và chạy nhiều instance.
- **Quan sát nhẹ & Nén phản hồi:** `CorrelationIdMiddleware` chuẩn hóa `X-Request-Id` nối thẳng vào Serilog `LogContext` + `ProblemDetails.traceId` + `AuditLogs`; `SlowQueryLoggingInterceptor` cảnh báo SQL chậm không lộ tham số; `WorkerHeartbeatHealthCheck` kiểm tra 5 worker trên `/health/ready` (ẩn chi tiết nếu thiếu `X-Diagnostics-Key`); `System.Diagnostics.Metrics` + `GET /api/v1/system/metrics`; Response Compression Brotli/Gzip (`EnableForHttps = false` mặc định chống BREACH); bảng mã lỗi ổn định `ErrorCodes` (`docs/ERROR-CODES.md`).

**Đánh đổi.** Rate limiter in-memory (`System.Threading.RateLimiting`) hoạt động tối ưu cho mô hình 1 instance API (50-100 người dùng); khi scale lên nhiều instance sau này có thể đổi store sang Redis/distributed limiter mà giữ nguyên hoàn toàn 11 policy và attribute trên controller. Tương tự, `System.Diagnostics.Metrics` dễ gắn OpenTelemetry exporter sau này mà không sửa code nghiệp vụ.

## ADR-027: Multi-Tenant `IMemoryCache` (`ICacheService`) + Post-Commit Interceptor & HTTP `ETag`/`304` (GĐ 20 - B2)

**Bối cảnh.** Trước GĐ 20, mọi HTTP request đã đăng nhập đều bắn tối thiểu 1 truy vấn `SELECT ... FROM "Tenants"` trong `TenantLockEnforcementMiddleware`; các endpoint công khai (`GET /plans`, `GET /tenants/public/{slug}`), danh mục (`GET /subjects`), `EntitlementService` và báo cáo tài chính/thống kê thi bị gọi lặp liên tục dưới tải 100 VU mà không có cache hoặc conditional GET (`304`). Tuy nhiên dự án mục tiêu 50-100 người dùng chạy 1 instance API trên Render (512 MB RAM) và không dựng cụm Redis (theo Nguyên tắc 4).

**Quyết định.**
- **Interface mỏng `ICacheService` + Dedicated Bounded `MemoryCacheService`:** Tạo instance `MemoryCache` riêng có `SizeLimit` (mặc định `10.000` entry, mỗi entry `Size = 1`) để tuyệt đối không đụng với cache nội bộ của EF Core/ASP.NET Core (vốn không đặt `Size`) và tránh OOM trên RAM 512 MB. Interface mỏng cho phép thay bằng Redis / `HybridCache` về sau nếu chạy nhiều instance mà không sửa handler.
- **Khóa luôn mang `TenantId` (`CacheKeys`) & Chống Cache Stampede:** Mọi khóa theo tenant bắt buộc theo dạng `t:{tenantId:N}:<domain>` (chỉ các catalog toàn cục như `g:plans:active`, `g:tenant-slug:{slug}`, `g:tenant-public:{slug}` mang tiền tố `g:`). Dùng mảng cố định 256 `SemaphoreSlim` theo hash khóa (striped single-flight locking) để 32+ request miss đồng thời chỉ thực thi duy nhất 1 truy vấn DB và không rò rỉ bộ nhớ semaphore. Không cache giá trị `null` (tránh negative caching gây trễ khi trung tâm mới đăng ký).
- **Vô hiệu hóa hai lớp (Explicit + `CacheInvalidationSaveChangesInterceptor`):** Ngoài gọi rõ trong handler, interceptor EF Core chỉ xóa cache trong `SavedChangesAsync` (sau khi transaction commit thành công, tránh xóa nhầm nếu rollback) cho mọi thay đổi trên `Tenant`, `Plan`, `Subject`, `Topic`, `Invoice`, `LedgerEntry`.
- **Weak HTTP `ETag` + `If-None-Match` (`304 Not Modified`):** Filter `[ConditionalETag]` sinh weak ETag `W/"<sha256-16bytes>"` theo RFC 9110 trên các endpoint GET lớn/thống kê/danh mục - dùng weak validator để tương thích hoàn toàn với nén Brotli/Gzip (`UseResponseCompression`).

**Đánh đổi.** Khi chạy 2 instance API mà chưa thay `ICacheService` bằng Redis, cache mỗi instance có độ trễ nhất quán tối đa bằng TTL (30-60s cho trạng thái khóa/entitlements, 5 phút cho danh mục). Với quy mô hiện tại 1 instance Render, đánh đổi này đổi lại độ trễ gần bằng 0 ms và chi phí hạ tầng \$0.

## ADR-028: 39 Composite/Partial Indexes, Tách Truy vấn Chống Cartesian Explosion, Keyset Pagination, Bulk `ExecuteUpdateAsync` & Giới hạn Pool Npgsql (GĐ 20 - B3)

**Bối cảnh.** Khảo sát `AUDIT-V2` và benchmark Baseline k6 trước GĐ 20 chỉ ra 5 nút thắt cốt lõi: (1) 5 truy vấn `.Include()` nhiều collection gây tích Đề-các (Cartesian explosion) đẩy `submit` p95 lên `3.79s` dưới 200 VU; (2) 18 nhóm index thiếu khiến PostgreSQL phải `Seq Scan` trên `AttemptAnswers`, `OutboxMessages`, `AuditLogs`, `LedgerEntries`, `ExamAttempts`, `Questions`; (3) Npgsql mặc định `Maximum Pool Size=100` làm cạn toàn bộ `max_connections=100` của PostgreSQL dưới tải 200 VU (`FATAL: sorry, too many clients already`); (4) `TenantSignupLifecycleWorker` dùng `.Take(100)` không `OrderBy` và không lọc hạn gây starvation khi >100 tenant; (5) tìm kiếm `.Contains()` phân biệt hoa/thường trên PostgreSQL và thiếu phân trang keyset cho luồng log/sổ cái lớn.

**Quyết định.**
- **Tách truy vấn & `.AsSplitQuery()` + loại reload thừa:** Sửa toàn bộ 5 truy vấn Cartesian (`GetAttemptResult`, `StartOrResumeAttempt`, `SubmitAttempt`, `SaveAttemptAnswers`, `ManualGradingAndAppeals`); `StartExamAttempt` và `SubmitAttempt` dựng DTO trực tiếp từ dữ liệu đã có trong RAM và dùng `IncludeSoftDeletedForTenant` để không làm mất câu hỏi lịch sử nếu giáo viên xóa mềm câu hỏi.
- **39 Composite/Partial Indexes (Migration additive `AddPhase20PerformanceIndexes`):** Mọi index bảng tenant đặt `TenantId` đứng đầu; tận dụng partial index PostgreSQL (`WHERE "ProcessedAt" IS NULL`, `WHERE "RequiresManualGrading" = true OR "ManuallyGradedAt" IS NOT NULL`, `WHERE "FlaggedForReview" = true OR "SuspiciousEventCount" > 0`, `WHERE "RevokedAt" IS NULL`, `WHERE "IsDeleted" = true/false`) giúp kích thước index cực nhỏ và giữ toàn bộ hot-path ở dạng `Index Scan`.
- **Keyset Pagination + `SortBy` Whitelist + `ExecuteUpdateAsync`:** Bổ sung con trỏ `KeysetCursor` (`(TimestampUtcTicks, Id)` Base64Url) dạng additive cho `AuditLogs`, `PlatformAuditLogs`, `Notifications`, `Invoices`, và endpoint stream mới `GET /api/v1/invoices/ledger` (bỏ `OFFSET` & `COUNT(*)`); dùng `Microsoft.EntityFrameworkCore.Relational` ở tầng `Application` (vẫn tách biệt nhà cung cấp DB) cho `ExecuteUpdateAsync` (đánh dấu đã đọc tất cả, tăng `UsageCount`, thu hồi `RefreshTokens`, dọn đăng ký quá hạn); giới hạn `DatabaseOptions.MaxPoolSize = 25`, `ConnectionIdleLifetimeSeconds = 60` và cờ `UseTransactionPooler` cho Supabase cổng 6543.
- **Kiểm soát hồi quy tự động:** Thêm `SqlCommandCounterInterceptor` trong `IntegrationTests` (bật `TestServer.PreserveExecutionContext = true`) để fail CI ngay nếu bất kỳ endpoint nóng nào phát sinh N+1.

**Đánh đổi.** 39 index mới làm tăng nhẹ chi phí ghi (`INSERT`/`UPDATE`) và dung lượng đĩa ~10-15%; tuy nhiên phần lớn là partial index rất nhỏ (chỉ chứa 0.5-1% số dòng) và hệ thống mang đặc thù đọc/lọc nặng nên lợi ích đọc & ổn định p95 vượt xa chi phí ghi.

## ADR-029: Bất biến Phiên bản Câu hỏi (`QuestionVersion`), Chấm lại Theo lô Idempotent (`RegradeRun`) & Nhắc lịch Thi Idempotent (`ExamReminderDispatch`) (GĐ 21 - A1 + A2)

**Bối cảnh.** Trong vận hành thực tế trung tâm/trường học, có 3 rủi ro nghiêm trọng nếu không thiết kế kỹ: (1) giáo viên sửa câu hỏi đang có trong bài thi cũ làm xóa cứng `QuestionOptions` (lỗi đã ghi nhận ở `AUDIT-V2`) khiến kết quả bài thi lịch sử bị mất đáp án/lệch đề; (2) giáo viên phát hiện đáp án sai sau khi hàng chục/hàng trăm học sinh đã nộp bài và cần chấm lại toàn bộ mà không gây race condition hoặc gửi trùng thông báo nếu bấm hai lần; (3) worker gửi nhắc lịch thi 24h/1h có thể gửi email trùng nếu chạy lặp hoặc mở rộng lên 2 instance.

**Quyết định.**
- **Immutable `QuestionVersion` + Lazy Backfill:** Mỗi lần tạo hoặc sửa `Question`, hệ thống lưu snapshot JSON đầy đủ (nội dung, giải thích, options + `OptionId` + `IsCorrect`) vào `QuestionVersions`. `AttemptQuestion.QuestionVersionId` trỏ cố định tới phiên bản học sinh đã thấy lúc bắt đầu thi (với dữ liệu cũ trước GĐ 21, `UpdateQuestionCommandHandler` tự động tạo snapshot v1 và backfill `AttemptQuestions` cũ trước khi thay options). Nhờ vậy, sửa câu hỏi v2 không bao giờ làm biến đổi kết quả bài thi v1.
- **Batch Idempotent `RegradeRun` với `xmin` Retry:** `RegradeExamCommandHandler` kiểm tra `IdempotencyKey` (unique index theo tenant) trước khi xử lý; duyệt bài đã nộp theo lô 50 bản ghi, cập nhật điểm câu + tổng điểm dưới cơ chế optimistic concurrency `xmin` (retry tối đa 3 lần khi gặp `DbUpdateConcurrencyException`), ghi nhật ký bất biến `RegradeRun` (có delta điểm trước/sau), gửi `Notification(GradePublished)` chỉ cho học sinh đổi điểm, và invalidate cache thống kê kỳ thi.
- **Idempotent `ExamReminderWorker`:** Bảng `ExamReminderDispatches` đặt unique index `(TenantId, ExamId, StudentId, ReminderKind)` giúp worker an toàn khi chạy lặp và cả khi chạy 2 instance song song.

**Đánh đổi.** Lưu thêm bảng `QuestionVersions` tăng nhẹ dung lượng JSON theo số lần sửa câu hỏi, nhưng mỗi snapshot rất nhỏ (~0.5-1 KB) và tách biệt hoàn toàn lịch sử bài thi khỏi ngân hàng câu hỏi đang biên tập - đơn giản hơn nhiều so với Event Sourcing mà vẫn đảm bảo tính kiểm toán tuyệt đối.

## ADR-030: Sinh Phiếu điểm / Chứng chỉ PDF bằng QuestPDF sau Interface `IPdfDocumentGenerator` (GĐ 22 - A3)

**Bối cảnh.** Giai đoạn 22 cần xuất phiếu điểm / chứng chỉ PDF mang thương hiệu từng trung tâm (tên trung tâm, thông tin thí sinh, điểm số, thang quy đổi, mã xác minh công khai `/verify/{code}`) chạy mượt trên Linux container (Render) không cần cài trình duyệt Chromium nặng RAM (512 MB).

**Kiểm tra điều khoản giấy phép hiện hành (đã xác minh trực tiếp từ `questpdf.com`):**
- **QuestPDF Community License** cho phép sử dụng **miễn phí** cho cá nhân và doanh nghiệp có **doanh thu gộp hàng năm dưới USD \$1,000,000** (tính hợp nhất các pháp nhân cùng quyền kiểm soát), tổ chức từ thiện, cơ sở giáo dục công lập/phi lợi nhuận và dự án mã nguồn mở OSI-approved.
- Không áp dụng cho công ty niêm yết đại chúng hoặc cơ quan nhà nước (trừ cơ sở giáo dục công lập đủ điều kiện). Nếu doanh thu vượt USD \$1,000,000, có **90 ngày chuyển đổi** (tính từ cuối năm tài chính vượt ngưỡng) để mua giấy phép trả phí hoặc ngừng sử dụng mà không bị phạt hồi tố.

**Quyết định.**
- Đặt toàn bộ logic tạo PDF sau abstraction [`IPdfDocumentGenerator`](../src/VinaExam.Application/Common/Interfaces/IPdfDocumentGenerator.cs) ở tầng `Application`; tầng `Infrastructure` cung cấp [`QuestPdfDocumentGenerator`](../src/VinaExam.Infrastructure/Pdf/QuestPdfDocumentGenerator.cs) cấu hình `QuestPDF.Settings.License = LicenseType.Community`.
- Thiết kế layout thuần vector + font mặc định sạch sẽ, không phụ thuộc headless browser hay binary ngoài container.

**Phương án dự phòng (Fallback).** Nếu tổ chức thương mại hóa vượt ngưỡng doanh thu Community License hoặc triển khai cho đơn vị công không đủ điều kiện và không muốn mua giấy phép trả phí, chỉ cần thay duy nhất 1 class implement `IPdfDocumentGenerator` sang **MigraDoc/PDFsharp (MIT)** hoặc dịch vụ HTML-to-PDF ngoài mà không sửa bất kỳ handler hay endpoint nào.

**Đánh đổi.** QuestPDF mang theo native SkiaSharp library làm kích thước image tăng nhẹ (~25-35 MB), nhưng đổi lại tốc độ sinh PDF dưới 30 ms trong tiến trình, tiêu tốn rất ít RAM (phù hợp Render 512 MB) và bố cục đẹp, nhất quán trên cả Windows lẫn Linux.

## ADR-031: Khóa Phân tán PostgreSQL Advisory Locks cho Multi-Instance Workers & Ẩn danh PII Bảo toàn Sổ cái (GĐ 25 - A8 + B4)

**Bối cảnh.** Khi mở rộng API từ 1 lên 2+ container (zero-downtime deploy hoặc mùa thi cao điểm), các background worker định kỳ (`AutoSubmitExpiredAttemptsWorker`, `ExamReminderWorker`) có thể chạy song song trên nhiều instance. Đồng thời, yêu cầu tuân thủ quyền dữ liệu cá nhân (GDPR / Nghị định 13/2023/NĐ-CP) đòi hỏi người dùng tự xuất dữ liệu và yêu cầu xóa tài khoản mà không phá vỡ tính bất biến của sổ cái kế toán (`LedgerEntries`).

**Quyết định.**
- **PostgreSQL Session Advisory Lock (`IDistributedLockService` / `PostgresAdvisoryLockService`):** Dùng `pg_try_advisory_lock(bigint)` với khóa FNV-1a 64-bit cố định theo tên worker thay vì dựng thêm cụm Redis/Redlock. Nếu instance giữ khóa gặp sự cố và tắt đột ngột, PostgreSQL tự động giải phóng khóa ngay khi kết nối TCP đóng - không tồn tại rủi ro deadlock vĩnh viễn và không phát sinh chi phí hạ tầng.
- **Ẩn danh PII (`User.AnonymizeForPrivacy`) & Xuất ZIP Tenant không khóa chân (`GET /api/v1/tenants/export-data`):** Yêu cầu xác nhận email + mật khẩu hiện tại, thay email/tên bằng chuỗi ẩn danh bất biến, tắt 2FA và thu hồi toàn bộ `RefreshToken` trong khi giữ nguyên toàn bộ `LedgerEntries` và thống kê `ExamAttempts`. Endpoint xuất ZIP toàn bộ dữ liệu trung tâm được mở sẵn trong vùng hẹp `TenantLockEnforcementMiddleware` ngay cả khi tenant ở trạng thái `Locked`.

**Đánh đổi.** Session advisory lock yêu cầu kết nối giữ mở trong suốt chu kỳ quét ngắn (vài chục đến vài trăm mili-giây) và tương thích tốt nhất với direct connection / session pooler. Đổi lại, kiến trúc giữ nguyên sự tối giản 1 database duy nhất mà vẫn an toàn khi chạy đa phiên bản.

## ADR-032: Tách `--accent` (Chữ/Focus) và `--accent-solid` (Nền đặc), Royal Sáng hơn ở Dark Mode & Tenant Dual-Variant (GĐ 26)

**Bối cảnh.** Bảng màu thương hiệu mới gồm đen than `#0A070A`, trắng ngà `#FDFBFD` và xanh royal `#134BCE`. Nếu dùng chung một biến `#134BCE` cho cả nền nút lẫn chữ/link/focus trên cả hai chế độ sáng và tối, chữ royal `#134BCE` trên nền tối `#0A070A` chỉ đạt **2.79:1** (vi phạm nặng chuẩn WCAG 2.1 AA 4.5:1). Tương tự, tính năng White-Label trước đây gán trực tiếp 1 màu hex vào `--info` bằng inline style, làm vỡ chế độ tối mỗi khi trung tâm chọn màu đậm hoặc màu sáng.

**Quyết định.**
- **Tách rạch ròi `--accent` (chữ/icon/viền/focus) và `--accent-solid` + `--accent-solid-fg` (nền đặc nút/chip/marker):** ở chế độ tối, `--accent` chuyển sang royal sáng `#6B97F7` (**7.06:1** trên `#0A070A`) giúp mọi link, tab active, focus ring dễ đọc, trong khi nút đặc `--accent-solid` vẫn giữ nguyên `#134BCE` với chữ trắng `#FFFFFF` (**7.18:1**) để bảo toàn nhận diện thương hiệu.
- **Hợp nhất `--info` thành alias của `--accent`:** loại bỏ hoàn toàn tình trạng tồn tại 2 tông xanh dương song song (`#1a73e8` và `#134BCE`).
- **Tự sinh 2 biến thể cho màu White-Label của Tenant (`deriveTenantAccentVariants`):** từ 1 mã hex trung tâm nhập, frontend tự tính bản `--tenant-accent-light` (tối hóa nếu < 4.5:1 trên `#FDFBFD`), `--tenant-accent-dark` (sáng hóa nếu < 4.5:1 trên `#0A070A`), và chọn `--tenant-accent-solid-fg` (`#FFFFFF` hoặc `#0A070A`). CSS dùng `var(--tenant-accent-light, ...)` trong `:root` và `var(--tenant-accent-dark, ...)` trong `.dark` nên chuyển theme mượt mà không bị inline style đè.
- **Cổng kiểm chứng tự động:** thêm `web/src/lib/contrast.test.ts` (chạy trong CI cùng Vitest) đọc trực tiếp `index.css` và fail build nếu bất kỳ cặp màu nào dưới ngưỡng WCAG AA.

**Đánh đổi.** Số lượng CSS custom property tăng thêm 7 token và trang cài đặt thương hiệu hiển thị 2 khung xem trước sáng/tối. Đổi lại, 100% giao diện mặc định lẫn white-label đều đạt WCAG 2.1 AA mà không cần duy trì bộ màu thủ công cho từng trung tâm.
## ADR-033: Đăng nhập Google bằng GIS ID Token, nonce một lần và liên kết tenant-scoped

**Bối cảnh.** VinaExam cần đăng nhập Google cho Student/Teacher/Parent trong hệ thống shared-database đa tenant mà vẫn giữ mật khẩu cho Admin/SuperAdmin.

**Quyết định.** Dùng Google Identity Services để nhận ID token trực tiếp và `Google.Apis.Auth` để kiểm tra chữ ký, issuer, audience, hạn token; chỉ dùng `email_verified=true`. Không dùng OAuth authorization-code flow phía server vì ứng dụng chỉ cần danh tính, không cần Google API access token hay refresh token. Mỗi flow lấy nonce ngẫu nhiên, lưu hash trong bảng tenant-scoped, TTL 5 phút và tiêu thụ bằng cập nhật có điều kiện một lần. Dùng `(TenantId, Google, sub)` làm khóa liên kết vì `sub` ổn định theo ứng dụng Google còn email có thể đổi; mỗi tenant có user/link độc lập.

Liên kết tự động với user cùng email đã xác minh giúp họ dùng tài khoản đã được trung tâm cấp, nhưng có rủi ro account-linking takeover nếu email provider không bảo đảm xác minh hoặc hệ thống dùng email do client gửi. Vì vậy backend chỉ tin claim từ ID token đã xác thực, yêu cầu `email_verified`, chặn user deleted/inactive/admin, và kiểm tra lại role mỗi lần login. Admin/SuperAdmin bị loại trừ để giữ đường quản trị bằng mật khẩu; khi role được nâng lên admin, interceptor gỡ liên kết Google và ghi audit. Không lưu ảnh Google để tránh lưu thêm dữ liệu nhạy cảm/không cần thiết.

**Đánh đổi.** GIS + ID token giảm phạm vi OAuth và secret vận hành, đổi lại cần cấu hình Client ID ở cả frontend/backend và xác minh thật sau khi triển khai. Nonce cần thêm bảng để dùng an toàn khi có nhiều API instances. Nếu cấu hình nonce hoặc Google bị tắt, login fail-closed.

## ADR-034: Pipeline Tuyển sinh & Học thử (`AdmissionLead`) (Phase 3)

**Bối cảnh.** Trung tâm đào tạo cần quản lý luồng khách hàng tiềm năng từ lúc đăng ký tư vấn → liên hệ → xếp lịch học thử → hoàn thành học thử → chuyển đổi thành học viên chính thức (hoặc đánh dấu mất cơ hội), có ngày hẹn chăm sóc (`NextFollowUpAt`) và tránh nhập lại hồ sơ khi học viên ghi danh.

**Quyết định.**
- Thêm bảng tenant-scoped `AdmissionLeads` (`ITenantEntity`, `IAuditableEntity`, `ISoftDeletable`, `IAuditLogged`) với máy trạng thái `New → Contacted → TrialScheduled → TrialCompleted → Converted | Lost`, liên kết tùy chọn `InterestedCourseId`, `TrialClassGroupId`, `BranchId`, `AssignedStaffUserId`, `ConvertedStudentId`.
- Thao tác chuyển đổi (`ConvertLeadToStudentCommand`) chạy nguyên tử trong 1 `SaveChangesAsync`: tạo tài khoản `User(Student)` (hoặc tái sử dụng nếu email đã tồn tại trong tenant), ghi danh vào lớp đích (tùy chọn), cập nhật `Status = Converted` + `ConvertedStudentId`, và đẩy email lời mời đặt mật khẩu qua `OutboxMessages`.

**Đánh đổi.** Không xây CRM phức tạp nhiều bảng hoạt động (Activity/CallLog riêng); ghi chú tương tác & ngày hẹn tiếp theo nằm gọn trong `AdmissionLead` để giữ schema nhẹ và dễ truy vấn.

## ADR-035: Phân quyền Nhân sự bằng Permission Set (`StaffPermissionSet` & `UserPermissionGrant`) thay vì Thêm Role Cứng (Phase 3)

**Bối cảnh.** Trung tâm quy mô vừa cần tách nhiệm vụ giữa Kế toán, Giáo vụ, Quản lý cơ sở và Tư vấn tuyển sinh. Nếu thêm hàng loạt giá trị vào enum `UserRole` (`Accountant`, `AcademicStaff`, `BranchManager`, ...), hàng chục policy (`AdminOnly`, `TeacherOrAdmin`), JWT claims, switch-case frontend và bộ 211 test hiện có đều bị ảnh hưởng và khó mở rộng khi mỗi trung tâm định nghĩa bộ quyền khác nhau.

**Quyết định.**
- **Giữ nguyên 5 core `UserRole`** (`SuperAdmin`, `Admin`, `Teacher`, `Student`, `Parent`) - đảm bảo **0 breaking changes** cho toàn bộ policy và test hiện có.
- Bổ sung 2 bảng tenant-scoped (`ITenantEntity`, `IAuditLogged`):
  - `StaffPermissionSets`: tập quyền theo tính năng (lưu `PermissionsCsv`, ví dụ `finance.invoices.read,finance.payments.write,finance.payroll.manage`, `academic.classes.manage,academic.schedule.manage`, `leads.manage`, `branch.reports.read`), kèm cờ `IsSystemPreset` cho các mẫu chuẩn (Kế toán, Giáo vụ, Quản lý cơ sở, Tuyển sinh).
  - `UserPermissionGrants`: gán `PermissionSetId` cho một `UserId` kèm phạm vi tùy chọn `BranchId?` (null = toàn trung tâm).
- Mọi endpoint quản trị permission set yêu cầu `Policies.AdminOnly`; Admin gốc luôn có toàn quyền (bypass kiểm tra permission set), còn nhân sự được cấp quyền có thể tra cứu tập quyền hiệu lực qua `IStaffPermissionService` ở tầng Application.

**Đánh đổi.** Cần thêm 1 lần đọc cache/DB khi kiểm tra quyền chi tiết theo tính năng; đổi lại không bao giờ phải sửa enum/migration mỗi khi trung tâm tạo nhóm nhân sự mới và tương thích ngược 100%.

## ADR-036: Đa cơ sở / Chi nhánh (`Branch` + Additive `BranchId?`) & Báo cáo So sánh (Phase 3)

**Bối cảnh.** Chuỗi trung tâm có nhiều cơ sở cần quản lý phòng học, lớp học, lead tuyển sinh và so sánh doanh thu / sĩ số / tỷ lệ lấp đầy giữa các cơ sở mà không phá vỡ dữ liệu của các trung tâm 1 cơ sở đang vận hành.

**Quyết định.**
- Thêm bảng tenant-scoped `Branches` (`ITenantEntity`, `IAuditableEntity`, `ISoftDeletable`, `IAuditLogged`) gồm `Code`, `Name`, `Address`, `Phone`, `ManagerUserId?`, `IsActive`.
- Bổ sung cột nullable `BranchId (Guid?)` dạng **additive-only** trên `Classrooms`, `ClassGroups`, `AdmissionLeads` (kèm composite index `(TenantId, BranchId)`). Dữ liệu cũ có `BranchId = null` vẫn hoạt động bình thường dưới nhãn "Mặc định / Toàn trung tâm".
- Báo cáo so sánh cơ sở (`GET /api/v1/branches/comparison`) tổng hợp phía server theo từng `Branch`: số phòng, số lớp mở, học viên đang học, sức chứa & tỷ lệ lấp đầy, doanh thu thực thu và công nợ tồn.

**Đánh đổi.** Cô lập chi nhánh là phạm vi nghiệp vụ mềm trong cùng 1 tenant (không thay thế `TenantId` Global Query Filter), giúp Admin tổng vẫn xem được bức tranh toàn hệ thống trong 1 truy vấn.

## ADR-037: Thu phí Định kỳ (`RecurringBillingSchedule`) & Nhắc Thanh toán Tự động Idempotent (Phase 3)

**Bối cảnh.** Trung tâm thu học phí theo tháng/quý cần tự động sinh hóa đơn đúng hạn và gửi thông báo + email nhắc thanh toán mà không bao giờ tạo trùng hóa đơn khi worker chạy lặp hoặc chạy nhiều instance.

**Quyết định.**
- Thêm bảng tenant-scoped `RecurringBillingSchedules` (`ITenantEntity`, `IAuditableEntity`, `ISoftDeletable`, `IAuditLogged`) lưu cấu hình chu kỳ (`ClassGroupId`, `Title`, `AmountVnd`, `BillingDayOfMonth`, `DueDaysAfterIssue`, `NextRunDate`, `LastRunAt`, `IsActive`, `AutoSendReminder`).
- Mỗi lần chạy (tự động qua `RecurringBillingWorker` bảo vệ bởi PostgreSQL advisory lock `IDistributedLockService`, hoặc Admin kích hoạt tay `POST /api/v1/recurring-billing/{id}/run-now`), hệ thống sinh khóa idempotency cố định `REC-{ScheduleId:N}-{YearMonth}-{StudentId:N}` trên `LedgerEntry` / kiểm tra hóa đơn đã phát hành cho kỳ đó, đảm bảo **100% idempotent**.
- Khi sinh hóa đơn mới thành công, tự động đẩy `Notification(InvoiceIssued)` và `OutboxMessage` nhắc thanh toán nếu `AutoSendReminder = true`.

**Đánh đổi.** Thu phí định kỳ theo chu kỳ tháng/ngày dựa trên lịch chạy hàng giờ của background worker (độ trễ tối đa 1 giờ so với 00:00 UTC) thay vì cron job ngoài; đổi lại không cần hạ tầng scheduler riêng và bảo đảm chống chạy trùng đa instance qua advisory lock.

## ADR-038: Chế độ Bảo trì Nền tảng Không gián đoạn Bài thi (`PlatformMaintenanceMiddleware`)

**Bối cảnh.** Đội vận hành cần khả năng bật chế độ bảo trì toàn nền tảng hoặc theo từng trung tâm (ví dụ nâng cấp schema, bảo trì hạ tầng) với thông điệp và thời gian dự kiến rõ ràng, nhưng **tuyệt đối không được làm gián đoạn thí sinh đang làm bài thi**.

**Quyết định.**
- Thêm bảng global `PlatformMaintenanceWindows` (`Scope = Global | Tenant`, `TenantId?`, `Message`, `StartsAt`, `EstimatedEndsAt`, `IsActive`, `EndedAt`) và middleware `PlatformMaintenanceMiddleware` chạy ngay sau `TenantLockEnforcementMiddleware`.
- Kết quả danh sách cửa sổ bảo trì đang hoạt động được cache 15 giây tại `g:platform:maintenance` (invalidate ngay khi SuperAdmin bật/tắt).
- **Quy tắc miễn trừ bảo trì:**
  1. `SuperAdmin` luôn được truy cập mọi endpoint để vận hành và tắt bảo trì.
  2. Mọi request đọc (`GET`, `HEAD`, `OPTIONS`) vẫn hoạt động bình thường.
  3. Các đường dẫn hạ tầng/đăng nhập/webhook (`/health/*`, `/api/v1/auth/*`, `/api/v1/system/*`, `/api/v1/webhooks/*`) được miễn trừ.
  4. **Miễn trừ tuyệt đối bài thi đang diễn ra:** mọi thao tác trên `/api/v1/attempts/*` (lưu bài `autosave`, nộp bài `submit`, gửi `heartbeat` / log giám sát) không bị chặn trong suốt cửa sổ bảo trì.
- Các thao tác ghi khác bị chặn trả về `503 Service Unavailable` theo RFC 7807 kèm `errorCode: "PLATFORM_MAINTENANCE_ACTIVE"`, thông điệp bảo trì và `estimatedEndsAtUtc`.

**Đánh đổi.** Cho phép bài thi đang chạy hoàn tất đồng nghĩa DBA vẫn cần đợi ca thi hiện tại kết thúc trước khi chạy DDL lock bảng `ExamAttempts`/`AttemptAnswers`, nhưng loại bỏ hoàn toàn rủi ro mất bài thi của thí sinh.

## ADR-039: Cài đặt Nền tảng Động (`PlatformSettings`) Tách biệt Bí mật (Phase 4)

**Bối cảnh.** Nhiều tham số vận hành (số ngày trial, thời hạn lưu dữ liệu sau khóa, chính sách tự duyệt đăng ký, thông tin pháp nhân, đơn giá ước tính AI, công tắc chatbot công khai và trần ngày) đang nằm trong biến môi trường/appsettings, buộc phải redeploy khi cần điều chỉnh khẩn cấp.

**Quyết định.**
- Thêm bảng global `PlatformSettings` (`Key`, `Value`, `ValueType`, `UpdatedAt`, `UpdatedByEmail`) với whitelist cứng `PlatformSettingKeys.AllowedKeys` (16 khóa phi bí mật).
- Tuyệt đối **không lưu bí mật** (JWT signing key, SePay API key, mật khẩu DB/SMTP, AI provider API key) trong `PlatformSettings`; mọi bí mật tiếp tục ở environment / secret store và không bao giờ trả ra API.
- API `GET /api/v1/platform/operations/settings` luôn hiển thị rõ `effectiveValue`, `source` (`Database` vs `Environment`), `defaultValue`, và mọi thao tác `PUT` đều ghi audit log giá trị trước/sau.

**Đánh đổi.** Chấp nhận thêm một lớp tra cứu cache nhẹ (`g:platform:settings`) cho các khóa vận hành động; đổi lại SuperAdmin có thể bật/tắt khẩn cấp chatbot công khai hoặc chỉnh thông số vận hành trong vài giây không cần deploy lại.

---

## ADR-040: Hỗ trợ truy cập (Impersonation / Support Access) có đồng ý và ghi nhật ký 2 phía

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 5.1)

**Bối cảnh.** Trong vận hành SaaS, đội ngũ hỗ trợ đôi khi cần kiểm tra lỗi cấu hình hoặc tình trạng thực tế trong workspace của một trung tâm. Tuy nhiên nguyên tắc *Riêng tư theo thiết kế* nghiêm cấm SuperAdmin tự ý xem nội dung nghiệp vụ (đề thi, bài làm, điểm, hồ sơ học viên) mà không có sự đồng ý và dấu vết minh bạch.

**Quyết định.**
1. **Opt-in mặc định TẮT:** `Tenant.AllowPlatformSupportAccess` mặc định là `false`. Chỉ Admin của trung tâm (`PUT /api/v1/tenants/settings/support-access`) mới được bật/tắt. Khi Admin trung tâm tắt tùy chọn này hoặc khi tenant bị khóa khẩn cấp, mọi phiên hỗ trợ đang mở bị tự động thu hồi ngay lập tức.
2. **Phiên ngắn hạn, không refresh, mặc định chỉ đọc:** Khởi tạo phiên (`POST /api/v1/platform/security/support-sessions`) bắt buộc `reason` + `ticketCode`, thời lượng tối đa 30 phút (5–30 phút), phát hành JWT chuyên biệt mang claims `impersonator_id`, `impersonator_email`, `support_session_id`, `impersonation_readonly=true` và **không** cấp refresh token.
3. **Cưỡng chế qua `SupportAccessEnforcementMiddleware`:**
   - Chặn mọi request ghi (`POST`/`PUT`/`PATCH`/`DELETE`) khi phiên còn ở chế độ `IsReadOnly = true` (trả `403 SUPPORT_ACCESS_READONLY_VIOLATION`) cho tới khi SuperAdmin thực hiện nâng quyền ghi có lý do (`POST .../elevate`).
   - Chặn tuyệt đối các đường dẫn nhạy cảm dù đã nâng quyền: đổi/đặt lại mật khẩu, 2FA, bí mật thanh toán/API key, đổi vai trò/quyền, xóa dữ liệu, xuất dữ liệu (`403 SUPPORT_ACCESS_FORBIDDEN_ACTION`).
   - Không cho phép giả danh SuperAdmin khác.
4. **Nhật ký & thông báo 2 phía:** Mọi sự kiện bắt đầu/nâng quyền/thu hồi đều ghi vào cả `PlatformAuditChainEntries` (nền tảng) và `AuditLogs` của tenant (Admin trung tâm nhìn thấy rõ ai từ VinaExam đã vào, lúc nào, vì sao, mã ticket gì) đồng thời tạo thông báo in-app cho Admin trung tâm. Có nút thu hồi toàn bộ (`POST .../revoke-all`).

**Đánh đổi.** Trung tâm cần chủ động bật cờ hỗ trợ trước khi VinaExam vào kiểm tra (thêm 1 bước cho khách); đổi lại đạt chuẩn bảo mật cao nhất, minh bạch hoàn toàn với khách hàng và chống lạm quyền nội bộ.

---

## ADR-041: Vòng đời dữ liệu, Legal Hold & Xác nhận 2 bước trước Offboarding Purge

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 5.4)

**Bối cảnh.** Trung tâm bị `Locked` quá 30 ngày bước vào diện xóa dữ liệu (purge). Việc xóa nhầm dữ liệu khách hàng đang tranh chấp pháp lý hoặc chưa kịp tải bản sao lưu gây rủi ro pháp lý nghiêm trọng theo Nghị định 13/2023/NĐ-CP.

**Quyết định.**
1. Bổ sung các thuộc tính giữ dữ liệu trên `Tenant`: `LegalHold` (kèm `LegalHoldReason`, `LegalHoldApprovedBy`, `LegalHoldSetAt`) và `DataExportedBeforePurgeAt`.
2. `ExecuteTenantOffboardingPurgeCommand` cưỡng chế 4 rào chắn bắt buộc trước khi thực thi:
   - `ConfirmSlug` phải khớp chính xác `Tenant.Slug` (xác nhận 2 bước).
   - `LegalHold` phải là `false`.
   - `PreventAutoPurge` phải là `false`.
   - `DataExportedBeforePurgeAt` phải đã được xác nhận có bản xuất dữ liệu trước xóa.
3. Khi thực thi thành công: đình chỉ tenant, thu hồi toàn bộ refresh token, vô hiệu hóa tài khoản thuộc tenant, cấp mã chứng từ `PURGE-yyyyMMdd-<8hex>` và ghi vào chuỗi nhật ký chống chỉnh sửa `PlatformAuditChainEntries`.

**Đánh đổi.** Quy trình offboarding có thêm bước xác minh bản xuất dữ liệu; đổi lại loại bỏ hoàn toàn nguy cơ xóa mất dữ liệu không thể khôi phục khi khách chưa lấy bản sao lưu.

---

## ADR-042: Nhật ký nền tảng v2 chống chỉnh sửa (Append-Only SHA-256 Hash Chain)

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 5.6)

**Bối cảnh.** Nhật ký nền tảng ghi lại các thao tác nhạy cảm nhất của hệ thống SaaS (impersonation, khóa khẩn cấp, quản lý SuperAdmin, Legal Hold, offboarding purge, phát hành điều khoản). Cần có cơ chế phát hiện nếu bản ghi nhật ký bị sửa hoặc xóa trái phép ở tầng cơ sở dữ liệu.

**Quyết định.**
- Tạo bảng toàn cục `PlatformAuditChainEntries` (append-only, không cung cấp API sửa/xóa) với khóa tuần tự `SequenceNumber` (unique), `PreviousHash`, và `EntryHash = SHA-256(SequenceNumber | Action | ActorEmail | EntityName | EntityId | PayloadSummary | OccurredAtUnixMs | PreviousHash)`. Bản ghi đầu tiên neo từ `GenesisHash` (`000...000`).
- Cung cấp endpoint `GET /api/v1/platform/security/audit-chain/verify` kiểm tra tính toàn vẹn liên kết từng bản ghi từ đầu đến cuối và báo chính xác `BrokenAtSequenceNumber` nếu có bất kỳ sai lệch nào.

**Đánh đổi.** Ghi chuỗi băm yêu cầu đọc bản ghi cuối trước khi chèn (chi phí nhỏ vì tần suất thao tác SuperAdmin thấp); đổi lại có bằng chứng mật mã (tamper-evident) rõ ràng phục vụ kiểm toán bảo mật và tuân thủ.

---

## ADR-043: Chương trình Đại lý / Mã giới thiệu & Sổ hoa hồng (Zero-Cost)

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 6.1)

**Quyết định.** Lưu danh mục đối tác (`PlatformPartners`) và sổ bút toán hoa hồng (`PartnerReferralCommissions`) trực tiếp trong PostgreSQL (chi phí \$0). Hoa hồng tính theo `CommissionPercent` (0–50%) trên giá trị hóa đơn SaaS, đi qua trạng thái `Pending → Approved → Paid / Void` và ghi vào `PlatformAuditChainEntries`.

---

## ADR-044: Hộp thư Hỗ trợ Khách hàng nhẹ nội bộ (Zero-Cost Support Inbox)

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 6.2)

**Quyết định.** Xây dựng hệ thống ticket nội bộ (`PlatformSupportTickets`, `PlatformSupportTicketMessages`) thay vì tích hợp dịch vụ bên thứ ba trả phí. Mã ticket sinh dạng `SUP-yyyy-XXXXXX` liên kết trực tiếp với mã ticket khi mở phiên Impersonation (ADR-040). Phản hồi công khai tự động gửi email qua `OutboxMessages` miễn phí; ghi chú nội bộ (`IsInternalNote=true`) chỉ hiển thị với SuperAdmin.

---

## ADR-045: Tên miền riêng cho Tenant (Custom Domain + Free TLS)

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 6.3)

**Quyết định.** Quản lý tên miền riêng trong bảng `TenantCustomDomains` kèm mã xác minh `TXT _vinaexam-verify.<hostname>` và chặn đăng ký domain hạ tầng (`.vercel.app`, `.onrender.com`, `localhost`). `TenantResolutionMiddleware` tra cứu cache `g:custom-domain:{host}` cho các domain trạng thái `Verified` trước khi fallback sang path/subdomain. Về chứng chỉ TLS miễn phí trên production: khuyến nghị **Cloudflare for SaaS** (miễn phí tối đa 100 custom hostnames kèm TLS tự động) hoặc **Caddy** (Let's Encrypt tự động trên VPS).

---

## ADR-046: Phân tích Cohort giữ chân theo tháng

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 6.4)

**Quyết định.** Tính ma trận giữ chân theo tháng đăng ký (3–12 tháng) trực tiếp từ dữ liệu thật (`Tenants`, `PlatformSubscriptionInvoices`) phía server và cache 120 giây (`g:platform:cohorts:{months}`), không cần kho dữ liệu (data warehouse) trả phí.

---

## ADR-047: Giám sát Sao lưu & Nhật ký Thử khôi phục (Free Tier Telemetry)

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 6.5)

**Quyết định.** Vì Supabase Free không mở Backup Management API, hệ thống cung cấp bảng `PlatformBackupRecords` + endpoint `POST /api/v1/public/status/backup-report` xác thực bằng `X-Diagnostics-Key` (so sánh thời gian hằng) để job `pg_dump` miễn phí trên GitHub Actions tự báo cáo trạng thái/dung lượng/checksum mỗi ngày, kết hợp `PlatformRestoreDrillLogs` ghi nhận kết quả diễn tập khôi phục (RTO thực tế, Pass/Fail).

---

## ADR-048: Trang Trạng thái Công khai Tự Host (`/status`)

**Trạng thái:** Đã chấp thuận (2026-12-14 - Platform Console Phase 6.6)

**Quyết định.** Cung cấp trang trạng thái công khai miễn phí tại `/:lang/status` đọc từ `GET /api/v1/public/status` (AllowAnonymous, cache 30 giây, tenant-exempt). Dữ liệu trả về được lọc sạch, chỉ gồm trạng thái tổng hợp các thành phần (API, Database, BackgroundWorkers, Email, Storage, AiAssistant), cửa sổ bảo trì toàn nền tảng và sự cố công khai (`PlatformStatusIncidents` với `IsPublic=true`), tuyệt đối không lộ thông tin nội bộ hoặc dữ liệu tenant.

---

## ADR-049: Truyền Đề Thi An Toàn (Passage / Audio / Matching / Ordering) & Công Cụ Làm Bài Thuần Client (Student Portal Phase 3)

**Trạng thái:** Đã chấp thuận (2026-12-15 - Student Portal Phase 3)

**Bối cảnh.** Trước Phase 3, `AttemptQuestionViewDto` không gửi thông tin đoạn đọc hiểu/âm thanh từ `QuestionPassages` và trả trực tiếp danh sách `Options` cho cả các câu `FillInTheBlank`, `Matching` (`Left => Right`), `Ordering` (thứ tự đúng), tiềm ẩn nguy cơ lộ đáp án qua Network tab. Đồng thời, thí sinh cần công cụ làm bài (ghi chú, gạch bỏ đáp án, cỡ chữ, tương phản cao, máy tính cơ bản) và giới hạn lượt nghe audio mà không làm phình schema DB hay ảnh hưởng bộ chấm.

**Quyết định.**
- **Chuẩn hóa `AttemptPaperLoader.BuildSafeQuestionView`:**
  - `FillInTheBlank` / `Essay`: luôn trả `Options = []` (không bao giờ gửi `AcceptedAnswers` xuống client).
  - `Matching`: tách `Left => Right` thành `MatchingLeftItems` và `MatchingRightItems` (xáo trộn deterministic theo `HashCode.Combine(attemptId, questionId)`), `Options = []`. Frontend gửi JSON object `{"Left":"Right"}` khớp 100% `MatchingGradingStrategy`.
  - `Ordering`: xáo trộn deterministic `OrderingItems`, `Options = []`. Frontend gửi JSON array `["item1","item2"]` khớp 100% `OrderingGradingStrategy`.
  - **Passage & Audio:** Tái sử dụng bảng `QuestionPassages` hiện có (đã có `Title`, `Content`, `AudioUrl`, `ImageUrl` - 0 migration) qua 1 truy vấn split duy nhất, truyền `AttemptPassageViewDto` gắn vào từng câu hỏi liên kết.
- **Công cụ làm bài & giới hạn nghe thuần client:** Cờ xem lại, ghi chú từng câu, gạch bỏ đáp án, cỡ chữ, tương phản cao, máy tính cơ bản (parser số học không dùng `eval`), và bộ đếm lượt nghe audio (`localStorage`, tối đa 2 lượt, chặn tua tiến) hoàn toàn tách biệt khỏi payload đáp án gửi lên `PUT /attempts/{id}/answers`.

**Đánh đổi.** Giới hạn lượt nghe audio ở phía client có thể bị xóa nếu học viên xóa `localStorage`, nhưng tránh phải thêm bảng/endpoint ghi liên tục mỗi lần bấm play; nếu kỳ thi chuẩn hóa cao cần khóa cứng lượt nghe phía server sau này, có thể bổ sung bảng `AttemptMediaPlays` additive mà không đổi UI.

---

## ADR-050: Bộ Luyện Tập An Toàn Không Lộ Đề (`IsPracticeEligible`, `PracticeSessions`, `StudentMistakeNotes`) (Student Portal Phase 4)

**Trạng thái:** Đã chấp thuận (2026-12-15 - Student Portal Phase 4)

**Bối cảnh.** Học viên cần chế độ tự luyện tập (Học / Mô phỏng thi) và sổ tay câu sai có lịch ôn lặp lại ngắt quãng. Rủi ro lớn nhất là lộ câu hỏi từ các kỳ thi chưa mở hoặc đang diễn ra, hoặc trộn dữ liệu luyện tập vào bảng `ExamAttempts` làm sai lệch sổ điểm và thống kê kỳ thi chính thức.

**Quyết định.**
- **Tách bảng hoàn toàn (Migration additive `AddStudentPortalPhase4Practice`):**
  - Thêm cột `Questions.IsPracticeEligible` (`bool`, mặc định `false`) để giáo viên chủ động đánh dấu câu hỏi cho phép luyện tập.
  - Thêm 2 bảng tenant-scoped (`ITenantEntity`): `PracticeSessions` (lưu lượt luyện tập riêng, tuyệt đối không ghi vào `ExamAttempts`) và `StudentMistakeNotes` (lưu sổ tay câu sai, ghi chú cá nhân, cờ `IsMastered` và lịch ôn lặp lại ngắt quãng `+1 / +3 / +7 / +14 / +30` ngày).
- **Rào chắn 2 lớp chống lộ đề (`PracticePoolSafetyHelper`):**
  1. Chỉ chọn câu hỏi có `ApprovalStatus == Approved && IsPracticeEligible == true`.
  2. Loại trừ tuyệt đối mọi câu hỏi có `(TopicId, Difficulty)` nằm trong `ExamMatrixRules` của bất kỳ kỳ thi nào đã xuất bản nhưng chưa đóng (`EndsAt == null || EndsAt > now`) hoặc nằm trong `AttemptQuestions` của các kỳ thi chưa đóng.
- **Thu thập sổ tay câu sai tôn trọng `ResultPolicy`:** Chỉ đồng bộ câu sai từ bài thi chính thức khi `exam.AreResultsVisibleToStudent(now) && exam.ShowCorrectAnswers`.

**Đánh đổi.** Việc khóa theo `(TopicId, Difficulty)` của kỳ thi đang mở là phương án bảo thủ (fail-closed): nếu giáo viên bật luyện tập cho câu cùng chủ đề & độ khó với kỳ thi đang diễn ra, câu đó sẽ tạm ẩn khỏi luyện tập cho đến khi kỳ thi đóng. Đổi lại, loại bỏ hoàn toàn rủi ro lộ đề thi thật.

---

## ADR-051: Chiều sâu LMS Học viên, Kiểm duyệt Hỏi đáp, Hàng đợi Duyệt Xin nghỉ/Ghi danh & Khảo sát Ẩn danh SHA-256 (Student Portal Phase 5)

**Trạng thái:** Đã chấp thuận (2026-12-15 - Student Portal Phase 5)

**Bối cảnh.** Học viên cần xem tập trung bài tập/tài liệu của mọi lớp, nộp lại bài tập trước khi chấm, hỏi đáp có kiểm duyệt, gửi yêu cầu xin nghỉ/đổi buổi/ghi danh/bảo lưu/chuyển lớp và gửi khảo sát đánh giá ẩn danh mà vẫn bảo vệ quyền riêng tư vị thành niên.

**Quyết định.**
- **5 bảng tenant-scoped additive (`AddStudentPortalPhase5LmsSelfService`):** `StudentMaterialProgresses`, `ClassDiscussionPosts`, `StudentLeaveRequests`, `StudentEnrollmentRequests`, `ClassFeedbackSurveys` (tất cả triển khai `ITenantEntity` với `TenantId` đứng đầu index).
- **Hỏi đáp an toàn cho vị thành niên:** `ClassDiscussionPosts` chỉ hiển thị `AuthorDisplayName` + `AuthorRole`, không trả email/SĐT; có nút báo cáo (`POST .../report`) và kiểm duyệt ẩn/hiện (`POST .../moderate`, `TeacherOrAdmin`).
- **Hàng đợi duyệt tối thiểu cho Teacher/Admin:** `StudentLeaveRequests` (duyệt bởi `TeacherOrAdmin`) và `StudentEnrollmentRequests` (duyệt bởi `AdminOnly`) dùng máy trạng thái một lần (`Pending → Approved | Rejected`), ghi `AuditLog` (`IAuditLogged`) và đẩy `Notification` về cho học viên.
- **Khảo sát ẩn danh tuyệt đối:** `ClassFeedbackSurveys` không lưu `StudentId`; thay vào đó lưu `StudentHash = SHA-256(TenantId:ClassGroupId:StudentId)` với unique index `(TenantId, ClassGroupId, StudentHash)` để chặn gửi trùng 2 lần mà vẫn bảo đảm ẩn danh.

**Đánh đổi.** Không mở hộp thư nhắn tin riêng 1–1 tự do giữa học viên với nhau để bảo vệ an toàn trẻ vị thành niên; toàn bộ trao đổi học thuật tập trung trong luồng Hỏi đáp có kiểm duyệt của giáo viên.

---

## ADR-052: Khóa Sửa Điểm Danh Theo Thời Hạn & Tách Biệt Với Bảng Lương (Teacher Portal Phase 1)

**Trạng thái:** Đã chấp thuận (2026-12-15 - Teacher Portal Phase 1)

**Bối cảnh.** Giáo viên cần thao tác điểm danh nhanh ngay tại lớp trên di động (`PUT /sessions/{id}/attendance`). Tuy nhiên, việc sửa đổi điểm danh sau nhiều ngày tiềm ẩn rủi ro tranh chấp với phụ huynh/học viên và làm lệch nhận thức về số buổi dạy thực tế trong bảng lương (`PayrollController`). Qua xác minh mã nguồn, `GetMonthlyPayrollSummaryQueryHandler` tính buổi dạy thực tế từ `ClassSessions` (`Status != Cancelled`, nhóm theo `TeacherId`, gồm cả dạy thay/dạy bù) và không phụ thuộc `AttendanceRecords`.

**Quyết định.**
1. **Tách biệt tuyệt đối Điểm danh và Bảng lương:** Thao tác điểm danh (`AttendanceRecords`) **không bao giờ** thay đổi `ClassSession.Status`, `ClassSession.TeacherId`, hay `ClassSession.IsMakeup`. Bảng lương tiếp tục chỉ đọc từ `ClassSessions` đã được vận hành/xác nhận.
2. **Cửa sổ sửa điểm danh mặc định 7 ngày (additive migration):**
   - `Tenant.AttendanceEditWindowDays` (mặc định `7`, cho phép Admin trung tâm cấu hình `1..90`) và `Tenant.NotifyParentsOnAbsence` (mặc định `true`).
   - Trong vòng `AttendanceEditWindowDays` ngày kể từ `ClassSession.EndsAt`, giáo viên của lớp được chấm/sửa điểm danh tự do.
   - Sau thời hạn này, buổi học bị khóa sửa (`ErrorCodes.AttendanceEditLocked`, HTTP `422`): giáo viên chỉ có thể sửa muộn nếu cung cấp `lateEditReason` (lưu tại `AttendanceRecord.LateEditReason` và tự động ghi `AuditLog` qua `IAuditLogged`), hoặc Admin mở khóa tạm thời buổi học (`ClassSession.AttendanceUnlockedUntil` + `AttendanceUnlockedByAdminId`, `POST /api/v1/sessions/{id}/attendance/unlock`).
3. **Cảnh báo vắng mặt cho phụ huynh:** Khi `Tenant.NotifyParentsOnAbsence == true` và học viên được đánh dấu `Absent` (chưa từng đánh dấu `Absent` trước đó cho buổi này), hệ thống tự động tạo `Notification` cho các phụ huynh đã liên kết (`ParentStudentLinks`).

**Đánh đổi.** Cho phép giáo viên sửa muộn có lý do (kèm dấu vết `AuditLog`) thay vì khóa cứng hoàn toàn giúp giảm tải cho Admin khi giáo viên quên điểm danh đột xuất, đồng thời giữ đầy đủ khả năng đối soát minh bạch.

---

## ADR-053: Giờ Dạy Của Tôi (Chỉ Đọc) Tách Biệt Khỏi Quyền Bảng Lương `AdminOnly` (Teacher Portal Phase 4)

**Trạng thái:** Đã chấp thuận (2026-12-15 - Teacher Portal Phase 4)

**Bối cảnh.** `PayrollController` hiện yêu cầu `AdminOnly` để bảo vệ đơn giá thù lao và tổng hợp lương của toàn bộ giáo viên. Tuy nhiên giáo viên cần đối chiếu số buổi và tổng số giờ dạy hàng tháng của chính mình (Thường / Dạy thay / Dạy bù) để đảm bảo minh bạch trước kỳ chốt lương.

**Quyết định.**
1. **Không hạ quyền `PayrollController`:** Giữ nguyên `[Authorize(Policy = Policies.AdminOnly)]` trên toàn bộ `/api/v1/payroll/*`.
2. **Endpoint chuyên biệt chỉ đọc `GET /api/v1/teachers/me/teaching-hours?year=&month=` (`TeacherOrAdmin`):**
   - Lấy danh tính `teacherId` duy nhất từ JWT (`ICurrentUser.UserId`), không nhận `teacherId` từ client.
   - Đọc từ cùng nguồn sự thật với bảng lương (`ClassSessions` với `Status != ClassSessionStatus.Cancelled` và `TeacherId == teacherId`, bao gồm cả buổi dạy thay và dạy bù).
   - Chỉ trả về: số buổi Thường, số buổi Dạy thay, số buổi Dạy bù, tổng số buổi, tổng số giờ dạy (`TotalHours = Sum((EndsAt - StartsAt).TotalHours)`), và danh sách chi tiết từng buổi dạy của chính giáo viên đó.
   - **Tuyệt đối không trả về đơn giá (`RatePerSession`, `MakeupBonusPerSession`) hay số tiền ước tính** và không bao giờ truy vấn bảng `TeacherPayRates`.

**Đánh đổi.** Giáo viên không thấy trước số tiền ước tính trên ứng dụng (chỉ thấy số buổi/giờ thực tế để đối chiếu); đổi lại tách bạch hoàn toàn dữ liệu nhạy cảm về thù lao/nhân sự và loại bỏ rủi ro rò rỉ mức lương.

---

## ADR-054: Phạm Vi Chia Sẻ Ngân Hàng Câu Hỏi (`ShareScope`: Private / Subject / Tenant) (Teacher Portal Phase 5)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 5)

**Bối cảnh.** Trước Phase 5, mọi câu hỏi trong tenant đều hiển thị chung cho mọi giáo viên. Khi quy mô trung tâm mở rộng, giáo viên cần không gian riêng tư để biên soạn câu hỏi cho bài kiểm tra sắp tới trước khi chia sẻ theo môn hoặc toàn trung tâm, nhưng tuyệt đối không được làm biến mất câu hỏi lịch sử của các trung tâm đang vận hành.

**Quyết định.**
1. Thêm cột additive `Questions.ShareScope` (`Private`, `Subject`, `Tenant`) với `DEFAULT 'Tenant'` ở tầng cơ sở dữ liệu (giữ 100% tương thích ngược cho toàn bộ câu hỏi đã tồn tại).
2. Câu hỏi **tạo mới** mặc định `ShareScope = Private` (chỉ tác giả và Admin thấy); giáo viên chủ động chuyển sang `Subject` hoặc `Tenant` (kết hợp quy trình duyệt `approve`/`reject` hiện có).
3. Chỉnh sửa câu hỏi đã dùng trong đề đã công bố tiếp tục đi qua cơ chế bất biến `QuestionVersion` (ADR-029) để không bao giờ làm sai lệch kết quả bài thi lịch sử.

**Đánh đổi.** Giáo viên cần thêm 1 thao tác chuyển phạm vi chia sẻ khi muốn đồng nghiệp dùng chung câu hỏi mới tạo; đổi lại bảo vệ được tính bảo mật đề thi đang soạn thảo.

---

## ADR-055: Gắn Âm Thanh Cho Câu Nghe Lẻ (`Question.AudioUrl` + `MaxAudioPlays`) (Teacher Portal Phase 5)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 5)

**Bối cảnh.** Ở ADR-049, hệ thống hỗ trợ âm thanh qua `QuestionPassages.AudioUrl` (phù hợp cho cụm nhiều câu hỏi chung 1 đoạn nghe). Tuy nhiên nhiều đề ngoại ngữ có câu nghe độc lập không gắn đoạn văn.

**Quyết định.**
- Thêm 2 cột additive trên `Questions`: `AudioUrl` (`varchar(1000)?`) và `MaxAudioPlays` (`int`, mặc định `2`, biên `1..10`).
- Nhất quán với ADR-049: giới hạn số lượt nghe ở phòng thi áp dụng cùng cơ chế `localStorage` không cho tua tiến; khi câu hỏi gắn cả `Passage.AudioUrl` và `Question.AudioUrl`, hiển thị tương ứng theo từng thành phần.

**Đánh đổi.** Không tạo bảng media riêng giúp schema gọn nhẹ và không thay đổi bộ chấm điểm.

---

## ADR-056: Ghi Chú Riêng Của Giáo Viên (`TeacherPrivateNotes`) Khóa Cứng Theo Tác Giả (Teacher Portal Phase 6)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 6)

**Bối cảnh.** Giáo viên cần ghi chú sư phạm cá nhân về học viên (điểm mạnh/yếu, hoàn cảnh học tập, lưu ý hỗ trợ theo buổi/lớp) để theo dõi lâu dài. Vì học viên có thể là trẻ vị thành niên, ghi chú nội bộ này tuyệt đối không được trộn lẫn với `ContactBookEntries` (vốn hiển thị cho phụ huynh) và không được lộ cho học viên, phụ huynh, giáo viên khác hay ngay cả Admin trung tâm.

**Quyết định.**
1. Tách thành bảng riêng `TeacherPrivateNotes` (`ITenantEntity`, `ISoftDeletable`), tách biệt hoàn toàn khỏi `ContactBookEntries`.
2. **Khóa cứng theo tác giả (`AuthorTeacherId == currentUser.UserId`):** Mọi truy vấn đọc/sửa/xóa `TeacherPrivateNotes` bắt buộc lọc cứng theo `AuthorTeacherId == callerId` lấy từ JWT (không bỏ qua lọc này ngay cả khi `Role == Admin`).
3. Không có bất kỳ endpoint nào của `Student`, `Parent`, `Admin` hay `StudentProfileSummary` trả về dữ liệu từ `TeacherPrivateNotes`.

**Đánh đổi.** Khi giáo viên nghỉ việc hoặc bàn giao lớp, ghi chú cá nhân không tự động chuyển sang giáo viên kế nhiệm (giáo viên cần ghi thông tin bàn giao chính thức vào Sổ liên lạc hoặc Sổ đầu bài); đổi lại bảo đảm tuyệt đối quyền riêng tư sư phạm và an toàn dữ liệu trẻ vị thành niên.

---

## ADR-057: Vai Trò Trợ Giảng (TA) Phân Quyền Hạt Mịn Theo Lớp (`ClassTeachingAssistant`) (Teacher Portal Phase 8)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 8)

**Bối cảnh.** Nhiều trung tâm có Trợ giảng (TA) hỗ trợ giáo viên chính điểm danh, quản lý tài liệu, kiểm duyệt hỏi đáp hoặc hỗ trợ chấm bài tập, nhưng không được phép tự ý sửa bảng điểm tổng kết hay thay đổi cấu hình trọng số/lương của lớp. Nếu thêm một `UserRole` toàn cục mới sẽ phải sửa đồng loạt JWT claims, phân quyền sidebar và báo cáo ở toàn bộ hệ thống.

**Quyết định.**
1. Giữ nguyên tập `UserRole` hiện có; tạo bảng `ClassTeachingAssistants` (`ITenantEntity`, `ISoftDeletable`, `IAuditLogged`) gán một tài khoản `Teacher` làm trợ giảng cho một `ClassGroup` cụ thể với 6 cờ quyền hạt mịn: `CanTakeAttendance`, `CanGradeAssignments`, `CanManageMaterials`, `CanViewRoster`, `CanModerateDiscussions`, `CanEditGradebook`.
2. Mở rộng `TeacherScopeHelper` để `GetAccessibleClassIdsAsync` / `CanAccessClassAsync` bao gồm các lớp mà người dùng đang là TA hoạt động (`IsActive = true`), đồng thời bổ sung `HasClassPermissionAsync` để kiểm tra từng quyền ghi (Giáo viên chính và Admin mặc định có toàn quyền).
3. Phân gói: thuộc gói **Pro** (`lms.teaching_assistants`).

**Đánh đổi.** Trợ giảng cần có tài khoản vai trò `Teacher` trong trung tâm; đổi lại giữ kiến trúc xác thực gọn nhẹ, không phá vỡ phân quyền hiện có và cho phép một người vừa là giáo viên chính ở lớp A vừa là trợ giảng ở lớp B.

---

## ADR-058: Liên Kết Lớp Trực Tuyến (Zoom/Meet) Kèm Điểm Danh Tự Động Bằng Tracked Join-Link (Teacher Portal Phase 8)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 8)

**Bối cảnh.** Các trung tâm dạy trực tuyến qua Zoom/Google Meet/MS Teams muốn học viên bấm vào phòng học ngay trên VinaExam và tự động ghi nhận điểm danh mà không phải trả phí gói Zoom Business/Enterprise hay cấu hình Google Workspace Webhook phức tạp.

**Quyết định.**
1. Bổ sung các cột additive trên `ClassSessions`: `OnlineMeetingUrl` (`varchar(1000)?`), `OnlineMeetingProvider` (`varchar(32)?`), `AutoAttendanceOnJoin` (`bool`, mặc định `true`), `JoinWindowMinutesBefore` (`int`, mặc định `15`).
2. Học viên vào lớp qua endpoint theo dõi `POST /api/v1/lms/sessions/{sessionId}/online-join` (kiểm tra đã ghi danh vào lớp và trong khung giờ hợp lệ `[StartsAt - JoinWindowMinutesBefore, EndsAt]`): nếu `AutoAttendanceOnJoin = true` và chưa có bản ghi điểm danh trước đó, hệ thống tự động ghi `AttendanceRecord` (`Present` nếu vào trong vòng 15 phút đầu, `Late` nếu sau 15 phút), tuyệt đối không ghi đè điểm danh do giáo viên đã chấm và không thay đổi `ClassSession.Status` (giữ nguyên nguyên tắc tách biệt lương ADR-052).
3. Phân gói: thuộc gói **Free** (`lms.core`).

**Đánh đổi.** Tracked Join-Link xác nhận thời điểm học viên bấm vào phòng học chứ không đo tổng số phút ngồi trong Zoom; giáo viên vẫn có thể điều chỉnh lại trạng thái điểm danh ngay trong màn hình điểm danh.

---

## ADR-059: Điểm Danh Bằng Mã QR Động Có Chữ Ký HMAC-SHA256 & Hết Hạn Ngắn (Teacher Portal Phase 8)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 8)

**Bối cảnh.** Với lớp đông học viên tại phòng học, điểm danh thủ công mất nhiều thời gian đầu giờ. Cần cơ chế chiếu mã QR lên màn hình để học viên tự quét/nhập mã điểm danh nhưng phải chống chụp ảnh gửi cho bạn vắng mặt.

**Quyết định.**
1. Thêm cột additive `ClassSessions.QrRotationSalt` (`varchar(64)?`) để giáo viên có thể thu hồi tức thì toàn bộ mã QR cũ của buổi học.
2. Endpoint `POST /api/v1/teachers/me/sessions/{sessionId}/qr-token` phát mã token động không cần lưu bảng tạm: `base64url(tenantId|sessionId|expiresUnix|salt).hmacSha256`, thời hạn mặc định 90 giây (cấu hình 30–300 giây), giao diện giáo viên tự động xoay mã mới trước khi hết hạn và hiển thị mã QR SVG + mã ngắn 8 ký tự dự phòng.
3. Endpoint học viên `POST /api/v1/lms/sessions/qr-check-in` xác thực chữ ký, tenant, hạn dùng, salt và ghi danh hợp lệ; ghi nhận `Present`/`Late` idempotent và không làm thay đổi trạng thái buổi học tính lương (ADR-052).
4. Phân gói: thuộc gói **Free** (`lms.core`).

**Đánh đổi.** Học viên cần thiết bị có kết nối mạng và đăng nhập tài khoản của mình khi quét mã; giáo viên vẫn luôn giữ quyền điểm danh tay cho học viên không mang điện thoại.

---

## ADR-060: Chế Độ Ngoại Tuyến / PWA Cho Điểm Danh (IndexedDB Sync Queue + Service Worker) (Teacher Portal Phase 8)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 8)

**Bối cảnh.** Nhiều phòng học có sóng Wi-Fi/4G chập chờn khiến thao tác điểm danh trên điện thoại của giáo viên dễ bị mất dữ liệu hoặc lỗi mạng giữa chừng.

**Quyết định.**
1. Bổ sung Service Worker nhẹ ([sw.js](file:///d:/VinaExam/web/public/sw.js)) kết hợp `site.webmanifest` sẵn có: chiến lược Network-First cho điều hướng và Stale-While-Revalidate cho tài nguyên tĩnh; **tuyệt đối không cache** JWT token, API bảo mật hay dữ liệu bài thi đang làm.
2. Xây dựng hàng đợi ngoại tuyến trên **IndexedDB** (`web/src/lib/offlineAttendanceQueue.ts`): khi thiết bị mất mạng hoặc gọi `PUT /classes/sessions/{id}/attendance` thất bại do lỗi mạng, bản ghi điểm danh (kèm `lateEditReason`, `queuedAt`) được lưu an toàn vào IndexedDB và tự động đồng bộ theo thứ tự FIFO ngay khi sự kiện `online` kích hoạt hoặc khi giáo viên bấm "Đồng bộ ngay".
3. Phân gói: thuộc gói **Free** (`lms.core`).

**Đánh đổi.** Khi đồng bộ muộn vượt quá cửa sổ khóa sửa 7 ngày (ADR-052), server vẫn áp dụng quy tắc bắt buộc `lateEditReason` để bảo vệ tính toàn vẹn dữ liệu.

---

## ADR-061: Đặt Lịch Họp Phụ Huynh (Parent-Teacher Conference Booking) (Teacher Portal Phase 8)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 8)

**Bối cảnh.** Giáo viên và phụ huynh thường phải hẹn lịch trao đổi 1–1 qua nhiều tin nhắn rời rạc, dễ trùng giờ và không lưu vết trao đổi học tập.

**Quyết định.**
1. Tạo bảng `ConferenceSlots` (`ITenantEntity`, `ISoftDeletable`, `IAuditLogged`) lưu khung giờ họp do giáo viên mở (`TeacherId`, `ClassGroupId?`, `StartsAt`, `EndsAt`, `LocationOrMeetingUrl`, `Status`: `Open`/`Booked`/`Cancelled`/`Completed`, `BookedByParentUserId?`, `StudentId?`, `ParentNote?`, `TeacherSummary?`).
2. Phụ huynh chỉ thấy và đặt được các khung giờ mở thuộc lớp con mình đang học (xác minh qua `ParentStudentLinks` + `Enrollments`); mỗi khung giờ chỉ cho phép 1 phụ huynh đặt; khi đặt/hủy tự động gửi thông báo in-app cho hai bên.
3. Phân gói: thuộc gói **Free** (`lms.core`).

**Đánh đổi.** Không tự động đồng bộ 2 chiều với Google Calendar ở giai đoạn này (hỗ trợ gắn link Zoom/Meet và xuất lịch iCal sẵn có).

---

## ADR-062: Bài Tập Nhóm (Group Assignments) & Ánh Xạ Chuẩn Đầu Ra Học Tập (CLO/LO) (Teacher Portal Phase 8)

**Trạng thái:** Đã chấp thuận (2026-12-16 - Teacher Portal Phase 8)

**Bối cảnh.** Nhiều môn học yêu cầu làm bài tập theo nhóm (1 đại diện nộp bài, chấm điểm chung hoặc điều chỉnh cá nhân) và các trung tâm chuẩn hóa chương trình (đại học/chứng chỉ/IELTS) cần theo dõi tỷ lệ đạt chuẩn đầu ra (Course Learning Outcomes - CLO/LO) xuyên suốt câu hỏi thi và bài tập.

**Quyết định.**
1. **Bài tập nhóm (Free - `lms.core`):** Thêm bảng `ClassStudyGroups` và `ClassStudyGroupMembers` (`ITenantEntity`, `ISoftDeletable`), thêm cột additive `Assignments.IsGroupAssignment` (`bool`, mặc định `false`) và `AssignmentSubmissions.StudyGroupId` (`Guid?`). Khi giáo viên chấm bài nhóm có tùy chọn `ApplyToAllGroupMembers = true` để tự động đồng bộ điểm/nhận xét cho toàn bộ thành viên trong nhóm kèm ghi `GradeChangeLog`.
2. **Ánh xạ chuẩn đầu ra CLO/LO (Pro - `analytics.clo_mapping`):** Thêm bảng `LearningOutcomes` (theo `CourseId`: `Code`, `Title`, `Description`, `DisplayOrder`) và `LearningOutcomeMappings` (ánh xạ sang `Question` hoặc `Assignment` kèm trọng số `Weight`). Báo cáo mức đạt chuẩn đầu ra tổng hợp điểm trung bình thực tế từ kết quả trả lời câu hỏi và bài nộp bài tập theo từng CLO.

**Đánh đổi.** Tách bảng `LearningOutcomeMappings` đa hình theo `(TargetType, TargetId)` giúp ánh xạ linh hoạt cả câu hỏi lẫn bài tập mà không cần thêm nhiều cột khóa ngoại vào `Questions` và `Assignments`.


---

## ADR-063: Student Personal CLO Mastery & Opt-In Syllabus Sharing (Student Portal Phase 6.6)
- **Date:** 2026-12-16
- **Status:** Accepted
- **Context:** Teachers on Pro plans author Course Learning Outcomes (`analytics.clo_mapping`, ADR-062) and per-class Lesson Plans (`lms.lesson_plans`), while Students have no visibility into their personal outcome attainment or upcoming syllabus roadmap. Additionally, `GET /api/v1/classes/{id}/session-progress` previously checked tenant isolation without verifying student enrollment.
- **Decision:**
  1. **Personal CLO Mastery (`GET /api/v1/students/me/learning-outcomes`, Pro `analytics.clo_mapping`):**
     - Computes each outcome's attainment strictly from the authenticated student's own **published** assignment submissions (`IsGradePublished && Assignment.AreGradesVisibleToStudent(now)`) and **reviewable** exam attempts (`Exam.AreResultsVisibleToStudent(now) && Exam.ShowCorrectAnswers`).
     - Classifies attainment into `Achieved` (`>= 80%`), `NearTarget` (`60%–79.9%`), `NeedsImprovement` (`< 60%`), or `NoEvidence`.
     - **No peer comparison, class ranking, or leaderboards** (consistent with ADR-051 minor safety).
  2. **Opt-In Syllabus Sharing (`GET /api/v1/students/me/classes/{classId}/lesson-plan`, Pro `lms.lesson_plans`):**
     - Adds additive column `ClassGroups.ShareLessonPlanWithStudents` (`bool`, default `false`) so existing classes never unexpectedly expose draft teacher plans.
     - Teachers toggle sharing via `PUT /api/v1/classes/{classId}/lesson-plan/sharing` on `TeacherLogbookPage`.
     - When Pro & enabled, enrolled students get a read-only roadmap combining `LessonPlanItems`, real session progress (`Completed`/`Planned`), and linked unlocked non-archived materials.
  3. **IDOR Hardening:** `GetClassSessionProgressQueryHandler` now verifies active/on-hold/completed enrollment when the caller has role `Student`, returning `404` for unenrolled classes.
- **Consequences:** Minimal additive Teacher change (1 toggle + 1 column); strict privacy and entitlement isolation preserved.


---

## ADR-064: Student PWA Install (A2HS) & Safe Offline Read Cache (Student Portal Phase 7.5)
- **Date:** 2026-12-16
- **Status:** Accepted
- **Context:** Students access VinaExam heavily on mobile devices and occasionally experience unstable connectivity while checking class schedules or previously viewed material lists. Per ADR-060, `web/public/sw.js` already provides a lightweight shell for Teacher Offline Attendance (`offlineAttendanceQueue.ts`). Web Push (VAPID) is explicitly deferred in this release to avoid push infrastructure/key overhead.
- **Decision:**
  1. **Service Worker Hard Rules (`web/public/sw.js`, `vinaexam-shell-v2`):**
     - Precaches static shell only (`/`, `/offline.html`, `/site.webmanifest`, app icons).
     - **NEVER** caches `/api/*` requests, requests with an `Authorization` header, JWT tokens, exam papers, answer keys, or grade/score payloads.
     - Falls back to cached `/` (SPA shell) and then standalone `/offline.html` on offline navigation.
     - Preserves Teacher Offline Attendance (`offlineAttendanceQueue.ts`) untouched.
  2. **Scoped Safe Offline Read Cache (`web/src/lib/studentOfflineCache.ts`):**
     - Persists only non-sensitive student schedule (`ClassSessionDto[]`) and viewed learning materials list (`StudentMaterialItemDto[]`) in `localStorage`, scoped by `tenantId` and `userId`, with a `savedAt` timestamp.
     - **Cleared automatically on `logout()`** (`auth.tsx`) to protect shared devices.
  3. **Install Prompt (A2HS):**
     - `StudentPwaInstallBanner` listens for `beforeinstallprompt` (Chrome/Edge/Android) and shows a concise iOS Safari "Share → Add to Home Screen" hint when not in `standalone` mode; dismissible and mobile-first (`375px`).
  4. **Web Push (VAPID):** Deferred (no VAPID env vars or backend push tables added).
- **Consequences:** Zero new backend infrastructure or env vars; production deployment only requires standard HTTPS and `Cache-Control: no-cache` on `/sw.js`.

---

## ADR-065: Student Portal Phase 9 - Extensions, Session Journal, Parent Consent, Free Google Calendar 2-Way Sync, CLO Goals & Self-Study Groups
- **Date:** 2026-12-16
- **Status:** Accepted
- **Context:** Following Phases 6–8, the user explicitly approved implementing all six optional Phase 9 capabilities while staying **100% Free-tier** on Vercel (frontend) + Render (API) + Neon (PostgreSQL) and explicitly deferring a formal moderation policy for student self-study groups.
- **Decision:**
  1. **Assignment Extension Requests (`AssignmentExtensionRequests`):** Enrolled students request a new due date + reason (`Pending` → `Approved`/`Rejected`). Minimal Teacher approval queue added under `/api/v1/teachers/me/extension-requests` and `TeacherAssignmentsPage`. Approved extensions act as the student's effective due date for submission/late-penalty calculations and trigger an in-app notification.
  2. **Personal Session Study Journal (`StudentSessionNotes`):** Strictly private per-session notes (`Content`, `KeyTakeaways`) keyed by `(TenantId, ClassSessionId, StudentId)`; never exposed to teachers, parents, or peers.
  3. **Student-Consented Progress Sharing with Parents (`ParentStudentLinks` additive flags):** Adds `StudentShareGradesConsent`, `StudentShareAttendanceConsent`, `StudentShareScheduleConsent` (all default `true` for backward compatibility) + `ConsentUpdatedAt`. Students manage per-parent toggles in `ProfilePage`; `GetMyChildrenOverviewQueryHandler` enforces consent by redacting unconsented grade/attendance data.
  4. **Two-Way Google Calendar Sync (`UserCalendarConnections`):** Uses **100% Free Google Calendar API v3 OAuth 2.0** (no paid scheduler/webhook service; user-initiated sync + pull of external busy events). Push uses idempotent `extendedProperties.private.vinaexamKey` so repeated syncs update rather than duplicate events. When `Google:ClientSecret` / `Google:CalendarRedirectUri` are unset, the UI gracefully falls back to existing `.ics` export.
  5. **Personal CLO Learning Goals (`StudentOutcomeGoals`):** Students set personal `TargetPercent` (1–100), optional `TargetDate`, and `PersonalPlan` per `LearningOutcome` in `StudentResultsPage` (CLO tab). No peer comparison.
  6. **Student Self-Study Groups (`StudentSelfStudyGroups`, `StudentSelfStudyGroupMembers`):** Separate from teacher-managed `ClassStudyGroups`. Students in a class can create a group (auto-generated join code), join by code, or leave. Strictly minor-safe per ADR-051: roster displays **full names only** (never email/phone); no free-form 1-to-1 chat.
- **Consequences:** Six additive tenant-scoped tables + three additive columns on `ParentStudentLinks`; zero paid infrastructure; minimal Teacher/Parent touchpoints documented in `docs/features/student-portal-phase9.md`.

---

## ADR-066: Complete Parent Portal - Centralized Consent Scoping, Security Hardening & DB-Backed Parent–Teacher Messaging
- **Date:** 2026-12-16
- **Status:** Accepted
- **Context:** Prior to this release, the Parent role only had a single overview page (`ParentDashboardPage`) and reused `AdminInvoicesPage` for tuition billing. An audit also revealed critical authorization and consent gaps on shared endpoints (`GET /classes`, `GET /sessions`, `GET /sessions/ical`, `GET /students/{id}/profile`, `POST /contact-book/{id}/acknowledge`, `GET /classes/{id}/announcements|materials|assignments|logbook|session-progress|discussions`, `GET /invoices/{id}/installments`, and `POST /invoices/{id}/refund-requests`).
- **Decision:**
  1. **Centralized `ParentScopeHelper` (`Application/Features/ParentPortal/ParentScopeHelper.cs`):** All Parent queries and shared LMS/Billing handlers resolve linked children, per-child consent flags (`ShareGradesConsent`, `ShareAttendanceConsent`, `ShareScheduleConsent`), and enrolled class IDs through one helper. Parent ID is always taken from `ICurrentUser`, never trusted from client parameters.
  2. **End-to-End Consent & Publication Enforcement:**
     - `ShareScheduleConsent` gates classes, sessions, iCal export, learning materials, announcements, and assignments.
     - `ShareAttendanceConsent` gates attendance overview/history and redacts attendance figures on profile summaries and report cards.
     - `ShareGradesConsent` gates exam results, assignment scores, and published report cards (both list and PDF download).
     - Exam attempts obey `Exam.ResultPolicy` / `ResultsPublishedAt`; assignment scores obey `Assignment.AreGradesVisibleToStudent(now)` & `IsGradePublished`; report cards strictly require `Status == Published` and backend `certificates.pdf` entitlement on PDF export.
  3. **IDOR & Role Boundary Hardening:** Fixed missing Parent scoping across Classes, Sessions, iCal, Class Announcements/Materials/Assignments/Logbook/SessionProgress/Discussions, Contact Book Acknowledge (`VisibleToParent == true` enforced server-side), Invoice Installments, and Refund Requests (blocked for Parent and Teacher).
  4. **Parent–Teacher Two-Way Messaging (`parent_teacher_threads`, `parent_teacher_messages`):** Implemented as two tenant-scoped (`ITenantEntity`) tables with idempotent SQL migration (`docs/migrations/parent-portal-phase4.sql`) and React Query polling (15–20s) to preserve the **$0 infrastructure** model (no SignalR/Redis). Parents can only initiate threads with teachers of their linked children's enrolled classes.
  5. **Dedicated Parent Portal Frontend:** Added `ParentChildContext` (multi-child switcher persisted per parent user), `ParentSidebarNav`, `ParentBottomNav`, dedicated `ParentInvoicesPage` (reusing `InvoiceDocumentView`, zero Admin controls), and full route coverage under `/parent/*` with 100% `vi.json`/`en.json` parity.
- **Consequences:** Two additive tenant-scoped tables (`docs/migrations/parent-portal-phase4.sql`); zero new paid services or NuGet/npm packages; full compliance with `TenancyArchitectureTests`, `RateLimitingArchitectureTests`, and `localeParity.test.ts`.

---

## ADR-067: Trang khóa học chỉ lưu bố cục, dữ liệu gốc giữ nguyên bảng cũ
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Học liệu, bài tập và đề thi đã có bảng, quyền và lịch sử riêng.
- **Decision:** `ClassContentSection`/`ClassContentItem` trỏ tới bản ghi gốc, có số phiên bản chống ghi đè.
- **Consequences:** Không phải chuyển dữ liệu; cần bước đồng bộ cho bản ghi tạo từ màn cũ.

---

## ADR-068: Kho file có quyền đọc theo nơi sử dụng
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** URL Cloudinary công khai không thu hồi được.
- **Decision:** `FileAsset` + `FileAssetUsage`; mọi lượt đọc qua API và xét quyền của bản ghi đang dùng file.
- **Consequences:** Ẩn học liệu là khóa file. API chịu băng thông tải file, tối đa 10 MB mỗi file.

---

## ADR-069: Quyền nhân sự kiểm tra ở máy chủ theo chi nhánh
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** ADR-035 mô tả bộ quyền nhưng code không kiểm tra.
- **Decision:** `[RequireStaffPermission]` cho từng endpoint, `EnsureBranch` trong handler, bắt buộc 2FA với quyền tài chính và quản lý người dùng.
- **Consequences:** Nhân viên phải bật 2FA trước khi dùng các quyền này.

---

## ADR-070: Phiếu thu chi tách khỏi sổ cái học phí
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Sổ cái học phí chỉ ghi thêm và dùng để đối soát.
- **Decision:** `CashVoucher` là bảng riêng, hủy bằng trạng thái.
- **Consequences:** Báo cáo tổng hợp đọc từ hai nguồn.

---

## ADR-071: Chốt lương lưu nguyên bảng số liệu
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Lịch dạy và đơn giá có thể đổi sau khi trả lương.
- **Decision:** `PayrollPeriod` giữ bản chụp của tháng; phiếu lương chỉ in từ bản chụp.
- **Consequences:** Mở lại tháng sẽ tính lại từ dữ liệu hiện tại.

---

## ADR-072: Mở dần tính năng dùng chung FeatureCatalog
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Đã có gói và cấp riêng theo trung tâm.
- **Decision:** Tỷ lệ và nút tắt lưu trong `PlatformSettings`, xét trong `EntitlementService`; trung tâm được chọn ổn định theo mã băm.
- **Consequences:** Không có hệ thống cờ thứ hai. Tăng tỷ lệ không làm ai mất tính năng.

---

## ADR-073: Ghi chú phiên bản là dữ liệu toàn nền tảng
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Mọi trung tâm đọc cùng một nội dung.
- **Decision:** `ReleaseNote` không thuộc tenant, chỉ SuperAdmin ghi, lọc theo vai trò khi đọc.
- **Consequences:** Được liệt kê rõ trong ngoại lệ của test kiến trúc.

---

## ADR-074: Tự ký địa chỉ tải file thô của Cloudinary
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Gói Free chặn phát PDF công khai (401), và địa chỉ do `DownloadPrivate` của SDK tạo ra không đọc được file khi thử thật.
- **Decision:** API tự ký yêu cầu tới `raw/download` rồi chuyển nội dung cho người dùng.
- **Consequences:** Không phải đổi cài đặt bảo mật của tài khoản Cloudinary.

---

## ADR-075: Đăng nhập trùng thời điểm thì làm lại từ đầu
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Hai lần đăng nhập cùng lúc cùng sửa một dòng người dùng và một bên nhận 409.
- **Decision:** Giữ kiểm tra phiên bản, đọc lại tài khoản và chạy lại toàn bộ bước đăng nhập, tối đa 4 lần.
- **Consequences:** Bộ đếm nhập sai và mã khôi phục 2FA dùng một lần vẫn đúng.

---

## ADR-076: Kiểm tra đầu vào bằng link bí mật dùng một lần
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Khách tiềm năng chưa có tài khoản nhưng cần làm bài.
- **Decision:** Mã nằm sau dấu `#` của link và gửi trong thân yêu cầu, database chỉ lưu mã băm. Link có hạn 1–30 ngày, chỉ bắt đầu được một lần, hủy được. Link sai, hết hạn hoặc đã hủy đều trả cùng một lỗi 404.
- **Consequences:** Mã không lọt vào nhật ký máy chủ. Làm mất link thì phải tạo link mới.

---

## ADR-077: Câu cố định dùng phiên bản đã duyệt hiện hành
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Câu hỏi có thể được sửa sau khi đưa vào đề.
- **Decision:** Đề trỏ tới câu hỏi; phiên bản được chốt khi bắt đầu làm bài. Câu cố định được lấy trước, ma trận bốc phần còn lại.
- **Consequences:** Sửa câu hỏi có hiệu lực cho lượt làm sau, không đổi bài đã làm.

---

## ADR-078: Dữ liệu mẫu chỉ có ở trung tâm trống và xóa trọn gói
- **Date:** 2026-12-26
- **Status:** Accepted
- **Context:** Xóa nhầm dữ liệu thật là lỗi không thể khôi phục.
- **Decision:** Chỉ tạo khi trung tâm chưa có dữ liệu thật. Khi xóa, nếu có bản ghi thật đang dùng dữ liệu mẫu thì từ chối và không xóa gì.
- **Consequences:** Trung tâm phải gỡ phần dùng chung trước khi xóa được dữ liệu mẫu.
