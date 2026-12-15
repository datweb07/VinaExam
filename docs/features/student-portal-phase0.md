# Tính năng: Cổng Học viên (Student Portal) - Phase 0 (Điều hướng & Khung)

> **English Summary:** Replaces the flat Student sidebar with a 6-group collapsible navigation shell (`Overview`, `Learning`, `Exams`, `Tuition`, `Support`, `Account`), adds a mobile-first bottom navigation bar (`Overview`, `Schedule`, `Exams`, `Classes`, `More`), introduces a strictly student-scoped live badge endpoint (`GET /api/v1/students/me/nav-badges`), and separates `StudentInvoicesPage` from `AdminInvoicesPage` via a shared read-only `InvoiceDocumentView` component without touching Landing, Platform Admin, Teacher, or Parent flows.

## 1. User Stories

- **US-STU-001 (Điều hướng gom nhóm):** Là `Student`, tôi muốn thanh điều hướng bên trái được gom thành 6 nhóm rõ ràng (*Tổng quan*, *Học tập*, *Thi cử*, *Học phí*, *Hỗ trợ*, *Tài khoản*) để nhanh chóng tìm thấy lịch học, bài tập, kỳ thi, tiến độ và học phí mà không bị rối.
- **US-STU-002 (Huy hiệu số trực tiếp):** Là `Student`, tôi muốn nhìn thấy ngay số lượng bài tập sắp đến hạn, bài thi đang/sắp mở, hóa đơn cần thanh toán và thông báo chưa đọc ngay trên thanh điều hướng.
- **US-STU-003 (Điều hướng di động):** Là `Student` sử dụng điện thoại (375px), tôi muốn có thanh điều hướng dưới (bottom nav) với các mục chính và nút "Thêm" để thao tác thuận tiện bằng một tay.
- **US-STU-004 (Trang học phí tách biệt):** Là `Student`, tôi muốn trang `/student/invoices` chỉ tải dữ liệu hóa đơn của chính tôi với VietQR tối ưu di động (lưu ảnh QR, sao chép số tài khoản/nội dung chuyển khoản) và không chứa bất kỳ mã hay truy vấn nào thuộc vai trò quản trị.

## 2. Ma trận phân quyền & Hợp đồng API

| Method & Route | Quyền truy cập | Rate Limit Policy | Mô tả |
| --- | --- | --- | --- |
| `GET /api/v1/students/me/nav-badges` | `StudentOnly` (`401` anonymous, `403` SuperAdmin/Admin/Teacher/Parent) | `api-default` | Trả về bộ đếm riêng của học viên từ JWT `studentId`: `upcomingAssignmentsCount` (7 ngày tới, chưa nộp), `upcomingExamsCount` (đã xuất bản, thuộc phạm vi học viên, mở/sắp mở trong 7 ngày), `unpaidInvoicesCount` (`BalanceDue > 0`), `unreadNotificationsCount`. |

### Nguyên tắc riêng tư & bảo mật
- `GetStudentNavBadgesQueryHandler` lấy `studentId` duy nhất từ `ICurrentUser.UserId` (JWT), không chấp nhận tham số ID từ client.
- Mọi truy vấn chạy qua Global Query Filter `TenantId` + `IsDeleted` của `AppDbContext`.
- `StudentInvoicesPage` chỉ gọi `GET /api/v1/invoices`, `GET /api/v1/invoices/{id}` và `GET /api/v1/invoices/{id}/installments` (đều đã có kiểm tra chủ sở hữu phía backend); loại bỏ hoàn toàn các nhánh/query dành cho Admin (`GET /users?role=Student`, `GET /classes`, `GET /invoices/financial-summary`, `GET /invoices/refund-requests`).

### Cấu trúc điều hướng Student (giữ nguyên route cũ)
- **Tổng quan:** Tổng quan (`/student`)
- **Học tập:** Lớp học (`/classes/workspace`), Lịch học (`/student/schedule`), Bài tập (`/student/assignments`), Tài liệu (`/student/materials`)
- **Thi cử:** Bài thi (`/student/exams`), Kết quả & tiến bộ (`/student/results`), Luyện tập (`/student/practice`), Chứng chỉ (`/student/certificates`)
- **Học phí:** Học phí (`/student/invoices`)
- **Hỗ trợ:** Thông báo (`/student/notifications`), Trợ lý AI (`/ai` - khóa tooltip nếu tenant không có quyền `ai.study_plan` ở gói Max)
- **Tài khoản:** Hồ sơ cá nhân (`/profile`)

## 3. Tiêu chí chấp nhận (Given / When / Then)

1. **Phân quyền endpoint huy hiệu:**
   - *Given* người dùng chưa đăng nhập hoặc đăng nhập với vai trò `Admin`, `Teacher`, `Parent`
   - *When* gọi `GET /api/v1/students/me/nav-badges`
   - *Then* trả về `401 Unauthorized` (anonymous) hoặc `403 Forbidden` (vai trò khác).
2. **Cô lập dữ liệu giữa các học viên (IDOR):**
   - *Given* Học viên A có 1 hóa đơn chưa thanh toán và Học viên B có 0 hóa đơn
   - *When* Học viên A và Học viên B lần lượt gọi `GET /api/v1/students/me/nav-badges`
   - *Then* Học viên A nhận `unpaidInvoicesCount = 1` và Học viên B nhận `unpaidInvoicesCount = 0`.
3. **Tách `StudentInvoicesPage`:**
   - *Given* `Student` mở `/student/invoices`
   - *When* trang tải dữ liệu
   - *Then* chỉ các hóa đơn của học viên đó được hiển thị kèm VietQR (có nút Lưu mã QR, sao chép số tài khoản & nội dung chuyển khoản, in biên nhận PDF), không có bất kỳ lời gọi API quản trị nào.
4. **Mobile-first 375px:**
   - *Given* `Student` truy cập trên màn hình nhỏ `< lg`
   - *When* di chuyển giữa các trang Student
   - *Then* thanh điều hướng dưới hiển thị 4 mục chính + nút "Thêm" mở ngăn kéo đầy đủ, nội dung chính có khoảng đệm đáy tránh bị che khuất.

## 4. Ảnh hưởng dữ liệu & Migration

- **Migration:** Không thêm bảng hoặc cột mới.
- **Entitlement:** Giữ nguyên kiểm tra `ai.study_plan` (gói Max) trên mục Trợ lý AI.
- **Dữ liệu cũ & Vai trò khác:** Không ảnh hưởng dữ liệu cũ; không thay đổi Landing, Platform Admin, Teacher, Parent.
- **Kiểm thử tự động:** `StudentPortalPhase0Tests` (`tests/VinaExam.IntegrationTests/StudentPortalPhase0Tests.cs`), `VinaExam.ArchitectureTests`, `VinaExam.UnitTests`, `npm run build`, `npm test`.
