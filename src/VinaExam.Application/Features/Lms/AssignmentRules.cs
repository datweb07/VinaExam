using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Common;

namespace VinaExam.Application.Features.Lms;

/// <summary>Effective dates and limits per student, shared by submit, upload, lists and grading.</summary>
internal static class AssignmentRules
{
    /// <summary>Files the student currently has on the assignment; replaced ones are kept only for the history.</summary>
    public static IQueryable<AssignmentSubmissionAttachment> Current(this IQueryable<AssignmentSubmissionAttachment> source) =>
        source.Where(a => !a.IsSuperseded);

    public static async Task<AssignmentSchedule> GetScheduleAsync(
        IAppDbContext dbContext,
        Assignment assignment,
        Guid studentId,
        CancellationToken cancellationToken) =>
        (await GetSchedulesAsync(dbContext, [assignment], studentId, cancellationToken))[assignment.Id];

    public static async Task<Dictionary<Guid, AssignmentSchedule>> GetSchedulesAsync(
        IAppDbContext dbContext,
        IReadOnlyCollection<Assignment> assignments,
        Guid studentId,
        CancellationToken cancellationToken)
    {
        if (assignments.Count == 0)
        {
            return [];
        }

        var ids = assignments.Select(a => a.Id).ToList();
        var overrides = await dbContext.AssignmentOverrides
            .AsNoTracking()
            .Where(o => ids.Contains(o.AssignmentId)
                && (o.StudentId == studentId
                    || dbContext.ClassStudyGroupMembers.Any(m => m.StudyGroupId == o.StudyGroupId && m.StudentId == studentId)))
            .ToListAsync(cancellationToken);
        var extensions = (await dbContext.AssignmentExtensionRequests
            .AsNoTracking()
            .Where(r => ids.Contains(r.AssignmentId)
                && r.StudentId == studentId
                && r.Status == ExtensionRequestStatus.Approved)
            .GroupBy(r => r.AssignmentId)
            .Select(g => new { g.Key, DueAt = g.Max(r => r.RequestedDueAt) })
            .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Key, x => (DateTimeOffset?)x.DueAt);

        return assignments.ToDictionary(
            a => a.Id,
            a => AssignmentSchedule.Resolve(a, overrides, extensions.GetValueOrDefault(a.Id)));
    }

    /// <summary>Throws the reason a student cannot hand in (or change) work right now.</summary>
    public static void EnsureCanSubmit(
        Assignment assignment,
        AssignmentSchedule schedule,
        AssignmentSubmission? existing,
        DateTimeOffset now)
    {
        if (schedule.CutoffAt.HasValue && now > schedule.CutoffAt)
        {
            throw new DomainException("The final cut-off time for this assignment has passed.", ErrorCodes.AssignmentClosed);
        }

        if (schedule.IsClosed(now, assignment.AllowLateSubmission))
        {
            throw new DomainException("Late submissions are not allowed for this assignment.", ErrorCodes.AssignmentClosed);
        }

        if (existing is null)
        {
            return;
        }

        if (existing.Status == AssignmentSubmissionStatus.Graded)
        {
            throw new DomainException("This assignment has already been graded and cannot be modified.");
        }

        if (!assignment.AllowResubmission)
        {
            throw new DomainException("Resubmission is disabled for this assignment.");
        }

        if (schedule.MaxSubmissions > 0 && existing.SubmissionCount >= schedule.MaxSubmissions)
        {
            throw new DomainException(
                $"You have used all {schedule.MaxSubmissions} submissions for this assignment.",
                ErrorCodes.SubmissionLimitReached);
        }
    }

    public static string SerializeFiles(IEnumerable<AssignmentSubmissionAttachment> files) =>
        JsonSerializer.Serialize(files.Select(f => new SubmittedFileSnapshot(f.Id, f.FileName, f.SizeBytes)));

    public static IReadOnlyList<SubmittedFileSnapshot> DeserializeFiles(string json) =>
        JsonSerializer.Deserialize<List<SubmittedFileSnapshot>>(json) ?? [];
}

public sealed record SubmittedFileSnapshot(Guid Id, string FileName, long SizeBytes);
