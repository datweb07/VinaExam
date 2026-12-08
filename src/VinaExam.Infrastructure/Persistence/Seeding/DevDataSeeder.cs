using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds platform SuperAdmin, two isolated demo tenants (<c>default</c> and <c>sunshine</c>),
/// demo accounts, sample question banks, exams, LMS classes, and invoices in Development so
/// the system is usable immediately after <c>docker compose up</c>. Idempotent.
/// </summary>
internal sealed partial class DevDataSeeder(
    AppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITenantContext tenantContext,
    ILogger<DevDataSeeder> logger)
{
    public static readonly Guid SunshineTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly (string Email, string FullName, string Password, UserRole Role)[] DemoUsers =
    [
        ("admin@vinaexam.vn", "Quản trị viên Hệ thống", "Admin@123", UserRole.Admin),
        ("teacher@vinaexam.vn", "Nguyễn Văn Giáo Viên", "Teacher@123", UserRole.Teacher),
        ("student@vinaexam.vn", "Trần Thị Học Viên", "Student@123", UserRole.Student),
        ("parent@vinaexam.vn", "Trần Văn Phụ Huynh", "Parent@123", UserRole.Parent),
    ];

    private static readonly (string Email, string FullName, string Password, UserRole Role)[] SunshineDemoUsers =
    [
        ("admin@sunshine.edu.vn", "Admin Sunshine Academy", "Admin@123", UserRole.Admin),
        ("teacher@sunshine.edu.vn", "Lê Minh Giáo Viên (Sunshine)", "Teacher@123", UserRole.Teacher),
        // Intentionally shares the same email as default tenant student to demonstrate cross-tenant email independence.
        ("student@vinaexam.vn", "Trần Thị Học Viên (Sunshine)", "Student@123", UserRole.Student),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedPlansAsync(cancellationToken);
        var (defaultTenant, sunshineTenant) = await SeedTenantsAsync(cancellationToken);
        await SeedSuperAdminAsync(cancellationToken);

        // Tenant 1: default
        tenantContext.SetTenant(defaultTenant.Id, defaultTenant.Slug);
        await SeedUsersAsync(DemoUsers, cancellationToken);
        await SeedQuestionBankAndExamAsync(cancellationToken);
        await SeedMiniLmsAsync(cancellationToken);

        // Tenant 2: sunshine
        tenantContext.SetTenant(sunshineTenant.Id, sunshineTenant.Slug);
        await SeedUsersAsync(SunshineDemoUsers, cancellationToken);
        await SeedSunshineSampleDataAsync(cancellationToken);

        tenantContext.ClearTenant();
    }

    private async Task SeedPlansAsync(CancellationToken cancellationToken)
    {
        var existingCodes = (await dbContext.Plans
            .AsNoTracking()
            .Select(p => p.Code)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Plan[] defaultPlans =
        [
            Plan.Create(
                code: "free",
                name: "Free",
                planType: TenantPlanType.Trial,
                monthlyPriceVnd: 0m,
                yearlyPriceVnd: 0m,
                monthlyPriceUsd: 0m,
                yearlyPriceUsd: 0m,
                trialDays: 7,
                maxUsers: 50,
                maxStorageBytes: 536_870_912L, // 512 MB
                aiMonthlyRequests: 0,
                featuresCsv: "exam.core,lms.core,billing.vietqr,import.csv,reports.csv",
                isPopular: false,
                displayOrder: 1,
                explicitId: Plan.FreePlanId),
            Plan.Create(
                code: "pro",
                name: "Pro",
                planType: TenantPlanType.Standard,
                monthlyPriceVnd: 499_000m,
                yearlyPriceVnd: 4_790_000m,
                monthlyPriceUsd: 19m,
                yearlyPriceUsd: 182m,
                trialDays: 7,
                maxUsers: 500,
                maxStorageBytes: 10_737_418_240L, // 10 GB
                aiMonthlyRequests: 0,
                featuresCsv: "exam.core,lms.core,billing.vietqr,billing.sepay,import.csv,reports.csv,branding.whitelabel,certificates.pdf,analytics.item_analysis",
                isPopular: true,
                displayOrder: 2,
                explicitId: Plan.ProPlanId),
            Plan.Create(
                code: "max",
                name: "Max",
                planType: TenantPlanType.Enterprise,
                monthlyPriceVnd: 1_290_000m,
                yearlyPriceVnd: 12_384_000m,
                monthlyPriceUsd: 49m,
                yearlyPriceUsd: 470m,
                trialDays: 7,
                maxUsers: 5000,
                maxStorageBytes: 107_374_182_400L, // 100 GB
                aiMonthlyRequests: 500,
                featuresCsv: "exam.core,lms.core,billing.vietqr,billing.sepay,import.csv,reports.csv,branding.whitelabel,certificates.pdf,analytics.item_analysis,ai.question_gen,ai.essay_assist,ai.study_plan,support.priority",
                isPopular: false,
                displayOrder: 3,
                explicitId: Plan.MaxPlanId),
        ];

        var added = 0;
        foreach (var plan in defaultPlans)
        {
            if (!existingCodes.Contains(plan.Code))
            {
                dbContext.Plans.Add(plan);
                added++;
            }
        }

        if (added > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<(Tenant DefaultTenant, Tenant SunshineTenant)> SeedTenantsAsync(CancellationToken cancellationToken)
    {
        var defaultTenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Slug == Tenant.DefaultTenantSlug, cancellationToken);
        if (defaultTenant is null)
        {
            defaultTenant = Tenant.Create(
                "VinaExam Default Center",
                Tenant.DefaultTenantSlug,
                contactEmail: "contact@vinaexam.vn",
                explicitId: Tenant.DefaultTenantId);
            dbContext.Tenants.Add(defaultTenant);
        }

        var sunshineTenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Slug == "sunshine", cancellationToken);
        if (sunshineTenant is null)
        {
            sunshineTenant = Tenant.Create(
                "Sunshine English Academy",
                "sunshine",
                contactEmail: "hello@sunshine.edu.vn",
                explicitId: SunshineTenantId);
            sunshineTenant.UpdateBranding(
                "Sunshine English Academy",
                logoUrl: null,
                accentColor: "#0f766e",
                timezone: "Asia/Ho_Chi_Minh",
                defaultLocale: "vi",
                contactEmail: "hello@sunshine.edu.vn",
                contactPhone: "028-3888-9999",
                fromName: "Sunshine Academy");
            dbContext.Tenants.Add(sunshineTenant);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return (defaultTenant, sunshineTenant);
    }

    private async Task SeedSuperAdminAsync(CancellationToken cancellationToken)
    {
        tenantContext.ClearTenant();
        using (tenantContext.BeginBypassScope("Seed platform SuperAdmin"))
        {
            var normalized = User.NormalizeEmail("superadmin@vinaexam.vn");
            var exists = await dbContext.Users
                .IgnoreQueryFilters()
                .AnyAsync(u => u.TenantId == null && u.NormalizedEmail == normalized, cancellationToken);
            if (exists)
            {
                return;
            }

            var superAdmin = User.Create("superadmin@vinaexam.vn", "Platform SuperAdmin", UserRole.SuperAdmin);
            superAdmin.SetPasswordHash(passwordHasher.Hash(superAdmin, "SuperAdmin@123"));
            dbContext.Users.Add(superAdmin);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SeedUsersAsync(
        (string Email, string FullName, string Password, UserRole Role)[] usersToSeed,
        CancellationToken cancellationToken)
    {
        var existingEmails = (await dbContext.Users
            .IncludeSoftDeletedForTenant(tenantContext)
            .Select(u => u.NormalizedEmail)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var added = 0;
        foreach (var (email, fullName, password, role) in usersToSeed)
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
        if (await dbContext.Subjects.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(s => s.Code == "IELTS-01", cancellationToken))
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
            "IELTS Foundation - Kiểm tra giữa khóa (Demo)",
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

        // Phase 21 demo data: reading passage group + draft question + reusable template exam.
        var readingTopic = Topic.Create(subject.Id, "Reading Comprehension", "Đọc hiểu theo đoạn văn");
        dbContext.Topics.Add(readingTopic);
        await dbContext.SaveChangesAsync(cancellationToken);

        var passage = QuestionPassage.Create(
            subject.Id,
            readingTopic.Id,
            "IELTS Reading: Urban Green Spaces",
            "Public parks play a vital role in reducing urban heat islands and improving community mental health. Recent studies in Ho Chi Minh City show that neighborhoods within 500 meters of a park report 18% lower summer afternoon temperatures.",
            teacher.Id);
        dbContext.QuestionPassages.Add(passage);
        await dbContext.SaveChangesAsync(cancellationToken);

        var passageQuestions = new[]
        {
            Question.Create(subject.Id, readingTopic.Id, Difficulty.Easy, QuestionType.SingleChoice,
                "According to the passage, how much lower are summer afternoon temperatures near parks?", teacher.Id,
                [new("10%", false), new("18%", true), new("25%", false), new("50%", false)],
                explanation: "The passage states 18% lower summer afternoon temperatures.",
                passageId: passage.Id),
            Question.Create(subject.Id, readingTopic.Id, Difficulty.Easy, QuestionType.SingleChoice,
                "Within what distance of a park were the temperature benefits measured?", teacher.Id,
                [new("100 meters", false), new("250 meters", false), new("500 meters", true), new("1 kilometer", false)],
                explanation: "Measured for neighborhoods within 500 meters of a park.",
                passageId: passage.Id),
            Question.Create(subject.Id, readingTopic.Id, Difficulty.Medium, QuestionType.SingleChoice,
                "[Draft] Which benefit of urban parks is NOT mentioned in the passage?", teacher.Id,
                [new("Reducing heat islands", false), new("Improving mental health", false), new("Increasing property taxes", true), new("Lowering afternoon temperatures", false)],
                approvalStatus: QuestionApprovalStatus.Draft,
                passageId: passage.Id),
        };
        dbContext.Questions.AddRange(passageQuestions);

        var templateExam = Exam.Create(
            subject.Id,
            "IELTS Foundation - Đề mẫu (Template)",
            durationMinutes: 20,
            passScore: 5.0m,
            createdByTeacherId: teacher.Id,
            matrixRules:
            [
                new(grammar.Id, Difficulty.Easy, 2, 1.0m),
                new(readingTopic.Id, Difficulty.Easy, 2, 2.0m),
            ],
            description: "Mẫu đề dùng để nhân bản nhanh cho các lớp mới.",
            maxAttempts: 2,
            lateEntryMinutes: 15,
            cooldownMinutes: 15,
            scoringMethod: AttemptScoringMethod.Highest,
            isTemplate: true);
        dbContext.Exams.Add(templateExam);

        await dbContext.SaveChangesAsync(cancellationToken);
        LogSeededQuestionBank(logger, sampleQuestions.Length + passageQuestions.Length);
    }

    private async Task SeedMiniLmsAsync(CancellationToken cancellationToken)
    {
        if (await dbContext.Courses.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(c => c.Code == "IELTS-FND", cancellationToken))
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

    private async Task SeedSunshineSampleDataAsync(CancellationToken cancellationToken)
    {
        if (await dbContext.Subjects.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(s => s.Code == "TOEIC-01", cancellationToken))
        {
            return;
        }

        var teacher = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Role == UserRole.Teacher, cancellationToken);
        var student = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Role == UserRole.Student, cancellationToken);
        if (teacher is null)
        {
            return;
        }

        var subject = Subject.Create("TOEIC-01", "TOEIC Intensive (Sunshine)", "Ngân hàng câu hỏi riêng của Sunshine English Academy.");
        dbContext.Subjects.Add(subject);
        await dbContext.SaveChangesAsync(cancellationToken);

        var topic = Topic.Create(subject.Id, "Business Reading", "Đọc hiểu thương mại TOEIC");
        dbContext.Topics.Add(topic);
        await dbContext.SaveChangesAsync(cancellationToken);

        var q1 = Question.Create(
            subject.Id,
            topic.Id,
            Difficulty.Easy,
            QuestionType.SingleChoice,
            "The quarterly sales report _____ by the marketing team yesterday.",
            teacher.Id,
            [new("was submitted", true), new("submitted", false), new("is submitting", false), new("submits", false)],
            explanation: "Past simple passive voice.");

        var q2 = Question.Create(
            subject.Id,
            topic.Id,
            Difficulty.Medium,
            QuestionType.SingleChoice,
            "All employees must submit their expense forms _____ Friday at 5 PM.",
            teacher.Id,
            [new("by", true), new("until", false), new("during", false), new("since", false)],
            explanation: "Use 'by' for a deadline.");

        dbContext.Questions.AddRange(q1, q2);
        await dbContext.SaveChangesAsync(cancellationToken);

        var exam = Exam.Create(
            subject.Id,
            "Sunshine TOEIC Mini Test #1",
            durationMinutes: 15,
            passScore: 1.0m,
            createdByTeacherId: teacher.Id,
            matrixRules: [new(topic.Id, Difficulty.Easy, 1, 1m), new(topic.Id, Difficulty.Medium, 1, 1m)],
            description: "Bài kiểm tra đầu vào riêng của trung tâm Sunshine.");
        exam.Publish();
        dbContext.Exams.Add(exam);

        var course = Course.Create("TOEIC-650", "TOEIC Target 650+", 5_200_000m, 20, "Khóa luyện thi TOEIC 650+ tại Sunshine.");
        var room = Classroom.Create("SUN-201", "Phòng Sunshine 201", 25);
        dbContext.Courses.Add(course);
        dbContext.Classrooms.Add(room);
        await dbContext.SaveChangesAsync(cancellationToken);

        var classGroup = ClassGroup.Create(course.Id, "SUN-K01", "Lớp TOEIC 650+ K01", teacher.Id, 20, DateOnly.FromDateTime(DateTime.UtcNow));
        dbContext.ClassGroups.Add(classGroup);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (student is not null)
        {
            dbContext.Enrollments.Add(Enrollment.Create(classGroup.Id, student.Id, DateTimeOffset.UtcNow));
            dbContext.Invoices.Add(Invoice.Create(
                "VEXSUN202601",
                student.Id,
                classGroup.Id,
                "Học phí TOEIC 650+ K01 (Sunshine)",
                5_200_000m,
                200_000m,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
                teacher.Id,
                DateTimeOffset.UtcNow));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded sample Mini LMS course, classrooms, class schedule, and parent link")]
    private static partial void LogSeededLms(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded {Count} development demo users")]
    private static partial void LogSeededUsers(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded sample subject, {Count} questions, and 1 published demo exam")]
    private static partial void LogSeededQuestionBank(ILogger logger, int count);
}
