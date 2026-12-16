# Bảng Mã Lỗi Chuẩn (Error Codes - RFC 7807 `ProblemDetails`)

> **English Summary:** Authoritative catalog of stable machine-readable error codes emitted in `ProblemDetails.extensions["errorCode"]` across VinaExam APIs. Clients (React SPA, mobile, integrations) must branch on `errorCode` + HTTP status rather than matching localized text, and display `traceId` (matching response header `X-Request-Id`) so operators can correlate errors directly in Serilog logs.

---

## 1. Cấu trúc phản hồi lỗi chuẩn (`application/problem+json`)

Mọi phản hồi lỗi 4xx/5xx đều tuân theo chuẩn RFC 7807 kèm 2 trường mở rộng bắt buộc:
- **`errorCode`**: mã ổn định dạng `UPPER_SNAKE_CASE` (định nghĩa tại [`ErrorCodes.cs`](../src/VinaExam.Domain/Common/ErrorCodes.cs)).
- **`traceId`**: khớp tuyệt đối với HTTP response header **`X-Request-Id`** và trường `CorrelationId` trong Serilog / `AuditLogs`.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.4",
  "title": "Forbidden.",
  "status": 403,
  "detail": "Exam results are currently hidden by the instructor.",
  "instance": "/api/v1/attempts/9a8b.../result",
  "traceId": "4f8c9a12b6e4401fb9c23f7a1c02e9d1",
  "errorCode": "EXAM_RESULT_HIDDEN"
}
```

---

## 2. Danh mục Mã Lỗi Ổn Định

| Mã lỗi (`errorCode`) | HTTP | Ý nghĩa (Tiếng Việt) | Meaning (English) | Xử lý khuyến nghị ở Frontend |
| --- | :---: | --- | --- | --- |
| `VALIDATION_FAILED` | `400` | Dữ liệu đầu vào không hợp lệ (kèm `errors` theo từng trường). | Input validation failed (`errors` map by field). | Gắn lỗi vào đúng ô input qua `extractFieldErrors()`. |
| `AUTH_UNAUTHORIZED` | `401` | Chưa đăng nhập, JWT hết hạn, hoặc sai thông tin đăng nhập / bị khóa tạm thời. | Unauthenticated, expired token, or invalid credentials. | Tự động gọi `/auth/refresh` 1 lần; thất bại thì chuyển về `/login`. |
| `TWO_FACTOR_REQUIRED` | `401` | Tài khoản đã bật 2FA TOTP nên cần gửi kèm mã 6 chữ số hoặc mã dự phòng ở lần đăng nhập. | Account has 2FA enabled; retry login with `twoFactorCode`. | Hiển thị ô nhập mã Authenticator 6 số / recovery code ngay trên form đăng nhập. |
| `auth.google_disabled` | `401` | Nền tảng/tenant chưa bật Google hoặc cấu hình Client ID thiếu. | Google sign-in is disabled or not configured. | Ẩn nút; dùng email và mật khẩu. |
| `auth.google_admin_not_allowed` | `401` | Admin/SuperAdmin không được đăng nhập hay liên kết bằng Google. | Administrator Google sign-in/link is prohibited. | Gợi ý đăng nhập bằng email và mật khẩu. |
| `auth.google_email_unverified` | `401` | Google chưa xác minh email trong ID token. | Google ID token email is not verified. | Yêu cầu xác minh email với Google. |
| `auth.google_not_provisioned` | `401` | User chưa được cấp quyền và không đủ điều kiện tự đăng ký tại tenant. | User is not provisioned or eligible for self-registration. | Liên hệ quản trị viên trung tâm. |
| `auth.google_already_linked` | `409` | Google identity đã liên kết với user khác hoặc user đã có Google khác. | Google identity is already linked. | Đăng nhập tài khoản đang sở hữu liên kết hoặc liên hệ quản trị viên. |
| `auth.google_invalid_token` | `401` | ID token, audience, chữ ký, hạn hoặc nonce không hợp lệ. | ID token or one-time nonce is invalid. | Tải lại trang và bắt đầu Google sign-in lần nữa. |
| `auth.password_not_set` | `422` | Tài khoản chưa có mật khẩu; dùng Quên mật khẩu để đặt trước khi đổi/hủy liên kết Google. | Account has no password; use Forgot Password to set one. | Mở luồng Quên mật khẩu. |
| `AUTH_FORBIDDEN` | `403` | Đã đăng nhập nhưng không đủ vai trò hoặc không sở hữu tài nguyên. | Authenticated user lacks role/ownership permission. | Hiện thông báo không có quyền truy cập kèm `traceId`. |
| `TENANT_LOCKED` | `403` | Trung tâm đang ở trạng thái `Locked` (hết dùng thử / hết hạn gói, kèm `lockReason`). | Organization workspace is locked (expired trial/plan). | Admin chuyển sang `/admin/billing` để gia hạn; role khác báo liên hệ Admin. |
| `TENANT_SUSPENDED` | `403` | Trung tâm đã bị quản trị nền tảng tạm khóa (`Suspended`). | Organization has been suspended by platform admin. | Hiện màn hình thông báo liên hệ hỗ trợ nền tảng. |
| `TENANT_CONTEXT_MISMATCH` | `403` | Header `X-Tenant-Slug` lệch với `tenant_slug` trong JWT hiện tại. | Requested organization slug conflicts with JWT session. | Xóa phiên cũ hoặc điều hướng về đúng trung tâm của phiên. |
| `EXAM_RESULT_HIDDEN` | `403` | Giảng viên đang ẩn kết quả thi (`Hidden`) hoặc kỳ thi chưa đóng (`AfterExamCloses`). | Exam results are hidden or not yet released until close. | Hiện thông báo thân thiện thay vì coi là lỗi hệ thống. |
| `RESOURCE_NOT_FOUND` | `404` | Không tìm thấy bản ghi (hoặc bản ghi thuộc tenant khác - fail-closed chống dò ID). | Entity not found (or isolated in another tenant). | Hiện trạng thái không tìm thấy kèm nút quay lại. |
| `RESOURCE_CONFLICT` | `409` | Xung đột dữ liệu nghiệp vụ (trùng email, trùng mã, trùng lịch phòng/GV/học viên). | Business state conflict (duplicate code/email, schedule overlap). | Hiển thị rõ nguyên nhân xung đột, không tự động retry. |
| `CONCURRENCY_CONFLICT` | `409` / `412` | Bản ghi vừa bị người khác hoặc tiến trình nền cập nhật đồng thời (`xmin` / `ETag`). | Optimistic concurrency conflict (stale version). | Thông báo dữ liệu đã thay đổi và yêu cầu tải lại trang trước khi lưu. |
| `BUSINESS_RULE_VIOLATION` | `422` | Vi phạm quy tắc nghiệp vụ miền (ví dụ: vượt số lượt thi, quá hạn, số tiền hoàn vượt số đã đóng). | Domain business rule violation. | Hiển thị trực tiếp `detail` cho người dùng. |
| `EXAM_LOCKED_BY_ATTEMPTS` | `422` | Kỳ thi đã có học sinh làm bài nên không cho sửa ma trận/thời lượng/điểm đạt, hủy xuất bản hoặc xóa. | Exam already has attempts; core rules, unpublish, and delete are locked. | Gợi ý giáo viên chỉ sửa thông tin an toàn hoặc dùng thao tác Lưu trữ (`Archive`). |
| `EXAM_LATE_ENTRY_CLOSED` | `422` | Đã quá thời gian cho phép vào thi muộn (`LateEntryMinutes`) tính từ giờ mở đề (`StartsAt`). | Late-entry cutoff window has closed for new attempts. | Thông báo học sinh đã quá giờ vào phòng thi; liên hệ giáo viên nếu cần mở ngoại lệ. |
| `EXAM_RETAKE_COOLDOWN` | `422` | Chưa hết thời gian chờ (`CooldownMinutes`) kể từ lần nộp bài gần nhất. | Retake cooldown period has not elapsed since last submission. | Hiển thị thời điểm được phép thi lại (`nextRetakeAvailableAt`). |
| `RATE_LIMIT_EXCEEDED` | `429` | Vượt giới hạn tần suất request (kèm header `Retry-After` và trường `policy`, `retryAfterSeconds`). | Rate limit exceeded (includes `Retry-After` header). | Hiện thông báo đợi `retryAfterSeconds` giây rồi thử lại; **không** tự retry ngay. |
| `PUBLIC_CHAT_DISABLED` | `503` | Chatbot công khai đang tắt (`PublicChat__Enabled=false`) hoặc chưa cấu hình `Ai__ApiKey`. | Public landing chatbot is disabled or unconfigured. | Chuyển khung chat sang chế độ FAQ tĩnh kèm nút Zalo/Form liên hệ. |
| `PUBLIC_CHAT_DAILY_LIMIT_REACHED` | `503` | Chatbot công khai đã chạm trần lượt gọi AI trong ngày (`PublicChat__DailyRequestLimit`). | Public chatbot reached its global daily request cap. | Hiển thị thông báo lịch sự và gợi ý Zalo/Form liên hệ. |
| `PUBLIC_CHAT_UNAVAILABLE` | `503` | Nhà cung cấp AI tạm thời không phản hồi hoặc quá thời gian chờ. | Upstream AI provider temporarily failed or timed out. | Giữ khung chat hoạt động với FAQ tĩnh và nút Zalo/Form. |
| `LAST_ADMIN_CANNOT_BE_MODIFIED` | `422` | Không thể đổi vai trò, khóa hoặc xóa Admin đang hoạt động duy nhất của trung tâm. | Cannot demote, suspend, or delete the only active Admin in the organization. | Yêu cầu chỉ định thêm một Admin khác trước khi thao tác. |
| `USER_HAS_UNSETTLED_ACCOUNTING` | `422` | Không thể xóa người dùng còn hóa đơn chưa thanh toán hoặc yêu cầu hoàn tiền đang chờ xử lý. | Cannot delete user with unsettled invoices or pending refund requests. | Yêu cầu tất toán hóa đơn / xử lý hoàn tiền trước khi xóa mềm. |
| `PLATFORM_MAINTENANCE_ACTIVE` | `503` | Nền tảng hoặc trung tâm đang trong cửa sổ bảo trì (thao tác đọc và bài thi đang làm tại `/api/v1/attempts/*` vẫn được miễn trừ - ADR-038). | Platform or tenant maintenance window is active (read-only & active exam attempts remain exempt). | Hiển thị thông báo bảo trì kèm thời gian dự kiến hoàn tất (`estimatedEndsAtUtc`). |
| `SUPPORT_ACCESS_NOT_ENABLED` | `403` | Trung tâm chưa bật tùy chọn cho phép nhân viên VinaExam hỗ trợ truy cập (`AllowPlatformSupportAccess = false`, ADR-040). | Tenant has not opted in to Platform Support Access. | Yêu cầu Admin trung tâm bật tùy chọn cho phép hỗ trợ trước khi khởi tạo phiên. |
| `SUPPORT_ACCESS_READONLY_VIOLATION` | `403` | Phiên hỗ trợ truy cập đang ở chế độ chỉ đọc (`impersonation_readonly=true`), không cho phép thao tác ghi. | Support access session is currently read-only; write requests are blocked. | Chỉ đọc hoặc thực hiện nâng quyền ghi có xác nhận lại lý do. |
| `SUPPORT_ACCESS_FORBIDDEN_ACTION` | `403` | Hành động bị cấm tuyệt đối trong phiên hỗ trợ truy cập (mật khẩu, 2FA, bí mật thanh toán, đổi vai trò, xóa/xuất dữ liệu). | Action is strictly prohibited during support access impersonation. | Không hỗ trợ thao tác này qua impersonation; hướng dẫn Admin trung tâm tự thực hiện. |
| `SUPERADMIN_2FA_REQUIRED` | `403` | Tài khoản SuperAdmin chưa bật xác thực 2 bước (TOTP 2FA). | SuperAdmin account must enable TOTP 2FA before performing privileged actions. | Điều hướng SuperAdmin sang `/profile` để bật 2FA. |
| `LAST_SUPERADMIN_CANNOT_BE_MODIFIED` | `422` | Không thể khóa hoặc vô hiệu hóa tài khoản SuperAdmin hoạt động cuối cùng của nền tảng. | Cannot deactivate or lock the last active SuperAdmin account. | Tạo và kích hoạt thêm ít nhất 1 tài khoản SuperAdmin khác trước khi thao tác. |
| `ATTENDANCE_EDIT_LOCKED` | `422` | Buổi học đã quá thời hạn khóa sửa điểm danh (mặc định 7 ngày theo ADR-052); giáo viên cần nhập lý do sửa muộn hoặc nhờ Admin mở khóa. | Session attendance edit window has expired (default 7 days per ADR-052); teacher must supply a late-edit reason or request Admin unlock. | Hiện khung nhập lý do sửa muộn hoặc thông báo liên hệ Admin mở khóa buổi học. |
| `FILE_TYPE_NOT_ALLOWED` | `422` | Định dạng tệp tải lên không nằm trong danh sách cho phép hoặc nội dung (magic bytes) không khớp phần mở rộng. | Uploaded file extension is not in the allowed whitelist or file header magic bytes failed safety inspection. | Thông báo người dùng chỉ tải tệp đúng định dạng được phép (`pdf, docx, jpg, jpeg, png, webp, txt, zip`). |
| `FILE_TOO_LARGE` | `422` | Dung lượng tệp vượt giới hạn cho phép (10 MB/tệp đối với bài nộp). | Uploaded file exceeds the maximum allowed size limit (10 MB/file for assignment submissions). | Gợi ý nén tệp hoặc giảm độ phân giải ảnh trước khi tải lại. |
| `ASSIGNMENT_ATTACHMENT_LIMIT_EXCEEDED` | `422` | Đã đạt giới hạn tối đa 5 tệp đính kèm cho một bài nộp. | Maximum limit of 5 attachments per assignment submission reached. | Yêu cầu xóa bớt tệp cũ trước khi tải tệp mới. |
| `STORAGE_QUOTA_EXCEEDED` | `422` | Dung lượng lưu trữ của trung tâm đã chạm trần `MaxStorageBytes` theo gói dịch vụ. | Tenant storage quota (`MaxStorageBytes`) has been exceeded. | Thông báo học sinh/giáo viên liên hệ Admin trung tâm để giải phóng dung lượng hoặc nâng cấp gói. |
| `INTERNAL_SERVER_ERROR` | `500` | Lỗi ngoài dự kiến phía máy chủ (chi tiết ẩn, chỉ ghi Serilog theo `traceId`). | Unexpected server failure (stack trace redacted). | Hiện thông báo lỗi chung kèm mã **`X-Request-Id` / `traceId`** để người dùng gửi hỗ trợ. |

---

## 3. Quy ước Mở Rộng
- Khi thêm lỗi nghiệp vụ chuyên biệt ở GĐ 21-26, khai báo hằng số mới trong [`src/VinaExam.Domain/Common/ErrorCodes.cs`](../src/VinaExam.Domain/Common/ErrorCodes.cs), truyền vào `DomainException(message, ErrorCodes.X)` / `ForbiddenException(message, ErrorCodes.X)` / `ConflictException(message, ErrorCodes.X)`, và bổ sung 1 dòng vào bảng trên.
- Tuyệt đối không thay đổi chuỗi mã lỗi đã công bố (chỉ thêm mới để giữ tương thích ngược).
