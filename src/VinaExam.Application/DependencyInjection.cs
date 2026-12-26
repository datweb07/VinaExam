using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using VinaExam.Application.Common.Behaviors;
using VinaExam.Application.Common.Diagnostics;

namespace VinaExam.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssembly(assembly);

            // Pipeline order matters: validation runs before the handler is invoked.
            config.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddSingleton<VinaExamMetrics>();
        services.AddSingleton<WorkerHeartbeatRegistry>();
        services.AddScoped<Common.Interfaces.IStorageUsageService, Features.Files.StorageUsageService>();
        services.AddScoped<Common.Interfaces.IFileAssetStore, Features.Files.FileAssetStore>();
        services.AddScoped<Common.Interfaces.ISessionIssuer, Features.Auth.SessionIssuer>();

        return services;
    }
}
