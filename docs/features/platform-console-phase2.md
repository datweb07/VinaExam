# Tính năng: Bảng điều khiển Quản trị Nền tảng — Phase 2 (Dashboard nền tảng & Hồ sơ Tenant 360°)

> **English Summary:** Delivers the live SaaS Platform Dashboard (`GET /api/v1/platform/dashboard` with 60s cache and real revenue/funnel/usage/action-queue metrics), the metadata-only Tenant 360° Profile (`/platform/tenants/:id`), a transparent 4-factor Tenant Health Score, internal CRM tags/CS owner/notes (`AddPhase2PlatformTenantCrm` additive migration), bulk tenant actions, and privacy-preserving cross-tenant user email lookup.

## 1. Định nghĩa chỉ số kinh doanh & Sức khỏe trung tâm

Mọi số liệu đều tính trực tiếp từ dữ liệu thật (trạng thái trống hiển thị trung thực, không sinh số giả):

- **MRR (Monthly Recurring Revenue):** Tổng giá tháng hiệu lực của các trung tâm đang `Active` với `PlanType != Trial`. Nếu hóa đơn `Paid` gần nhất của trung tâm thuộc chu kỳ `Yearly`, đóng góp tháng = `YearlyPriceVnd / 12`; ngược lại dùng `MonthlyPriceVnd`.
- **ARR (Annual Recurring Revenue):** `MRR × 12`.
- **Thực thu tháng này / tháng trước:** Tổng `PaidAmountVnd` của `PlatformSubscriptionInvoices` có `Status == Paid` theo tháng dương lịch UTC.
- **ARPA:** `MRR ÷ ActivePaidTenants` (bằng `0` nếu chưa có trung tâm trả phí).
- **Chuyển đổi Trial → Trả phí (%):** Số trung tâm đã từng có hóa đơn `Paid` hoặc đang ở gói trả phí `Active` chia cho tổng số trung tâm.
- **Churn (%):** `(LockedTenants + SuspendedTenants) ÷ TotalTenants`.
- **Phễu đăng ký (trong khoảng 7/30/90 ngày):** `Submitted` → `EmailVerified` → `Approved` → `FirstLogin` (có ít nhất 1 user từng đăng nhập) → `FirstExamOrClass` (có ít nhất 1 kỳ thi hoặc lớp học).
- **Điểm sức khỏe trung tâm (Health Score, 0–100, minh bạch 4 yếu tố):**
  1. *Đăng nhập gần đây 30 ngày* (tối đa 30 điểm: ≥10 user = 30, ≥3 = 22, ≥1 = 14, 0 = 0).
  2. *Hoạt động kỳ thi & bài làm 30 ngày* (tối đa 30 điểm: tổng exams + attempts ≥20 = 30, ≥5 = 20, ≥1 = 12, 0 = 0).
  3. *Tỷ lệ kích hoạt user 30 ngày* (tối đa 20 điểm: ≥50% = 20, ≥25% = 14, >0% = 8, 0 = 0).
  4. *Trạng thái tài khoản & thanh toán* (tối đa 20 điểm: Active không nợ = 20, Active có hóa đơn chờ = 12, Locked = 5, Suspended = 0).
  - Phân hạng: `Healthy` (≥70), `Watch` (45–69), `AtRisk` (<45). Danh sách cảnh báo trên Dashboard hiển thị các trung tâm điểm `< 60`.

## 2. Ma trận phân quyền & Hợp đồng API

Tất cả endpoint dưới đây đều bắt buộc `Policies.SuperAdminOnly` (`401` anonymous, `403` cho Admin trung tâm / Teacher / Student / Parent) và gắn policy `api-default`.

| Method & Route | Mô tả & Nguyên tắc riêng tư |
|---|---|
| `GET /api/v1/platform/dashboard?rangeDays=7\|30\|90` | Tổng hợp KPI doanh thu, khách hàng, phễu đăng ký, sử dụng, hàng việc cần làm, xu hướng 6 tháng và danh sách trung tâm có nguy cơ rời bỏ. Cache ngắn 60s (`g:platform:dashboard:{rangeDays}`). |
| `GET /api/v1/platform/tenants/{id}` | Hồ sơ 360° **chỉ siêu dữ liệu** (thông tin tổ chức, vòng đời, Admin chính, số lượng user theo vai trò, hoạt động 6 tháng, dung lượng, AI usage tháng hiện tại, hóa đơn SaaS, điểm sức khỏe, ghi chú nội bộ, 25 audit log gần nhất). Không lộ nội dung đề thi, bài làm, hay hồ sơ học viên. |
| `PUT /api/v1/platform/tenants/{id}/crm` | Cập nhật thẻ phân loại nội bộ (`tags`) và người phụ trách (`customerSuccessOwner`), ghi `AuditLog`. |
| `POST /api/v1/platform/tenants/{id}/notes` / `DELETE .../notes/{noteId}` | Thêm / xóa ghi chú nội bộ `TenantInternalNote` (bảng global, tenant không bao giờ truy cập được). |
| `POST /api/v1/platform/tenants/{id}/notify-admins` | Gửi email thông báo vận hành tới các Admin đang hoạt động của trung tâm qua Outbox, ghi `AuditLog`. |
| `POST /api/v1/platform/tenants/{id}/reinvite-admin` | Tạo lời mời Admin mới (7 ngày) + gửi Outbox email + trả link mời, ghi `AuditLog`. |
| `POST /api/v1/platform/tenants/bulk/extend-trial` | Gia hạn trial hàng loạt (tối đa 50 trung tâm/lần, 1–90 ngày, bỏ qua tenant Suspended), ghi `AuditLog`. |
| `POST /api/v1/platform/tenants/bulk/tag` | Gắn thẻ nội bộ hàng loạt (tối đa 50 trung tâm/lần), ghi `AuditLog`. |
| `POST /api/v1/platform/tenants/bulk/notify` | Gửi thông báo hàng loạt tới Admin nhóm trung tâm (tối đa 50/lần), ghi `AuditLog`. |
| `GET /api/v1/platform/users/lookup?email=...` | Tra cứu email xuyên trung tâm → **chỉ** trả về `{ tenantId, tenantName, tenantSlug, tenantStatus, role, isActive }`; tuyệt đối không trả hồ sơ cá nhân người dùng. |

## 3. Tiêu chí chấp nhận (Given / When / Then)

- **Given** `Admin` trung tâm gọi `GET /api/v1/platform/dashboard`, `GET /api/v1/platform/tenants/{id}` hoặc `GET /api/v1/platform/users/lookup`
  **When** gửi kèm JWT của `Admin`
  **Then** API trả về `403 Forbidden`.
- **Given** `SuperAdmin` tra cứu email `student@vinaexam.vn` (tồn tại ở cả `default` và `sunshine`)
  **When** gọi `GET /api/v1/platform/users/lookup?email=student@vinaexam.vn`
  **Then** API trả về đúng 2 bản ghi chứa tên/slug trung tâm và vai trò `Student`, JSON phản hồi không chứa `fullName`, `passwordHash` hay thông tin cá nhân khác.
- **Given** `SuperAdmin` đăng nhập thành công
  **When** điều hướng mặc định
  **Then** ứng dụng mở `/platform` (Dashboard tổng quan nền tảng) với bộ chọn `7/30/90` ngày và tooltip giải thích công thức từng chỉ số.

## 4. Ảnh hưởng dữ liệu & Migration

- **Migration additive:** `AddPhase2PlatformTenantCrm`:
  - Thêm 2 cột nullable vào bảng `Tenants`: `InternalTagsCsv` (`varchar(500)`), `CustomerSuccessOwner` (`varchar(200)`).
  - Tạo bảng global mới `TenantInternalNotes` (`Id`, `TenantId` FK cascade, `Content`, `AuthorUserId`, `AuthorEmail`, `CreatedAt`) + composite index `(TenantId, CreatedAt)`.
  - Đã đăng ký `TenantInternalNote` trong `ApprovedGlobalEntities` của `TenancyArchitectureTests`.
- **Ảnh hưởng dữ liệu cũ & Entitlement:** 0 breaking changes; các trung tâm hiện hữu mặc định không có tags/CS owner.
