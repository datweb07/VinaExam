# Tính năng Admin Console — Điều hướng phân nhóm & Phase 1 (Nối UI cho Backend sẵn có)

> **English Summary:** Collapsible grouped Admin sidebar navigation with live operational badges (pending approvals, pending refund requests, overdue invoices) and plan-entitlement lock indicators, plus full Admin UI wiring for all Phase 1 backend capabilities (class & session lifecycle, enrollment lifecycle/waitlist/360° profile/contact book, coupons/batch invoicing/counter cash payments/aging/ledger/payroll, user suspend/detail/invitations/join codes, and full tenant ZIP export) and modularization of `AdminClassesPage` and `AdminInvoicesPage`.

## 1. User Stories
- **US-ADM-01 (Điều hướng phân nhóm):** Là Admin trung tâm, tôi muốn sidebar được gom thành 6 nhóm thu gọn được (Tổng quan, Người dùng, Đào tạo, Tài chính, Truyền thông, Hệ thống) kèm huy hiệu số lượng việc cần xử lý và biểu tượng khóa cho tính năng ngoài gói hiện tại, không làm hỏng bất kỳ link cũ nào.
- **US-ADM-02 (Vòng đời lớp & Lịch toàn trung tâm):** Là Admin, tôi muốn sửa/hủy lớp kèm lý do, xem thanh tiến độ buổi học trên từng thẻ lớp, dời lịch/gán dạy thay/hủy buổi/tạo buổi dạy bù có cảnh báo xung đột `409`, và quản lý lịch + ngày nghỉ lễ tại một trang riêng.
- **US-ADM-03 (Ghi danh, Waitlist, Sổ liên lạc & Hồ sơ 360°):** Là Admin, tôi muốn xem danh sách ghi danh của lớp (`Active`, `OnHold`, `Waitlisted`, `Dropped`), bảo lưu/khôi phục/nghỉ học/chuyển lớp, xếp lớp từ danh sách chờ khi còn chỗ, ghi/xem sổ liên lạc kèm trạng thái phụ huynh đã đọc, và mở hồ sơ học viên 360°.
- **US-ADM-04 (Tài chính & Bảng lương):** Là Admin, tôi muốn quản lý mã giảm giá và áp vào hóa đơn, tạo hóa đơn hàng loạt cho cả lớp có xem trước, thu tiền tại quầy kèm `Idempotency-Key` và in phiếu thu `PT-...`, xem tuổi nợ + sổ cái bất biến + bảng lương giáo viên và xuất CSV.
- **US-ADM-05 (Người dùng, Lời mời & Xuất dữ liệu):** Là Admin, tôi muốn xem chi tiết và khóa/mở khóa tài khoản kèm lý do, quản lý lời mời email & mã tham gia lớp, và tải gói ZIP xuất toàn bộ dữ liệu trung tâm ngay cả khi tenant ở trạng thái `Locked`.

## 2. Ma trận phân quyền

| Hành động / Endpoint | Admin | Teacher | Student | Parent |
| --- | --- | --- | --- | --- |
| `GET /api/v1/classes/{classId}/enrollments` (mới) | Có | Có | Không (403) | Không (403) |
| Vòng đời lớp/buổi, bảo lưu/chuyển lớp/nghỉ học/waitlist | Có | Không (403) | Không (403) | Không (403) |
| Mã giảm giá, tạo hóa đơn lớp, thu tại quầy, tuổi nợ, sổ cái, bảng lương | Có | Không (403) | Không (403) | Không (403) |
| Khóa/mở khóa user, xuất ZIP toàn trung tâm | Có | Không (403) | Không (403) | Không (403) |
| Lời mời email & mã tham gia lớp | Có | Có | Không (403) | Không (403) |

## 3. Tiêu chí chấp nhận (Given / When / Then)
1. **Sidebar phân nhóm & tương thích ngược:**
   - *Given* Admin đăng nhập trên desktop hoặc mobile (375px).
   - *When* Admin mở các route cũ (`/admin/classes`, `/admin/invoices`, `/admin/users`, `/admin/audit-logs`, `/admin/settings`, `/admin/billing`) và route mới (`/admin/schedule`, `/admin/catalog`, `/admin/coupons`, `/admin/aging`, `/admin/payroll`, `/admin/ledger`, `/admin/invitations`, `/admin/recycle-bin`, `/admin/data-export`).
   - *Then* mọi route hoạt động bình thường, nhóm chứa route đang mở tự động bung, các mục ngoài gói (ví dụ AI trên Free/Pro) hiện icon khóa và dẫn tới `/admin/billing`.
2. **Thu tiền tại quầy chống ghi trùng:**
   - *Given* Admin mở hộp thoại Thu tại quầy trên một hóa đơn còn dư nợ.
   - *When* Admin bấm Xác nhận thu tiền.
   - *Then* client sinh `Idempotency-Key` duy nhất gửi kèm header và body tới `POST /api/v1/invoices/{id}/cash-payment`, khóa nút khi đang gửi, và hiển thị phiếu thu `PT-...` có thể in ngay.
3. **Cô lập tenant cho danh sách ghi danh lớp:**
   - *Given* lớp A thuộc Tenant 1.
   - *When* Admin Tenant 2 gọi `GET /api/v1/classes/{classA}/enrollments`.
   - *Then* trả về `404 Not Found` (fail-closed bởi Global Query Filter).

## 4. Ảnh hưởng dữ liệu & Migration
- Không thay đổi schema DB, không cần migration mới.
- Thêm 1 endpoint đọc `GET /api/v1/classes/{classId}/enrollments` (`Policies.TeacherOrAdmin`, rate limit `api-default`).
