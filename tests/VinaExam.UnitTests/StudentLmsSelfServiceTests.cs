using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.StudentPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests;

public sealed class StudentLmsSelfServiceTests
{
    [Fact]
    public void LeaveRequest_ResolvesOnceAndRejectsSecondResolution()
    {
        var now = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        var req = StudentLeaveRequest.Create(Guid.NewGuid(), Guid.NewGuid(), "Medical appointment", makeupPreference: "Saturday morning");

        req.Status.Should().Be(StudentRequestStatus.Pending);
        req.Resolve(approve: true, Guid.NewGuid(), "Approved for Saturday makeup", now);
        req.Status.Should().Be(StudentRequestStatus.Approved);

        var act = () => req.Resolve(approve: false, Guid.NewGuid(), "Late change", now.AddMinutes(5));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void EnrollmentRequest_ValidatesRequiredClassIdsByRequestType()
    {
        var studentId = Guid.NewGuid();
        var actEnroll = () => StudentEnrollmentRequest.Create(studentId, EnrollmentRequestType.Enroll, null, null, null);
        actEnroll.Should().Throw<DomainException>();

        var actTransfer = () => StudentEnrollmentRequest.Create(studentId, EnrollmentRequestType.Transfer, Guid.NewGuid(), null, "Schedule clash");
        actTransfer.Should().Throw<DomainException>();

        var valid = StudentEnrollmentRequest.Create(studentId, EnrollmentRequestType.Transfer, Guid.NewGuid(), Guid.NewGuid(), "Schedule clash");
        valid.Status.Should().Be(StudentRequestStatus.Pending);
    }

    [Fact]
    public void ClassFeedbackSurvey_ComputesDeterministicAnonymousHashAndEnforcesRatingRange()
    {
        var tenantId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var h1 = ClassFeedbackSurvey.ComputeAnonymousHash(tenantId, classId, studentId);
        var h2 = ClassFeedbackSurvey.ComputeAnonymousHash(tenantId, classId, studentId);
        h1.Should().Be(h2);
        h1.Length.Should().Be(64);
        h1.Should().NotContain(studentId.ToString());

        var bad = () => ClassFeedbackSurvey.Create(tenantId, classId, studentId, 6, "Great", now);
        bad.Should().Throw<DomainException>();
    }

    [Fact]
    public void AssignmentSubmission_AllowsResubmitBeforeGradingAndBlocksAfterGrading()
    {
        var dueAt = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var sub = AssignmentSubmission.Submit(Guid.NewGuid(), Guid.NewGuid(), dueAt, true, dueAt.AddDays(-1), "Draft 1", null);

        sub.Resubmit(dueAt, true, dueAt.AddHours(-2), "Draft 2 revised", "https://files.example/hw.pdf");
        sub.TextContent.Should().Be("Draft 2 revised");
        sub.FileUrl.Should().Be("https://files.example/hw.pdf");

        sub.Grade(9m, 10m, "Well done", Guid.NewGuid(), dueAt.AddHours(1));
        var act = () => sub.Resubmit(dueAt, true, dueAt.AddHours(2), "Draft 3", null);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Assignment_AreGradesVisibleToStudent_RespectsImmediateManualBatchAndScheduledPolicies()
    {
        var now = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var classId = Guid.NewGuid();
        var teacherId = Guid.NewGuid();

        var immediate = Assignment.Create(
            classId, "Immediate HW", now.AddDays(1), 10m, true, teacherId,
            gradeReleasePolicy: AssignmentGradeReleasePolicy.Immediate);
        immediate.AreGradesVisibleToStudent(now).Should().BeTrue();

        var manual = Assignment.Create(
            classId, "Manual HW", now.AddDays(1), 10m, true, teacherId,
            gradeReleasePolicy: AssignmentGradeReleasePolicy.ManualBatch);
        manual.AreGradesVisibleToStudent(now).Should().BeFalse();
        manual.PublishGrades(now);
        manual.AreGradesVisibleToStudent(now).Should().BeTrue();

        var scheduled = Assignment.Create(
            classId, "Scheduled HW", now.AddDays(1), 10m, true, teacherId,
            gradeReleasePolicy: AssignmentGradeReleasePolicy.Scheduled,
            gradesPublishedAt: now.AddHours(2));
        scheduled.AreGradesVisibleToStudent(now).Should().BeFalse();
        scheduled.AreGradesVisibleToStudent(now.AddHours(2)).Should().BeTrue();
    }

    [Fact]
    public void Assignment_ComputeLatePenalty_CalculatesDailyPenaltyAndCapsAtRawScore()
    {
        var dueAt = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var asg = Assignment.Create(
            Guid.NewGuid(), "Essay", dueAt, 10m, true, Guid.NewGuid(),
            latePenaltyPercentPerDay: 10m);

        asg.ComputeLatePenalty(dueAt.AddMinutes(-1), 8m).Should().Be(0m);
        asg.ComputeLatePenalty(dueAt.AddHours(1), 8m).Should().Be(0.8m);
        asg.ComputeLatePenalty(dueAt.AddDays(2).AddMinutes(5), 8m).Should().Be(2.4m);
        asg.ComputeLatePenalty(dueAt.AddDays(15), 8m).Should().Be(8m);
    }

    [Fact]
    public void AssignmentAttachmentValidator_ValidatesWhitelistMagicBytesAndSizeLimits()
    {
        var validPdf = "%PDF-1.7\nhello"u8.ToArray();
        var (pdfName, pdfMime) = AssignmentAttachmentValidator.ValidateOrThrow("homework.pdf", validPdf);
        pdfName.Should().Be("homework.pdf");
        pdfMime.Should().Be("application/pdf");

        var validPng = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 };
        var (_, pngMime) = AssignmentAttachmentValidator.ValidateOrThrow("photo.png", validPng);
        pngMime.Should().Be("image/png");

        var validTxt = "My essay answer"u8.ToArray();
        var (_, txtMime) = AssignmentAttachmentValidator.ValidateOrThrow("notes.txt", validTxt);
        txtMime.Should().Be("text/plain");

        // Reject disallowed extension
        var actExe = () => AssignmentAttachmentValidator.ValidateOrThrow("virus.exe", [0x4D, 0x5A, 0x00]);
        actExe.Should().Throw<DomainException>().Which.ErrorCode.Should().Be(ErrorCodes.FileTypeNotAllowed);

        // Reject spoofed PDF containing Windows PE (MZ) executable header
        var actSpoof = () => AssignmentAttachmentValidator.ValidateOrThrow("fake.pdf", [0x4D, 0x5A, 0x90, 0x00, 0x03]);
        actSpoof.Should().Throw<DomainException>().Which.ErrorCode.Should().Be(ErrorCodes.FileTypeNotAllowed);

        // Reject file exceeding 10 MB
        var oversized = new byte[AssignmentAttachmentValidator.MaxFileSizeBytes + 1];
        oversized[0] = 0x25;
        oversized[1] = 0x50;
        oversized[2] = 0x44;
        oversized[3] = 0x46;
        oversized[4] = 0x2D;
        var actTooBig = () => AssignmentAttachmentValidator.ValidateOrThrow("huge.pdf", oversized);
        actTooBig.Should().Throw<DomainException>().Which.ErrorCode.Should().Be(ErrorCodes.FileTooLarge);
    }

    [Fact]
    public void AssignmentSubmission_AllowsSubmittingWithAttachmentsOnly()
    {
        var dueAt = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var sub = AssignmentSubmission.Submit(
            Guid.NewGuid(), Guid.NewGuid(), dueAt, true, dueAt.AddHours(-1), null, null, hasAttachments: true);
        sub.Status.Should().Be(AssignmentSubmissionStatus.Submitted);
    }

    [Fact]
    public void StudentStudyGroupMemberDto_ExposesNoMinorPiiProperties_PerAdr051()
    {
        var propNames = typeof(StudentStudyGroupMemberDto)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();

        propNames.Should().BeEquivalentTo(["FullName", "IsLeader", "IsMe"]);
        propNames.Should().NotContain(n =>
            n.Contains("Email", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Phone", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Address", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AssignmentSubmission_TracksStudyGroupAndSubmittedByStudent()
    {
        var dueAt = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        var groupId = Guid.NewGuid();
        var submitterId = Guid.NewGuid();
        var teammateId = Guid.NewGuid();

        var sub = AssignmentSubmission.Submit(
            Guid.NewGuid(), teammateId, dueAt, true, dueAt.AddHours(-2), "Group work", null);
        sub.SetStudyGroup(groupId);
        sub.SetSubmittedBy(submitterId);

        sub.StudyGroupId.Should().Be(groupId);
        sub.SubmittedByStudentId.Should().Be(submitterId);
        sub.StudentId.Should().Be(teammateId);
    }

    [Fact]
    public void StudentSessionHomeworkDto_ExcludesTeacherRemarksAndAbsentStudentLists()
    {
        var propNames = typeof(StudentSessionHomeworkDto)
            .GetProperties()
            .Select(p => p.Name)
            .ToArray();

        propNames.Should().NotContain(n =>
            n.Contains("Remark", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Absent", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Present", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Private", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void StudentReportCard_StartsAsDraftAndTransitionsToPublished()
    {
        var now = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        var rc = StudentReportCard.CreateDraft(
            Guid.NewGuid(), Guid.NewGuid(), "HK1 2026", 9.0m, 8.5m, 8.0m, 8.8m, 8.5m, 95m, Guid.NewGuid(), "Good progress");

        rc.Status.Should().Be(ReportCardStatus.Draft);
        rc.PublishedAt.Should().BeNull();

        var publisherId = Guid.NewGuid();
        rc.Publish(publisherId, now);
        rc.Status.Should().Be(ReportCardStatus.Published);
        rc.PublishedAt.Should().Be(now);
        rc.PublishedByUserId.Should().Be(publisherId);
    }

    [Fact]
    public void StudentCloHelper_ClassifiesAttainmentTiersAccurately()
    {
        StudentCloHelper.ClassifyStatus(null).Should().Be(StudentCloHelper.StatusNoEvidence);
        StudentCloHelper.ClassifyStatus(85m).Should().Be(StudentCloHelper.StatusAchieved);
        StudentCloHelper.ClassifyStatus(80m).Should().Be(StudentCloHelper.StatusAchieved);
        StudentCloHelper.ClassifyStatus(79.9m).Should().Be(StudentCloHelper.StatusNearTarget);
        StudentCloHelper.ClassifyStatus(60m).Should().Be(StudentCloHelper.StatusNearTarget);
        StudentCloHelper.ClassifyStatus(59.9m).Should().Be(StudentCloHelper.StatusNeedsImprovement);
        StudentCloHelper.ClassifyStatus(0m).Should().Be(StudentCloHelper.StatusNeedsImprovement);
    }

    [Fact]
    public void ClassGroup_ShareLessonPlanWithStudents_DefaultsToFalseAndToggles()
    {
        var cls = ClassGroup.Create(
            Guid.NewGuid(), "CLS-01", "Math 10", Guid.NewGuid(), 30, new DateOnly(2026, 9, 1));
        cls.ShareLessonPlanWithStudents.Should().BeFalse();
        cls.SetShareLessonPlanWithStudents(true);
        cls.ShareLessonPlanWithStudents.Should().BeTrue();
        cls.SetShareLessonPlanWithStudents(false);
        cls.ShareLessonPlanWithStudents.Should().BeFalse();
    }

    [Fact]
    public void UserAccessibilityPreference_ValidatesFontScaleAndLineHeight()
    {
        var pref = UserAccessibilityPreference.Create(
            Guid.NewGuid(), "LG", true, true, "Loose", false);

        pref.FontScale.Should().Be("lg");
        pref.LineHeight.Should().Be("loose");
        pref.HighContrast.Should().BeTrue();
        pref.ReducedMotion.Should().BeTrue();
        pref.KeyboardShortcutsEnabled.Should().BeFalse();

        var badScale = () => pref.Update("huge", false, false, "normal", true);
        badScale.Should().Throw<DomainException>();

        var badLh = () => pref.Update("md", false, false, "ultra", true);
        badLh.Should().Throw<DomainException>();
    }

    [Fact]
    public void StudentSearchQueryValidator_EnforcesMinTwoCharsAndMaxLength()
    {
        StudentSearchQueryValidator.NormalizeQuery(null).Should().BeNull();
        StudentSearchQueryValidator.NormalizeQuery("   ").Should().BeNull();
        StudentSearchQueryValidator.NormalizeQuery("a").Should().BeNull();
        StudentSearchQueryValidator.NormalizeQuery("  ab  ").Should().Be("ab");
        StudentSearchQueryValidator.NormalizeQuery(new string('x', 120))!.Length
            .Should().Be(StudentSearchQueryValidator.MaxQueryLength);
    }

    [Fact]
    public void UserNotificationSetting_ValidatesQuietHoursAndHandlesOvernightWindows()
    {
        var now = DateTimeOffset.UtcNow;
        var overnight = UserNotificationSetting.Create(Guid.NewGuid(), true, "22:00", "07:00", now);
        overnight.IsQuietAt(new TimeOnly(23, 30)).Should().BeTrue();
        overnight.IsQuietAt(new TimeOnly(2, 15)).Should().BeTrue();
        overnight.IsQuietAt(new TimeOnly(7, 0)).Should().BeFalse();
        overnight.IsQuietAt(new TimeOnly(14, 0)).Should().BeFalse();

        var daytime = UserNotificationSetting.Create(Guid.NewGuid(), true, "12:00", "14:00", now);
        daytime.IsQuietAt(new TimeOnly(13, 0)).Should().BeTrue();
        daytime.IsQuietAt(new TimeOnly(15, 0)).Should().BeFalse();

        var disabled = UserNotificationSetting.Create(Guid.NewGuid(), false, "22:00", "07:00", now);
        disabled.IsQuietAt(new TimeOnly(23, 30)).Should().BeFalse();

        var bad = () => UserNotificationSetting.Create(Guid.NewGuid(), true, "25:99", "07:00", now);
        bad.Should().Throw<DomainException>();
    }
}
