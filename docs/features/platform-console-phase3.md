# Tính năng: Bảng điều khiển Quản trị Nền tảng - Phase 3 (Gói, Bảng giá, Tính năng, Ghi đè & Thanh toán SaaS)

> **English Summary:** Delivers full SuperAdmin CRUD for subscription plans backed by an authoritative `FeatureCatalog`, per-tenant entitlement/quota overrides evaluated live by `EntitlementService`, platform promo codes applied at checkout, manual invoice creation/cancellation, append-only refunds & credit notes, legal-entity PDF subscription receipts, inbound SePay platform webhook audit & manual reconciliation, distributed-locked dunning queue visibility, and accounting CSV revenue reports.

## 1. User Stories

- **US-PLAT-301 (Plans & FeatureCatalog):** Là `SuperAdmin`, tôi muốn tạo/sửa/lưu trữ gói dịch vụ (giá tháng/năm VND & USD, trial days, MaxUsers, dung lượng, AI quota, thứ tự, nhãn phổ biến) bằng trình chọn danh mục tính năng chuẩn hóa (`FeatureCatalog`), xem trước danh sách trung tâm bị ảnh hưởng trước khi lưu, và tự động đồng bộ `/plans` + trang bảng giá công khai.
- **US-PLAT-302 (Tenant Overrides):** Là `SuperAdmin`, tôi muốn bật/tắt tính năng riêng hoặc nới giới hạn user/dung lượng/AI tạm thời (có ngày hết hạn & lý do) cho một trung tâm cụ thể, phản ánh tức thì trên `/tenants/entitlements` và hồ sơ tenant.
- **US-PLAT-303 (Invoices, Credit Notes & PDF):** Là `SuperAdmin`, tôi muốn tạo hóa đơn thủ công, hủy hóa đơn chờ (kèm lý do & thông báo), ghi nhận hoàn tiền/ghi có (append-only, không sửa/xóa hóa đơn đã thu), và tải biên nhận PDF mang thông tin pháp nhân.
- **US-PLAT-304 (Platform Promo Codes):** Là `SuperAdmin`, tôi muốn quản lý mã khuyến mãi nền tảng (% hoặc VND, giới hạn gói/chu kỳ, hạn dùng, tổng lượt, tối đa/tenant) được áp trực tiếp tại bước checkout.
- **US-PLAT-305 (Webhook Logs, Dunning & Accounting):** Là `SuperAdmin`, tôi muốn xem toàn bộ nhật ký webhook SePay nền tảng (đã che số tài khoản), đối soát thủ công giao dịch chưa khớp vào hóa đơn chờ, theo dõi hàng đợi nhắc nợ/gia hạn (bảo vệ bằng PostgreSQL advisory lock), và xuất báo cáo doanh thu kế toán CSV.

## 2. Ma trận phân quyền & Hợp đồng API

Trừ `GET /api/v1/platform-billing/invoices/{id}/receipt.pdf` (`Authorize` - SuperAdmin hoặc Admin của chính tenant), toàn bộ endpoint bên dưới yêu cầu `Policies.SuperAdminOnly`.

| Method & Route | Rate Limit | Mô tả |
|---|---|---|
| `GET /api/v1/platform/plans/feature-catalog` | `api-default` | Danh mục 14 khóa tính năng chuẩn hóa (`FeatureCatalog`). |
| `GET/POST/PUT /api/v1/platform/plans`, `GET /{id}/impact`, `POST /{id}/active` | `api-default` | CRUD gói, xem trước tenant bị ảnh hưởng, lưu trữ/khôi phục gói, tự invalidate cache `g:plans:active`. |
| `GET/POST/DELETE /api/v1/platform/tenants/{id}/overrides` | `api-default` | Quản lý ghi đè tính năng/hạn mức theo tenant, tự invalidate cache entitlement. |
| `GET /api/v1/platform-billing/invoices/{id}/receipt.pdf` | `api-default` | Tải biên nhận thanh toán SaaS định dạng PDF (QuestPDF) mang thông tin pháp nhân. |
| `POST /api/v1/platform-billing/admin/invoices` | `api-default` | Tạo hóa đơn SaaS thủ công kèm VietQR cho một trung tâm. |
| `POST /api/v1/platform-billing/admin/invoices/{id}/cancel` | `api-default` | Hủy hóa đơn chờ (kèm lý do & thông báo email). |
| `GET/POST /api/v1/platform-billing/admin/invoices/{id}/adjustments` | `api-default` | Ghi nhận bút toán hoàn tiền / ghi có (append-only, không vượt quá `PaidAmountVnd`). |
| `GET/POST /api/v1/platform-billing/admin/coupons`, `POST /{id}/active` | `api-default` | CRUD mã khuyến mãi nền tảng (áp dụng tại `POST /platform-billing/checkout` qua `couponCode`). |
| `GET /api/v1/platform-billing/admin/webhooks`, `POST /{id}/reconcile` | `api-default` | Nhật ký sự kiện webhook SePay nền tảng (che số TK) và đối soát thủ công idempotent. |
| `GET /api/v1/platform-billing/admin/dunning` | `api-default` | Hàng đợi gia hạn & nhắc nợ (T-7/T-3/T-1/Grace/Locked); `TenantSignupLifecycleWorker` bảo vệ bằng `IDistributedLockService` (`worker:tenant-signup-lifecycle`). |
| `GET /api/v1/platform-billing/admin/revenue-report` & `/export.csv` | `api-default` / `heavy-export` | Báo cáo doanh thu kế toán theo tháng/gói/chu kỳ (Gross / Refund+Credit / Net) + xuất CSV. |

## 3. Ảnh hưởng dữ liệu & Migration

- **Migration additive:** `AddPhase3PlatformPlansCouponsAndWebhooks` (tạo 5 bảng global: `TenantEntitlementOverrides`, `PlatformCoupons`, `PlatformCouponRedemptions`, `PlatformInvoiceAdjustments`, `PlatformWebhookEvents` + indexes; đã đăng ký vào `ApprovedGlobalEntities` của `TenancyArchitectureTests`).
- **Tương thích ngược:** Thay đổi giá gói chỉ áp cho hóa đơn/kỳ mới (grandfather), không ảnh hưởng hóa đơn đã phát hành; `CreateSubscriptionCheckoutCommand.CouponCode` và `TenantEntitlementSnapshot.ActiveOverrides` đều optional.
