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

/// <summary>
/// Provider-agnostic PDF generator abstraction (see ADR-030 for QuestPDF Community License terms &amp; fallback).
/// </summary>
public interface IPdfDocumentGenerator
{
    byte[] GenerateScoreCertificatePdf(ScoreCertificateDocumentModel model);
}
