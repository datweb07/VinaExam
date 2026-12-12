using System.Net;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Common.Email;

/// <summary>
/// Bilingual (vi/en) branded HTML email template builder scoped to a specific tenant's name, logo, and URL.
/// </summary>
public static class TenantEmailTemplates
{
    public static string BuildTenantUrl(string? publicBaseUrl, Tenant tenant, string relativePath)
    {
        var baseUrl = string.IsNullOrWhiteSpace(publicBaseUrl)
            ? "http://localhost:5173"
            : publicBaseUrl.TrimEnd('/');
        var path = relativePath.TrimStart('/');
        return string.Equals(tenant.Slug, Tenant.DefaultTenantSlug, StringComparison.OrdinalIgnoreCase)
            ? $"{baseUrl}/{tenant.DefaultLocale}/{path}"
            : $"{baseUrl}/t/{tenant.Slug}/{tenant.DefaultLocale}/{path}";
    }

    public static (string Subject, string HtmlBody) EmailVerification(Tenant tenant, string fullName, string verifyLink)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[{tenant.Name}] Verify your email address"
            : $"[{tenant.Name}] Xác thực địa chỉ email của bạn";
        var body = isEn
            ? $"<p>Hello {WebUtility.HtmlEncode(fullName)},</p><p>Thank you for registering with <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong>. Please verify your email within 24 hours:</p><p><a href=\"{verifyLink}\">{verifyLink}</a></p>"
            : $"<p>Xin chào {WebUtility.HtmlEncode(fullName)},</p><p>Cảm ơn bạn đã đăng ký tại <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong>. Vui lòng xác thực email trong vòng 24 giờ:</p><p><a href=\"{verifyLink}\">{verifyLink}</a></p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) PendingApproval(Tenant tenant, string fullName)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[{tenant.Name}] Registration awaiting administrator approval"
            : $"[{tenant.Name}] Tài khoản của bạn đang chờ quản trị viên duyệt";
        var body = isEn
            ? $"<p>Hello {WebUtility.HtmlEncode(fullName)},</p><p>Your email is verified! An administrator at <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> will review your registration shortly.</p>"
            : $"<p>Xin chào {WebUtility.HtmlEncode(fullName)},</p><p>Email của bạn đã được xác thực! Quản trị viên của <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> sẽ xét duyệt tài khoản trong thời gian sớm nhất.</p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) AccountApproved(Tenant tenant, string fullName, string loginLink)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[{tenant.Name}] Your account has been approved"
            : $"[{tenant.Name}] Tài khoản của bạn đã được duyệt";
        var body = isEn
            ? $"<p>Hello {WebUtility.HtmlEncode(fullName)},</p><p>Your account at <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> is now active. Sign in here:</p><p><a href=\"{loginLink}\">{loginLink}</a></p>"
            : $"<p>Xin chào {WebUtility.HtmlEncode(fullName)},</p><p>Tài khoản của bạn tại <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> đã được kích hoạt. Đăng nhập tại đây:</p><p><a href=\"{loginLink}\">{loginLink}</a></p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) AccountRejected(Tenant tenant, string fullName, string reason)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[{tenant.Name}] Registration request was not approved"
            : $"[{tenant.Name}] Yêu cầu đăng ký tài khoản chưa được duyệt";
        var body = isEn
            ? $"<p>Hello {WebUtility.HtmlEncode(fullName)},</p><p>Your registration request at <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> was declined.</p><p><strong>Reason:</strong> {WebUtility.HtmlEncode(reason)}</p>"
            : $"<p>Xin chào {WebUtility.HtmlEncode(fullName)},</p><p>Yêu cầu đăng ký của bạn tại <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> đã bị từ chối.</p><p><strong>Lý do:</strong> {WebUtility.HtmlEncode(reason)}</p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) AccountStatusChanged(Tenant tenant, string fullName, bool suspended, string? reason)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = suspended
            ? (isEn ? $"[{tenant.Name}] Your account has been suspended" : $"[{tenant.Name}] Tài khoản của bạn đã bị tạm khóa")
            : (isEn ? $"[{tenant.Name}] Your account has been reactivated" : $"[{tenant.Name}] Tài khoản của bạn đã được mở khóa");
        var reasonHtml = string.IsNullOrWhiteSpace(reason) ? string.Empty : $"<p><strong>{(isEn ? "Reason" : "Lý do")}:</strong> {WebUtility.HtmlEncode(reason)}</p>";
        var body = suspended
            ? $"<p>{(isEn ? "Hello" : "Xin chào")} {WebUtility.HtmlEncode(fullName)},</p><p>{(isEn ? "Your account has been suspended by an administrator." : "Tài khoản của bạn đã bị quản trị viên tạm khóa.")}</p>{reasonHtml}"
            : $"<p>{(isEn ? "Hello" : "Xin chào")} {WebUtility.HtmlEncode(fullName)},</p><p>{(isEn ? "Your account is active again. You may sign in now." : "Tài khoản của bạn đã được mở khóa và có thể đăng nhập lại.")}</p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) SignupEmailVerification(
        string centerName,
        string repName,
        string verifyLink,
        string locale)
    {
        var isEn = string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[VinaExam] Verify email for {centerName}"
            : $"[VinaExam] Xác thực email đăng ký trung tâm {centerName}";
        var body = isEn
            ? $"<p>Hello {WebUtility.HtmlEncode(repName)},</p><p>Thank you for applying to register <strong>{WebUtility.HtmlEncode(centerName)}</strong> on VinaExam.</p><p>Please verify your email address within 24 hours so our team can review your request:</p><p><a href=\"{verifyLink}\">{verifyLink}</a></p>"
            : $"<p>Xin chào {WebUtility.HtmlEncode(repName)},</p><p>Cảm ơn bạn đã đăng ký trung tâm <strong>{WebUtility.HtmlEncode(centerName)}</strong> trên VinaExam.</p><p>Vui lòng xác thực email trong vòng 24 giờ để yêu cầu được chuyển vào hàng chờ duyệt:</p><p><a href=\"{verifyLink}\">{verifyLink}</a></p>";
        return (subject, WrapPlatformLayout("VinaExam", body));
    }

    public static (string Subject, string HtmlBody) SignupPendingApproval(
        string centerName,
        string repName,
        string referenceCode,
        string locale)
    {
        var isEn = string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[VinaExam] Signup request received ({referenceCode})"
            : $"[VinaExam] Đã tiếp nhận yêu cầu đăng ký trung tâm ({referenceCode})";
        var body = isEn
            ? $"<p>Hello {WebUtility.HtmlEncode(repName)},</p><p>Your email is verified and your application for <strong>{WebUtility.HtmlEncode(centerName)}</strong> (Reference: <strong>{WebUtility.HtmlEncode(referenceCode)}</strong>) is now awaiting SuperAdmin review.</p>"
            : $"<p>Xin chào {WebUtility.HtmlEncode(repName)},</p><p>Email đã được xác thực. Yêu cầu đăng ký trung tâm <strong>{WebUtility.HtmlEncode(centerName)}</strong> (Mã tham chiếu: <strong>{WebUtility.HtmlEncode(referenceCode)}</strong>) đang chờ quản trị nền tảng xét duyệt.</p>";
        return (subject, WrapPlatformLayout("VinaExam", body));
    }

    public static (string Subject, string HtmlBody) SuperAdminNewSignupAlert(
        string centerName,
        string desiredSlug,
        string repEmail,
        string referenceCode,
        string reviewUrl)
    {
        var subject = $"[VinaExam Platform] New tenant signup pending review: {centerName} ({referenceCode})";
        var body = $"<p>A new organization signup request is verified and waiting for review:</p>" +
            $"<ul><li><strong>Center:</strong> {WebUtility.HtmlEncode(centerName)} (<code>/t/{WebUtility.HtmlEncode(desiredSlug)}</code>)</li>" +
            $"<li><strong>Representative:</strong> {WebUtility.HtmlEncode(repEmail)}</li>" +
            $"<li><strong>Reference:</strong> {WebUtility.HtmlEncode(referenceCode)}</li></ul>" +
            $"<p><a href=\"{reviewUrl}\">Open SuperAdmin Review Queue</a></p>";
        return (subject, WrapPlatformLayout("VinaExam Platform", body));
    }

    public static (string Subject, string HtmlBody) SignupApproved(
        Tenant tenant,
        string repName,
        string inviteLink,
        string loginUrl)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var planNote = tenant.PlanType == TenantPlanType.Trial && tenant.TrialEndsAt.HasValue
            ? (isEn ? $"Trial (until {tenant.TrialEndsAt.Value:yyyy-MM-dd})" : $"Dùng thử Trial (đến {tenant.TrialEndsAt.Value:yyyy-MM-dd})")
            : tenant.PlanType.ToString();

        var subject = isEn
            ? $"[{tenant.Name}] Your organization has been approved!"
            : $"[{tenant.Name}] Trung tâm của bạn đã được duyệt!";
        var body = isEn
            ? $"<p>Hello {WebUtility.HtmlEncode(repName)},</p><p>Congratulations! <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> is now provisioned (Plan: <strong>{planNote}</strong>).</p><p>Set your administrator password via this one-time link (valid 7 days):</p><p><a href=\"{inviteLink}\">{inviteLink}</a></p><p>Center login URL: <a href=\"{loginUrl}\">{loginUrl}</a></p>"
            : $"<p>Xin chào {WebUtility.HtmlEncode(repName)},</p><p>Chúc mừng! Trung tâm <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> đã được khởi tạo thành công (Gói: <strong>{planNote}</strong>).</p><p>Nhấn vào liên kết sau để đặt mật khẩu Admin đầu tiên (hiệu lực 7 ngày):</p><p><a href=\"{inviteLink}\">{inviteLink}</a></p><p>Đường dẫn đăng nhập trung tâm: <a href=\"{loginUrl}\">{loginUrl}</a></p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) SignupRejected(
        string centerName,
        string repName,
        string reason,
        string signupUrl,
        string locale)
    {
        var isEn = string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[VinaExam] Update on your signup request for {centerName}"
            : $"[VinaExam] Kết quả xét duyệt đăng ký trung tâm {centerName}";
        var body = isEn
            ? $"<p>Hello {WebUtility.HtmlEncode(repName)},</p><p>Your signup request for <strong>{WebUtility.HtmlEncode(centerName)}</strong> was not approved.</p><p><strong>Reason:</strong> {WebUtility.HtmlEncode(reason)}</p><p>You may submit a revised application at <a href=\"{signupUrl}\">{signupUrl}</a>.</p>"
            : $"<p>Xin chào {WebUtility.HtmlEncode(repName)},</p><p>Yêu cầu đăng ký trung tâm <strong>{WebUtility.HtmlEncode(centerName)}</strong> chưa được duyệt.</p><p><strong>Lý do:</strong> {WebUtility.HtmlEncode(reason)}</p><p>Bạn có thể bổ sung thông tin và đăng ký lại tại <a href=\"{signupUrl}\">{signupUrl}</a>.</p>";
        return (subject, WrapPlatformLayout("VinaExam", body));
    }

    public static (string Subject, string HtmlBody) TrialExpiringReminder(Tenant tenant, int daysRemaining)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[{tenant.Name}] Your trial expires in {daysRemaining} day(s)"
            : $"[{tenant.Name}] Gói dùng thử sẽ hết hạn sau {daysRemaining} ngày";
        var body = isEn
            ? $"<p>Your 7-day Trial for <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> ends on <strong>{tenant.TrialEndsAt:yyyy-MM-dd}</strong>. Upgrade to Pro or Max to keep uninterrupted access for your teachers and students.</p>"
            : $"<p>Gói dùng thử 7 ngày của trung tâm <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> sẽ hết hạn vào ngày <strong>{tenant.TrialEndsAt:yyyy-MM-dd}</strong>. Vui lòng nâng cấp lên gói Pro hoặc Max để không bị gián đoạn.</p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) TenantLockedNotification(Tenant tenant, int retentionDays)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[{tenant.Name}] Workspace locked - upgrade or export data within {retentionDays} days"
            : $"[{tenant.Name}] Không gian làm việc đã tạm khóa - gia hạn hoặc xuất dữ liệu trong {retentionDays} ngày";
        var body = isEn
            ? $"<p>The workspace for <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> has been temporarily locked ({WebUtility.HtmlEncode(tenant.LockReason ?? "TrialExpired")}).</p><p>Teachers, students, and parents cannot sign in until upgraded. Center Administrators can still sign in to renew/upgrade or export CSV reports. Your data is safely retained for <strong>{retentionDays} days</strong>.</p>"
            : $"<p>Không gian làm việc của <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> đã tạm khóa ({WebUtility.HtmlEncode(tenant.LockReason ?? "TrialExpired")}).</p><p>Giáo viên, học viên và phụ huynh tạm thời không thể đăng nhập. Quản trị viên trung tâm vẫn có thể đăng nhập để nâng cấp gói hoặc xuất báo cáo CSV. Dữ liệu của bạn được bảo lưu an toàn trong <strong>{retentionDays} ngày</strong>.</p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) SubscriptionRenewalReminder(Tenant tenant, int daysRemaining)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[{tenant.Name}] Subscription renews in {daysRemaining} day(s)"
            : $"[{tenant.Name}] Gói dịch vụ sẽ hết hạn sau {daysRemaining} ngày";
        var body = isEn
            ? $"<p>Your subscription for <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> expires on <strong>{tenant.PlanExpiresAt:yyyy-MM-dd}</strong>. Please renew to avoid service interruption.</p>"
            : $"<p>Gói dịch vụ của <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> sẽ hết hạn vào ngày <strong>{tenant.PlanExpiresAt:yyyy-MM-dd}</strong>. Vui lòng gia hạn để tiếp tục sử dụng liên tục.</p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) DataPurgeWarning(Tenant tenant, int daysRemaining)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var subject = isEn
            ? $"[{tenant.Name}] Final notice: locked workspace data will be purged in {daysRemaining} day(s)"
            : $"[{tenant.Name}] Cảnh báo cuối: dữ liệu trung tâm đang khóa sẽ bị dọn sau {daysRemaining} ngày";
        var body = isEn
            ? $"<p>Your workspace <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> has been locked since {tenant.LockedAt:yyyy-MM-dd}. Unless upgraded within <strong>{daysRemaining} day(s)</strong>, operational user accounts will be deactivated and scheduled for purge per our retention policy.</p>"
            : $"<p>Trung tâm <strong>{WebUtility.HtmlEncode(tenant.Name)}</strong> đã ở trạng thái khóa từ ngày {tenant.LockedAt:yyyy-MM-dd}. Nếu không gia hạn trong vòng <strong>{daysRemaining} ngày</strong> tới, dữ liệu vận hành sẽ được dọn theo chính sách lưu giữ 30 ngày.</p>";
        return (subject, WrapLayout(tenant, body));
    }

    public static (string Subject, string HtmlBody) SubscriptionPaymentConfirmed(
        Tenant tenant,
        PlatformSubscriptionInvoice invoice,
        DateTimeOffset newExpiresAt)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var amountFormatted = invoice.AmountVnd.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        var subject = isEn
            ? $"[{tenant.Name}] Subscription receipt {invoice.InvoiceCode} ({invoice.PlanName})"
            : $"[{tenant.Name}] Biên lai thanh toán gói {invoice.PlanName} ({invoice.InvoiceCode})";
        var body = isEn
            ? $"<p>Thank you! We have received <strong>{amountFormatted} VND</strong> for invoice <strong>{WebUtility.HtmlEncode(invoice.InvoiceCode)}</strong>.</p>" +
              $"<ul><li><strong>Plan:</strong> {WebUtility.HtmlEncode(invoice.PlanName)} ({invoice.BillingCycle})</li>" +
              $"<li><strong>Active until:</strong> {newExpiresAt:yyyy-MM-dd}</li>" +
              $"<li><strong>Reference:</strong> {WebUtility.HtmlEncode(invoice.ExternalTransactionId ?? invoice.InvoiceCode)}</li></ul>"
            : $"<p>Cảm ơn bạn! Hệ thống đã nhận thanh toán <strong>{amountFormatted} VND</strong> cho hóa đơn <strong>{WebUtility.HtmlEncode(invoice.InvoiceCode)}</strong>.</p>" +
              $"<ul><li><strong>Gói dịch vụ:</strong> {WebUtility.HtmlEncode(invoice.PlanName)} ({invoice.BillingCycle})</li>" +
              $"<li><strong>Hiệu lực đến:</strong> {newExpiresAt:yyyy-MM-dd}</li>" +
              $"<li><strong>Mã giao dịch:</strong> {WebUtility.HtmlEncode(invoice.ExternalTransactionId ?? invoice.InvoiceCode)}</li></ul>";
        return (subject, WrapLayout(tenant, body));
    }

    public static string RenderPrintableSubscriptionReceiptHtml(
        Tenant tenant,
        PlatformSubscriptionInvoice invoice)
    {
        var isEn = string.Equals(tenant.DefaultLocale, "en", StringComparison.OrdinalIgnoreCase);
        var amountFormatted = invoice.AmountVnd.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        var paidFormatted = invoice.PaidAmountVnd.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        var title = isEn ? "VinaExam Subscription Receipt" : "Biên lai thanh toán gói VinaExam";

        return $$"""
            <!DOCTYPE html>
            <html lang="{{(isEn ? "en" : "vi")}}">
            <head>
              <meta charset="utf-8" />
              <title>{{WebUtility.HtmlEncode(title)}} - {{WebUtility.HtmlEncode(invoice.InvoiceCode)}}</title>
              <style>
                body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; color: #1f2937; margin: 0; padding: 32px; background: #f9fafb; }
                .sheet { max-width: 680px; margin: 0 auto; background: #fff; border: 1px solid #e5e7eb; border-radius: 12px; padding: 32px; }
                .header { display: flex; justify-content: space-between; align-items: flex-start; border-bottom: 1px solid #e5e7eb; padding-bottom: 16px; margin-bottom: 24px; }
                .badge { display: inline-block; padding: 4px 10px; border-radius: 999px; font-size: 12px; font-weight: 600; background: #dcfce7; color: #166534; }
                table { width: 100%; border-collapse: collapse; margin-top: 16px; }
                th, td { text-align: left; padding: 10px 0; border-bottom: 1px solid #f3f4f6; font-size: 14px; }
                th { color: #6b7280; font-weight: 500; width: 42%; }
                .actions { margin-top: 24px; text-align: right; }
                .btn { background: #134BCE; color: #FFFFFF; border: none; border-radius: 999px; padding: 10px 20px; font-size: 14px; cursor: pointer; }
                @media print { body { background: #fff; padding: 0; } .sheet { border: none; padding: 0; } .actions { display: none; } }
              </style>
            </head>
            <body>
              <div class="sheet">
                <div class="header">
                  <div>
                    <h1 style="margin:0;font-size:20px;">{{WebUtility.HtmlEncode(title)}}</h1>
                    <p style="margin:4px 0 0;font-size:13px;color:#6b7280;">VinaExam SaaS Platform · {{WebUtility.HtmlEncode(invoice.InvoiceCode)}}</p>
                  </div>
                  <span class="badge">{{WebUtility.HtmlEncode(invoice.Status.ToString())}}</span>
                </div>
                <table>
                  <tr><th>{{(isEn ? "Organization" : "Trung tâm / Đơn vị")}}</th><td><strong>{{WebUtility.HtmlEncode(tenant.Name)}}</strong> (/t/{{WebUtility.HtmlEncode(tenant.Slug)}})</td></tr>
                  <tr><th>{{(isEn ? "Plan" : "Gói dịch vụ")}}</th><td>{{WebUtility.HtmlEncode(invoice.PlanName)}} ({{WebUtility.HtmlEncode(invoice.BillingCycle.ToString())}})</td></tr>
                  <tr><th>{{(isEn ? "Invoice Amount" : "Số tiền hóa đơn")}}</th><td><strong>{{amountFormatted}} VND</strong></td></tr>
                  <tr><th>{{(isEn ? "Amount Paid" : "Đã thanh toán")}}</th><td>{{paidFormatted}} VND</td></tr>
                  <tr><th>{{(isEn ? "Paid At (UTC)" : "Thời điểm thanh toán (UTC)")}}</th><td>{{(invoice.PaidAt.HasValue ? invoice.PaidAt.Value.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", System.Globalization.CultureInfo.InvariantCulture) : "-")}}</td></tr>
                  <tr><th>{{(isEn ? "Payment Method" : "Phương thức")}}</th><td>VietQR / {{WebUtility.HtmlEncode(invoice.PaymentGateway ?? "Bank Transfer")}}</td></tr>
                  <tr><th>{{(isEn ? "Bank Reference" : "Mã giao dịch ngân hàng")}}</th><td><code>{{WebUtility.HtmlEncode(invoice.ExternalTransactionId ?? invoice.InvoiceCode)}}</code></td></tr>
                  <tr><th>{{(isEn ? "Active Plan Expiry" : "Hạn gói hiện tại")}}</th><td>{{(tenant.PlanExpiresAt.HasValue ? tenant.PlanExpiresAt.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : "-")}}</td></tr>
                </table>
                <div class="actions">
                  <button class="btn" onclick="window.print()">{{(isEn ? "Print / Save as PDF" : "In / Lưu PDF")}}</button>
                </div>
              </div>
            </body>
            </html>
            """;
    }

    private static string WrapPlatformLayout(string brand, string innerHtml) =>
        $"<div style=\"font-family:Arial,sans-serif;max-width:560px;margin:0 auto;color:#0A070A;\"><h2 style=\"margin:0 0 12px;color:#134BCE;\">{WebUtility.HtmlEncode(brand)}</h2>{innerHtml}<hr style=\"border:none;border-top:1px solid #DAD6DC;margin:20px 0;\" /><p style=\"font-size:12px;color:#5B5560;\">{WebUtility.HtmlEncode(brand)}</p></div>";

    private static string WrapLayout(Tenant tenant, string innerHtml)
    {
        var logoHtml = string.IsNullOrWhiteSpace(tenant.LogoUrl)
            ? string.Empty
            : $"<img src=\"{WebUtility.HtmlEncode(tenant.LogoUrl)}\" alt=\"{WebUtility.HtmlEncode(tenant.Name)}\" style=\"max-height:40px;margin-bottom:12px;\" />";
        return $"<div style=\"font-family:Arial,sans-serif;max-width:560px;margin:0 auto;color:#0A070A;\">{logoHtml}<h2 style=\"margin:0 0 12px;color:#134BCE;\">{WebUtility.HtmlEncode(tenant.Name)}</h2>{innerHtml}<hr style=\"border:none;border-top:1px solid #DAD6DC;margin:20px 0;\" /><p style=\"font-size:12px;color:#5B5560;\">{WebUtility.HtmlEncode(tenant.Name)}</p></div>";
    }
}
