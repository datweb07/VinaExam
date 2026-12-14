# Platform Console — Phase 6: Mở rộng Vận hành SaaS (100% Miễn phí trên Production)

## 1. Kiến trúc chi phí \$0 trên Production (Render + Vercel + Supabase Free)
Tất cả 6 hạng mục Phase 6 được thiết kế chạy hoàn toàn trên stack miễn phí hiện tại, không phát sinh dịch vụ trả phí bên thứ ba:
1. **6.1 Đại lý / Mã giới thiệu & Hoa hồng (ADR-043):** `PlatformPartners` + `PartnerReferralCommissions` lưu trong PostgreSQL; giao diện tại `/platform/partners`.
2. **6.2 Hộp thư Hỗ trợ nhẹ nội bộ (ADR-044):** `PlatformSupportTickets` + `PlatformSupportTicketMessages` + gửi phản hồi qua `OutboxMessages`; API Admin trung tâm `POST /api/v1/tenants/support-tickets` và hộp thư SuperAdmin tại `/platform/support`.
3. **6.3 Tên miền riêng cho Tenant + TLS miễn phí (ADR-045):** `TenantCustomDomains` + xác minh DNS + ánh xạ trực tiếp trong `TenantResolutionMiddleware` (cache `g:custom-domain:{host}`). TLS miễn phí qua **Cloudflare for SaaS** (tối đa 100 custom hostnames miễn phí) hoặc **Caddy**. Quản lý tại `/platform/domains`.
4. **6.4 Phân tích Cohort giữ chân (ADR-046):** Truy vấn tổng hợp thật từ `Tenants` + `PlatformSubscriptionInvoices`, cache 120s, xuất CSV, hiển thị tại `/platform/partners` (tab Cohort).
5. **6.5 Trạng thái Sao lưu & Nhật ký Thử khôi phục (ADR-047):** `PlatformBackupRecords` nhận báo cáo tự động từ GitHub Actions `pg_dump` miễn phí qua `POST /api/v1/public/status/backup-report` (`X-Diagnostics-Key`) + `PlatformRestoreDrillLogs` ghi nhận diễn tập RTO tại `/platform/domains` (tab Sao lưu).
6. **6.6 Trang Trạng thái Công khai (ADR-048):** Trang công khai không cần đăng nhập tại `/:lang/status` đọc `GET /api/v1/public/status` (cache 30s) + quản lý sự cố công khai (`PlatformStatusIncidents`) tại `/platform/domains` (tab Trang trạng thái).

## 2. Database Migration (Additive-Only)
- Migration: `AddPhase6PlatformGrowthSupportDomainsAndStatus`
- 8 bảng toàn cục mới (đã đăng ký `ApprovedGlobalEntities` trong `TenancyArchitectureTests`):
  `PlatformPartners`, `PartnerReferralCommissions`, `PlatformSupportTickets`, `PlatformSupportTicketMessages`, `TenantCustomDomains`, `PlatformBackupRecords`, `PlatformRestoreDrillLogs`, `PlatformStatusIncidents`.

## 3. Phân quyền
- Toàn bộ `/api/v1/platform/growth/*`: `SuperAdminOnly` (Admin trung tâm/Teacher/Student/Parent nhận `403`).
- `POST /api/v1/tenants/support-tickets`: `AdminOnly`.
- `GET /api/v1/public/status`: `AllowAnonymous` (đã lọc sạch, không lộ thông tin nội bộ/tenant).
- `POST /api/v1/public/status/backup-report`: xác thực bằng `X-Diagnostics-Key` (constant-time compare).
