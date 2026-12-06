# VinaExam

> **Hệ thống thi trực tuyến & Mini LMS** - ASP.NET Core 8 Clean Architecture + EF Core 8 + SQL Server 2022 + React 18 / TypeScript / Tailwind CSS (Google Minimalist Design System + `react-i18next` `/vi/...`, `/en/...`).
>
> **English Summary:** Full-stack Online Examination & Mini LMS platform featuring Clean Architecture, MediatR CQRS, Strategy-based multi-type exam grading, concurrent-safe exam submission, psychometric Item Analysis, manual essay grading & appeals, LMS learning workspace & weighted Gradebook, append-only Tuition Ledger with VietQR/SePay reconciliation, Installment plans, Transactional Outbox emails, and a Google-style minimalist UI with Dark mode and VI/EN locale routing.


---

## Multi-Tenant SaaS & Onboarding (Giai đoạn 17a–17d)

VinaExam hỗ trợ mô hình **Multi-Tenant (Shared Database, `TenantId` + EF Core Global Query Filter)** cho nhiều trung tâm/trường thuê lại độc lập trên cùng một hạ tầng PostgreSQL 16:

- **Cô lập dữ liệu tuyệt đối:** Toàn bộ 41 bảng nghiệp vụ đều có `TenantId` + combined Global Query Filter (`!IsDeleted && (Bypass || TenantId == CurrentTenantId)`) + `TenantSaveChangesInterceptor` + **Architecture Test tự động** (`TenancyArchitectureTests`) fail CI nếu quên gắn filter hoặc gọi `.IgnoreQueryFilters()` trần.
- **Trùng Email giữa các Trung tâm:** Hai partial unique index PostgreSQL trên `Users` (`WHERE "TenantId" IS NOT NULL` và `WHERE "TenantId" IS NULL` cho SuperAdmin).
- **SuperAdmin Portal (`/vi/platform/tenants`):** Tạo trung tâm + gửi thư mời Admin đầu tiên, tạm khóa/mở khóa (thu hồi toàn bộ Refresh Token & dừng job), theo dõi usage & chỉnh giới hạn gói, xem Platform Audit Logs.
- **Onboarding thực tế:** Thư mời qua email (token 1 lần SHA-256), nâng cấp Import CSV theo tenant (tôn trọng `MaxUsers` + chế độ gửi thư mời hàng loạt), Mã tham gia lớp (có hạn/lượt/thu hồi), Mã liên kết phụ huynh.
- **Tự đăng ký tùy chọn & Duyệt tài khoản (`/t/{slug}/vi/register`, `/vi/admin/approvals`):** Xác thực email → `PendingApproval` → duyệt/từ chối hàng loạt với Optimistic Concurrency (`xmin`), CAPTCHA interface, rate limit theo `(IP, TenantSlug)`, Outbox email exponential backoff + xem/thử lại email lỗi.
- **White-Label nhẹ & Thanh toán riêng (`/vi/admin/settings`):** Logo, tên trung tâm, màu nhấn với **kiểm tra độ tương phản WCAG AA tự động**, tài khoản VietQR riêng và khóa SePay lưu mã hóa (`POST /api/v1/webhooks/sepay/{tenantSlug}`).

### Tài khoản Demo (2 Trung tâm Cô lập + SuperAdmin)
| Vai trò | Trung tâm (`slug`) | URL Đăng nhập | Email | Mật khẩu |
| --- | --- | --- | --- | --- |
| **SuperAdmin** | `platform` / `default` | `/vi/login` | `superadmin@vinaexam.vn` | `SuperAdmin@123` |
| **Admin (Center 1)** | `default` | `/vi/login` | `admin@vinaexam.vn` | `Admin@123` |
| **Student (Center 1)** | `default` | `/vi/login` | `student@vinaexam.vn` | `Student@123` |
| **Admin (Center 2)** | `sunshine` | `/t/sunshine/vi/login` | `admin@sunshine.edu.vn` | `Admin@123` |
| **Student (Center 2)** | `sunshine` | `/t/sunshine/vi/login` | `student@vinaexam.vn` *(cùng email, tài khoản độc lập!)* | `Student@123` |
