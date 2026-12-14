# Tính năng Admin Console - Phase 2 (Quản trị đầy đủ 2.1 → 2.7)

> **English Summary:** Full Admin Console Phase 2 implementation covering complete user lifecycle management (profile edit, role change with sole-Admin guard & Google unlink, password reset link, force logout, 2FA recovery disable, soft delete with accounting guard, active session viewer/revoker, bulk actions), academic catalog CRUD & teacher workload, real operational dashboard & server-aggregated reports, center-wide broadcast announcements & email outbox monitor/retry, exam monitoring overview, and enhanced audit log filtering & CSV export.

## 1. User Stories
- **US-ADM-2.1 (Quản lý người dùng đầy đủ):** Là Admin, tôi muốn sửa hồ sơ, đổi vai trò (chặn hạ cấp Admin duy nhất, tự hủy liên kết Google khi nâng lên Admin), gửi link đặt lại mật khẩu, buộc đăng xuất, tắt 2FA hộ khi mất thiết bị, xóa mềm (chặn nếu còn hóa đơn/hoàn tiền chờ xử lý), xem/thu hồi từng phiên đăng nhập, và thực hiện thao tác hàng loạt (khóa, mở khóa, gán vào lớp).
- **US-ADM-2.2 (Danh mục đào tạo & Tải giáo viên):** Là Admin, tôi muốn sửa/xóa mềm khóa học (chặn khi còn lớp mở), phòng học (chặn khi còn buổi tương lai), môn học & chủ đề (kèm số lượng câu hỏi), và xem bảng tải giảng dạy theo giáo viên.
- **US-ADM-2.3 (Dashboard & Báo cáo thật):** Là Admin, tôi muốn xem số liệu vận hành thật (học viên đang học, lớp mở, doanh thu tháng, công nợ quá hạn, 8 hàng đợi cần xử lý, lịch hôm nay, kỳ thi sắp tới) và báo cáo tổng hợp có xuất CSV.
- **US-ADM-2.4 (Truyền thông & Email Outbox):** Là Admin, tôi muốn gửi thông báo toàn trung tâm (tất cả / vai trò / lớp / quá hạn học phí) qua in-app + email (biến `{name}`), và theo dõi/gửi lại các email lỗi trong Outbox.
- **US-ADM-2.5 & 2.7 (Giám sát thi & Nhật ký nâng cao):** Là Admin, tôi muốn tổng quan kỳ thi + hàng đợi kiểm duyệt, và lọc nhật ký theo người thực hiện, khoảng thời gian, sự kiện bảo mật kèm xuất CSV.

## 2. Hợp đồng API mới (Tất cả `Policies.AdminOnly`, tenant-isolated, rate-limited)

| Method & Route | Rate Limit | Mô tả |
|---|---|---|
| `PUT /api/v1/users/{id}` | `api-default` | Sửa tên hồ sơ user |
| `POST /api/v1/users/{id}/role` | `api-default` | Đổi vai trò (chặn hạ Admin duy nhất; gỡ Google link khi nâng lên Admin; thu hồi session) |
| `POST /api/v1/users/{id}/reset-password` | `api-default` | Gửi email chứa link đặt lại mật khẩu qua Outbox |
| `POST /api/v1/users/{id}/force-logout` | `api-default` | Thu hồi toàn bộ refresh token đang hoạt động |
| `POST /api/v1/users/{id}/disable-2fa` | `api-default` | Tắt 2FA hộ user khi mất thiết bị (bắt buộc `reason`, ghi audit + thông báo) |
| `DELETE /api/v1/users/{id}` | `api-default` | Xóa mềm user (chặn Admin duy nhất & user còn hóa đơn/hoàn tiền chưa tất toán) |
| `GET /api/v1/users/{id}/sessions` | `api-default` | Danh sách phiên đăng nhập đang hoạt động của user |
| `DELETE /api/v1/users/{id}/sessions/{sessionId}` | `api-default` | Thu hồi một phiên cụ thể |
| `POST /api/v1/users/bulk-action` | `api-default` | Thao tác hàng loạt (`Suspend`, `Unsuspend`, `EnrollToClass`) |
| `PUT/DELETE /api/v1/courses/{id}` | `api-default` | Sửa / xóa mềm khóa học |
| `PUT/DELETE /api/v1/classrooms/{id}` | `api-default` | Sửa / xóa mềm phòng học |
| `GET /api/v1/teachers/workload` | `api-default` | Tổng hợp tải giảng dạy theo giáo viên |
| `GET /api/v1/subjects/catalog`, `PUT/DELETE /api/v1/subjects/{id}`, `PUT/DELETE /api/v1/subjects/topics/{id}` | `api-default` | Quản lý môn học/chủ đề kèm số câu hỏi |
| `GET /api/v1/admin/dashboard` | `api-default` | Dashboard vận hành thật + 8 hàng đợi việc cần xử lý |
| `GET /api/v1/admin/reports/operations` | `heavy-export` | Báo cáo tổng hợp lớp, chuyên cần, vắng nhiều, kết quả thi, xu hướng ghi danh |
| `POST /api/v1/admin/announcements/broadcast` | `api-default` | Gửi thông báo toàn trung tâm (in-app + email tùy chọn) |
| `GET /api/v1/admin/emails/outbox`, `POST /api/v1/admin/emails/outbox/{id}/retry` | `api-default` | Xem nhật ký email Outbox & thử gửi lại |
| `GET /api/v1/admin/exams/overview` | `api-default` | Tổng quan giám sát thi cử & hàng đợi kiểm duyệt |

## 3. Ảnh hưởng dữ liệu & Migration
- **0 breaking changes, 0 migration bắt buộc**: toàn bộ tính năng tận dụng bảng/cột đa-tenant hiện có (`Users`, `RefreshTokens`, `UserExternalLogins`, `PasswordResetTokens`, `OutboxMessages`, `Notifications`, `AuditLogs`, `Courses`, `Classrooms`, `Subjects`, `Topics`).
- Mã lỗi mới bổ sung trong `docs/ERROR-CODES.md`: `LAST_ADMIN_CANNOT_BE_MODIFIED`, `USER_HAS_UNSETTLED_ACCOUNTING`.
