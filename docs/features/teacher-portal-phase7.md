# Teacher Portal — Phase 7: Phân tích giảng dạy (Teaching Analytics)

## 1. Mục tiêu & phạm vi
Biến khu vực Báo cáo & Phân tích của giáo viên (`/teacher/analytics`) thành bảng điều khiển phân tích giảng dạy dùng số liệu thật từ bài thi, điểm thành phần, điểm danh và bài tập của các lớp giáo viên phụ trách — kèm gợi ý hành động cụ thể, bảng số liệu thay thế cho mọi biểu đồ, và xuất CSV/PDF in ấn.

- **Database migration:** **Không cần migration (0 migration)** — toàn bộ chỉ số được tổng hợp bằng truy vấn read-only phía server trên các bảng hiện có (`ClassGroups`, `Enrollments`, `ClassSessions`, `Attendances`, `ExamAttempts`, `ExamAttemptAnswers`, `Questions`, `Topics`, `Assignments`, `AssignmentSubmissions`, `ClassProgressGrades`) với bộ nhớ đệm ngắn 60 giây (`CacheKeys.TeacherAnalytics`).
- **Phạm vi dữ liệu & quyền riêng tư:**
  - Mọi truy vấn chỉ lấy lớp thuộc `TeacherScopeHelper.GetManagedClassIdsAsync` của `ICurrentUser.UserId` (Admin có thể xem toàn trung tâm).
  - **So sánh giữa các lớp** (`ClassComparisonAnalyticsDto`) ẩn danh hóa hoàn toàn phía học viên: chỉ trả về mã lớp, tên lớp, sĩ số hoạt động, điểm TB (thang 10), tỷ lệ chuyên cần và tỷ lệ hoàn thành bài tập — **tuyệt đối không có tên/ID/email học viên**.

## 2. User Stories
1. Là **Giáo viên**, tôi muốn xem **phân bố điểm** theo các khoảng (`0–3.9`, `4.0–4.9`, `5.0–6.4`, `6.5–7.9`, `8.0–10`) và **xu hướng điểm trung bình theo thời gian** để đánh giá tiến bộ của lớp.
2. Là **Giáo viên**, tôi muốn theo dõi **chuyên cần theo từng buổi học** và **tỷ lệ hoàn thành bài tập** để phát hiện sớm buổi/bài tập có tỷ lệ tham gia thấp.
3. Là **Giáo viên (gói Pro)**, tôi muốn xem **Bản đồ nhiệt mức nắm vững theo chủ đề (Topic Mastery Heatmap)** từ kết quả trả lời câu hỏi và **So sánh ẩn danh giữa các lớp** để điều chỉnh giáo án.
4. Là **Giáo viên**, tôi muốn nhận **Đề xuất hành động từ dữ liệu thật** (chủ đề nên ôn lại, chuyên cần giảm, bài tập nộp ít, điểm trung bình thấp) kèm liên kết một chạm sang công cụ tương ứng (Ngân hàng câu hỏi, Học viên cần chú ý, Bài tập, Sổ điểm) và xuất báo cáo **CSV / In PDF**.

## 3. Ma trận phân quyền & phân gói (Entitlement)

| Tính năng / Endpoint | Role | Gói (FeatureKey) | Rate Limit |
|---|---|---|---|
| `GET /api/v1/teachers/me/analytics?classGroupId=` (Phân bố điểm, Xu hướng điểm, Chuyên cần, Hoàn thành bài tập, Gợi ý hành động) | `Teacher`, `Admin` | **Free** (`lms.core`) | `authenticated-read` |
| Topic Mastery Heatmap & Cross-Class Comparison (trong payload `analytics` khi `hasProAnalytics = true`) | `Teacher`, `Admin` | **Pro** (`analytics.item_analysis`) | `authenticated-read` |
| `GET /api/v1/teachers/me/analytics/csv?classGroupId=` | `Teacher`, `Admin` | **Free** (`lms.core`) | `heavy-export` |
| `Student` / `Parent` truy cập bất kỳ endpoint nào ở trên | `Student`, `Parent` | **403 Forbidden** | — |

## 4. API Contract

### `GET /api/v1/teachers/me/analytics?classGroupId={guid?}`
- Cache: 60 giây theo khóa `CacheKeys.TeacherAnalytics(tenantId, userId, classGroupId, hasProAnalytics)`.
- Trả về `TeacherTeachingAnalyticsDto`:
  - `hasProAnalytics`: `bool` (trạng thái entitlement `analytics.item_analysis`)
  - `selectedClassGroupId`: `Guid?`
  - `classes`: danh sách lớp giáo viên quản lý để lọc
  - `summary`: `{ totalClasses, activeStudents, overallAverageScore10, overallAttendanceRatePercent, assignmentCompletionRatePercent, gradedAttemptCount }`
  - `scoreDistribution`: `ScoreDistributionBucketDto[]` (`0-3.9`, `4.0-4.9`, `5.0-6.4`, `6.5-7.9`, `8.0-10`)
  - `scoreTrends`: `ScoreTrendPointDto[]` (theo tháng/tuần có dữ liệu thật)
  - `attendanceTrends`: `AttendanceTrendPointDto[]` (tối đa 12 buổi gần nhất đã điểm danh)
  - `assignmentCompletion`: `AssignmentCompletionAnalyticsDto[]` (tối đa 12 bài tập gần nhất)
  - `topicMastery`: `TopicMasteryCellDto[]` (chỉ có dữ liệu khi `hasProAnalytics == true`; `Level`: `Weak` `<50%`, `Developing` `50–69%`, `Proficient` `70–84%`, `Mastered` `>=85%`)
  - `classComparisons`: `ClassComparisonAnalyticsDto[]` (chỉ có dữ liệu khi `hasProAnalytics == true`, ẩn danh hóa hoàn toàn)
  - `recommendations`: `AnalyticsRecommendationDto[]` (`severity`, `title`, `description`, `actionPath`, `actionLabel`)

### `GET /api/v1/teachers/me/analytics/csv?classGroupId={guid?}`
- Xuất file UTF-8 BOM (`teaching-analytics.csv`) chứa đầy đủ phân bố điểm, xu hướng điểm, chuyên cần, và (nếu gói Pro) bản đồ nhiệt chủ đề + so sánh lớp.

## 5. Kịch bản kiểm thử (Given / When / Then)
- **Given** giáo viên A và giáo viên B trong cùng tenant, **When** cache analytics được tạo, **Then** `CacheKeys.TeacherAnalytics` phân tách theo `(tenantId, userId, classGroupId, hasProAnalytics)` và truy vấn chỉ dùng lớp của chính giáo viên.
- **Given** trung tâm dùng gói Free (không có `analytics.item_analysis`), **When** giáo viên gọi `GET /teachers/me/analytics`, **Then** trả `hasProAnalytics = false`, đầy đủ chỉ số Free, `topicMastery = []`, `classComparisons = []`, và UI hiển thị thẻ nâng cấp gói Pro.
- **Given** trung tâm dùng gói Pro, **When** xem So sánh lớp, **Then** `ClassComparisonAnalyticsDto` không chứa bất kỳ trường PII nào của học viên.
- **Given** giáo viên chọn lớp chưa có bài thi/điểm danh, **When** mở `/teacher/analytics`, **Then** hiển thị trạng thái trống trung thực kèm gợi ý thao tác, không sinh số giả.
