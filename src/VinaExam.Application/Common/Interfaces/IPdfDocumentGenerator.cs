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

/// <summary>
/// Provider-agnostic PDF generator abstraction (see ADR-030 for QuestPDF Community License terms &amp; fallback).
/// </summary>
public interface IPdfDocumentGenerator
{
    byte[] GenerateScoreCertificatePdf(ScoreCertificateDocumentModel model);

    byte[] GenerateSubscriptionReceiptPdf(SubscriptionReceiptDocumentModel model);

    byte[] GenerateStudentReportCardPdf(StudentReportCardDocumentModel model);
}
