# Tính năng: Bảng điều khiển Quản trị Nền tảng - Phase 1 (Nối UI Backend đã có & Bỏ giá trị gán cứng)

> **English Summary:** Wires UI workflows for all previously backend-only platform endpoints (`PUT /limits`, `PUT /plan`, `POST /prevent-purge`), removes hardcoded suspend reasons and 7-day trial extensions, upgrades the organization list, SaaS invoice reconciliation, and platform audit logs with server-side filters and `heavy-export` CSV downloads, and refactors `PlatformTenantsPage.tsx` (1076 lines) into modular components under `web/src/pages/platform/`.

## 1. User Stories

- **US-PLAT-101:** Là `SuperAdmin`, khi tạm khóa một trung tâm, tôi phải nhập lý do cụ thể, thấy trước số người dùng sẽ bị thu hồi phiên, nhập lại slug xác nhận, và chọn có gửi email thông báo tới Admin trung tâm hay không.
- **US-PLAT-102:** Là `SuperAdmin`, tôi muốn gia hạn dùng thử linh hoạt từ `1–90` ngày kèm lý do (thay vì gán cứng 7 ngày).
- **US-PLAT-103:** Là `SuperAdmin`, tôi muốn chỉnh giới hạn `MaxUsers` và `MaxStorage` trực tiếp (`PUT /limits`), xem % đang dùng và nhận cảnh báo rõ ràng nếu giới hạn mới thấp hơn mức đang dùng.
- **US-PLAT-104:** Là `SuperAdmin`, tôi muốn phân biệt rõ giữa *Chuyển gói theo danh mục* (`POST /switch-plan`) và *Cấp gói trực tiếp / Khuyến mãi* (`PUT /plan`) kèm ngày hết hạn gói cụ thể.
- **US-PLAT-105:** Là `SuperAdmin`, tôi muốn bật/tắt công tắc *Không tự động xóa dữ liệu* (`POST /prevent-purge`) kèm lý do và ngày xem xét lại, đồng thời thấy ngày dự kiến purge (30 ngày sau khi `Locked`).
- **US-PLAT-106:** Là `SuperAdmin`, tôi muốn lọc, sắp xếp và xuất CSV cho danh sách trung tâm, hóa đơn SaaS (có chi tiết + xác nhận thủ công bắt buộc mã giao dịch ngân hàng & ghi chú + `Idempotency-Key`), và nhật ký nền tảng (xem diff JSON trước/sau).

## 2. Ma trận phân quyền & Hợp đồng API

Tất cả endpoint dưới đây đều yêu cầu `Policies.SuperAdminOnly` (`401` anonymous, `403` cho Admin trung tâm / Teacher / Student / Parent).

| Method & Route | Rate Limit Policy | Thay đổi / Mô tả |
|---|---|---|
| `GET /api/v1/platform/tenants` | `api-default` | Hỗ trợ lọc `search`, `status`, `planCode`, `expiringSoon`, `nearLimit`, `sortBy`, `sortDesc`; bổ sung siêu dữ liệu `preventAutoPurge`, `lockedAt`, `lockReason`, `lastActivityAt` (tính bằng 1 query `GROUP BY`, không N+1). |
| `GET /api/v1/platform/tenants/export.csv` | `heavy-export` | Xuất CSV (UTF-8 BOM, chống CSV formula injection) theo đúng bộ lọc đang chọn. |
| `POST /api/v1/platform/tenants/{id}/suspend` | `api-default` | Bổ sung `notifyAdmins` (enqueue email thông báo tới Admin trung tâm với `TenantId = null` để không bị bỏ qua khi tenant ở trạng thái `Suspended`). |
| `PUT /api/v1/platform/tenants/{id}/limits` | `api-default` | Bổ sung `reason` (optional ở backend để tương thích ngược, bắt buộc ở UI), ghi vào `AuditLog`. |
| `PUT /api/v1/platform/tenants/{id}/plan` | `api-default` | Bổ sung `planExpiresAt`, `reason`, và gọi `InvalidateTenantMetadata` sau khi lưu. |
| `POST /api/v1/platform/tenants/{id}/extend-trial` | `api-default` | Validate `extraDays` trong khoảng `1..90`, bổ sung `reason` ghi vào `AuditLog`. |
| `POST /api/v1/platform/tenants/{id}/prevent-purge` | `api-default` | Bổ sung `reason` và `reviewDate` (tạm ghi vào `AuditLog`, chưa thêm cột DB ở Phase 1). |
| `GET /api/v1/platform/audit-logs` | `api-default` | Bổ sung lọc `actorEmail`, `fromUtc`, `toUtc`. |
| `GET /api/v1/platform/audit-logs/export.csv` | `heavy-export` | Xuất tối đa 5.000 bản ghi nhật ký ra CSV (UTF-8 BOM, chống formula injection). |
| `GET /api/v1/platform-billing/admin/invoices` | `api-default` | Bổ sung lọc `tenantId`, `search`, `fromUtc`, `toUtc`. |
| `POST /api/v1/platform-billing/admin/invoices/{id}/confirm` | `api-default` | Bổ sung `bankTransactionRef`, hỗ trợ header `Idempotency-Key` / `X-Idempotency-Key`, ghi audit `PlatformInvoiceManualConfirmed`. |

## 3. Tiêu chí chấp nhận (Given / When / Then)

- **Given** `SuperAdmin` mở hộp thoại tạm khóa trung tâm
  **When** chưa nhập lý do hoặc chưa gõ đúng slug trung tâm
  **Then** nút *Xác nhận tạm khóa* bị vô hiệu hóa; khi xác nhận hợp lệ, phiên của toàn bộ người dùng bị thu hồi, audit log lưu lý do và email thông báo được gửi nếu bật tùy chọn.
- **Given** `SuperAdmin` gia hạn dùng thử với số ngày ngoài khoảng `1–90`
  **When** gọi `POST /api/v1/platform/tenants/{id}/extend-trial`
  **Then** API trả về `400 VALIDATION_FAILED`.
- **Given** `Admin` trung tâm gọi `GET /api/v1/platform/tenants/export.csv` hoặc `GET /api/v1/platform/audit-logs/export.csv`
  **When** gửi kèm JWT của `Admin`
  **Then** API trả về `403 Forbidden`.
- **Given** `SuperAdmin` xác nhận hóa đơn thủ công hai lần với cùng `Idempotency-Key`
  **When** gửi lại request `POST /api/v1/platform-billing/admin/invoices/{id}/confirm`
  **Then** hệ thống xử lý idempotent, không kích hoạt trùng gói dịch vụ.

## 4. Ảnh hưởng dữ liệu & Migration

- **Migration:** **0 migration ở Phase 1** (theo quyết định triển khai: `PreventAutoPurgeReason` và `ReviewDate` tạm lưu trong `AuditLog`, sẽ gộp migration ở Phase 2/5).
- **Tương thích ngược:** Toàn bộ trường mới (`reason`, `notifyAdmins`, `planExpiresAt`, `bankTransactionRef`, `idempotencyKey`) đều có giá trị mặc định/optional ở backend và bắt buộc nhập ở UI → không làm gãy các integration test và client cũ.
- **Kiến trúc Frontend:** `web/src/pages/PlatformTenantsPage.tsx` đã tách từ 1076 dòng xuống ~100 dòng, chia vào `web/src/pages/platform/{shared,tenants,signups,billing,audit}/`.
