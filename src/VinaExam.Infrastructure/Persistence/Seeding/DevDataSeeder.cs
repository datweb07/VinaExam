using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds demo accounts, a sample question bank, and a published exam in Development so the
/// system is usable immediately after <c>docker compose up</c>. Idempotent.
/// </summary>
internal sealed partial class DevDataSeeder(
    AppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ILogger<DevDataSeeder> logger)
{
    private static readonly (string Email, string FullName, string Password, UserRole Role)[] DemoUsers =
    [
        ("admin@vinaexam.vn", "Quản trị viên Hệ thống", "Admin@123", UserRole.Admin),
        ("teacher@vinaexam.vn", "Nguyễn Văn Giáo Viên", "Teacher@123", UserRole.Teacher),
        ("student@vinaexam.vn", "Trần Thị Học Viên", "Student@123", UserRole.Student),
        ("parent@vinaexam.vn", "Trần Văn Phụ Huynh", "Parent@123", UserRole.Parent),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedUsersAsync(cancellationToken);
        await SeedQuestionBankAndExamAsync(cancellationToken);
        await SeedMiniLmsAsync(cancellationToken);
    }

    private async Task SeedUsersAsync(CancellationToken cancellationToken)
    {
        var existingEmails = (await dbContext.Users
            .IgnoreQueryFilters()
            .Select(u => u.NormalizedEmail)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var added = 0;
        foreach (var (email, fullName, password, role) in DemoUsers)
        {
            if (existingEmails.Contains(User.NormalizeEmail(email)))
            {
                continue;
            }

            var user = User.Create(email, fullName, role);
            user.SetPasswordHash(passwordHasher.Hash(user, password));
            dbContext.Users.Add(user);
            added++;
        }

        if (added > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            LogSeededUsers(logger, added);
        }
    }

    private async Task SeedQuestionBankAndExamAsync(CancellationToken cancellationToken)
    {
        if (await dbContext.Subjects.IgnoreQueryFilters().AnyAsync(s => s.Code == "IELTS-01", cancellationToken))
        {
            return;
        }

        var teacher = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Role == UserRole.Teacher, cancellationToken);
        if (teacher is null)
        {
            return;
        }

        var subject = Subject.Create("IELTS-01", "Tiếng Anh IELTS Foundation", "Ngân hàng câu hỏi mẫu cho khóa IELTS Foundation.");
        dbContext.Subjects.Add(subject);
        await dbContext.SaveChangesAsync(cancellationToken);

        var grammar = Topic.Create(subject.Id, "Grammar", "Ngữ pháp cơ bản và trung cấp");
        var vocab = Topic.Create(subject.Id, "Vocabulary", "Từ vựng học thuật");
        dbContext.Topics.AddRange(grammar, vocab);
        await dbContext.SaveChangesAsync(cancellationToken);

        Question[] sampleQuestions =
        [
            Question.Create(subject.Id, grammar.Id, Difficulty.Easy, QuestionType.SingleChoice,
                "She ___ to the library every Sunday.", teacher.Id,
                [new("go", false), new("goes", true), new("going", false), new("gone", false)],
                explanation: "Third-person singular in present simple takes -es."),
            Question.Create(subject.Id, grammar.Id, Difficulty.Easy, QuestionType.SingleChoice,
                "They ___ dinner when the phone rang.", teacher.Id,
                [new("were having", true), new("have", false), new("are having", false), new("had", false)],
                explanation: "Past continuous describes an action in progress interrupted by past simple."),
            Question.Create(subject.Id, grammar.Id, Difficulty.Easy, QuestionType.SingleChoice,
                "This book is ___ than that one.", teacher.Id,
                [new("interesting", false), new("more interesting", true), new("most interesting", false), new("interestinger", false)]),
            Question.Create(subject.Id, grammar.Id, Difficulty.Medium, QuestionType.SingleChoice,
                "If I ___ enough money, I would travel to Japan.", teacher.Id,
                [new("have", false), new("had", true), new("will have", false), new("having", false)],
                explanation: "Second conditional uses past simple in the if-clause."),
            Question.Create(subject.Id, grammar.Id, Difficulty.Medium, QuestionType.MultipleChoice,
                "Which sentences are grammatically correct?", teacher.Id,
                [
                    new("Neither the teacher nor the students were late.", true),
                    new("Each of the students has a laptop.", true),
                    new("He don't like coffee.", false),
                    new("She have been here since 2020.", false),
                ]),
            Question.Create(subject.Id, grammar.Id, Difficulty.Hard, QuestionType.SingleChoice,
                "Hardly ___ the station when the train departed.", teacher.Id,
                [new("we had reached", false), new("had we reached", true), new("we reached", false), new("did we reached", false)],
                explanation: "Negative adverbial inversion: Hardly + had + S + V3."),

            Question.Create(subject.Id, vocab.Id, Difficulty.Easy, QuestionType.SingleChoice,
                "Choose the synonym of 'rapid'.", teacher.Id,
                [new("slow", false), new("fast", true), new("heavy", false), new("quiet", false)]),
            Question.Create(subject.Id, vocab.Id, Difficulty.Easy, QuestionType.SingleChoice,
                "Choose the antonym of 'expand'.", teacher.Id,
                [new("grow", false), new("shrink", true), new("stretch", false), new("increase", false)]),
            Question.Create(subject.Id, vocab.Id, Difficulty.Medium, QuestionType.SingleChoice,
                "The new policy had a ___ impact on local businesses.", teacher.Id,
                [new("significant", true), new("significantly", false), new("significance", false), new("signify", false)]),
            Question.Create(subject.Id, vocab.Id, Difficulty.Medium, QuestionType.MultipleChoice,
                "Select all words that mean 'to reduce'.", teacher.Id,
                [new("diminish", true), new("curtail", true), new("escalate", false), new("amplify", false)]),
            Question.Create(subject.Id, vocab.Id, Difficulty.Hard, QuestionType.SingleChoice,
                "Her explanation was so ___ that everyone understood immediately.", teacher.Id,
                [new("ambiguous", false), new("lucid", true), new("obscure", false), new("cryptic", false)]),
            Question.Create(subject.Id, vocab.Id, Difficulty.Hard, QuestionType.SingleChoice,
                "The committee reached a ___ decision after hours of debate.", teacher.Id,
                [new("unanimous", true), new("redundant", false), new("trivial", false), new("ephemeral", false)]),
        ];

        dbContext.Questions.AddRange(sampleQuestions);

        var exam = Exam.Create(
            subject.Id,
            "IELTS Foundation — Kiểm tra giữa khóa (Demo)",
            durationMinutes: 15,
            passScore: 5.0m,
            createdByTeacherId: teacher.Id,
            matrixRules:
            [
                new(grammar.Id, Difficulty.Easy, 2, 1.0m),
                new(grammar.Id, Difficulty.Medium, 2, 1.5m),
                new(grammar.Id, Difficulty.Hard, 1, 2.0m),
                new(vocab.Id, Difficulty.Easy, 1, 1.0m),
                new(vocab.Id, Difficulty.Medium, 1, 1.5m),
                new(vocab.Id, Difficulty.Hard, 1, 1.5m),
            ],
            description: "Đề thi mẫu sinh tự động theo ma trận 8 câu (tổng 11 điểm).");
        exam.Publish();

        dbContext.Exams.Add(exam);
        await dbContext.SaveChangesAsync(cancellationToken);
        LogSeededQuestionBank(logger, sampleQuestions.Length);
    }

    private async Task SeedMiniLmsAsync(CancellationToken cancellationToken)
    {
        if (await dbContext.Courses.IgnoreQueryFilters().AnyAsync(c => c.Code == "IELTS-FND", cancellationToken))
        {
            return;
        }

        var teacher = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Role == UserRole.Teacher, cancellationToken);
        var student = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Role == UserRole.Student, cancellationToken);
        var parent = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Role == UserRole.Parent, cancellationToken);
        if (teacher is null || student is null)
        {
            return;
        }

        var course = Course.Create("IELTS-FND", "IELTS Foundation 5.5+", 4_500_000m, 24, "Khóa nền tảng IELTS cho học viên mới.");
        var roomA = Classroom.Create("P101", "Phòng 101 - Tầng 1", 20, "Cơ sở 1 - Hà Nội");
        var roomB = Classroom.Create("P102", "Phòng 102 - Tầng 1", 15, "Cơ sở 1 - Hà Nội");
        dbContext.Courses.Add(course);
        dbContext.Classrooms.AddRange(roomA, roomB);
        await dbContext.SaveChangesAsync(cancellationToken);

        var startDate = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(1));
        var classGroup = ClassGroup.Create(course.Id, "IELTS-K01", "IELTS Foundation K01 (Tối 2-4-6)", teacher.Id, 15, startDate);
        dbContext.ClassGroups.Add(classGroup);
        await dbContext.SaveChangesAsync(cancellationToken);

        var intervals = ScheduleConflictDetector.GenerateRecurringSessions(
            startDate,
            new TimeOnly(19, 0),
            TimeSpan.FromHours(2),
            TimeSpan.FromHours(7),
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            totalSessions: 6);

        for (var i = 0; i < intervals.Count; i++)
        {
            dbContext.ClassSessions.Add(ClassSession.Create(
                classGroup.Id,
                roomA.Id,
                teacher.Id,
                intervals[i].StartsAt,
                intervals[i].EndsAt,
                $"Buổi {i + 1}"));
        }

        dbContext.Enrollments.Add(Enrollment.Create(classGroup.Id, student.Id, DateTimeOffset.UtcNow));

        if (parent is not null)
        {
            dbContext.ParentStudentLinks.Add(ParentStudentLink.Create(parent.Id, student.Id, "Phụ huynh"));
        }

        if (!await dbContext.Invoices.AnyAsync(i => i.InvoiceCode == "VEX2026DEMO01", cancellationToken))
        {
            var demoInvoice = Invoice.Create(
                "VEX2026DEMO01",
                student.Id,
                classGroup.Id,
                "Học phí khóa IELTS Foundation K01 (Demo)",
                originalAmount: 4_500_000m,
                initialDiscountAmount: 500_000m,
                dueDate: startDate.AddDays(7),
                createdByUserId: null,
                DateTimeOffset.UtcNow);
            dbContext.Invoices.Add(demoInvoice);
            await dbContext.SaveChangesAsync(cancellationToken);

            var plan = InvoiceInstallment.GeneratePlan(demoInvoice.Id, demoInvoice.BalanceDue, 2, startDate.AddDays(7), 30);
            dbContext.InvoiceInstallments.AddRange(plan);
        }

        if (!await dbContext.ClassAnnouncements.AnyAsync(a => a.ClassGroupId == classGroup.Id, cancellationToken))
        {
            dbContext.ClassAnnouncements.Add(ClassAnnouncement.Create(
                classGroup.Id,
                teacher.Id,
                "Chào mừng đến lớp IELTS Foundation K01",
                "Các bạn nhớ chuẩn bị tài liệu Chương 1 và hoàn thành bài tập về nhà trước thứ 6.",
                isPinned: true));

            dbContext.LearningMaterials.Add(LearningMaterial.Create(
                classGroup.Id,
                "Chapter 1: Grammar Basics",
                "Slide tổng hợp Thì trong tiếng Anh",
                MaterialType.Link,
                "https://learnenglish.britishcouncil.org/grammar",
                teacher.Id,
                "Tài liệu tham khảo buổi 1"));

            dbContext.Assignments.Add(Assignment.Create(
                classGroup.Id,
                "Bài tập viết đoạn văn giới thiệu bản thân (150 từ)",
                DateTimeOffset.UtcNow.AddDays(7),
                maxScore: 10m,
                allowLateSubmission: true,
                teacher.Id,
                "Viết đoạn văn tiếng Anh giới thiệu bản thân và mục tiêu IELTS."));

            dbContext.GradebookWeightConfigs.Add(GradebookWeightConfig.Create(
                classGroup.Id,
                attendanceWeight: 10m,
                assignmentWeight: 30m,
                examWeight: 40m,
                progressWeight: 20m));

            dbContext.Notifications.Add(Notification.Create(
                student.Id,
                NotificationType.System,
                "Chào mừng bạn đến với VinaExam",
                "Kỳ thi IELTS Foundation và tài liệu lớp K01 đã sẵn sàng.",
                DateTimeOffset.UtcNow,
                "/vi/student/exams"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        LogSeededLms(logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded sample Mini LMS course, classrooms, class schedule, and parent link")]
    private static partial void LogSeededLms(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded {Count} development demo users")]
    private static partial void LogSeededUsers(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded sample subject, {Count} questions, and 1 published demo exam")]
    private static partial void LogSeededQuestionBank(ILogger logger, int count);
}
