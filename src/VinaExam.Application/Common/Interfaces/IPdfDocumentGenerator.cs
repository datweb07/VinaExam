namespace VinaExam.Application.Common.Interfaces;

public sealed record ScoreCertificateDocumentModel(
    string TenantName,
    string StudentName,
    string ExamTitle,
    string SubjectName,
    decimal Score,
    decimal MaxScore,
    decimal PassScore,
    bool IsPassed,
    DateTimeOffset SubmittedAtUtc,
    string VerificationCode,
    string VerificationUrl);

public sealed record SubscriptionReceiptDocumentModel(
    string LegalEntityName,
    string LegalEntityTaxCode,
    string LegalEntityAddress,
    string SupportEmail,
    string InvoiceCode,
    string TenantName,
    string TenantSlug,
    string PlanName,
    string BillingCycle,
    decimal AmountVnd,
    decimal PaidAmountVnd,
    DateTimeOffset PaidAtUtc,
    string? ExternalTransactionId,
    string? PaymentGateway);

public sealed record StudentReportCardDocumentModel(
    string TenantName,
    string? TenantAccentColor,
    byte[]? TenantLogoBytes,
    string StudentName,
    string ClassName,
    string ClassCode,
    string PeriodLabel,
    decimal AttendanceScore10,
    decimal AssignmentScore10,
    decimal ExamScore10,
    decimal ProgressScore10,
    decimal FinalScore10,
    decimal AttendanceRatePercent,
    string? TeacherRemark,
    DateTimeOffset PublishedAtUtc);

public sealed record CourseCertificateDocumentModel(
    string TenantName,
    string? TenantAccentColor,
    string StudentName,
    string CourseName,
    DateOnly IssuedOn,
    string Code,
    string VerificationUrl);

public sealed record TuitionReceiptDocumentModel(
    string TenantName,
    string? TenantAccentColor,
    string ReceiptNumber,
    string InvoiceCode,
    string StudentName,
    string? ClassName,
    string Description,
    decimal InvoiceAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    DateTimeOffset PaidAtLocal);

public sealed record PayslipLine(string Label, decimal Amount);

public sealed record PayslipDocumentModel(
    string TenantName,
    string? TenantAccentColor,
    string TeacherName,
    int Year,
    int Month,
    IReadOnlyList<PayslipLine> Lines,
    decimal Total);

// Choices: Lettered A, B, C.
// Items: Numbered left-hand items of a matching question.
public sealed record PaperQuestionModel(
    int Number,
    string Content,
    decimal Points,
    string? Passage,
    bool HasImage,
    IReadOnlyList<string> Choices,
    IReadOnlyList<string> Items,
    int AnswerLines,
    string Answer,
    string? SectionTitle = null);

public sealed record PaperVersionModel(string Code, decimal TotalPoints, IReadOnlyList<PaperQuestionModel> Questions);

public sealed record ExamPaperDocumentModel(
    string TenantName, string ExamTitle, string SubjectName, int DurationMinutes, IReadOnlyList<PaperVersionModel> Versions);

/// <summary>
/// Provider-agnostic PDF generator abstraction (see ADR-030 for QuestPDF Community License terms &amp; fallback).
/// </summary>
public interface IPdfDocumentGenerator
{
    byte[] GenerateScoreCertificatePdf(ScoreCertificateDocumentModel model);

    byte[] GenerateSubscriptionReceiptPdf(SubscriptionReceiptDocumentModel model);

    byte[] GenerateStudentReportCardPdf(StudentReportCardDocumentModel model);

    byte[] GenerateCourseCertificatePdf(CourseCertificateDocumentModel model);

    byte[] GenerateTuitionReceiptPdf(TuitionReceiptDocumentModel model);

    byte[] GeneratePayslipPdf(PayslipDocumentModel model);

    byte[] GenerateExamPaperPdf(ExamPaperDocumentModel model);
}
