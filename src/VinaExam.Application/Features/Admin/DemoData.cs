using System.Security.Cryptography;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Admin;

public sealed record DemoDataStatusDto(bool HasDemoData, bool CanCreate, int Records);

public sealed record GetDemoDataStatusQuery : IRequest<DemoDataStatusDto>;

internal sealed class GetDemoDataStatusQueryHandler(IAppDbContext dbContext, ITenantContext tenantContext)
    : IRequestHandler<GetDemoDataStatusQuery, DemoDataStatusDto>
{
    public async Task<DemoDataStatusDto> Handle(GetDemoDataStatusQuery request, CancellationToken cancellationToken)
    {
        var records = await dbContext.DemoDataItems.CountAsync(cancellationToken);
        return new DemoDataStatusDto(records > 0, records == 0 && !await DemoData.HasRealDataAsync(dbContext, tenantContext, cancellationToken), records);
    }
}

internal static class DemoData
{
    /// <summary>Anything beyond administrators counts, also what is in the trash: it can be restored.</summary>
    public static async Task<bool> HasRealDataAsync(IAppDbContext dbContext, ITenantContext tenantContext, CancellationToken cancellationToken) =>
        await dbContext.Users.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(u => u.Role != UserRole.Admin, cancellationToken)
        || await dbContext.Courses.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(cancellationToken)
        || await dbContext.Classrooms.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(cancellationToken)
        || await dbContext.ClassGroups.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(cancellationToken)
        || await dbContext.Subjects.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(cancellationToken)
        || await dbContext.Exams.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(cancellationToken)
        || await dbContext.AdmissionLeads.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(cancellationToken)
        || await dbContext.Invoices.AnyAsync(cancellationToken);
}

/// <summary>Fills an empty center with a small sample: a class with students, a timetable, grades, questions and an exam.</summary>
public sealed record CreateDemoDataCommand : IRequest<int>;

internal sealed class CreateDemoDataCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : IRequestHandler<CreateDemoDataCommand, int>
{
    private static readonly string[] StudentNames = ["Trần Gia Bảo", "Lê Khánh Chi", "Phạm Đức Duy", "Hoàng Thu Hà", "Vũ Quốc Khánh"];

    public async Task<int> Handle(CreateDemoDataCommand request, CancellationToken cancellationToken)
    {
        if (await dbContext.DemoDataItems.AnyAsync(cancellationToken) || await DemoData.HasRealDataAsync(dbContext, tenantContext, cancellationToken))
        {
            throw new ConflictException("Sample data can only be created while the center has no data of its own.");
        }

        var now = timeProvider.GetUtcNow();
        var batchId = Guid.NewGuid();
        var records = 0;
        T Add<T>(DbSet<T> set, T entity)
            where T : Entity
        {
            set.Add(entity);
            dbContext.DemoDataItems.Add(DemoDataItem.Create(batchId, typeof(T).Name, entity.Id, now));
            records++;
            return entity;
        }

        // ".invalid" can never be a real mailbox, and nobody knows the passwords: an administrator can set one to try an account.
        User AddUser(string name, string fullName, UserRole role)
        {
            var user = User.Create($"{name}@demo.invalid", $"{fullName} (mẫu)", role);
            user.SetPasswordHash(passwordHasher.Hash(user, Convert.ToHexString(RandomNumberGenerator.GetBytes(24))));
            return Add(dbContext.Users, user);
        }

        var teacher = AddUser("giaovien", "Nguyễn Minh Anh", UserRole.Teacher);
        var students = StudentNames
            .Select((name, i) => AddUser($"hocvien{i + 1}", name, UserRole.Student)).ToList();
        var parent = AddUser("phuhuynh", "Trần Văn Bình", UserRole.Parent);
        Add(dbContext.ParentStudentLinks, ParentStudentLink.Create(parent.Id, students[0].Id, "Phụ huynh"));

        var zone = await CenterCare.TenantClock.GetZoneAsync(dbContext, tenantContext, cancellationToken);
        var today = CenterCare.TenantClock.Today(now, zone);
        var course = Add(dbContext.Courses, Course.Create("MAU-TA", "Tiếng Anh giao tiếp (mẫu)", 2_500_000m, 12, "Khóa học mẫu để làm quen với hệ thống."));
        var room = Add(dbContext.Classrooms, Classroom.Create("MAU-P1", "Phòng mẫu 1", 20));
        var classGroup = Add(dbContext.ClassGroups, ClassGroup.Create(course.Id, "MAU-K01", "Lớp mẫu K01", teacher.Id, 15, today.AddDays(-14)));
        foreach (var student in students)
        {
            Add(dbContext.Enrollments, Enrollment.Create(classGroup.Id, student.Id, now.AddDays(-14)));
        }

        for (var i = 0; i < 8; i++)
        {
            var start = CenterCare.TenantClock.StartOfDay(today.AddDays(-14 + (i * 4)), zone).AddHours(18);
            var session = Add(dbContext.ClassSessions, ClassSession.Create(classGroup.Id, room.Id, teacher.Id, start, start.AddMinutes(90), $"Buổi {i + 1}"));
            if (start >= now)
            {
                continue;
            }

            for (var s = 0; s < students.Count; s++)
            {
                var status = (i + s) % 6 == 5 ? AttendanceStatus.Absent : (i + s) % 5 == 4 ? AttendanceStatus.Late : AttendanceStatus.Present;
                Add(dbContext.AttendanceRecords, AttendanceRecord.Create(session.Id, students[s].Id, status));
            }
        }

        decimal[] scores = [8.5m, 7m, 6m, 9m, 4.5m];
        for (var s = 0; s < students.Count; s++)
        {
            Add(dbContext.ProgressGrades, ProgressGrade.Create(classGroup.Id, students[s].Id, "Kiểm tra 15 phút", scores[s], 10m, 1m, teacher.Id, now.AddDays(-3)));
        }

        Add(dbContext.ClassAnnouncements, ClassAnnouncement.Create(classGroup.Id, teacher.Id, "Chào mừng các bạn đến với lớp mẫu", "Buổi học tới chúng ta ôn từ vựng bài 1 và 2.", isPinned: true));
        Add(dbContext.Assignments, Assignment.Create(classGroup.Id, "Viết đoạn văn giới thiệu bản thân", now.AddDays(5), 10m, true, teacher.Id, "Viết khoảng 100 từ bằng tiếng Anh."));

        var subject = Add(dbContext.Subjects, Subject.Create("MAU-TA", "Tiếng Anh (mẫu)", "Ngân hàng câu hỏi mẫu."));
        var topic = Add(dbContext.Topics, Topic.Create(subject.Id, "Ngữ pháp cơ bản"));
        (string Content, string Right, string[] Wrong)[] items =
        [
            ("She ___ to school every day.", "goes", ["go", "going", "gone"]),
            ("They ___ dinner when I called.", "were having", ["have", "has", "having"]),
            ("I have lived here ___ 2020.", "since", ["for", "from", "at"]),
            ("This book is ___ than that one.", "better", ["good", "best", "more good"]),
            ("There aren't ___ apples left.", "any", ["some", "much", "a"]),
            ("If it rains, we ___ at home.", "will stay", ["stayed", "stays", "staying"]),
        ];
        foreach (var (content, right, wrong) in items)
        {
            Add(dbContext.Questions, Question.Create(
                subject.Id, topic.Id, Difficulty.Easy, QuestionType.SingleChoice, content, teacher.Id,
                [new(right, true), .. wrong.Select(w => new QuestionOptionInput(w, false))]));
        }

        var exam = Exam.Create(
            subject.Id, "Đề thi mẫu", 15, 2.5m, teacher.Id, [new ExamMatrixRuleInput(topic.Id, Difficulty.Easy, 5, 1m)],
            "Đề mẫu gồm 5 câu trắc nghiệm.", maxAttempts: 3, assignedClassGroupId: classGroup.Id);
        exam.Publish();
        Add(dbContext.Exams, exam);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two clicks at the same moment: the second one meets the unique addresses and codes of the first.
            throw new ConflictException("Sample data can only be created while the center has no data of its own.");
        }

        return records;
    }
}

public sealed record DeleteDemoDataCommand : IRequest<int>;

internal sealed class DeleteDemoDataCommandHandler(IDemoDataRemover remover) : IRequestHandler<DeleteDemoDataCommand, int>
{
    public async Task<int> Handle(DeleteDemoDataCommand request, CancellationToken cancellationToken)
    {
        var result = await remover.RemoveAsync(cancellationToken);
        return result.Blockers.Count == 0
            ? result.Deleted
            : throw new ConflictException($"Nothing was deleted. Real records still use the sample data: {string.Join(", ", result.Blockers)}.");
    }
}
