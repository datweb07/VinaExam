# Interview Q&A — Google Login

## OIDC ID token là gì?

Là JWT Google phát hành sau khi xác thực người dùng, mang các claim danh tính. Backend kiểm tra chữ ký và hạn token; `iss` (issuer) xác nhận token do Google phát hành; `aud` (audience) phải bằng đúng Web Client ID của VinaExam để token của ứng dụng khác không dùng được.

## Vì sao dùng `sub` thay vì email?

`sub` là định danh ổn định của tài khoản Google, trong khi email có thể đổi. VinaExam dùng unique `(TenantId, Provider, ProviderSubject)` để cùng một Google account được liên kết độc lập trong từng trung tâm.

## Account-linking attack là gì và cách giảm rủi ro?

Đây là việc gắn nhầm danh tính ngoài vào user hiện hữu để chiếm tài khoản, thường do tin email do client gửi hoặc email chưa xác minh. Backend chỉ dùng claim từ ID token đã xác minh, yêu cầu `email_verified=true`, kiểm tra đúng tenant, dùng nonce một lần và chặn tài khoản quản trị.

## Vì sao admin không dùng Google?

Admin trung tâm và SuperAdmin là đường quản trị/khôi phục hệ thống, nên tiếp tục dùng email/mật khẩu. Khi user được nâng lên Admin, interceptor tự xóa liên kết Google và ghi audit.
