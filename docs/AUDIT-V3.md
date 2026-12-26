# Khảo sát V3: đối chiếu tính năng

Ngày khảo sát: 26/12/2026. Bằng chứng là vị trí trong code hiện tại (sau V3). Cột "Trước V3" là trạng thái khi bắt đầu.

## Nguồn tham chiếu (truy cập 26/12/2026)

| Nguồn | Mức độ đọc |
|---|---|
| [Google Classroom: tổ chức bài theo chủ đề](https://support.google.com/edu/classroom/answer/9849192) | Đã đọc |
| [Motion: hiệu ứng theo cuộn](https://motion.dev/docs/react-scroll-animations) | Đã đọc |
| [Thông tư 19/2026/TT-BGDĐT, bản Công báo](https://thpt-ngogiatu-daklak.edu.vn/wp-content/uploads/2026/05/2026_245_19_2026_TT-BGDDT.pdf) | Đã đọc phần sửa Điều 6 |
| Canvas: điều kiện mở module ([1](https://community.canvaslms.com/docs/DOC-9993), [2](https://lx.asu.edu/lxresource/how-lock-and-set-prerequisites-course-modules), [3](https://ready.msudenver.edu/canvas-spotlight/prerequisites-requirements-and-locking-in-canvas-modules/)) | Chỉ đọc đoạn trích trong kết quả tìm kiếm |
| [Easy Edu](https://wiki.easyedu.vn/cac-phan-he-trong-easy-edu-platform/easy-education/cau-hinh-easy-education), [MISA AMIS giáo dục](https://amis.misa.vn/giai-phap/giao-duc-va-dao-tao/) | Đối chiếu nhóm chức năng, không suy ra chi tiết |
| [Cloudinary: giới hạn gói Free](https://cloudinary.com/documentation/billing_and_plans) | Đã đọc; đã thử thật |
| docs.moodle.org, trang Canvas Observer, thuvienphapluat.vn | **Không đọc được** (máy chủ trả 403) |

Vì không đọc được Moodle và Canvas Observer, tài liệu này không khẳng định chi tiết cách hai sản phẩm đó hoạt động.

## Lỗi và luồng bị đứt (mục 2.2)

| # | Xác nhận | Cách xử lý | Bằng chứng |
|---|---|---|---|
| B0 | Đúng | Một bộ lọc hiển thị dùng chung cho mọi nơi học sinh đọc học liệu | `Features/CourseContent/ClassContentVisibility.cs` |
| B1 | Đúng | Hộp thư giáo viên và phụ huynh dùng chung thành phần | `web/src/features/messages/MessageThreads.tsx:42` |
| B2 | Đúng | Màn hình duyệt kèm sĩ số, trùng lịch, công nợ | `web/src/pages/admin/classes/AdminEnrollmentRequestsPage.tsx:12` |
| B3 | Đúng | Kiểm tra quyền ở máy chủ, theo chi nhánh | `src/VinaExam.Api/Auth/StaffPermissionAuthorization.cs:17` |
| B4, B5 | Đúng | Đọc và xóa đúng loại tài nguyên Cloudinary, đã thử thật | `src/VinaExam.Infrastructure/Storage/CloudinaryFileStorageService.cs` |
| B6 | Đúng | Dịch vụ đo dung lượng, tính lại dữ liệu cũ | `Features/Files/FileAssetStore.cs:11` |
| B7, B8 | Đúng | Upload, thứ tự, ngày mở và trạng thái ẩn trên trang khóa học | `web/src/features/course/ItemSettingsDialog.tsx` |
| B9 | Đúng | Nhân bản giữ ngày mở và file đính kèm | `LmsLearningController.cs:83` |
| B10 | Đúng | Phục vụ `/uploads`, giới hạn 12 MB ở nginx, quyền ghi thư mục | `web/nginx.conf`, `src/VinaExam.Api/Dockerfile` |
| B11 | Đúng | Mã hóa token Google Calendar, đọc được token cũ | `StudentPortalPhase9Features.cs:576` |
| B12 | Đúng | Landing không còn tham chiếu ảnh thiếu | `web/src/components/landing/story/` |
| B13 | Đúng | Nối nút cho các endpoint đã liệt kê | Xem `TEST-REPORT-V3.md` |

## Tính năng

| ID | Trước V3 | Hiện tại | Bằng chứng |
|---|---|---|---|
| T1, S1, H2 | CÓ MỘT PHẦN | ĐÃ CÓ | `Domain/Lms/CourseContentEntities.cs:84`, `web/src/features/course/CourseContentTab.tsx:29` |
| T2, H1 | BỊ ĐỨT | ĐÃ CÓ | `web/src/features/messages/MessageThreads.tsx:42` |
| T3 | CHƯA CÓ (`FileAsset`, `kho file`, `/files`) | ĐÃ CÓ | `Domain/Lms/FileAssetEntities.cs:20`, `web/src/features/course/MyFilesDialog.tsx:12` |
| T4 | CÓ MỘT PHẦN | ĐÃ CÓ | `web/src/features/assignments/AssignmentSetup.tsx:36` |
| T5, T6, S5 | CHƯA CÓ (`SubmissionVersion`, `Override`, `SubmissionComment`, `Zip`) | ĐÃ CÓ | `Domain/Lms/AssignmentWorkflowEntities.cs:16`, `:65`, `:135` |
| T7 | CÓ MỘT PHẦN | CÓ MỘT PHẦN: thiếu nhóm điểm tùy chỉnh | `web/src/features/gradebook/GradeGrid.tsx:20` |
| T8 | CÓ MỘT PHẦN | CÓ MỘT PHẦN: có in đề và nhập điểm thi giấy, thiếu chọn câu cố định và chia phần | `ExamsController.cs:90` |
| T9 | CHƯA CÓ (`katex`, `công thức`) | ĐÃ CÓ | `web/src/components/math/MathText.tsx:7` |
| T10 | CHƯA CÓ | ĐÃ CÓ | `ClassContentController.cs:184` |
| S2, S3 | BỊ ĐỨT | ĐÃ CÓ | `web/src/features/course/ItemViewer.tsx`, `web/src/features/assignments/StudentWorkPanel.tsx` |
| S4 | CÓ MỘT PHẦN | ĐÃ CÓ | `Features/Lms/StudentOpenWork.cs:34` |
| S6 | CÓ API, thiếu UI | ĐÃ CÓ | `web/src/features/student/StudyGroups.tsx:11` |
| S7 | CHƯA CÓ (`CourseCertificate`, `chứng nhận`) | ĐÃ CÓ | `Domain/Operations/CenterCareEntities.cs:487` |
| S8 | CÓ MỘT PHẦN | ĐÃ CÓ | `web/src/features/center/LeaveEvidence.tsx:7` |
| H3, H4 | CHƯA CÓ (`threshold`, `cảnh báo`, `digest`, `tổng kết tuần`) | ĐÃ CÓ | `Domain/Operations/CenterCareEntities.cs:369`, `Features/CenterCare/ChildAlerts.cs` |
| H5 | CÓ MỘT PHẦN | ĐÃ CÓ | `web/src/pages/parent/ParentEnrollmentPage.tsx:13` |
| H6 | CÓ MỘT PHẦN | ĐÃ CÓ, không gộp hóa đơn vào một mã chuyển khoản | `web/src/features/finance/FamilyTuition.tsx:19` |
| H7, H8 | CHƯA CÓ (`ConsentForm`, `góp ý`, `khiếu nại`) | ĐÃ CÓ | `Domain/Operations/CenterCareEntities.cs:189`, `:279` |
| A1, A14 | BỊ ĐỨT | ĐÃ CÓ | `StaffPermissionAuthorization.cs:17`, `:62` |
| A2 | BỊ ĐỨT | ĐÃ CÓ | `AdminEnrollmentRequestsPage.tsx:12` |
| A3 | BỊ ĐỨT | ĐÃ CÓ | Mục B13 |
| A4 | CHƯA CÓ (`StudentCode`, `người giám hộ`) | ĐÃ CÓ | `Domain/Operations/CenterCareEntities.cs:6` |
| A5 | CHƯA CÓ (`Template`, `khung nội dung`) | ĐÃ CÓ | `Features/CourseContent/CourseTemplates.cs` |
| A6 | CHƯA CÓ (`AdmissionPage`, `tuyển sinh công khai`) | ĐÃ CÓ | `Domain/Operations/CenterCareEntities.cs:579` |
| A7 | CHƯA CÓ (`PlacementTest`, `EntranceTest`, `đầu vào`) | **CHƯA CÓ** | `BACKLOG-V3.md` |
| A8 | CÓ MỘT PHẦN | ĐÃ CÓ | `Domain/Operations/CenterCareEntities.cs:78` |
| A9 | CHƯA CÓ (`CashVoucher`, `phiếu thu`, `phiếu chi`) | ĐÃ CÓ, tách khỏi sổ cái học phí | `Domain/Operations/CenterCareEntities.cs:110` |
| A10 | CÓ MỘT PHẦN | ĐÃ CÓ | `Domain/Billing/TuitionSettlement.cs:9` |
| A11 | CÓ MỘT PHẦN | ĐÃ CÓ | `Domain/Billing/PayrollEntities.cs:6`, `:47` |
| A12 | CHƯA CÓ (`AcademicTerm`, `SchoolYear`, `kỳ học`) | CÓ MỘT PHẦN: có tỷ lệ dùng phòng, gộp/tách lớp; thiếu kỳ học | `ClassesController.cs:503`, `CenterCareController.cs:55` |
| A13 | CÓ MỘT PHẦN | ĐÃ CÓ | `CenterCareController.cs:51` |
| N1 | BỊ ĐỨT | ĐÃ CÓ | `Features/Files/FileAssetStore.cs:11` |
| N2 | BỊ ĐỨT | ĐÃ CÓ | `PlatformSecurityController.cs:128` |
| N3 | CÓ MỘT PHẦN | ĐÃ CÓ, dùng chung `FeatureCatalog` | `Domain/Tenancy/FeatureRollout.cs:8` |
| N4 | CÓ MỘT PHẦN | CÓ MỘT PHẦN: có người dùng hoạt động và điểm sức khỏe có giải thích; thiếu tính năng đã dùng | `Features/Platform/PlatformDashboard.cs:80`, `:257` |
| N5 | CÓ MỘT PHẦN | ĐÃ CÓ | `AdminController.cs:94` |
| N6 | CHƯA CÓ (`ReleaseNote`, `có gì mới`) | ĐÃ CÓ | `Domain/Operations/CenterCareEntities.cs:534` |
| N7 | CÓ MỘT PHẦN | ĐÃ CÓ | `Features/Platform/PlatformPhase6Features.cs:323` |
| N8 | CHƯA CÓ (`DemoData`, `dữ liệu demo`) | **CHƯA CÓ** | `BACKLOG-V3.md` |
| T11, S9, A15, N9 | CHƯA CÓ | P2, chỉ thiết kế | `BACKLOG-V3.md` |

## Pháp lý cần tư vấn

- Thông tư 19/2026/TT-BGDĐT yêu cầu công khai và cập nhật môn học, thời lượng theo khối lớp, địa điểm, hình thức, thời gian, danh sách giáo viên và mức thu trước tuyển sinh. Trang tuyển sinh để trung tâm tự chọn trường hiển thị và không tự nhận là tuân thủ pháp luật.
- Luật 91/2025/QH15 và Nghị định 356/2025/NĐ-CP: theo kết quả tìm kiếm, trẻ từ 7 tuổi cần sự đồng ý của cả trẻ và người đại diện. Chưa đọc văn bản gốc, nên cần luật sư xác nhận cho hồ sơ học viên, cảnh báo phụ huynh và phiếu xác nhận.
