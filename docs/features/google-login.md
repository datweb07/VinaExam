# Đăng nhập Google cho Student, Teacher và Parent

## Mục tiêu và nguyên tắc

Bổ sung đăng nhập Google cho Student, Teacher và Parent theo từng tenant, đồng thời giữ nguyên đăng nhập email/mật khẩu. Admin trung tâm và SuperAdmin chỉ dùng email/mật khẩu. Thay đổi dữ liệu phải additive, giữ tenant isolation, trạng thái tài khoản, session/refresh-token family, audit, giới hạn tốc độ, i18n vi/en và giao diện hiện có.

Google Identity Services gửi ID token tới backend; backend xác minh chữ ký, issuer, audience, hạn token và `email_verified` trước khi dùng bất kỳ claim nào. Email/tên do trình duyệt gửi riêng không được tin cậy. Ảnh đại diện Google không được tải về, lưu hay hotlink.

## Bảng quyết định

| Điều kiện | Kết quả |
|---|---|
| `tenantSlug` thiếu/sai, tenant không tồn tại hoặc `Suspended` | Từ chối; không tìm user ngoài tenant. |
| Slug `platform` | Từ chối Google; nền tảng/admin vẫn đăng nhập bằng mật khẩu. |
| Tenant `Locked` | Áp dụng đúng giới hạn đăng nhập hiện có: người dùng thường bị chặn, hành vi Admin giữ nguyên theo LoginCommandHandler. |
| Google nền tảng chưa bật, thiếu Client ID, hoặc tenant tắt Google | Endpoint trả lỗi ổn định, không tạo liên kết/session; UI ẩn nút khi biết cấu hình. |
| Token không hợp lệ, sai audience/issuer/hết hạn | Từ chối `auth.google_invalid_token`; không ghi token vào log/audit. |
| `email_verified` không phải true | Từ chối `auth.google_email_unverified`. |
| Có liên kết cùng `(TenantId, Google, sub)` | Tìm đúng user tenant đó; nếu user là Admin/SuperAdmin, đã xóa, inactive, khóa hoặc status không cho phép thì từ chối theo quy tắc bên dưới; nếu hợp lệ thì phát hành session chung. Email Google có thể đã đổi. |
| Chưa liên kết, email chuẩn hóa khớp user tenant | Chỉ tự liên kết khi user chưa xóa/khóa, không phải Admin/SuperAdmin; Google đã xác minh email nên `PendingEmailVerification` được chuyển tiếp theo luồng đăng ký hiện có. Ghi `Auth.GoogleLinked`, rồi kiểm tra trạng thái và phát hành session chung. |
| User hiện tại có role Admin/SuperAdmin (kể cả từng liên kết lúc còn là Teacher) | Luôn từ chối bằng `auth.google_admin_not_allowed` và thông điệp “Tài khoản quản trị vui lòng đăng nhập bằng email và mật khẩu”. Khi nâng role lên Admin, thu hồi liên kết Google và ghi audit. |
| Không tìm thấy user; tenant không bật tự đăng ký hoặc role không nằm trong danh sách cho phép | Từ chối `auth.google_not_provisioned`, thông điệp “Tài khoản chưa được trung tâm cấp quyền, vui lòng liên hệ quản trị viên”. |
| Không tìm thấy user; tự đăng ký bật, role Student/Parent được cho phép (Teacher chỉ khi tenant cho phép), đã chấp nhận điều khoản | Tạo user trong tenant theo trạng thái/luồng approval hiện tại; không cho chọn Admin/SuperAdmin; họ tên lấy từ claim đã xác minh. Ghi audit và tái dùng thông báo/quy trình duyệt hiện hữu. |
| `PendingApproval` | Giữ nguyên lỗi/chờ duyệt hiện có; không phát hành session. |
| `Rejected`, `Suspended`, inactive, soft-deleted, lockout | Dùng cùng mã lỗi/thông điệp với đăng nhập mật khẩu; Google không làm mất trạng thái bảo vệ. Không áp dụng lockout do nhập sai mật khẩu. |
| Cùng `sub` ở hai tenant | Hai liên kết/user độc lập. Trong cùng tenant `sub` chỉ thuộc một user và mỗi user tối đa một liên kết Google. |
| Hủy liên kết khi user chưa đặt mật khẩu | Từ chối để tránh khóa tài khoản; hướng dẫn đặt mật khẩu trước. |
| Tài khoản Google-only thử đăng nhập bằng mật khẩu | Thực hiện giả băm và trả lỗi chung như sai mật khẩu; quên mật khẩu hiện tại vẫn cho phép đặt mật khẩu. |

## Quyết định cần chốt trước phần triển khai phụ thuộc

1. **Nonce chống replay:** mặc định đề xuất dùng nonce một lần do server phát hành, TTL ngắn, gắn với tenant và lưu/kiểm tra server-side. Nếu hạ tầng hiện tại không có nơi tiêu thụ nonce an toàn, cần ADR nêu rõ giới hạn và biện pháp thay thế trước khi bỏ.
2. **Teacher tự đăng ký bằng Google:** mặc định đề xuất chỉ cho phép khi tenant có `Teacher` trong `AllowedSelfRegRoles` (tenant quyết định; mặc định hiện tại chỉ Student), đồng thời vẫn áp dụng approval. Nếu không cho tự tạo, Teacher chỉ đăng nhập qua tài khoản/lời mời do trung tâm cấp.

## Luồng phiên và bảo mật

Tách phát hành phiên thành service dùng chung, để đăng nhập mật khẩu và Google áp dụng giống nhau các kiểm tra status/active, `LastLoginAt`, access token, refresh-token family và audit. Không đổi hành vi cũ của `LoginCommandHandler`. Google login kiểm tra vai trò hiện tại mỗi lần đăng nhập. API liên kết/hủy liên kết yêu cầu JWT và tenant context; endpoint public chỉ nhận ID token, slug, role dự kiến và xác nhận điều khoản, không nhận email/tên làm nguồn tin.

`User.PasswordHash` nullable cho Google-only; migration giữ nguyên hash cũ. Các luồng login, đổi mật khẩu, quên mật khẩu, import, mời và tích hợp khác phải xử lý null rõ ràng. Admin tenant điều khiển `AllowGoogleLogin`; cấu hình nền tảng dùng `Google:Enabled` và `Google:ClientId`.

## Audit và lỗi

Ghi `Auth.LoginGoogle`, `Auth.LoginGoogleFailed` (chỉ lý do/mã, không có token), `Auth.GoogleLinked`, `Auth.GoogleUnlinked`, `Auth.GoogleLinksRevoked` và sự kiện tạo user theo Google. Các mã lỗi ổn định gồm `auth.google_disabled`, `auth.google_admin_not_allowed`, `auth.google_email_unverified`, `auth.google_not_provisioned`, `auth.google_already_linked`, `auth.google_invalid_token`.

## Phạm vi giao diện và pháp lý

GIS chỉ tải lazy trên trang login/đăng ký khi tenant bật tính năng và frontend có Client ID. Login giữ nguyên form mật khẩu; thêm bước chọn role/đồng ý điều khoản khi cần. Profile cho biết liên kết và cho phép unlink có điều kiện. Cài đặt tenant có công tắc. Privacy/Terms vi/en nêu email, tên, `sub`, mục đích, quyền unlink, không lưu ảnh và việc quản trị không dùng Google.

## Kiểm thử chấp nhận

Unit/integration cần bao phủ bảng quyết định, tenant isolation, tự liên kết email đã xác minh, đăng nhập theo `sub` sau khi email đổi, role nâng thành Admin, nonce, trạng thái tài khoản, đăng ký/approval, mật khẩu null, unlink, rate limit, audit không chứa token. Frontend kiểm tra hiển thị nút theo cấu hình, thông điệp vi/en, và lazy loading GIS. CI dùng verifier giả, không gọi Google thật.
