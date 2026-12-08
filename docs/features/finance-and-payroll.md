# Tính năng A5: Tài chính, Công nợ & Tính lương Giáo viên (Finance & Payroll)

> **English Summary:** Practical tuition finance & center payroll: discount coupons (`DiscountCoupon`) posting immutable `Discount` ledger entries, idempotent batch invoice generation per class, cash/counter payment recording with auto receipt codes (`PT-YYYYMM-XXXX`), receivable aging report (4 overdue buckets), and monthly teacher payroll summary computed from actual taught/substitute/makeup sessions.

## 1. User Stories
- **US-A5.1 (Mã giảm giá / Học bổng):** Là Admin, tôi muốn tạo mã giảm giá (% hoặc số tiền cố định, có giới hạn lượt dùng & hạn sử dụng) và áp vào hóa đơn để hệ thống tự ghi bút toán `Discount` bất biến trong sổ cái.
- **US-A5.2 (Tạo hóa đơn hàng loạt theo lớp):** Là Admin, tôi muốn bấm tạo hóa đơn học phí cho toàn bộ học viên đang học của một lớp theo học phí khóa học, tự động bỏ qua học viên đã có hóa đơn lớp đó (idempotent).
- **US-A5.3 (Thu tiền mặt tại quầy):** Là Admin/Kế toán, tôi muốn thu tiền mặt/chuyển khoản tại quầy có số phiếu thu (`PT-...`) và `IdempotencyKey` chống ghi trùng, tự động báo học viên & phụ huynh.
- **US-A5.4 (Báo cáo tuổi nợ & Tính lương giáo viên):** Là Admin, tôi muốn xem báo cáo tuổi nợ (chưa đến hạn / 1–15 ngày / 16–30 ngày / >30 ngày) và bảng lương tháng của giáo viên tính từ số buổi dạy thực tế (loại trừ buổi hủy, tính phụ cấp buổi dạy bù).

## 2. Ma trận phân quyền
- Toàn bộ thao tác tạo/xóa mã giảm giá, tạo hóa đơn lớp, thu tiền mặt, xem aging report, cấu hình đơn giá & xem bảng lương: **AdminOnly**.
- Giáo viên xem bảng lương của chính mình: qua lọc `TeacherId` nếu mở rộng sau.

## 3. Ảnh hưởng dữ liệu cũ & Migration (Additive-only)
- Bảng mới (`ITenantEntity`): `DiscountCoupons`, `TeacherPayRates`.
- Không thay đổi bảng `Invoices` / `LedgerEntries` cũ; mọi giảm giá và thu tiền mặt đều ghi vào sổ cái bất biến `LedgerEntries`.
