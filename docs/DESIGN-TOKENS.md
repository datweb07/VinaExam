# Design Tokens & Kiểm chứng Tương phản WCAG 2.1 AA - VinaExam

> **English Summary:** Official brand color tokens for VinaExam - Charcoal Ink (`#0A070A`), Warm Ivory (`#FDFBFD`), and Royal Blue (`#134BCE` light / `#6B97F7` dark) - with automated WCAG 2.1 AA contrast verification enforced in CI by [`web/src/lib/contrast.test.ts`](../web/src/lib/contrast.test.ts).

---

## 1. Quy tắc Vai trò Màu

1. **Trung tính là nền tảng:** Trắng ngà (`#FDFBFD`) / Đen than (`#0A070A`) chiếm phần lớn giao diện; nút chính mặc định vẫn là màu mực (`--primary`).
2. **Royal (`--accent` / `--accent-solid`) chỉ dùng có chủ đích:**
   - Tối đa **1 nút CTA chuyển đổi chính** mỗi màn hình (`Button variant="accent"`).
   - Link, focus ring (`*:focus-visible`), trạng thái đang chọn (sidebar active, tab active, checkbox/radio/switch, chip selected), thanh tiến độ (`Progress`), điểm nhấn biểu đồ/marker bản đồ và badge thông tin.
3. **Không trộn màu ngữ nghĩa:** `--info` là alias của `--accent` (chỉ còn 1 tông xanh dương). Xanh lá (`--success`), cam (`--warning`), đỏ (`--danger`) giữ nguyên vai trò đúng/cảnh báo/lỗi và luôn đi kèm icon/nhãn.
4. **Ngoại lệ có chủ đích:** Nền trắng tuyệt đối (`bg-white`) chỉ được giữ lại cho khung mã **VietQR** trong `AdminBillingPage` và `AdminInvoicesPage` để ứng dụng ngân hàng quét ổn định ở cả chế độ tối.

---

## 2. Bảng Tỉ số Tương phản WCAG 2.1 AA (Đo trực tiếp từ `web/src/index.css`)

Kiểm chứng tự động trong CI bằng `npm test` ([`web/src/lib/contrast.test.ts`](../web/src/lib/contrast.test.ts)) - tự động alpha-composite các nền `rgba(...)` lên `--bg`/`--surface` và **fail CI** nếu bất kỳ cặp nào dưới ngưỡng.

| Cặp màu | Ngưỡng WCAG | Sáng (`#FDFBFD`) | Tối (`#0A070A`) | Trạng thái |
|---|---:|---:|---:|:---:|
| `text / bg` | ≥ 4.5:1 | **19.47:1** | **17.58:1** | ✅ PASS |
| `text / surface` | ≥ 4.5:1 | **18.17:1** | **16.43:1** | ✅ PASS |
| `text-secondary / bg` | ≥ 4.5:1 | **7.00:1** | **7.58:1** | ✅ PASS |
| `text-secondary / surface` | ≥ 4.5:1 | **6.53:1** | **7.09:1** | ✅ PASS |
| `accent / bg` (chữ, link, focus) | ≥ 4.5:1 | **6.97:1** | **7.06:1** | ✅ PASS |
| `accent / surface` | ≥ 4.5:1 | **6.51:1** | **6.60:1** | ✅ PASS |
| `accent / accent-bg` (trên `bg`) | ≥ 4.5:1 | **6.22:1** | **5.82:1** | ✅ PASS |
| `accent / accent-bg` (trên `surface`) | ≥ 4.5:1 | **6.22:1** | **5.24:1** | ✅ PASS |
| `accent-solid-fg / accent-solid` | ≥ 4.5:1 | **7.18:1** | **7.18:1** | ✅ PASS |
| `accent-solid-fg / accent-solid-hover` | ≥ 4.5:1 | **9.41:1** | **5.70:1** | ✅ PASS |
| `primary-fg / primary` | ≥ 4.5:1 | **19.47:1** | **17.58:1** | ✅ PASS |
| `success / bg` | ≥ 4.5:1 | **5.78:1** | **10.23:1** | ✅ PASS |
| `success / success-bg` | ≥ 4.5:1 | **5.24:1** | **8.28:1** | ✅ PASS |
| `warning / bg` | ≥ 4.5:1 | **4.88:1** | **14.29:1** | ✅ PASS |
| `warning / warning-bg` | ≥ 4.5:1 | **4.51:1** | **10.92:1** | ✅ PASS |
| `danger / bg` | ≥ 4.5:1 | **5.63:1** | **8.39:1** | ✅ PASS |
| `danger / danger-bg` | ≥ 4.5:1 | **4.92:1** | **6.98:1** | ✅ PASS |
| `danger-fg / danger` | ≥ 4.5:1 | **5.80:1** | **8.39:1** | ✅ PASS |
| `border-strong / bg` (viền input/checkbox) | ≥ 3.0:1 | **3.53:1** | **4.38:1** | ✅ PASS |
| `text-disabled / bg` (đọc được) | ≥ 2.5:1 | **3.53:1** | **5.51:1** | ✅ PASS |

### So sánh các lỗi tương phản cũ đã được khắc phục (Trước → Sau ở chế độ Sáng)
- `warning / bg`: `#e37400` trên `#ffffff` = **3.02:1 ❌** → `#B45309` trên `#FDFBFD` = **4.88:1 ✅**
- `danger / danger-bg`: `#d93025` trên `#fce8e6` = **4.23:1 ❌** → `#C5221F` trên `#FCE8E6` = **4.92:1 ✅**
- `success / success-bg`: `#188038` trên `#e6f4ea` = **4.43:1 ❌** → `#137333` trên `#E6F4EA` = **5.24:1 ✅**
- Viền input (`border` → `border-strong`): `#dadce0` trên `#ffffff` = **1.36:1 ❌** → `#8A8490` trên `#FDFBFD` = **3.53:1 ✅**

---

## 3. White-Label Tenant Accent (Hai Biến thể Tự động)

Trong [`web/src/lib/tenantBranding.ts`](../web/src/lib/tenantBranding.ts), `deriveTenantAccentVariants(hex)` nhận 1 mã hex duy nhất từ trang cài đặt trung tâm và tự sinh:
- `--tenant-accent-light`: tự làm tối độ sáng (HSL) đến khi đạt **≥ 4.5:1** trên `#FDFBFD`.
- `--tenant-accent-dark`: tự làm sáng độ sáng (HSL) đến khi đạt **≥ 4.5:1** trên `#0A070A`.
- `--tenant-accent-solid-fg`: tự chọn `#FFFFFF` hoặc `#0A070A` sao cho đạt tương phản tối đa (**≥ 4.5:1**) trên nền đặc `--tenant-accent-solid`.

Vì `index.css` dùng `var(--tenant-accent-light, #134BCE)` ở `:root` và `var(--tenant-accent-dark, #6B97F7)` ở `.dark`, việc chuyển đổi chế độ sáng/tối không bao giờ bị inline style ghi đè.

---

## 4. Quy ước Chuyển động (Motion Tokens)

Định nghĩa trong `web/src/index.css` (`:root`) và đồng bộ hằng số tại `web/src/components/landing/motion.ts`:

- **Thời lượng:** `--motion-fast: 180ms` (tương tác nhỏ, tab, toggle), `--motion-base: 320ms` (reveal section, chuyển cảnh), `--motion-slow: 520ms` (gạch chân tiêu đề, hero).
- **Easing:** `--ease-out: cubic-bezier(0.22, 1, 0.36, 1)` - dứt khoát, không nảy (không spring bật quá đà).
- **Thuộc tính an toàn hiệu năng:** Chỉ animate `transform` và `opacity` (trừ accordion FAQ chiều cao có kiểm soát), dịch chuyển ≤ 24px, chạy 1 lần khi vào viewport (`once: true`).
- **Ngoại lệ có tên "chapter transition" (chỉ ở landing, V3):** các cảnh trong `web/src/components/landing/story/` được dịch chuyển quá 24px và gắn trực tiếp với vị trí cuộn (cuộn ngược thì chạy ngược), không dùng `once`. Vẫn chỉ animate `transform`/`opacity`, không đặt state theo khung hình, không chặn hay snap cuộn. Khi giảm chuyển động (hệ điều hành hoặc `html.reduced-motion`) hoặc khung nhìn thấp hơn 560px, cảnh trở thành khối tĩnh đủ nội dung. Không dùng ngoại lệ này trong ứng dụng; motion trong ứng dụng tối đa 200ms.
- **Nền chương tối:** `.landing-stage-dark` là `#0A070A` ở giao diện sáng và royal rất đậm `#0B1A46` ở giao diện tối, để cú chuyển chương vẫn nhìn thấy được. Cặp màu được kiểm trong `contrast.test.ts`.
- **Tôn trọng `prefers-reduced-motion`:** Cả CSS (`index.css`) lẫn `MotionConfig reducedMotion="user"` và `useReducedMotion()` đều tắt animation và hiển thị ngay trạng thái cuối.
