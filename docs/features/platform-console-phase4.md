# Tính năng: Bảng điều khiển Quản trị Nền tảng — Phase 4 (Vận hành, Giám sát Hệ thống, AI, Thông báo & Bảo trì, Cài đặt)

> **English Summary:** Delivers the Platform Operations suite: System Health Center (DB/email/workers heartbeat, operational threshold alerts, platform-wide email outbox monitor with masked recipients & retry), AI Usage & Cost Monitoring with zero-deploy PublicAssistant emergency controls, targeted platform announcements, exam-safe maintenance windows (ADR-038), and non-secret runtime Platform Settings with Database/Environment source tracking (ADR-039).

## 1. Kiến trúc & ADR liên quan

- **ADR-038:** `PlatformMaintenanceMiddleware` bảo trì toàn nền tảng hoặc theo tenant, miễn trừ tuyệt đối `SuperAdmin`, thao tác đọc và các bài thi đang diễn ra (`/api/v1/attempts/*`).
- **ADR-039:** `PlatformSettings` quản lý 16 cấu hình vận hành phi bí mật (whitelist `PlatformSettingKeys.AllowedKeys`), hiển thị rõ nguồn `Database` vs `Environment`; bí mật giữ nguyên ở biến môi trường.

## 2. Ma trận phân quyền & Hợp đồng API

Tất cả endpoint dưới `/api/v1/platform/operations/*` đều yêu cầu `Policies.SuperAdminOnly` (`401` anonymous, `403` cho Admin trung tâm / Teacher / Student / Parent) và gắn rate limit `api-default`.

| Method & Route | Mô tả |
|---|---|
| `GET /api/v1/platform/operations/system-health` | Trạng thái DB/Email, số liệu Outbox 24h, webhook chưa khớp, tenant ≥90% dung lượng, heartbeat 7 workers và danh sách cảnh báo ngưỡng. |
| `GET /api/v1/platform/operations/outbox` & `POST /outbox/{id}/retry` | Theo dõi hàng đợi email toàn nền tảng (đã che địa chỉ người nhận) và kích hoạt gửi lại có audit. |
| `GET /api/v1/platform/operations/ai-monitoring?yearMonth=YYYY-MM` | Tổng hợp `TenantAiUsage` theo model và top trung tâm (chỉ siêu dữ liệu token, không đọc nội dung câu hỏi/prompt), ước tính chi phí USD, trạng thái `PublicAssistant`. |
| `GET/POST /api/v1/platform/operations/announcements` & `POST /{id}/active` | Phát hành thông báo nền tảng theo đối tượng (`All`/`Plan`/`Status`/`Tag`), kèm tùy chọn gửi email Outbox. |
| `GET/POST /api/v1/platform/operations/maintenance` & `POST /{id}/end` | Bật/tắt cửa sổ bảo trì toàn nền tảng hoặc theo tenant; invalidate cache `g:platform:maintenance` tức thì. |
| `GET/PUT /api/v1/platform/operations/settings` | Xem giá trị hiệu lực + nguồn (`Database`/`Environment`) và cập nhật các cấu hình phi bí mật có audit trước/sau. |

## 3. Ảnh hưởng dữ liệu & Migration

- **Migration additive:** `AddPhase4PlatformOperationsAndSettings` (tạo 3 bảng global: `PlatformSettings`, `PlatformAnnouncements`, `PlatformMaintenanceWindows`; đã đăng ký vào `ApprovedGlobalEntities` của `TenancyArchitectureTests`).
- **Mã lỗi mới:** `PLATFORM_MAINTENANCE_ACTIVE` (`503`) đã bổ sung vào `ErrorCodes.cs` và `docs/ERROR-CODES.md`.
