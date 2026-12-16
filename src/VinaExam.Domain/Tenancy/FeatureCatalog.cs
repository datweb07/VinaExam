namespace VinaExam.Domain.Tenancy;

public sealed record FeatureDefinition(
    string Key,
    string NameVi,
    string NameEn,
    string DescriptionVi,
    string DescriptionEn,
    string Group);

/// <summary>
/// Authoritative catalog of platform feature keys used by Plans, EntitlementService, and UI guards.
/// Replaces free-text FeaturesCsv editing with validated, structured feature selection.
/// </summary>
public static class FeatureCatalog
{
    public static readonly IReadOnlyList<FeatureDefinition> All =
    [
        new("exam.core", "Tổ chức kỳ thi cốt lõi", "Core Examination Engine", "Tạo ngân hàng câu hỏi, đề thi, ca thi và chấm điểm tự động.", "Question bank, exam matrix, timed attempts, and auto-grading.", "Core"),
        new("lms.core", "Quản lý lớp học (Mini LMS)", "Mini LMS & Classes", "Lớp học, lịch học, điểm danh, học liệu và sổ điểm.", "Classes, schedules, attendance, materials, and gradebook.", "Core"),
        new("billing.core", "Quản lý học phí cơ bản", "Core Tuition Billing", "Tạo hóa đơn học phí và theo dõi công nợ.", "Tuition invoicing and receivables tracking.", "Billing"),
        new("billing.vietqr", "Thanh toán VietQR", "VietQR Payments", "Sinh mã VietQR tự động cho từng hóa đơn học phí.", "Generate VietQR codes for tuition invoices.", "Billing"),
        new("billing.sepay", "Đối soát tự động SePay", "SePay Auto-Reconciliation", "Tự động gạch nợ học phí qua webhook ngân hàng SePay.", "Automatic tuition invoice settlement via SePay webhooks.", "Billing"),
        new("import.csv", "Nhập liệu hàng loạt CSV", "Bulk CSV Import", "Nhập nhanh danh sách học viên và câu hỏi từ CSV.", "Bulk import users and questions via CSV.", "Operations"),
        new("reports.csv", "Xuất báo cáo CSV", "CSV Reporting Exports", "Xuất bảng điểm, doanh thu và danh sách học viên ra CSV.", "Export gradebooks, finance reports, and rosters to CSV.", "Operations"),
        new("certificates.pdf", "Phiếu điểm & Chứng chỉ PDF", "PDF Score Certificates", "Xuất phiếu điểm/chứng chỉ PDF kèm mã xác thực công khai.", "Generate verifiable PDF score reports and certificates.", "Operations"),
        new("branding.whitelabel", "Thương hiệu riêng (White-Label)", "White-Label Branding", "Tùy chỉnh logo, màu chủ đạo và tên gửi email của trung tâm.", "Customize organization logo, accent color, and email sender name.", "Operations"),
        new("analytics.item_analysis", "Phân tích tâm trắc học (Item Analysis)", "Psychometric Item Analysis", "Chỉ số độ khó, độ phân biệt Kelley 27% và phát hiện bất thường.", "Difficulty/discrimination indices and anomaly detection.", "Analytics"),
        new("grading.rubrics", "Thang chấm điểm (Rubric)", "Grading Rubrics", "Tạo, nhân bản và tái sử dụng thang chấm tiêu chí cho bài tập và tự luận.", "Create, clone, and reuse structured scoring rubrics for assignments and essays.", "Operations"),
        new("lms.lesson_plans", "Kế hoạch bài giảng & Giáo trình", "Lesson Plans & Syllabus", "Xây dựng khung chương trình theo buổi học, gắn tài liệu/bài tập và theo dõi tiến độ giảng dạy.", "Build structured per-class syllabus items, link materials/assignments, and track teaching progress.", "Operations"),
        new("lms.teaching_assistants", "Phân quyền Trợ giảng (TA) theo lớp", "Class Teaching Assistants", "Gán trợ giảng theo từng lớp với quyền hạt mịn (điểm danh, tài liệu, chấm bài, sổ điểm).", "Assign teaching assistants per class with granular permissions.", "Operations"),
        new("analytics.clo_mapping", "Ánh xạ Chuẩn đầu ra (CLO/LO)", "Learning Outcome Mapping (CLO/LO)", "Định nghĩa chuẩn đầu ra theo khóa học, ánh xạ câu hỏi/bài tập và đo mức độ đạt chuẩn.", "Define course learning outcomes, map questions/assignments, and track attainment.", "Analytics"),
        new("ai.question_gen", "AI Sinh câu hỏi", "AI Question Generation", "Dùng AI tạo câu hỏi trắc nghiệm/tự luận theo chủ đề.", "Generate assessment questions with AI.", "AI"),
        new("ai.essay_assist", "AI Gợi ý chấm tự luận", "AI Essay Grading Assist", "Gợi ý điểm và nhận xét cho bài làm tự luận theo rubric.", "AI-assisted rubric scoring and feedback for essays.", "AI"),
        new("ai.study_plan", "AI Lộ trình ôn tập", "AI Study Plan", "Cá nhân hóa lộ trình học tập cho học viên từ kết quả thi.", "Personalized student study plans based on exam performance.", "AI"),
        new("support.priority", "Hỗ trợ ưu tiên", "Priority Support", "Kênh hỗ trợ kỹ thuật ưu tiên SLA cho trung tâm.", "Priority technical support SLA.", "Support"),
    ];

    private static readonly HashSet<string> ValidKeySet =
        All.Select(f => f.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsValidKey(string key) =>
        !string.IsNullOrWhiteSpace(key) && ValidKeySet.Contains(key.Trim());

    public static IReadOnlyList<string> FindUnknownKeys(IEnumerable<string> keys) =>
        keys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim())
            .Where(k => !ValidKeySet.Contains(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static string NormalizeCsv(IEnumerable<string> keys)
    {
        var normalized = keys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return string.Join(',', normalized);
    }
}
