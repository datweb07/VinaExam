# Báo cáo kiểm thử V3

Ngày chạy: 26/12/2026, trên máy local với PostgreSQL trong Docker.

## Kết quả tự động

| Bộ | Trước V3 | Hiện tại | Lệnh |
|---|---|---|---|
| Unit .NET | 347 | 378/378 | `dotnet test tests/VinaExam.UnitTests` |
| Kiến trúc | 9 | 9/9 | `dotnet test tests/VinaExam.ArchitectureTests` |
| Tích hợp (Testcontainers) | 131 | 175/175 | `dotnet test tests/VinaExam.IntegrationTests` |
| Vitest | 30 | 48/48 | `npx vitest run src` |
| E2E Playwright | kịch bản cũ đạt 1/6 | 14/14 | `E2E_CHANNEL=chrome E2E_BASE_URL=http://localhost:4173 npx playwright test` |
| Build web | đạt | đạt | `npm run build` |

E2E cũ mở địa chỉ `/vi/t/...` không tồn tại. Địa chỉ và cách tìm phần tử đã được sửa, điều kiện kiểm tra giữ nguyên.

## Màn hình

| Màn hình/Chức năng | Vai trò | Cách test | Kết quả | Ghi chú |
|---|---|---|---|---|
| 146 màn hình, 1440px sáng | Cả 5 vai trò và khách | Mở từng trang, bắt lỗi console, API, tràn ngang | Đạt | 4xx duy nhất là 3 mã không tồn tại, thử có chủ ý |
| 146 màn hình, 390px | Như trên | Như trên và xem ảnh thu nhỏ | Đạt sau khi sửa | Sửa thẻ hóa đơn bị cắt, thanh đầu trang tràn |
| 146 màn hình, 1440px tối | Như trên | Như trên | Đạt | Quét trước loạt sửa giao diện cuối |
| Thêm nội dung khóa học, học sinh thấy ngay | Giáo viên, học sinh | E2E | Đạt | |
| Tải file, tìm trong kho, xóa | Giáo viên | E2E | Đạt | |
| Nhập điểm trên bảng, chặn điểm sai | Giáo viên | E2E | Đạt | |
| Phụ cấp lương | Admin | E2E | Đạt | Bắt được lỗi ô số tiền |
| Gộp/tách lớp khi chưa chọn lớp đích | Admin | E2E; việc chuyển thật kiểm bằng test tích hợp | Đạt | |
| Tắt và bật lại tính năng | Nền tảng | E2E | Đạt | |
| Việc cần làm; học phí gia đình | Học sinh, phụ huynh | E2E | Đạt | |
| Chặn truy cập chéo vai trò | Học sinh | E2E | Đạt (403) | |

### Sáu mục P1 cuối (bấm thử bằng trình duyệt Chrome, bản dev)

| Chức năng | Vai trò | Kết quả |
|---|---|---|
| Tạo đề hai phần, chọn câu cố định | Giáo viên | Đạt |
| Đặt khoảng điểm, tạo link kiểm tra đầu vào | Admin | Đạt |
| Làm bài trên màn hình 390px, tải lại trang, nộp bài | Khách | Đạt; mã bí mật không xuất hiện trong địa chỉ gọi tới máy chủ |
| Xem kết quả, lớp gợi ý, bài làm | Admin | Đạt |
| Tất cả đề thi; mức độ sử dụng và tạo ticket | Admin, nền tảng | Đạt |

## Dịch vụ thật và database

| Hạng mục | Kết quả |
|---|---|
| Cloudinary (thư mục `vinaexam-dev`) | Tải lên, mở lại, xóa PDF và PNG đều đúng; đã dọn hết file thử |
| AI | 1 lượt gọi thật tới trợ lý công khai, trả lời sau 1,9 giây |
| Nâng cấp từ lược đồ `main` bằng file SQL, chạy 2 lần | Đạt, lược đồ trùng khớp |

## Lỗi tìm thấy khi thử và đã sửa

- PDF trên Cloudinary tải lên được nhưng mở lại báo 404.
- Hai thiết bị đăng nhập cùng tài khoản cùng lúc: một bên báo lỗi 409.
- Ô số tiền từ chối số tròn: phụ cấp 150.000đ, hóa đơn 4.000.000đ.
- Nhãn trạng thái và thùng rác hiện mã tiếng Anh.
- Hệ số điểm thành phần bị bỏ qua; tháng lương tính theo UTC; tổng nợ phụ huynh chỉ cộng trang đang xem.

## Chưa kiểm tra

- **Sau sáu mục P1 cuối chưa chạy lại:** `npm run build`, E2E và quét toàn bộ màn hình. Lượt quét bị dừng vì máy hết tài nguyên. Vitest và kiểm tra kiểu chạy đạt trước vài chỉnh sửa giao diện nhỏ cuối cùng.
- Giao diện nhóm điểm, kỳ học, nút tạo và xóa dữ liệu mẫu chưa bấm thử; phần máy chủ đã có test tích hợp.
- Bấm tự động từng nút: đã viết kịch bản nhưng chưa chạy.
- Đăng nhập Google thật và đồng bộ Google Calendar.
- Sinh câu hỏi và chấm tự luận bằng AI thật.
- Email thật (chỉ dùng Mailpit).
- Lighthouse, trình đọc màn hình, Safari và Firefox.
- Tải lớn, và thời gian chạy SQL trên dữ liệu lớn.
- Docker Compose với nginx: build dừng giữa chừng vì ổ C hết chỗ, chưa có kết quả.
- Chưa thao tác tay mọi nút trên mọi màn hình; việc quét chỉ chứng minh trang mở không lỗi.
