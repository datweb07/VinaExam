using System.IO.Compression;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Application.Features.Files;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

public sealed record AssignmentOverrideDto(
    Guid Id,
    Guid? StudentId,
    Guid? StudyGroupId,
    string Name,
    DateTimeOffset? DueAt,
    DateTimeOffset? CutoffAt,
    int ExtraSubmissions);

/// <summary>Everything the assignment editor shows; staff only.</summary>
public sealed record AssignmentWorkflowDto(
    Guid Id,
    Guid ClassGroupId,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    decimal MaxScore,
    bool AllowLateSubmission,
    decimal LatePenaltyPercentPerDay,
    bool AllowResubmission,
    AssignmentSettingsDto Settings,
    IReadOnlyList<FileAssetDto> Files,
    IReadOnlyList<AssignmentOverrideDto> Overrides);

public sealed record SubmissionVersionDto(
    int VersionNumber,
    DateTimeOffset SubmittedAt,
    bool IsLate,
    string? TextContent,
    string? FileUrl,
    IReadOnlyList<AssignmentAttachmentDto> Files);

public sealed record SubmissionCommentDto(Guid Id, string AuthorName, bool IsMine, string Body, DateTimeOffset CreatedAt);

/// <summary>One student's work: the brief's files, every hand-in, the private conversation and files returned by the teacher.</summary>
public sealed record StudentWorkDto(
    IReadOnlyList<FileAssetDto> BriefFiles,
    IReadOnlyList<SubmissionVersionDto> Versions,
    IReadOnlyList<SubmissionCommentDto> Comments,
    IReadOnlyList<FileAssetDto> ReturnedFiles);

internal static class AssignmentWorkflowAccess
{
    public static async Task<Assignment> LoadForStaffAsync(
        IAppDbContext dbContext,
        ICurrentUser currentUser,
        Guid assignmentId,
        ClassTaCapability capability,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var assignment = await dbContext.Assignments.SingleOrDefaultAsync(a => a.Id == assignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(assignmentId);
        if (!await TeacherScopeHelper.HasClassPermissionAsync(
                dbContext, userId, currentUser.Role == UserRole.Admin, assignment.ClassGroupId, capability, cancellationToken))
        {
            throw new ForbiddenException("You can only manage assignments in your own classes.");
        }

        return assignment;
    }

    /// <summary>Staff of the class, or the student the work belongs to.</summary>
    public static async Task<Assignment> LoadForWorkAsync(
        IAppDbContext dbContext,
        ICurrentUser currentUser,
        Guid assignmentId,
        Guid studentId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (currentUser.Role != UserRole.Student)
        {
            var assignment = await LoadForStaffAsync(
                dbContext, currentUser, assignmentId, ClassTaCapability.GradeAssignments, cancellationToken);
            if (!await dbContext.Enrollments.AsNoTracking().AnyAsync(
                    e => e.ClassGroupId == assignment.ClassGroupId && e.StudentId == studentId, cancellationToken))
            {
                throw NotFoundException.For<User>(studentId);
            }

            return assignment;
        }

        if (currentUser.UserId != studentId)
        {
            throw new ForbiddenException("You can only open your own work.");
        }

        var own = await dbContext.Assignments.VisibleToStudent(dbContext, studentId, now)
            .SingleOrDefaultAsync(a => a.Id == assignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(assignmentId);
        await ClassAccessGuard.EnsureCanReadClassContentAsync(dbContext, currentUser, own.ClassGroupId, cancellationToken);
        return own;
    }
}

public sealed record GetAssignmentWorkflowQuery(Guid AssignmentId) : IRequest<AssignmentWorkflowDto>;

internal sealed class GetAssignmentWorkflowQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetAssignmentWorkflowQuery, AssignmentWorkflowDto>
{
    public async Task<AssignmentWorkflowDto> Handle(GetAssignmentWorkflowQuery request, CancellationToken cancellationToken)
    {
        var a = await AssignmentWorkflowAccess.LoadForStaffAsync(
            dbContext, currentUser, request.AssignmentId, ClassTaCapability.GradeAssignments, cancellationToken);
        var files = await dbContext.GetAttachedFilesAsync(FileOwnerType.Assignment, [a.Id], cancellationToken);
        var overrides = await dbContext.AssignmentOverrides.AsNoTracking()
            .Where(o => o.AssignmentId == a.Id)
            .Select(o => new AssignmentOverrideDto(
                o.Id,
                o.StudentId,
                o.StudyGroupId,
                dbContext.Users.Where(u => u.Id == o.StudentId).Select(u => u.FullName).FirstOrDefault()
                    ?? dbContext.ClassStudyGroups.Where(g => g.Id == o.StudyGroupId).Select(g => g.Name).FirstOrDefault()
                    ?? string.Empty,
                o.DueAt,
                o.CutoffAt,
                o.ExtraSubmissions))
            .ToListAsync(cancellationToken);

        return new AssignmentWorkflowDto(
            a.Id, a.ClassGroupId, a.Title, a.Description, a.DueAt, a.MaxScore, a.AllowLateSubmission,
            a.LatePenaltyPercentPerDay, a.AllowResubmission, AssignmentSettingsDto.From(a), files[a.Id].ToList(),
            overrides.OrderBy(o => o.Name, StringComparer.CurrentCulture).ToList());
    }
}

public sealed record SaveAssignmentWorkflowCommand(
    Guid AssignmentId,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    decimal MaxScore,
    bool AllowLateSubmission,
    decimal LatePenaltyPercentPerDay,
    bool AllowResubmission,
    AssignmentSettingsDto Settings,
    IReadOnlyList<Guid> FileIds) : IRequest;

internal sealed class SaveAssignmentWorkflowCommandValidator : AbstractValidator<SaveAssignmentWorkflowCommand>
{
    public SaveAssignmentWorkflowCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Description).MaximumLength(8000);
        RuleFor(x => x.MaxScore).GreaterThan(0).LessThanOrEqualTo(1000);
        RuleFor(x => x.LatePenaltyPercentPerDay).InclusiveBetween(0, 100);
        RuleFor(x => x.Settings).NotNull();
        RuleFor(x => x.FileIds).NotNull().Must(f => f is null || f.Count <= 20);
    }
}

internal sealed class SaveAssignmentWorkflowCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileAssetStore fileAssets) : IRequestHandler<SaveAssignmentWorkflowCommand>
{
    public async Task Handle(SaveAssignmentWorkflowCommand request, CancellationToken cancellationToken)
    {
        var a = await AssignmentWorkflowAccess.LoadForStaffAsync(
            dbContext, currentUser, request.AssignmentId, ClassTaCapability.ManageMaterials, cancellationToken);
        a.UpdateContent(request.Title, request.Description, a.AttachmentsJson);
        a.ConfigurePolicy(
            request.DueAt, request.MaxScore, request.AllowLateSubmission, request.LatePenaltyPercentPerDay,
            request.AllowResubmission, a.RubricId, a.GradeReleasePolicy, a.GradesPublishedAt);
        request.Settings.ApplyTo(a);
        await fileAssets.SetUsagesAsync(FileOwnerType.Assignment, a.Id, request.FileIds, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record SaveAssignmentOverrideCommand(
    Guid AssignmentId,
    Guid? StudentId,
    Guid? StudyGroupId,
    DateTimeOffset? DueAt,
    DateTimeOffset? CutoffAt,
    int ExtraSubmissions) : IRequest;

internal sealed class SaveAssignmentOverrideCommandValidator : AbstractValidator<SaveAssignmentOverrideCommand>
{
    public SaveAssignmentOverrideCommandValidator()
    {
        RuleFor(x => x).Must(x => x.StudentId.HasValue != x.StudyGroupId.HasValue)
            .WithMessage("Choose exactly one student or one group.");
        RuleFor(x => x.ExtraSubmissions).InclusiveBetween(0, 20);
    }
}

internal sealed class SaveAssignmentOverrideCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<SaveAssignmentOverrideCommand>
{
    public async Task Handle(SaveAssignmentOverrideCommand request, CancellationToken cancellationToken)
    {
        var a = await AssignmentWorkflowAccess.LoadForStaffAsync(
            dbContext, currentUser, request.AssignmentId, ClassTaCapability.ManageMaterials, cancellationToken);
        var belongsToClass = request.StudentId.HasValue
            ? await dbContext.Enrollments.AnyAsync(
                e => e.ClassGroupId == a.ClassGroupId && e.StudentId == request.StudentId, cancellationToken)
            : await dbContext.ClassStudyGroups.AnyAsync(
                g => g.ClassGroupId == a.ClassGroupId && g.Id == request.StudyGroupId, cancellationToken);
        if (!belongsToClass)
        {
            throw new NotFoundException("This student or group does not belong to the class.");
        }

        var existing = await dbContext.AssignmentOverrides.SingleOrDefaultAsync(
            o => o.AssignmentId == a.Id && o.StudentId == request.StudentId && o.StudyGroupId == request.StudyGroupId,
            cancellationToken);
        if (existing is null)
        {
            dbContext.AssignmentOverrides.Add(AssignmentOverride.Create(
                a.Id, request.StudentId, request.StudyGroupId, request.DueAt, request.CutoffAt, request.ExtraSubmissions));
        }
        else
        {
            existing.Update(request.DueAt, request.CutoffAt, request.ExtraSubmissions);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteAssignmentOverrideCommand(Guid AssignmentId, Guid OverrideId) : IRequest;

internal sealed class DeleteAssignmentOverrideCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<DeleteAssignmentOverrideCommand>
{
    public async Task Handle(DeleteAssignmentOverrideCommand request, CancellationToken cancellationToken)
    {
        await AssignmentWorkflowAccess.LoadForStaffAsync(
            dbContext, currentUser, request.AssignmentId, ClassTaCapability.ManageMaterials, cancellationToken);
        var item = await dbContext.AssignmentOverrides.SingleOrDefaultAsync(
                o => o.Id == request.OverrideId && o.AssignmentId == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<AssignmentOverride>(request.OverrideId);
        dbContext.AssignmentOverrides.Remove(item);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record GetStudentWorkQuery(Guid AssignmentId, Guid StudentId) : IRequest<StudentWorkDto>;

internal sealed class GetStudentWorkQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ISignedAttachmentUrlService signedUrls,
    TimeProvider timeProvider) : IRequestHandler<GetStudentWorkQuery, StudentWorkDto>
{
    public async Task<StudentWorkDto> Handle(GetStudentWorkQuery request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var assignment = await AssignmentWorkflowAccess.LoadForWorkAsync(
            dbContext, currentUser, request.AssignmentId, request.StudentId, now, cancellationToken);
        var callerId = currentUser.UserId!.Value;
        var tenantId = tenantContext.GetRequiredTenantId();

        var briefFiles = await dbContext.GetAttachedFilesAsync(FileOwnerType.Assignment, [assignment.Id], cancellationToken);
        var versions = await dbContext.AssignmentSubmissionVersions.AsNoTracking()
            .Where(v => v.AssignmentId == assignment.Id && v.StudentId == request.StudentId)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync(cancellationToken);
        var snapshots = versions.ToDictionary(v => v.Id, v => AssignmentRules.DeserializeFiles(v.FilesJson));
        var fileIds = snapshots.Values.SelectMany(f => f).Select(f => f.Id).Distinct().ToList();
        var stored = await dbContext.AssignmentSubmissionAttachments.AsNoTracking()
            .Where(f => fileIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var comments = await (
            from c in dbContext.SubmissionComments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.AuthorUserId equals u.Id
            where c.AssignmentId == assignment.Id && c.StudentId == request.StudentId
            orderby c.CreatedAt
            select new SubmissionCommentDto(c.Id, u.FullName, c.AuthorUserId == callerId, c.Body, c.CreatedAt))
            .ToListAsync(cancellationToken);

        var submission = await dbContext.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.AssignmentId == assignment.Id && s.StudentId == request.StudentId)
            .Select(s => new { s.Id, s.IsGradePublished })
            .SingleOrDefaultAsync(cancellationToken);
        var canSeeReturned = submission is not null
            && (currentUser.Role != UserRole.Student
                || (submission.IsGradePublished && assignment.AreGradesVisibleToStudent(now)));
        var returned = canSeeReturned
            ? (await dbContext.GetAttachedFilesAsync(FileOwnerType.SubmissionFeedback, [submission!.Id], cancellationToken))[submission.Id].ToList()
            : [];

        return new StudentWorkDto(
            briefFiles[assignment.Id].ToList(),
            versions.Select(v => new SubmissionVersionDto(
                v.VersionNumber, v.SubmittedAt, v.IsLate, v.TextContent, v.FileUrl,
                snapshots[v.Id].Where(f => stored.ContainsKey(f.Id)).Select(f => new AssignmentAttachmentDto(
                    f.Id, f.FileName, stored[f.Id].ContentType, f.SizeBytes,
                    signedUrls.CreateDownloadUrl(f.Id, tenantId, callerId), stored[f.Id].CreatedAt)).ToList())).ToList(),
            comments,
            returned);
    }
}

public sealed record AddSubmissionCommentCommand(Guid AssignmentId, Guid StudentId, string Body) : IRequest;

internal sealed class AddSubmissionCommentCommandValidator : AbstractValidator<AddSubmissionCommentCommand>
{
    public AddSubmissionCommentCommandValidator() =>
        RuleFor(x => x.Body).NotEmpty().MaximumLength(SubmissionComment.MaxBodyLength);
}

internal sealed class AddSubmissionCommentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AddSubmissionCommentCommand>
{
    public async Task Handle(AddSubmissionCommentCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var assignment = await AssignmentWorkflowAccess.LoadForWorkAsync(
            dbContext, currentUser, request.AssignmentId, request.StudentId, now, cancellationToken);
        var userId = currentUser.UserId!.Value;
        dbContext.SubmissionComments.Add(SubmissionComment.Create(assignment.Id, request.StudentId, userId, request.Body));

        var isStudent = currentUser.Role == UserRole.Student;
        var recipient = isStudent
            ? await dbContext.ClassGroups.Where(c => c.Id == assignment.ClassGroupId).Select(c => (Guid?)c.TeacherId).SingleOrDefaultAsync(cancellationToken)
            : request.StudentId;
        if (recipient.HasValue && recipient != userId)
        {
            var authorName = await dbContext.Users.Where(u => u.Id == userId).Select(u => u.FullName).SingleAsync(cancellationToken);
            dbContext.Notifications.Add(Notification.Create(
                recipient.Value,
                NotificationType.System,
                $"{authorName} đã trao đổi về bài tập",
                assignment.Title,
                now,
                isStudent
                    ? $"/teacher/assignments?assignment={assignment.Id}&student={request.StudentId}"
                    : $"/student/assignments?assignment={assignment.Id}"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record SetReturnedFilesCommand(Guid AssignmentId, Guid StudentId, IReadOnlyList<Guid> FileIds) : IRequest;

internal sealed class SetReturnedFilesCommandValidator : AbstractValidator<SetReturnedFilesCommand>
{
    public SetReturnedFilesCommandValidator() => RuleFor(x => x.FileIds).NotNull().Must(f => f is null || f.Count <= 10);
}

internal sealed class SetReturnedFilesCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileAssetStore fileAssets) : IRequestHandler<SetReturnedFilesCommand>
{
    public async Task Handle(SetReturnedFilesCommand request, CancellationToken cancellationToken)
    {
        var assignment = await AssignmentWorkflowAccess.LoadForStaffAsync(
            dbContext, currentUser, request.AssignmentId, ClassTaCapability.GradeAssignments, cancellationToken);
        var submissionId = await dbContext.AssignmentSubmissions
            .Where(s => s.AssignmentId == assignment.Id && s.StudentId == request.StudentId)
            .Select(s => (Guid?)s.Id)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new DomainException("This student has not submitted anything yet.");
        await fileAssets.SetUsagesAsync(FileOwnerType.SubmissionFeedback, submissionId, request.FileIds, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DownloadSubmissionsQuery(Guid AssignmentId) : IRequest<AssignmentAttachmentDownloadDto>;

/// <summary>All current work as one archive: a folder per student with files, text and link.</summary>
internal sealed class DownloadSubmissionsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IFileStorageService storage) : IRequestHandler<DownloadSubmissionsQuery, AssignmentAttachmentDownloadDto>
{
    private const long MaxTotalBytes = 200L * 1024 * 1024;

    public async Task<AssignmentAttachmentDownloadDto> Handle(DownloadSubmissionsQuery request, CancellationToken cancellationToken)
    {
        var assignment = await AssignmentWorkflowAccess.LoadForStaffAsync(
            dbContext, currentUser, request.AssignmentId, ClassTaCapability.GradeAssignments, cancellationToken);
        var submissions = await (
            from s in dbContext.AssignmentSubmissions.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on s.StudentId equals u.Id
            where s.AssignmentId == assignment.Id
            orderby u.FullName
            select new { s.StudentId, u.FullName, s.TextContent, s.FileUrl })
            .ToListAsync(cancellationToken);
        if (submissions.Count == 0)
        {
            throw new DomainException("There is nothing to download yet.");
        }

        var files = (await dbContext.AssignmentSubmissionAttachments.AsNoTracking()
            .Current()
            .Where(f => f.AssignmentId == assignment.Id && f.SubmissionId != null)
            .ToListAsync(cancellationToken))
            .ToLookup(f => f.StudentId);
        if (files.SelectMany(f => f).Sum(f => f.SizeBytes) > MaxTotalBytes)
        {
            throw new DomainException("The files are larger than 200 MB in total. Download them one student at a time.");
        }

        // A temporary file keeps large archives out of memory; it is removed when the response stream closes.
        var stream = new FileStream(
            Path.GetTempFileName(), FileMode.Open, FileAccess.ReadWrite, FileShare.None, 81920,
            FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        try
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                var missing = new List<string>();
                for (var i = 0; i < submissions.Count; i++)
                {
                    var s = submissions[i];
                    var folder = $"{i + 1:000} {SafeName(s.FullName)}/";
                    var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var file in files[s.StudentId])
                    {
                        await using var content = await storage.OpenReadAsync(file.StorageKey, cancellationToken);
                        if (content is null)
                        {
                            missing.Add($"{s.FullName}: {file.FileName}");
                            continue;
                        }

                        var name = SafeName(file.FileName);
                        if (!used.Add(name))
                        {
                            name = $"{used.Count} {name}";
                            used.Add(name);
                        }

                        await using var entry = zip.CreateEntry(folder + name, CompressionLevel.Fastest).Open();
                        await content.CopyToAsync(entry, cancellationToken);
                    }

                    var text = string.Join("\n\n", new[] { s.TextContent, s.FileUrl }.Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (text.Length > 0)
                    {
                        await WriteTextAsync(zip, folder + "bai-lam.txt", text);
                    }
                }

                if (missing.Count > 0)
                {
                    await WriteTextAsync(zip, "thieu-file.txt", string.Join('\n', missing));
                }
            }

            stream.Position = 0;
            return new AssignmentAttachmentDownloadDto(stream, $"{SafeName(assignment.Title)}.zip", "application/zip");
        }
        catch
        {
            await stream.DisposeAsync();
            throw;
        }
    }

    private static async Task WriteTextAsync(ZipArchive zip, string path, string text)
    {
        await using var writer = new StreamWriter(zip.CreateEntry(path).Open());
        await writer.WriteAsync(text);
    }

    private static string SafeName(string value)
    {
        const string forbidden = "<>:\"/\\|?*";
        var name = string.Concat(value.Select(c => char.IsControl(c) || forbidden.Contains(c) ? '_' : c)).Trim(' ', '.');
        return name.Length == 0 ? "file" : name.Length > 120 ? name[^120..] : name;
    }
}
