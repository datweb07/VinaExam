# Thiết lập Google Identity Services cho VinaExam

Hướng dẫn này dùng luồng Google Identity Services (GIS) trả ID token cho backend; ứng dụng chỉ yêu cầu đăng nhập, không xin quyền đọc Gmail/Drive/Calendar. Backend xác minh ID token với Client ID của web app. Không tạo client secret và không đưa bất kỳ secret nào vào Vercel.

## 1. Tạo project và cấu hình branding/consent

1. Đăng nhập [Google Cloud Console](https://console.cloud.google.com/) bằng tài khoản bạn quản lý, tạo project riêng cho dev/test và project production nếu phù hợp.
2. Mở **Google Auth Platform → Branding**. Đặt tên ứng dụng khớp trang VinaExam, email hỗ trợ đang được theo dõi, logo của VinaExam, homepage công khai, URL Terms và URL Privacy công khai trên domain ứng dụng. Google yêu cầu privacy policy được liên kết từ homepage và cấu hình OAuth, đồng thời phải mô tả dữ liệu Google được truy cập/sử dụng/lưu/chia sẻ.
3. Chọn audience. **External** phù hợp nếu học sinh/giáo viên/phụ huynh dùng tài khoản Google bất kỳ; **Internal** chỉ khi tất cả thuộc một Google Workspace/Cloud Identity organization do bạn quản trị. Không chọn Internal cho người dùng công chúng.
4. Khi trạng thái **Testing**, chỉ tối đa 100 tài khoản test được thêm vào danh sách Test users; họ có thể thấy cảnh báo ứng dụng chưa xác minh. Chuyển **In production** để mở cho tài khoản Google ngoài danh sách. Dù luồng này chỉ dùng các claim cơ bản (`openid`, email, profile) và không dùng API scope nhạy cảm, bạn vẫn cần kiểm tra yêu cầu branding/app verification hiện hành trong Cloud Console. Google có thể yêu cầu brand verification để hiện tên/logo đã cấu hình; các scope nhạy cảm/restricted có quy trình riêng. Không thêm scope API không cần thiết.
5. Xác minh domain theo hướng dẫn Google Search Console/Cloud Console nếu console yêu cầu. Homepage cần giới thiệu sản phẩm (không chỉ là trang login), Privacy cần công khai và khớp URL khai báo.

## 2. Tạo OAuth Client ID loại Web application

1. Mở **Google Auth Platform → Clients → Create Client → Web application**.
2. Đặt tên dễ nhận diện, ví dụ `VinaExam Web Production`.
3. Trong **Authorized JavaScript origins**, thêm từng origin chính xác, không có path:
   - `http://localhost:5173` cho Vite dev mặc định;
   - `https://<ten-app>.vercel.app`;
   - `https://vinaexam.vn` (và `https://www.vinaexam.vn` nếu thực sự dùng cả hai).
4. Nếu đổi port localhost hoặc có staging domain, thêm origin chính xác cả giao thức + hostname + port. Không thêm dấu `/login` hay path. Luồng GIS này không cần Authorized redirect URIs.
5. Tạo xong, sao chép **Client ID** dạng `...apps.googleusercontent.com`. Client ID không phải client secret. Không gửi client secret (nếu console có tạo loại credential khác) vào ứng dụng này.

## 3. Cấu hình Render và Vercel

**Render (API backend)** - đặt Environment Variables:

- `Google__Enabled=true`
- `Google__ClientId=<Client ID vừa tạo>`

Thiếu `ClientId` hoặc `Enabled=false` thì backend tự tắt tính năng và API trả `auth.google_disabled`.

**Vercel (web)** - đặt Environment Variable cho Production (và Preview nếu dùng client riêng):

- `VITE_GOOGLE_CLIENT_ID=<cùng Client ID>`

Đây là public identifier được nhúng vào bundle, không phải secret. Redeploy frontend sau khi sửa env. Khi dùng local, copy vào `web/.env` và chạy lại Vite. Bật `Tenants.AllowGoogleLogin` từ **Cài đặt → Đăng nhập** cho từng trung tâm. Public tenant lookup chỉ bật cờ giao diện khi cấu hình backend và tenant đều cho phép.

## 4. Kiểm tra end-to-end

1. Chạy migration `AddGoogleLogin` trước khi bật `Google__Enabled`.
2. Dùng domain đã khai báo trong Authorized JavaScript origins, mở trang login của tenant đang bật Google; nút chỉ xuất hiện khi backend bật tenant và Vite có Client ID.
3. Chọn tài khoản Google. Thử một user đã cấp trong tenant; sau khi liên kết thành công, lần sau login dựa vào `sub` dù email thay đổi.
4. Thử tenant tắt Google, tenant Locked/Suspended, user Admin, user chưa được cấp quyền, tài khoản PendingApproval và đăng nhập từ `/platform` để xác nhận đều bị xử lý đúng.
5. Kiểm tra Profile cho thấy email đã liên kết. Thử unlink: bị chặn nếu tài khoản không có password; đặt password qua **Quên mật khẩu** trước rồi mới unlink.
6. Không có Client ID thật trong CI, vì vậy test tự động dùng `FakeGoogleTokenVerifier`; hoàn tất kiểm tra Google thật sau khi bạn tạo project/client và deploy đúng origin.

## 5. Lỗi thường gặp

- **`origin_mismatch`:** hostname/giao thức/port đang mở không trùng Authorized JavaScript origins. Không khai origin có path.
- **Nút không hiện:** xác nhận `VITE_GOOGLE_CLIENT_ID`, `Google__Enabled`, `Google__ClientId`, `AllowGoogleLogin` tenant, tải lại sau redeploy; kiểm tra Console/Network nếu CSP chặn script/frame/connect.
- **CSP báo `accounts.google.com`:** GIS cần `script-src https://accounts.google.com/gsi/client`, `style-src https://accounts.google.com/gsi/style`, `frame-src` và `connect-src https://accounts.google.com/gsi/`. VinaExam đã thêm các nguồn này ở Vercel/Nginx.
- **Token audience sai:** Client ID frontend và `Google__ClientId` backend phải cùng một OAuth Web Client ID.
- **Token expired / invalid:** kiểm tra đồng hồ máy chủ Render và thiết bị; backend kiểm tra chữ ký và hạn token.
- **App chưa xác minh / user không đăng nhập được:** khi Testing, thêm email vào Test users; để mở cho người dùng bên ngoài, xem trạng thái In production và Verification Center hiện tại của Google.

## Việc chủ sở hữu phải tự làm

Tạo project, nhập tên/logo/email và URL pháp lý thật, xác minh quyền sở hữu domain, chọn audience/publishing status, tạo Web Client ID, khai báo origins và cấu hình biến môi trường Render/Vercel là thao tác trong tài khoản Google Cloud/hosting của bạn. Repo không thể thay mặt bạn hoàn tất những thao tác này hoặc xác minh Google thật khi chưa có Client ID.

Tham khảo tài liệu Google hiện hành: [thiết lập GIS và CSP](https://developers.google.com/identity/gsi/web/guides/get-google-api-clientid), [trạng thái Testing/Production và giới hạn người thử](https://support.google.com/cloud/answer/15549945), [quy trình xác minh OAuth](https://support.google.com/cloud/answer/13463073), [yêu cầu đối với Privacy/branding](https://support.google.com/cloud/answer/13464321).
