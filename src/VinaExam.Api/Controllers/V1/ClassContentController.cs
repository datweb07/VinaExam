using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Lms;

namespace VinaExam.Api.Controllers.V1;

/// <summary>Course page made of sections and items: layout, access rules, progress, copies and templates.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitSettings.ApiDefaultPolicyName)]
public sealed class ClassContentController(ISender sender) : ControllerBase
{
    public sealed record SaveSectionRequest(
        int Version, string Title, string? Description, bool IsHidden, DateTimeOffset? AvailableFrom, int? Position = null);

    public sealed record BulkRequest(
        int Version, ContentBulkAction Action, IReadOnlyList<Guid>? SectionIds, IReadOnlyList<Guid>? ItemIds, Guid? TargetSectionId = null);

    public sealed record ReorderRequest(int Version, IReadOnlyList<ContentOrderSection> Sections);

    public sealed record AddItemRequest(
        int Version,
        Guid SectionId,
        ContentItemType Type,
        Guid? ReferenceId = null,
        string? Title = null,
        string? Body = null,
        ContentMaterialInput? Material = null,
        ContentVisibility Visibility = ContentVisibility.Visible,
        int? Position = null);

    public sealed record UpdateItemRequest(
        int Version,
        ContentVisibility Visibility,
        DateTimeOffset? AvailableFrom,
        DateTimeOffset? AvailableUntil,
        ContentCompletionRule CompletionRule,
        decimal? CompletionMinScore,
        Guid? RestrictedToStudyGroupId,
        IReadOnlyList<ContentPrerequisiteInput>? Prerequisites,
        string? Title = null,
        string? Body = null,
        ContentMaterialInput? Material = null);

    public sealed record ProgressRequest(bool IsCompleted);

    public sealed record ShiftDatesRequest(int Version, int Days);

    public sealed record CopyRequest(int Version, Guid SourceClassGroupId, IReadOnlyList<Guid>? SectionIds = null);

    public sealed record VersionRequest(int Version);

    public sealed record SaveTemplateRequest(string Name);

    public sealed record ApplyTemplateRequest(int Version, Guid TemplateId, bool Apply = false);

    public sealed record PreferenceRequest(bool IsPinned, bool IsHidden);

    /// <summary>The course page as the caller may see it. Parents pass the child; staff may preview as a student.</summary>
    [HttpGet("classes/{classId:guid}/content")]
    public async Task<ActionResult<ClassContentDto>> Get(
        Guid classId, [FromQuery] Guid? studentId, [FromQuery] bool asStudent, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetClassContentQuery(classId, studentId, asStudent), cancellationToken));

    [HttpGet("classes/{classId:guid}/content/items/{itemId:guid}")]
    public async Task<ActionResult<ContentItemDto>> GetItem(
        Guid classId, Guid itemId, [FromQuery] Guid? studentId, [FromQuery] bool asStudent, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetContentItemQuery(classId, itemId, studentId, asStudent), cancellationToken));

    [HttpPut("classes/{classId:guid}/content/items/{itemId:guid}/progress")]
    [Authorize(Policy = Policies.StudentOnly)]
    public async Task<IActionResult> SetProgress(
        Guid classId, Guid itemId, [FromBody] ProgressRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new SetContentItemProgressCommand(classId, itemId, request.IsCompleted), cancellationToken);
        return NoContent();
    }

    [HttpPost("classes/{classId:guid}/content/sections")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> CreateSection(
        Guid classId, [FromBody] SaveSectionRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new SaveContentSectionCommand(
                classId, request.Version, null, request.Title, request.Description, request.IsHidden, request.AvailableFrom, request.Position),
            cancellationToken));

    [HttpPut("classes/{classId:guid}/content/sections/{sectionId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> UpdateSection(
        Guid classId, Guid sectionId, [FromBody] SaveSectionRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new SaveContentSectionCommand(
                classId, request.Version, sectionId, request.Title, request.Description, request.IsHidden, request.AvailableFrom),
            cancellationToken));

    [HttpPost("classes/{classId:guid}/content/items")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> AddItem(
        Guid classId, [FromBody] AddItemRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new AddContentItemCommand(
                classId, request.Version, request.SectionId, request.Type, request.ReferenceId, request.Title, request.Body,
                request.Material, request.Visibility, request.Position),
            cancellationToken));

    [HttpPut("classes/{classId:guid}/content/items/{itemId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> UpdateItem(
        Guid classId, Guid itemId, [FromBody] UpdateItemRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new UpdateContentItemCommand(
                classId, request.Version, itemId, request.Visibility, request.AvailableFrom, request.AvailableUntil,
                request.CompletionRule, request.CompletionMinScore, request.RestrictedToStudyGroupId, request.Prerequisites ?? [],
                request.Title, request.Body, request.Material),
            cancellationToken));

    /// <summary>Hide, show, remove, restore, move or duplicate many entries in one step.</summary>
    [HttpPost("classes/{classId:guid}/content/bulk")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> Bulk(
        Guid classId, [FromBody] BulkRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new BulkContentCommand(
                classId, request.Version, request.Action, request.SectionIds ?? [], request.ItemIds ?? [], request.TargetSectionId),
            cancellationToken));

    /// <summary>Saves the complete order. Returns 409 when somebody else changed the page first.</summary>
    [HttpPut("classes/{classId:guid}/content/order")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> Reorder(
        Guid classId, [FromBody] ReorderRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ReorderContentCommand(classId, request.Version, request.Sections), cancellationToken));

    /// <summary>Exams, sessions and topics that can be added, plus everything removed from the page.</summary>
    [HttpGet("classes/{classId:guid}/content/candidates")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentCandidatesDto>> Candidates(Guid classId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetContentCandidatesQuery(classId), cancellationToken));

    [HttpGet("classes/{classId:guid}/content/progress")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentProgressDto>> Progress(Guid classId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetContentProgressQuery(classId), cancellationToken));

    [HttpGet("classes/{classId:guid}/content/items/{itemId:guid}/delete-impact")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentDeleteImpactDto>> DeleteImpact(Guid classId, Guid itemId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetContentDeleteImpactQuery(classId, itemId), cancellationToken));

    /// <summary>Deletes the material or assignment itself (recoverable from the recycle bin).</summary>
    [HttpDelete("classes/{classId:guid}/content/items/{itemId:guid}")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> DeleteRecord(
        Guid classId, Guid itemId, [FromQuery] int contentVersion, [FromQuery] int confirmedStudentWork, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new DeleteContentRecordCommand(classId, contentVersion, itemId, confirmedStudentWork), cancellationToken));

    [HttpPost("classes/{classId:guid}/content/shift-dates")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> ShiftDates(
        Guid classId, [FromBody] ShiftDatesRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new ShiftContentDatesCommand(classId, request.Version, request.Days), cancellationToken));

    [HttpPost("classes/{classId:guid}/content/copy")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> Copy(
        Guid classId, [FromBody] CopyRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new CopyContentCommand(classId, request.Version, request.SourceClassGroupId, request.SectionIds), cancellationToken));

    [HttpPost("classes/{classId:guid}/content/from-lesson-plan")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ContentChangeDto>> FromLessonPlan(
        Guid classId, [FromBody] VersionRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new CreateSectionsFromLessonPlanCommand(classId, request.Version), cancellationToken));

    [HttpGet("course-templates")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<IReadOnlyList<CourseTemplateDto>>> Templates(CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetCourseTemplatesQuery(), cancellationToken));

    [HttpPost("classes/{classId:guid}/content/template")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<Guid>> SaveTemplate(
        Guid classId, [FromBody] SaveTemplateRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new SaveCourseTemplateCommand(classId, request.Name), cancellationToken));

    /// <summary>Previews (default) or applies the course template to a class.</summary>
    [HttpPost("classes/{classId:guid}/content/apply-template")]
    [Authorize(Policy = Policies.TeacherOrAdmin)]
    public async Task<ActionResult<ApplyCourseTemplateResultDto>> ApplyTemplate(
        Guid classId, [FromBody] ApplyTemplateRequest request, CancellationToken cancellationToken) =>
        Ok(await sender.Send(
            new ApplyCourseTemplateCommand(classId, request.TemplateId, request.Version, request.Apply), cancellationToken));

    /// <summary>Courses of the signed-in student, or of a parent's child, with progress.</summary>
    [HttpGet("my-courses")]
    public async Task<ActionResult<IReadOnlyList<CourseCardDto>>> MyCourses(
        [FromQuery] Guid? studentId, CancellationToken cancellationToken) =>
        Ok(await sender.Send(new GetMyCoursesQuery(studentId), cancellationToken));

    [HttpPut("my-courses/{classId:guid}/preference")]
    [Authorize(Policy = Policies.StudentOnly)]
    public async Task<IActionResult> SetPreference(
        Guid classId, [FromBody] PreferenceRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateCoursePreferenceCommand(classId, request.IsPinned, request.IsHidden), cancellationToken);
        return NoContent();
    }
}
