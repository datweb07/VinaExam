# PROMPT TRIỂN KHAI VINAEXAM V3
## Nâng cấp motion landing page và chức năng LMS cho cả 5 vai trò

Bạn là kỹ sư full-stack chính kiêm product designer của VinaExam: SaaS đa trung tâm, .NET 8 Clean Architecture + MediatR, PostgreSQL 16, React 18 + Vite + Tailwind 3. Sản phẩm đã bàn giao và đang có khách dùng thật. Nhiệm vụ của bạn là **nâng cấp trên nền có sẵn, không viết lại**.

Mục tiêu đợt này:

1. **Landing page:** motion kể chuyện theo cuộn chuột, có chuyển cảnh nền trắng ↔ nền đen bằng cửa sổ trượt ngang.
2. **Chức năng:** bổ sung phần còn thiếu so với LMS và phần mềm quản lý trung tâm thực tế, cho Giáo viên, Học sinh, Phụ huynh, Admin trung tâm, Admin nền tảng.
3. **Kiểm thử:** kiểm toàn bộ màn hình và chức năng ở local bằng Docker Desktop, không chạm database production.

Trả lời, báo cáo và viết tài liệu bằng tiếng Việt. Code, tên biến và commit message bằng tiếng Anh.

---

## 1. QUY TẮC BẮT BUỘC (ưu tiên cao hơn mọi mục khác)

### 1.1. Không chạm database production (Neon)

- Chỉ dùng PostgreSQL trong `docker-compose.yml` (service `postgres`) và Testcontainers trong `tests/VinaExam.IntegrationTests`.
- Không đọc, ghi, migrate, `pg_dump` hay "chỉ SELECT kiểm tra" trên Neon. Nếu thấy connection string có `neon.tech` hoặc `supabase`, dừng lại và báo tôi.
- **Không gọi API production.** `VITE_API_BASE_URL` ở local luôn là `/api/v1`. Nếu frontend local trỏ sang `*.onrender.com` thì mọi thao tác test sẽ ghi vào database thật, dù bạn không hề có connection string.
- **Không `git push`, không merge vào `main`, không deploy.** Làm trên nhánh `feat/v3-lms-upgrade`, commit nhỏ theo từng phần. Push có thể kích hoạt auto-deploy, và bản preview có thể trỏ vào API thật.

Làm các chốt chặn sau **trước** khi viết tính năng:

1. Guard lúc khởi động: nếu environment là `Development` hoặc `Testing` mà host trong connection string không thuộc `localhost`, `127.0.0.1`, `::1`, `postgres`, `host.docker.internal` thì ném lỗi và không khởi động. Đặt guard trước migration, seeder và background worker. Viết unit test cho guard; bảo đảm Testcontainers vẫn chạy.
2. Script `scripts/check-local-env` (PowerShell và bash): quét các file `.env*`, fail nếu gặp `neon.tech`, `supabase`, `onrender.com` hoặc một khóa trong danh sách cấm ở 1.2.

### 1.2. Dùng env production cho dịch vụ web

Tôi sẽ cung cấp env từ Render và Vercel. **Không nạp nguyên file.** Chỉ chép các khóa được phép sang `.env.services.local` (đã được `.gitignore` bao phủ bởi mẫu `.env.*`).

| Nhóm | Khóa | Cách dùng ở local |
|---|---|---|
| Được phép | `Storage__Provider`, `Storage__Cloudinary*` | Upload vào thư mục gốc riêng. Hiện `CloudinaryFileStorageService` ghi cứng tiền tố `vinaexam/`; thêm option `Storage__CloudinaryRootFolder`, mặc định `vinaexam`, local đặt `vinaexam-dev`. Chỉ xóa file trong `vinaexam-dev/` |
| Được phép | `Ai__*` | Test thật tối đa khoảng 10 lượt gọi; còn lại dùng fake provider |
| Được phép | `Google__Enabled`, `Google__ClientId`, `Google__ClientSecret`, `VITE_GOOGLE_CLIENT_ID` | Cần có `http://localhost:5173` và `http://localhost:3000` trong Authorized origins. Nếu chưa có, ghi vào "việc cần tôi làm", không tự sửa Google Console |
| Chỉ khi tôi đồng ý | `Email__*` thật | Mặc định luôn dùng Mailpit (`http://localhost:8025`). Cần thử email thật thì hỏi tôi và chỉ gửi đến một địa chỉ tôi chỉ định |
| **Cấm** | `ConnectionStrings__*`, `DB_CONNECTION_STRING`, `MIGRATION_DB_CONNECTION_STRING`, `Database__*`, `DATABASE_URL` | Là database production |
| **Cấm** | `Jwt__SecretKey` | Token ký ở local bằng khóa thật sẽ hợp lệ trên production |
| **Cấm** | `Billing__SePayApiKey`, `PlatformBilling__SePayApiKey` | Test webhook bằng khóa dev có sẵn và payload giả lập gọi vào `localhost:8080` |
| **Cấm** | `VITE_API_BASE_URL`, `Observability__DiagnosticsApiKey`, `VITE_WEB3FORMS_ACCESS_KEY` | Lần lượt: trỏ sang API thật; khóa nội bộ; gửi form liên hệ thật |

- `docker-compose.override.yml` hiện chưa truyền biến dịch vụ vào container `api`. Tạo `docker-compose.services.yml` dùng `env_file: .env.services.local`, giữ `ConnectionStrings__Database` khai báo trong `environment` (giá trị này thắng `env_file`).
- Không in giá trị secret ra log, báo cáo, ảnh chụp, test hay commit.
- `web/index.html` và `web/public/gtag-init.js` gắn cứng Google Analytics production. Không gửi sự kiện khi hostname là `localhost` hoặc `127.0.0.1`.

### 1.3. Giữ an toàn cho hệ thống đang chạy

- Migration chỉ **thêm** (additive). Không đổi tên hoặc xóa cột, bảng, route, endpoint hay field DTO đang dùng. Route cũ phải redirect sang route mới.
- Mỗi migration EF phải kèm file SQL idempotent trong `docs/migrations/`, theo cách repo đang làm. Tôi sẽ tự chạy trên production.
- Giữ các bất biến đang có: `ITenantEntity` + global query filter, sổ cái append-only, `QuestionVersion` bất biến, 5 `UserRole` cốt lõi, consent của học sinh với phụ huynh, service worker không cache `/api/*`.
- Entity mới theo tenant phải qua `TenancyArchitectureTests`. Endpoint mới phải có policy phân quyền, rate limit và validator.
- Mọi chuỗi UI mới có đủ `vi.json` và `en.json` (test `localeParity` sẽ bắt lỗi). Dùng lại `web/src/components/ui/*` và CSS token, không tạo design system thứ hai.
- File nào trên 1.000 dòng mà bạn phải sửa nhiều (ví dụ `TeacherAssignmentsPage.tsx` 2.558 dòng, `Layout.tsx` 1.788 dòng) thì tách module trước rồi mới thêm tính năng.
- Không nói "đã xong" nếu chưa chạy. Phần nào không test được thì ghi rõ lý do.

---

## 2. HIỆN TRẠNG ĐÃ KHẢO SÁT

Repo có 556 HTTP action, 121 dòng `DbSet`, hơn 100 route frontend, 5 vai trò. Vitest hiện 30/30 pass và `npm run build` thành công. Tự chạy lại để lấy mốc của bạn, gồm cả `dotnet test`.

### 2.1. ĐÃ CÓ: không làm lại, chỉ được mở rộng

| Mảng | Đã có trong code |
|---|---|
| Thi | 7 loại câu hỏi, ma trận đề, đoạn văn và audio, trộn đề, mã truy cập, giới hạn vào trễ, cooldown, cộng giờ cho cá nhân, giám sát trực tiếp, can thiệp, chụp bằng chứng, chấm lại theo lô, phúc khảo, item analysis, đề mẫu, checklist trước khi phát hành |
| Ngân hàng câu hỏi | Thư mục, phạm vi chia sẻ, phiên bản, duyệt, import xlsx/csv, export, kiểm tra trùng, báo lỗi câu hỏi |
| Lớp học | Lịch định kỳ, phát hiện trùng, học bù, dạy thay, ngày nghỉ, bảo lưu/chuyển lớp/thôi học, danh sách chờ, mã tham gia, sổ đầu bài, giáo án, trợ giảng theo quyền, nhóm học tập, CLO |
| Điểm danh | Hàng loạt, QR động, vào lớp online, offline queue, khóa sửa theo hạn |
| Bài tập | Hạn nộp, phạt trễ, nộp lại, rubric, ngân hàng nhận xét, nhóm, xin gia hạn, công bố điểm theo đợt, file đính kèm của học sinh |
| Học liệu | `LearningMaterial` (chương dạng chuỗi, link/video/file bằng URL, archive), đánh dấu hoàn thành và yêu thích, nhân bản nội dung giữa các lớp |
| Học sinh | Dashboard, luyện tập, sổ lỗi sai, chuỗi ngày học, ghi chú buổi học, tìm kiếm toàn cục, Google Calendar, nhóm tự học, mục tiêu CLO, PWA |
| Phụ huynh | Dashboard nhiều con, lịch, điểm danh, xin nghỉ, học tập, kết quả, học bạ PDF, sổ liên lạc, nhắn tin, đặt lịch họp, hóa đơn VietQR |
| Admin trung tâm | Người dùng, duyệt đăng ký, danh mục, hóa đơn, trả góp, mã giảm giá, công nợ, thu định kỳ, sổ cái, lương theo buổi, lead tuyển sinh, chi nhánh, bộ quyền, báo cáo, thông báo, thùng rác, xuất dữ liệu, audit |
| Nền tảng | Tenant, CRM, signup, gói và override, doanh thu, dunning, coupon, đối tác, ticket, domain, cohort, backup, sự cố và trang trạng thái, bảo trì, giám sát AI, bảo mật, pháp lý, audit chain |

### 2.2. LỖI VÀ LUỒNG BỊ ĐỨT: sửa trước khi thêm tính năng

Tôi đã đối chiếu backend với frontend và thấy các điểm sau. Tự xác nhận lại từng điểm bằng cách mở code hoặc chạy thử, sau đó mới sửa.

| # | Vấn đề | Bằng chứng |
|---|---|---|
| B0 | **Học liệu giáo viên đã ẩn (archive) hoặc hẹn giờ mở vẫn hiện với học sinh** ở trang Tài liệu | `GET /students/me/materials` trong `StudentLmsSelfServiceFeatures.cs` không lọc `IsArchived`, `UnlockAt`; các handler khác có lọc. Kiểm tra thêm `StudentNavBadges.cs` và phần bài tập sắp hạn ở dashboard học sinh |
| B1 | Phụ huynh nhắn tin nhưng **giáo viên không có hộp thư để đọc và trả lời**. Thông báo dẫn giáo viên tới `/teacher/communications`, trang đó không gọi API thread | `ParentCommunicationFeatures.cs`; chỉ `ParentMessagesPage.tsx` gọi `messages/threads`, và route này chỉ cho Parent |
| B2 | Học sinh gửi yêu cầu ghi danh, bảo lưu, chuyển lớp nhưng **không có màn hình duyệt** | `GET /classes/enrollment-requests` và `POST .../resolve` không được frontend gọi |
| B3 | **Bộ quyền nhân sự chỉ được lưu, không được kiểm tra.** Kế toán được gán quyền vẫn không vào được, vì endpoint dùng `AdminOnly`. ADR-035 nhắc `IStaffPermissionService` nhưng interface này không tồn tại | `StaffPermissions.*` chỉ xuất hiện ở nơi khai báo và tạo preset |
| B4 | Khi dùng Cloudinary, **tải file bài nộp luôn trả 404** | `CloudinaryFileStorageService.OpenReadAsync` trả `null`; handler tải file ném `NotFoundException` |
| B5 | Xóa file không phải ảnh trên Cloudinary có thể không có tác dụng, vì upload dạng `raw` nhưng `DestroyAsync` không chỉ định resource type | Cùng file |
| B6 | **Dung lượng đã dùng của tenant luôn bằng 0**, nên cảnh báo và báo cáo dung lượng của nền tảng sai | `Tenant.AddStorageUsage` không được gọi ở đâu |
| B7 | Học liệu loại "File" chỉ cho dán URL, **không upload được**. Không sửa được `SortOrder`, `UnlockAt` dù entity có sẵn | `WorkspaceMaterialsTab.tsx`, `LearningMaterialDto` |
| B8 | Sau khi archive rồi tải lại trang, giáo viên không biết mục nào đang ẩn, vì DTO học liệu, bài tập, thông báo không trả `IsArchived` (UI giữ bằng state tạm) | `LmsLearningFeatures.cs` |
| B9 | Nhân bản lớp bỏ mất `UnlockAt`, nên nội dung đang hẹn giờ mở sẽ **mở ngay** ở lớp mới. Không sao chép file đính kèm của bài tập và đề thi | `CloneClassContentCommandHandler` |
| B10 | Local: API không phục vụ `/uploads` (không có `UseStaticFiles`); nginx không đặt `client_max_body_size` (mặc định 1 MB) nên upload lớn sẽ lỗi 413. Kiểm tra thêm quyền ghi thư mục `uploads` của container non-root | `LocalFileStorageService`, `web/nginx.conf`, `Dockerfile` |
| B11 | Token Google Calendar lưu dạng rõ trong DB | `UserCalendarConnection`; dùng Data Protection như khóa SePay của tenant, có xử lý token cũ |
| B12 | 10/14 ảnh khai báo trong `landingFacts.ts` không tồn tại (`role-*.webp`, `gallery-*`, `bg-*`, `dashboard-preview`) | `web/public/landing/` |
| B13 | Endpoint có nhưng **chưa có nút trên UI**: tắt 2FA; mở khóa sửa điểm danh; archive/unarchive đề thi; tạo yêu cầu hoàn tiền; gán lớp vào chi nhánh; gửi lại email xác minh đăng ký; trung tâm gửi ticket; bật/tắt cho phép hỗ trợ truy cập; chấp nhận điều khoản; nhóm học tập phía học sinh; sửa đối tác; nâng quyền phiên hỗ trợ; khóa khẩn cấp tenant | Dò endpoint không có lời gọi tương ứng trong `web/src` |

---

## 3. GIAI ĐOẠN 0: KHẢO SÁT VÀ NGHIÊN CỨU (chưa viết tính năng)

1. Đọc `docs/DECISIONS.md`, `docs/ARCHITECTURE.md`, `docs/DESIGN-TOKENS.md`, `docs/features/*`, sau đó đối chiếu với code. Khi tài liệu và code mâu thuẫn, tin code.
2. Dựng local, chạy toàn bộ test, chụp ảnh mốc các màn hình chính.
3. Nghiên cứu từ **tài liệu chính thức**: Moodle, Canvas (gồm Observer/Parent), Google Classroom; ít nhất hai phần mềm quản lý trung tâm Việt Nam; quy định hiện hành về dạy thêm và dữ liệu cá nhân. Ghi link và ngày truy cập. Không khẳng định tính năng của đối thủ nếu không có nguồn. Điểm khởi đầu:
   - Moodle: https://docs.moodle.org/en/Course_homepage (khối, ẩn, di chuyển, thao tác hàng loạt), https://docs.moodle.org/503/en/Grade_categories
   - Canvas Observer: https://community.canvaslms.com/t5/Canvas-Basics-Guide/What-is-the-Observer-role/m-p/4
   - Google Classroom: https://support.google.com/edu/classroom/answer/9849192
   - Motion: https://motion.dev/docs/react-scroll-animations
4. Viết `docs/AUDIT-V3.md` gồm ma trận: `Tính năng | Vai trò | LMS tham chiếu + link | Trạng thái (ĐÃ CÓ / CÓ MỘT PHẦN / BỊ ĐỨT / CHƯA CÓ) | Bằng chứng file:dòng | Quyết định | Ưu tiên`.
5. **Luật chống trùng:** trước khi thêm entity, endpoint hoặc trang, tìm theo cả tên tiếng Anh, tiếng Việt, `DbSet`, route và menu. Nếu đã có thứ phục vụ cùng mục đích thì mở rộng nó. Mỗi mục "CHƯA CÓ" phải kèm từ khóa đã tìm.

**Dừng tại đây**, gửi tôi tóm tắt tối đa một trang gồm phát hiện mới, thay đổi so với danh sách ở mục 5–6 và quyết định cần tôi chốt. Sau khi tôi duyệt, làm liên tục các giai đoạn sau; chỉ hỏi khi có quyết định không thể đảo ngược.

---

## 4. LANDING PAGE: MOTION KỂ CHUYỆN

### 4.1. Ý tưởng

Người xem cuộn qua **một ngày vận hành của trung tâm**: lớp học → kỳ thi → học phí → cả bốn vai trò cùng nhìn một dữ liệu. Nền đổi sáng ↔ tối là dấu ngắt chương, không phải hiệu ứng trang trí.

| Chương | Nền | Nội dung | Motion chính |
|---|---|---|---|
| 0. Mở đầu | Trắng | `HeroSection` | Tiêu đề hiện theo từng dòng qua mask; ảnh, giao diện mẫu và thẻ số liệu tách ba lớp chiều sâu khi cuộn |
| 1. Toàn cảnh | Trắng | `ProductShowcase` | Giữ cảnh 3D đang có, nối liền với chương sau |
| **→ Chuyển A** | Trắng → **đen** | | **Cửa sổ đen trượt từ phải sang trái** |
| 2. Ngày thi | Đen | Ma trận đề → mỗi học viên một đề → giám sát → kết quả | Cảnh ghim, **một** khung giao diện biến đổi qua 4 nhịp; có vệt sáng quét và chỉ số 01–04 |
| **→ Chuyển B** | Đen → **trắng** | | **Cửa sổ trắng trượt từ trái sang phải** |
| 3. Lớp học | Trắng | `FeatureTabs`, course builder mới, `QuestionDemo` | Khối bài học được kéo xếp thành khóa học theo tiến độ cuộn. Phần demo tương tác **không ghim** |
| **→ Chuyển C** | Trắng → **đen** | | Phải sang trái |
| 4. Học phí | Đen | Hóa đơn → VietQR → webhook → sổ cái tự khớp | Một đường nối được vẽ theo cuộn, trạng thái đổi tại từng nút |
| **→ Chuyển D** | Đen → **trắng** | | Trái sang phải |
| 5. Bốn vai trò | Trắng | `RoleShowcase`, bổ sung thẻ Phụ huynh | Dải ngang ghim, cuộn dọc đẩy ngang |
| 6. Quyết định | Trắng | `HowItWorks`, `PricingSection`, `FaqSection`, `FounderSection` | Rất ít motion, ưu tiên đọc và so sánh |
| 7. Kết | Đen | `SecuritySection`, `FinalCta` | Nền chấm halftone tụ dần thành hình, sau đó tới nút đăng ký |

Bạn có thể gộp hoặc đổi thứ tự nếu tốt hơn, nhưng phải giữ ít nhất **hai chu kỳ** trắng → đen → trắng và giữ mọi nội dung, link đang có.

### 4.2. Kỹ thuật chuyển cảnh

Tạo `web/src/components/landing/story/ChapterWipe.tsx`, tái dùng `ScrollStage` và các hằng số trong `motion.ts`:

- Khối cao khoảng `220svh`, bên trong là khung `sticky top-0 h-svh overflow-hidden` chứa hai lớp: chương hiện tại và chương kế tiếp.
- Lấy tiến độ bằng `useScroll({ target, offset: ['start start', 'end end'] })`.
- **Phải → trái:** lớp mới có `x` từ `100%` về `0%`, đồng thời nội dung bên trong có `x` từ `-100%` về `0%`. Mép cửa sổ quét qua còn chữ đứng yên và lộ dần, thay vì cả khối bay vào.
- **Trái → phải:** đảo dấu: lớp ngoài từ `-100%`, nội dung bên trong từ `100%`.
- Lớp cũ lùi nhẹ: dịch 8–12% cùng chiều quét, scale về khoảng 0.96. Mép cửa sổ có một đường sáng mảnh màu accent.
- Phân bổ tiến độ: 0–15% đứng yên, 15–75% quét, 75–100% giữ để đọc. Gắn trực tiếp với cuộn, **cuộn ngược phải chạy ngược chính xác**.
- Nội dung nằm trong DOM theo thứ tự đọc. Lớp đang bị che không được nhận focus.

Giữ thư viện `motion` đang có, dùng component `m` trong `LazyMotion`. Không thêm GSAP hay thư viện smooth-scroll. Không chặn, thay đổi tốc độ hoặc snap cưỡng bức thao tác cuộn.

### 4.3. Bỏ motion cơ bản

- `Reveal` (fade-up) đang được dùng lặp lại ở 8 file landing. Rà từng chỗ, rồi bỏ hẳn hoặc thay bằng motion có ý nghĩa: mask theo dòng, vẽ đường, đổi trạng thái giao diện, chuyển lớp chiều sâu, số chạy theo tiến độ.
- Không để hai section liền nhau dùng cùng một hiệu ứng. Không cho mọi thẻ cùng trồi lên.
- `docs/DESIGN-TOKENS.md` đang quy định dịch chuyển ≤ 24px và chạy một lần. Bổ sung ngoại lệ có tên "chapter transition" thay vì âm thầm vi phạm.

### 4.4. Tinh thần từ 6 ảnh tham khảo

Chỉ học nguyên tắc, **không sao chép ảnh, nhân vật, logo, câu chữ hay bố cục**:

| Ảnh | Học điều gì |
|---|---|
| Biệt thự tương lai | Thẻ thông tin nổi trên ảnh lớn, chồng lớp rõ |
| Đảo golf | Một vật thể chủ đạo, chiều sâu tiền/trung/hậu cảnh |
| Người ngồi dưới vệt sáng | Chương tối: một nguồn sáng, nhiều khoảng trống, chỉ số cảnh |
| Kính phát sáng | Điểm sáng dẫn mắt, thẻ số liệu nhỏ, chữ khổng lồ mờ phía sau |
| Sân padel | Tiêu đề tách ba cụm ngang màn hình, chủ thể đứng trước chữ |
| Núi chấm halftone | Đơn sắc, lưới mảnh, chất liệu chấm hợp phần bảo mật |

Giữ nhận diện VinaExam: `#0A070A`, `#FDFBFD`, royal `#134BCE`, neon `#3DFF8A` dùng rất tiết chế. Với 10 ảnh thiếu ở B12: dựng hình bằng giao diện sản phẩm thật, HTML hoặc SVG; nếu cần ảnh chụp thì lập danh sách kích thước và mô tả để tôi cung cấp. Không hotlink. Số liệu mẫu phải ghi "Dữ liệu minh họa" theo quy tắc trong `landingFacts.ts`.

### 4.5. Tiêu chí nghiệm thu landing

- **Dark mode:** `.dark .landing-stage-light` hiện cũng là `#0A070A`, nên cú quét sẽ biến mất. Định nghĩa nền tương phản riêng cho dark mode (ví dụ royal rất đậm) và thêm cặp màu vào `contrast.test.ts`.
- **Mobile dưới 768px:** vẫn có chuyển cảnh trắng/đen, bản ngắn hơn; dải ngang chuyển thành danh sách dọc. `.landing-scroll-stage` hiện bị ép `height:auto` ở mobile, cần xử lý. Dùng `svh`, thử thanh địa chỉ co giãn trên iOS.
- **Reduced motion** (hệ điều hành và lớp `html.reduced-motion` của ứng dụng): không ghim, không quét, đổi nền tĩnh, đủ nội dung.
- Header đổi màu đúng khi nằm trên chương tối. Link `#features`, `#demo`, `#pricing`, `#security`, `#faq`, `#contact` nhảy đúng chỗ; phím Tab, Page Down và Ctrl+F dùng bình thường.
- Chỉ animate `transform`, `opacity`, `clip-path`. Không `setState` theo từng khung cuộn.
- Lighthouse mobile trên bản build: Performance ≥ 85, Accessibility ≥ 95, CLS < 0.1, LCP ≤ 2.5s. Chunk `LandingPage` hiện 58,5 kB gzip; mục tiêu ≤ 80 kB.
- Chụp ảnh tại 0/25/50/75/100% của **mỗi** cú chuyển, cả cuộn xuống và cuộn ngược, ở 1440px và 390px. Mở ảnh ra xem, tự sửa nếu chữ bị cắt, chồng lớp hoặc có khung trống.

**Trong ứng dụng:** motion chỉ phục vụ thao tác (kéo thả, mở khối, đánh dấu xong, đổi tab), tối đa 200ms. Không đưa kể chuyện theo cuộn vào màn hình làm việc.

---

## 5. TRỌNG TÂM: TRANG KHÓA HỌC THEO KHỐI

Đây là yêu cầu quan trọng nhất về chức năng. Hai ảnh LMS đính kèm cho thấy lưới khóa học có tiến độ, và trang môn chia thành các khối như "Tài liệu tham khảo", "Chương 1", mỗi khối có file kèm nút "Đã xong". Làm được trải nghiệm đó, theo giao diện của VinaExam.

### 5.1. Thiết kế dữ liệu

Hiện học liệu, bài tập và đề thi là ba danh sách rời; chương chỉ là chuỗi `ChapterName`. Thêm lớp tổ chức nội dung **tham chiếu** tới dữ liệu cũ, không sao chép dữ liệu. Gợi ý, có thể điều chỉnh và ghi ADR:

- `ClassContentSection`: lớp, tiêu đề, mô tả, thứ tự, hiển thị, `AvailableFrom`, liên kết tùy chọn tới `LessonPlanItem`.
- `ClassContentItem`: khối, loại (`Material`, `Assignment`, `Exam`, `Page`, `Label`, `DiscussionTopic`, `OnlineSession`), ID tham chiếu, thứ tự, mức thụt lề, hiển thị (`Visible` / `Hidden` / `LinkOnly`), `AvailableFrom/Until`, quy tắc hoàn thành (`None` / `Manual` / `View` / `Submit` / `MinScore`).
- `ContentItemPrerequisite`: mục hoặc khối phải hoàn thành trước. Chặn vòng lặp.
- Tiến độ học sinh: chỉ một nguồn dữ liệu. Quyết định cách dùng tiếp `StudentMaterialProgress` thay vì tạo bảng thứ hai cùng ý nghĩa.
- `FileAsset`: kho file dùng chung cho học liệu, đề bài, thông báo; có kích thước, hash, người tải, nơi đang dùng. Thay dần `AttachmentsJson` dạng chuỗi tự do.
- Khung nội dung mẫu ở cấp `Course`, áp dụng cho nhiều lớp.

**Chuyển dữ liệu cũ:** mỗi `ChapterName` thành một khối, giữ thứ tự và trạng thái ẩn; bài tập vào khối "Bài tập"; đề đã giao cho lớp vào khối "Kiểm tra". Chạy lại nhiều lần không tạo trùng. Không mất mục nào, có test đếm trước và sau.

### 5.2. Giáo viên

- Route có ID (`/classes/:classId`), không chỉ dropdown. `/classes/workspace` cũ redirect. Các tab hiện có giữ nguyên; thêm tab **Nội dung** làm mặc định.
- Công tắc **Chế độ chỉnh sửa**. Khi bật: thêm khối ở bất kỳ vị trí nào, sửa tên tại chỗ, nhân bản, ẩn/hiện, xóa, kéo thả khối và mục giữa các khối. Luôn có thao tác thay thế bằng bàn phím và menu "Chuyển tới…".
- Nút **"+ Thêm hoạt động hoặc tài liệu"** mở bảng chọn: tải file, liên kết, video, trang nội dung, nhãn, bài tập, bài thi, chủ đề thảo luận, buổi học online. Tạo mới hoặc **chọn cái đã có**.
- Upload kéo thả nhiều file, có tiến trình, thử lại và báo lỗi từng file. Mở rộng `AssignmentAttachmentValidator` thành validator dùng chung; thêm `pptx`, `xlsx`, `mp3`, `m4a`; kiểm tra magic bytes và quota. Giới hạn kích thước phải khớp giữa UI, nginx, API và gói Cloudinary; tự tra giới hạn hiện hành của Cloudinary, kể cả việc phân phối PDF/ZIP. Video dài dùng link nhúng.
- Chọn nhiều mục để ẩn, hiện, chuyển hoặc xóa. Có hoàn tác sau khi ẩn hoặc xóa.
- Điều kiện truy cập: theo ngày, theo mục trước, theo điểm tối thiểu, theo nhóm. Luôn hiển thị câu tóm tắt dễ hiểu, ví dụ "Mở khi hoàn thành Quiz 1 từ 5 điểm".
- **Xem như học sinh:** chỉ đọc, không tạo tiến độ hay lượt làm bài giả.
- Bảng tiến độ lớp: học sinh × mục, lọc người chưa xong, nhắc bằng `targeted-notifications` có sẵn.
- Sao chép từng khối hoặc cả khóa, dời ngày hàng loạt theo ngày khai giảng, lưu thành mẫu. Sửa B9 cùng lúc.

### 5.3. Học sinh và phụ huynh

- **Khóa học của tôi:** dạng thẻ hoặc danh sách, ảnh bìa (tự sinh họa tiết nếu không có), % hoàn thành, giáo viên, tìm, lọc đang học/đã xong/đã ẩn, sắp xếp, ghim.
- Trang khóa học: mục lục bên trái (drawer trên mobile), khối gập mở, icon theo loại file, hạn nộp, trạng thái, nút **Đánh dấu xong / Đã xong**, nút **Học tiếp**.
- Xem PDF, ảnh, audio, video nhúng ngay trong trang, có mục trước/sau. Cập nhật CSP ở **cả** `web/vercel.json` và `web/nginx.conf`, chỉ mở đúng domain cần.
- Mục bị khóa hiển thị lý do. Mục bị ẩn không lộ tên.
- Phụ huynh xem cùng cấu trúc ở chế độ chỉ đọc, tuân theo consent, không có nút nộp.

### 5.4. Tiêu chí nghiệm thu

- *Given* giáo viên ẩn một khối, *when* học sinh hoặc phụ huynh mở trang khóa học, gọi API trực tiếp, tìm kiếm toàn cục, mở dashboard, trang học liệu/bài tập/bài thi, lịch iCal hoặc bấm thông báo cũ, *then* không nơi nào trả về nội dung đó. Dùng **một** hàm kiểm tra hiển thị ở Application, vì logic hiện đang chép lại ở nhiều handler và đã có chỗ bỏ sót (B0).
- *Given* bài tập đã có bài nộp hoặc bài thi đã có lượt làm, *when* giáo viên xóa mục khỏi khóa học, *then* chỉ gỡ khỏi bố cục, giữ nguyên bài nộp và điểm. Muốn xóa hẳn phải qua cảnh báo có số lượng và khôi phục được. Mở rộng thùng rác, hiện mới hỗ trợ 5 loại.
- *Given* hai giáo viên cùng sắp xếp, *then* người lưu sau nhận thông báo xung đột, thứ tự không bị trùng hay mất mục.
- *Given* giáo viên lớp khác hoặc tenant khác, *then* nhận 403/404 ở mọi endpoint.
- Tải trang khóa học 20 khối, 200 mục không có N+1; thêm vào `QueryPerformanceAndNPlusOneTests`.
- Nội dung rich text được làm sạch ở server. Không nhận HTML hoặc SVG upload để hiển thị trực tiếp.

---

## 6. DANH SÁCH NÂNG CẤP THEO VAI TRÒ

**P0** bắt buộc. **P1** làm trong đợt này sau khi P0 xanh. **P2** chỉ viết thiết kế ngắn trong `docs/BACKLOG-V3.md`, không code. "Dựa trên" là phần đã có phải tái dùng.

### 6.1. Giáo viên

| ID | Ưu tiên | Tính năng | Dựa trên |
|---|---|---|---|
| T1 | P0 | Trang khóa học theo khối (mục 5) | Workspace, học liệu, bài tập, đề thi |
| T2 | P0 | Hộp thư phụ huynh: đọc, trả lời, đánh dấu đã giải quyết, badge chưa đọc (B1) | `ParentTeacherThread` |
| T3 | P0 | Đính kèm file vào học liệu, đề bài và thông báo; kho file của tôi | `FileAsset`, storage |
| T4 | P0 | Bài tập sát thực tế: nháp, ngày mở, hạn nộp, **hạn chót**, kiểu nộp (chữ/file/link), loại và số file cho phép, số lần nộp | `Assignment` |
| T5 | P1 | Lưu lịch sử từng lần nộp; giao hoặc gia hạn riêng cho học sinh/nhóm | `AssignmentExtensionRequest`, nhóm |
| T6 | P1 | Trao đổi riêng trên bài nộp, trả file đã sửa, tải toàn bộ bài nộp dạng zip, chuyển nhanh học sinh trước/sau | Màn chấm, comment bank, rubric |
| T7 | P1 | Sổ điểm: cột và nhóm điểm tùy chỉnh, miễn điểm, bỏ điểm thấp nhất, sửa trực tiếp trên bảng, import CSV có xem trước, khóa kỳ điểm | `GradebookWeightConfig`, `GradeChangeLog`, nhập nhanh hiện có |
| T8 | P1 | Đề thi chọn câu cố định hoặc kết hợp ma trận; chia phần; in đề và đáp án PDF cho thi giấy; nhập điểm thi giấy | `ExamMatrixRule`, QuestPDF |
| T9 | P1 | Hiển thị công thức toán (KaTeX) trong câu hỏi, đáp án, lời giải | Question renderer |
| T10 | P1 | Tạo khối khóa học từ giáo án, gắn với buổi học | `LessonPlanItem` |
| T11 | P2 | Câu hỏi nhanh trên lớp; import Moodle XML/GIFT; đăng ký giờ có thể dạy | |

### 6.2. Học sinh

| ID | Ưu tiên | Tính năng | Dựa trên |
|---|---|---|---|
| S1 | P0 | Khóa học của tôi, trang khóa học, tiến độ, Học tiếp | Mục 5 |
| S2 | P0 | Trình xem tài liệu trong trang; sửa tải file (B4) | |
| S3 | P0 | Sau khi nộp: màn xác nhận, thời gian máy chủ, danh sách file, xem lại đúng bài đã nộp | `AssignmentSubmission` |
| S4 | P1 | Việc cần làm hợp nhất: bài tập, bài thi, học liệu bắt buộc, học phí; lọc quá hạn/hôm nay/tuần này | Dashboard, lịch |
| S5 | P1 | Lịch sử nộp, trao đổi riêng với giáo viên trên bài | T5, T6 |
| S6 | P1 | Nhóm học tập do giáo viên chia: thành viên, bài nhóm | `GET /students/me/study-groups` |
| S7 | P1 | Chứng nhận hoàn thành khóa học theo điều kiện (tiến độ, chuyên cần, điểm), có mã xác thực | Bộ sinh PDF, `/verify/:code` |
| S8 | P1 | Upload minh chứng xin nghỉ thay vì dán URL | `StudentLeaveRequest` |
| S9 | P2 | Ghi chú theo tài liệu; huy hiệu nhẹ, không xếp hạng công khai | |

### 6.3. Phụ huynh

| ID | Ưu tiên | Tính năng | Dựa trên |
|---|---|---|---|
| H1 | P0 | Nhắn tin hai chiều thật sự hoạt động (cùng T2), có file đính kèm | Thread hiện có |
| H2 | P0 | Xem khóa học của con ở chế độ chỉ đọc | Mục 5.3 |
| H3 | P1 | Ngưỡng cảnh báo cho từng con: vắng học, điểm dưới mức đặt, thiếu bài, sắp đến hạn học phí | `NotificationPreference`, giờ yên lặng |
| H4 | P1 | Bản tổng kết tuần qua email, chủ động bật, hủy một chạm | Outbox, consent |
| H5 | P1 | Đăng ký, tái ghi danh, bảo lưu, chuyển lớp thay con; theo dõi trạng thái | `StudentEnrollmentRequest`, A2 |
| H6 | P1 | Học phí gia đình: tổng nợ các con, lịch sử, biên nhận PDF. **Không** gộp nhiều hóa đơn vào một mã chuyển khoản nếu chưa chứng minh webhook đối soát đúng | Hóa đơn, sổ cái |
| H7 | P1 | Phiếu xác nhận từ trung tâm (tham gia hoạt động, sử dụng hình ảnh), lưu người xác nhận và thời điểm | Mẫu consent hiện có |
| H8 | P1 | Gửi góp ý hoặc khiếu nại tới trung tâm và theo dõi xử lý | Kiểm tra khả năng dùng lại mô hình ticket |

### 6.4. Admin trung tâm

| ID | Ưu tiên | Tính năng | Dựa trên |
|---|---|---|---|
| A1 | P0 | **Bộ quyền có hiệu lực thật** (B3): kiểm tra ở backend, giới hạn theo chi nhánh, menu ẩn theo quyền, thu hồi có tác dụng ngay. Admin gốc giữ toàn quyền | `StaffPermissionSet`, `UserPermissionGrant` |
| A2 | P0 | Hàng đợi duyệt ghi danh/bảo lưu/chuyển lớp: sĩ số, trùng lịch, công nợ trước khi duyệt (B2) | Endpoint có sẵn |
| A3 | P0 | Nối UI cho các endpoint trung tâm ở B13 | |
| A4 | P0 | Hồ sơ học viên: mã học viên, ngày sinh, SĐT, trường, khối, người giám hộ, liên hệ khẩn cấp; import có ánh xạ cột và xem trước. Hiện `User` chưa có các trường này | Hồ sơ học viên, import CSV |
| A5 | P1 | Khung nội dung chuẩn theo khóa học, cập nhật xuống lớp có xem trước thay đổi, không ghi đè phần giáo viên đã sửa | Mục 5.1 |
| A6 | P1 | Trang tuyển sinh công khai của trung tâm: khóa học, lịch, địa điểm, giáo viên, học phí; form đăng ký đổ vào lead | `AdmissionLead`, branding |
| A7 | P1 | Test đầu vào: gửi đề cho lead, chấm, gợi ý lớp | Lead, đề thi |
| A8 | P1 | Nhật ký chăm sóc lead, việc cần gọi lại, báo cáo chuyển đổi theo nguồn và tư vấn viên | Lead |
| A9 | P1 | Phiếu thu/chi, danh mục chi phí, tồn quỹ theo chi nhánh, báo cáo thu chi. **Không** trộn chi phí vào sổ cái học phí | Sổ cái, chi nhánh |
| A10 | P1 | Học phí theo buổi còn lại; tính giá trị bảo lưu/chuyển lớp/hoàn phí có diễn giải; yêu cầu hoàn tiền; biên nhận PDF | Hóa đơn, `HoldEnrollment` |
| A11 | P1 | Lương: theo buổi, theo giờ, theo sĩ số, phụ cấp, khấu trừ, chốt kỳ, phiếu lương | `TeacherPayRate` |
| A12 | P1 | Kỳ học/năm học; lịch phòng và tỷ lệ sử dụng; gộp/tách lớp | Lịch, `ScheduleConflictDetector` |
| A13 | P1 | Báo cáo khảo sát lớp, giữ ẩn danh và ngưỡng số phiếu tối thiểu | `ClassFeedbackSurvey` |
| A14 | P1 | Bắt buộc 2FA cho nhân sự có quyền tài chính hoặc quản lý người dùng | 2FA |
| A15 | P2 | Zalo ZNS, hóa đơn điện tử, máy chấm công: chỉ thiết kế interface, vì cần tài khoản trả phí | |

### 6.5. Admin nền tảng

| ID | Ưu tiên | Tính năng | Dựa trên |
|---|---|---|---|
| N1 | P0 | Đo dung lượng đúng (B6): cộng/trừ khi tải/xóa, tính lại dữ liệu cũ, áp quota cho mọi loại upload | `AddStorageUsage`, entitlement |
| N2 | P0 | Nối UI: nâng quyền phiên hỗ trợ, khóa khẩn cấp, sửa đối tác; hoàn chỉnh vòng ticket trung tâm ↔ nền tảng | B13 |
| N3 | P1 | Bật tính năng mới theo tenant hoặc theo tỷ lệ, có nút tắt nhanh | `FeatureCatalog`, override. Không tạo hệ thống cờ thứ hai |
| N4 | P1 | Mức sử dụng của từng tenant: người dùng hoạt động, tính năng đã dùng, bước onboarding còn thiếu, cảnh báo nguy cơ rời bỏ có giải thích | Cohort, CRM |
| N5 | P1 | Bảng tác vụ nền: lần chạy cuối, lỗi, chạy lại an toàn | Worker heartbeat, outbox |
| N6 | P1 | Ghi chú phiên bản hiển thị trong ứng dụng theo vai trò | Thông báo nền tảng |
| N7 | P1 | SLA ticket: thời gian phản hồi, quá hạn, mẫu trả lời | Support inbox |
| N8 | P1 | Bộ dữ liệu demo cho tenant mới, tạo và xóa sạch bằng một nút | Seeder. Không chạy trên tenant đã có dữ liệu thật |
| N9 | P2 | API key và webhook cho tenant; SSO; LTI/SCORM | |

### 6.6. Ràng buộc nghiệp vụ Việt Nam

- Theo bản tóm tắt tôi tra được, Thông tư 19/2026/TT-BGDĐT (hiệu lực 15/05/2026) sửa Thông tư 29/2024 và yêu cầu cơ sở dạy thêm công khai môn học, thời lượng, địa điểm, hình thức, lịch, danh sách giáo viên và mức thu trước tuyển sinh; ngoại ngữ, kỹ năng số và một số mảng khác nằm ngoài phạm vi. **Đọc văn bản gốc trước khi làm A6** và để trung tâm tự chọn trường công khai: https://thuvienphapluat.vn/documents/law.aspx?id=g%3DpnNE1Ua3Tm
- Luật Bảo vệ dữ liệu cá nhân 91/2025/QH15 có hiệu lực từ 01/01/2026. Với A4, H3, H7: chỉ thu trường cần thiết, ghi mục đích, giới hạn người xem, đưa vào luồng xuất và ẩn danh dữ liệu đang có. Dữ liệu trẻ em cần được rà kỹ cơ chế đồng ý.
- Không tự nhận trong UI là "tuân thủ pháp luật". Điểm chưa chắc đưa vào danh sách cần tư vấn pháp lý.
- Tiền là số nguyên VND, ngày giờ hiển thị theo múi giờ của tenant, tìm kiếm tên không phân biệt dấu.

---

## 7. THỨ TỰ THỰC HIỆN

| Giai đoạn | Nội dung | Điều kiện qua |
|---|---|---|
| 0 | Chốt chặn an toàn, khảo sát, `AUDIT-V3.md` | Tôi duyệt |
| 1 | Sửa B0–B11, B13 | Mỗi lỗi có test hồi quy fail trước, pass sau; lỗi chỉ thuộc UI dùng E2E |
| 2 | Trang khóa học theo khối và upload (mục 5) | Đủ tiêu chí 5.4 |
| 3 | P0 còn lại của các vai trò | E2E các luồng chéo vai trò xanh |
| 4 | Landing page (mục 4, gồm B12) | Đủ tiêu chí 4.5 |
| 5 | P1: giáo viên → học sinh → phụ huynh → admin trung tâm → nền tảng | Từng nhóm xanh mới sang nhóm sau |
| 6 | Kiểm thử toàn hệ thống (mục 8) | Báo cáo và bằng chứng đầy đủ |

Với mỗi tính năng: kiểm tra trùng → user story và ma trận quyền → domain + migration + SQL → handler + test → UI đủ 4 trạng thái (đang tải, trống, lỗi, có dữ liệu) → i18n → tự dùng thử bằng trình duyệt → commit. Ghi ADR tiếp từ **ADR-067**.

Nếu một phiên không đủ, dừng ở ranh giới một tính năng hoàn chỉnh, cập nhật `docs/PROGRESS-V3.md` (đã xong, đang dở, lệnh chạy tiếp) để phiên sau tiếp tục. Không để code dở dang, nút giả hay dữ liệu giả.

---

## 8. KIỂM THỬ TOÀN BỘ Ở LOCAL

### 8.1. Môi trường

```bash
docker compose up -d --build        # postgres, api, web, mailpit
docker compose ps
dotnet test VinaExam.sln            # Docker Desktop phải bật cho Testcontainers
cd web && npm ci && npm test && npm run build
```

- Web `http://localhost:3000`, API `http://localhost:8080`, Mailpit `http://localhost:8025`.
- Tài khoản seed nằm trong `DevDataSeeder.cs`. Tenant thứ hai: `/t/sunshine/vi/login`.
- Seeder hiện mỏng. Thêm dữ liệu **chỉ dành cho Development**: ít nhất 3 lớp, 25 học sinh, 1 phụ huynh có 2 con, bài nộp đủ trạng thái, hóa đơn đủ trạng thái, nhân sự có quyền giới hạn, khóa học nhiều khối có mục ẩn và mục khóa.
- Playwright chưa có trong `devDependencies`. Thêm vào và viết E2E trong `web/e2e/`. Chỉ nới rate limit cho profile test; vẫn chạy riêng bộ test rate limit.

### 8.2. Quét mọi màn hình

Lấy danh sách route từ `App.tsx`, không gõ tay theo trí nhớ. Với từng route và đúng vai trò, chạy ở 1440px và 390px, tự động ghi:

- Lỗi console, request 4xx/5xx ngoài dự kiến, trang trắng, tràn ngang, ảnh hỏng, chuỗi i18n chưa dịch, lỗi axe mức serious/critical.
- Ảnh chụp. **Mở ảnh ra xem**, không chỉ kiểm tra file tồn tại.
- Dark mode cho mọi route; tiếng Anh cho các màn hình mới hoặc đã sửa.

Sau đó thao tác thật từng chức năng: tạo, sửa, xóa, lọc, phân trang, nhập sai, tải lên/xuống, hủy giữa chừng, bấm hai lần, mất mạng.

### 8.3. Luồng E2E bắt buộc

1. Giáo viên tạo khối → tải PDF → thêm bài tập và đề thi → ẩn/hiện → học sinh học, nộp, thi → giáo viên chấm và công bố → phụ huynh thấy đúng điểm được công bố.
2. Mục ẩn hoặc chưa đến giờ không lộ qua mọi đường ở mục 5.4.
3. Phụ huynh nhắn tin → giáo viên nhận badge và trả lời → phụ huynh thấy.
4. Học sinh hoặc phụ huynh xin chuyển lớp → admin duyệt → lịch, sĩ số, công nợ cập nhật đúng.
5. Hóa đơn → webhook SePay giả lập, gửi lặp hai lần → chỉ ghi nhận một lần.
6. Kế toán có quyền tài chính vào được hóa đơn, không vào được người dùng. Thu hồi quyền → bị chặn ở request kế tiếp.
7. Trung tâm gửi ticket → nền tảng trả lời → trung tâm thấy, không thấy ghi chú nội bộ.
8. Người dùng tenant A thử ID của tenant B trên mọi endpoint mới.
9. Thi: tự lưu, mất mạng rồi nối lại, hết giờ tự nộp, nộp hai lần cùng lúc.
10. Landing: chuyển cảnh cả hai chiều cuộn, reduced motion, mobile, link neo, form liên hệ được mock.

### 8.4. Dịch vụ thật, chạy sau cùng

Chỉ khi `check-local-env` pass: Cloudinary (tải lên → tải về đúng nội dung → xóa thật cho ảnh, PDF, DOCX trong `vinaexam-dev/`), AI (mỗi chức năng một lượt), Google login. Ghi log đã che secret. Dọn mọi file test đã tạo.

### 8.5. Migration

Test hai đường: database trống, và database ở schema hiện tại có dữ liệu rồi nâng cấp. File SQL chạy hai lần liên tiếp không lỗi. Kết quả của file SQL và EF migration phải cùng schema.

Khi gặp lỗi: tìm nguyên nhân gốc, sửa, thêm test hồi quy, chạy lại nhóm liên quan; cuối cùng chạy lại toàn bộ. **Không** xóa, skip hoặc nới assertion để test xanh.

---

## 9. SẢN PHẨM BÀN GIAO

1. Code trên nhánh `feat/v3-lms-upgrade`, chưa push.
2. `docs/AUDIT-V3.md`, `docs/BACKLOG-V3.md`, ADR mới, tài liệu tính năng trong `docs/features/`.
3. `docs/TEST-REPORT-V3.md`: bảng `Màn hình/Chức năng | Vai trò | Cách test | Kết quả | Ảnh/Log | Ghi chú`, lệnh đã chạy và số test thật.
4. `docs/RELEASE-V3.md`: thứ tự chạy SQL trên production, biến môi trường mới, bước kiểm tra sau deploy, cách quay lui. Tôi sẽ tự thực hiện.
5. Báo cáo cuối tối đa một trang: đã xong, chưa xong và lý do, rủi ro còn lại, việc cần tôi làm.

Chỉ kết luận hoàn thành khi: mọi P0 đạt tiêu chí; `dotnet test`, Vitest, build và E2E đều xanh; không còn lỗi console hoặc 5xx chưa giải thích; P1 nào chưa làm được liệt kê rõ; và bạn xác nhận không có kết nối nào tới database hoặc API production trong suốt quá trình.

**Bắt đầu từ Giai đoạn 0.**
