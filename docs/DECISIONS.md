# Architecture Decision Records (ADR)

Mỗi quyết định thiết kế quan trọng được ghi lại ngắn gọn: **bối cảnh → quyết định → đánh đổi**.
Mục đích: người đọc (và chính mình khi đi phỏng vấn) hiểu *vì sao*, không chỉ *cái gì*.

| #   | Quyết định                                              | Giai đoạn |
| --- | ------------------------------------------------------- | --------- |
| 001 | Clean Architecture 4 project                            | 0         |
| 002 | CQRS nhẹ với MediatR 12.x (bản Apache-2.0 cuối cùng)    | 0         |
| 003 | Tự quản lý User + `PasswordHasher<T>` thay vì Identity  | 0 (áp dụng ở GĐ1) |
| 004 | Mapster thay vì AutoMapper                              | 0         |
| 005 | SQL Server, nhưng giữ EF Core độc lập provider          | 0         |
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

## ADR-004: Mapster

**Quyết định.** Mapster (MIT, nhanh, gần như không cần cấu hình). AutoMapper từ v15 đã thương mại hóa. Với truy vấn đọc, ưu tiên **projection LINQ (`Select`/`ProjectToType`)** để EF chỉ SELECT các cột cần.

## ADR-005: SQL Server, nhưng EF Core độc lập provider

**Bối cảnh.** Đa số doanh nghiệp .NET tại VN dùng SQL Server; nhưng hosting miễn phí thường là PostgreSQL.

**Quyết định.**
- Chỉ **một chỗ** biết provider: `UseSqlServer(...)` trong `Infrastructure/DependencyInjection.cs`.
- Mapping bằng Fluent API, không dùng kiểu cột đặc thù (`nvarchar(max)`, `datetime2`...) nếu không cần; dùng `HasMaxLength`, `IsRowVersion`... để EF tự chọn kiểu phù hợp từng provider.
- Nếu bắt buộc raw SQL: gói trong một lớp riêng (sẽ có ở giai đoạn sau) và ghi chú rõ.

**Đổi sang PostgreSQL cần:** thay package + `UseNpgsql`, tạo lại migrations, thay cơ chế `RowVersion` (`xmin` của Postgres), rà lại raw SQL. Chi tiết trong `docs/DEPLOYMENT.md` (GĐ8).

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

**Bối cảnh.** JWT access token ngắn hạn (15–30 phút) nên cần refresh token lưu DB để duy trì phiên. Nếu refresh token bị đánh cắp, kẻ tấn công có thể dùng lại để lấy access token mới.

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

## ADR-015: An toàn đồng thời khi làm/nộp bài (`ActiveSlot` + `RowVersion`)

**Bối cảnh.** Hai tình huống tranh chấp (race condition) dễ gây bug nặng nhất trong hệ thống thi online: (1) học sinh bấm "Bắt đầu thi" 2 lần cùng lúc sinh ra 2 bài thi song song; (2) 200 học sinh nộp cùng lúc hoặc học sinh bấm nộp trùng lúc `AutoSubmitExpiredAttemptsWorker` chạy gây chấm trùng hoặc lỗi 500.

**Quyết định.**
- **1 attempt `InProgress` duy nhất (độc lập DB provider)**: Thay vì dùng filtered unique index đặc thù T-SQL (`WHERE Status = 'InProgress'`), `ExamAttempt` có cột `ActiveSlot` (`Guid.Empty` khi `InProgress`, đổi thành `Id` khi đã nộp) + `UNIQUE INDEX (ExamId, StudentId, ActiveSlot)`. Chạy y hệt trên SQL Server lẫn PostgreSQL. Nếu 2 request `start` va nhau, request thứ 2 bắt `DbUpdateException` và trả về attempt đang chạy.
- **Nộp bài idempotent + Optimistic Concurrency**: `ExamAttempt` có `RowVersion` (`IsRowVersion()`). Nếu request nộp bài đã thấy `IsFinished == true` thì trả ngay kết quả cũ; nếu 2 request cùng chấm đồng thời, SQL Server chỉ cho 1 request update thành công, request còn lại bắt `DbUpdateConcurrencyException`, xóa change tracker và đọc lại kết quả đã lưu trả HTTP 200.
- **Chấm điểm một phần `MultipleChoice`**: `netCorrect = correctSelected - wrongSelected`; điểm = `Points * (netCorrect / totalCorrect)` nếu `netCorrect > 0`, ngược lại `0`. Công bằng cho người biết một phần và chặn hành vi tích chọn tất cả đáp án.

## ADR-016: Sổ cái học phí bất biến (Append-only Ledger) & SePay Idempotency

**Bối cảnh.** Dữ liệu tài chính không được phép sửa đè hoặc xóa để tránh thất thoát/sai lệch đối soát. Webhook ngân hàng (SePay) có thể gửi lại nhiều lần cùng một giao dịch khi mạng chập chờn.

**Quyết định.**
- Mọi biến động tiền (`Charge`, `Discount`, `Payment`, `Refund`) đều ghi thành dòng mới trong `LedgerEntries` (append-only). `AuditableEntityInterceptor` chặn cứng mọi thao tác `Modified`/`Deleted` lên `LedgerEntry`.
- `LedgerEntry.IdempotencyKey` có `UNIQUE INDEX` độc lập DB provider (ví dụ `SEPAY-<RefCode>`). Nếu webhook SePay gọi trùng 2 lần (kể cả đồng thời), hệ thống chỉ ghi tiền đúng 1 lần và trả HTTP 200 idempotent.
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
- **Ranh giới bảo mật `.env` Frontend:** Mọi API key/secret (`SePay`, `SMTP`, `Cloudinary`, `JWT`, `SQL Server`) chỉ tồn tại ở backend (`D:\VinaExam\.env`). `web/.env.example` chỉ chứa cấu hình công khai `VITE_API_BASE_URL=/api/v1` vì Vite nhúng mọi biến `VITE_*` thẳng vào JS bundle trình duyệt.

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
- **Weighted Suspicion Score:** Mỗi sự kiện chống gian lận có trọng số riêng (`ConcurrentSession` +40, `DeviceOrIpChanged` +30, `CopyPasteAttempt` +20, `TabSwitch` +15, `WindowBlur` +10, `RightClick`/`WindowResize` +5) thay vì đếm cào bằng, giúp giáo viên sắp xếp ưu tiên bài rủi ro cao nhất.
- **Chấm tay & Phúc khảo:** Mọi cập nhật điểm tự luận và quyết định phúc khảo đều chạy trong cùng transaction tính lại `ExamAttempt.Score`, ghi `AuditLog` và tạo `Notification` cho học sinh.

## ADR-021: Sổ điểm Tổng hợp (Gradebook) & Xuất lịch iCal (`.ics`)

**Bối cảnh.** Một hệ thống LMS cần gộp nhiều nguồn điểm (chuyên cần, bài tập, bài thi, điểm quá trình) thành điểm tổng kết minh bạch theo trọng số từng lớp và cho phép người dùng đồng bộ lịch học vào Google/Apple Calendar.

**Quyết định.**
- **Gradebook On-Read Aggregation (`GradebookCalculator`):** Thay vì đồng bộ/nhân bản điểm tổng kết vào cột cache dễ lệch khi giáo viên sửa điểm thành phần, sổ điểm tổng hợp chuẩn hóa 4 thành phần về thang `0–10` và nhân trọng số cấu hình trong `GradebookWeightConfigs` (bắt buộc tổng bằng 100%).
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
- **Shared Database, Shared Schema + Cột `TenantId` (Denormalized):** Mọi bảng nghiệp vụ (kể cả bảng con bị truy vấn trực tiếp qua `DbSet<T>`) đều có cột `TenantId` làm cột dẫn đầu trong các composite/unique index. 5 bảng có thể tồn tại ở cấp nền tảng (`Users`, `RefreshTokens`, `PasswordResetTokens`, `AuditLogs`, `OutboxMessages`) dùng `Guid? TenantId` (`IOptionalTenantEntity`); 31 bảng thuần tenant dùng `Guid TenantId` (`ITenantEntity`); bảng `Tenants` là bảng toàn cục.
- **Kết hợp Global Query Filter (`IsDeleted` + `TenantId`) & Interceptor:** EF Core 8 chỉ cho phép 1 `HasQueryFilter` mỗi entity nên `AppDbContext` gộp cả 2 điều kiện vào một biểu thức tham số hóa theo `ITenantContext` (fail-closed: nếu chưa resolve được tenant thì trả 0 dòng). `TenantSaveChangesInterceptor` tự động gán `TenantId` khi `Added` và chặn mọi ghi/sửa/xóa chéo tenant ở tầng persistence.
- **Tránh bẫy `.IgnoreQueryFilters()`:** Cấm gọi `.IgnoreQueryFilters()` trần trong các handler nghiệp vụ (vì sẽ vô tình tắt luôn lọc tenant); thay bằng extension `IncludeSoftDeletedForTenant(tenantContext)` và bảo vệ bằng **Architecture Test tự động** (`TenancyFilterCoverageTests` + `NoRawIgnoreQueryFiltersOutsideApprovedFiles`).
- **Trùng Email giữa các Tenant & Bẫy `NULL` của PostgreSQL:** Dùng **2 partial unique index** trên `Users`: `(TenantId, NormalizedEmail) WHERE "TenantId" IS NOT NULL` và `(NormalizedEmail) WHERE "TenantId" IS NULL` (chặn 2 SuperAdmin trùng email). Tenant khi đăng nhập được resolve từ subdomain hoặc `/t/{slug}` / `X-Tenant-Slug` (mặc định `default`); sau khi đăng nhập, `TenantId` chỉ lấy từ signed JWT claim `tenant_id`.
- **SuperAdmin & Background Jobs:** `SuperAdmin` nằm ngoài mọi tenant (`TenantId == null`), chỉ bypass filter trong `using (tenantContext.BeginBypassScope("reason"))` tường minh có log. Các `BackgroundService` (`AutoSubmitExpiredAttemptsWorker`, `OverdueInvoiceReminderWorker`, `OutboxEmailWorker`) lặp qua danh sách tenant `Active`, bỏ qua tenant `Suspended`, và tạo DI scope + `SetTenant` riêng cho từng tenant.

**Đánh đổi.**
- *So với Database-per-Tenant:* Tiết kiệm chi phí hạ tầng, migration 1 lần cho toàn nền tảng, chạy mượt với 1 DB PostgreSQL free-tier và `docker compose up`. Đánh đổi là cô lập ở tầng logic ứng dụng (phải có test cô lập + architecture test bắt buộc làm lưới an toàn thay cho cô lập vật lý; nếu sau này cần mức cô lập cao hơn có thể bật thêm PostgreSQL Row-Level Security trên chính cột `TenantId` đã có).

## ADR-024: Đăng ký Trung tâm (`/signup`) - Xác thực Email trước khi Duyệt & Khởi tạo Tenant trong 1 Transaction

**Bối cảnh.** Cho phép trung tâm/trường học mới tự nộp đơn đăng ký thuê hệ thống công khai tại `/signup` mà không bị spam hàng chờ SuperAdmin, không lộ mật khẩu sớm, và không bao giờ sinh ra "tenant mồ côi" (có `Tenant` nhưng thiếu Admin/cấu hình mẫu) nếu xảy ra lỗi giữa chừng.

**Quyết định.**
- **Xác thực email trước khi vào hàng chờ SuperAdmin:** Đơn mới ở trạng thái `PendingEmailVerification` (token 1 lần SHA-256 hạn 24h, resend tối đa 3 lần) và **chưa thông báo cho SuperAdmin**. Chỉ sau khi xác thực email thành công mới chuyển `PendingApproval` (hoặc tự duyệt sang `Approved` nếu `TenantSignup:AutoApprove=true`), giúp lọc toàn bộ bot/email giả ngay từ cổng ngoài. Không thu thập mật khẩu ở bước đăng ký - đại diện tự đặt mật khẩu qua thư mời dùng 1 lần sau khi được duyệt.
- **Khởi tạo nguyên tử trong 1 Transaction (`ProvisionApprovedTenantAsync`):** Khi SuperAdmin duyệt, trong **duy nhất 1 `SaveChangesAsync()`** hệ thống tạo `Tenant` (kèm gói `Trial`/`Standard`), tạo `TenantInvitation` cho Admin đầu tiên, seed sẵn `Subject`/`Course` mẫu, đẩy email lời mời vào `OutboxMessages`, ghi `TenantSignupStatusHistory` & `AuditLog`, và cập nhật `TenantSignupRequest.Status = Approved` có bảo vệ `xmin` Optimistic Concurrency. Nếu 2 SuperAdmin bấm duyệt đồng thời, yêu cầu thứ 2 nhận `409 Conflict` và tuyệt đối không tạo 2 tenant trùng.
- **Đánh đổi:** Người đại diện cần thêm 1 bước click xác thực email trước khi đơn vào hàng chờ; đổi lại hàng chờ SuperAdmin sạch rác và dữ liệu khởi tạo tenant luôn nhất quán tuyệt đối (ACID).
