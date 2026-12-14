# Platform Console — Phase 5: Bảo mật, Tuân thủ & Vòng đời dữ liệu

## 1. Mục tiêu & Phạm vi
Hoàn thiện lớp quản trị bảo mật, tuân thủ pháp lý và vòng đời dữ liệu cho vai trò `SuperAdmin` (`/platform/*`):
- **5.1 Hỗ trợ truy cập (Impersonation / Support Access — ADR-040):** Khởi tạo từ hồ sơ trung tâm, yêu cầu opt-in từ Admin trung tâm (`AllowPlatformSupportAccess`), bắt buộc `reason` + `ticketCode`, tối đa 30 phút, mặc định chỉ đọc, không cấp refresh token, chặn tuyệt đối các đường dẫn nhạy cảm, ghi nhật ký 2 phía (nền tảng + tenant) và thu hồi toàn bộ bằng một nút.
- **5.2 Tài khoản quản trị nền tảng (`/platform/admins`):** Danh sách SuperAdmin, tạo/mời SuperAdmin mới, bật/tắt trạng thái hoạt động, hiển thị trạng thái 2FA (TOTP) và chặn vô hiệu hóa SuperAdmin hoạt động cuối cùng (`LAST_SUPERADMIN_CANNOT_BE_MODIFIED`).
- **5.3 Trung tâm bảo mật (`/platform/security`):** Giám sát sự kiện bảo mật nền tảng, đánh dấu đã xử lý kèm ghi chú, công cụ khóa khẩn cấp trung tâm (thu hồi toàn bộ phiên), thu hồi phiên theo email người dùng, quản lý phiên hỗ trợ truy cập.
- **5.4 Hàng đợi dữ liệu & Offboarding (`/platform/data-queue`, ADR-041):** Quản lý trung tâm `Locked`, ngày dự kiến xóa (30 ngày), cảnh báo trước 7 ngày, bật/gỡ `LegalHold` (có lý do + người phê duyệt), xác nhận bản xuất dữ liệu trước xóa, xóa Offboarding xác nhận 2 bước (nhập `slug` + lý do) cấp chứng từ `PURGE-...`, và theo dõi trạng thái yêu cầu quyền dữ liệu (Nghị định 13/2023/NĐ-CP — chỉ trạng thái, không nội dung).
- **5.5 Điều khoản & đồng ý (`/platform/legal`):** Phiên bản hóa 5 loại tài liệu (`Terms`, `Privacy`, `Billing`, `Dpa`, `Cookie`), cờ yêu cầu đồng ý lại, ghi nhận đồng ý từ Admin trung tâm (`POST /api/v1/tenants/legal/accept`), và báo cáo tuân thủ từng trung tâm.
- **5.6 Nhật ký nền tảng v2 chống chỉnh sửa (ADR-042):** Bảng append-only `PlatformAuditChainEntries` liên kết chuỗi băm SHA-256 và API xác minh toàn vẹn (`GET /api/v1/platform/security/audit-chain/verify`).

## 2. Ma trận phân quyền
| Endpoint | SuperAdmin | Center Admin | Teacher / Student / Parent | Anonymous |
|---|---|---|---|---|
| `/api/v1/platform/security/**` | Cho phép (`SuperAdminOnly`) | `403` | `403` | `401` |
| `PUT /api/v1/tenants/settings/support-access` | `403` | Cho phép (`AdminOnly`) | `403` | `401` |
| `POST /api/v1/tenants/legal/accept` | `403` | Cho phép (`AdminOnly`) | `403` | `401` |

## 3. API Contract chính
- `GET /api/v1/platform/security/support-sessions?tenantId=`
- `POST /api/v1/platform/security/support-sessions` `{ tenantId, reason, ticketCode, durationMinutes }` → `201` `{ session, accessToken, expiresAt }`
- `POST /api/v1/platform/security/support-sessions/{id}/elevate` `{ reason }`
- `POST /api/v1/platform/security/support-sessions/{id}/revoke` `{ reason? }`
- `POST /api/v1/platform/security/support-sessions/revoke-all` `{ reason? }`
- `GET /api/v1/platform/security/admins` | `POST /api/v1/platform/security/admins` | `POST /api/v1/platform/security/admins/{id}/status`
- `GET /api/v1/platform/security/events?unresolvedOnly=` | `POST /api/v1/platform/security/events/{auditLogId}/resolve`
- `POST /api/v1/platform/security/emergency-lock-tenant` | `POST /api/v1/platform/security/revoke-user-sessions`
- `GET /api/v1/platform/security/data-queue`
- `POST /api/v1/platform/security/data-queue/{tenantId}/legal-hold`
- `POST /api/v1/platform/security/data-queue/{tenantId}/mark-exported`
- `POST /api/v1/platform/security/data-queue/{tenantId}/execute-purge` → `200` `"PURGE-yyyyMMdd-XXXXXXXX"`
- `GET /api/v1/platform/security/legal/versions` | `POST /api/v1/platform/security/legal/versions` | `GET /api/v1/platform/security/legal/compliance`
- `GET /api/v1/platform/security/audit-chain` | `GET /api/v1/platform/security/audit-chain/verify`

## 4. Database Migration (Additive-Only)
- Migration: `AddPhase5PlatformSecurityComplianceAndLifecycle`
- Cột mới trên `Tenants`: `AllowPlatformSupportAccess` (default `false`), `LegalHold` (default `false`), `LegalHoldReason`, `LegalHoldApprovedBy`, `LegalHoldSetAt`, `DataExportedBeforePurgeAt`.
- Bảng toàn cục mới (đã đăng ký trong `ApprovedGlobalEntities` của `TenancyArchitectureTests`):
  - `SupportAccessSessions`
  - `PlatformSecurityResolutions`
  - `LegalDocumentVersions`
  - `TenantLegalConsents`
  - `PlatformAuditChainEntries`

## 5. Kịch bản kiểm thử (Given / When / Then)
- **Given** trung tâm chưa bật `AllowPlatformSupportAccess` **When** SuperAdmin gọi `POST /platform/security/support-sessions` **Then** trả `403 SUPPORT_ACCESS_NOT_ENABLED`.
- **Given** Admin trung tâm đã bật `AllowPlatformSupportAccess` **When** SuperAdmin khởi tạo phiên **Then** nhận JWT chỉ đọc không refresh; mọi request ghi trả `403 SUPPORT_ACCESS_READONLY_VIOLATION`; đường dẫn mật khẩu/2FA/xóa dữ liệu trả `403 SUPPORT_ACCESS_FORBIDDEN_ACTION`; cả 2 nhật ký đều có bản ghi.
- **Given** chỉ còn 1 SuperAdmin hoạt động **When** gọi `POST /platform/security/admins/{id}/status` với `isActive=false` **Then** trả `422 LAST_SUPERADMIN_CANNOT_BE_MODIFIED`.
- **Given** chuỗi `PlatformAuditChainEntries` có nhiều bản ghi **When** gọi `GET /platform/security/audit-chain/verify` **Then** `isValid = true`; nếu 1 bản ghi bị chỉnh sửa trực tiếp, `VerifyChain` phát hiện đúng `BrokenAtSequenceNumber`.
- **Given** trung tâm đang có `LegalHold = true` hoặc chưa xác nhận bản xuất **When** gọi `execute-purge` **Then** từ chối `422`; chỉ khi đáp ứng đủ 4 rào chắn mới cấp chứng từ `PURGE-...`.
