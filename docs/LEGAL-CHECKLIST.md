# Danh Sách Kiểm Tra Pháp Lý Trước Khi Thu Tiền Thật (Go-Live Checklist)

> **Lưu ý quan trọng (Miễn trừ trách nhiệm):** Toàn bộ văn bản pháp lý trong ứng dụng (`/terms`, `/privacy`, `/billing-terms`, `/dpa`, `/cookies`) là **bản nháp do AI soạn thảo** dựa trên các văn bản pháp luật Việt Nam hiện hành (Luật Bảo vệ dữ liệu cá nhân số 91/2025/QH15 hiệu lực 01/01/2026, Nghị định 356/2025/NĐ-CP hiệu lực 01/01/2026, Luật Giao dịch điện tử số 20/2023/QH15 hiệu lực 01/07/2024, Luật Bảo vệ quyền lợi người tiêu dùng số 19/2023/QH15 hiệu lực 01/07/2024). **Bản nháp này không thay thế tư vấn pháp lý chuyên nghiệp.** Chủ sở hữu nền tảng bắt buộc phải rà soát cùng luật sư trước khi vận hành thương mại và thu tiền thật.

---

## 1. Pháp nhân, Thuế & Hóa đơn
- [ ] Hoàn tất đăng ký doanh nghiệp hoặc hộ kinh doanh có ngành nghề phù hợp (dịch vụ phần mềm / nền tảng công nghệ giáo dục).
- [ ] Điền đầy đủ thông tin thật vào biến môi trường `VITE_LEGAL_ENTITY_*` và `VITE_OFFICE_*` (xóa sạch toàn bộ chuỗi `[CẦN ĐIỀN: ...]`).
- [ ] Mở tài khoản ngân hàng đứng tên pháp nhân/hộ kinh doanh để nhận tiền thuê bao qua SePay/VietQR.
- [ ] Đăng ký phát hành hóa đơn điện tử với cơ quan thuế (nếu thuộc diện bắt buộc) và xây dựng quy trình xuất hóa đơn điện tử khi Trung tâm yêu cầu.

## 2. Thương mại điện tử
- [ ] Kiểm tra nghĩa vụ **Thông báo website thương mại điện tử bán hàng** (online.gov.vn - Bộ Công Thương) đối với mô hình bán gói phần mềm SaaS trực tuyến.
- [ ] Rà soát nội dung công khai giá bán bằng VND, điều kiện hoàn tiền, quy trình giải quyết khiếu nại và thông tin liên hệ trên footer.

## 3. Bảo vệ Dữ liệu Cá nhân (Luật 91/2025/QH15 & Nghị định 356/2025/NĐ-CP)
- [ ] Xác nhận vị trí máy chủ lưu trữ dữ liệu thực tế (PostgreSQL, Cloudinary, Email provider, AI provider).
- [ ] Lập và lưu giữ **Hồ sơ đánh giá tác động xử lý dữ liệu cá nhân** (và **Hồ sơ đánh giá tác động chuyển dữ liệu cá nhân ra nước ngoài** nếu máy chủ cloud đặt ngoài Việt Nam) theo đúng mẫu của Nghị định 356/2025/NĐ-CP.
- [ ] Chỉ định đầu mối tiếp nhận yêu cầu của chủ thể dữ liệu (`VITE_LEGAL_ENTITY_PRIVACY_EMAIL`) và kiểm thử quy trình trích xuất/xóa dữ liệu trong thời hạn luật định.
- [ ] Thiết lập quy trình ứng phó và thông báo sự cố lộ lọt dữ liệu cá nhân cho cơ quan chuyên trách bảo vệ dữ liệu cá nhân và khách hàng.
- [ ] Đảm bảo hợp đồng/DPA với các Trung tâm khách hàng quy định rõ trách nhiệm xin đồng ý của cha mẹ/người giám hộ đối với học viên dưới 16 tuổi.

## 4. Rà soát Luật sư & Phát hành
- [ ] Mời luật sư tại Việt Nam rà soát toàn bộ 5 văn bản (`/terms`, `/privacy`, `/billing-terms`, `/dpa`, `/cookies`) bản tiếng Việt & tiếng Anh.
- [ ] Cập nhật `LEGAL_DOC_VERSION` & `LEGAL_EFFECTIVE_DATE` trong `web/src/config/legalEntity.ts` khi ban hành bản chính thức.
# Google Sign-In consent screen

- [ ] Privacy Policy và Terms công khai bằng vi/en, liên kết từ homepage và cấu hình OAuth consent screen.
- [ ] Privacy nêu rõ email đã xác minh, tên, Google `sub`, mục đích xác thực/liên kết, không lưu ảnh/token, quyền unlink sau khi đặt mật khẩu và Admin không dùng Google.
- [ ] Kiểm tra domain/branding, audience (External cho người dùng Google công chúng), trạng thái Testing/Production, test users và yêu cầu brand/app verification hiện hành trong Google Cloud Console.

