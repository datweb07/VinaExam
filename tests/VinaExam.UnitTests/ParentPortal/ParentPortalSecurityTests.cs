using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests.ParentPortal;

public sealed class ParentPortalSecurityTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ParentScopeHelper_RequireLinkedChild_ThrowsForbidden_WhenNotLinked()
    {
        var parentId = Guid.NewGuid();
        var otherChildId = Guid.NewGuid();
        var db = CreateMockDb(links: [ParentStudentLink.Create(parentId, Guid.NewGuid(), "Mother")]);

        var act = () => ParentScopeHelper.RequireLinkedChildAsync(db, parentId, otherChildId, CancellationToken.None);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task ParentScopeHelper_GetAccessibleClassIds_EnforcesScheduleConsent_AndActiveEnrollment()
    {
        var parentId = Guid.NewGuid();
        var childAllowed = Guid.NewGuid();
        var childRevoked = Guid.NewGuid();
        var classAllowed = Guid.NewGuid();
        var classRevoked = Guid.NewGuid();
        var classOther = Guid.NewGuid();

        var linkAllowed = ParentStudentLink.Create(parentId, childAllowed, "Father");
        var linkRevoked = ParentStudentLink.Create(parentId, childRevoked, "Father");
        linkRevoked.UpdateStudentConsent(shareGrades: true, shareAttendance: true, shareSchedule: false, FixedNow);

        var db = CreateMockDb(
            links: [linkAllowed, linkRevoked],
            enrollments:
            [
                Enrollment.Create(classAllowed, childAllowed, FixedNow),
                Enrollment.Create(classRevoked, childRevoked, FixedNow),
                Enrollment.Create(classOther, Guid.NewGuid(), FixedNow),
            ]);

        var accessible = await ParentScopeHelper.GetAccessibleClassIdsAsync(db, parentId, cancellationToken: CancellationToken.None);

        accessible.Should().BeEquivalentTo([classAllowed]);
    }

    [Fact]
    public async Task AcknowledgeContactBook_ThrowsForbidden_WhenHiddenFromParent()
    {
        var parentId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var teacherId = Guid.NewGuid();

        var link = ParentStudentLink.Create(parentId, studentId, "Parent");
        var hiddenEntry = ContactBookEntry.Create(classId, studentId, teacherId, ContactBookCategory.Behavior, "Internal note", visibleToParent: false);

        var db = CreateMockDb(links: [link], contactBook: [hiddenEntry]);
        var currentUser = CreateCurrentUser(parentId, UserRole.Parent);
        var handler = new AcknowledgeContactBookEntryCommandHandler(db, currentUser, new FakeTimeProvider(FixedNow));

        var act = () => handler.Handle(new AcknowledgeContactBookEntryCommand(hiddenEntry.Id), CancellationToken.None);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task AcknowledgeContactBook_ThrowsForbidden_WhenNotLinkedChild()
    {
        var parentId = Guid.NewGuid();
        var otherStudentId = Guid.NewGuid();
        var entry = ContactBookEntry.Create(Guid.NewGuid(), otherStudentId, Guid.NewGuid(), ContactBookCategory.General, "Visible note", visibleToParent: true);

        var db = CreateMockDb(links: [], contactBook: [entry]);
        var currentUser = CreateCurrentUser(parentId, UserRole.Parent);
        var handler = new AcknowledgeContactBookEntryCommandHandler(db, currentUser, new FakeTimeProvider(FixedNow));

        var act = () => handler.Handle(new AcknowledgeContactBookEntryCommand(entry.Id), CancellationToken.None);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task AcknowledgeContactBook_Succeeds_WhenLinkedAndVisible()
    {
        var parentId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var link = ParentStudentLink.Create(parentId, studentId, "Mother");
        var entry = ContactBookEntry.Create(Guid.NewGuid(), studentId, Guid.NewGuid(), ContactBookCategory.Praise, "Great job!", visibleToParent: true);

        var db = CreateMockDb(links: [link], contactBook: [entry]);
        var currentUser = CreateCurrentUser(parentId, UserRole.Parent);
        var handler = new AcknowledgeContactBookEntryCommandHandler(db, currentUser, new FakeTimeProvider(FixedNow));

        await handler.Handle(new AcknowledgeContactBookEntryCommand(entry.Id), CancellationToken.None);

        entry.ParentAcknowledgedAt.Should().Be(FixedNow);
        await db.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ClassContentGuards_BlockParent_WhenClassIdNotEnrolledOrScheduleConsentRevoked()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var unlinkedClassId = Guid.NewGuid();
        var revokedClassId = Guid.NewGuid();

        var link = ParentStudentLink.Create(parentId, childId, "Parent");
        link.UpdateStudentConsent(shareGrades: true, shareAttendance: true, shareSchedule: false, FixedNow);

        var db = CreateMockDb(
            links: [link],
            enrollments: [Enrollment.Create(revokedClassId, childId, FixedNow)]);
        var currentUser = CreateCurrentUser(parentId, UserRole.Parent);
        var tenantContext = CreateTenantContext();
        var time = new FakeTimeProvider(FixedNow);

        var announcementsHandler = new GetClassAnnouncementsQueryHandler(db, currentUser, tenantContext, time);
        var materialsHandler = new GetLearningMaterialsQueryHandler(db, currentUser, time);
        var assignmentsHandler = new GetClassAssignmentsQueryHandler(db, currentUser, time);

        await FluentActions.Awaiting(() => announcementsHandler.Handle(new GetClassAnnouncementsQuery(unlinkedClassId), CancellationToken.None))
            .Should().ThrowAsync<ForbiddenException>();
        await FluentActions.Awaiting(() => materialsHandler.Handle(new GetLearningMaterialsQuery(revokedClassId), CancellationToken.None))
            .Should().ThrowAsync<ForbiddenException>();
        await FluentActions.Awaiting(() => assignmentsHandler.Handle(new GetClassAssignmentsQuery(unlinkedClassId), CancellationToken.None))
            .Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task CreateClassDiscussionPost_BlocksParent()
    {
        var db = CreateMockDb();
        var currentUser = CreateCurrentUser(Guid.NewGuid(), UserRole.Parent);
        var handler = new CreateClassDiscussionPostCommandHandler(db, currentUser);

        var act = () => handler.Handle(new CreateClassDiscussionPostCommand(Guid.NewGuid(), "Hi", "Content"), CancellationToken.None);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task GetInvoiceInstallments_BlocksParent_ForUnlinkedStudentInvoice()
    {
        var parentId = Guid.NewGuid();
        var otherStudentId = Guid.NewGuid();
        var invoice = Invoice.Create("INV-001", otherStudentId, null, "Tuition", 1_000_000m, 0m, new DateOnly(2026, 12, 31), null, FixedNow);

        var db = CreateMockDb(links: [], invoices: [invoice]);
        var currentUser = CreateCurrentUser(parentId, UserRole.Parent);
        var handler = new GetInvoiceInstallmentsQueryHandler(db, currentUser);

        var act = () => handler.Handle(new GetInvoiceInstallmentsQuery(invoice.Id), CancellationToken.None);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task SubmitRefundApprovalRequest_BlocksParent()
    {
        var db = CreateMockDb();
        var currentUser = CreateCurrentUser(Guid.NewGuid(), UserRole.Parent);
        var handler = new SubmitRefundApprovalRequestCommandHandler(db, currentUser, CreateTenantContext());

        var act = () => handler.Handle(new SubmitRefundApprovalRequestCommand(Guid.NewGuid(), 100_000m, "Refund"), CancellationToken.None);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public void IsExamResultVisible_EnforcesResultVisibilityPolicies()
    {
        ParentScopeHelper.IsExamResultVisible(ResultVisibilityPolicy.Immediate, null, null, FixedNow).Should().BeTrue();
        ParentScopeHelper.IsExamResultVisible(ResultVisibilityPolicy.Hidden, null, null, FixedNow).Should().BeFalse();
        ParentScopeHelper.IsExamResultVisible(ResultVisibilityPolicy.Hidden, null, FixedNow.AddMinutes(-1), FixedNow).Should().BeTrue();
        ParentScopeHelper.IsExamResultVisible(ResultVisibilityPolicy.AfterExamCloses, FixedNow.AddHours(1), null, FixedNow).Should().BeFalse();
        ParentScopeHelper.IsExamResultVisible(ResultVisibilityPolicy.AfterExamCloses, FixedNow.AddHours(-1), null, FixedNow).Should().BeTrue();
    }

    [Fact]
    public async Task GetParentExamResults_ReturnsConsentRevoked_WhenShareGradesDisabled()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var link = ParentStudentLink.Create(parentId, childId, "Parent");
        link.UpdateStudentConsent(shareGrades: false, shareAttendance: true, shareSchedule: true, FixedNow);

        var db = CreateMockDb(links: [link]);
        var handler = new GetParentExamResultsQueryHandler(
            db,
            CreateCurrentUser(parentId, UserRole.Parent),
            CreateTenantContext(),
            new FakeTimeProvider(FixedNow));

        var result = await handler.Handle(new GetParentExamResultsQuery(childId), CancellationToken.None);

        result.GradesConsentRevoked.Should().BeTrue();
        result.Results.Should().BeEmpty();
        result.TotalExams.Should().Be(0);
    }

    [Fact]
    public async Task GetParentAttendance_ReturnsConsentRevoked_WhenShareAttendanceDisabled()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var link = ParentStudentLink.Create(parentId, childId, "Parent");
        link.UpdateStudentConsent(shareGrades: true, shareAttendance: false, shareSchedule: true, FixedNow);

        var db = CreateMockDb(links: [link]);
        var handler = new GetParentAttendanceQueryHandler(
            db,
            CreateCurrentUser(parentId, UserRole.Parent),
            CreateTenantContext());

        var result = await handler.Handle(new GetParentAttendanceQuery(childId), CancellationToken.None);

        result.ConsentRevoked.Should().BeTrue();
        result.Records.Should().BeEmpty();
        result.TotalSessions.Should().Be(0);
    }

    [Fact]
    public async Task GetParentLearningOverview_ReturnsConsentRevoked_WhenShareScheduleDisabled()
    {
        var parentId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var link = ParentStudentLink.Create(parentId, childId, "Parent");
        link.UpdateStudentConsent(shareGrades: true, shareAttendance: true, shareSchedule: false, FixedNow);

        var db = CreateMockDb(links: [link]);
        var handler = new GetParentLearningOverviewQueryHandler(
            db,
            CreateCurrentUser(parentId, UserRole.Parent),
            CreateTenantContext(),
            new FakeTimeProvider(FixedNow));

        var result = await handler.Handle(new GetParentLearningOverviewQuery(childId), CancellationToken.None);

        result.ScheduleConsentRevoked.Should().BeTrue();
        result.Classes.Should().BeEmpty();
        result.Assignments.Should().BeEmpty();
    }

    [Fact]
    public void ParentTeacherThread_TracksUnreadCountsAndBlocksClosedReplies()
    {
        var thread = ParentTeacherThread.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, "Homework question", FixedNow);
        thread.TeacherUnreadCount.Should().Be(1);
        thread.ParentUnreadCount.Should().Be(0);

        thread.MarkReadBy(UserRole.Teacher);
        thread.TeacherUnreadCount.Should().Be(0);

        thread.RecordMessage(UserRole.Teacher, FixedNow.AddMinutes(5));
        thread.ParentUnreadCount.Should().Be(1);

        thread.SetStatus(ParentThreadStatus.Closed);
        var act = () => thread.RecordMessage(UserRole.Parent, FixedNow.AddMinutes(10));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public async Task ReplyParentThread_ThrowsForbidden_WhenParentAccessesOtherParentsThread()
    {
        var ownerParentId = Guid.NewGuid();
        var attackerParentId = Guid.NewGuid();
        var thread = ParentTeacherThread.Create(ownerParentId, Guid.NewGuid(), Guid.NewGuid(), null, "Private thread", FixedNow);

        var threadSet = CreateMockDbSet([thread]);
        var db = Substitute.For<IAppDbContext>();
        db.ParentTeacherThreads.Returns(threadSet);

        var handler = new ReplyParentThreadCommandHandler(
            db,
            CreateCurrentUser(attackerParentId, UserRole.Parent),
            Substitute.For<IFileAssetStore>(),
            new FakeTimeProvider(FixedNow));

        var act = () => handler.Handle(new ReplyParentThreadCommand(thread.Id, "Sneaky reply"), CancellationToken.None);
        await act.Should().ThrowAsync<ForbiddenException>();
    }

    private static ICurrentUser CreateCurrentUser(Guid userId, UserRole role)
    {
        var user = Substitute.For<ICurrentUser>();
        user.UserId.Returns(userId);
        user.Role.Returns(role);
        user.IsAuthenticated.Returns(true);
        return user;
    }

    private static ITenantContext CreateTenantContext()
    {
        var tenant = Substitute.For<ITenantContext>();
        tenant.CurrentTenantId.Returns(Guid.NewGuid());
        return tenant;
    }

    private static IAppDbContext CreateMockDb(
        IEnumerable<ParentStudentLink>? links = null,
        IEnumerable<Enrollment>? enrollments = null,
        IEnumerable<ContactBookEntry>? contactBook = null,
        IEnumerable<Invoice>? invoices = null,
        IEnumerable<InvoiceInstallment>? installments = null)
    {
        var linkSet = CreateMockDbSet(links ?? []);
        var enrollmentSet = CreateMockDbSet(enrollments ?? []);
        var contactBookSet = CreateMockDbSet(contactBook ?? []);
        var invoiceSet = CreateMockDbSet(invoices ?? []);
        var installmentSet = CreateMockDbSet(installments ?? []);

        var db = Substitute.For<IAppDbContext>();
        db.ParentStudentLinks.Returns(linkSet);
        db.Enrollments.Returns(enrollmentSet);
        db.ContactBookEntries.Returns(contactBookSet);
        db.Invoices.Returns(invoiceSet);
        db.InvoiceInstallments.Returns(installmentSet);
        return db;
    }

    internal static DbSet<T> CreateMockDbSet<T>(IEnumerable<T> items) where T : class
    {
        var list = items.ToList();
        var queryable = list.AsQueryable();
        var mockSet = Substitute.For<DbSet<T>, IQueryable<T>, IAsyncEnumerable<T>>();

        ((IQueryable<T>)mockSet).Provider.Returns(new TestAsyncQueryProvider<T>(queryable.Provider));
        ((IQueryable<T>)mockSet).Expression.Returns(queryable.Expression);
        ((IQueryable<T>)mockSet).ElementType.Returns(queryable.ElementType);
        ((IQueryable<T>)mockSet).GetEnumerator().Returns(_ => queryable.GetEnumerator());
        ((IAsyncEnumerable<T>)mockSet).GetAsyncEnumerator(Arg.Any<CancellationToken>())
            .Returns(ci => new TestAsyncEnumerator<T>(list.GetEnumerator()));

        return mockSet;
    }

    private sealed class TestAsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);

        public object? Execute(Expression expression) => inner.Execute(expression);

        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var expectedResultType = typeof(TResult).GetGenericArguments()[0];
            var executionResult = typeof(IQueryProvider)
                .GetMethod(name: nameof(IQueryProvider.Execute), genericParameterCount: 1, types: [typeof(Expression)])!
                .MakeGenericMethod(expectedResultType)
                .Invoke(inner, [expression]);

            return (TResult)typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, [executionResult])!;
        }
    }

    private sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable)
        {
        }

        public TestAsyncEnumerable(Expression expression) : base(expression)
        {
        }

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());

        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
    }

    private sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;

        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> MoveNextAsync() => new(inner.MoveNext());
    }
}
