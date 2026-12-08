# Hướng dẫn cấu hình SePay & VietQR (Platform SaaS + Học phí từng Trung tâm)

VinaExam tách bạch hoàn toàn **2 luồng thanh toán chuyển khoản VietQR + đối soát tự động SePay**:

| Luồng | Mục đích | Mã tham chiếu (Transfer Content) | Webhook Endpoint | Khóa xác thực (`Authorization: Apikey <key>`) |
| --- | --- | --- | --- | --- |
| **1. Nền tảng (Platform SaaS)** | Trung tâm thanh toán nâng cấp / gia hạn gói **Pro / Max** cho nền tảng VinaExam | `SUB` + 12 ký tự (VD: `SUB2026A1B2C3D4`) | `POST /api/v1/webhooks/sepay/platform` | `PlatformBilling__SePayApiKey` (fallback về `Billing__SePayApiKey`) |
| **2. Học phí từng Trung tâm (Multi-Tenant)** | Học viên / phụ huynh đóng học phí trực tiếp vào tài khoản ngân hàng riêng của trung tâm | `VEX` + 6–16 ký tự (VD: `VEXSUN202601`) | `POST /api/v1/webhooks/sepay/{tenantSlug}` | Khóa SePay mã hóa riêng của từng trung tâm (cấu hình tại `/admin/settings`) |

> Nhờ 2 tiền tố `SUB...` và `VEX...` không bao giờ giao nhau, ngay cả trong môi trường dev/staging dùng chung 1 tài khoản ngân hàng cũng không thể đối soát nhầm giữa hóa đơn gói SaaS và hóa đơn học phí.

---

## 1. Biến môi trường cho Nền tảng (Platform SaaS Billing)

Cấu hình trong `.env`, Render, hoặc Docker Compose (nhóm `PlatformBilling__*`):

```env
# Tài khoản ngân hàng nhận tiền gói Pro / Max của nền tảng VinaExam
PlatformBilling__BankCode=MB
PlatformBilling__AccountNumber=0000123456789
PlatformBilling__AccountName=CONG TY TNHH CONG NGHE VINAEXAM
PlatformBilling__QrTemplate=compact2

# Khóa bí mật (API Key) tạo trên SePay Dashboard -> Tích hợp Webhook
PlatformBilling__SePayApiKey=replace-with-strong-random-32byte-secret

# VietQr (dùng ảnh thực img.vietqr.io) hoặc Fake (dùng URL cục bộ khi chạy test offline)
Billing__VietQrProvider=VietQr
```

Nếu bỏ trống bất kỳ trường nào trong `PlatformBilling__*`, hệ thống tự động fallback sang nhóm `Billing__*` để chạy mượt ngay trên môi trường development.

---

## 2. Cấu hình trên SePay Dashboard

1. Đăng nhập [my.sepay.vn](https://my.sepay.vn), liên kết tài khoản ngân hàng nhận tiền của nền tảng (VD: MB Bank, ACB, Vietcombank, BIDV...).
2. Vào **Tích hợp -> Webhooks -> Thêm Webhook**:
   - **URL Webhook**: `https://<api-domain>/api/v1/webhooks/sepay/platform`
   - **Loại sự kiện**: Chỉ chọn **Tiền vào (`in`)** (API cũng tự bỏ qua giao dịch tiền ra `out`).
   - **Kiểu chứng thực**: **API Key** -> nhập giá trị trùng khớp `PlatformBilling__SePayApiKey`. SePay sẽ gửi header:
     ```http
     Authorization: Apikey <PlatformBilling__SePayApiKey>
     ```
   - **Content-Type**: `application/json`.
3. Với mỗi trung tâm muốn thu học phí trực tiếp:
   - Quản trị viên trung tâm vào **Thương hiệu & Thanh toán** (`/vi/admin/settings`), nhập `VietQR Bank Code`, `Số tài khoản`, `Tên chủ TK` và `SePay API Key` riêng của trung tâm (được mã hóa bằng ASP.NET Core DataProtection với key ring lưu trên PostgreSQL).
   - Trên SePay của trung tâm, trỏ webhook về `https://<api-domain>/api/v1/webhooks/sepay/{tenantSlug}`.

---

## 3. Cơ chế bảo mật & Đối soát an toàn

- **Chống timing attack**: Header `Authorization: Apikey ...` được so sánh bằng `CryptographicOperations.FixedTimeEquals`.
- **Idempotency (chống trùng lặp)**: Mỗi giao dịch ngân hàng tạo một khóa duy nhất `PLAT-SEPAY-{externalTransactionId}` với unique partial index trong PostgreSQL (`PlatformSubscriptionInvoices.IdempotencyKey`). Nếu SePay retry webhook nhiều lần, hệ thống trả về `200 OK` với `alreadyProcessed: true` và không cộng dồn số tiền hay gia hạn trùng.
- **Thanh toán từng phần & Chuyển dư**:
  - Chuyển thiếu: hóa đơn chuyển sang `PartiallyPaid`, hiển thị số tiền còn thiếu `remainingAmountVnd`.
  - Chuyển đủ hoặc dư: hóa đơn chuyển sang `Paid`, tự động kích hoạt/cộng dồn hạn gói (`+30 ngày` cho Monthly, `+365 ngày` cho Yearly tính từ `max(now, PlanExpiresAt)`), tự động **mở khóa (`Unlock`)** nếu trung tâm đang ở trạng thái `Locked`, gửi email biên lai qua Outbox và ghi `AuditLog`.
- **Đối soát thủ công (Fallback)**: Nếu khách chuyển khoản nhưng quên ghi mã `SUB...`, SuperAdmin có thể vào tab **Hóa đơn SaaS** tại `/vi/platform/tenants` và nhấn **Xác nhận đã thu** (`POST /api/v1/platform-billing/admin/invoices/{id}/confirm`).

---

## 4. Kiểm thử nhanh cục bộ bằng `curl`

1. Đăng nhập Admin trung tâm -> vào `/vi/admin/billing` -> chọn gói **Pro** -> nhấn **Thanh toán qua VietQR** -> lấy mã `SUB...` (ví dụ `SUB2026A1B2C3D4`).
2. Giả lập SePay gọi webhook:

```bash
# Local dotnet run dùng cổng 5080; Docker Compose dùng cổng 8080:
curl -X POST http://localhost:8080/api/v1/webhooks/sepay/platform \
  -H "Content-Type: application/json" \
  -H "Authorization: Apikey <PlatformBilling__SePayApiKey>" \
  -d '{
    "id": "99001122",
    "gateway": "MBBank",
    "transferType": "in",
    "transferAmount": 499000,
    "content": "KHACH CHUYEN KHOAN SUB2026A1B2C3D4",
    "referenceCode": "FT26120699001122"
  }'
```

3. Trong vòng 5 giây (nhờ auto-polling), giao diện `/vi/admin/billing` sẽ tự động chuyển trạng thái hóa đơn thành **Paid**, mở khóa trung tâm (nếu đang `Locked`), cập nhật gói hiện tại lên **Pro** và hiển thị nút **Biên lai** để in / lưu PDF.
