# Tính năng B5: Bảo mật Tài khoản — 2FA TOTP & Quản lý Phiên Đăng nhập

> **English Summary:** RFC 6238 TOTP two-factor authentication (zero external dependencies, encrypted secret via PostgreSQL Data Protection ring, 8 single-use hashed recovery codes) plus active session listing and remote revocation for all authenticated users.

## 1. User Stories
- **US-B5.1 (2FA TOTP):** Là Admin/Giáo viên/Người dùng, tôi muốn bật xác thực 2 lớp bằng Google/Microsoft Authenticator và lưu 8 mã dự phòng để bảo vệ tài khoản khỏi lộ mật khẩu.
- **US-B5.2 (Quản lý phiên):** Là Người dùng, tôi muốn xem danh sách các phiên đăng nhập đang hoạt động (IP, ngày tạo, hạn) và thu hồi từ xa từng phiên hoặc toàn bộ thiết bị.

## 2. Quy tắc bảo mật & Tương thích ngược
- Tài khoản chưa bật 2FA (`TwoFactorEnabled = false`) đăng nhập hoàn toàn bình thường.
- Tài khoản đã bật 2FA: gọi `POST /api/v1/auth/login` không kèm `twoFactorCode` trả `401` với `errorCode = TWO_FACTOR_REQUIRED` để UI hiển thị ô nhập mã 6 số.
- Secret TOTP được mã hóa bằng `ITenantSecretProtector` (Data Protection key ring lưu trong PostgreSQL) và đánh dấu `[AuditMasked]` để không bao giờ lọt vào `AuditLogs`.
- Recovery codes chỉ hiển thị **đúng 1 lần** khi bật 2FA; DB chỉ lưu SHA-256 hash và xóa ngay mã đã sử dụng.

## 3. Ảnh hưởng dữ liệu cũ & Migration (Additive-only)
- Bảng `Users`: thêm `TwoFactorEnabled (bool, default false)`, `TwoFactorSecretEncrypted (varchar 512?)`, `TwoFactorRecoveryCodesHashJson (varchar 2000?)`.
