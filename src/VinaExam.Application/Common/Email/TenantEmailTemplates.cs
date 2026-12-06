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

    private static string WrapLayout(Tenant tenant, string innerHtml)
    {
        var logoHtml = string.IsNullOrWhiteSpace(tenant.LogoUrl)
            ? string.Empty
            : $"<img src=\"{WebUtility.HtmlEncode(tenant.LogoUrl)}\" alt=\"{WebUtility.HtmlEncode(tenant.Name)}\" style=\"max-height:40px;margin-bottom:12px;\" />";
        return $"<div style=\"font-family:Arial,sans-serif;max-width:560px;margin:0 auto;color:#202124;\">{logoHtml}<h2 style=\"margin:0 0 12px;\">{WebUtility.HtmlEncode(tenant.Name)}</h2>{innerHtml}<hr style=\"border:none;border-top:1px solid #e0e0e0;margin:20px 0;\" /><p style=\"font-size:12px;color:#5f6368;\">{WebUtility.HtmlEncode(tenant.Name)}</p></div>";
    }
}
