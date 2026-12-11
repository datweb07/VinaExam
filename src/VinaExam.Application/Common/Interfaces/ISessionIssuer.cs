using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Common.Interfaces;

public interface ISessionIssuer
{
    Task<AuthResponse> IssueAsync(User user, string? tenantSlug, string auditAction, CancellationToken cancellationToken);
}
