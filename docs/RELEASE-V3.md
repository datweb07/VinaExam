# Phát hành V3

Bạn tự thực hiện các bước này. Chưa bước nào được chạy trên production.

## 1. Trước khi phát hành

1. Sao lưu database production.
2. Kiểm tra gói Cloudinary: gói Free giới hạn file 10 MB. Ứng dụng tải PDF qua địa chỉ có chữ ký nên không cần bật "PDF delivery".

## 2. SQL

Chạy hai file theo thứ tự, file nào cũng chạy lại nhiều lần được:

1. `docs/migrations/v3-course-content-and-center-care.sql` (3 migration). Bỏ qua nếu đã chạy.
2. `docs/migrations/v3-terms-placement-and-exam-sections.sql` (1 migration, chỉ thêm bảng và cột).

Ghi chú cho file 1:

- Lược đồ chỉ thêm bảng và cột. Một cột được nới từ bắt buộc sang tùy chọn: `StudentMaterialProgresses.LearningMaterialId`.
- Đã thử trên database local ở phiên bản `main`: chạy hai lần đều thành công, lược đồ trùng khớp với database tạo bằng EF.
- Bản thử dùng database trống dữ liệu. Nên chạy thử trước trên một bản sao dữ liệu thật để biết thời gian chạy.

Kiểm tra sau khi chạy:

```sql
SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1 DESC LIMIT 4;
-- 20261226131454_AddTermsPlacementAndExamSections
-- 20261226115624_AddPayrollPeriodsAndGradebookRules
-- 20261226105516_AddCenterCare
-- 20261226102558_AddCourseContentAndFileLibrary
```

## 3. Biến môi trường

Không có biến bắt buộc mới. Tùy chọn: `Storage__CloudinaryRootFolder` (mặc định `vinaexam`, giữ nguyên trên production để đọc được file cũ).

## 4. Thứ tự

SQL → API → web.

## 5. Kiểm tra sau khi phát hành

- [ ] Đăng nhập đủ 5 vai trò.
- [ ] Giáo viên tải một PDF lên trang khóa học, học sinh mở được.
- [ ] Phụ huynh nhắn tin, giáo viên trả lời.
- [ ] Nhân viên kế toán chỉ thấy menu được cấp. **Nhân viên có quyền tài chính hoặc quản lý người dùng phải bật 2FA**, hãy báo trước cho họ.
- [ ] Đối chiếu bảng lương tháng hiện tại. Tháng nay tính theo múi giờ trung tâm thay vì UTC, nên buổi dạy sát đầu hoặc cuối tháng có thể đổi tháng.
- [ ] Đối chiếu sổ điểm. Hệ số của từng điểm thành phần trước đây bị bỏ qua, nay đã được tính, nên điểm tổng kết của lớp dùng hệ số khác 1 sẽ thay đổi.
- [ ] Tạo link kiểm tra đầu vào cho một khách, mở bằng cửa sổ ẩn danh, nộp bài rồi xem kết quả.
- [ ] Tạo một đề có hai phần và một câu cố định, xem trước đề.
- [ ] Trang chủ và trang tuyển sinh hiển thị đúng, không có lỗi CSP trong console.

## 6. Quay lui

Triển khai lại bản API và web cũ. Không cần gỡ bảng mới. Bản API cũ chưa được chạy thử trên lược đồ mới; dữ liệu tạo bằng tính năng mới sẽ không hiển thị ở bản cũ.
