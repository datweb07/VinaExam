# Tính năng Admin Console - Phase 3 (Mở rộng Doanh nghiệp: Tuyển sinh, Phân quyền Nhân sự, Đa cơ sở & Thu phí Định kỳ)

> **English Summary:** Phase 3 enterprise admin modules backed by ADRs 034–037: Admission Leads & Trial Pipeline (`AdmissionLead`), Granular Staff Permission Sets (`StaffPermissionSet` + `UserPermissionGrant` preserving all 5 core roles with zero breaking changes), Multi-Branch management & comparison (`Branch` + additive `BranchId?`), and idempotent Recurring Billing (`RecurringBillingSchedule` + `RecurringBillingWorker` with PostgreSQL advisory lock).

## 1. Kiến trúc & ADR liên quan
- **ADR-034:** Pipeline Tuyển sinh & Học thử (`AdmissionLead`).
- **ADR-035:** Phân quyền Nhân sự bằng Permission Set (`StaffPermissionSet` + `UserPermissionGrant`) thay vì thêm Role cứng.
- **ADR-036:** Đa cơ sở / Chi nhánh (`Branch` + additive `BranchId?`) & Báo cáo So sánh.
- **ADR-037:** Thu phí Định kỳ (`RecurringBillingSchedule`) & Nhắc Thanh toán Tự động Idempotent (`RecurringBillingWorker`).

## 2. Hợp đồng API (Tất cả `Policies.AdminOnly`, tenant-isolated, rate-limited)

| Nhóm | Method & Route | Rate Limit | Mô tả |
|---|---|---|---|
| **Tuyển sinh** | `GET/POST /api/v1/leads`, `PUT/DELETE /api/v1/leads/{id}`, `POST /api/v1/leads/{id}/convert` | `api-default` | Pipeline tư vấn → học thử → chuyển đổi nguyên tử thành học viên + ghi danh lớp + email thiết lập mật khẩu |
| **Phân quyền** | `GET /api/v1/staff-permissions`, `POST/PUT/DELETE /api/v1/staff-permissions/sets/{id}`, `POST/DELETE /api/v1/staff-permissions/grants/{id}` | `api-default` | Tự động khởi tạo 4 mẫu chuẩn (Kế toán, Giáo vụ, Quản lý cơ sở, Tư vấn tuyển sinh), tạo/sửa tập quyền, gán theo user & phạm vi cơ sở |
| **Đa cơ sở** | `GET/POST/PUT/DELETE /api/v1/branches`, `PUT /api/v1/classes/{id}/branch`, `GET /api/v1/branches/comparison` | `api-default` / `heavy-export` | Quản lý cơ sở, gán lớp vào cơ sở, báo cáo so sánh tỷ lệ lấp đầy & doanh thu giữa các cơ sở |
| **Thu phí định kỳ** | `GET/POST/PUT/DELETE /api/v1/recurring-billing`, `POST /api/v1/recurring-billing/{id}/run-now` | `api-default` | Lịch phát hành hóa đơn định kỳ hàng tháng + chạy tay idempotent + `RecurringBillingWorker` (advisory lock) tự nhắc thanh toán |

## 3. Ảnh hưởng dữ liệu & Migration (Additive-only)
- **5 bảng mới (`ITenantEntity`, index theo `TenantId`):** `Branches`, `AdmissionLeads`, `StaffPermissionSets`, `UserPermissionGrants`, `RecurringBillingSchedules`.
- **2 cột nullable mới:** `Classrooms.BranchId`, `ClassGroups.BranchId` (giữ nguyên 100% dữ liệu cũ với `BranchId = null`).
- **0 breaking changes** tới `UserRole`, `Policies`, và toàn bộ test hiện có.
