using VinaExam.Infrastructure.BackgroundServices;

namespace VinaExam.UnitTests.Infrastructure.Notifications;

public sealed class OverdueInvoiceReminderLinkTests
{
    [Theory]
    [InlineData("vi", "/vi/student/invoices")]
    [InlineData("en", "/en/student/invoices")]
    [InlineData("EN", "/en/student/invoices")]
    [InlineData(null, "/vi/student/invoices")]
    [InlineData("", "/vi/student/invoices")]
    [InlineData("fr", "/vi/student/invoices")]
    public void BuildStudentInvoicesPath_AlwaysMatchesAuthenticatedSpaRoute(string? locale, string expected) =>
        OverdueInvoiceReminderWorker.BuildStudentInvoicesPath(locale).Should().Be(expected);
}
