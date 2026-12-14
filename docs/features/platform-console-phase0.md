# Tính năng: Bảng điều khiển Quản trị Nền tảng - Phase 0 (Khung điều hướng SuperAdmin)

> **English Summary:** Replaces the single-link SuperAdmin sidebar with a 6-group collapsible Platform Operations navigation shell (`Overview`, `Customers`, `Revenue`, `Operations`, `Security & Compliance`, `Configuration`), live operational badges (`GET /api/v1/platform/nav-badges`), and a global organization quick-jump search bar, while keeping `/platform/tenants` 100% backward-compatible and leaving Tenant Admin/Teacher/Student/Parent/Landing UIs untouched.

## 1. User Stories

- **US-PLAT-001:** Là `SuperAdmin`, tôi muốn thanh điều hướng bên trái được gom thành 6 nhóm chức năng rõ ràng (thu gọn/mở rộng được và ghi nhớ trạng thái) để truy cập nhanh mọi phân hệ vận hành SaaS.
- **US-PLAT-002:** Là `SuperAdmin`, tôi muốn thấy huy hiệu số (live badges) ngay trên sidebar cho các hàng đợi cần chú ý: yêu cầu đăng ký chờ duyệt, hóa đơn SaaS chờ xác nhận, trung tâm trong hàng đợi xóa dữ liệu 30 ngày, và cảnh báo hệ thống (worker trễ/lỗi hoặc email outbox dead-letter).
- **US-PLAT-003:** Là `SuperAdmin`, tôi muốn có ô tìm kiếm nhanh toàn cục trên thanh trên cùng để gõ tên, slug hoặc email liên hệ và nhảy ngay tới trung tâm tương ứng bằng chuột hoặc bàn phím.
- **US-PLAT-004:** Là `SuperAdmin`, tôi muốn các đường dẫn cũ (`/platform/tenants`) tiếp tục hoạt động nguyên vẹn, đồng thời các đường dẫn mới (`/platform/signups`, `/platform/billing`, `/platform/audit-logs`, v.v.) đều được bảo vệ bằng `RoleGuard` chỉ cho phép `SuperAdmin`.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập | Rate Limit Policy | Mô tả |
|---|---|---|---|
| `GET /api/v1/platform/nav-badges` | `SuperAdminOnly` (`401` anonymous, `403` mọi role khác) | `api-default` | Trả về bộ đếm siêu dữ liệu cho sidebar: `pendingSignupsCount`, `pendingInvoicesCount`, `purgeQueueCount`, `systemAlertsCount`, `failedEmailsCount`, `staleWorkersCount`. |

### Nguyên tắc riêng tư theo thiết kế
- `GetPlatformNavBadgesQueryHandler` sử dụng `ITenantContext.BeginBypassScope("SuperAdmin querying platform sidebar badge counts (metadata counts only)")` và chỉ thực hiện `COUNT(*)` trên siêu dữ liệu (`TenantSignupRequests`, `PlatformSubscriptionInvoices`, `Tenants`, `OutboxMessages`) kết hợp `WorkerHeartbeatRegistry`. Tuyệt đối không đọc nội dung nghiệp vụ của tenant.

### Cấu trúc điều hướng SuperAdmin (`/platform/*`)
- **Tổng quan:** Dashboard nền tảng (`/platform`)
- **Khách hàng:** Trung tâm (`/platform/tenants`, `/platform/tenants/:id`), Yêu cầu đăng ký (`/platform/signups`)
- **Doanh thu:** Hóa đơn SaaS (`/platform/billing`), Gói & bảng giá (`/platform/plans`), Mã khuyến mãi (`/platform/coupons`)
- **Vận hành:** Sức khỏe hệ thống (`/platform/system`), Giám sát AI (`/platform/ai`), Thông báo & Bảo trì (`/platform/announcements`), Hàng đợi dữ liệu (`/platform/data-queue`)
- **Bảo mật & tuân thủ:** Tài khoản quản trị (`/platform/admins`), Trung tâm bảo mật (`/platform/security`), Điều khoản & đồng ý (`/platform/legal`), Nhật ký nền tảng (`/platform/audit-logs`)
- **Cấu hình:** Cài đặt nền tảng (`/platform/settings`)

## 3. Tiêu chí chấp nhận (Given / When / Then)

- **Given** người dùng đăng nhập với vai trò `Admin` trung tâm, `Teacher`, `Student` hoặc `Parent`
  **When** gọi `GET /api/v1/platform/nav-badges`
  **Then** API trả về `403 Forbidden`.
- **Given** người dùng chưa đăng nhập
  **When** gọi `GET /api/v1/platform/nav-badges`
  **Then** API trả về `401 Unauthorized`.
- **Given** `SuperAdmin` đăng nhập vào giao diện web
  **When** mở bất kỳ trang `/platform/*` nào
  **Then** sidebar hiển thị đủ 6 nhóm, tự động mở rộng nhóm chứa route hiện tại, hiển thị huy hiệu số khi bộ đếm > 0, và ô tìm kiếm toàn cục lọc nhanh trung tâm theo tên/slug/email.
- **Given** `SuperAdmin` truy cập `/platform/tenants`
  **When** trang tải xong
  **Then** toàn bộ chức năng cũ vẫn hoạt động bình thường; truy cập `/platform/signups`, `/platform/billing`, `/platform/audit-logs` mở trực tiếp đúng phân hệ tương ứng.

## 4. Ảnh hưởng dữ liệu & Migration

- **Migration:** Không thêm bảng hoặc cột mới.
- **Entitlement & dữ liệu cũ:** Không thay đổi; không chạm giao diện `Admin` trung tâm, `Teacher`, `Student`, `Parent`, hoặc `Landing`.
- **Kiểm thử tự động:** `PlatformNavBadges_EnforcesSuperAdminOnly_AndReturnsCountsForSuperAdmin` trong `tests/VinaExam.IntegrationTests/PlatformAndOnboardingTests.cs`, `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
