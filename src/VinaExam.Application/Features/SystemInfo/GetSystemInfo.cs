using System.Reflection;
using MediatR;

namespace VinaExam.Application.Features.SystemInfo;

/// <summary>Returns basic runtime information about the API.</summary>
public sealed record GetSystemInfoQuery : IRequest<SystemInfoResponse>;

/// <param name="Application">Application name.</param>
/// <param name="Version">Informational version of the running build.</param>
/// <param name="ServerTimeUtc">
/// Authoritative server clock. Clients use it to compute clock skew; exam timers never trust the client clock.
/// </param>
public sealed record SystemInfoResponse(string Application, string Version, DateTimeOffset ServerTimeUtc);

internal sealed class GetSystemInfoQueryHandler(TimeProvider timeProvider)
    : IRequestHandler<GetSystemInfoQuery, SystemInfoResponse>
{
    private static readonly string Version =
        typeof(GetSystemInfoQuery).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "unknown";

    public Task<SystemInfoResponse> Handle(GetSystemInfoQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new SystemInfoResponse("VinaExam", Version, timeProvider.GetUtcNow()));
}
