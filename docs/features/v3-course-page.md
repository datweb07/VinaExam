# Trang khóa học (V3)

Mỗi lớp có một trang gồm các khối, mỗi khối chứa tài liệu, bài tập, bài thi, trang viết, nhãn, thảo luận hoặc buổi học.

- **Nguồn dữ liệu:** `ClassContentSection` và `ClassContentItem` chỉ giữ vị trí và điều kiện. Tài liệu và bài tập vẫn nằm ở bảng cũ; `ClassContentSynchronizer` tự thêm mục cho dữ liệu có sẵn.
- **Ai thấy gì:** máy chủ tính quyền xem ở `ClassContentVisibility`. Ẩn mục cũng khóa luôn file đính kèm.
- **Sửa đồng thời:** mỗi thay đổi tăng số phiên bản; sửa trên phiên bản cũ nhận lỗi 409.
- **Gỡ và xóa:** gỡ khỏi trang khôi phục được ngay trong trang. Xóa hẳn tài liệu, bài tập thì vào thùng rác.
- **File:** tối đa 10 MB, kiểm tra nội dung thật của file, đọc qua `/api/v1/files/{id}/content`. File đang dùng thì không xóa được.
- **Khung mẫu:** lưu cấu trúc của một lớp làm mẫu cho khóa học, áp xuống lớp khác có xem trước và không ghi đè phần giáo viên đã sửa.
